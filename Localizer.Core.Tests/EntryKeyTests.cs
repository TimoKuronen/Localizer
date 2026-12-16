using Localizer.Core.Errors;
using Localizer.Core.Identity;

namespace Localizer.Core.Tests;

public sealed class EntryKeyTests
{
    [Test]
    public void Create_AcceptsValidKey()
    {
        var key = EntryKey.Create("menu_start_button");

        Assert.That(key.Value, Is.EqualTo("menu_start_button"));
    }

    [TestCase("")]
    [TestCase(" ")]
    [TestCase("menu start")]
    [TestCase("menu/start")]
    [TestCase("menu.start\n")]
    public void Create_RejectsInvalidKey(string value)
    {
        Assert.Throws<DomainValidationException>(() => EntryKey.Create(value));
    }
}
