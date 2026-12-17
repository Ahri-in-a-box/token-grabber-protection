using Tgp.Windows;
using Tgp.Windows.Firewall;
using Tgp.Windows.Monitoring;
using Xunit;

namespace Tgp.Windows.Tests;

/// <summary>
/// Tests qui toucheraient RÉELLEMENT au pare-feu Windows (COM) ou à l'ETW kernel.
/// Ils exigent une session Windows interactive <b>administrateur</b> : ce n'est
/// PAS le cas sur la CI (non-admin / non déterministe), donc ils sont
/// <c>Skip</c>és pour garder la CI verte. À exécuter manuellement sur la VM
/// Windows admin (phase de validation end-to-end).
/// </summary>
public class AdminRequiredTests
{
    private const string VmOnly =
        "Nécessite une VM Windows en session administrateur (pare-feu COM / ETW kernel). "
        + "À lancer manuellement, pas sur la CI.";

    [Fact]
    public void WindowsAdmin_IsAdministrator_DoesNotThrow()
    {
        // Sûr partout sous Windows : renvoie simplement un booléen.
        var isAdmin = WindowsAdmin.IsAdministrator();
        Assert.True(isAdmin == true || isAdmin == false);
    }

    [Fact]
    public void ComFirewall_IsSupported_OnWindows()
    {
        var fw = new WindowsFirewallComFirewall();
        Assert.True(fw.IsSupported);
    }

    [Fact]
    public async Task WfpFirewall_Skeleton_ThrowsNotSupported()
    {
        var wfp = new WfpFirewall();
        Assert.False(wfp.IsSupported);
        await Assert.ThrowsAsync<NotSupportedException>(() => wfp.BlockProcessAsync(1234));
    }

    [Fact(Skip = VmOnly)]
    public void ComFirewall_AddAndRemoveRule_RoundTrip()
    {
        // Poserait puis retirerait une vraie règle dans le pare-feu Windows.
        var fw = new WindowsFirewallComFirewall();
        var rule = WindowsFirewallRule.BlockOutbound(@"C:\Windows\System32\notepad.exe");
        fw.AddRule(rule);
        fw.RemoveRuleByName(rule.Name);
    }

    [Fact(Skip = VmOnly)]
    public void EtwFileMonitor_Start_RequiresAdmin()
    {
        // Démarrerait une vraie session ETW kernel (admin requis).
        using var monitor = new EtwFileMonitor(new SensitivePathResolver());
        monitor.Start();
        monitor.Stop();
    }

    [Fact(Skip = VmOnly)]
    public void EtwProcessWatcher_Start_RequiresAdmin()
    {
        var watcher = new EtwProcessWatcher();
        watcher.Start();
        watcher.Stop();
    }
}
