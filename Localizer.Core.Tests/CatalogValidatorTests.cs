using Localizer.Core.Catalogs;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;
using Localizer.Core.Validation;

namespace Localizer.Core.Tests;

public sealed class CatalogValidatorTests
{
    [Test]
    public void Validate_ReturnsEmptyResultForValidCompositeEntry()
    {
        var catalog = TestCatalogs.Create(["fi", "es"]);
        var entry = new CatalogEntry
        {
            Key = EntryKey.Create("score_label"),
            SourceText = "Score: {0}",
            Translations = new Dictionary<Locale, Translation>
            {
                [Locale.Create("fi")] = TestCatalogs.Translation(catalog, new CatalogEntry
                {
                    Key = EntryKey.Create("score_label"),
                    SourceText = "Score: {0}"
                }, "Pisteet: {0}")
            }
        };
        catalog.AddEntry(entry);

        var result = CatalogValidator.Validate(catalog);

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(result.HasBlockingErrors, Is.False);
    }

    [Test]
    public void Validate_ReturnsMultipleDiagnosticsInStableOrder()
    {
        var catalog = TestCatalogs.Create(["fi", "es"]);
        var fi = Locale.Create("fi");
        var es = Locale.Create("es");
        var entry = new CatalogEntry
        {
            Key = EntryKey.Create("score_label"),
            SourceText = "Score: {0} and {1}",
            Constraints = new EntryConstraints { MaxGraphemes = 3 },
            Translations = new Dictionary<Locale, Translation>
            {
                [fi] = TestCatalogs.Translation(catalog, new CatalogEntry
                {
                    Key = EntryKey.Create("score_label"),
                    SourceText = "Score: {0} and {1}"
                }, "Pisteet: {1}"),
                [es] = TestCatalogs.Translation(catalog, new CatalogEntry
                {
                    Key = EntryKey.Create("score_label"),
                    SourceText = "Score: {0} and {1}"
                }, "Puntos: {0} and {1} and {2}")
            }
        };
        catalog.AddEntry(entry);

        var firstRun = CatalogValidator.Validate(catalog);
        var secondRun = CatalogValidator.Validate(catalog);

        Assert.That(firstRun.Diagnostics, Is.Not.Empty);
        Assert.That(firstRun.Diagnostics.Select(diagnostic => diagnostic.Code).ToList(),
            Is.EqualTo(secondRun.Diagnostics.Select(diagnostic => diagnostic.Code).ToList()));
        Assert.That(firstRun.Diagnostics.Select(diagnostic => diagnostic.Locale?.Value).ToList(),
            Is.EqualTo(secondRun.Diagnostics.Select(diagnostic => diagnostic.Locale?.Value).ToList()));
    }

    [Test]
    public void BrokenSource_IsReportedOnceAndStillBlocksEveryTranslation()
    {
        var catalog = TestCatalogs.Create(["fi", "es"]);
        var fi = Locale.Create("fi");
        var es = Locale.Create("es");
        var skeleton = new CatalogEntry { Key = EntryKey.Create("score_label"), SourceText = "Score: {0" };
        var approved = TestCatalogs.Translation(catalog, skeleton, "Text") with { State = TranslationState.Approved };
        var entry = skeleton with
        {
            Translations = new Dictionary<Locale, Translation> { [fi] = approved, [es] = approved }
        };
        catalog.AddEntry(entry);

        Assert.Multiple(() =>
        {
            Assert.That(CatalogValidator.Validate(catalog).Diagnostics, Has.Count.EqualTo(1));
            Assert.That(
                ExportValidationPolicy.Evaluate(catalog).Diagnostics.Count(diagnostic =>
                    diagnostic.Code == DiagnosticCodes.SyntaxCompositeUnbalancedBrace),
                Is.EqualTo(1));
            Assert.That(
                ExportValidationPolicy.Evaluate(catalog).Diagnostics.Count(diagnostic =>
                    diagnostic.Code == DiagnosticCodes.ExportTranslationInvalid),
                Is.EqualTo(2));
            Assert.That(ApprovalValidationPolicy.Evaluate(catalog, entry, fi).HasBlockingErrors, Is.True);
            Assert.That(ApprovalValidationPolicy.Evaluate(catalog, entry, es).HasBlockingErrors, Is.True);
        });
    }

    [Test]
    public void Validate_DoesNotMutateCatalogContent()
    {
        var catalog = TestCatalogs.Create(["fi", "es"]);
        var entry = new CatalogEntry
        {
            Key = EntryKey.Create("score_label"),
            SourceText = "Score: {0}",
            Translations = new Dictionary<Locale, Translation>
            {
                [Locale.Create("fi")] = TestCatalogs.Translation(catalog, new CatalogEntry
                {
                    Key = EntryKey.Create("score_label"),
                    SourceText = "Score: {0}"
                }, "Pisteet: {1}")
            }
        };
        catalog.AddEntry(entry);
        var snapshot = catalog.Entries[entry.Key].Translations[Locale.Create("fi")].Text;

        _ = CatalogValidator.Validate(catalog);

        Assert.That(catalog.Entries[entry.Key].Translations[Locale.Create("fi")].Text, Is.EqualTo(snapshot));
    }
}
