using Tgp.Core.Models;
using Tgp.Windows.Firewall;
using Xunit;

namespace Tgp.Windows.Tests;

/// <summary>
/// Décisions de blocage par application à partir de la politique — logique pure.
/// Vérifie surtout le <b>défaut sûr</b> : rien n'est bloqué sans entrée explicite.
/// </summary>
public class AppBlockPolicyTests
{
    private static AppPolicy FirewallOn(params string[] blocked)
    {
        var p = AppPolicy.Default;
        p.FirewallEnabled = true;
        p.BlockedApps.AddRange(blocked);
        return p;
    }

    [Fact]
    public void DefaultPolicy_BlocksNothing_SafeDefault()
    {
        var policy = AppPolicy.Default; // FirewallEnabled = false, BlockedApps vide
        Assert.False(AppBlockPolicy.ShouldBlock(policy, @"C:\Tools\grabber.exe"));
    }

    [Fact]
    public void FirewallEnabledButEmptyList_BlocksNothing()
    {
        var policy = FirewallOn(); // liste vide
        Assert.False(AppBlockPolicy.ShouldBlock(policy, @"C:\Tools\grabber.exe"));
    }

    [Fact]
    public void ListedExecutable_IsBlocked_WhenFirewallOn()
    {
        var policy = FirewallOn(@"C:\Tools\grabber.exe");
        Assert.True(AppBlockPolicy.ShouldBlock(policy, @"C:\Tools\grabber.exe"));
    }

    [Fact]
    public void ListedByFileNameOnly_MatchesFullPath()
    {
        var policy = FirewallOn("grabber.exe");
        Assert.True(AppBlockPolicy.ShouldBlock(policy, @"C:\wherever\grabber.exe"));
    }

    [Fact]
    public void Matching_IsCaseInsensitive()
    {
        var policy = FirewallOn("GRABBER.EXE");
        Assert.True(AppBlockPolicy.ShouldBlock(policy, @"C:\Tools\grabber.exe"));
    }

    [Fact]
    public void ListedButFirewallDisabled_IsNotBlocked()
    {
        var policy = AppPolicy.Default;
        policy.FirewallEnabled = false;
        policy.BlockedApps.Add(@"C:\Tools\grabber.exe");
        Assert.False(AppBlockPolicy.ShouldBlock(policy, @"C:\Tools\grabber.exe"));
    }

    [Fact]
    public void ProtectionDisabled_IsNotBlocked()
    {
        var policy = FirewallOn(@"C:\Tools\grabber.exe");
        policy.Enabled = false;
        Assert.False(AppBlockPolicy.ShouldBlock(policy, @"C:\Tools\grabber.exe"));
    }

    [Fact]
    public void UnlistedExecutable_IsNotBlocked()
    {
        var policy = FirewallOn(@"C:\Tools\grabber.exe");
        Assert.False(AppBlockPolicy.ShouldBlock(policy, @"C:\Windows\explorer.exe"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void EmptyExecutablePath_IsNotBlocked(string? path)
    {
        var policy = FirewallOn("grabber.exe");
        Assert.False(AppBlockPolicy.ShouldBlock(policy, path));
    }

    [Fact]
    public void ResolveRules_DeduplicatesAndSkipsUnlisted()
    {
        var policy = FirewallOn("grabber.exe");
        var candidates = new[]
        {
            @"C:\a\grabber.exe",
            @"C:\a\grabber.exe",   // doublon exact
            @"C:\b\legit.exe",      // non listé
        };

        var rules = AppBlockPolicy.ResolveRules(policy, candidates);

        Assert.Single(rules);
        Assert.Equal(@"C:\a\grabber.exe", rules[0].ApplicationPath);
        Assert.Equal(FirewallAction.Block, rules[0].Action);
    }

    [Fact]
    public void ResolveRules_EmptyWhenNothingMatches()
    {
        var policy = FirewallOn("grabber.exe");
        var rules = AppBlockPolicy.ResolveRules(policy, new[] { @"C:\b\legit.exe" });
        Assert.Empty(rules);
    }
}
