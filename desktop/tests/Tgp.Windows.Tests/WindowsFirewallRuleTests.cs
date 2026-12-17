using Tgp.Windows.Firewall;
using Xunit;

namespace Tgp.Windows.Tests;

/// <summary>
/// Construction et rapprochement des règles de pare-feu — logique pure, aucun
/// appel COM, aucun administrateur requis.
/// </summary>
public class WindowsFirewallRuleTests
{
    [Fact]
    public void BlockOutbound_BuildsBlockingOutboundRule()
    {
        var rule = WindowsFirewallRule.BlockOutbound(@"C:\Tools\grabber.exe");

        Assert.Equal(FirewallDirection.Outbound, rule.Direction);
        Assert.Equal(FirewallAction.Block, rule.Action);
        Assert.Equal(@"C:\Tools\grabber.exe", rule.ApplicationPath);
    }

    [Fact]
    public void BlockOutbound_NameCarriesPrefixAndExecutableName()
    {
        var rule = WindowsFirewallRule.BlockOutbound(@"C:\Tools\grabber.exe");

        Assert.StartsWith(WindowsFirewallRule.NamePrefix, rule.Name);
        Assert.Contains("grabber.exe", rule.Name);
        Assert.True(rule.IsManagedByTgp);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void BlockOutbound_RejectsEmptyPath(string? path)
    {
        Assert.Throws<ArgumentException>(() => WindowsFirewallRule.BlockOutbound(path!));
    }

    [Fact]
    public void IsManagedRuleName_RecognizesOnlyTgpRules()
    {
        Assert.True(WindowsFirewallRule.IsManagedRuleName($"{WindowsFirewallRule.NamePrefix} grabber.exe"));
        Assert.False(WindowsFirewallRule.IsManagedRuleName("Règle de l'utilisateur"));
        Assert.False(WindowsFirewallRule.IsManagedRuleName(""));
        Assert.False(WindowsFirewallRule.IsManagedRuleName(null));
    }

    [Fact]
    public void BlockOutbound_TrimsSurroundingWhitespace()
    {
        var rule = WindowsFirewallRule.BlockOutbound(@"  C:\Tools\grabber.exe  ");
        Assert.Equal(@"C:\Tools\grabber.exe", rule.ApplicationPath);
    }
}
