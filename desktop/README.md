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

## Partie Windows (`Tgp.Windows`, `net8.0-windows`, admin)

Les implémentations **réelles et spécifiques à Windows** vivent désormais dans
`src/Tgp.Windows` (projet `net8.0-windows`, **exclu du filtre portable**) :

- `IFirewall` → `WindowsFirewallComFirewall` : **API COM** du pare-feu Windows
  (`INetFwPolicy2`, liaison tardive), blocage **sortant par application**. Un
  squelette `WfpFirewall` esquisse l'alternative **WFP brute** future derrière
  la même interface (décision « les deux, COM d'abord »).
- `IFileMonitor` → `EtwFileMonitor` : **détection ETW** (provider kernel
  `FileIO`) des *lectures* de fichiers sensibles + identification du processus
  lecteur. (Le *blocage* des lectures = minifilter kernel, **hors scope**.)
- `IProcessWatcher` → `EtwProcessWatcher` : démarrages/arrêts de processus (ETW).
- **Service Windows** (`Host` + `AddWindowsService` + DI + logs Event Log &
  fichier). **Défauts sûrs** : surveille/alerte, ne bloque une app *que* si elle
  est listée dans `AppPolicy.BlockedApps` (vide par défaut).

> ⚠️ **Nécessite Windows + administrateur à l'exécution.** La **compilation** est
> validée par la CI Windows (et compile aussi sur macOS via
> `EnableWindowsTargeting`) ; les tests *bout-à-bout* COM/ETW se font sur une
> **VM Windows admin**. Détails : [`docs/windows-service.md`](../docs/windows-service.md).

Reste pour plus tard : minifilter kernel (blocage des lectures), WFP brut,
intégration DPAPI pour la clé `Local State`.

## Build & test

Prérequis : **SDK .NET 8+** (`dotnet --version`). Sur macOS :
`brew install --cask dotnet-sdk`, ou l'installeur officiel.

**Partie portable** (macOS, Linux ou Windows) — via le **filtre de solution**
qui exclut `Tgp.Windows` :

```bash
dotnet build desktop/Tgp.Portable.slnf
dotnet test desktop/Tgp.Portable.slnf
```

**Solution complète** (inclut `Tgp.Windows`) — la compilation Windows-only n'est
garantie que sur Windows / CI :

```bash
dotnet test desktop/Tgp.sln
```
