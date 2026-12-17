// Tgp.Windows — NÉCESSITE WINDOWS + DROITS ADMINISTRATEUR À L'EXÉCUTION.
using System.Runtime.Versioning;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Session;
using Tgp.Core.Services;

namespace Tgp.Windows.Monitoring;

/// <summary>
/// Implémentation Windows de <see cref="IProcessWatcher"/> par ETW (provider
/// kernel <c>Process</c>) : signale les démarrages et arrêts de processus, avec
/// leur chemin d'exécutable quand il est connu. Sert au service pour appliquer
/// la politique de pare-feu aux processus nouvellement lancés.
/// <para><b>Droits administrateur requis</b> (session ETW kernel).</para>
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class EtwProcessWatcher : IProcessWatcher
{
    private const string SessionName = "TgpProcessWatcher";

    private readonly Action<string>? _log;
    private TraceEventSession? _session;
    private Thread? _processingThread;
    private bool _started;

    public event EventHandler<ProcessEvent>? OnProcess;

    public bool IsSupported => OperatingSystem.IsWindows();

    public EtwProcessWatcher(Action<string>? log = null)
    {
        _log = log;
    }

    public void Start()
    {
        if (_started) return;
        WindowsAdmin.EnsureAdministrator("démarrer la session ETW de surveillance des processus");

        _session = new TraceEventSession(SessionName)
        {
            StopOnDispose = true,
        };
        _session.EnableKernelProvider(KernelTraceEventParser.Keywords.Process);

        var kernel = _session.Source.Kernel;
        kernel.ProcessStart += data =>
            Raise(data.ProcessID, data.ImageFileName, started: true);
        kernel.ProcessStop += data =>
            Raise(data.ProcessID, data.ImageFileName, started: false);

        _started = true;
        _processingThread = new Thread(() =>
        {
            try
            {
                _session!.Source.Process();
            }
            catch (Exception ex)
            {
                _log?.Invoke($"EtwProcessWatcher: fin de la boucle ETW ({ex.GetType().Name}: {ex.Message}).");
            }
        })
        {
            IsBackground = true,
            Name = SessionName,
        };
        _processingThread.Start();
        _log?.Invoke("EtwProcessWatcher démarré (provider kernel Process).");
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

    private void Raise(int processId, string? imageFileName, bool started) =>
        OnProcess?.Invoke(this, new ProcessEvent(processId, imageFileName ?? string.Empty, started));
}
