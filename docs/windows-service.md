# Partie Windows — service de protection (`Tgp.Windows`)

Implémentations **réelles et spécifiques à Windows** des services plateforme
définis (portables) dans `Tgp.Core` : pare-feu par application, détection
d'accès aux fichiers sensibles, observation des processus, le tout hébergé dans
un **service Windows**.

> ⚠️ **Nécessite Windows + droits administrateur à l'exécution.**
> Le pare-feu (API COM) et l'ETW kernel exigent une élévation. Le service tourne
> normalement sous le compte `LocalSystem`.

---

## Où ça vit

| Projet | Cible | Rôle |
| --- | --- | --- |
| `desktop/src/Tgp.Windows` | `net8.0-windows` (exe) | Impl. Windows + hôte service. **Exclu** du filtre portable. |
| `desktop/tests/Tgp.Windows.Tests` | `net8.0-windows` (xUnit) | Logique sans admin ; tests pare-feu/ETW réels `Skip`és. |

Les interfaces (`IFirewall`, `IFileMonitor`, `IProcessWatcher`) restent dans
`Tgp.Core` : rien n'a changé côté portable, hormis l'ajout du champ sûr
`AppPolicy.BlockedApps` (liste vide par défaut).

## Architecture

```
            Tgp.Core (portable, net8.0)
            ├─ IFirewall / IFileMonitor / IProcessWatcher   (interfaces)
            ├─ SensitivePaths           (gabarits token-store relatifs)
            └─ AppPolicy                (politique ; BlockedApps = défaut vide)
                        ▲
                        │ implémente / consomme
                        │
            Tgp.Windows (net8.0-windows, admin)
            ├─ Firewall/
            │   ├─ WindowsFirewallRule   (spéc. de règle — PURE, testable)
            │   ├─ AppBlockPolicy        (décision de blocage — PURE, testable)
            │   ├─ ProcessPath           (PID → chemin d'exe)
            │   ├─ WindowsFirewallComFirewall : IFirewall   (COM, retenu)
            │   └─ WfpFirewall : IFirewall                  (squelette WFP futur)
            ├─ Monitoring/
            │   ├─ SensitivePathResolver (matching chemin — PURE, testable)
            │   ├─ EtwFileMonitor : IFileMonitor   (ETW FileIO, détection)
            │   └─ EtwProcessWatcher : IProcessWatcher (ETW Process)
            └─ Service/
                ├─ Program.cs            (Host + AddWindowsService + DI + logs)
                ├─ MonitoringWorker      (BackgroundService)
                ├─ PolicyLoader          (policy.json sous %ProgramData%\Tgp)
                └─ FileLoggerProvider    (trace fichier)
```

## Pare-feu : COM maintenant, WFP brut plus tard

Décision : **implémenter les deux derrière `IFirewall`, COM d'abord.**

- **`WindowsFirewallComFirewall` (retenu).** API COM du pare-feu Windows
  (`INetFwPolicy2`, ProgID `HNetCfg.FwPolicy2`), en **liaison tardive**
  (`Type.GetTypeFromProgID`) : aucun assembly d'interop à référencer/embarquer.
  Ajoute/retire des règles de **blocage sortant par application** (`ApplicationName`
  = chemin de l'exe). Les règles TGP portent un préfixe (`TGP-Block-Outbound …`)
  et un regroupement dédié ; le retrait **refuse** de toucher une règle non
  gérée par TGP.
- **`WfpFirewall` (squelette documenté).** Alternative future via la Windows
  Filtering Platform brute (`fwpuclnt.dll`) : filtres ALE
  (`FWPM_LAYER_ALE_AUTH_CONNECT_V4/V6`) conditionnés par app id. Signatures
  P/Invoke esquissées, corps en `NotSupportedException`, plan d'implémentation
  en commentaires. `IsSupported == false`.

L'API raisonne en **PID** (`IFirewall.BlockProcessAsync(int)`) ; le pare-feu
Windows raisonne en **chemin d'exe** → `ProcessPath.Resolve` fait le pont.

## Fichiers : détection ETW (pas de blocage)

`EtwFileMonitor` ouvre une session ETW kernel (`TraceEventSession`, provider
`FileIO`) et émet une `Alert` de catégorie `FileAccess` quand une **lecture /
ouverture** touche un emplacement sensible (`SensitivePaths` + `watchedPaths` de
la politique), en identifiant le **processus lecteur** (PID + nom).

- **Détection seulement.** Empêcher réellement la lecture relèverait d'un
  **minifilter kernel** (driver) — **hors scope** de cette étape.
- Contraste avec la version portable `FileSystemWatcherMonitor`, qui ne voit que
  les *modifications*, jamais les lectures.

`EtwProcessWatcher` (provider ETW `Process`) signale démarrages/arrêts, ce qui
permet au service d'appliquer la politique de pare-feu aux process lancés.

## Défauts SÛRS et non destructeurs

- Le service **surveille et alerte** par défaut.
- Il ne pose une règle de blocage **que** si : `AppPolicy.Enabled` **et**
  `FirewallEnabled` sont vrais **et** l'exécutable est **explicitement listé**
  dans `AppPolicy.BlockedApps`. Liste vide (le défaut) ⇒ **aucun blocage**.
- Une détection ETW ne déclenche **jamais** un blocage de sa propre initiative :
  elle produit une alerte. Aucun `purge`/blocage agressif automatique.

Toute cette décision passe par `AppBlockPolicy.ShouldBlock(...)`, logique pure
couverte par les tests.

## Politique (`policy.json`)

Chargée par `PolicyLoader` depuis `%ProgramData%\Tgp\policy.json` (format wire-
compatible extension : camelCase + enums kebab-case via `TgpJson`). Absente ou
illisible ⇒ `AppPolicy.Default` (**défaut sûr**, rien de bloqué). Exemple :

```json
{
  "enabled": true,
  "monitorSensitiveFiles": true,
  "firewallEnabled": true,
  "blockedApps": ["grabber.exe", "C:\\Chemin\\complet\\suspect.exe"],
  "watchedPaths": []
}
```

## Journalisation

- **Event Log Windows** (source `TgpProtection`) via `AddEventLog`.
- **Fichier** `%ProgramData%\Tgp\service.log` via `FileLoggerProvider`.

## Installation / lancement (VM Windows admin)

> La compilation est validée par la CI (voir plus bas) ; l'installation et les
> tests *bout-à-bout* se font sur une **VM Windows en session administrateur**.

```powershell
# 1. Publier l'exécutable (sur la VM, ou artefact de CI).
dotnet publish desktop/src/Tgp.Windows/Tgp.Windows.csproj -c Release -r win-x64 --self-contained false

# 2. Créer le service (PowerShell élevé). binPath = chemin de Tgp.Windows.Service.exe
sc.exe create TgpProtection binPath= "C:\Chemin\vers\Tgp.Windows.Service.exe" start= auto obj= LocalSystem
sc.exe description TgpProtection "Token Grabber Protection — surveillance ETW + pare-feu par application"

# 3. Démarrer / arrêter / supprimer
sc.exe start TgpProtection
sc.exe stop  TgpProtection
sc.exe delete TgpProtection
```

Pour **déboguer**, lancer l'exe directement dans une console **administrateur**
(`AddWindowsService` est no-op hors contexte service) : les logs vont dans
l'Event Log et `service.log`.

## Tests

- **Logique pure (CI, sans admin)** : construction/rapprochement des règles
  (`WindowsFirewallRuleTests`), décisions de politique
  (`AppBlockPolicyTests`), matching de chemins sensibles
  (`SensitivePathResolverTests`).
- **Dépendants de l'admin (VM uniquement)** : `AdminRequiredTests` — pose/retrait
  d'une vraie règle COM, démarrage de sessions ETW — marqués `[Fact(Skip=...)]`
  pour que la CI (non-admin) reste verte. À dé-`Skip`er / lancer manuellement sur
  la VM admin lors de la validation end-to-end (avec `grabber-test`).

## CI (GitHub Actions)

- Job **`desktop`** (`windows-latest`) : `dotnet test desktop/Tgp.sln` —
  **c'est ici qu'est validée la compilation de `Tgp.Windows`** (net8.0-windows).
- Job **`portable`** (`ubuntu-latest`) : `dotnet test desktop/Tgp.Portable.slnf`
  — garde-fou de portabilité (la partie portable ne doit jamais dépendre d'une
  API Windows).

> Remarque : `Tgp.Windows` compile aussi sur la machine de dev macOS grâce à
> `EnableWindowsTargeting` (packs de référence Windows via NuGet). Mais cela ne
> valide que la **compilation** : le comportement **runtime** (COM, ETW) exige
> bien une VM Windows administrateur.
