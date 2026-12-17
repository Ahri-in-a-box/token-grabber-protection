// Content script (monde ISOLATED).
//  - relaie vers le service worker les événements du script injecté (MAIN) ;
//  - interroge le SW sur le phishing et affiche une bannière d'avertissement ;
//  - détecte les écrans de consentement OAuth et transmet les scopes.
import {
  ContentMessage,
  InjectedEvent,
  Settings,
  TGP_WINDOW_SOURCE,
} from '../lib/types.js';
import { PhishingVerdict } from '../lib/phishing.js';
import { extractScopesFromUrl, identifyProvider } from '../lib/oauth.js';
import { sendToBackground } from '../lib/messaging.js';

const pageUrl = location.href;
let settings: Settings | null = null;

// --- Réception des événements du script injecté (window.postMessage) --------
window.addEventListener('message', (ev: MessageEvent) => {
  if (ev.source !== window) return;
  const data = ev.data as InjectedEvent | undefined;
  if (!data || data.source !== TGP_WINDOW_SOURCE) return;

  if (data.kind === 'token-read') {
    if (settings && !settings.detectTokenAccess) return;
    const msg: ContentMessage = { type: 'token-access', event: data, pageUrl };
    void sendToBackground(msg);
  } else if (data.kind === 'beacon') {
    if (settings && !settings.detectExfiltration) return;
    const msg: ContentMessage = { type: 'beacon', event: data, pageUrl };
    void sendToBackground(msg);
  }
});

// --- Analyse de la page au chargement ---------------------------------------
let analyzed = false;
async function analyzePage(): Promise<void> {
  if (analyzed) return;
  analyzed = true;
  // Seulement dans la frame principale pour la bannière.
  const isTop = window.top === window;

  const res = (await sendToBackground<{ settings: Settings; phishing: PhishingVerdict }>({
    type: 'page-info',
    pageUrl,
  })) ?? null;

  if (res) {
    settings = res.settings;
    if (
      isTop &&
      settings.enabled &&
      settings.blockPhishing &&
      res.phishing.phishing
    ) {
      renderPhishingBanner(res.phishing);
    }
  }

  // Détection OAuth (URL d'autorisation connue).
  if (settings?.enabled && settings.analyzeOAuth) {
    const provider = identifyProvider(pageUrl);
    if (provider) {
      const scopes = extractScopesFromUrl(pageUrl);
      if (scopes.length > 0) {
        const msg: ContentMessage = { type: 'oauth-consent', provider, scopes, pageUrl };
        void sendToBackground(msg);
      }
    }
  }
}

// --- Bannière d'avertissement (Shadow DOM, isolée du CSS de la page) --------
function renderPhishingBanner(verdict: PhishingVerdict): void {
  if (document.getElementById('tgp-phishing-host')) return;

  const host = document.createElement('div');
  host.id = 'tgp-phishing-host';
  host.style.cssText =
    'position:fixed;inset:0 0 auto 0;z-index:2147483647;pointer-events:none;';
  const shadow = host.attachShadow({ mode: 'closed' });

  const impersonates = verdict.impersonates ?? 'un service connu';
  shadow.innerHTML = `
    <style>
      :host { all: initial; }
      .bar {
        pointer-events: auto;
        font-family: system-ui, -apple-system, Segoe UI, Roboto, sans-serif;
        background: #b91c1c; color: #fff;
        padding: 14px 18px; display: flex; align-items: center; gap: 14px;
        box-shadow: 0 2px 12px rgba(0,0,0,.35);
      }
      .ico { font-size: 22px; }
      .txt { flex: 1; line-height: 1.35; font-size: 14px; }
      .txt b { font-size: 15px; }
      .small { opacity: .9; font-size: 12.5px; }
      button {
        pointer-events: auto; cursor: pointer; border: 0; border-radius: 6px;
        padding: 8px 14px; font-size: 13px; font-weight: 600;
      }
      .leave { background: #fff; color: #b91c1c; }
      .dismiss { background: transparent; color: #fff; text-decoration: underline; }
    </style>
    <div class="bar" role="alert">
      <div class="ico">🛑</div>
      <div class="txt">
        <b>Attention : ce site pourrait être frauduleux (phishing).</b><br>
        <span class="small">Il imite probablement « ${escapeHtml(impersonates)} ». Ne saisissez aucun identifiant ni mot de passe.</span>
      </div>
      <button class="leave">Quitter ce site</button>
      <button class="dismiss">Ignorer</button>
    </div>
  `;

  const leave = shadow.querySelector('.leave') as HTMLButtonElement;
  const dismiss = shadow.querySelector('.dismiss') as HTMLButtonElement;
  leave.addEventListener('click', () => {
    location.href = 'about:blank';
  });
  dismiss.addEventListener('click', () => host.remove());

  (document.documentElement || document.body).appendChild(host);
}

function escapeHtml(s: string): string {
  return s.replace(/[&<>"']/g, (c) =>
    ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]!,
  );
}

// Lance l'analyse dès que possible.
if (document.readyState === 'loading') {
  document.addEventListener('DOMContentLoaded', () => void analyzePage(), { once: true });
  // On tente aussi tout de suite (le SW répond même sans DOM complet).
  void analyzePage();
} else {
  void analyzePage();
}
