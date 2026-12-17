using System.Text.Json.Serialization;

namespace Tgp.Core.Models;

/// <summary>
/// Catégorie d'une alerte de sécurité.
/// <para>
/// Les quatre premières valeurs reflètent <c>AlertCategory</c> de l'extension
/// (<c>extension/src/lib/types.ts</c>). <see cref="FileAccess"/> et
/// <see cref="Network"/> sont propres à l'app desktop (surveillance de fichiers
/// sensibles, pare-feu par application).
/// </para>
/// <remarks>
/// Sérialisées en kebab-case (<c>token-access</c>, <c>file-access</c>…) pour
/// rester compatibles avec les chaînes émises par l'extension.
/// </remarks>
/// </summary>
public enum AlertCategory
{
    Phishing,
    Exfiltration,
    OAuth,
    TokenAccess,
    FileAccess,
    Network,
}

/// <summary>Gravité d'une alerte. Reflète <c>Severity</c> de l'extension.</summary>
public enum Severity
{
    Info,
    Warning,
    Critical,
}

/// <summary>
/// Une alerte de sécurité enregistrée puis affichée à l'utilisateur.
/// Miroir de l'interface <c>Alert</c> de l'extension, afin que le pont Native
/// Messaging soit compatible au fil (wire-compatible) dans les deux sens.
/// </summary>
public sealed class Alert
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("category")]
    public AlertCategory Category { get; set; }

    [JsonPropertyName("severity")]
    public Severity Severity { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    /// <summary>URL ou domaine concerné.</summary>
    [JsonPropertyName("url")]
    public string Url { get; set; } = string.Empty;

    [JsonPropertyName("domain")]
    public string Domain { get; set; } = string.Empty;

    /// <summary>Horodatage en millisecondes depuis l'epoch Unix (comme l'extension).</summary>
    [JsonPropertyName("timestamp")]
    public long Timestamp { get; set; }

    /// <summary>L'action a-t-elle été bloquée (true) ou seulement signalée (false) ?</summary>
    [JsonPropertyName("blocked")]
    public bool Blocked { get; set; }

    /// <summary>Infos complémentaires spécifiques à la catégorie (sérialisables).</summary>
    [JsonPropertyName("details")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, object?>? Details { get; set; }

    /// <summary>Fabrique une alerte horodatée à l'instant courant.</summary>
    public static Alert Create(
        AlertCategory category,
        Severity severity,
        string title,
        string description,
        string url = "",
        string domain = "",
        bool blocked = false,
        Dictionary<string, object?>? details = null) => new()
        {
            Id = Guid.NewGuid().ToString("N"),
            Category = category,
            Severity = severity,
            Title = title,
            Description = description,
            Url = url,
            Domain = domain,
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Blocked = blocked,
            Details = details,
        };
}
