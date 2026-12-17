// Service worker : orchestrateur central de l'extension.
//  - observe les requêtes sortantes (webRequest) pour détecter l'exfiltration ;
//  - répond aux content scripts (phishing, OAuth, accès token) ;
//  - répond au popup/options (état, réglages) ;
//  - gère le blocage DNR dynamique et le pont Native Messaging (bonus).
import {
  clearAlerts,
  getSettings,
  getState,
  onStorageChanged,
  setSettings,
} from '../lib/storage.js';
import {
  DEFAULT_SETTINGS,
  RuntimeMessage,
  Settings,
} from '../lib/types.js';
import { assessDomain } from '../lib/phishing.js';
import { assessOAuth } from '../lib/oauth.js';
import { assessRequest } from '../lib/exfiltration.js';
import { getHostname, getRegistrableDomain } from '../lib/url.js';
import { log } from '../lib/logger.js';
import { raiseAlert, resetBadge, setAlertForwarder } from './alerts.js';
import { blockDomain, clearDynamicRules } from './dnr.js';
import * as nativeHost from './native-host.js';
import { handleDesktopCommand } from './native-commands.js';

// --- Cache de réglages en mémoire (lecture synchrone dans les handlers) -----
let settingsCache: Settings = { ...DEFAULT_SETTINGS };
let settingsLoaded = false;

async function loadSettings(): Promise<void> {
  settingsCache = await getSettings();
  settingsLoaded = true;
  syncNativeHost();
}

function syncNativeHost(): void {
  if (settingsCache.nativeMessagingEnabled) {
    nativeHost.connect();
  } else {
    nativeHost.disconnect();
  }
}

// Forwarder centralisé : toute alerte levée via raiseAlert() est transmise à
// l'hôte natif si le pont est activé (reportAlert est un no-op s'il n'est pas
// connecté). Évite de disperser les appels reportAlert dans les handlers.
setAlertForwarder((alert) => {
  if (settingsCache.nativeMessagingEnabled) {
    nativeHost.reportAlert(alert);
  }
});

loadSettings();
onStorageChanged((changes) => {
  if (changes.settings) {
    settingsCache = { ...DEFAULT_SETTINGS, ...(changes.settings.newValue as Settings) };
    syncNativeHost();
  }
});

// --- Anti-spam : dédoublonne les alertes identiques sur une courte fenêtre --
const recentAlerts = new Map<string, number>();
const DEDUP_WINDOW_MS = 30_000;

function shouldAlert(key: string): boolean {
  const now = Date.now();
  const last = recentAlerts.get(key);
  if (last && now - last < DEDUP_WINDOW_MS) return false;
  recentAlerts.set(key, now);
  if (recentAlerts.size > 500) recentAlerts.clear();
  return true;
}

function isAllowlisted(domain: string): boolean {
  return settingsCache.allowlist.includes(domain);
}

// --- Installation -----------------------------------------------------------
chrome.runtime.onInstalled.addListener(async () => {
  const current = await getSettings();
  await setSettings(current); // écrit les défauts manquants
  log.info('Extension installée / mise à jour.');
});

// --- Détection d'exfiltration via observation des requêtes ------------------
// Enregistré SYNCHRONEMENT au top-level pour être prêt dès le réveil du SW.
chrome.webRequest.onBeforeRequest.addListener(
  (details) => {
    if (!settingsLoaded || !settingsCache.enabled || !settingsCache.detectExfiltration) {
      return;
    }
    // Ignore les requêtes initiées par l'extension elle-même / navigateur.
    if (details.tabId < 0) return;

    const pageUrl =
      (details as { documentUrl?: string }).documentUrl ??
      details.initiator ??
      details.url;
    const pageDomain = getRegistrableDomain(pageUrl);
    if (isAllowlisted(pageDomain)) return;

    const payload = extractPayload(details.requestBody);
    const verdict = assessRequest(pageUrl, details.url, payload);
    if (!verdict.exfiltration) return;

    const key = `exfil:${pageDomain}:${verdict.targetDomain}:${verdict.rule}`;
    if (!shouldAlert(key)) return;

    const willBlock = settingsCache.exfiltrationMode === 'block' && verdict.severity === 'critical';

    void (async () => {
      await raiseAlert({
        category: 'exfiltration',
        severity: verdict.severity,
        title: willBlock ? 'Exfiltration bloquée' : 'Exfiltration détectée',
        description: verdict.reason,
        url: details.url,
        domain: verdict.targetDomain,
        blocked: willBlock,
        details: {
          rule: verdict.rule,
          tokenKind: verdict.token?.kind,
          tokenRedacted: verdict.token?.redacted,
          pageDomain,
        },
      });
      if (willBlock) {
        await blockDomain(verdict.targetDomain);
      }
      // Le transfert vers l'hôte natif est centralisé dans raiseAlert
      // (voir setAlertForwarder ci-dessus) — plus besoin de l'appeler ici.
    })();
  },
  { urls: ['<all_urls>'] },
  ['requestBody'],
);

/** Concatène le corps de requête (formData + brut) en texte exploitable. */
function extractPayload(body: chrome.webRequest.WebRequestBody | null | undefined): string {
  if (!body) return '';
  const parts: string[] = [];
  if (body.formData) {
    for (const [k, vals] of Object.entries(body.formData)) {
      parts.push(k, ...(vals as string[]));
    }
  }
  if (body.raw) {
    const decoder = new TextDecoder('utf-8', { fatal: false });
    for (const chunk of body.raw) {
      if (chunk.bytes) {
        try {
          parts.push(decoder.decode(chunk.bytes));
        } catch {
          /* binaire non décodable — ignoré */
        }
      }
    }
  }
  return parts.join('\n');
}

// --- Routeur de messages runtime --------------------------------------------
chrome.runtime.onMessage.addListener((raw, _sender, sendResponse) => {
  const msg = raw as RuntimeMessage;
  handleMessage(msg)
    .then(sendResponse)
    .catch((err) => {
      log.error('Erreur handleMessage', err);
      sendResponse({ error: String(err) });
    });
  return true; // réponse asynchrone
});

async function handleMessage(msg: RuntimeMessage): Promise<unknown> {
  switch (msg.type) {
    case 'get-settings':
      return settingsCache;

    case 'page-info': {
      const host = getHostname(msg.pageUrl);
      const verdict = assessDomain(host);
      if (
        settingsCache.enabled &&
        settingsCache.blockPhishing &&
        verdict.phishing &&
        !isAllowlisted(getRegistrableDomain(host)) &&
        shouldAlert(`phishing:${host}`)
      ) {
        await raiseAlert({
          category: 'phishing',
          severity: verdict.severity,
          title: 'Site de phishing probable',
          description: verdict.reason,
          url: msg.pageUrl,
          domain: host,
          blocked: false, // bannière d'avertissement, pas blocage réseau
          details: { impersonates: verdict.impersonates },
        });
      }
      return { settings: settingsCache, phishing: verdict };
    }

    case 'oauth-consent': {
      if (!settingsCache.enabled || !settingsCache.analyzeOAuth) {
        return { assessed: false };
      }
      const assessment = assessOAuth(msg.provider, msg.scopes);
      if (
        assessment.flagged.length > 0 &&
        assessment.severity !== 'info' &&
        shouldAlert(`oauth:${msg.provider}:${msg.scopes.join(',')}`)
      ) {
        await raiseAlert({
          category: 'oauth',
          severity: assessment.severity,
          title: 'Autorisation OAuth sensible',
          description: assessment.summary,
          url: msg.pageUrl,
          domain: getHostname(msg.pageUrl),
          blocked: false,
          details: {
            provider: assessment.provider,
            flagged: assessment.flagged.map((f) => ({
              scope: f.scope,
              severity: f.risk.severity,
              reason: f.risk.reason,
            })),
          },
        });
      }
      return { assessed: true, assessment };
    }

    case 'token-access': {
      if (!settingsCache.enabled || !settingsCache.detectTokenAccess) {
        return { ok: true };
      }
      const host = getHostname(msg.pageUrl);
      if (shouldAlert(`token-access:${host}:${msg.event.api}`)) {
        await raiseAlert({
          category: 'token-access',
          severity: 'warning',
          title: 'Lecture de token détectée',
          description: `Un script a lu ${msg.event.api} sur ${host}.`,
          url: msg.pageUrl,
          domain: host,
          blocked: false,
          details: { api: msg.event.api, key: msg.event.key, stack: msg.event.stack },
        });
      }
      return { ok: true };
    }

    case 'beacon': {
      if (!settingsCache.enabled || !settingsCache.detectExfiltration) return { ok: true };
      const verdict = assessRequest(msg.pageUrl, msg.event.targetUrl, '');
      const looks = msg.event.looksLikeToken || verdict.exfiltration;
      if (looks && shouldAlert(`beacon:${getHostname(msg.pageUrl)}:${verdict.targetDomain}`)) {
        await raiseAlert({
          category: 'exfiltration',
          severity: 'warning',
          title: 'Balise sortante suspecte',
          description: `sendBeacon() vers ${verdict.targetDomain} avec un contenu de type token.`,
          url: msg.event.targetUrl,
          domain: verdict.targetDomain,
          blocked: false,
          details: { via: 'sendBeacon' },
        });
      }
      return { ok: true };
    }

    // --- Messages du popup / options ---
    case 'get-state':
      return getState();

    case 'set-settings': {
      const next = await setSettings(msg.settings);
      settingsCache = next;
      syncNativeHost();
      return next;
    }

    case 'clear-alerts':
      await clearAlerts();
      resetBadge();
      return { ok: true };

    case 'allow-domain': {
      const next = await setSettings({
        allowlist: Array.from(new Set([...settingsCache.allowlist, msg.domain])),
      });
      settingsCache = next;
      return next;
    }

    default:
      return { error: 'message inconnu' };
  }
}

// --- Commandes venant de l'app desktop (bonus) ------------------------------
nativeHost.setCommandHandler((cmd) => {
  log.warn('Action demandée par l\'app desktop:', cmd.type);
  // Garde-fou : on n'exécute les commandes que si l'utilisateur a activé le pont.
  if (!settingsCache.nativeMessagingEnabled) {
    log.warn('Commande desktop ignorée : pont désactivé.');
    return;
  }
  void handleDesktopCommand(cmd).catch((err) =>
    log.error('Échec d\'exécution de la commande desktop', cmd.type, err),
  );
});

// Nettoyage des règles dynamiques au démarrage du navigateur (état propre).
chrome.runtime.onStartup.addListener(() => {
  void clearDynamicRules();
  resetBadge();
});

log.info('Service worker prêt.');
