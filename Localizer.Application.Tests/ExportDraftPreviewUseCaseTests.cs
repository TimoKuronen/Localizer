using Localizer.Application.Export;
using Localizer.Application.Persistence;
using Localizer.Application.UseCases;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;
using Localizer.Core.Syntax;

namespace Localizer.Application.Tests;

public sealed class ExportDraftPreviewUseCaseTests
{
    private static readonly Locale Spanish = Locale.Create("es");

    [Test]
    public async Task Execute_IncludesApprovedDraftAndStaleAndListsMissingAsLeftOut()
    {
        var catalog = TestCatalogs.Create(syntax: MessageSyntaxProfile.Plain);
        TestCatalogs.AddEntry(catalog, "a.approved", "A");
        TestCatalogs.AddEntry(catalog, "b.draft", "B");
        TestCatalogs.AddEntry(catalog, "c.stale", "C");
        TestCatalogs.AddEntry(catalog, "d.missing", "D");
        TestCatalogs.SetDraft(catalog, "a.approved", "Aa");
        TestCatalogs.Approve(catalog, "a.approved");
        TestCatalogs.SetDraft(catalog, "b.draft", "Bb");
        TestCatalogs.SetDraft(catalog, "c.stale", "Cc");
        TestCatalogs.Approve(catalog, "c.stale");
        new UpdateCatalogEntryUseCase().Execute(catalog, new UpdateCatalogEntryRequest { Key = "c.stale", SourceText = "C2" });
        var writer = new RecordingWriter();

        var outcome = await new ExportDraftPreviewUseCase(writer).ExecuteAsync(catalog, "out");

        var summary = outcome.Report.LocaleSummaries.Single();
        Assert.Multiple(() =>
        {
            Assert.That(outcome.Result.Succeeded, Is.True);
            Assert.That(writer.Files.Single().Texts.Select(pair => pair.Key), Is.EqualTo(new[] { "a.approved", "b.draft", "c.stale" }));
            Assert.That(writer.Files.Single().Texts.Select(pair => pair.Value), Is.EqualTo(new[] { "Aa", "Bb", "Cc" }));
            Assert.That(summary.ApprovedCount, Is.EqualTo(1));
            Assert.That(summary.DraftCount, Is.EqualTo(1));
            Assert.That(summary.StaleCount, Is.EqualTo(1));
            Assert.That(summary.MissingCount, Is.EqualTo(1));
            Assert.That(outcome.Report.SkippedItems.Single().Key, Is.EqualTo("d.missing"));
            Assert.That(outcome.Report.SkippedItems.Single().Reason, Is.EqualTo(DraftPreviewSkippedItem.SkipReason.Missing));
        });
    }

    [Test]
    public async Task Execute_LeavesOutTranslationsWithBlockingValidationErrors()
    {
        var catalog = TestCatalogs.Create(syntax: MessageSyntaxProfile.Composite);
        TestCatalogs.AddEntry(catalog, "count.label", "{0} items");
        TestCatalogs.AddEntry(catalog, "ui.quit", "Quit");
        TestCatalogs.SetDraft(catalog, "count.label", "elementos");
        TestCatalogs.SetDraft(catalog, "ui.quit", "Salir");
        var writer = new RecordingWriter();

        var outcome = await new ExportDraftPreviewUseCase(writer).ExecuteAsync(catalog, "out");

        var skipped = outcome.Report.SkippedItems.Single();
        Assert.Multiple(() =>
        {
            Assert.That(writer.Files.Single().Texts.Select(pair => pair.Key), Is.EqualTo(new[] { "ui.quit" }));
            Assert.That(skipped.Key, Is.EqualTo("count.label"));
            Assert.That(skipped.Reason, Is.EqualTo(DraftPreviewSkippedItem.SkipReason.InvalidTranslation));
            Assert.That(outcome.Report.LocaleSummaries.Single().InvalidCount, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Execute_DoesNotChangeTheCatalog()
    {
        var catalog = TestCatalogs.Create(syntax: MessageSyntaxProfile.Plain);
        TestCatalogs.AddEntry(catalog, "ui.start", "Start");
        TestCatalogs.SetDraft(catalog, "ui.start", "Empezar");

        await new ExportDraftPreviewUseCase(new RecordingWriter()).ExecuteAsync(catalog, "out");

        var entry = catalog.Entries[EntryKey.Create("ui.start")];
        Assert.Multiple(() =>
        {
            Assert.That(entry.Translations[Spanish].State, Is.EqualTo(TranslationState.Draft));
            Assert.That(catalog.GetEffectiveStatus(entry, Spanish), Is.EqualTo(TranslationEffectiveStatus.Draft));
        });
    }

    [Test]
    public async Task Execute_ReportsWriterFailureAsOutcome()
    {
        var catalog = TestCatalogs.Create(syntax: MessageSyntaxProfile.Plain);
        var writer = new RecordingWriter
        {
            Failure = new CatalogPersistenceException(CatalogPersistenceErrorCodes.IoFailed, "disk full")
        };

        var outcome = await new ExportDraftPreviewUseCase(writer).ExecuteAsync(catalog, "out");

        Assert.Multiple(() =>
        {
            Assert.That(outcome.Result.Succeeded, Is.False);
            Assert.That(outcome.Result.ErrorCode, Is.EqualTo(CatalogPersistenceErrorCodes.IoFailed));
            Assert.That(outcome.WrittenFiles, Is.Empty);
        });
    }

    private sealed class RecordingWriter : IDraftPreviewWriter
    {
        public IReadOnlyList<LocaleTexts> Files { get; private set; } = [];

        public Exception? Failure { get; init; }

        public Task<IReadOnlyList<string>> WriteAsync(
            string outputDirectory,
            IReadOnlyList<LocaleTexts> files,
            CancellationToken cancellationToken = default)
        {
            if (Failure is not null)
            {
                throw Failure;
            }

            Files = files;
            return Task.FromResult<IReadOnlyList<string>>(
                files.Select(file => $"{outputDirectory}/{file.Locale.Value}.json").ToList());
        }
    }
}
