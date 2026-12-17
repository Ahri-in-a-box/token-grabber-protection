using Tgp.Core.Models;
using Tgp.NativeMessaging;

namespace Tgp.Host;

/// <summary>
/// Câblage de l'hôte Native Messaging : branche un <see cref="NativeMessagingHost"/>
/// sur des flux d'entrée/sortie, journalise les messages entrants (hors stdout,
/// réservé au protocole) et applique <see cref="AlertResponsePolicy"/> pour
/// émettre d'éventuelles commandes sortantes.
/// <para>
/// Les flux et le journal sont <b>injectables</b> : en production, les flux
/// standard de la Console et un journal fichier ; en test, des
/// <see cref="MemoryStream"/> et un journal en mémoire.
/// </para>
/// </summary>
public sealed class HostRunner
{
    private readonly NativeMessagingHost _host;
    private readonly Action<string> _log;

    public HostRunner(Stream input, Stream output, Action<string>? log = null)
    {
        _log = log ?? (_ => { });
        _host = new NativeMessagingHost(input, output);
        _host.OnAlert += HandleAlert;
        _host.OnSession += HandleSession;
    }

    /// <summary>Boucle de lecture jusqu'à l'EOF (fermeture du canal par l'extension).</summary>
    public Task RunAsync(CancellationToken ct = default) => _host.RunAsync(ct);

    private void HandleAlert(object? sender, Alert alert)
    {
        _log($"ALERT  [{alert.Severity}] {alert.Category} \"{alert.Title}\" " +
             $"domain={alert.Domain} blocked={alert.Blocked} id={alert.Id}");

        DesktopCommand? command = AlertResponsePolicy.Decide(alert);
        if (command is null) return;

        _log($"COMMAND -> {command.Type} (réponse à l'alerte {alert.Id})");
        // L'événement OnAlert est synchrone ; on sérialise l'envoi ici. Pas de
        // contexte de synchronisation en console, donc pas de risque d'interblocage.
        _host.SendAsync(command).GetAwaiter().GetResult();
    }

    private void HandleSession(object? sender, SessionMessage session)
    {
        string keys = session.Payload.Count == 0
            ? "(vide)"
            : string.Join(", ", session.Payload.Keys);
        _log($"SESSION champs: {keys}");
    }
}
