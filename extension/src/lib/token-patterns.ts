// Reconnaissance de valeurs ressemblant à des tokens/secrets. Heuristique :
// l'objectif est de repérer un token qui part vers un tiers, pas de prouver
// qu'une chaîne EST un secret. Faux positifs/négatifs attendus.

export interface TokenMatch {
  kind: string;
  /** Valeur masquée (début…fin) pour l'affichage, jamais le token complet. */
  redacted: string;
}

interface Pattern {
  kind: string;
  re: RegExp;
}

const PATTERNS: Pattern[] = [
  // JWT : trois segments base64url séparés par des points.
  { kind: 'jwt', re: /\beyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\b/ },
  // Token Discord : <id base64>.<6 chars>.<27+ chars> (format historique).
  { kind: 'discord', re: /\b[A-Za-z0-9_-]{23,28}\.[A-Za-z0-9_-]{6}\.[A-Za-z0-9_-]{27,}\b/ },
  // Jeton bot Discord (préfixe mot de passe type MFA).
  { kind: 'discord-mfa', re: /\bmfa\.[A-Za-z0-9_-]{20,}\b/ },
  // GitHub tokens (ghp_, gho_, ghs_, github_pat_…).
  { kind: 'github', re: /\b(?:ghp|gho|ghu|ghs|ghr)_[A-Za-z0-9]{30,}\b/ },
  { kind: 'github-pat', re: /\bgithub_pat_[A-Za-z0-9_]{50,}\b/ },
  // Google OAuth access token.
  { kind: 'google-oauth', re: /\bya29\.[A-Za-z0-9_-]{20,}\b/ },
  // Clé API Google.
  { kind: 'google-api-key', re: /\bAIza[A-Za-z0-9_-]{30,}\b/ },
  // Slack tokens.
  { kind: 'slack', re: /\bxox[baprs]-[A-Za-z0-9-]{10,}\b/ },
  // Stripe secret key.
  { kind: 'stripe', re: /\b(?:sk|rk)_(?:live|test)_[A-Za-z0-9]{20,}\b/ },
  // AWS access key id.
  { kind: 'aws-akid', re: /\b(?:AKIA|ASIA)[A-Z0-9]{16}\b/ },
  // En-tête Authorization: Bearer.
  { kind: 'bearer', re: /\bBearer\s+[A-Za-z0-9._~+/-]{20,}=*\b/i },
];

// Détecteur générique : longue chaîne à forte entropie (base64/hex).
const GENERIC_HEX = /\b[a-f0-9]{32,}\b/i;
const GENERIC_B64 = /\b[A-Za-z0-9+/]{40,}={0,2}\b/;

function redact(value: string): string {
  if (value.length <= 10) return '•'.repeat(value.length);
  return `${value.slice(0, 4)}…${value.slice(-4)}`;
}

/** Entropie de Shannon par caractère (bits). */
export function shannonEntropy(s: string): number {
  if (!s) return 0;
  const freq: Record<string, number> = {};
  for (const ch of s) freq[ch] = (freq[ch] ?? 0) + 1;
  let h = 0;
  for (const c of Object.values(freq)) {
    const p = c / s.length;
    h -= p * Math.log2(p);
  }
  return h;
}

/** Première correspondance de token dans un texte, ou null. */
export function findToken(text: string): TokenMatch | null {
  if (!text) return null;
  for (const { kind, re } of PATTERNS) {
    const m = re.exec(text);
    if (m) return { kind, redacted: redact(m[0]) };
  }
  // Fallback générique : exige une entropie suffisante pour limiter le bruit.
  for (const re of [GENERIC_HEX, GENERIC_B64]) {
    const m = re.exec(text);
    if (m && shannonEntropy(m[0]) >= 3.5) {
      return { kind: 'high-entropy', redacted: redact(m[0]) };
    }
  }
  return null;
}

export function containsToken(text: string): boolean {
  return findToken(text) !== null;
}
