using Tgp.Core.Models;

namespace Tgp.Core.Services;

/// <summary>
/// Pare-feu par application. Implémentation réelle côté Windows via la Windows
/// Filtering Platform (WFP), dans un projet Windows-only ultérieur. La version
/// portable (<see cref="NoopFirewall"/>) ne fait rien.
/// </summary>
public interface IFirewall
{
    /// <summary>Bloque tout trafic réseau sortant du processus désigné.</summary>
    Task BlockProcessAsync(int processId, CancellationToken ct = default);

    /// <summary>Lève un blocage précédemment posé.</summary>
    Task UnblockProcessAsync(int processId, CancellationToken ct = default);

    /// <summary>Le pare-feu est-il opérationnel sur cette plateforme ?</summary>
    bool IsSupported { get; }
}

/// <summary>
/// Surveillance de fichiers sensibles (token stores, trousseaux…). Côté Windows
/// une implémentation ETW/minifilter identifiera aussi le processus lecteur ;
/// la version portable (<see cref="FileSystemWatcherMonitor"/>) s'appuie sur
/// <see cref="System.IO.FileSystemWatcher"/> et signale seulement l'accès.
/// </summary>
public interface IFileMonitor : IDisposable
{
    /// <summary>Émis quand un chemin surveillé est touché.</summary>
    event EventHandler<Alert>? OnAlert;

    void Start();
    void Stop();
}

/// <summary>
/// Observation des processus (création/arrêt). Implémentation réelle côté
/// Windows ; la version portable (<see cref="NoopProcessWatcher"/>) ne fait rien.
/// </summary>
public interface IProcessWatcher
{
    event EventHandler<ProcessEvent>? OnProcess;

    void Start();
    void Stop();
    bool IsSupported { get; }
}

/// <summary>Un événement de cycle de vie de processus.</summary>
/// <param name="ProcessId">PID.</param>
/// <param name="ExecutablePath">Chemin de l'exécutable, si connu.</param>
/// <param name="Started">true = démarrage, false = arrêt.</param>
public readonly record struct ProcessEvent(int ProcessId, string ExecutablePath, bool Started);
