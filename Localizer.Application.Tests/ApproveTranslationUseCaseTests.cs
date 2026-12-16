using Localizer.Application.UseCases;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;
using Localizer.Core.Syntax;

namespace Localizer.Application.Tests;

public sealed class ApproveTranslationUseCaseTests
{
    [Test]
    public void ApproveTranslation_SucceedsForValidDraft()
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

        var result = new ApproveTranslationUseCase().Execute(catalog, new ApproveTranslationRequest
        {
            Key = "ui.start",
            Locale = "es"
        });

        var entry = catalog.Entries[EntryKey.Create("ui.start")];
        Assert.That(result.Succeeded, Is.True);
        Assert.That(entry.Translations[Locale.Create("es")].State, Is.EqualTo(TranslationState.Approved));
        Assert.That(catalog.GetEffectiveStatus(entry, Locale.Create("es")), Is.EqualTo(TranslationEffectiveStatus.Approved));
    }

    [Test]
    public void ApproveTranslation_FailsWhenMissing()
    {
        var catalog = TestCatalogs.Create();
        new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest
        {
            Key = "ui.start",
            SourceText = "Start"
        });

        var result = new ApproveTranslationUseCase().Execute(catalog, new ApproveTranslationRequest
        {
            Key = "ui.start",
            Locale = "es"
        });

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.ErrorCode, Is.EqualTo(UseCaseErrorCodes.TranslationNotFound));
    }

    [Test]
    public void ApproveTranslation_FailsWhenAlreadyApproved()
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

        var result = new ApproveTranslationUseCase().Execute(catalog, new ApproveTranslationRequest
        {
            Key = "ui.start",
            Locale = "es"
        });

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.ErrorCode, Is.EqualTo(UseCaseErrorCodes.TranslationNotDraft));
    }

    [Test]
    public void ApproveTranslation_FailsWhenStale()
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

        new UpdateCatalogEntryUseCase().Execute(catalog, new UpdateCatalogEntryRequest
        {
            Key = "ui.start",
            SourceText = "Begin"
        });

        var result = new ApproveTranslationUseCase().Execute(catalog, new ApproveTranslationRequest
        {
            Key = "ui.start",
            Locale = "es"
        });

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.ErrorCode, Is.EqualTo(UseCaseErrorCodes.TranslationNotDraft));
    }

    [Test]
    public void ApproveTranslation_FailsWhenValidationBlocked()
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

        var result = new ApproveTranslationUseCase().Execute(catalog, new ApproveTranslationRequest
        {
            Key = "ui.score",
            Locale = "es"
        });

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.ErrorCode, Is.EqualTo(UseCaseErrorCodes.ValidationBlocked));
    }
}
