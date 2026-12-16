using Localizer.Core.Catalogs;
using Localizer.Core.Fingerprints;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;
using Localizer.Core.Syntax;
using Localizer.Core.Validation;

namespace Localizer.Core.Tests;

public sealed class ValidationPolicyTests
{
    private static CatalogEntry CreateEntry(
        Catalog catalog,
        string key,
        string sourceText,
        string? translationText,
        TranslationState translationState = TranslationState.Approved)
    {
        var entryKey = EntryKey.Create(key);
        var entryWithoutTranslation = new CatalogEntry
        {
            Key = entryKey,
            SourceText = sourceText
        };

        Dictionary<Locale, Translation> translations = new();
        if (translationText is not null)
        {
            translations[Locale.Create("fi")] =
                TestCatalogs.Translation(catalog, entryWithoutTranslation, translationText, translationState);
        }

        return entryWithoutTranslation with { Translations = translations };
    }

    [Test]
    public void ApprovalValidationPolicy_BlocksApprovalWhenPlaceholderStructureIsInvalid()
    {
        var catalog = TestCatalogs.Create(["fi"]);
        var entry = CreateEntry(catalog, "score_label", "Score: {0}", "Pisteet: {1}");
        catalog.AddEntry(entry);

        var result = ApprovalValidationPolicy.Evaluate(catalog, entry, Locale.Create("fi"));

        Assert.That(result.HasBlockingErrors, Is.True);
        Assert.That(
            result.Diagnostics.Select(diagnostic => diagnostic.Code),
            Does.Contain(DiagnosticCodes.SyntaxPlaceholderMissing));
    }

    [Test]
    public void ExportValidationPolicy_BlocksMissingTranslation()
    {
        var catalog = TestCatalogs.Create(["fi"]);
        var entry = CreateEntry(catalog, "score_label", "Score: {0}", translationText: null);
        catalog.AddEntry(entry);

        var result = ExportValidationPolicy.Evaluate(catalog);

        Assert.That(result.HasBlockingErrors, Is.True);
        Assert.That(result.Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.ExportTranslationMissing));
    }

    [Test]
    public void ExportValidationPolicy_BlocksDraftTranslation()
    {
        var catalog = TestCatalogs.Create(["fi"]);
        var entry = CreateEntry(catalog, "score_label", "Score: {0}", "Pisteet: {0}", TranslationState.Draft);
        catalog.AddEntry(entry);

        var result = ExportValidationPolicy.Evaluate(catalog);

        Assert.That(result.HasBlockingErrors, Is.True);
        Assert.That(result.Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.ExportTranslationDraft));
    }

    [Test]
    public void ExportValidationPolicy_BlocksStaleTranslation()
    {
        var catalog = TestCatalogs.Create(["fi"]);
        var entryKey = EntryKey.Create("score_label");
        var skeleton = new CatalogEntry
        {
            Key = entryKey,
            SourceText = "Score: {0}"
        };
        var staleFingerprint = Fingerprint.Parse(
            "sha256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa");
        var entry = skeleton with
        {
            Translations = new Dictionary<Locale, Translation>
            {
                [Locale.Create("fi")] = new Translation
                {
                    Text = "Pisteet: {0}",
                    State = TranslationState.Approved,
                    BasedOnFingerprint = staleFingerprint,
                    Provenance = new TranslationProvenance { Origin = TranslationOrigin.Human }
                }
            }
        };
        catalog.AddEntry(entry);

        var result = ExportValidationPolicy.Evaluate(catalog);

        Assert.That(result.HasBlockingErrors, Is.True);
        Assert.That(result.Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.ExportTranslationStale));
    }

    [Test]
    public void ExportValidationPolicy_BlocksInvalidApprovedTranslation()
    {
        var catalog = TestCatalogs.Create(["fi"]);
        var entry = CreateEntry(catalog, "score_label", "Score: {0}", "Pisteet: {1}");
        catalog.AddEntry(entry);

        var result = ExportValidationPolicy.Evaluate(catalog);

        Assert.That(result.HasBlockingErrors, Is.True);
        Assert.That(result.Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.ExportTranslationInvalid));
    }

    [Test]
    public void ExportValidationPolicy_AllowsFullyApprovedValidCatalog()
    {
        var catalog = TestCatalogs.Create(["fi"]);
        var entry = CreateEntry(catalog, "score_label", "Score: {0}", "Pisteet: {0}");
        catalog.AddEntry(entry);

        var result = ExportValidationPolicy.Evaluate(catalog);

        Assert.That(result.HasBlockingErrors, Is.False);
    }

    [TestCase("{0}")]
    [TestCase("{0} {1}")]
    [TestCase(" {0}\n")]
    public void Validate_WarnsWhenCompositeSourceIsPlaceholderOnly(string sourceText)
    {
        var catalog = TestCatalogs.Create(["fi"]);
        catalog.AddEntry(CreateEntry(catalog, "glue", sourceText, translationText: null));

        var result = CatalogValidator.Validate(catalog);

        Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
        var diagnostic = result.Diagnostics[0];
        Assert.That(diagnostic.Code, Is.EqualTo(DiagnosticCodes.SourcePlaceholderOnly));
        Assert.That(diagnostic.Severity, Is.EqualTo(ValidationSeverity.Warning));
        Assert.That(diagnostic.EntryKey, Is.EqualTo(EntryKey.Create("glue")));
        Assert.That(diagnostic.Locale, Is.EqualTo(Locale.Create("en")));
        Assert.That(result.HasBlockingErrors, Is.False);
    }

    [TestCase("{0}:")]
    [TestCase("Score: {0}")]
    [TestCase("Score")]
    [TestCase("{{0}}")]
    public void Validate_DoesNotWarnWhenSourceHasLiteralTextOrNoPlaceholders(string sourceText)
    {
        var catalog = TestCatalogs.Create(["fi"]);
        catalog.AddEntry(CreateEntry(catalog, "label", sourceText, translationText: null));

        var result = CatalogValidator.Validate(catalog);

        Assert.That(
            result.Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.SourcePlaceholderOnly),
            Is.False);
    }

    [Test]
    public void Validate_DoesNotWarnForPlainSyntaxSource()
    {
        var catalog = TestCatalogs.Create(["fi"]);
        catalog.AddEntry(new CatalogEntry
        {
            Key = EntryKey.Create("glue"),
            SourceText = "{0}",
            SyntaxProfileOverride = MessageSyntaxProfile.Plain
        });

        var result = CatalogValidator.Validate(catalog);

        Assert.That(result.Diagnostics, Is.Empty);
    }

    [Test]
    public void PlaceholderOnlySource_DoesNotAffectApprovalOrExport()
    {
        var catalog = TestCatalogs.Create(["fi"]);
        var entry = CreateEntry(catalog, "glue", "{0} {1}", "{0} {1}");
        catalog.AddEntry(entry);

        var approval = ApprovalValidationPolicy.Evaluate(catalog, entry, Locale.Create("fi"));

        Assert.That(approval.Diagnostics, Is.Empty);
        Assert.That(
            ExportValidationPolicy.Evaluate(catalog).Diagnostics.Any(
                diagnostic => diagnostic.Code == DiagnosticCodes.SourcePlaceholderOnly),
            Is.False);
    }
}
