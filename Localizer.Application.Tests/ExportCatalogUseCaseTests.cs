using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;
using Localizer.Core.Syntax;

namespace Localizer.Application.Tests;

public sealed class ExportCatalogUseCaseTests
{
    [Test]
    public async Task ExportCatalog_SucceedsAndDelegatesToExporter()
    {
        var catalog = CreateFullyApprovedCatalog();
        var exporter = new FakeCatalogExporter();
        var useCase = new ExportCatalogUseCase(exporter);

        var outcome = await useCase.ExecuteAsync(catalog, "mem://export");

        Assert.That(outcome.Result.Succeeded, Is.True);
        Assert.That(outcome.Validation.HasBlockingErrors, Is.False);
        Assert.That(outcome.WrittenFiles, Is.EqualTo(new[] { "mem://export/es.json" }));
        Assert.That(exporter.CallCount, Is.EqualTo(1));
        Assert.That(exporter.LastOutputDirectory, Is.EqualTo("mem://export"));
    }

    [Test]
    public async Task ExportCatalog_BlockedWhenDraftRemains()
    {
        var catalog = TestCatalogs.Create();
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.start",
            SourceText = "Start"
        });
        new SetTranslationDraftUseCase().Execute(catalog, new SetTranslationDraftRequest
        {
            Key = "ui.start",
            Locale = "es",
            Text = "Empezar"
        });

        var exporter = new FakeCatalogExporter();
        var outcome = await new ExportCatalogUseCase(exporter).ExecuteAsync(catalog, "mem://export");

        Assert.That(outcome.Result.Succeeded, Is.False);
        Assert.That(outcome.Result.ErrorCode, Is.EqualTo(UseCaseErrorCodes.ValidationBlocked));
        Assert.That(outcome.Validation.HasBlockingErrors, Is.True);
        Assert.That(exporter.CallCount, Is.EqualTo(0));
    }

    [Test]
    public async Task ExportCatalog_BlockedWhenMissing()
    {
        var catalog = TestCatalogs.Create();
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.start",
            SourceText = "Start"
        });

        var exporter = new FakeCatalogExporter();
        var outcome = await new ExportCatalogUseCase(exporter).ExecuteAsync(catalog, "mem://export");

        Assert.That(outcome.Result.Succeeded, Is.False);
        Assert.That(outcome.Result.ErrorCode, Is.EqualTo(UseCaseErrorCodes.ValidationBlocked));
        Assert.That(exporter.CallCount, Is.EqualTo(0));
    }

    [Test]
    public async Task ExportCatalog_BlockedWhenValidationErrorsExist()
    {
        var catalog = TestCatalogs.Create(syntax: MessageSyntaxProfile.Composite);

        // AddEntry takes stored content as it is, as loading a file does, so export still has to check it.
        var entry = new CatalogEntry { Key = EntryKey.Create("ui.score"), SourceText = "Score {0}" };
        catalog.AddEntry(entry with
        {
            Translations = new Dictionary<Locale, Translation>
            {
                [Locale.Create("es")] = new Translation
                {
                    Text = "Puntuacion",
                    State = TranslationState.Approved,
                    BasedOnFingerprint = catalog.GetCurrentFingerprint(entry),
                    Provenance = new TranslationProvenance { Origin = TranslationOrigin.Human }
                }
            }
        });

        var exporter = new FakeCatalogExporter();
        var outcome = await new ExportCatalogUseCase(exporter).ExecuteAsync(catalog, "mem://export");

        Assert.That(outcome.Result.Succeeded, Is.False);
        Assert.That(outcome.Result.ErrorCode, Is.EqualTo(UseCaseErrorCodes.ValidationBlocked));
        Assert.That(exporter.CallCount, Is.EqualTo(0));
    }

    private static Catalog CreateFullyApprovedCatalog()
    {
        var catalog = TestCatalogs.Create();
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.start",
            SourceText = "Start"
        });
        new SetTranslationDraftUseCase().Execute(catalog, new SetTranslationDraftRequest
        {
            Key = "ui.start",
            Locale = "es",
            Text = "Empezar"
        });
        new ApproveTranslationUseCase().Execute(catalog, new ApproveTranslationRequest
        {
            Key = "ui.start",
            Locale = "es"
        });
        return catalog;
    }

    private sealed class FakeCatalogExporter : Localizer.Application.Export.ICatalogExporter
    {
        public int CallCount { get; private set; }

        public string? LastOutputDirectory { get; private set; }

        public Task<IReadOnlyList<string>> ExportAsync(
            string outputDirectory,
            IReadOnlyList<Localizer.Application.Export.LocaleTexts> texts,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastOutputDirectory = outputDirectory;
            IReadOnlyList<string> files = [$"{outputDirectory}/es.json"];
            return Task.FromResult(files);
        }
    }
}
