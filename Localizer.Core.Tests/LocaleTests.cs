using Localizer.Core.Errors;
using Localizer.Core.Identity;

namespace Localizer.Core.Tests;

public sealed class LocaleTests
{
    [TestCase("en", "en")]
    [TestCase("EN", "en")]
    [TestCase("en-US", "en-US")]
    [TestCase("en_us", "en-US")]
    [TestCase("zh-Hans", "zh-Hans")]
    [TestCase("fil", "fil")]
    [TestCase("ZH_hant_tw", "zh-Hant-TW")]
    [TestCase("es-419", "es-419")]
    [TestCase("x-pseudo", "x-pseudo")]
    public void Create_NormalizesBcp47Tags(string input, string expected)
    {
        var locale = Locale.Create(input);

        Assert.That(locale.Value, Is.EqualTo(expected));
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("e")]
    [TestCase("x")]
    [TestCase("../evil")]
    [TestCase("en/../x")]
    [TestCase("en US")]
    [TestCase("en.json")]
    [TestCase("not a locale!")]
    [TestCase("12")]
    [TestCase("toolongsubtag")]
    [TestCase("en-toolongsubtag")]
    [TestCase("\u00e4\u00e4")]
    [TestCase("\u212aa")]
    public void Create_RejectsValuesThatAreNotLanguageTags(string value)
    {
        Assert.Throws<DomainValidationException>(() => Locale.Create(value));
    }
}
