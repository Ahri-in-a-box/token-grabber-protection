// Tgp.Windows — NÉCESSITE WINDOWS + DROITS ADMINISTRATEUR À L'EXÉCUTION.
using System.Runtime.Versioning;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Tgp.Core.Models;
using Tgp.Core.Services;
using Tgp.Windows.Firewall;

namespace Tgp.Windows.Service;

/// <summary>
/// Service de fond : démarre la surveillance ETW (fichiers sensibles +
/// processus) et applique la politique de pare-feu.
/// <para>
/// <b>Défauts SÛRS et non destructeurs</b> : le service <i>surveille et
/// alerte</i> par défaut. Il ne pose une règle de blocage que pour une
/// application <b>explicitement listée</b> dans <see cref="AppPolicy.BlockedApps"/>
/// (via <see cref="AppBlockPolicy"/>) et seulement si
/// <see cref="AppPolicy.FirewallEnabled"/> est vrai. Aucun blocage agressif
/// automatique : une détection ETW produit une alerte, jamais un blocage de sa
/// propre initiative.
/// </para>
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class MonitoringWorker : BackgroundService
{
    private readonly ILogger<MonitoringWorker> _logger;
    private readonly AppPolicy _policy;
    private readonly IFileMonitor _fileMonitor;
    private readonly IProcessWatcher _processWatcher;
    private readonly IFirewall _firewall;

    public MonitoringWorker(
        ILogger<MonitoringWorker> logger,
        AppPolicy policy,
        IFileMonitor fileMonitor,
        IProcessWatcher processWatcher,
        IFirewall firewall)
    {
        _logger = logger;
        _policy = policy;
        _fileMonitor = fileMonitor;
        _processWatcher = processWatcher;
        _firewall = firewall;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_policy.Enabled)
        {
            _logger.LogWarning("Protection désactivée dans la politique : le service ne surveille rien.");
            return Task.CompletedTask;
        }

        if (!WindowsAdmin.IsAdministrator())
        {
            _logger.LogError(
                "Droits administrateur requis pour la surveillance ETW et le pare-feu. "
                + "Le service doit s'exécuter en tant qu'administrateur (compte LocalSystem).");
            // On ne tente pas de démarrer l'ETW sans élévation : échec propre.
            return Task.CompletedTask;
        }

        _logger.LogInformation(
            "Démarrage de la surveillance. Pare-feu {FwState}, {BlockedCount} application(s) listée(s) au blocage.",
            _policy.FirewallEnabled ? "activé" : "désactivé",
            _policy.BlockedApps.Count);

        _fileMonitor.OnAlert += OnFileAlert;
        _processWatcher.OnProcess += OnProcessEvent;

        try
        {
            if (_policy.MonitorSensitiveFiles)
            {
                _fileMonitor.Start();
                _logger.LogInformation("Surveillance ETW des fichiers sensibles active (détection seulement).");
            }

            _processWatcher.Start();
            _logger.LogInformation("Observation ETW des processus active.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec du démarrage de la surveillance ETW.");
        }

        return Task.CompletedTask;
    }

    private void OnFileAlert(object? sender, Alert alert)
    {
        // Détection pure : on journalise, on ne bloque pas le fichier (minifilter = futur).
        _logger.LogWarning(
            "ALERTE fichier [{Severity}] {Title} — {Description}",
            alert.Severity, alert.Title, alert.Description);
    }

    private void OnProcessEvent(object? sender, ProcessEvent e)
    {
        if (!e.Started) return;
        if (!_policy.FirewallEnabled) return;

        // Blocage UNIQUEMENT si l'exécutable est explicitement listé.
        if (!AppBlockPolicy.ShouldBlock(_policy, e.ExecutablePath)) return;

        _logger.LogWarning(
            "Application listée au blocage détectée : {Path} (PID {Pid}). Pose d'une règle pare-feu sortante.",
            e.ExecutablePath, e.ProcessId);

        _ = BlockSafelyAsync(e.ProcessId);
    }

    private async Task BlockSafelyAsync(int processId)
    {
        try
        {
            await _firewall.BlockProcessAsync(processId).ConfigureAwait(false);
            _logger.LogInformation("Règle de blocage posée pour le PID {Pid}.", processId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Échec de la pose de la règle de pare-feu pour le PID {Pid}.", processId);
        }
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _fileMonitor.OnAlert -= OnFileAlert;
        _processWatcher.OnProcess -= OnProcessEvent;
        try { _fileMonitor.Stop(); } catch { /* best-effort */ }
        try { _processWatcher.Stop(); } catch { /* best-effort */ }
        _logger.LogInformation("Surveillance arrêtée.");
        return base.StopAsync(cancellationToken);
    }
}
