// Tgp.Windows — NÉCESSITE WINDOWS + DROITS ADMINISTRATEUR À L'EXÉCUTION.
using System.Runtime.Versioning;
using System.Security.Principal;

namespace Tgp.Windows;

/// <summary>
/// Détection des privilèges administrateur. Le pare-feu (COM) et l'ETW kernel
/// exigent une élévation : on vérifie proprement et on lève une exception
/// explicite plutôt que de laisser remonter une erreur COM/Win32 obscure.
/// </summary>
[SupportedOSPlatform("windows")]
public static class WindowsAdmin
{
    /// <summary>L'utilisateur courant est-il membre du groupe Administrateurs (élevé) ?</summary>
    public static bool IsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Garantit que le processus est élevé, sinon lève une
    /// <see cref="UnauthorizedAccessException"/> au message clair.
    /// </summary>
    /// <param name="operation">Description de l'opération (pour le message).</param>
    public static void EnsureAdministrator(string operation)
    {
        if (!IsAdministrator())
        {
            throw new UnauthorizedAccessException(
                $"L'opération « {operation} » nécessite des droits administrateur. "
                + "Relancez le service / l'application en tant qu'administrateur.");
        }
    }
}
