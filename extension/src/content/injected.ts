// Script injecté dans le MONDE MAIN (contexte JS de la page).
//
// ⚠️ COUCHE « BEST-EFFORT / DÉTECTION », PAS UN BLOCAGE.
// Ce script tourne dans le même monde que l'attaquant : un script malveillant
// peut le contourner (getter natif « propre » via une iframe same-origin,
// relecture du descripteur d'origine, etc.). Son but n'est PAS d'empêcher un
// site de lire ses propres tokens (le same-origin l'autorise, c'est voulu),
// mais de REPÉRER une lecture suspecte — typiquement par un script tiers
// injecté (XSS, dépendance compromise) — et de la signaler.
//
// Pour limiter le bruit : on ne signale une lecture que si la valeur ressemble
// à un token, et on dédoublonne par signature de pile d'appels.
import { containsToken } from '../lib/token-patterns.js';
import { InjectedEvent, TGP_WINDOW_SOURCE } from '../lib/types.js';

(() => {
  const seenStacks = new Set<string>();
  let reportBudget = 50; // plafond anti-flood par page

  function callerStack(): string {
    const raw = new Error().stack ?? '';
    // Retire les premières lignes (ce fichier) pour pointer le vrai appelant.
    const lines = raw.split('\n').slice(3, 7);
    return lines.map((l) => l.trim()).join(' | ');
  }

  function emit(event: InjectedEvent): void {
    if (reportBudget <= 0) return;
    const sig = `${event.kind}:${'api' in event ? event.api : ''}:${'stack' in event ? event.stack : ''}`;
    if (seenStacks.has(sig)) return;
    seenStacks.add(sig);
    reportBudget -= 1;
    window.postMessage(event, window.location.origin || '*');
  }

  // --- Hook document.cookie (getter) ----------------------------------------
  try {
    const desc = Object.getOwnPropertyDescriptor(Document.prototype, 'cookie');
    if (desc?.get && desc.configurable) {
      const origGet = desc.get;
      Object.defineProperty(Document.prototype, 'cookie', {
        configurable: true,
        enumerable: desc.enumerable,
        get(this: Document) {
          const value = origGet.call(this);
          if (typeof value === 'string' && containsToken(value)) {
            emit({
              source: TGP_WINDOW_SOURCE,
              kind: 'token-read',
              api: 'cookie',
              stack: callerStack(),
              ts: Date.now(),
            });
          }
          return value;
        },
        set: desc.set
          ? function (this: Document, v: string) {
              return desc.set!.call(this, v);
            }
          : undefined,
      });
    }
  } catch {
    /* environnement verrouillé — on abandonne silencieusement ce hook */
  }

  // --- Hook Storage.prototype.getItem (localStorage / sessionStorage) --------
  try {
    const origGetItem = Storage.prototype.getItem;
    const KEY_HINT = /token|auth|session|jwt|secret|bearer|access|refresh|credential/i;
    Storage.prototype.getItem = function (this: Storage, key: string) {
      const value = origGetItem.call(this, key);
      const suspicious =
        (typeof value === 'string' && containsToken(value)) || KEY_HINT.test(key);
      if (value != null && suspicious) {
        const api = this === window.sessionStorage ? 'sessionStorage' : 'localStorage';
        emit({
          source: TGP_WINDOW_SOURCE,
          kind: 'token-read',
          api,
          key,
          stack: callerStack(),
          ts: Date.now(),
        });
      }
      return value;
    };
  } catch {
    /* ignoré */
  }

  // --- Hook navigator.sendBeacon (exfil discrète) ---------------------------
  try {
    const origBeacon = navigator.sendBeacon?.bind(navigator);
    if (origBeacon) {
      navigator.sendBeacon = function (url: string | URL, data?: BodyInit | null): boolean {
        try {
          let looks = false;
          if (typeof data === 'string') looks = containsToken(data);
          emit({
            source: TGP_WINDOW_SOURCE,
            kind: 'beacon',
            targetUrl: String(url),
            looksLikeToken: looks,
            ts: Date.now(),
          });
        } catch {
          /* ignoré */
        }
        return origBeacon(url, data);
      };
    }
  } catch {
    /* ignoré */
  }
})();
