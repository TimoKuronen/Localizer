using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;
using Localizer.Core.Syntax;

namespace Localizer.Application.Tests;

public sealed class CatalogQueryUseCaseTests
{
    [Test]
    public void GetWorkQueue_ReturnsMissingAndStaleItemsInStableOrder()
    {
        var catalog = CreateCatalogWithMixedStatuses();

        var queue = new GetWorkQueueUseCase().Execute(catalog, WorkQueueFilter.Missing | WorkQueueFilter.Stale);

        Assert.That(queue.Select(item => $"{item.Key.Value}:{item.Locale.Value}:{item.Status}"), Is.EqualTo(new[]
        {
            "ui.help:es:Missing",
            "ui.start:es:Stale"
        }));
    }

    [Test]
    public void GetCatalogStatusSummary_CountsEachEffectiveStatus()
    {
        var catalog = CreateCatalogWithMixedStatuses();

        var summary = new GetCatalogStatusSummaryUseCase().Execute(catalog);

        Assert.That(summary.EntryCount, Is.EqualTo(3));
        Assert.That(summary.MissingCount, Is.EqualTo(1));
        Assert.That(summary.StaleCount, Is.EqualTo(1));
        Assert.That(summary.DraftCount, Is.EqualTo(1));
        Assert.That(summary.ApprovedCount, Is.EqualTo(0));
        Assert.That(summary.RequiredLocaleSlotCount, Is.EqualTo(3));
    }

    [Test]
    public void ValidateCatalog_ReturnsBlockingDiagnosticsForBrokenComposite()
    {
        var catalog = TestCatalogs.Create(syntax: MessageSyntaxProfile.Composite);

        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.score",
            SourceText = "Score {0}"
        });

        new SetTranslationDraftUseCase().Execute(catalog, new SetTranslationDraftRequest
        {
            Key = "ui.score",
            Locale = "es",
            Text = "Puntuacion"
        });

        var result = new ValidateCatalogUseCase().Execute(catalog);

        Assert.That(result.HasBlockingErrors, Is.True);
        Assert.That(result.Diagnostics, Is.Not.Empty);
    }

    private static Catalog CreateCatalogWithMixedStatuses()
    {
        var catalog = TestCatalogs.Create();

        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.start",
            SourceText = "Start"
        });
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.help",
            SourceText = "Help"
        });
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.quit",
            SourceText = "Quit"
        });

        var start = catalog.Entries[EntryKey.Create("ui.start")];
        var oldFingerprint = catalog.GetCurrentFingerprint(start);
        catalog.ReplaceEntry(start with
        {
            SourceText = "Begin",
            Translations = new Dictionary<Locale, Translation>
            {
                [Locale.Create("es")] = new Translation
                {
                    Text = "Empezar",
                    State = TranslationState.Approved,
                    BasedOnFingerprint = oldFingerprint,
                    Provenance = new TranslationProvenance { Origin = TranslationOrigin.Human }
                }
            }
        });

        new SetTranslationDraftUseCase().Execute(catalog, new SetTranslationDraftRequest
        {
            Key = "ui.quit",
            Locale = "es",
            Text = "Salir"
        });

        return catalog;
    }
}
