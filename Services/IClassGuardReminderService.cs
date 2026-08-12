using ClassIsland.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ClassGuard.Services;

internal interface IClassGuardReminderService
{
    Task<bool> ShowReminderAsync(
        string message,
        Func<bool> canShow,
        CancellationToken cancellationToken);
}

internal sealed class ClassGuardReminderService(
    ILogger<ClassGuardReminderService> logger) : IClassGuardReminderService
{
    public async Task<bool> ShowReminderAsync(
        string message,
        Func<bool> canShow,
        CancellationToken cancellationToken)
    {
        var provider = IAppHost.Host?.Services
            .GetServices<IHostedService>()
            .OfType<ClassGuardNotificationProvider>()
            .FirstOrDefault();

        if (provider is null)
        {
            logger.LogWarning("找不到 ClassGuard 提醒服务，无法显示提醒。");
            return false;
        }

        return await provider.ShowReminderAsync(message, canShow, cancellationToken);
    }
}
