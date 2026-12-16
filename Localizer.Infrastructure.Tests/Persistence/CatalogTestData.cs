using Localizer.Core.Catalogs;
using Localizer.Core.Fingerprints;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;
using Localizer.Core.Syntax;

namespace Localizer.Infrastructure.Tests.Persistence;

internal static class CatalogTestData
{
    public static Catalog CreateSampleCatalog()
    {
        var catalog = TestCatalogs.Create("runner-game", ["es", "fi"]);

        var fingerprint = Fingerprint.Create("sample-fingerprint-input");
        catalog.AddEntry(new CatalogEntry
        {
            Key = EntryKey.Create("menu_start_button"),
            Category = "ui",
            SourceText = "Start",
            DeveloperNotes = "Main menu button. Use a short verb.",
            Context = new TranslationContext
            {
                Values = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["intent"] = "begin a new run",
                    ["surface"] = "main-menu"
                }
            },
            Constraints = new EntryConstraints { MaxGraphemes = 12 },
            Translations = new Dictionary<Locale, Translation>
            {
                [Locale.Create("fi")] = new()
                {
                    Text = "Aloita",
                    State = TranslationState.Approved,
                    BasedOnFingerprint = fingerprint,
                    Provenance = new TranslationProvenance { Origin = TranslationOrigin.Human }
                },
                [Locale.Create("es")] = new()
                {
                    Text = "Empezar",
                    State = TranslationState.Draft,
                    BasedOnFingerprint = fingerprint,
                    Provenance = new TranslationProvenance
                    {
                        Origin = TranslationOrigin.Model,
                        ProviderName = "local-http",
                        ModelName = "test-model",
                        GeneratedAtUtc = new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero)
                    }
                }
            }
        });

        catalog.AddEntry(new CatalogEntry
        {
            Key = EntryKey.Create("score_label"),
            SourceText = "Score: {0}",
            Translations = new Dictionary<Locale, Translation>()
        });

        return catalog;
    }

    public static Catalog CreateAlternateCatalog()
    {
        var catalog = TestCatalogs.Create("alternate", ["fi"], MessageSyntaxProfile.Plain);

        catalog.AddEntry(new CatalogEntry
        {
            Key = EntryKey.Create("only_entry"),
            SourceText = "Alternate",
            Translations = new Dictionary<Locale, Translation>()
        });

        return catalog;
    }

    public static void AssertCatalogsEquivalent(Catalog expected, Catalog actual)
    {
        Assert.That(actual.SchemaVersion, Is.EqualTo(expected.SchemaVersion));
        Assert.That(actual.CatalogId.Value, Is.EqualTo(expected.CatalogId.Value));
        Assert.That(actual.SourceLocale.Value, Is.EqualTo(expected.SourceLocale.Value));
        Assert.That(
            actual.RequiredLocales.Select(locale => locale.Value),
            Is.EqualTo(expected.RequiredLocales.Select(locale => locale.Value)));
        Assert.That(actual.DefaultSyntaxProfile, Is.EqualTo(expected.DefaultSyntaxProfile));
        Assert.That(actual.ProjectContext, Is.EqualTo(expected.ProjectContext));
        Assert.That(actual.Glossary, Is.EqualTo(expected.Glossary));
        Assert.That(actual.Entries.Count, Is.EqualTo(expected.Entries.Count));

        foreach (var expectedEntry in expected.Entries.Values.OrderBy(entry => entry.Key.Value, StringComparer.Ordinal))
        {
            var actualEntry = actual.Entries[expectedEntry.Key];
            Assert.That(actualEntry.Category, Is.EqualTo(expectedEntry.Category));
            Assert.That(actualEntry.SourceText, Is.EqualTo(expectedEntry.SourceText));
            Assert.That(actualEntry.AllowEmptyText, Is.EqualTo(expectedEntry.AllowEmptyText));
            Assert.That(actualEntry.DeveloperNotes, Is.EqualTo(expectedEntry.DeveloperNotes));
            Assert.That(actualEntry.SyntaxProfileOverride, Is.EqualTo(expectedEntry.SyntaxProfileOverride));
            Assert.That(actualEntry.Context.Values, Is.EquivalentTo(expectedEntry.Context.Values));
            Assert.That(actualEntry.ExternalIds.Values, Is.EquivalentTo(expectedEntry.ExternalIds.Values));
            Assert.That(actualEntry.Constraints.MaxGraphemes, Is.EqualTo(expectedEntry.Constraints.MaxGraphemes));
            Assert.That(actualEntry.Constraints.MaxUtf8Bytes, Is.EqualTo(expectedEntry.Constraints.MaxUtf8Bytes));
            Assert.That(actualEntry.Constraints.MaxLines, Is.EqualTo(expectedEntry.Constraints.MaxLines));
            Assert.That(actualEntry.Constraints.RequiredTerms, Is.EquivalentTo(expectedEntry.Constraints.RequiredTerms));
            Assert.That(actualEntry.Constraints.ForbiddenTerms, Is.EquivalentTo(expectedEntry.Constraints.ForbiddenTerms));
            Assert.That(actualEntry.Translations.Count, Is.EqualTo(expectedEntry.Translations.Count));

            foreach (var expectedTranslation in expectedEntry.Translations)
            {
                var actualTranslation = actualEntry.Translations[expectedTranslation.Key];
                Assert.That(actualTranslation.Text, Is.EqualTo(expectedTranslation.Value.Text));
                Assert.That(actualTranslation.State, Is.EqualTo(expectedTranslation.Value.State));
                Assert.That(
                    actualTranslation.BasedOnFingerprint,
                    Is.EqualTo(expectedTranslation.Value.BasedOnFingerprint));
                Assert.That(
                    actualTranslation.Provenance.Origin,
                    Is.EqualTo(expectedTranslation.Value.Provenance.Origin));
                Assert.That(
                    actualTranslation.Provenance.ProviderName,
                    Is.EqualTo(expectedTranslation.Value.Provenance.ProviderName));
                Assert.That(
                    actualTranslation.Provenance.ModelName,
                    Is.EqualTo(expectedTranslation.Value.Provenance.ModelName));
                Assert.That(
                    actualTranslation.Provenance.GeneratedAtUtc,
                    Is.EqualTo(expectedTranslation.Value.Provenance.GeneratedAtUtc));
            }
        }
    }
}
