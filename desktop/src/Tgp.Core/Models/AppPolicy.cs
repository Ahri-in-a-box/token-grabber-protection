using System.Text.Json.Serialization;

namespace Tgp.Core.Models;

/// <summary>Que faire quand une exfiltration probable est détectée.</summary>
public enum EnforcementMode
{
    Block,
    Warn,
}

/// <summary>
/// Réglages / politique de l'app desktop. S'aligne sur <c>Settings</c> de
/// l'extension et ajoute les options propres au desktop (pare-feu, fichiers).
/// </summary>
public sealed class AppPolicy
{
    /// <summary>Interrupteur général de la protection.</summary>
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("detectExfiltration")]
    public bool DetectExfiltration { get; set; } = true;

    [JsonPropertyName("exfiltrationMode")]
    public EnforcementMode ExfiltrationMode { get; set; } = EnforcementMode.Warn;

    [JsonPropertyName("detectTokenAccess")]
    public bool DetectTokenAccess { get; set; } = true;

    /// <summary>Surveillance de fichiers sensibles (token stores, etc.).</summary>
    [JsonPropertyName("monitorSensitiveFiles")]
    public bool MonitorSensitiveFiles { get; set; } = true;

    /// <summary>Pare-feu par application (WFP côté Windows, plus tard).</summary>
    [JsonPropertyName("firewallEnabled")]
    public bool FirewallEnabled { get; set; }

    /// <summary>Communication avec l'extension via Native Messaging.</summary>
    [JsonPropertyName("nativeMessagingEnabled")]
    public bool NativeMessagingEnabled { get; set; } = true;

    /// <summary>Domaines (eTLD+1) explicitement autorisés par l'utilisateur.</summary>
    [JsonPropertyName("allowlist")]
    public List<string> Allowlist { get; set; } = new();

    /// <summary>
    /// Chemins supplémentaires à surveiller, en plus des token stores connus
    /// (voir <see cref="Services.SensitivePaths"/>).
    /// </summary>
    [JsonPropertyName("watchedPaths")]
    public List<string> WatchedPaths { get; set; } = new();

    /// <summary>
    /// Applications dont le trafic réseau sortant doit être bloqué par le
    /// pare-feu (chemin d'exécutable complet ou simple nom de fichier, p. ex.
    /// <c>C:\\…\\grabber.exe</c> ou <c>grabber.exe</c>).
    /// <para>
    /// <b>Défaut sûr :</b> cette liste est <b>vide</b>. Le service Windows ne
    /// bloque JAMAIS une application de sa propre initiative ; il ne pose une
    /// règle de blocage que pour une entrée explicitement listée ici. Tout le
    /// reste est seulement surveillé et signalé (voir la doc du service Windows).
    /// </para>
    /// </summary>
    [JsonPropertyName("blockedApps")]
    public List<string> BlockedApps { get; set; } = new();

    /// <summary>Politique par défaut.</summary>
    public static AppPolicy Default => new();
}
