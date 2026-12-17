// Logique du popup : affiche l'état, les statistiques et les alertes récentes ;
// permet d'activer/désactiver la protection et d'ouvrir les réglages.
import { sendToBackground } from '../lib/messaging.js';
import { Alert, ExtensionState } from '../lib/types.js';

const $ = <T extends HTMLElement = HTMLElement>(id: string): T =>
  document.getElementById(id) as T;

function timeAgo(ts: number): string {
  const s = Math.floor((Date.now() - ts) / 1000);
  if (s < 60) return `il y a ${s}s`;
  const m = Math.floor(s / 60);
  if (m < 60) return `il y a ${m}min`;
  const h = Math.floor(m / 60);
  if (h < 24) return `il y a ${h}h`;
  return new Date(ts).toLocaleDateString('fr-FR');
}

const CATEGORY_LABEL: Record<Alert['category'], string> = {
  phishing: 'Phishing',
  exfiltration: 'Exfiltration',
  oauth: 'OAuth',
  'token-access': 'Lecture token',
};

function renderAlert(a: Alert): HTMLLIElement {
  const li = document.createElement('li');
  li.className = `alert ${a.severity}`;
  const tag = a.blocked
    ? '<span class="a-tag blocked">Bloqué</span>'
    : `<span class="a-tag">${CATEGORY_LABEL[a.category]}</span>`;
  li.innerHTML = `
    <div class="a-top">
      <span class="a-title"></span>
      <span class="a-time">${timeAgo(a.timestamp)}</span>
    </div>
    <div class="a-desc"></div>
    ${tag}
  `;
  (li.querySelector('.a-title') as HTMLElement).textContent = a.title;
  (li.querySelector('.a-desc') as HTMLElement).textContent = a.description;
  return li;
}

function render(state: ExtensionState): void {
  const { settings, stats, alerts } = state;

  ($('toggle-enabled') as HTMLInputElement).checked = settings.enabled;
  const status = $('status');
  status.classList.toggle('off', !settings.enabled);
  $('status-text').textContent = settings.enabled
    ? 'Protection active'
    : 'Protection désactivée';

  $('stat-phishing').textContent = String(stats.phishingBlocked);
  $('stat-exfil').textContent = String(stats.exfiltrationBlocked);
  $('stat-oauth').textContent = String(stats.oauthFlagged);
  $('stat-token').textContent = String(stats.tokenAccessDetected);

  const list = $('alerts');
  list.innerHTML = '';
  if (alerts.length === 0) {
    $('no-alerts').hidden = false;
  } else {
    $('no-alerts').hidden = true;
    for (const a of alerts.slice(0, 50)) list.appendChild(renderAlert(a));
  }
}

async function refresh(): Promise<void> {
  const state = await sendToBackground<ExtensionState>({ type: 'get-state' });
  render(state);
}

$('toggle-enabled').addEventListener('change', async (e) => {
  const enabled = (e.target as HTMLInputElement).checked;
  await sendToBackground({ type: 'set-settings', settings: { enabled } });
  await refresh();
});

$('clear-alerts').addEventListener('click', async () => {
  await sendToBackground({ type: 'clear-alerts' });
  await refresh();
});

$('open-options').addEventListener('click', () => {
  chrome.runtime.openOptionsPage();
});

void refresh();
