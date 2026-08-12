using ClassGuard.Services;

namespace ClassGuard.Tests;

public sealed class ClassGuardNotificationProviderTests
{
    [Fact]
    public void UsesThreeSecondMaskAndKeepsEightSecondOverlay()
    {
        Assert.Equal(TimeSpan.FromSeconds(3), ClassGuardNotificationProvider.MaskDuration);
        Assert.Equal(TimeSpan.FromSeconds(8), ClassGuardNotificationProvider.OverlayDuration);
    }
}
