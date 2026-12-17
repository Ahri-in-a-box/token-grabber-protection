using Tgp.Core.Models;

namespace Tgp.Core.Services;

/// <summary>
/// Pare-feu no-op pour les plateformes sans implémentation (macOS/Linux de dev).
/// Journalise l'intention sans agir ; <see cref="IsSupported"/> renvoie false.
/// </summary>
public sealed class NoopFirewall : IFirewall
{
    public bool IsSupported => false;

    public Task BlockProcessAsync(int processId, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task UnblockProcessAsync(int processId, CancellationToken ct = default) =>
        Task.CompletedTask;
}

/// <summary>Observateur de processus no-op (pas d'implémentation portable).</summary>
public sealed class NoopProcessWatcher : IProcessWatcher
{
    public event EventHandler<ProcessEvent>? OnProcess;

    public bool IsSupported => false;

    public void Start() { }

    public void Stop() { }

    // Évite l'avertissement « event never used » tout en gardant l'API.
    private void Raise(ProcessEvent e) => OnProcess?.Invoke(this, e);
}
