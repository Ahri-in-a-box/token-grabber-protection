// Exécution réelle des commandes reçues de l'app desktop via le pont Native
// Messaging (bonus). Ces actions sont PUISSANTES : elles ne doivent être câblées
// que lorsque l'utilisateur a activé `nativeMessagingEnabled`, et l'hôte natif
// n'accepte que l'ID d'extension épinglé (voir docs/native-messaging.md).
import { setLockState } from '../lib/storage.js';
import { getRegistrableDomain } from '../lib/url.js';
import { log } from '../lib/logger.js';
import { raiseAlert } from './alerts.js';
import type { DesktopCommand } from './native-host.js';

/** Reconstruit l'URL d'un cookie pour pouvoir le supprimer. */
function cookieUrl(cookie: chrome.cookies.Cookie): string {
  const host = cookie.domain.startsWith('.') ? cookie.domain.slice(1) : cookie.domain;
  const scheme = cookie.secure ? 'https' : 'http';
  return `${scheme}://${host}${cookie.path}`;
}

async function removeCookies(
  cookies: chrome.cookies.Cookie[],
): Promise<number> {
  let removed = 0;
  for (const c of cookies) {
    try {
      await chrome.cookies.remove({ url: cookieUrl(c), name: c.name, storeId: c.storeId });
      removed += 1;
    } catch (err) {
      log.warn('Suppression de cookie échouée', c.name, c.domain, err);
    }
  }
  return removed;
}

/** Domaine (eTLD+1) de l'onglet actif, ou null si indéterminé. */
async function activeTabDomain(): Promise<string | null> {
  try {
    const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
    if (!tab?.url) return null;
    const dom = getRegistrableDomain(tab.url);
    return dom || null;
  } catch {
    return null;
  }
}

/**
 * Purge de cookies.
 *  - `domain` fourni : supprime TOUS les cookies de ce domaine (et sous-domaines)
 *    — action ciblée, voulue, en réponse à une alerte précise.
 *  - `domain` absent : comportement CONSERVATEUR et documenté. On refuse une purge
 *    globale (trop destructrice) ; on se limite aux cookies de SESSION
 *    (sans date d'expiration) de l'onglet actif. Si aucun onglet exploitable,
 *    on ne touche à rien.
 */
export async function purgeCookies(domain?: string): Promise<{ removed: number; scope: string }> {
  if (domain) {
    const cookies = await chrome.cookies.getAll({ domain });
    const removed = await removeCookies(cookies);
    const scope = `domaine ${domain} (${cookies.length} cookie(s))`;
    log.warn(`purge-cookies: ${removed} supprimé(s) — ${scope}`);
    return { removed, scope };
  }

  const dom = await activeTabDomain();
  if (!dom) {
    log.warn('purge-cookies sans domaine et sans onglet actif exploitable : aucune action.');
    return { removed: 0, scope: 'aucun (pas de domaine ni onglet actif)' };
  }
  const all = await chrome.cookies.getAll({ domain: dom });
  const sessionCookies = all.filter((c) => c.session); // sans date d'expiration
  const removed = await removeCookies(sessionCookies);
  const scope = `cookies de session de l'onglet actif (${dom})`;
  log.warn(`purge-cookies conservatrice: ${removed} supprimé(s) — ${scope}`);
  return { removed, scope };
}

/**
 * Verrouillage des sessions. Comportement conservateur, NON destructeur :
 * on pose un marquage d'état « verrouillé » (consultable par l'UI) et on lève
 * une alerte critique + notification. On NE purge PAS automatiquement les
 * cookies ici : la purge reste une commande explicite distincte.
 */
export async function lockSessions(reason: string): Promise<void> {
  await setLockState({ locked: true, reason });
  log.warn('lock-sessions:', reason);
  await raiseAlert({
    category: 'exfiltration',
    severity: 'critical',
    title: 'Sessions verrouillées (app desktop)',
    description:
      `L'app desktop a demandé un verrouillage préventif des sessions. Raison : ${reason}`,
    url: '',
    domain: '',
    blocked: true,
    details: { source: 'desktop', command: 'lock-sessions', reason },
  });
}

/** Aiguille une commande desktop vers son exécution réelle. */
export async function handleDesktopCommand(cmd: DesktopCommand): Promise<void> {
  switch (cmd.type) {
    case 'purge-cookies': {
      const { removed, scope } = await purgeCookies(cmd.domain);
      await raiseAlert({
        category: 'exfiltration',
        severity: 'warning',
        title: 'Cookies purgés (app desktop)',
        description: `Purge demandée par l'app desktop : ${removed} cookie(s) supprimé(s) — ${scope}.`,
        url: '',
        domain: cmd.domain ?? '',
        blocked: true,
        details: { source: 'desktop', command: 'purge-cookies', removed, scope },
      });
      return;
    }
    case 'lock-sessions':
      await lockSessions(cmd.reason);
      return;
  }
}
