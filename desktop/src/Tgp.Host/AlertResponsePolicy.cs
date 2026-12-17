using Tgp.Core.Models;
using Tgp.NativeMessaging;

namespace Tgp.Host;

/// <summary>
/// Logique de réponse de l'hôte aux alertes reçues de l'extension.
/// <para>
/// Volontairement <b>conservatrice et déterministe</b> : elle ne décide d'une
/// commande sortante que dans un cas clair et sévère. Toute autre alerte est
/// seulement journalisée (aucune action). Isolée ici pour être testable sans
/// toucher aux flux Console ni au réseau.
/// </para>
/// </summary>
public static class AlertResponsePolicy
{
    /// <summary>
    /// Décide de la commande à renvoyer à l'extension pour une alerte donnée,
    /// ou <c>null</c> s'il ne faut rien faire.
    /// <para>
    /// Règle de démonstration sûre : une exfiltration de token <b>critique</b>
    /// déclenche un <see cref="LockSessionsCommand"/> (verrouillage, non
    /// destructeur). On n'émet jamais de <c>purge-cookies</c> automatiquement
    /// ici : la purge est destructrice et reste réservée à une action explicite.
    /// </para>
    /// </summary>
    public static DesktopCommand? Decide(Alert alert)
    {
        if (alert is null) return null;

        if (alert.Category == AlertCategory.Exfiltration && alert.Severity == Severity.Critical)
        {
            var target = string.IsNullOrEmpty(alert.Domain) ? alert.Url : alert.Domain;
            return new LockSessionsCommand
            {
                Reason = $"Exfiltration critique détectée ({target}). "
                       + "Verrouillage préventif des sessions demandé par l'app desktop.",
            };
        }

        return null;
    }
}
