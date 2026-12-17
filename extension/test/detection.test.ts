// Tests de la logique de détection pure (sans API navigateur).
import { assessDomain } from '../src/lib/phishing.js';
import { assessRequest } from '../src/lib/exfiltration.js';
import { assessOAuth, extractScopesFromUrl, identifyProvider } from '../src/lib/oauth.js';
import { findToken, containsToken } from '../src/lib/token-patterns.js';
import { getRegistrableDomain } from '../src/lib/url.js';

let pass = 0;
let fail = 0;

function ok(cond: boolean, name: string): void {
  if (cond) {
    pass++;
  } else {
    fail++;
    console.error(`  ✗ ${name}`);
  }
}

// --- Domaines / eTLD+1 ------------------------------------------------------
ok(getRegistrableDomain('a.b.example.co.uk') === 'example.co.uk', 'eTLD+1 co.uk');
ok(getRegistrableDomain('https://accounts.google.com/x') === 'google.com', 'eTLD+1 google');

// --- Phishing ---------------------------------------------------------------
ok(!assessDomain('accounts.google.com').phishing, 'google légitime non flaggé');
ok(!assessDomain('discord.com').phishing, 'discord légitime non flaggé');
ok(assessDomain('gooogle.com').phishing, 'typosquat gooogle flaggé');
ok(assessDomain('faceb00k.com').phishing, 'homoglyphe faceb00k flaggé');
ok(assessDomain('discord-nitro.com').phishing, 'marque embarquée discord-nitro flaggé');
ok(assessDomain('paypal.secure-login.net').phishing, 'sous-domaine paypal flaggé');
ok(assessDomain('example.com').phishing === false, 'domaine neutre non flaggé');
ok(assessDomain('gooogle.com').severity === 'critical', 'typosquat = critique');

// --- Tokens -----------------------------------------------------------------
ok(containsToken('eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.abcDEF123456'), 'JWT reconnu');
ok(findToken('ghp_' + 'a'.repeat(36))?.kind === 'github', 'GitHub PAT reconnu');
ok(!containsToken('bonjour le monde'), 'texte banal → pas de token');
ok(findToken('x'.repeat(40))?.kind !== 'high-entropy', 'chaîne répétitive faible entropie ignorée');

// --- Exfiltration -----------------------------------------------------------
const jwt = 'eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvZSJ9.abcDEF123456';

// Cross-site : token quitte le site vers un tiers.
ok(
  assessRequest('https://app.exemple.com/page', 'https://collecte.attaquant.xyz/c', `t=${jwt}`)
    .exfiltration,
  'exfil cross-site détectée',
);

// Same-origin, token typé Discord → kind-mismatch détecté même sans cross-site.
const discordTok = 'Nz' + 'a'.repeat(22) + '.GhIjK1.' + 'b'.repeat(30);
const mm = assessRequest(
  'https://fakediscord.com/login',
  'https://fakediscord.com/collect',
  `token=${discordTok}`,
);
ok(mm.exfiltration && mm.rule === 'kind-mismatch', 'kind-mismatch same-origin détecté');

// Token Discord vers son vrai domaine → pas d'alerte.
ok(
  !assessRequest('https://discord.com/app', 'https://discord.com/api/v9/users/@me', `token=${discordTok}`)
    .exfiltration,
  'token discord vers discord.com non flaggé',
);

// Pas de token → pas d'exfil.
ok(
  !assessRequest('https://a.com', 'https://b.com', 'just=some&normal=data').exfiltration,
  'requête sans token non flaggée',
);

// --- OAuth ------------------------------------------------------------------
const gurl =
  'https://accounts.google.com/o/oauth2/v2/auth?scope=openid%20https://mail.google.com/&client_id=x';
ok(identifyProvider(gurl) === 'Google', 'provider Google identifié');
const scopes = extractScopesFromUrl(gurl);
ok(scopes.includes('https://mail.google.com/'), 'scope Gmail extrait');
const assessment = assessOAuth('Google', scopes);
ok(assessment.severity === 'critical', 'scope Gmail complet = critique');
ok(assessOAuth('GitHub', ['read:user']).severity === 'info', 'scope GitHub bénin = info');

// --- Résultat ---------------------------------------------------------------
console.log(`\n${pass} réussis, ${fail} échoués`);
if (fail > 0) process.exit(1);
