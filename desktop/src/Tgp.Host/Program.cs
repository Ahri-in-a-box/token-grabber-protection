using Tgp.Host;

// Exécutable hôte Native Messaging de Token Grabber Protection.
//
// Le navigateur lance ce processus et dialogue avec lui via stdin/stdout
// (protocole : préfixe de longueur 4 octets little-endian + JSON UTF-8).
// stdout est STRICTEMENT réservé au protocole : toute trace va dans un fichier
// de log sous le dossier de données utilisateur.
//
// Ce programme n'est jamais lancé à la main : il est démarré par le navigateur
// lorsque l'extension (ID épinglé) appelle chrome.runtime.connectNative().

HostLog log = HostLog.CreateDefault();
log.Write($"Démarrage de l'hôte com.tgp.desktop (pid {Environment.ProcessId}). Log: {log.Path}");

// Annulation propre sur SIGINT/SIGTERM.
using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

// Flux binaires bruts : surtout PAS Console.Out/In (qui appliqueraient un
// encodage de texte et corrompraient le framing).
await using var stdin = Console.OpenStandardInput();
await using var stdout = Console.OpenStandardOutput();

var runner = new HostRunner(stdin, stdout, log.Write);

try
{
    await runner.RunAsync(cts.Token);
    log.Write("Canal fermé par l'extension (EOF). Arrêt.");
    return 0;
}
catch (OperationCanceledException)
{
    log.Write("Annulation demandée. Arrêt.");
    return 0;
}
catch (Exception ex)
{
    log.Write($"ERREUR fatale: {ex.GetType().Name}: {ex.Message}");
    return 1;
}
