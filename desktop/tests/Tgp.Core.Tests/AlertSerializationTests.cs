using System.Text.Json;
using Tgp.Core;
using Tgp.Core.Models;
using Xunit;

namespace Tgp.Core.Tests;

/// <summary>
/// Vérifie que l'<see cref="Alert"/> se sérialise au format attendu par
/// l'extension : propriétés camelCase, enums en kebab-case.
/// </summary>
public class AlertSerializationTests
{
    [Fact]
    public void Category_SerializesAsKebabCase()
    {
        var alert = new Alert { Category = AlertCategory.TokenAccess, Severity = Severity.Warning };
        var json = JsonSerializer.Serialize(alert, TgpJson.Options);

        Assert.Contains("\"category\":\"token-access\"", json);
        Assert.Contains("\"severity\":\"warning\"", json);
    }

    [Fact]
    public void RoundTrip_PreservesValues()
    {
        var original = Alert.Create(
            AlertCategory.FileAccess, Severity.Critical,
            "titre", "desc", url: "/x", domain: "example.com", blocked: true);

        var json = JsonSerializer.Serialize(original, TgpJson.Options);
        var back = JsonSerializer.Deserialize<Alert>(json, TgpJson.Options)!;

        Assert.Equal(original.Category, back.Category);
        Assert.Equal(original.Severity, back.Severity);
        Assert.Equal(original.Domain, back.Domain);
        Assert.True(back.Blocked);
    }

    [Fact]
    public void Deserializes_ExtensionStyleCategoryStrings()
    {
        const string json = """
        {"id":"1","category":"oauth","severity":"info","title":"t","description":"d",
         "url":"u","domain":"d","timestamp":123,"blocked":false}
        """;
        var alert = JsonSerializer.Deserialize<Alert>(json, TgpJson.Options)!;
        Assert.Equal(AlertCategory.OAuth, alert.Category);
        Assert.Equal(Severity.Info, alert.Severity);
    }
}
