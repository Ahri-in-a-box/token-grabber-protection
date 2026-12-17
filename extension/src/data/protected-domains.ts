// Domaines « sensibles » dont on surveille les sosies (typosquat / homoglyphe).
// Un domaine visité visuellement proche de l'un d'eux, mais différent, est
// très probablement du phishing.

export const PROTECTED_DOMAINS: string[] = [
  // Messageries / réseaux
  'discord.com',
  'discordapp.com',
  'slack.com',
  'telegram.org',
  'whatsapp.com',
  'facebook.com',
  'instagram.com',
  'x.com',
  'twitter.com',
  'linkedin.com',
  'reddit.com',
  // Comptes / identité
  'google.com',
  'accounts.google.com',
  'microsoft.com',
  'live.com',
  'office.com',
  'apple.com',
  'icloud.com',
  'github.com',
  'gitlab.com',
  // Finance / commerce
  'paypal.com',
  'stripe.com',
  'coinbase.com',
  'binance.com',
  'amazon.com',
  // Jeux / plateformes
  'steampowered.com',
  'steamcommunity.com',
  'epicgames.com',
  'roblox.com',
  'twitch.tv',
];

/**
 * Pages de connexion/consentement OAuth connues, par fournisseur.
 * Sert à repérer un écran de consentement et à en analyser les scopes.
 */
export const OAUTH_AUTHORIZE_URLS: { provider: string; match: RegExp }[] = [
  { provider: 'Google', match: /accounts\.google\.com\/o\/oauth2|accounts\.google\.com\/signin\/oauth/ },
  { provider: 'Microsoft', match: /login\.microsoftonline\.com\/.*\/oauth2|login\.live\.com\/oauth20/ },
  { provider: 'GitHub', match: /github\.com\/login\/oauth\/authorize/ },
  { provider: 'Discord', match: /discord\.com\/(api\/)?oauth2\/authorize/ },
  { provider: 'Facebook', match: /facebook\.com\/(v\d+\.\d+\/)?dialog\/oauth/ },
  { provider: 'Slack', match: /slack\.com\/oauth\/(v2\/)?authorize/ },
  { provider: 'Twitch', match: /id\.twitch\.tv\/oauth2\/authorize/ },
];
