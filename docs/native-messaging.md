# Pont Native Messaging — extension ⇄ app desktop

Ce document décrit le pont **Native Messaging** (fonction bonus) qui relie
l'extension navigateur (`extension/`) et l'app desktop (`desktop/`). L'extension
remonte ses alertes au desktop ; le desktop peut en retour demander à l'extension
de **verrouiller les sessions** ou de **purger des cookies** en cas d'activité
suspecte.

Le pont est **entièrement optionnel** : l'extension fonctionne seule. Il ne
s'active que si l'utilisateur coche « Communication avec l'app desktop »
(réglage `nativeMessagingEnabled`, **désactivé par défaut**).

## Vue d'ensemble

```
┌────────────────────┐   stdio (framing 4o LE + JSON)   ┌─────────────────────┐
│  Extension (MV3)   │ ───────── alert / session ─────▶ │  Tgp.Host (.NET)    │
│  service worker    │                                   │  hôte com.tgp.desktop│
│                    │ ◀─── lock-sessions / purge-cookies│                     │
└────────────────────┘                                   └─────────────────────┘
        connectNative("com.tgp.desktop")        lancé par le navigateur
```

## Protocole (transport)

Protocole Native Messaging standard de Chrome : chaque message est précédé d'un
**préfixe de longueur de 4 octets en little-endian**, suivi du corps **JSON
encodé en UTF-8**.

- Côté extension : `chrome.runtime.connectNative("com.tgp.desktop")` — le
  framing est géré par le navigateur.
- Côté desktop : `Tgp.NativeMessaging.NativeMessageFraming` (encode/décode sur
  des `Stream`) et `NativeMessagingHost` (boucle lecture/écriture). L'exécutable
  `Tgp.Host` branche ces flux sur `Console.OpenStandardInput()` /
  `Console.OpenStandardOutput()`.

> **stdout est réservé au protocole.** L'hôte n'écrit JAMAIS de trace sur stdout
> (cela corromprait le framing) : toutes ses traces vont dans un fichier de log
> sous le dossier de données utilisateur (`<LocalAppData>/Tgp/host.log`).

La sérialisation JSON est **wire-compatible** des deux côtés : propriétés en
camelCase, enums en kebab-case (`token-access`, `warning`…), via
`Tgp.Core.TgpJson`.

## Contrats de messages

### Entrants — extension → desktop

| `type`    | Charge utile | Source TS | DTO C# |
|-----------|--------------|-----------|--------|
| `alert`   | `{ type: "alert", alert: Alert }` | `native-host.ts reportAlert()` | `AlertMessage` |
| `session` | `{ type: "session", ...champs libres }` | `native-host.ts reportSession()` | `SessionMessage` (propriétés libres via `JsonExtensionData`) |

L'objet `Alert` est identique des deux côtés (`extension/src/lib/types.ts` ↔
`desktop/src/Tgp.Core/Models/Alert.cs`) : `id, category, severity, title,
description, url, domain, timestamp, blocked, details?`.

Toute alerte levée dans l'extension (phishing, exfiltration, OAuth, token-access)
est transmise — pas seulement l'exfiltration. Le transfert est **centralisé** :
`raiseAlert()` appelle un *forwarder* enregistré par le service worker
(`setAlertForwarder`), qui n'émet vers l'hôte que si `nativeMessagingEnabled`.

### Sortants — desktop → extension (commandes)

| `type`           | Charge utile | DTO C# | Handler TS |
|------------------|--------------|--------|------------|
| `lock-sessions`  | `{ type: "lock-sessions", reason: string }` | `LockSessionsCommand` | `native-commands.ts lockSessions()` |
| `purge-cookies`  | `{ type: "purge-cookies", domain?: string }` | `PurgeCookiesCommand` | `native-commands.ts purgeCookies()` |

#### Logique de démonstration de l'hôte

`AlertResponsePolicy.Decide()` (volontairement conservatrice) : une alerte
`exfiltration` de sévérité `critical` déclenche une commande `lock-sessions`
(verrouillage, non destructeur) avec une `reason`. Toute autre alerte est
seulement journalisée. L'hôte **n'émet jamais `purge-cookies` automatiquement** :
la purge est destructrice et reste réservée à une action explicite.

#### Exécution des commandes côté extension

- **`lock-sessions`** — conservateur, **non destructeur** : pose un marquage
  d'état « verrouillé » (`storage.local` clé `lock`, consultable par l'UI) et
  lève une alerte critique + notification. Ne purge **pas** les cookies.
- **`purge-cookies`** — supprime des cookies via `chrome.cookies` (permission
  `"cookies"`) :
  - `domain` fourni : supprime **tous** les cookies de ce domaine et de ses
    sous-domaines (action ciblée, voulue).
  - `domain` absent : comportement **conservateur** — refus de toute purge
    globale ; limitation aux cookies de **session** (sans date d'expiration) du
    **domaine de l'onglet actif**. Sans onglet exploitable : aucune action.
  - Dans tous les cas : journalisation + alerte récapitulative.

Les deux commandes ne sont exécutées que si `nativeMessagingEnabled` est actif
(double garde : à la connexion et à la réception).

## Épingler l'ID de l'extension

Pour que `allowed_origins` du manifeste d'hôte soit **reproductible**, l'ID de
l'extension est épinglé via le champ `"key"` du manifeste
(`extension/public/manifest.json`) : une clé publique y fixe l'ID même en mode
« non empaqueté » (unpacked).

- **ID épinglé :** `ebidleobffkkcpjjglafoppobgcghbme`
- Il figure dans `desktop/native-messaging/com.tgp.desktop.json`
  (`allowed_origins`).

### (Re)générer la paire de clés et recalculer l'ID

```bash
# 1. Clé privée RSA 2048 — À CONSERVER HORS DÉPÔT (couverte par .gitignore).
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out key.pem

# 2. Clé publique SPKI au format DER.
openssl rsa -in key.pem -pubout -outform DER -out pub.der

# 3. Champ "key" du manifeste = base64 du SPKI DER.
base64 < pub.der | tr -d '\n'

# 4. ID de l'extension = sha256(pub.der), 16 premiers octets, chaque nibble 0–f → a–p.
node -e 'const fs=require("fs"),c=require("crypto");const d=fs.readFileSync("pub.der");\
const h=c.createHash("sha256").update(d).digest("hex").slice(0,32);\
console.log([...h].map(x=>String.fromCharCode(97+parseInt(x,16))).join(""))'
```

Collez la sortie de l'étape 3 dans `"key"` du manifeste de l'extension, et l'ID
de l'étape 4 dans `allowed_origins` du manifeste d'hôte (+ ici).

> ⚠️ La **clé privée** (`key.pem`) ne doit jamais être committée. Elle n'est
> nécessaire que pour empaqueter un `.crx` dont l'ID doit correspondre ; le
> chargement « non empaqueté » n'a besoin que du champ `"key"` public.

### Alternative : ID attribué (sans épinglage)

Si vous préférez ne pas épingler : retirez le champ `"key"`, chargez l'extension
« non empaquetée » dans `chrome://extensions`, relevez l'ID attribué par Chrome,
et reportez-le dans `allowed_origins` du manifeste d'hôte. Cet ID dépend alors du
chemin de chargement et n'est pas reproductible d'une machine à l'autre.

## Installer le manifeste d'hôte

Voir [`../desktop/native-messaging/README.md`](../desktop/native-messaging/README.md)
pour la procédure par OS (Windows : clé de registre
`HKCU\Software\Google\Chrome\NativeMessagingHosts\com.tgp.desktop` ; macOS :
`~/Library/Application Support/Google/Chrome/NativeMessagingHosts/` ; Linux :
`~/.config/google-chrome/NativeMessagingHosts/`).

## Note de sécurité

- **Allow-list stricte.** L'hôte n'est lançable que par l'extension dont l'ID
  figure dans `allowed_origins` — ici l'ID **épinglé**. Une autre extension ne
  peut pas s'y connecter.
- **Commandes puissantes.** `purge-cookies` (et dans une moindre mesure
  `lock-sessions`) agissent sur l'état de navigation de l'utilisateur. Elles ne
  sont câblées que si l'utilisateur a explicitement activé le pont
  (`nativeMessagingEnabled`, off par défaut) et sont gardées à la réception.
- **Défauts sûrs.** L'hôte n'émet jamais de purge automatiquement ; une
  `purge-cookies` sans domaine refuse toute purge globale et se limite aux
  cookies de session de l'onglet actif ; `lock-sessions` ne détruit rien.
- **Confidentialité du canal.** stdout est réservé au protocole ; les traces de
  l'hôte restent locales dans un fichier de log sous le dossier de données
  utilisateur.
