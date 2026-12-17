// Aides de messagerie typées au-dessus de chrome.runtime / chrome.tabs.
import { RuntimeMessage } from './types.js';

/** Envoie un message au service worker et renvoie sa réponse. */
export async function sendToBackground<R = unknown>(
  message: RuntimeMessage,
): Promise<R> {
  return chrome.runtime.sendMessage(message) as Promise<R>;
}

/** Envoie un message à un onglet précis (vers son content script). */
export async function sendToTab<R = unknown>(
  tabId: number,
  message: unknown,
): Promise<R | undefined> {
  try {
    return (await chrome.tabs.sendMessage(tabId, message)) as R;
  } catch {
    // Pas de content script dans cet onglet (page interne, etc.).
    return undefined;
  }
}
