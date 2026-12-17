using System.Text.Json;
using System.Text.Json.Serialization;
using Tgp.Core;
using Tgp.Core.Models;

namespace Tgp.NativeMessaging;

/// <summary>
/// Contrats de messages du pont Native Messaging, fidèles à
/// <c>extension/src/background/native-host.ts</c>. Tout est sérialisé en
/// camelCase (voir <see cref="TgpJson"/>) pour rester compatible avec
/// l'extension.
/// </summary>
public static class NativeMessagingProtocol
{
    /// <summary>Nom de l'hôte natif enregistré auprès du navigateur.</summary>
    public const string HostName = "com.tgp.desktop";
}

// --- Entrants : extension -> desktop ---------------------------------------

/// <summary>Type discriminant des messages entrants (champ <c>type</c>).</summary>
public enum InboundType
{
    Unknown,
    Alert,
    Session,
}

/// <summary>Message entrant <c>{ type: "alert", alert }</c>.</summary>
public sealed class AlertMessage
{
    [JsonPropertyName("type")]
    public string Type => "alert";

    [JsonPropertyName("alert")]
    public Alert Alert { get; set; } = new();
}

/// <summary>
/// Message entrant <c>{ type: "session", ... }</c>. Les propriétés
/// supplémentaires de l'état de session sont conservées telles quelles.
/// </summary>
public sealed class SessionMessage
{
    [JsonPropertyName("type")]
    public string Type => "session";

    /// <summary>Propriétés libres accompagnant l'état de session.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement> Payload { get; set; } = new();
}

// --- Sortants : desktop -> extension (commandes) ---------------------------

/// <summary>Commande adressée à l'extension. Voir <c>DesktopCommand</c> côté TS.</summary>
public abstract class DesktopCommand
{
    [JsonPropertyName("type")]
    public abstract string Type { get; }
}

/// <summary>Commande <c>{ type: "lock-sessions", reason }</c>.</summary>
public sealed class LockSessionsCommand : DesktopCommand
{
    public override string Type => "lock-sessions";

    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;
}

/// <summary>Commande <c>{ type: "purge-cookies", domain? }</c>.</summary>
public sealed class PurgeCookiesCommand : DesktopCommand
{
    public override string Type => "purge-cookies";

    /// <summary>Domaine ciblé ; absent = tous les domaines.</summary>
    [JsonPropertyName("domain")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Domain { get; set; }
}

/// <summary>Aides de (dé)sérialisation des messages du pont.</summary>
public static class NativeMessages
{
    /// <summary>Lit le champ <c>type</c> d'un message entrant.</summary>
    public static InboundType PeekType(ReadOnlySpan<byte> utf8Json)
    {
        using var doc = JsonDocument.Parse(utf8Json.ToArray());
        if (doc.RootElement.ValueKind == JsonValueKind.Object
            && doc.RootElement.TryGetProperty("type", out var t)
            && t.ValueKind == JsonValueKind.String)
        {
            return t.GetString() switch
            {
                "alert" => InboundType.Alert,
                "session" => InboundType.Session,
                _ => InboundType.Unknown,
            };
        }
        return InboundType.Unknown;
    }

    /// <summary>Désérialise une commande entrante (côté extension) par son <c>type</c>.</summary>
    public static DesktopCommand? ParseCommand(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object
            || !doc.RootElement.TryGetProperty("type", out var t)
            || t.ValueKind != JsonValueKind.String)
            return null;

        return t.GetString() switch
        {
            "lock-sessions" => JsonSerializer.Deserialize<LockSessionsCommand>(json, TgpJson.Options),
            "purge-cookies" => JsonSerializer.Deserialize<PurgeCookiesCommand>(json, TgpJson.Options),
            _ => null,
        };
    }
}
