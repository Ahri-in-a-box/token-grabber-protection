// Tgp.Windows — NÉCESSITE WINDOWS + DROITS ADMINISTRATEUR À L'EXÉCUTION.
using System.Runtime.Versioning;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Parsers.Kernel;
using Microsoft.Diagnostics.Tracing.Session;
using Tgp.Core.Models;
using Tgp.Core.Services;

namespace Tgp.Windows.Monitoring;

/// <summary>
/// Implémentation Windows de <see cref="IFileMonitor"/> par <b>détection ETW</b>
/// (provider kernel <c>FileIO</c>). Contrairement à la version portable
/// <see cref="FileSystemWatcherMonitor"/> (qui ne voit que les modifications),
/// l'ETW voit les <i>lectures/ouvertures</i> des chemins sensibles et identifie
/// le <b>processus lecteur</b> — le signal clé contre un token grabber.
/// <para>
/// <b>Détection seulement :</b> empêcher réellement la lecture exigerait un
/// minifilter kernel (hors scope). Chaque correspondance émet une
/// <see cref="Alert"/> de catégorie <see cref="AlertCategory.FileAccess"/>.
/// </para>
/// <para><b>Droits administrateur requis</b> : une session ETW kernel ne
/// démarre que si le processus est élevé.</para>
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class EtwFileMonitor : IFileMonitor
{
    private const string SessionName = "TgpFileMonitor";

    private readonly SensitivePathResolver _resolver;
    private readonly Action<string>? _log;
    private TraceEventSession? _session;
    private Thread? _processingThread;
    private bool _started;
    private bool _disposed;

    public event EventHandler<Alert>? OnAlert;

    public EtwFileMonitor(SensitivePathResolver resolver, Action<string>? log = null)
    {
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        _log = log;
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_started) return;
        WindowsAdmin.EnsureAdministrator("démarrer la session ETW de surveillance fichiers");

        // Session kernel temps réel privée (nom dédié : évite le conflit avec
        // l'unique « NT Kernel Logger »). Nécessite Windows 8+.
        _session = new TraceEventSession(SessionName)
        {
            StopOnDispose = true,
        };

        // FileIOInit donne les événements d'ouverture/création ; FileIO fournit
        // le mappage des noms de fichiers. On veut surtout repérer les accès.
        _session.EnableKernelProvider(
            KernelTraceEventParser.Keywords.FileIO
            | KernelTraceEventParser.Keywords.FileIOInit);

        var kernel = _session.Source.Kernel;
        kernel.FileIORead += data => Handle(data.FileName, data.ProcessID, data.ProcessName, "lecture");
        kernel.FileIOCreate += data => Handle(data.FileName, data.ProcessID, data.ProcessName, "ouverture");

        _started = true;

        // Source.Process() est bloquant : on le fait tourner sur un thread dédié.
        _processingThread = new Thread(() =>
        {
            try
            {
                _session!.Source.Process();
            }
            catch (Exception ex)
            {
                _log?.Invoke($"EtwFileMonitor: fin de la boucle ETW ({ex.GetType().Name}: {ex.Message}).");
            }
        })
        {
            IsBackground = true,
            Name = SessionName,
        };
        _processingThread.Start();
        _log?.Invoke("EtwFileMonitor démarré (provider kernel FileIO).");
    }

    public void Stop()
    {
        _started = false;
        try
        {
            _session?.Source.StopProcessing();
        }
        catch
        {
            // best-effort
        }
        _session?.Dispose();
        _session = null;
        _processingThread = null;
    }

    private void Handle(string? fileName, int processId, string? processName, string action)
    {
        var label = _resolver.Match(fileName);
        if (label is null) return;

        var alert = Alert.Create(
            category: AlertCategory.FileAccess,
            severity: Severity.Critical,
            title: "Lecture d'un fichier sensible détectée",
            description:
                $"Le processus « {processName} » (PID {processId}) a effectué une {action} "
                + $"sur un emplacement sensible ({label}) : {fileName}",
            url: fileName ?? string.Empty,
            details: new Dictionary<string, object?>
            {
                ["path"] = fileName,
                ["template"] = label,
                ["action"] = action,
                ["processId"] = processId,
                ["processName"] = processName,
                ["source"] = "etw",
            });

        OnAlert?.Invoke(this, alert);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }
}
