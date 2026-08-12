using System.Reflection;
using ClassGuard.Services;
using ClassGuard.Views.SettingsPages;
using ClassIsland.Core.Attributes;

namespace ClassGuard.Tests;

public sealed class ClassGuardIconMetadataTests
{
    [Fact]
    public void SettingsNavigationUsesRegularAndFilledShieldIcons()
    {
        var pageInfo = typeof(ClassGuardSettingsPage)
            .GetCustomAttribute<SettingsPageInfo>();

        Assert.NotNull(pageInfo);
        Assert.Equal("\uef4f", pageInfo.UnSelectedIconGlyph);
        Assert.Equal("\uef4e", pageInfo.SelectedIconGlyph);
    }

    [Fact]
    public void NotificationProviderUsesFilledShieldIcon()
    {
        var providerInfo = typeof(ClassGuardNotificationProvider)
            .GetCustomAttribute<NotificationProviderInfo>();

        Assert.NotNull(providerInfo);
        Assert.Equal("\uef4e", providerInfo.IconGlyph);
    }
}
