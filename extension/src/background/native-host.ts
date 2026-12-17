// Pont Native Messaging vers l'application desktop (phase bonus).
//
// Stub prudent : ne se connecte que si l'utilisateur a activé l'option ET si
// l'hôte natif est bien enregistré côté OS. Toute absence est silencieuse —
// l'extension fonctionne parfaitement sans l'app desktop.
import { log } from '../lib/logger.js';
import { Alert } from '../lib/types.js';

const HOST_NAME = 'com.tgp.desktop';

let port: chrome.runtime.Port | null = null;

export type DesktopCommand =
  | { type: 'lock-sessions'; reason: string }
  | { type: 'purge-cookies'; domain?: string };

type DesktopInbound = DesktopCommand;

/** Callback appelé quand l'app desktop demande une action à l'extension. */
let onCommand: ((cmd: DesktopCommand) => void) | null = null;

export function setCommandHandler(cb: (cmd: DesktopCommand) => void): void {
  onCommand = cb;
}

export function connect(): boolean {
  if (port) return true;
  try {
    port = chrome.runtime.connectNative(HOST_NAME);
    port.onMessage.addListener((msg: DesktopInbound) => {
      log.info('Commande desktop reçue:', msg);
      onCommand?.(msg);
    });
    port.onDisconnect.addListener(() => {
      log.warn('Hôte natif déconnecté:', chrome.runtime.lastError?.message);
      port = null;
    });
    log.info('Connecté à l\'hôte natif', HOST_NAME);
    return true;
  } catch (err) {
    log.warn('Hôte natif indisponible:', err);
    port = null;
    return false;
  }
}

export function disconnect(): void {
  port?.disconnect();
  port = null;
}

/** Transmet une alerte à l'app desktop (si connectée). */
export function reportAlert(alert: Alert): void {
  port?.postMessage({ type: 'alert', alert });
}

/** Transmet l'état de session courant (domaines actifs, etc.). */
export function reportSession(payload: Record<string, unknown>): void {
  port?.postMessage({ type: 'session', ...payload });
}
