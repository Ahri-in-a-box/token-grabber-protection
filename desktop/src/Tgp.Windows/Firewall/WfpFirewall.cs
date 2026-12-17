// Tgp.Windows — NÉCESSITE WINDOWS + DROITS ADMINISTRATEUR À L'EXÉCUTION.
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Tgp.Core.Services;

namespace Tgp.Windows.Firewall;

/// <summary>
/// <b>SQUELETTE documenté</b> d'une implémentation <see cref="IFirewall"/> via la
/// Windows Filtering Platform (WFP) <i>brute</i> (<c>fwpuclnt.dll</c>), prévue
/// comme alternative future à <see cref="WindowsFirewallComFirewall"/> derrière
/// la même interface (décision « les deux, COM d'abord »).
/// <para>
/// WFP permet un filtrage plus fin que l'API COM du pare-feu (filtres au niveau
/// ALE <c>FWPM_LAYER_ALE_AUTH_CONNECT_V4/V6</c>, conditions par app id/PID,
/// poids, sous-couches dédiées, filtres transitoires vivant le temps du
/// processus). Au prix d'une complexité nettement supérieure (sessions WFP,
/// transactions, GUID de sous-couche, BLOBs d'app id via
/// <c>FwpmGetAppIdFromFileName0</c>, marshaling de nombreuses structures).
/// </para>
/// <para>
/// Les corps ci-dessous lèvent <see cref="NotSupportedException"/> : les
/// signatures P/Invoke esquissées fixent la cible d'implémentation sans être
/// encore câblées. À implémenter sur la VM Windows admin, étape ultérieure.
/// </para>
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WfpFirewall : IFirewall
{
    private const string NotImplementedMsg =
        "WfpFirewall est un squelette (WFP brut à implémenter). "
        + "Utilisez WindowsFirewallComFirewall (COM) en attendant.";

    // L'implémentation COM est opérationnelle ; ce squelette ne l'est pas encore.
    public bool IsSupported => false;

    public Task BlockProcessAsync(int processId, CancellationToken ct = default) =>
        throw new NotSupportedException(NotImplementedMsg);

    public Task UnblockProcessAsync(int processId, CancellationToken ct = default) =>
        throw new NotSupportedException(NotImplementedMsg);

    // ----------------------------------------------------------------------
    // Esquisse P/Invoke fwpuclnt.dll — cible d'implémentation (NON câblé).
    //
    // Plan d'implémentation :
    //  1. FwpmEngineOpen0  → ouvrir une session (handle moteur WFP).
    //  2. FwpmSubLayerAdd0 → créer une sous-couche TGP dédiée (GUID propre),
    //                        pour isoler/retirer nos filtres proprement.
    //  3. FwpmGetAppIdFromFileName0 → obtenir le FWP_BYTE_BLOB app id du .exe.
    //  4. FwpmFilterAdd0   → ajouter un filtre BLOCK à la couche
    //                        FWPM_LAYER_ALE_AUTH_CONNECT_V4 (et V6), condition
    //                        FWPM_CONDITION_ALE_APP_ID == app id.
    //  5. Retrait : FwpmFilterDeleteById0 / suppression de la sous-couche.
    //  6. FwpmEngineClose0 en fin de vie.
    //
    // NB : plusieurs structures (FWPM_FILTER0, FWPM_FILTER_CONDITION0,
    // FWP_VALUE0, FWP_BYTE_BLOB, FWPM_DISPLAY_DATA0, FWPM_SUBLAYER0) devront
    // être marshalées. On laisse ici les seules signatures d'entrée/sortie du
    // moteur, suffisantes pour matérialiser l'intention.
    // ----------------------------------------------------------------------

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmEngineOpen0(
        [MarshalAs(UnmanagedType.LPWStr)] string? serverName,
        uint authnService,
        IntPtr authIdentity,
        IntPtr session,
        out IntPtr engineHandle);

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmEngineClose0(IntPtr engineHandle);

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmGetAppIdFromFileName0(
        [MarshalAs(UnmanagedType.LPWStr)] string fileName,
        out IntPtr appId); // FWP_BYTE_BLOB**

    // FwpmFilterAdd0 / FwpmSubLayerAdd0 / FwpmFilterDeleteById0 : signatures
    // intentionnellement omises tant que les structures associées ne sont pas
    // définies — voir le plan ci-dessus. TODO(VM Windows admin).
}
