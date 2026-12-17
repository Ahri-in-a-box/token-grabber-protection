using System.Text.Json;
using Tgp.Core;
using Tgp.Core.Models;

namespace Tgp.NativeMessaging;

/// <summary>
/// Hôte Native Messaging portable. Lit les messages entrants de l'extension sur
/// un flux d'entrée et écrit les commandes sortantes sur un flux de sortie.
/// <para>
/// Les flux sont <b>injectables</b> : en production on passe
/// <c>Console.OpenStandardInput()</c> / <c>Console.OpenStandardOutput()</c> ;
/// en test, de simples <see cref="MemoryStream"/>.
/// </para>
/// </summary>
public sealed class NativeMessagingHost
{
    private readonly Stream _input;
    private readonly Stream _output;
    private readonly JsonSerializerOptions _options;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    /// <summary>Déclenché pour chaque <c>{ type:"alert", ... }</c> reçu.</summary>
    public event EventHandler<Alert>? OnAlert;

    /// <summary>Déclenché pour chaque <c>{ type:"session", ... }</c> reçu.</summary>
    public event EventHandler<SessionMessage>? OnSession;

    public NativeMessagingHost(Stream input, Stream output, JsonSerializerOptions? options = null)
    {
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _output = output ?? throw new ArgumentNullException(nameof(output));
        _options = options ?? TgpJson.Options;
    }

    /// <summary>
    /// Boucle de lecture : traite les messages entrants jusqu'à la fermeture du
    /// flux (EOF) ou l'annulation. Chaque message valide déclenche l'événement
    /// correspondant ; un message illisible est ignoré sans interrompre la boucle.
    /// </summary>
    public async Task RunAsync(CancellationToken ct = default)
    {
        while (!ct.IsCancellationRequested)
        {
            byte[]? payload = await NativeMessageFraming.ReadMessageAsync(_input, ct).ConfigureAwait(false);
            if (payload is null) break; // EOF : l'extension a fermé le canal.

            Dispatch(payload);
        }
    }

    private void Dispatch(byte[] payload)
    {
        try
        {
            switch (NativeMessages.PeekType(payload))
            {
                case InboundType.Alert:
                    var alertMsg = JsonSerializer.Deserialize<AlertMessage>(payload, _options);
                    if (alertMsg is not null) OnAlert?.Invoke(this, alertMsg.Alert);
                    break;

                case InboundType.Session:
                    var sessionMsg = JsonSerializer.Deserialize<SessionMessage>(payload, _options);
                    if (sessionMsg is not null) OnSession?.Invoke(this, sessionMsg);
                    break;

                // Message inconnu : ignoré par prudence (compat ascendante).
            }
        }
        catch (JsonException)
        {
            // Message malformé : on l'ignore plutôt que de tuer la boucle.
        }
    }

    /// <summary>Envoie à l'extension l'ordre de verrouiller les sessions.</summary>
    public Task LockSessionsAsync(string reason, CancellationToken ct = default) =>
        SendAsync(new LockSessionsCommand { Reason = reason }, ct);

    /// <summary>Envoie à l'extension l'ordre de purger les cookies (d'un domaine, ou de tous).</summary>
    public Task PurgeCookiesAsync(string? domain = null, CancellationToken ct = default) =>
        SendAsync(new PurgeCookiesCommand { Domain = domain }, ct);

    /// <summary>Écrit une commande encadrée sur le flux de sortie (sérialisée accès concurrent).</summary>
    public async Task SendAsync<T>(T command, CancellationToken ct = default) where T : DesktopCommand
    {
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            // Sérialisation par type d'exécution (object) : sans cela, un appel
            // avec T = DesktopCommand (type abstrait) n'émettrait que les
            // propriétés de la base et perdrait p. ex. "reason"/"domain".
            await NativeMessageFraming.WriteMessageAsync(
                _output, (object)command, _options, ct).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }
}
