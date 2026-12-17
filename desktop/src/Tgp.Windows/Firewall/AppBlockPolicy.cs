// Tgp.Windows — NÉCESSITE WINDOWS + DROITS ADMINISTRATEUR À L'EXÉCUTION.
using Tgp.Core.Models;

namespace Tgp.Windows.Firewall;

/// <summary>
/// Décide si une application doit être bloquée par le pare-feu, à partir de la
/// <see cref="AppPolicy"/>. Logique <b>pure et testable</b> (aucun appel COM).
/// <para>
/// <b>Défaut SÛR et non destructeur :</b> on ne bloque JAMAIS de notre propre
/// initiative. Une application n'est bloquée que si la protection est active,
/// le pare-feu activé, <i>et</i> l'exécutable est explicitement listé dans
/// <see cref="AppPolicy.BlockedApps"/>. Liste vide (défaut) ⇒ aucun blocage.
/// </para>
/// </summary>
public static class AppBlockPolicy
{
    /// <summary>
    /// Faut-il bloquer le trafic sortant de l'exécutable <paramref name="executablePath"/> ?
    /// </summary>
    public static bool ShouldBlock(AppPolicy policy, string? executablePath)
    {
        if (policy is null) return false;
        if (!policy.Enabled || !policy.FirewallEnabled) return false;
        if (string.IsNullOrWhiteSpace(executablePath)) return false;
        if (policy.BlockedApps is null || policy.BlockedApps.Count == 0) return false;

        var fullPath = executablePath.Trim();
        var fileName = System.IO.Path.GetFileName(fullPath);

        foreach (var entry in policy.BlockedApps)
        {
            if (string.IsNullOrWhiteSpace(entry)) continue;
            var candidate = entry.Trim();

            // 1) Correspondance exacte sur le chemin complet.
            if (PathEquals(candidate, fullPath)) return true;

            // 2) L'entrée est un simple nom de fichier (ex. « grabber.exe »).
            if (string.Equals(candidate, fileName, StringComparison.OrdinalIgnoreCase)) return true;

            // 3) L'entrée est un chemin dont seul le nom de fichier doit matcher.
            var entryFile = System.IO.Path.GetFileName(candidate);
            if (!string.IsNullOrEmpty(entryFile)
                && string.Equals(entryFile, fileName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Résout la liste des règles de blocage à poser pour une politique donnée,
    /// à partir des chemins d'exécutables <b>absolus</b> candidats observés.
    /// Pur : ne pose rien, renvoie simplement les spécifications de règles.
    /// </summary>
    public static IReadOnlyList<WindowsFirewallRule> ResolveRules(
        AppPolicy policy,
        IEnumerable<string> candidateExecutablePaths)
    {
        var rules = new List<WindowsFirewallRule>();
        if (candidateExecutablePaths is null) return rules;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in candidateExecutablePaths)
        {
            if (!ShouldBlock(policy, path)) continue;
            if (!seen.Add(path.Trim())) continue;
            rules.Add(WindowsFirewallRule.BlockOutbound(path.Trim()));
        }

        return rules;
    }

    private static bool PathEquals(string a, string b)
    {
        try
        {
            return string.Equals(
                System.IO.Path.GetFullPath(a),
                System.IO.Path.GetFullPath(b),
                StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            // Chemins non normalisables (ex. simple nom) : comparaison brute.
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }
}
