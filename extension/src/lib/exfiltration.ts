// Détection d'exfiltration de tokens dans les requêtes sortantes.
//
// Le contenu est inspecté EN CLAIR : on travaille à l'intérieur du navigateur,
// avant le chiffrement TLS (hooks in-page et webRequest.onBeforeRequest).
//
// Deux heuristiques complémentaires :
//   (A) Cross-site       : un token part vers un domaine enregistrable tiers.
//   (B) Kind-mismatch    : un token *reconnaissable* (Discord, GitHub, Google…)
//                          part vers un domaine qui n'est pas le sien — même en
//                          same-origin. Attrape le cas « page piégée qui possède
//                          déjà un token tiers et le POST vers elle-même ».
//
// Limites assumées : un token obfusqué/chiffré avant envoi, ou exfiltré par un
// canal caché (DNS, WebSocket binaire), peut passer. C'est de l'heuristique.

import { findToken, TokenMatch } from './token-patterns.js';
import { getRegistrableDomain } from './url.js';
import { Severity } from './types.js';

export interface ExfilVerdict {
  exfiltration: boolean;
  severity: Severity;
  /** 'cross-site' | 'kind-mismatch' | null */
  rule: 'cross-site' | 'kind-mismatch' | null;
  token?: TokenMatch;
  targetDomain: string;
  reason: string;
}

// Domaine « maison » attendu pour chaque type de token reconnu. Un token de ce
// type partant ailleurs est suspect, même same-origin.
const TOKEN_HOME_DOMAINS: Record<string, string[]> = {
  discord: ['discord.com', 'discordapp.com'],
  'discord-mfa': ['discord.com', 'discordapp.com'],
  github: ['github.com'],
  'github-pat': ['github.com'],
  'google-oauth': ['google.com', 'googleapis.com'],
  'google-api-key': ['google.com', 'googleapis.com'],
  slack: ['slack.com'],
  stripe: ['stripe.com'],
};

function noExfil(targetDomain: string): ExfilVerdict {
  return {
    exfiltration: false,
    severity: 'info',
    rule: null,
    targetDomain,
    reason: 'Aucun token détecté dans la requête sortante.',
  };
}

/**
 * Analyse une requête sortante.
 * @param pageUrl   URL de la page/onglet à l'origine de la requête.
 * @param targetUrl URL destinataire de la requête.
 * @param payload   Corps + query string concaténés (texte en clair).
 */
export function assessRequest(
  pageUrl: string,
  targetUrl: string,
  payload: string,
): ExfilVerdict {
  const targetDomain = getRegistrableDomain(targetUrl);

  // Cherche aussi le token dans l'URL cible elle-même (exfil par query string).
  const haystack = `${targetUrl}\n${payload}`;
  const token = findToken(haystack);
  if (!token) return noExfil(targetDomain);

  const pageDomain = getRegistrableDomain(pageUrl);
  const crossSite = pageDomain !== '' && targetDomain !== '' && pageDomain !== targetDomain;

  // (B) Kind-mismatch : token typé qui s'éloigne de son domaine maison.
  const home = TOKEN_HOME_DOMAINS[token.kind];
  if (home && !home.includes(targetDomain)) {
    return {
      exfiltration: true,
      severity: 'critical',
      rule: 'kind-mismatch',
      token,
      targetDomain,
      reason: `Un token de type « ${token.kind} » (${token.redacted}) est envoyé vers « ${targetDomain} », qui n'est pas son domaine légitime.`,
    };
  }

  // (A) Cross-site : token quelconque vers un domaine tiers.
  if (crossSite) {
    return {
      exfiltration: true,
      severity: token.kind === 'high-entropy' ? 'warning' : 'critical',
      rule: 'cross-site',
      token,
      targetDomain,
      reason: `Un token (${token.redacted}) quitte « ${pageDomain} » vers le domaine tiers « ${targetDomain} ».`,
    };
  }

  // Same-origin, token non typé → on ne crie pas au loup (cf. réponse au
  // modèle de menace : envoyer son propre token à son propre serveur n'est pas
  // un vol). On signale en info pour la télémétrie seulement.
  return {
    exfiltration: false,
    severity: 'info',
    rule: null,
    token,
    targetDomain,
    reason: 'Token envoyé en same-origin vers un domaine non typé (non concluant).',
  };
}
