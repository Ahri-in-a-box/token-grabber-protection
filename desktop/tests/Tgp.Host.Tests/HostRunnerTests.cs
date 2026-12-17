using System.Text.Json;
using Tgp.Core;
using Tgp.Core.Models;
using Tgp.Host;
using Tgp.NativeMessaging;
using Xunit;

namespace Tgp.Host.Tests;

/// <summary>
/// Vérifie le câblage bout-à-bout de l'hôte : un message <c>alert</c> entrant,
/// encadré selon le protocole, traverse la logique de l'hôte et ressort (ou non)
/// sous forme de commande encadrée sur le flux de sortie.
/// </summary>
public class HostRunnerTests
{
    /// <summary>Écrit une pile de messages encadrés dans un flux relu depuis le début.</summary>
    private static async Task<MemoryStream> FramedInputAsync(params object[] messages)
    {
        var ms = new MemoryStream();
        foreach (var m in messages)
            await NativeMessageFraming.WriteMessageAsync(ms, m);
        ms.Position = 0;
        return ms;
    }

    [Fact]
    public async Task CriticalExfiltrationAlert_EmitsLockSessionsCommand()
    {
        var incoming = new AlertMessage
        {
            Alert = Alert.Create(
                AlertCategory.Exfiltration, Severity.Critical,
                "Exfiltration détectée", "token envoyé vers un tiers",
                url: "https://evil.example/collect", domain: "evil.example"),
        };

        using var input = await FramedInputAsync(incoming);
        using var output = new MemoryStream();

        var runner = new HostRunner(input, output);
        await runner.RunAsync(); // s'arrête à l'EOF du flux d'entrée.

        // Une commande a été émise : on la relit via le framing.
        output.Position = 0;
        byte[]? framed = await NativeMessageFraming.ReadMessageAsync(output);
        Assert.NotNull(framed);

        var cmd = NativeMessages.ParseCommand(
            System.Text.Encoding.UTF8.GetString(framed!));
        var lockCmd = Assert.IsType<LockSessionsCommand>(cmd);
        Assert.Equal("lock-sessions", lockCmd.Type);
        Assert.Contains("evil.example", lockCmd.Reason);

        // Rien d'autre ne suit cette commande.
        Assert.Null(await NativeMessageFraming.ReadMessageAsync(output));
    }

    [Fact]
    public async Task NonCriticalAlert_EmitsNoCommand()
    {
        var incoming = new AlertMessage
        {
            Alert = Alert.Create(
                AlertCategory.Phishing, Severity.Warning,
                "Phishing probable", "domaine suspect", domain: "paypa1.example"),
        };

        using var input = await FramedInputAsync(incoming);
        using var output = new MemoryStream();

        var runner = new HostRunner(input, output);
        await runner.RunAsync();

        output.Position = 0;
        Assert.Null(await NativeMessageFraming.ReadMessageAsync(output)); // aucune sortie.
    }

    [Fact]
    public async Task AlertAndSession_AreLogged_SessionProducesNoCommand()
    {
        var alertMsg = new AlertMessage
        {
            Alert = Alert.Create(AlertCategory.Exfiltration, Severity.Warning, "warn", "desc"),
        };
        byte[] sessionJson = JsonSerializer.SerializeToUtf8Bytes(
            new { type = "session", domains = new[] { "discord.com" } }, TgpJson.Options);

        var input = new MemoryStream();
        await NativeMessageFraming.WriteMessageAsync(input, alertMsg);
        // message "session" brut (dictionnaire libre) écrit via framing manuel.
        await WriteRawFramedAsync(input, sessionJson);
        input.Position = 0;

        using var output = new MemoryStream();
        var lines = new List<string>();
        var runner = new HostRunner(input, output, lines.Add);
        await runner.RunAsync();
        input.Dispose();

        Assert.Contains(lines, l => l.StartsWith("ALERT"));
        Assert.Contains(lines, l => l.StartsWith("SESSION"));
        output.Position = 0;
        Assert.Null(await NativeMessageFraming.ReadMessageAsync(output));
    }

    private static async Task WriteRawFramedAsync(Stream output, byte[] jsonUtf8)
    {
        byte[] header = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(header, jsonUtf8.Length);
        await output.WriteAsync(header);
        await output.WriteAsync(jsonUtf8);
    }
}
