// Catalogue de scopes OAuth jugés sensibles, avec explication en clair.
// Un scope présent ici fait monter le niveau de risque d'une demande d'accès.

import { Severity } from '../lib/types.js';

export interface RiskyScope {
  /** Fragment recherché dans la valeur du scope (insensible à la casse). */
  match: string;
  severity: Severity;
  /** Explication montrée à l'utilisateur. */
  reason: string;
}

export const RISKY_SCOPES: RiskyScope[] = [
  // Google
  { match: 'mail.google.com', severity: 'critical', reason: 'Accès complet à votre boîte Gmail (lecture + envoi + suppression).' },
  { match: 'gmail.modify', severity: 'critical', reason: 'Modification et suppression de vos e-mails.' },
  { match: 'gmail.send', severity: 'warning', reason: 'Envoi d\'e-mails en votre nom.' },
  { match: 'drive', severity: 'critical', reason: 'Accès à vos fichiers Google Drive.' },
  { match: 'contacts', severity: 'warning', reason: 'Accès à vos contacts.' },
  { match: 'calendar', severity: 'warning', reason: 'Accès à votre agenda.' },
  // Microsoft / Graph
  { match: 'mail.readwrite', severity: 'critical', reason: 'Lecture et modification de tous vos e-mails.' },
  { match: 'files.readwrite.all', severity: 'critical', reason: 'Accès à tous vos fichiers OneDrive/SharePoint.' },
  { match: 'offline_access', severity: 'warning', reason: 'Accès persistant même quand vous êtes déconnecté (refresh token).' },
  { match: 'directory.readwrite', severity: 'critical', reason: 'Modification de l\'annuaire de l\'organisation.' },
  // GitHub
  { match: 'repo', severity: 'critical', reason: 'Accès complet à vos dépôts privés.' },
  { match: 'admin:org', severity: 'critical', reason: 'Administration de vos organisations GitHub.' },
  { match: 'delete_repo', severity: 'critical', reason: 'Suppression de dépôts.' },
  { match: 'write:packages', severity: 'warning', reason: 'Publication de paquets.' },
  { match: 'gist', severity: 'warning', reason: 'Création/modification de vos Gists.' },
  // Discord
  { match: 'email', severity: 'info', reason: 'Lecture de votre adresse e-mail.' },
  { match: 'guilds.join', severity: 'warning', reason: 'Vous faire rejoindre des serveurs.' },
  { match: 'bot', severity: 'warning', reason: 'Ajout d\'un bot à vos serveurs.' },
  { match: 'messages.read', severity: 'critical', reason: 'Lecture de vos messages.' },
  { match: 'webhook.incoming', severity: 'warning', reason: 'Création de webhooks.' },
  // Génériques
  { match: 'openid', severity: 'info', reason: 'Identification de base (OpenID).' },
  { match: 'profile', severity: 'info', reason: 'Lecture de votre profil public.' },
];

export function assessScope(scope: string): RiskyScope | null {
  const lower = scope.toLowerCase();
  // On privilégie la correspondance la plus sévère.
  let best: RiskyScope | null = null;
  const order: Record<Severity, number> = { info: 0, warning: 1, critical: 2 };
  for (const rs of RISKY_SCOPES) {
    if (lower.includes(rs.match.toLowerCase())) {
      if (!best || order[rs.severity] > order[best.severity]) best = rs;
    }
  }
  return best;
}
