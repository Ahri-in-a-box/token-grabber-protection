using Tgp.Core.Services;
using Tgp.Windows.Monitoring;
using Xunit;

namespace Tgp.Windows.Tests;

/// <summary>
/// Rapprochement des chemins observés avec les gabarits « token store » —
/// logique pure, aucune API Windows, aucun accès disque.
/// </summary>
public class SensitivePathResolverTests
{
    private readonly SensitivePathResolver _resolver = new();

    [Fact]
    public void Match_DiscordLevelDb_UnderWindowsAppData()
    {
        var path = @"C:\Users\bob\AppData\Roaming\discord\Local Storage\leveldb\0001.ldb";
        Assert.Equal(SensitivePaths.DiscordLevelDb, _resolver.Match(path));
        Assert.True(_resolver.IsSensitive(path));
    }

    [Fact]
    public void Match_ChromeCookies_UnderLocalAppData()
    {
        var path = @"C:\Users\bob\AppData\Local\Google\Chrome\Default\Network\Cookies";
        Assert.Equal(SensitivePaths.ChromeCookies, _resolver.Match(path));
    }

    [Fact]
    public void Match_AwsCredentials_UnderUserProfile()
    {
        var path = @"C:\Users\bob\.aws\credentials";
        Assert.Equal(SensitivePaths.AwsCredentials, _resolver.Match(path));
    }

    [Fact]
    public void Match_NonSensitivePath_ReturnsNull()
    {
        Assert.Null(_resolver.Match(@"C:\Users\bob\Documents\notes.txt"));
        Assert.False(_resolver.IsSensitive(@"C:\Users\bob\Documents\notes.txt"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Match_EmptyInput_ReturnsNull(string? path)
    {
        Assert.Null(_resolver.Match(path));
    }

    [Fact]
    public void Match_IsCaseInsensitiveAndSlashInsensitive()
    {
        // Forward slashes + casse mélangée doivent tout de même matcher.
        var path = "C:/Users/BOB/AppData/Roaming/DISCORD/Local Storage/LevelDB/x.ldb";
        Assert.Equal(SensitivePaths.DiscordLevelDb, _resolver.Match(path));
    }

    [Fact]
    public void ExtraWatchedPaths_AreMatched()
    {
        var resolver = new SensitivePathResolver(new[] { @"MyApp\secrets" });
        Assert.NotNull(resolver.Match(@"C:\Users\bob\AppData\Roaming\MyApp\secrets\vault.db"));
    }
}
