// Tgp.Windows — NÉCESSITE WINDOWS + DROITS ADMINISTRATEUR À L'EXÉCUTION.
namespace Tgp.Windows.Firewall;

/// <summary>Sens d'une règle de pare-feu (valeurs = constantes COM NET_FW_RULE_DIRECTION_*).</summary>
public enum FirewallDirection
{
    Inbound = 1,  // NET_FW_RULE_DIRECTION_IN
    Outbound = 2, // NET_FW_RULE_DIRECTION_OUT
}

/// <summary>Action d'une règle de pare-feu (valeurs = constantes COM NET_FW_ACTION_*).</summary>
public enum FirewallAction
{
    Block = 0, // NET_FW_ACTION_BLOCK
    Allow = 1, // NET_FW_ACTION_ALLOW
}

/// <summary>
/// Spécification <b>pure</b> (sans effet de bord) d'une règle de pare-feu par
/// application. Volontairement séparée de l'implémentation COM pour que la
/// construction et le rapprochement des règles soient testables sans
/// administrateur ni API Windows.
/// </summary>
/// <param name="Name">Nom de la règle, tel qu'affiché par le pare-feu Windows.</param>
/// <param name="ApplicationPath">Chemin complet de l'exécutable visé.</param>
/// <param name="Direction">Sens du trafic concerné.</param>
/// <param name="Action">Autoriser ou bloquer.</param>
public sealed record WindowsFirewallRule(
    string Name,
    string ApplicationPath,
    FirewallDirection Direction,
    FirewallAction Action)
{
    /// <summary>Regroupement affiché dans la console du pare-feu Windows.</summary>
    public const string Grouping = "Token Grabber Protection";

    /// <summary>
    /// Préfixe des noms de règles posées par TGP. Sert à ne retirer QUE nos
    /// propres règles (jamais celles de l'utilisateur ou du système).
    /// </summary>
    public const string NamePrefix = "TGP-Block-Outbound";

    /// <summary>Tous les profils réseau (NET_FW_PROFILE2_ALL).</summary>
    public const int AllProfiles = unchecked((int)0x7FFFFFFF);

    /// <summary>
    /// Construit la règle de blocage <b>sortant</b> d'une application donnée.
    /// </summary>
    public static WindowsFirewallRule BlockOutbound(string applicationPath)
    {
        if (string.IsNullOrWhiteSpace(applicationPath))
            throw new ArgumentException("Chemin d'application requis.", nameof(applicationPath));

        var exe = System.IO.Path.GetFileName(applicationPath.Trim());
        if (string.IsNullOrEmpty(exe)) exe = applicationPath.Trim();

        return new WindowsFirewallRule(
            Name: $"{NamePrefix} {exe}",
            ApplicationPath: applicationPath.Trim(),
            Direction: FirewallDirection.Outbound,
            Action: FirewallAction.Block);
    }

    /// <summary>
    /// Vrai si cette règle (par son nom) est une règle gérée par TGP — donc
    /// sûre à retirer. Empêche de toucher aux règles tierces.
    /// </summary>
    public bool IsManagedByTgp =>
        Name.StartsWith(NamePrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>Même test de nom, exposé comme utilitaire statique.</summary>
    public static bool IsManagedRuleName(string? ruleName) =>
        !string.IsNullOrEmpty(ruleName)
        && ruleName.StartsWith(NamePrefix, StringComparison.OrdinalIgnoreCase);
}
