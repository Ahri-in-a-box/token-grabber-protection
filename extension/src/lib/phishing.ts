// Détection de phishing par analyse du domaine : sosies (typosquat /
// homoglyphes) et marques connues embarquées dans un domaine tiers.
import { PROTECTED_DOMAINS } from '../data/protected-domains.js';
import {
  getRegistrableDomain,
  levenshtein,
  normalizeHomoglyphs,
} from './url.js';
import { Severity } from './types.js';

export interface PhishingVerdict {
  phishing: boolean;
  severity: Severity;
  /** Marque/domaine légitime imité. */
  impersonates?: string;
  reason: string;
}

// Mots-clés de marque extraits des domaines protégés (label principal).
const BRAND_KEYWORDS = Array.from(
  new Set(
    PROTECTED_DOMAINS.map((d) => getRegistrableDomain(d).split('.')[0]).filter(
      (k) => k.length >= 4,
    ),
  ),
);

const SAFE = (): PhishingVerdict => ({
  phishing: false,
  severity: 'info',
  reason: 'Aucun indice de phishing.',
});

export function assessDomain(hostname: string): PhishingVerdict {
  const host = hostname.toLowerCase();
  if (!host) return SAFE();

  const registrable = getRegistrableDomain(host);
  const mainLabel = registrable.split('.')[0];

  // 1) Domaine légitime exact → sûr (y compris sous-domaines).
  if (PROTECTED_DOMAINS.some((d) => registrable === getRegistrableDomain(d))) {
    return SAFE();
  }

  const normMain = normalizeHomoglyphs(mainLabel);

  // 2) Sosie : label principal très proche d'une marque.
  for (const brand of BRAND_KEYWORDS) {
    // 2a) Homoglyphe pur : après normalisation, le label EST la marque, mais
    //     l'original diffère (ex. « faceb00k », « аpple » en cyrillique).
    if (normMain === brand && mainLabel !== brand) {
      return {
        phishing: true,
        severity: 'critical',
        impersonates: brand,
        reason: `Domaine « ${host} » imite « ${brand} » par substitution de caractères (homoglyphe).`,
      };
    }
    // 2b) Typosquat : distance d'édition faible (ex. « gooogle », « payypal »).
    const dist = levenshtein(normMain, brand);
    const threshold = brand.length >= 7 ? 2 : 1;
    if (dist > 0 && dist <= threshold) {
      return {
        phishing: true,
        severity: 'critical',
        impersonates: brand,
        reason: `Domaine « ${host} » visuellement proche de « ${brand} » (sosie probable).`,
      };
    }
  }

  // 3) Marque embarquée : une marque apparaît comme segment distinct du domaine
  //    (séparé par . - _) alors que le domaine enregistrable n'est pas le sien.
  //    Attrape « discord-nitro.com », « paypal-secure.net », « apple.evil.com ».
  const tokens = normalizeHomoglyphs(host).split(/[.\-_]+/);
  for (const brand of BRAND_KEYWORDS) {
    if (tokens.includes(brand)) {
      return {
        phishing: true,
        severity: 'warning',
        impersonates: brand,
        reason: `La marque « ${brand} » apparaît dans « ${host} » alors que le domaine réel est « ${registrable} ».`,
      };
    }
  }

  return SAFE();
}
