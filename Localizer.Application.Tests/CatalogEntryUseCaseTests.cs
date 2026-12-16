using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;

namespace Localizer.Application.Tests;

public sealed class CatalogEntryUseCaseTests
{
    [Test]
    public void AddUpdateAndRemoveEntry_Succeed()
    {
        var catalog = TestCatalogs.Create();
        var add = new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.win.confirm_quit",
            SourceText = "Are you sure?",
            DeveloperNotes = "Quit confirm dialog"
        });

        var update = new UpdateCatalogEntryUseCase().Execute(catalog, new UpdateCatalogEntryRequest
        {
            Key = "ui.win.confirm_quit",
            SourceText = "Quit the game?",
            DeveloperNotes = "Updated note"
        });

        Assert.That(add.Succeeded, Is.True);
        Assert.That(update.Succeeded, Is.True);
        Assert.That(catalog.Entries[EntryKey.Create("ui.win.confirm_quit")].SourceText, Is.EqualTo("Quit the game?"));

        var remove = new RemoveCatalogEntryUseCase().Execute(catalog, "ui.win.confirm_quit");

        Assert.That(remove.Succeeded, Is.True);
        Assert.That(catalog.Entries, Is.Empty);
    }

    [Test]
    public void AddEntry_FailsForDuplicateKey()
    {
        var catalog = TestCatalogs.Create();
        var request = new AddCatalogEntryRequest
        {
            Key = "ui.start",
            SourceText = "Start"
        };

        Assert.That(new AddCatalogEntryUseCase().Execute(catalog, request).Succeeded, Is.True);
        var duplicate = new AddCatalogEntryUseCase().Execute(catalog, request);

        Assert.That(duplicate.Succeeded, Is.False);
        Assert.That(duplicate.ErrorCode, Is.EqualTo(EntryKeyRules.DuplicateKeyCode));
    }

    [Test]
    public void UpdateEntry_PreservesApprovedTranslationAndMarksStale()
    {
        var catalog = TestCatalogs.Create();
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.start",
            SourceText = "Start"
        });

        var entry = catalog.Entries[EntryKey.Create("ui.start")];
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

        var update = new UpdateCatalogEntryUseCase().Execute(catalog, new UpdateCatalogEntryRequest
        {
            Key = "ui.start",
            SourceText = "Begin"
        });

        var updated = catalog.Entries[EntryKey.Create("ui.start")];
        Assert.That(update.Succeeded, Is.True);
        Assert.That(updated.Translations[Locale.Create("es")].Text, Is.EqualTo("Empezar"));
        Assert.That(updated.Translations[Locale.Create("es")].State, Is.EqualTo(TranslationState.Approved));
        Assert.That(catalog.GetEffectiveStatus(updated, Locale.Create("es")), Is.EqualTo(TranslationEffectiveStatus.Stale));
    }

    [Test]
    public void SetTranslationDraft_StoresHumanDraftAgainstCurrentFingerprint()
    {
        var catalog = TestCatalogs.Create();
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.start",
            SourceText = "Start"
        });

        var result = new SetTranslationDraftUseCase().Execute(catalog, new SetTranslationDraftRequest
        {
            Key = "ui.start",
            Locale = "es",
            Text = "Empezar"
        });

        var entry = catalog.Entries[EntryKey.Create("ui.start")];
        var translation = entry.Translations[Locale.Create("es")];

        Assert.That(result.Succeeded, Is.True);
        Assert.That(translation.State, Is.EqualTo(TranslationState.Draft));
        Assert.That(translation.Provenance.Origin, Is.EqualTo(TranslationOrigin.Human));
        Assert.That(translation.BasedOnFingerprint, Is.EqualTo(catalog.GetCurrentFingerprint(entry)));
        Assert.That(catalog.GetEffectiveStatus(entry, Locale.Create("es")), Is.EqualTo(TranslationEffectiveStatus.Draft));
    }

    [Test]
    public void SetTranslationDraft_FailsForUnknownLocale()
    {
        var catalog = TestCatalogs.Create();
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.start",
            SourceText = "Start"
        });

        var result = new SetTranslationDraftUseCase().Execute(catalog, new SetTranslationDraftRequest
        {
            Key = "ui.start",
            Locale = "fi",
            Text = "Aloita"
        });

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.ErrorCode, Is.EqualTo(UseCaseErrorCodes.LocaleNotRequired));
    }

}
