# Manifeste d'hôte natif — `com.tgp.desktop`

Ce dossier contient le **template** du manifeste d'hôte natif qui permet au
navigateur de lancer l'exécutable `Tgp.Host` et de dialoguer avec lui via
Native Messaging (voir [`../../docs/native-messaging.md`](../../docs/native-messaging.md)).

> ⚠️ Les étapes ci-dessous **ne sont pas exécutées automatiquement**. Elles
> installent un hôte que le navigateur lancera : à faire manuellement, en
> connaissance de cause, sur une machine de test.

## 1. Construire l'exécutable

```bash
dotnet publish desktop/src/Tgp.Host/Tgp.Host.csproj -c Release
```

Relevez le chemin **absolu** de l'exécutable produit, p. ex. :

- Windows : `...\Tgp.Host\bin\Release\net8.0\Tgp.Host.exe`
- macOS / Linux : `.../Tgp.Host/bin/Release/net8.0/Tgp.Host`

## 2. Renseigner le manifeste

Copiez `com.tgp.desktop.json`, puis :

- remplacez `"path"` par le chemin absolu relevé ci-dessus
  (sous Windows, échappez les antislashs : `"C:\\chemin\\Tgp.Host.exe"`) ;
- vérifiez que `allowed_origins` contient l'ID d'extension **épinglé** :
  `ebidleobffkkcpjjglafoppobgcghbme`
  (voir [`../../docs/native-messaging.md`](../../docs/native-messaging.md) pour
  (re)calculer l'ID ou utiliser l'ID attribué si vous n'épinglez pas la clé).

## 3. Enregistrer le manifeste auprès de Chrome

L'emplacement dépend du système. Le **nom de fichier** doit être
`com.tgp.desktop.json`.

### macOS

```bash
mkdir -p "$HOME/Library/Application Support/Google/Chrome/NativeMessagingHosts"
cp com.tgp.desktop.json \
  "$HOME/Library/Application Support/Google/Chrome/NativeMessagingHosts/com.tgp.desktop.json"
```

### Linux

```bash
mkdir -p "$HOME/.config/google-chrome/NativeMessagingHosts"
cp com.tgp.desktop.json \
  "$HOME/.config/google-chrome/NativeMessagingHosts/com.tgp.desktop.json"
```

### Windows

Placez le `.json` renseigné à un emplacement stable (p. ex. à côté de l'exe),
puis créez la clé de registre pointant vers lui (PowerShell) :

```powershell
$manifest = "C:\chemin\vers\com.tgp.desktop.json"
New-Item -Path "HKCU:\Software\Google\Chrome\NativeMessagingHosts\com.tgp.desktop" -Force | Out-Null
Set-ItemProperty -Path "HKCU:\Software\Google\Chrome\NativeMessagingHosts\com.tgp.desktop" `
  -Name "(default)" -Value $manifest
```

> Pour **Microsoft Edge**, remplacez `Google/Chrome` par `Microsoft/Edge`
> (macOS/Linux) ou `Google\Chrome` par `Microsoft\Edge` dans le chemin de
> registre (Windows).

## 4. Activer le pont côté extension

Dans les **options** de l'extension, cochez « Communication avec l'app desktop »
(`nativeMessagingEnabled`). Tant que cette case est décochée, l'extension ne se
connecte jamais à l'hôte.
