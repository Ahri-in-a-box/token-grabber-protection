// Tgp.Windows — NÉCESSITE WINDOWS + DROITS ADMINISTRATEUR À L'EXÉCUTION.
using System.Runtime.Versioning;
using Tgp.Core.Services;

namespace Tgp.Windows.Firewall;

/// <summary>
/// Implémentation de <see cref="IFirewall"/> via l'API COM du pare-feu Windows
/// (<c>INetFwPolicy2</c>, ProgID <c>HNetCfg.FwPolicy2</c>), en liaison tardive
/// (<see cref="Type.GetTypeFromProgID(string)"/>) pour éviter toute dépendance à
/// un assembly d'interop (<c>NetFwTypeLib</c>) : rien à référencer, rien à
/// embarquer, et la surface reste réduite aux quelques propriétés utilisées.
/// <para>
/// C'est l'implémentation retenue <b>en premier</b> (décision « les deux, COM
/// d'abord ») ; <see cref="WfpFirewall"/> esquisse l'alternative WFP brute
/// derrière la même interface.
/// </para>
/// <para>
/// <b>Droits administrateur requis</b> pour modifier les règles. En leur absence,
/// <see cref="BlockProcessAsync"/>/<see cref="UnblockProcessAsync"/> lèvent une
/// <see cref="UnauthorizedAccessException"/> claire (via <see cref="WindowsAdmin"/>).
/// </para>
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsFirewallComFirewall : IFirewall
{
    // Constantes COM du pare-feu Windows.
    private const int NetFwRuleDirOut = 2;   // NET_FW_RULE_DIRECTION_OUT
    private const int NetFwActionBlock = 0;  // NET_FW_ACTION_BLOCK

    public bool IsSupported => OperatingSystem.IsWindows();

    /// <summary>Bloque tout trafic sortant du processus (résolu en chemin d'exécutable).</summary>
    public Task BlockProcessAsync(int processId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        WindowsAdmin.EnsureAdministrator("ajouter une règle de pare-feu");

        var appPath = ProcessPath.Resolve(processId);
        var rule = WindowsFirewallRule.BlockOutbound(appPath);
        AddRule(rule);
        return Task.CompletedTask;
    }

    /// <summary>Retire la ou les règles TGP visant l'exécutable de ce processus.</summary>
    public Task UnblockProcessAsync(int processId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        WindowsAdmin.EnsureAdministrator("retirer une règle de pare-feu");

        var appPath = ProcessPath.Resolve(processId);
        var rule = WindowsFirewallRule.BlockOutbound(appPath);
        RemoveRuleByName(rule.Name);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Ajoute une règle au pare-feu Windows. Sépare l'intention
    /// (<see cref="WindowsFirewallRule"/>, testable) de l'effet COM (ici).
    /// </summary>
    public void AddRule(WindowsFirewallRule spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        dynamic policy = CreateComInstance("HNetCfg.FwPolicy2",
            "Pare-feu Windows (INetFwPolicy2) indisponible.");
        dynamic fwRule = CreateComInstance("HNetCfg.FWRule",
            "Objet règle de pare-feu (INetFwRule) indisponible.");

        fwRule.Name = spec.Name;
        fwRule.Description = "Règle de blocage posée par Token Grabber Protection.";
        fwRule.ApplicationName = spec.ApplicationPath;
        fwRule.Direction = spec.Direction == FirewallDirection.Outbound ? NetFwRuleDirOut : 1;
        fwRule.Action = spec.Action == FirewallAction.Block ? NetFwActionBlock : 1;
        fwRule.Enabled = true;
        fwRule.Profiles = WindowsFirewallRule.AllProfiles;
        fwRule.Grouping = WindowsFirewallRule.Grouping;

        policy.Rules.Add(fwRule);
    }

    /// <summary>
    /// Retire toutes les règles TGP portant ce nom. Refuse de toucher à une
    /// règle qui n'est pas gérée par TGP (filet de sécurité).
    /// </summary>
    public void RemoveRuleByName(string ruleName)
    {
        if (!WindowsFirewallRule.IsManagedRuleName(ruleName))
        {
            throw new InvalidOperationException(
                $"Refus de retirer une règle non gérée par TGP : « {ruleName} ».");
        }

        dynamic policy = CreateComInstance("HNetCfg.FwPolicy2",
            "Pare-feu Windows (INetFwPolicy2) indisponible.");

        // INetFwRules.Remove peut lever si le nom n'existe pas : on avale
        // silencieusement ce cas (retrait idempotent).
        try
        {
            policy.Rules.Remove(ruleName);
        }
        catch
        {
            // Règle déjà absente : rien à faire.
        }
    }

    private static dynamic CreateComInstance(string progId, string unavailableMessage)
    {
        var type = Type.GetTypeFromProgID(progId);
        if (type is null)
            throw new PlatformNotSupportedException(unavailableMessage);

        var instance = Activator.CreateInstance(type);
        if (instance is null)
            throw new PlatformNotSupportedException(unavailableMessage);

        return instance;
    }
}
