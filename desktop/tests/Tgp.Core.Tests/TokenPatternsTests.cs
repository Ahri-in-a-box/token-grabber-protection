using Tgp.Core;
using Xunit;

namespace Tgp.Core.Tests;

/// <summary>
/// Parité avec le banc de test de l'extension
/// (<c>extension/test/detection.test.ts</c>, section Tokens).
/// </summary>
public class TokenPatternsTests
{
    [Fact]
    public void Jwt_IsRecognized()
    {
        const string jwt = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.abcDEF123456";
        Assert.True(TokenPatterns.ContainsToken(jwt));
        Assert.Equal("jwt", TokenPatterns.FindToken(jwt)!.Value.Kind);
    }

    [Fact]
    public void GithubPat_IsRecognized()
    {
        var token = "ghp_" + new string('a', 36);
        Assert.Equal("github", TokenPatterns.FindToken(token)!.Value.Kind);
    }

    [Theory]
    // 1er segment entre 23 et 28, 2e de 6, 3e de 27+.
    [InlineData(24, 6, 30)]
    [InlineData(23, 6, 27)]
    [InlineData(28, 6, 40)]
    public void DiscordToken_IsRecognized(int a, int b, int c)
    {
        var token = $"{new string('N', a)}.{new string('x', b)}.{new string('y', c)}";
        Assert.Equal("discord", TokenPatterns.FindToken(token)!.Value.Kind);
    }

    [Fact]
    public void PlainText_IsNotAToken()
    {
        Assert.False(TokenPatterns.ContainsToken("bonjour le monde"));
        Assert.Null(TokenPatterns.FindToken("bonjour le monde"));
    }

    [Fact]
    public void LowEntropyRepeatedString_IsIgnored()
    {
        var repeated = new string('x', 40);
        var match = TokenPatterns.FindToken(repeated);
        // Soit pas de correspondance, soit en tout cas pas "high-entropy".
        Assert.NotEqual("high-entropy", match?.Kind);
    }

    [Fact]
    public void HighEntropyString_IsDetectedAsGeneric()
    {
        // Chaîne hex réaliste (>=32 chars), entropie >= 3.5.
        const string secret = "9f8c2a1b7e4d6039af5b1c2d3e4f50718293a4b5";
        Assert.Equal("high-entropy", TokenPatterns.FindToken(secret)!.Value.Kind);
    }

    [Fact]
    public void Redacted_NeverLeaksFullToken()
    {
        var token = "ghp_" + new string('a', 36);
        var redacted = TokenPatterns.FindToken(token)!.Value.Redacted;
        Assert.Contains("…", redacted);
        Assert.DoesNotContain(token, redacted);
    }

    [Fact]
    public void ShannonEntropy_IsZeroForUniformString()
    {
        Assert.Equal(0, TokenPatterns.ShannonEntropy(new string('x', 40)));
    }
}
