// Types et contrats partagés entre service worker, content scripts et UI.

export type Severity = 'info' | 'warning' | 'critical';

export type AlertCategory =
  | 'phishing'
  | 'exfiltration'
  | 'oauth'
  | 'token-access';

/** Une alerte de sécurité enregistrée et affichée à l'utilisateur. */
export interface Alert {
  id: string;
  category: AlertCategory;
  severity: Severity;
  title: string;
  description: string;
  /** URL ou domaine concerné. */
  url: string;
  domain: string;
  timestamp: number;
  /** Infos complémentaires spécifiques à la catégorie (sérialisables). */
  details?: Record<string, unknown>;
  /** L'action a-t-elle été bloquée (true) ou seulement signalée (false) ? */
  blocked: boolean;
}

/** Que faire quand une exfiltration probable est détectée. */
export type EnforcementMode = 'block' | 'warn';

export interface Settings {
  /** Interrupteur général de la protection. */
  enabled: boolean;
  blockPhishing: boolean;
  detectExfiltration: boolean;
  exfiltrationMode: EnforcementMode;
  analyzeOAuth: boolean;
  detectTokenAccess: boolean;
  /** Communication avec l'app desktop (phase bonus). */
  nativeMessagingEnabled: boolean;
  /** Domaines (eTLD+1) explicitement autorisés par l'utilisateur. */
  allowlist: string[];
}

export const DEFAULT_SETTINGS: Settings = {
  enabled: true,
  blockPhishing: true,
  detectExfiltration: true,
  exfiltrationMode: 'warn',
  analyzeOAuth: true,
  detectTokenAccess: true,
  nativeMessagingEnabled: false,
  allowlist: [],
};

export interface Stats {
  phishingBlocked: number;
  exfiltrationBlocked: number;
  oauthFlagged: number;
  tokenAccessDetected: number;
}

export const DEFAULT_STATS: Stats = {
  phishingBlocked: 0,
  exfiltrationBlocked: 0,
  oauthFlagged: 0,
  tokenAccessDetected: 0,
};

// --- Messages window: injected (MAIN) → content-script (ISOLATED) ----------
// Transitent par window.postMessage, donc marqués par une source dédiée.

export const TGP_WINDOW_SOURCE = 'tgp-injected';

export type InjectedEvent =
  | {
      source: typeof TGP_WINDOW_SOURCE;
      kind: 'token-read';
      api: 'cookie' | 'localStorage' | 'sessionStorage' | 'indexedDB';
      key?: string;
      /** Extrait de la pile d'appels, pour situer le script lecteur. */
      stack: string;
      ts: number;
    }
  | {
      source: typeof TGP_WINDOW_SOURCE;
      kind: 'beacon';
      /** URL destinataire d'un navigator.sendBeacon(). */
      targetUrl: string;
      /** Le payload contenait-il un motif de token ? */
      looksLikeToken: boolean;
      ts: number;
    };

// --- Messages runtime: content-script ↔ service worker ---------------------

export type ContentMessage =
  | { type: 'token-access'; event: Extract<InjectedEvent, { kind: 'token-read' }>; pageUrl: string }
  | { type: 'beacon'; event: Extract<InjectedEvent, { kind: 'beacon' }>; pageUrl: string }
  | { type: 'oauth-consent'; provider: string; scopes: string[]; pageUrl: string }
  | { type: 'get-settings' }
  | { type: 'page-info'; pageUrl: string };

export type PopupMessage =
  | { type: 'get-state' }
  | { type: 'set-settings'; settings: Partial<Settings> }
  | { type: 'clear-alerts' }
  | { type: 'allow-domain'; domain: string };

export type RuntimeMessage = ContentMessage | PopupMessage;

export interface ExtensionState {
  settings: Settings;
  stats: Stats;
  alerts: Alert[];
}

/**
 * État de « verrouillage des sessions » posé en réponse à une commande
 * `lock-sessions` venue de l'app desktop (pont Native Messaging, bonus).
 * Purement indicatif : sert de marquage d'état + base d'affichage UI.
 */
export interface LockState {
  locked: boolean;
  /** Raison fournie par l'app desktop. */
  reason: string;
  /** Horodatage (ms epoch) du dernier changement d'état. */
  timestamp: number;
}

export const DEFAULT_LOCK_STATE: LockState = {
  locked: false,
  reason: '',
  timestamp: 0,
};
