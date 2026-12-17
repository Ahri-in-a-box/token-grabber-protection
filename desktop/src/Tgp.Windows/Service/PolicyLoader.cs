// Tgp.Windows — NÉCESSITE WINDOWS + DROITS ADMINISTRATEUR À L'EXÉCUTION.
using System.Text.Json;
using Tgp.Core;
using Tgp.Core.Models;

namespace Tgp.Windows.Service;

/// <summary>
/// Charge la <see cref="AppPolicy"/> depuis un fichier JSON sous
/// <c>%ProgramData%\Tgp\policy.json</c>, ou renvoie la politique par défaut
/// (sûre : rien n'est bloqué) si le fichier est absent ou illisible.
/// <para>
/// Utilise <see cref="TgpJson"/> pour rester wire-compatible avec l'extension
/// (camelCase + enums kebab-case).
/// </para>
/// </summary>
public static class PolicyLoader
{
    /// <summary>Emplacement par défaut du fichier de politique.</summary>
    public static string DefaultPath =>
        System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Tgp", "policy.json");

    /// <summary>
    /// Charge la politique depuis <paramref name="path"/> (ou
    /// <see cref="DefaultPath"/>). Défaut SÛR en cas d'absence/erreur :
    /// <see cref="AppPolicy.Default"/> (aucune application bloquée).
    /// </summary>
    public static AppPolicy Load(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            if (!File.Exists(path)) return AppPolicy.Default;
            var json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return AppPolicy.Default;
            return JsonSerializer.Deserialize<AppPolicy>(json, TgpJson.Options) ?? AppPolicy.Default;
        }
        catch
        {
            return AppPolicy.Default;
        }
    }
}
