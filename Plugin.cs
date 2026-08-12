using ClassIsland.Core.Abstractions;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Extensions.Registry;
using ClassGuard.Services;
using ClassGuard.Views.SettingsPages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ClassGuard;

[PluginEntrance]
public class Plugin : PluginBase
{
    public override void Initialize(HostBuilderContext context, IServiceCollection services)
    {
        services.AddSingleton(serviceProvider =>
            new ClassGuardSettingsStore(
                PluginConfigFolder,
                serviceProvider.GetRequiredService<ILogger<ClassGuardSettingsStore>>()));

        services.AddSingleton<IClassGuardSystemProbe, WindowsClassGuardSystemProbe>();
        services.AddSingleton<IClassGuardLessonState, ClassIslandLessonState>();
        services.AddSingleton<IClassGuardReminderService, ClassGuardReminderService>();
        services.AddSingleton<ClassGuardSubjectCatalog>();
        services.AddSingleton<ClassGuardInspector>();
        services.AddSingleton<ClassGuardPendingCheck>();
        services.AddNotificationProvider<ClassGuardNotificationProvider>();
        services.AddHostedService<ClassGuardMonitorService>();
        services.AddSettingsPage<ClassGuardSettingsPage>();
    }
}
