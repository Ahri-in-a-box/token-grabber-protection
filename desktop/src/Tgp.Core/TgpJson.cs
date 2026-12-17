using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tgp.Core;

/// <summary>
/// Options de sérialisation partagées, choisies pour rester compatibles au fil
/// avec l'extension : propriétés en camelCase et enums en kebab-case
/// (<c>token-access</c>, <c>warning</c>…).
/// </summary>
public static class TgpJson
{
    public static JsonSerializerOptions Options { get; } = Build();

    private static JsonSerializerOptions Build()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };
        // Enums -> chaînes kebab-case : AlertCategory.TokenAccess => "token-access".
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower));
        return options;
    }
}
