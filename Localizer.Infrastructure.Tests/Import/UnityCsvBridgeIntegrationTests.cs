using Localizer.Application.Export;
using Localizer.Application.Import;
using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;
using Localizer.Core.Syntax;
using Localizer.Infrastructure.Export;
using Localizer.Infrastructure.Import;

namespace Localizer.Infrastructure.Tests.Import;

public sealed class UnityCsvBridgeIntegrationTests
{
    [Test]
    public async Task ImportAndExport_RoundTripPreservesKeysSourceAndExternalIds()
    {
        var catalog = CreateUnityBridgeCatalog();
        var tempDirectory = TempDirectory.Create("localizer-unity-csv-tests");
        var csvPath = Path.Combine(tempDirectory, "unity-string-table-sample.csv");
        File.Copy(GetFixturePath("unity-string-table-sample.csv"), csvPath, overwrite: true);

        var importOutcome = await new ImportStringTableCsvUseCase(new UnityCsvReader(), new MergeStringTableCsvImportUseCase())
            .ExecuteAsync(catalog, csvPath);

        Assert.That(importOutcome.Result.Succeeded, Is.True);
        Assert.That(importOutcome.MergeOutcome.AddedCount, Is.EqualTo(5));

        var bonusEntry = catalog.Entries[EntryKey.Create("ui.victory.bonus_points")];
        Assert.That(bonusEntry.SyntaxProfileOverride, Is.EqualTo(MessageSyntaxProfile.Composite));
        Assert.That(
            bonusEntry.ExternalIds.Values[UnityCsvBridgeConstants.ExternalIdNamespace],
            Is.EqualTo("10000000003"));

        new SetTranslationDraftUseCase().Execute(catalog, new SetTranslationDraftRequest
        {
            Key = "ui.menu.start",
            Locale = "es",
            Text = "Empezar"
        });
        new ApproveTranslationUseCase().Execute(catalog, new ApproveTranslationRequest
        {
            Key = "ui.menu.start",
            Locale = "es"
        });

        var exportPath = Path.Combine(tempDirectory, "ui-export.csv");
        var exportOutcome = await new ExportStringTableCsvUseCase(new UnityCsvExporter()).ExecuteAsync(catalog, exportPath);

        Assert.That(exportOutcome.Result.Succeeded, Is.True);

        var exported = await new UnityCsvReader().ReadAsync(exportPath, catalog.SourceLocale.Value);
        var startRow = exported.Rows.Single(row => row.Key == "ui.menu.start");
        var titleRow = exported.Rows.Single(row => row.Key == "ui.victory.title");

        Assert.That(startRow.SourceText, Is.EqualTo("Start"));
        Assert.That(titleRow.ExternalId, Is.EqualTo("10000000001"));
    }

    [Test]
    public async Task Export_WritesUtf8WithoutBomAndApprovedCellsOnly()
    {
        var catalog = CreateUnityBridgeCatalog();
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.menu.start",
            SourceText = "Start"
        });

        var entry = catalog.Entries[EntryKey.Create("ui.menu.start")];
        catalog.ReplaceEntry(entry with
        {
            ExternalIds = new ExternalIds
            {
                Values = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [UnityCsvBridgeConstants.ExternalIdNamespace] = "10000000005"
                }
            }
        });

        new SetTranslationDraftUseCase().Execute(catalog, new SetTranslationDraftRequest
        {
            Key = "ui.menu.start",
            Locale = "es",
            Text = "Empezar"
        });
        new ApproveTranslationUseCase().Execute(catalog, new ApproveTranslationRequest
        {
            Key = "ui.menu.start",
            Locale = "es"
        });

        var exportPath = Path.Combine(TempDirectory.Create("localizer-unity-csv-tests"), "ui-export.csv");
        await new UnityCsvExporter().ExportAsync(exportPath, catalog, ApprovedLocaleTexts.From(catalog));

        var bytes = await File.ReadAllBytesAsync(exportPath);
        var csv = System.Text.Encoding.UTF8.GetString(bytes);

        Assert.That(bytes[0], Is.Not.EqualTo(0xEF));
        Assert.That(bytes[^1], Is.EqualTo((byte)'\n'));
        Assert.That(csv, Does.StartWith("Key,Id,English(en),Spanish(es)"));
        Assert.That(csv, Does.Contain("ui.menu.start,10000000005,Start,Empezar"));
    }

    [Test]
    public void Merge_UpdatesSourceTextWithoutRemovingApprovedTranslations()
    {
        var catalog = CreateUnityBridgeCatalog();
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.menu.start",
            SourceText = "Start"
        });

        var entry = catalog.Entries[EntryKey.Create("ui.menu.start")];
        var fingerprint = catalog.GetCurrentFingerprint(entry);
        catalog.ReplaceEntry(entry with
        {
            Translations = new Dictionary<Locale, Translation>
            {
                [Locale.Create("es")] = new Translation
                {
                    Text = "Empezar",
                    State = TranslationState.Approved,
                    BasedOnFingerprint = fingerprint,
                    Provenance = new TranslationProvenance { Origin = TranslationOrigin.Human }
                }
            }
        });

        var mergeOutcome = new MergeStringTableCsvImportUseCase().Execute(
            catalog,
            new StringTableCsvDocument
            {
                ExternalIdNamespace = UnityCsvBridgeConstants.ExternalIdNamespace,
                SourceLocale = "en",
                TargetLocales = ["es"],
                Rows =
                [
                    new StringTableCsvRow
                    {
                        Key = "ui.menu.start",
                        ExternalId = "10000000005",
                        SourceText = "Start now"
                    }
                ]
            });

        var updated = catalog.Entries[EntryKey.Create("ui.menu.start")];

        Assert.That(mergeOutcome.Result.Succeeded, Is.True);
        Assert.That(mergeOutcome.UpdatedCount, Is.EqualTo(1));
        Assert.That(updated.SourceText, Is.EqualTo("Start now"));
        Assert.That(updated.Translations[Locale.Create("es")].Text, Is.EqualTo("Empezar"));
        Assert.That(catalog.GetEffectiveStatus(updated, Locale.Create("es")), Is.EqualTo(TranslationEffectiveStatus.Stale));
    }

    [Test]
    public void Merge_RejectsSourceLocaleMismatch()
    {
        var catalog = CreateUnityBridgeCatalog();

        var mergeOutcome = new MergeStringTableCsvImportUseCase().Execute(
            catalog,
            new StringTableCsvDocument
            {
                ExternalIdNamespace = UnityCsvBridgeConstants.ExternalIdNamespace,
                SourceLocale = "fi",
                TargetLocales = ["es"],
                Rows =
                [
                    new StringTableCsvRow
                    {
                        Key = "ui.menu.start",
                        ExternalId = "1",
                        SourceText = "Aloita"
                    }
                ]
            });

        Assert.That(mergeOutcome.Result.Succeeded, Is.False);
        Assert.That(mergeOutcome.Result.ErrorCode, Is.EqualTo(UseCaseErrorCodes.ImportLocaleMismatch));
        Assert.That(mergeOutcome.Result.ErrorMessage, Does.Contain("fi").And.Contain("en"));
    }

    private static Catalog CreateUnityBridgeCatalog() =>
        TestCatalogs.Create("sample-game", ["es"]);

    private static string GetFixturePath(string fileName) =>
        Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", fileName);
}
