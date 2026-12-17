// Fabrique et diffuse les alertes : journal, statistiques, notification système,
// badge de l'icône.
import { addAlert, bumpStat } from '../lib/storage.js';
import { Alert, AlertCategory, Severity, Stats } from '../lib/types.js';
import { log } from '../lib/logger.js';

const STAT_BY_CATEGORY: Record<AlertCategory, keyof Stats> = {
  phishing: 'phishingBlocked',
  exfiltration: 'exfiltrationBlocked',
  oauth: 'oauthFlagged',
  'token-access': 'tokenAccessDetected',
};

let sessionCount = 0;

function updateBadge(): void {
  const text = sessionCount > 99 ? '99+' : String(sessionCount);
  chrome.action.setBadgeBackgroundColor({ color: '#dc2626' });
  chrome.action.setBadgeText({ text: sessionCount === 0 ? '' : text });
}

function notify(alert: Alert): void {
  if (alert.severity === 'info') return;
  const emoji = alert.severity === 'critical' ? '🛑' : '⚠️';
  chrome.notifications.create(alert.id, {
    type: 'basic',
    iconUrl: chrome.runtime.getURL('icons/icon-128.png'),
    title: `${emoji} ${alert.title}`,
    message: alert.description,
    priority: alert.severity === 'critical' ? 2 : 1,
  });
}

export interface RaiseAlertInput {
  category: AlertCategory;
  severity: Severity;
  title: string;
  description: string;
  url: string;
  domain: string;
  blocked: boolean;
  details?: Record<string, unknown>;
}

export async function raiseAlert(input: RaiseAlertInput): Promise<Alert> {
  const alert: Alert = {
    id: `${input.category}-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`,
    timestamp: Date.now(),
    ...input,
  };
  await addAlert(alert);
  await bumpStat(STAT_BY_CATEGORY[input.category]);
  sessionCount += 1;
  updateBadge();
  notify(alert);
  log.info('Alerte', alert.severity, alert.category, '→', alert.title);
  return alert;
}

export function resetBadge(): void {
  sessionCount = 0;
  updateBadge();
}
