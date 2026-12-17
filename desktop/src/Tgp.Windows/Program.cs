// Tgp.Windows — service Windows de protection anti-token-grabber.
//
// *** NÉCESSITE WINDOWS + DROITS ADMINISTRATEUR À L'EXÉCUTION ***
//
// Hôte Microsoft.Extensions.Hosting + AddWindowsService() : exécutable qui
// tourne soit comme service Windows (compte LocalSystem, élevé), soit en
// console pour le debug sur une VM admin. Branche les implémentations RÉELLES
// (pare-feu COM, surveillance ETW) sur les interfaces portables de Tgp.Core.
//
// Défauts SÛRS : surveille et alerte ; ne bloque une application que si elle est
// explicitement listée dans la politique (voir MonitoringWorker / AppBlockPolicy).
//
// La compilation de ce projet est validée par la CI Windows (GitHub Actions),
// pas sur la machine de dev macOS.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Extensions.Logging;
using Tgp.Core.Models;
using Tgp.Core.Services;
using Tgp.Windows.Firewall;
using Tgp.Windows.Monitoring;
using Tgp.Windows.Service;

var builder = Host.CreateApplicationBuilder(args);

// Exécution en tant que service Windows (no-op en console).
builder.Services.AddWindowsService(options =>
{
    options.ServiceName = "TgpProtection";
});

// --- Journalisation : Event Log Windows + fichier. -------------------------
string logPath = System.IO.Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
    "Tgp", "service.log");

builder.Logging.AddEventLog(settings =>
{
    settings.SourceName = "TgpProtection";
});
builder.Logging.AddProvider(new FileLoggerProvider(logPath));

// --- Politique (fichier JSON ProgramData, défaut sûr si absent). -----------
var policy = PolicyLoader.Load();
builder.Services.AddSingleton(policy);

// --- Services plateforme : implémentations Windows réelles. ----------------
// Pare-feu : COM d'abord (WfpFirewall reste le squelette alternatif).
builder.Services.AddSingleton<IFirewall, WindowsFirewallComFirewall>();

// Résolveur de chemins sensibles (gabarits + chemins supplémentaires de la politique).
builder.Services.AddSingleton(sp =>
    new SensitivePathResolver(sp.GetRequiredService<AppPolicy>().WatchedPaths));

// Surveillance ETW des fichiers (détection des lectures).
builder.Services.AddSingleton<IFileMonitor>(sp =>
    new EtwFileMonitor(
        sp.GetRequiredService<SensitivePathResolver>(),
        line => sp.GetRequiredService<ILoggerFactory>()
                  .CreateLogger("EtwFileMonitor").LogInformation("{Line}", line)));

// Observation ETW des processus.
builder.Services.AddSingleton<IProcessWatcher>(sp =>
    new EtwProcessWatcher(
        line => sp.GetRequiredService<ILoggerFactory>()
                  .CreateLogger("EtwProcessWatcher").LogInformation("{Line}", line)));

// --- Service de fond. ------------------------------------------------------
builder.Services.AddHostedService<MonitoringWorker>();

var host = builder.Build();
host.Run();
