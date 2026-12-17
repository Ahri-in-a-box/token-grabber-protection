# Token Grabber Protection

Suite de protection contre le vol de tokens/sessions (token grabbers), en trois briques :

1. **`extension/`** — Extension navigateur (Manifest V3, TypeScript). Détecte et bloque
   le phishing, l'exfiltration de tokens vers des domaines tiers, et les demandes
   d'autorisation OAuth abusives. *(Phase 1 — faite)*
2. **`desktop/`** — Application desktop Windows (C#/.NET). Pare-feu par application
   (Windows Filtering Platform) + surveillance des fichiers sensibles (ETW / mini-filter).
   *(Phase 2 — fondations portables faites ; partie Windows à venir)*

Le **banc de test** (token grabber(s) de démonstration, inoffensifs et confinés en
local, pour valider la protection) est volontairement tenu **hors de ce dépôt**, dans
un **dépôt privé séparé**, afin de garder le produit de protection propre et d'éviter
toute mauvaise lecture d'un dépôt de sécurité contenant un « grabber ».

Bonus prévu : communication **Native Messaging** entre l'extension et l'app desktop
(l'extension signale l'état des sessions ; l'app peut demander le verrouillage/purge des
cookies en cas d'activité suspecte).

## Modèle de menace

Couverture générale :

- **Tokens d'applications desktop** (ex. Discord, stockés en local) — brique desktop.
- **Cookies / sessions navigateur** — extension + desktop.
- **Autorisations OAuth abusives** — extension.

## Ce qu'une extension peut / ne peut pas faire

Une extension **ne peut pas** empêcher le JavaScript *légitime* d'un site de lire ses
propres cookies/localStorage (c'est le principe du same-origin, c'est voulu). Elle peut
en revanche :

- bloquer les domaines de phishing **avant** la saisie des identifiants ;
- analyser et alerter sur les **scopes OAuth** dangereux ;
- détecter l'**exfiltration** (requêtes sortantes emportant des tokens vers un tiers) ;
- repérer la **lecture de tokens** par des scripts tiers injectés (XSS, supply-chain).

## Statut

| Brique | Statut |
|--------|--------|
| Extension | ✅ Fonctionnelle |
| Desktop (portable) | ✅ Fondations (`Tgp.Core`, `Tgp.NativeMessaging`) |
| Desktop (Windows WFP/ETW) | ⏳ À venir (via CI Windows) |
| Banc de test | ✅ Fait — dépôt privé séparé |

Voir [`docs/`](docs/) pour l'architecture détaillée.
