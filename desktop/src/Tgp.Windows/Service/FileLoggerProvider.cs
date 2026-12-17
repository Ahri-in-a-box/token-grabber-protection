// Tgp.Windows — NÉCESSITE WINDOWS + DROITS ADMINISTRATEUR À L'EXÉCUTION.
using Microsoft.Extensions.Logging;

namespace Tgp.Windows.Service;

/// <summary>
/// Fournisseur de journalisation fichier minimal (un fichier, append, thread-safe).
/// Évite une dépendance NuGet supplémentaire pour la trace fichier demandée en
/// complément de l'Event Log Windows. Les erreurs d'écriture sont avalées :
/// journaliser ne doit jamais faire tomber le service.
/// </summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly string _path;
    private readonly object _gate = new();

    public FileLoggerProvider(string path)
    {
        _path = path;
        try
        {
            var dir = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        }
        catch
        {
            // Dossier indisponible : la journalisation fichier sera best-effort.
        }
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(categoryName, Write);

    internal void Write(string line)
    {
        try
        {
            lock (_gate)
            {
                File.AppendAllText(_path,
                    $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff} {line}{Environment.NewLine}");
            }
        }
        catch
        {
            // best-effort
        }
    }

    public void Dispose() { }

    private sealed class FileLogger : ILogger
    {
        private readonly string _category;
        private readonly Action<string> _write;

        public FileLogger(string category, Action<string> write)
        {
            _category = category;
            _write = write;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            var message = formatter(state, exception);
            var line = $"[{logLevel}] {_category}: {message}";
            if (exception is not null) line += $" | {exception}";
            _write(line);
        }
    }
}
