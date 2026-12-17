// Tgp.Windows — NÉCESSITE WINDOWS + DROITS ADMINISTRATEUR À L'EXÉCUTION.
using Tgp.Core.Services;

namespace Tgp.Windows.Monitoring;

/// <summary>
/// Rapproche un chemin de fichier <b>observé</b> (p. ex. remonté par ETW) des
/// gabarits « token store » de <see cref="SensitivePaths"/>, plus d'éventuels
/// chemins supplémentaires de la politique.
/// <para>
/// Logique <b>pure et testable</b> (aucune API Windows, aucun accès disque) :
/// on normalise séparateurs et casse, puis on teste l'<i>inclusion</i> du
/// gabarit relatif dans le chemin complet. Cela tolère la résolution
/// d'emplacement propre à Windows (<c>%APPDATA%</c>, <c>%LOCALAPPDATA%</c>,
/// profil utilisateur) sans la coder en dur.
/// </para>
/// </summary>
public sealed class SensitivePathResolver
{
    private readonly IReadOnlyList<(string Fragment, string Label)> _fragments;

    /// <param name="extraPaths">
    /// Chemins/fragments supplémentaires à surveiller (p. ex.
    /// <see cref="Tgp.Core.Models.AppPolicy.WatchedPaths"/>).
    /// </param>
    public SensitivePathResolver(IEnumerable<string>? extraPaths = null)
    {
        var list = new List<(string, string)>();
        foreach (var template in SensitivePaths.All)
            list.Add((Normalize(template), template));

        if (extraPaths is not null)
        {
            foreach (var p in extraPaths)
            {
                if (string.IsNullOrWhiteSpace(p)) continue;
                list.Add((Normalize(p), p.Trim()));
            }
        }

        _fragments = list;
    }

    /// <summary>Normalise un chemin : backslash, casse basse, trim.</summary>
    public static string Normalize(string path) =>
        (path ?? string.Empty).Replace('/', '\\').Trim().ToLowerInvariant();

    /// <summary>
    /// Renvoie le gabarit (libellé d'origine) correspondant au chemin observé,
    /// ou <c>null</c> si le chemin n'est pas sensible.
    /// </summary>
    public string? Match(string? observedFullPath)
    {
        if (string.IsNullOrWhiteSpace(observedFullPath)) return null;

        var norm = Normalize(observedFullPath);
        foreach (var (fragment, label) in _fragments)
        {
            if (fragment.Length == 0) continue;
            if (norm.Contains(fragment, StringComparison.Ordinal))
                return label;
        }
        return null;
    }

    /// <summary>Le chemin observé touche-t-il un emplacement sensible ?</summary>
    public bool IsSensitive(string? observedFullPath) => Match(observedFullPath) is not null;
}
