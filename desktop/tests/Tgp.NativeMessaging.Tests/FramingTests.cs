using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Tgp.Core;
using Tgp.Core.Models;
using Tgp.NativeMessaging;
using Xunit;

namespace Tgp.NativeMessaging.Tests;

/// <summary>
/// Parité du cadrage (framing) Native Messaging : préfixe 4 octets little-endian
/// + JSON UTF-8 camelCase, et round-trip encode→décode.
/// </summary>
public class FramingTests
{
    [Fact]
    public void Encode_WritesLittleEndianLengthPrefix()
    {
        var cmd = new LockSessionsCommand { Reason = "test" };
        byte[] framed = NativeMessageFraming.Encode(cmd);

        int prefix = BinaryPrimitives.ReadInt32LittleEndian(framed.AsSpan(0, 4));
        int bodyLen = framed.Length - 4;
        Assert.Equal(bodyLen, prefix);

        var json = Encoding.UTF8.GetString(framed, 4, bodyLen);
        Assert.Contains("\"type\":\"lock-sessions\"", json);  // camelCase + kebab.
        Assert.Contains("\"reason\":\"test\"", json);
    }

    [Fact]
    public void Encode_Then_Decode_RoundTrips()
    {
        var cmd = new PurgeCookiesCommand { Domain = "example.com" };
        byte[] framed = NativeMessageFraming.Encode(cmd);

        var back = NativeMessageFraming.Decode<PurgeCookiesCommand>(framed)!;
        Assert.Equal("purge-cookies", back.Type);
        Assert.Equal("example.com", back.Domain);
    }

    [Fact]
    public async Task WriteMessage_Then_ReadMessage_RoundTrips_OverStreams()
    {
        var alertMsg = new AlertMessage
        {
            Alert = Alert.Create(AlertCategory.TokenAccess, Severity.Critical, "t", "d"),
        };

        using var stream = new MemoryStream();
        await NativeMessageFraming.WriteMessageAsync(stream, alertMsg);
        stream.Position = 0;

        byte[]? payload = await NativeMessageFraming.ReadMessageAsync(stream);
        Assert.NotNull(payload);

        var back = JsonSerializer.Deserialize<AlertMessage>(payload!, TgpJson.Options)!;
        Assert.Equal("alert", back.Type);
        Assert.Equal(AlertCategory.TokenAccess, back.Alert.Category);
    }

    [Fact]
    public async Task ReadMessage_ReturnsNull_AtEndOfStream()
    {
        using var empty = new MemoryStream();
        Assert.Null(await NativeMessageFraming.ReadMessageAsync(empty));
    }
}
