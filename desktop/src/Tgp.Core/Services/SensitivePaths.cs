namespace Tgp.Core.Services;

/// <summary>
/// Emplacements « token store » typiquement ciblés par les token grabbers,
/// documentés en fragments de chemin <b>relatifs</b> et indépendants de l'OS.
/// <para>
/// Ce sont des gabarits : la résolution en chemins absolus (profil utilisateur,
/// variables d'environnement propres à la plateforme) est faite par l'appelant,
/// afin que cette bibliothèque reste 100% portable et testable sur n'importe
/// quel OS.
/// </para>
/// </summary>
public static class SensitivePaths
{
    /// <summary>Base LevelDB de Discord (jetons de session chiffrés).</summary>
    public const string DiscordLevelDb = "discord/Local Storage/leveldb";

    /// <summary>Base LevelDB de Discord Canary.</summary>
    public const string DiscordCanaryLevelDb = "discordcanary/Local Storage/leveldb";

    /// <summary>Base LevelDB de Discord PTB.</summary>
    public const string DiscordPtbLevelDb = "discordptb/Local Storage/leveldb";

    /// <summary>Local Storage du client Slack.</summary>
    public const string SlackLocalStorage = "Slack/Local Storage/leveldb";

    /// <summary>Cookies chiffrés de Chrome (profil par défaut).</summary>
    public const string ChromeCookies = "Google/Chrome/Default/Network/Cookies";

    /// <summary>Cookies chiffrés de Microsoft Edge (profil par défaut).</summary>
    public const string EdgeCookies = "Microsoft/Edge/Default/Network/Cookies";

    /// <summary>Profils Firefox (cookies.sqlite, logins.json).</summary>
    public const string FirefoxProfiles = "Mozilla/Firefox/Profiles";

    /// <summary>Clé de chiffrement « Local State » (Chrome/Edge, DPAPI côté Windows).</summary>
    public const string ChromeLocalState = "Google/Chrome/Local State";

    /// <summary>Jeton d'authentification de la CLI GitHub.</summary>
    public const string GitHubCliHosts = "gh/hosts.yml";

    /// <summary>Identifiants cloud AWS.</summary>
    public const string AwsCredentials = ".aws/credentials";

    /// <summary>Tous les gabarits connus, dans l'ordre de déclaration.</summary>
    public static readonly IReadOnlyList<string> All = new[]
    {
        DiscordLevelDb,
        DiscordCanaryLevelDb,
        DiscordPtbLevelDb,
        SlackLocalStorage,
        ChromeCookies,
        EdgeCookies,
        FirefoxProfiles,
        ChromeLocalState,
        GitHubCliHosts,
        AwsCredentials,
    };
}
