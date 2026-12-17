using Tgp.Core.Models;

namespace Tgp.Core.Services;

/// <summary>
/// Implémentation portable de <see cref="IFileMonitor"/> basée sur
/// <see cref="FileSystemWatcher"/> (cross-platform). Surveille une liste de
/// chemins absolus et émet une <see cref="Alert"/> de catégorie
/// <see cref="AlertCategory.FileAccess"/> à chaque modification.
/// <para>
/// <b>Limite assumée :</b> <see cref="FileSystemWatcher"/> signale les
/// changements (création, écriture, renommage, suppression), pas les simples
/// <i>lectures</i>. La détection d'un accès en lecture — et l'identification du
/// processus lecteur — nécessite ETW ou un minifilter côté Windows, dans un
/// projet Windows-only ultérieur. Cette classe reste le défaut portable.
/// </para>
/// </summary>
public sealed class FileSystemWatcherMonitor : IFileMonitor
{
    private readonly IReadOnlyList<string> _paths;
    private readonly List<FileSystemWatcher> _watchers = new();
    private bool _started;
    private bool _disposed;

    public event EventHandler<Alert>? OnAlert;

    /// <param name="absolutePaths">
    /// Chemins absolus à surveiller (fichiers ou répertoires). Les gabarits de
    /// <see cref="SensitivePaths"/> doivent être résolus par l'appelant.
    /// </param>
    public FileSystemWatcherMonitor(IEnumerable<string> absolutePaths)
    {
        _paths = absolutePaths?.ToList() ?? throw new ArgumentNullException(nameof(absolutePaths));
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_started) return;
        _started = true;

        foreach (var path in _paths)
        {
            var watcher = TryCreateWatcher(path);
            if (watcher is not null)
                _watchers.Add(watcher);
        }
    }

    public void Stop()
    {
        foreach (var w in _watchers)
        {
            w.EnableRaisingEvents = false;
            w.Dispose();
        }
        _watchers.Clear();
        _started = false;
    }

    private FileSystemWatcher? TryCreateWatcher(string path)
    {
        // Déterminer le répertoire à observer : le chemin lui-même s'il existe en
        // tant que dossier, sinon son parent (cas d'un fichier précis).
        string? directory;
        string filter;

        if (Directory.Exists(path))
        {
            directory = path;
            filter = "*";
        }
        else
        {
            directory = Path.GetDirectoryName(path);
            filter = Path.GetFileName(path);
            if (string.IsNullOrEmpty(filter)) filter = "*";
        }

        // FileSystemWatcher exige un répertoire existant : on ignore silencieusement
        // les chemins absents (l'app cliente est censée n'y surveiller que l'existant).
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            return null;

        var watcher = new FileSystemWatcher(directory, filter)
        {
            NotifyFilter = NotifyFilters.LastWrite
                           | NotifyFilters.FileName
                           | NotifyFilters.CreationTime
                           | NotifyFilters.Size,
            IncludeSubdirectories = Directory.Exists(path),
        };

        watcher.Changed += (_, e) => Emit(e.FullPath, "modifié");
        watcher.Created += (_, e) => Emit(e.FullPath, "créé");
        watcher.Deleted += (_, e) => Emit(e.FullPath, "supprimé");
        watcher.Renamed += (_, e) => Emit(e.FullPath, "renommé");

        watcher.EnableRaisingEvents = true;
        return watcher;
    }

    private void Emit(string fullPath, string action)
    {
        var alert = Alert.Create(
            category: AlertCategory.FileAccess,
            severity: Severity.Warning,
            title: "Accès à un fichier sensible",
            description: $"Fichier {action} : {fullPath}",
            url: fullPath,
            details: new Dictionary<string, object?>
            {
                ["path"] = fullPath,
                ["action"] = action,
            });

        OnAlert?.Invoke(this, alert);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }
}
