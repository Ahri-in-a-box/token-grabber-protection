// Analyse d'une demande de consentement OAuth : extraction des scopes et
// évaluation du risque global.
import { assessScope, RiskyScope } from '../data/oauth-scopes.js';
import { OAUTH_AUTHORIZE_URLS } from '../data/protected-domains.js';
import { Severity } from './types.js';

export interface OAuthAssessment {
  provider: string;
  scopes: string[];
  flagged: { scope: string; risk: RiskyScope }[];
  severity: Severity;
  summary: string;
}

const SEVERITY_ORDER: Record<Severity, number> = {
  info: 0,
  warning: 1,
  critical: 2,
};

/** Identifie le fournisseur OAuth d'après l'URL, ou null si ce n'en est pas une. */
export function identifyProvider(url: string): string | null {
  for (const { provider, match } of OAUTH_AUTHORIZE_URLS) {
    if (match.test(url)) return provider;
  }
  return null;
}

/** Extrait les scopes d'une URL d'autorisation (?scope=... séparé par espace/+/virgule). */
export function extractScopesFromUrl(url: string): string[] {
  try {
    const u = new URL(url);
    const raw = u.searchParams.get('scope') ?? u.searchParams.get('scopes');
    if (!raw) return [];
    return raw
      .split(/[\s,+]+/)
      .map((s) => s.trim())
      .filter(Boolean);
  } catch {
    return [];
  }
}

export function assessOAuth(provider: string, scopes: string[]): OAuthAssessment {
  const flagged: { scope: string; risk: RiskyScope }[] = [];
  let severity: Severity = 'info';

  for (const scope of scopes) {
    const risk = assessScope(scope);
    if (risk) {
      flagged.push({ scope, risk });
      if (SEVERITY_ORDER[risk.severity] > SEVERITY_ORDER[severity]) {
        severity = risk.severity;
      }
    }
  }

  const criticalCount = flagged.filter((f) => f.risk.severity === 'critical').length;
  let summary: string;
  if (criticalCount > 0) {
    summary = `${criticalCount} autorisation(s) à haut risque demandée(s) par une application via ${provider}.`;
  } else if (flagged.some((f) => f.risk.severity === 'warning')) {
    summary = `Autorisations sensibles demandées via ${provider}.`;
  } else {
    summary = `Demande d'autorisation ${provider} de faible risque.`;
  }

  return { provider, scopes, flagged, severity, summary };
}
