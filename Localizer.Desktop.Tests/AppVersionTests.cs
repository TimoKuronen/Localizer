namespace Localizer.Desktop.Tests;

public sealed class AppVersionTests
{
    [Test]
    public void Current_IsTheThreePartBuildVersion()
    {
        Assert.That(AppVersion.Current, Does.Match(@"^\d+\.\d+\.\d+$"));
        Assert.That(AppVersion.Current, Is.Not.EqualTo("0.0.0"));
        Assert.That(AppVersion.ProductName, Is.EqualTo($"Localizer {AppVersion.Current}"));
    }
}
