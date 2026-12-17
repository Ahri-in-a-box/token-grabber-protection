using System.Text.Json;
using Tgp.Core;
using Tgp.Core.Models;
using Tgp.NativeMessaging;
using Xunit;

namespace Tgp.NativeMessaging.Tests;

/// <summary>Parsing des commandes et des messages entrants du pont.</summary>
public class ProtocolTests
{
    [Fact]
    public void HostName_MatchesExtension() =>
        Assert.Equal("com.tgp.desktop", NativeMessagingProtocol.HostName);

    [Fact]
    public void ParseCommand_LockSessions()
    {
        const string json = """{"type":"lock-sessions","reason":"compromission"}""";
        var cmd = Assert.IsType<LockSessionsCommand>(NativeMessages.ParseCommand(json));
        Assert.Equal("compromission", cmd.Reason);
    }

    [Fact]
    public void ParseCommand_PurgeCookies_WithDomain()
    {
        const string json = """{"type":"purge-cookies","domain":"discord.com"}""";
        var cmd = Assert.IsType<PurgeCookiesCommand>(NativeMessages.ParseCommand(json));
        Assert.Equal("discord.com", cmd.Domain);
    }

    [Fact]
    public void ParseCommand_PurgeCookies_WithoutDomain()
    {
        const string json = """{"type":"purge-cookies"}""";
        var cmd = Assert.IsType<PurgeCookiesCommand>(NativeMessages.ParseCommand(json));
        Assert.Null(cmd.Domain);
    }

    [Fact]
    public void ParseCommand_UnknownType_ReturnsNull() =>
        Assert.Null(NativeMessages.ParseCommand("""{"type":"nope"}"""));

    [Fact]
    public void PeekType_DetectsInboundTypes()
    {
        var alert = JsonSerializer.SerializeToUtf8Bytes(
            new AlertMessage { Alert = new Alert() }, TgpJson.Options);
        Assert.Equal(InboundType.Alert, NativeMessages.PeekType(alert));

        var session = JsonSerializer.SerializeToUtf8Bytes(new SessionMessage(), TgpJson.Options);
        Assert.Equal(InboundType.Session, NativeMessages.PeekType(session));
    }

    [Fact]
    public async Task Host_RaisesOnAlert_ForIncomingAlertMessage()
    {
        var incoming = new AlertMessage
        {
            Alert = Alert.Create(AlertCategory.Exfiltration, Severity.Critical, "exfil", "desc"),
        };

        using var input = new MemoryStream();
        await NativeMessageFraming.WriteMessageAsync(input, incoming);
        input.Position = 0;

        using var output = new MemoryStream();
        var host = new NativeMessagingHost(input, output);

        Alert? received = null;
        host.OnAlert += (_, a) => received = a;

        await host.RunAsync(); // s'arrête à l'EOF du MemoryStream.

        Assert.NotNull(received);
        Assert.Equal(AlertCategory.Exfiltration, received!.Category);
    }

    [Fact]
    public async Task Host_SendsFramedCommand_ToOutputStream()
    {
        using var input = new MemoryStream();   // vide -> RunAsync non appelé.
        using var output = new MemoryStream();
        var host = new NativeMessagingHost(input, output);

        await host.LockSessionsAsync("alerte critique");

        output.Position = 0;
        var payload = await NativeMessageFraming.ReadMessageAsync(output);
        var cmd = JsonSerializer.Deserialize<LockSessionsCommand>(payload!, TgpJson.Options)!;
        Assert.Equal("lock-sessions", cmd.Type);
        Assert.Equal("alerte critique", cmd.Reason);
    }
}
