using System.Text.RegularExpressions;

namespace Tgp.Core;

/// <summary>Résultat d'une détection : type de token et valeur masquée.</summary>
/// <param name="Kind">Famille détectée (<c>jwt</c>, <c>github</c>, <c>high-entropy</c>…).</param>
/// <param name="Redacted">Valeur masquée (début…fin) pour l'affichage, jamais le token complet.</param>
public readonly record struct TokenMatch(string Kind, string Redacted);

/// <summary>
/// Reconnaissance de valeurs ressemblant à des tokens/secrets.
/// <para>
/// Réplique fidèle de <c>extension/src/lib/token-patterns.ts</c>. Heuristique :
/// l'objectif est de repérer un token qui part vers un tiers, pas de prouver
/// qu'une chaîne EST un secret. Faux positifs/négatifs attendus.
/// </para>
/// </summary>
public static class TokenPatterns
{
    private sealed record Pattern(string Kind, Regex Re);

    private static Regex R(string pattern, RegexOptions extra = RegexOptions.None) =>
        new(pattern, RegexOptions.CultureInvariant | extra);

    private static readonly Pattern[] Patterns =
    {
        // JWT : trois segments base64url séparés par des points.
        new("jwt", R(@"\beyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\b")),
        // Token Discord : <id base64>.<6 chars>.<27+ chars> (format historique).
        new("discord", R(@"\b[A-Za-z0-9_-]{23,28}\.[A-Za-z0-9_-]{6}\.[A-Za-z0-9_-]{27,}\b")),
        // Jeton bot Discord (préfixe type MFA).
        new("discord-mfa", R(@"\bmfa\.[A-Za-z0-9_-]{20,}\b")),
        // GitHub tokens (ghp_, gho_, ghs_…).
        new("github", R(@"\b(?:ghp|gho|ghu|ghs|ghr)_[A-Za-z0-9]{30,}\b")),
        new("github-pat", R(@"\bgithub_pat_[A-Za-z0-9_]{50,}\b")),
        // Google OAuth access token.
        new("google-oauth", R(@"\bya29\.[A-Za-z0-9_-]{20,}\b")),
        // Clé API Google.
        new("google-api-key", R(@"\bAIza[A-Za-z0-9_-]{30,}\b")),
        // Slack tokens.
        new("slack", R(@"\bxox[baprs]-[A-Za-z0-9-]{10,}\b")),
        // Stripe secret key.
        new("stripe", R(@"\b(?:sk|rk)_(?:live|test)_[A-Za-z0-9]{20,}\b")),
        // AWS access key id.
        new("aws-akid", R(@"\b(?:AKIA|ASIA)[A-Z0-9]{16}\b")),
        // En-tête Authorization: Bearer.
        new("bearer", R(@"\bBearer\s+[A-Za-z0-9._~+/-]{20,}=*\b", RegexOptions.IgnoreCase)),
    };

    // Détecteur générique : longue chaîne à forte entropie (base64/hex).
    private static readonly Regex GenericHex = R(@"\b[a-f0-9]{32,}\b", RegexOptions.IgnoreCase);
    private static readonly Regex GenericB64 = R(@"\b[A-Za-z0-9+/]{40,}={0,2}\b");

    /// <summary>Seuil d'entropie de Shannon (bits/caractère) du détecteur générique.</summary>
    public const double HighEntropyThreshold = 3.5;

    private static string Redact(string value)
    {
        if (value.Length <= 10) return new string('•', value.Length);
        return $"{value[..4]}…{value[^4..]}";
    }

    /// <summary>Entropie de Shannon par caractère (bits).</summary>
    public static double ShannonEntropy(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        var freq = new Dictionary<char, int>();
        foreach (var ch in s)
            freq[ch] = freq.TryGetValue(ch, out var c) ? c + 1 : 1;

        double h = 0;
        foreach (var count in freq.Values)
        {
            double p = (double)count / s.Length;
            h -= p * Math.Log2(p);
        }
        return h;
    }

    /// <summary>Première correspondance de token dans un texte, ou <c>null</c>.</summary>
    public static TokenMatch? FindToken(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;

        foreach (var (kind, re) in Patterns)
        {
            var m = re.Match(text);
            if (m.Success) return new TokenMatch(kind, Redact(m.Value));
        }

        // Fallback générique : exige une entropie suffisante pour limiter le bruit.
        foreach (var re in new[] { GenericHex, GenericB64 })
        {
            var m = re.Match(text);
            if (m.Success && ShannonEntropy(m.Value) >= HighEntropyThreshold)
                return new TokenMatch("high-entropy", Redact(m.Value));
        }

        return null;
    }

    /// <summary>Le texte contient-il au moins un motif de token ?</summary>
    public static bool ContainsToken(string? text) => FindToken(text) is not null;
}
