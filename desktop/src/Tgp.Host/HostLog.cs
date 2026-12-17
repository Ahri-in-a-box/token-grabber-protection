namespace Tgp.Host;

/// <summary>
/// Journal fichier minimal sous un dossier de données utilisateur.
/// <para>
/// <b>Important :</b> l'hôte Native Messaging réserve stdout au protocole
/// (préfixe 4 octets + JSON). Toute trace doit donc aller dans un fichier, jamais
/// sur stdout. Les erreurs d'écriture du journal sont avalées : journaliser ne
/// doit jamais perturber le canal de protocole.
/// </para>
/// </summary>
public sealed class HostLog
{
    private readonly object _gate = new();
    private readonly string? _path;

    public HostLog(string? path)
    {
        _path = path;
    }

    /// <summary>Chemin du fichier de log effectivement utilisé (ou null si désactivé).</summary>
    public string? Path => _path;

    /// <summary>
    /// Crée un journal sous <c>&lt;LocalAppData&gt;/Tgp/host.log</c>
    /// (ex. macOS : <c>~/.local/share/Tgp</c>, Windows : <c>%LOCALAPPDATA%\Tgp</c>,
    /// Linux : <c>~/.local/share/Tgp</c>).
    /// </summary>
    public static HostLog CreateDefault()
    {
        try
        {
            string baseDir = Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.Create);
            if (string.IsNullOrEmpty(baseDir))
                baseDir = System.IO.Path.GetTempPath();

            string dir = System.IO.Path.Combine(baseDir, "Tgp");
            Directory.CreateDirectory(dir);
            return new HostLog(System.IO.Path.Combine(dir, "host.log"));
        }
        catch
        {
            // Dossier de données indisponible : journal désactivé plutôt que crash.
            return new HostLog(null);
        }
    }

    public void Write(string line)
    {
        if (_path is null) return;
        string stamped = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff} {line}{Environment.NewLine}";
        try
        {
            lock (_gate)
            {
                File.AppendAllText(_path, stamped);
            }
        }
        catch
        {
            // Journalisation best-effort : ne jamais propager vers la boucle de protocole.
        }
    }
}
