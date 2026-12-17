// Logique de la page d'options : lit/écrit les réglages, gère la liste blanche.
import { sendToBackground } from '../lib/messaging.js';
import { Settings } from '../lib/types.js';
import { getRegistrableDomain } from '../lib/url.js';

let settings: Settings;

function showSaved(): void {
  const el = document.getElementById('saved')!;
  el.classList.add('show');
  setTimeout(() => el.classList.remove('show'), 1200);
}

async function save(patch: Partial<Settings>): Promise<void> {
  settings = await sendToBackground<Settings>({ type: 'set-settings', settings: patch });
  showSaved();
}

function bindControls(): void {
  document.querySelectorAll<HTMLElement>('[data-setting]').forEach((el) => {
    const key = el.dataset.setting as keyof Settings;

    if (el instanceof HTMLInputElement && el.type === 'checkbox') {
      el.checked = Boolean(settings[key]);
      el.addEventListener('change', () => void save({ [key]: el.checked } as Partial<Settings>));
    } else if (el instanceof HTMLSelectElement) {
      el.value = String(settings[key]);
      el.addEventListener('change', () => void save({ [key]: el.value } as Partial<Settings>));
    }
  });
}

function renderAllowlist(): void {
  const ul = document.getElementById('allowlist')!;
  ul.innerHTML = '';
  for (const domain of settings.allowlist) {
    const li = document.createElement('li');
    const span = document.createElement('span');
    span.textContent = domain;
    const btn = document.createElement('button');
    btn.textContent = 'Retirer';
    btn.addEventListener('click', async () => {
      await save({ allowlist: settings.allowlist.filter((d) => d !== domain) });
      renderAllowlist();
    });
    li.append(span, btn);
    ul.appendChild(li);
  }
}

function bindAllowlist(): void {
  const input = document.getElementById('allow-input') as HTMLInputElement;
  const add = async () => {
    const domain = getRegistrableDomain(input.value.trim());
    if (!domain) return;
    if (!settings.allowlist.includes(domain)) {
      await save({ allowlist: [...settings.allowlist, domain] });
      renderAllowlist();
    }
    input.value = '';
  };
  document.getElementById('allow-add-btn')!.addEventListener('click', () => void add());
  input.addEventListener('keydown', (e) => {
    if (e.key === 'Enter') void add();
  });
}

async function init(): Promise<void> {
  settings = await sendToBackground<Settings>({ type: 'get-settings' });
  bindControls();
  renderAllowlist();
  bindAllowlist();
}

void init();
