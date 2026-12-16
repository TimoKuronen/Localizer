using Localizer.Infrastructure.Import;

namespace Localizer.Infrastructure.Tests.Import;

public sealed class UnityCsvParserTests
{
    [Test]
    public async Task Parse_ReadsUnityStringTableSampleFixture()
    {
        var document = await new UnityCsvReader().ReadAsync(
            GetFixturePath("unity-string-table-sample.csv"),
            sourceLocale: "en");

        Assert.That(document.SourceLocale, Is.EqualTo("en"));
        Assert.That(document.TargetLocales, Is.EqualTo(new[] { "es" }));
        Assert.That(document.Rows.Select(row => row.Key), Is.EqualTo(new[]
        {
            "ui.defeat.title",
            "ui.menu.start",
            "ui.victory.bonus_points",
            "ui.victory.continue",
            "ui.victory.title"
        }));
        Assert.That(document.Rows.Single(row => row.Key == "ui.victory.bonus_points").SourceText, Is.EqualTo("+{0} bonus points"));
        Assert.That(document.Rows.Single(row => row.Key == "ui.victory.title").ExternalId, Is.EqualTo("10000000001"));
    }

    [Test]
    public async Task Parse_UsesCatalogSourceLocaleForNonEnglishSource()
    {
        const string csv = """
            Key,Id,Finnish(fi),Spanish(es)
            ui.start,1,Aloita,
            ui.quit,2,Lopeta,
            """;

        var path = Path.Combine(TempDirectory.Create("localizer-unity-csv-tests"), "fi-source.csv");
        await File.WriteAllTextAsync(path, csv);

        var document = await new UnityCsvReader().ReadAsync(path, sourceLocale: "fi");

        Assert.That(document.SourceLocale, Is.EqualTo("fi"));
        Assert.That(document.TargetLocales, Is.EqualTo(new[] { "es" }));
        Assert.That(document.Rows.Single(row => row.Key == "ui.start").SourceText, Is.EqualTo("Aloita"));
    }

    [Test]
    public async Task Parse_RejectsMissingSourceLocaleColumn()
    {
        const string csv = """
            Key,Id,Spanish(es)
            ui.start,1,Empezar
            """;

        var path = Path.Combine(TempDirectory.Create("localizer-unity-csv-tests"), "missing-source.csv");
        await File.WriteAllTextAsync(path, csv);

        var exception = Assert.ThrowsAsync<Application.Persistence.CatalogPersistenceException>(
            () => new UnityCsvReader().ReadAsync(path, sourceLocale: "en"));

        Assert.That(exception!.Message, Does.Contain("source locale column matching 'en'"));
    }

    [Test]
    public async Task Parse_RejectsDuplicateKeys()
    {
        const string csv = """
            Key,Id,English(en),Spanish(es)
            ui.start,1,Start,
            ui.start,2,Begin,
            """;

        var path = Path.Combine(TempDirectory.Create("localizer-unity-csv-tests"), "duplicate-keys.csv");
        await File.WriteAllTextAsync(path, csv);

        var exception = Assert.ThrowsAsync<Application.Persistence.CatalogPersistenceException>(
            () => new UnityCsvReader().ReadAsync(path, sourceLocale: "en"));

        Assert.That(exception!.Message, Does.Contain("duplicate key"));
    }

    private static string GetFixturePath(string fileName) =>
        Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", fileName);
}
