// Tgp.Windows — NÉCESSITE WINDOWS + DROITS ADMINISTRATEUR À L'EXÉCUTION.
using System.Diagnostics;
using System.Runtime.Versioning;

namespace Tgp.Windows.Firewall;

/// <summary>
/// Résolution PID → chemin d'exécutable. L'API <see cref="IFirewall"/> raisonne
/// en PID, mais le pare-feu Windows (COM) raisonne en <i>chemin d'application</i> :
/// on résout donc le chemin avant de poser une règle.
/// </summary>
[SupportedOSPlatform("windows")]
public static class ProcessPath
{
    /// <summary>
    /// Renvoie le chemin complet de l'exécutable du processus, ou lève une
    /// exception claire si le processus est introuvable/inaccessible (process
    /// protégé, déjà terminé, privilèges insuffisants pour lire le module).
    /// </summary>
    public static string Resolve(int processId)
    {
        try
        {
            using var proc = Process.GetProcessById(processId);
            var path = proc.MainModule?.FileName;
            if (string.IsNullOrEmpty(path))
            {
                throw new InvalidOperationException(
                    $"Chemin d'exécutable introuvable pour le PID {processId}.");
            }
            return path;
        }
        catch (ArgumentException ex)
        {
            throw new InvalidOperationException(
                $"Aucun processus actif avec le PID {processId}.", ex);
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            throw new InvalidOperationException(
                $"Impossible de résoudre le chemin du PID {processId} : {ex.Message}", ex);
        }
    }

    /// <summary>Variante non lançante : renvoie null en cas d'échec.</summary>
    public static string? TryResolve(int processId)
    {
        try
        {
            return Resolve(processId);
        }
        catch
        {
            return null;
        }
    }
}
