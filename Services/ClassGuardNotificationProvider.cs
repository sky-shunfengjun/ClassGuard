using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Services.NotificationProviders;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Models.Notification;

namespace ClassGuard.Services;

[NotificationProviderInfo(
    "772B5FCD-9AD5-4145-931B-68E77D75993F",
    "ClassGuard 离班提醒",
    "\uef4e",
    "下课后提醒检查 U 盘和常用通信软件。")]
public sealed class ClassGuardNotificationProvider : NotificationProviderBase
{
    internal static TimeSpan MaskDuration { get; } = TimeSpan.FromSeconds(3);

    internal static TimeSpan OverlayDuration { get; } = TimeSpan.FromSeconds(8);

    public async Task<bool> ShowReminderAsync(
        string message,
        Func<bool> canShow,
        CancellationToken cancellationToken)
    {
        bool ShowOnUiThread()
        {
            if (cancellationToken.IsCancellationRequested || !canShow())
            {
                return false;
            }

            var request = new NotificationRequest
            {
                MaskContent = NotificationContent.CreateTwoIconsMask(
                    "离开教室前请检查",
                    hasRightIcon: false,
                    factory: content => content.Duration = MaskDuration),
                OverlayContent = NotificationContent.CreateSimpleTextContent(
                    message,
                    content => content.Duration = OverlayDuration)
            };

            ShowNotification(request);
            return true;
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            return ShowOnUiThread();
        }

        return await Dispatcher.UIThread.InvokeAsync(ShowOnUiThread);
    }
}
