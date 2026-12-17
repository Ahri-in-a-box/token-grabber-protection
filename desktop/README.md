# Tgp.Desktop — application de protection (phase 2)

Brique **desktop** de la suite anti-token-grabber. Elle complète l'extension
navigateur (phase 1) par une surveillance côté système : pare-feu par
application, surveillance de fichiers sensibles (« token stores »), et pont
Native Messaging avec l'extension.

La cible finale est **Windows** (WFP, ETW/minifilter, service Windows). Mais la
machine de développement est macOS : ce dossier ne contient donc, pour l'instant,
que la **partie portable** — tout ce qui compile et se teste sur n'importe quel
OS. Les API spécifiques à Windows restent derrière des interfaces, implémentées
plus tard dans un projet Windows dédié.

## Projets

| Projet | Type | Rôle |
| --- | --- | --- |
| `src/Tgp.Core` | bibliothèque | Domaine portable : modèles (`Alert`, `AppPolicy`), détection de tokens (`TokenPatterns`), interfaces de services plateforme + implémentations portables. |
| `src/Tgp.NativeMessaging` | bibliothèque | Protocole Native Messaging de Chrome (framing longueur+JSON) et contrats de messages, 100 % portable (opère sur des `Stream`). |
| `tests/Tgp.Core.Tests` | xUnit | Parité de `TokenPatterns` avec l'extension, sérialisation `Alert`. |
| `tests/Tgp.NativeMessaging.Tests` | xUnit | Cadrage (préfixe little-endian + JSON camelCase), round-trip, parsing des commandes, hôte sur flux mémoire. |

Tout cible `net8.0`. Aucune dépendance Windows-only.

## Ce qui est portable (ici, maintenant)

- **Modèles** (`Tgp.Core.Models`) reflétant les contrats de l'extension
  (`extension/src/lib/types.ts`) : `Alert`, `AlertCategory`, `Severity`,
  `AppPolicy`. Sérialisation **wire-compatible** avec l'extension — propriétés
  camelCase, enums en kebab-case (`token-access`, `warning`…), voir `TgpJson`.
- **`TokenPatterns`** : réplique fidèle de
  `extension/src/lib/token-patterns.ts` (JWT, Discord, Discord-MFA, GitHub
  `ghp_`/`github_pat_`, Google `ya29`/`AIza`, Slack, Stripe, AWS `AKIA`,
  Bearer, + détecteur générique haute entropie via entropie de Shannon ≥ 3,5).
- **Services plateforme** derrière interfaces (`IFirewall`, `IFileMonitor`,
  `IProcessWatcher`) avec implémentations portables :
  - `NoopFirewall`, `NoopProcessWatcher` (no-op, `IsSupported == false`) ;
  - `FileSystemWatcherMonitor` : surveillance **cross-platform** de chemins
    sensibles via `System.IO.FileSystemWatcher`, émet des `Alert` de catégorie
    `FileAccess`.
  - `SensitivePaths` : gabarits de chemins « token store » (LevelDB Discord,
    cookies Chrome/Edge, profils Firefox, `gh/hosts.yml`, `.aws/credentials`…),
    en fragments relatifs indépendants de l'OS.
- **`Tgp.NativeMessaging`** : encodage Chrome (préfixe 4 octets little-endian +
  JSON UTF-8), boucle lecture/écriture asynchrone sur `Stream` injectables, DTOs
  fidèles à `extension/src/background/native-host.ts` (entrants `alert` /
  `session`, sortants `lock-sessions` / `purge-cookies`). Hôte natif =
  `com.tgp.desktop`.

## Ce qui reste à implémenter côté Windows (projet dédié ultérieur)

- `IFirewall` → **Windows Filtering Platform (WFP)** : filtrage réseau sortant
  par processus.
- `IFileMonitor` → **ETW / minifilter** : détection des *lectures* de fichiers
  sensibles et identification du processus lecteur. (La version portable
  `FileSystemWatcherMonitor` ne voit que les *modifications*, pas les lectures.)
- `IProcessWatcher` → surveillance réelle du cycle de vie des processus.
- Hébergement en **service Windows** + intégration DPAPI pour la clé `Local State`.

Ces implémentations vivront dans un projet `net8.0-windows` séparé, qui
référencera `Tgp.Core`/`Tgp.NativeMessaging` et branchera les vraies API sur ces
interfaces, sans rien changer au code portable.

## Build & test (macOS, Linux ou Windows)

Prérequis : **SDK .NET 8+** (`dotnet --version`). Sur macOS :
`brew install --cask dotnet-sdk`, ou l'installeur officiel.

```bash
dotnet build desktop/Tgp.sln
dotnet test desktop/Tgp.sln
```
