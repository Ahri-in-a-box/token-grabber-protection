// Accès typé à chrome.storage.local : réglages, statistiques, journal d'alertes.
import {
  Alert,
  DEFAULT_LOCK_STATE,
  DEFAULT_SETTINGS,
  DEFAULT_STATS,
  ExtensionState,
  LockState,
  Settings,
  Stats,
} from './types.js';

const KEYS = {
  settings: 'settings',
  stats: 'stats',
  alerts: 'alerts',
  lock: 'lock',
} as const;

const MAX_ALERTS = 200;

export async function getSettings(): Promise<Settings> {
  const res = await chrome.storage.local.get(KEYS.settings);
  return { ...DEFAULT_SETTINGS, ...(res[KEYS.settings] as Partial<Settings> | undefined) };
}

export async function setSettings(patch: Partial<Settings>): Promise<Settings> {
  const current = await getSettings();
  const next = { ...current, ...patch };
  await chrome.storage.local.set({ [KEYS.settings]: next });
  return next;
}

export async function getStats(): Promise<Stats> {
  const res = await chrome.storage.local.get(KEYS.stats);
  return { ...DEFAULT_STATS, ...(res[KEYS.stats] as Partial<Stats> | undefined) };
}

export async function bumpStat(key: keyof Stats, by = 1): Promise<void> {
  const stats = await getStats();
  stats[key] += by;
  await chrome.storage.local.set({ [KEYS.stats]: stats });
}

export async function getAlerts(): Promise<Alert[]> {
  const res = await chrome.storage.local.get(KEYS.alerts);
  return (res[KEYS.alerts] as Alert[] | undefined) ?? [];
}

export async function addAlert(alert: Alert): Promise<void> {
  const alerts = await getAlerts();
  alerts.unshift(alert);
  if (alerts.length > MAX_ALERTS) alerts.length = MAX_ALERTS;
  await chrome.storage.local.set({ [KEYS.alerts]: alerts });
}

export async function clearAlerts(): Promise<void> {
  await chrome.storage.local.set({ [KEYS.alerts]: [] });
}

export async function getLockState(): Promise<LockState> {
  const res = await chrome.storage.local.get(KEYS.lock);
  return { ...DEFAULT_LOCK_STATE, ...(res[KEYS.lock] as Partial<LockState> | undefined) };
}

export async function setLockState(patch: Partial<LockState>): Promise<LockState> {
  const current = await getLockState();
  const next = { ...current, ...patch, timestamp: Date.now() };
  await chrome.storage.local.set({ [KEYS.lock]: next });
  return next;
}

export async function getState(): Promise<ExtensionState> {
  const [settings, stats, alerts] = await Promise.all([
    getSettings(),
    getStats(),
    getAlerts(),
  ]);
  return { settings, stats, alerts };
}

/** S'abonne aux changements d'une clé de storage.local. */
export function onStorageChanged(
  cb: (changes: Record<string, chrome.storage.StorageChange>) => void,
): void {
  chrome.storage.local.onChanged.addListener(cb);
}
