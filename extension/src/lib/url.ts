// Utilitaires de domaine : extraction eTLD+1 (approximative, sans Public Suffix
// List complète) et comparaison pour la détection de sosies (lookalike).

// Petit ensemble de suffixes à deux niveaux fréquents, pour éviter de confondre
// « example.co.uk » avec « co.uk ». Pas exhaustif — suffisant pour nos besoins.
const TWO_LEVEL_TLDS = new Set([
  'co.uk', 'org.uk', 'gov.uk', 'ac.uk', 'co.jp', 'co.kr', 'co.nz', 'co.za',
  'com.au', 'com.br', 'com.cn', 'com.mx', 'com.tr', 'com.ar', 'com.sg',
  'net.au', 'org.au', 'gov.au',
]);

export function getHostname(url: string): string {
  try {
    return new URL(url).hostname.toLowerCase();
  } catch {
    return '';
  }
}

/** Renvoie le domaine enregistrable (eTLD+1), p.ex. a.b.example.co.uk → example.co.uk. */
export function getRegistrableDomain(hostnameOrUrl: string): string {
  let host = hostnameOrUrl;
  if (host.includes('://')) host = getHostname(host);
  host = host.replace(/\.$/, '').toLowerCase();
  const labels = host.split('.');
  if (labels.length <= 2) return host;

  const lastTwo = labels.slice(-2).join('.');
  if (TWO_LEVEL_TLDS.has(lastTwo)) {
    return labels.slice(-3).join('.');
  }
  return lastTwo;
}

export function sameRegistrableDomain(a: string, b: string): boolean {
  return getRegistrableDomain(a) === getRegistrableDomain(b) &&
    getRegistrableDomain(a) !== '';
}

/** Distance de Levenshtein (plafonnée implicitement par la longueur). */
export function levenshtein(a: string, b: string): number {
  const m = a.length;
  const n = b.length;
  if (m === 0) return n;
  if (n === 0) return m;
  let prev = new Array(n + 1);
  let curr = new Array(n + 1);
  for (let j = 0; j <= n; j++) prev[j] = j;
  for (let i = 1; i <= m; i++) {
    curr[0] = i;
    for (let j = 1; j <= n; j++) {
      const cost = a[i - 1] === b[j - 1] ? 0 : 1;
      curr[j] = Math.min(prev[j] + 1, curr[j - 1] + 1, prev[j - 1] + cost);
    }
    [prev, curr] = [curr, prev];
  }
  return prev[n];
}

/**
 * Détecte les substitutions homoglyphes/typosquat courantes en normalisant
 * les caractères trompeurs vers leur équivalent latin.
 */
export function normalizeHomoglyphs(s: string): string {
  const map: Record<string, string> = {
    '0': 'o', '1': 'l', '3': 'e', '4': 'a', '5': 's', '7': 't',
    'rn': 'm', 'vv': 'w',
    'а': 'a', 'е': 'e', 'о': 'o', 'р': 'p', 'с': 'c', 'х': 'x', 'ѕ': 's',
    'і': 'i', 'ԁ': 'd', 'ɡ': 'g', 'ï': 'i',
  };
  let out = s.toLowerCase();
  for (const [from, to] of Object.entries(map)) {
    out = out.split(from).join(to);
  }
  return out;
}
