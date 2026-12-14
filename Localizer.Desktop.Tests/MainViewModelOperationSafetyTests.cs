using Avalonia.Headless.NUnit;
using CommunityToolkit.Mvvm.Input;
using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Core.Identity;
using Localizer.Core.Syntax;
using Localizer.Desktop.Tests.Fakes;
using Localizer.Desktop.ViewModels;

namespace Localizer.Desktop.Tests;

public sealed class MainViewModelOperationSafetyTests
{
    [AvaloniaTest]
    public void NewCatalog_DuringDrafting_IsRefusedAndKeepsTheOpenCatalog()
    {
        var fixture = StartGatedDrafting(CatalogBuilder.WithEntries(["es"], "a"));
        fixture.Dialogs.CreateResult = NewCatalogRequest();

        fixture.ViewModel.Commands.NewCatalogCommand.Execute(null);
        fixture.Pump();
        var created = fixture.Dialogs.CreatePromptCount;
        FinishDrafting(fixture);

        Assert.Multiple(() =>
        {
            Assert.That(created, Is.Zero);
            Assert.That(fixture.Dialogs.Messages, Has.Some.Contains("Operation in progress"));
            Assert.That(fixture.ViewModel.Document.EntryList.Entries.Select(row => row.Key), Is.EqualTo(new[] { "a" }));
        });
    }

    [AvaloniaTest]
    public void OpenCatalog_DuringDrafting_IsRefusedWithoutAskingForAFile()
    {
        var fixture = StartGatedDrafting(CatalogBuilder.WithEntries(["es"], "a"));
        var picksBefore = fixture.Dialogs.OpenPickCount;

        fixture.ViewModel.Commands.OpenCatalogCommand.Execute(null);
        fixture.Pump();
        var picks = fixture.Dialogs.OpenPickCount;
        FinishDrafting(fixture);

        Assert.Multiple(() =>
        {
            Assert.That(picks, Is.EqualTo(picksBefore));
            Assert.That(fixture.Dialogs.Messages, Has.Some.Contains("Operation in progress"));
        });
    }

    [AvaloniaTest]
    public void ConfirmClose_DuringAnOperationOnACleanCatalog_IsRefused()
    {
        var fixture = StartGatedDrafting(CatalogBuilder.WithEntries(["es"], "a"));

        var task = fixture.ViewModel.Commands.ConfirmCloseAsync();
        fixture.PumpUntil(() => task.IsCompleted);
        FinishDrafting(fixture);

        Assert.Multiple(() =>
        {
            Assert.That(task.Result, Is.False);
            Assert.That(fixture.Dialogs.Messages, Has.Some.Contains("Operation in progress"));
        });
    }

    [AvaloniaTest]
    public void ReplacedOperation_DoesNotClearBusyOrOverwriteTheStatusOfTheNewerOne()
    {
        var fixture = StartGatedDrafting(CatalogBuilder.WithEntries(["es"], "a"));
        fixture.Store.LoadGate = new TaskCompletionSource();

        var drafting = ((IAsyncRelayCommand)fixture.ViewModel.Drafting.DraftMissingAndStaleCommand).ExecutionTask!;
        var open = fixture.ViewModel.Commands.OpenCatalogFileAsync(MainViewModelFixture.CatalogPath);
        fixture.PumpUntil(() => drafting.IsCompleted);

        Assert.Multiple(() =>
        {
            Assert.That(fixture.ViewModel.Activity.IsBusy, Is.True);
            Assert.That(fixture.ViewModel.Activity.StatusText, Is.Not.EqualTo("Operation cancelled."));
        });

        fixture.Store.LoadGate.SetResult();
        fixture.PumpUntil(() => open.IsCompleted && !fixture.ViewModel.Activity.IsBusy);
    }

    [AvaloniaTest]
    public void AddingAnEntry_ReportsItsDiagnostics()
    {
        var fixture = MainViewModelFixture.Open(CatalogBuilder.Create(["es"], MessageSyntaxProfile.Composite));
        fixture.Dialogs.AddEntryResult = new AddCatalogEntryRequest { Key = "glue", SourceText = "{0}" };

        fixture.ViewModel.Commands.AddEntryCommand.Execute(null);
        fixture.PumpUntil(() => fixture.ViewModel.Document.EntryList.Entries.Count == 1);

        Assert.That(fixture.ViewModel.Document.Diagnostics, Has.Some.Matches<DiagnosticRowViewModel>(row => row.EntryKey == "glue"));
    }

    [AvaloniaTest]
    public void RemovingAnEntry_DropsItsDiagnostics()
    {
        var catalog = CatalogBuilder.Create(["es"], MessageSyntaxProfile.Composite);
        CatalogBuilder.AddEntry(catalog, "glue", "{0}");
        var fixture = MainViewModelFixture.Open(catalog);
        Assume.That(fixture.ViewModel.Document.Diagnostics, Is.Not.Empty);

        fixture.ViewModel.Commands.RemoveEntryCommand.Execute(null);
        fixture.PumpUntil(() => fixture.ViewModel.Document.EntryList.Entries.Count == 0);

        Assert.That(fixture.ViewModel.Document.Diagnostics, Is.Empty);
    }

    [AvaloniaTest]
    public void ReRunChecks_UsesTheTextStillInTheEditor()
    {
        var catalog = CatalogBuilder.Create(["es"], MessageSyntaxProfile.Composite);
        CatalogBuilder.AddEntry(catalog, "a", "Hello");
        var fixture = MainViewModelFixture.Open(catalog);
        Assume.That(fixture.ViewModel.Document.Diagnostics, Is.Empty);
        fixture.ViewModel.Document.Editor.SourceText = "{0}";

        fixture.ViewModel.Commands.ValidateCatalogCommand.Execute(null);
        fixture.PumpUntil(() => fixture.ViewModel.Activity.StatusText.StartsWith("Validation", StringComparison.Ordinal));

        Assert.That(fixture.ViewModel.Document.Diagnostics, Is.Not.Empty);
    }

    [AvaloniaTest]
    public void ClearingATranslation_RemovesIt()
    {
        var catalog = CatalogBuilder.WithEntries(["es"], "a");
        CatalogBuilder.AddDraft(catalog, "a", "es", "Hola");
        var fixture = MainViewModelFixture.Open(catalog);

        fixture.Translation("es").Text = string.Empty;
        fixture.ViewModel.Commands.ValidateCatalogCommand.Execute(null);
        fixture.PumpUntil(() => fixture.ViewModel.Activity.StatusText.StartsWith("Validation", StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(catalog.Entries[EntryKey.Create("a")].Translations, Is.Empty);
            Assert.That(fixture.Translation("es").Text, Is.Empty);
            Assert.That(fixture.Translation("es").IsDraft, Is.False);
            Assert.That(fixture.ViewModel.Activity.StatusText, Does.Not.Contain("Applied edits"));
        });
    }

    [AvaloniaTest]
    public void ClearingATranslation_OfAnEntryThatAllowsEmptyText_StoresEmptyText()
    {
        var catalog = CatalogBuilder.Create(["es"]);
        Assert.That(
            new AddCatalogEntryUseCase().Execute(
                catalog,
                new AddCatalogEntryRequest { Key = "a", SourceText = "Source", AllowEmptyText = true }).Succeeded,
            Is.True);
        CatalogBuilder.AddDraft(catalog, "a", "es", "Hola");
        var fixture = MainViewModelFixture.Open(catalog);

        fixture.Translation("es").Text = string.Empty;
        fixture.ViewModel.Commands.ValidateCatalogCommand.Execute(null);
        fixture.PumpUntil(() => fixture.ViewModel.Activity.StatusText.StartsWith("Validation", StringComparison.Ordinal));

        var stored = catalog.Entries[EntryKey.Create("a")].Translations[Locale.Create("es")];
        Assert.That(stored.Text, Is.Empty);
    }

    [AvaloniaTest]
    public void DraftAll_WithApprovedTranslations_AsksAndNamesTheCount()
    {
        var fixture = OpenWithApproved();
        fixture.Dialogs.ConfirmAnswer = false;

        fixture.ViewModel.Drafting.DraftAllCommand.Execute(null);
        fixture.Pump();

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Dialogs.Confirmations, Has.Count.EqualTo(1));
            Assert.That(fixture.Dialogs.Confirmations[0], Does.Contain("2 Approved"));
            Assert.That(fixture.Drafts.Started.Task.IsCompleted, Is.False);
            Assert.That(fixture.ViewModel.Activity.IsBusy, Is.False);
        });
    }

    [AvaloniaTest]
    public void DraftAll_WhenConfirmed_ReplacesTheApprovedText()
    {
        var fixture = OpenWithApproved();
        fixture.Dialogs.ConfirmAnswer = true;

        fixture.ViewModel.Drafting.DraftAllCommand.Execute(null);
        fixture.PumpUntil(() => !fixture.ViewModel.Activity.IsBusy && fixture.ViewModel.Activity.StatusText.StartsWith("Drafted", StringComparison.Ordinal));

        Assert.That(fixture.Translation("es").Text, Is.EqualTo("Draft a es"));
    }

    [AvaloniaTest]
    public void DraftAll_WithoutApprovedTranslations_DoesNotAsk()
    {
        var fixture = MainViewModelFixture.Open(CatalogBuilder.WithEntries(["es"], "a"));

        fixture.ViewModel.Drafting.DraftAllCommand.Execute(null);
        fixture.PumpUntil(() => !fixture.ViewModel.Activity.IsBusy && fixture.ViewModel.Activity.StatusText.StartsWith("Drafted", StringComparison.Ordinal));

        Assert.That(fixture.Dialogs.Confirmations, Is.Empty);
    }

    [AvaloniaTest]
    public void RemoveEntry_WithTranslations_AsksAndKeepsTheEntryOnNo()
    {
        var catalog = CatalogBuilder.WithEntries(["es"], "a");
        CatalogBuilder.AddDraft(catalog, "a", "es", "Hola");
        var fixture = MainViewModelFixture.Open(catalog);
        fixture.Dialogs.ConfirmAnswer = false;

        fixture.ViewModel.Commands.RemoveEntryCommand.Execute(null);
        fixture.Pump();

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Dialogs.Confirmations, Has.Count.EqualTo(1));
            Assert.That(catalog.Entries, Has.Count.EqualTo(1));
        });
    }

    [AvaloniaTest]
    public void RemoveEntry_WithTranslations_RemovesOnYes()
    {
        var catalog = CatalogBuilder.WithEntries(["es"], "a");
        CatalogBuilder.AddDraft(catalog, "a", "es", "Hola");
        var fixture = MainViewModelFixture.Open(catalog);
        fixture.Dialogs.ConfirmAnswer = true;

        fixture.ViewModel.Commands.RemoveEntryCommand.Execute(null);
        fixture.PumpUntil(() => catalog.Entries.Count == 0);

        Assert.That(fixture.Dialogs.Confirmations, Has.Count.EqualTo(1));
    }

    [AvaloniaTest]
    public void RemoveEntry_WithoutTranslations_DoesNotAsk()
    {
        var catalog = CatalogBuilder.WithEntries(["es"], "a");
        var fixture = MainViewModelFixture.Open(catalog);

        fixture.ViewModel.Commands.RemoveEntryCommand.Execute(null);
        fixture.PumpUntil(() => catalog.Entries.Count == 0);

        Assert.That(fixture.Dialogs.Confirmations, Is.Empty);
    }

    [AvaloniaTest]
    public void SelectionChange_ThatThrows_IsShownAsAMessage()
    {
        var fixture = MainViewModelFixture.Open(CatalogBuilder.WithEntries(["es"], "a", "b"));
        fixture.ViewModel.Document.Editor.Translations.Clear();
        fixture.ViewModel.Document.Editor.Translations.Add(null!);

        fixture.ViewModel.Document.EntryList.SelectedEntry = fixture.ViewModel.Document.EntryList.Entries[1];
        fixture.Pump();

        Assert.That(fixture.Dialogs.Messages, Has.Some.Contains("Selection failed"));
    }

    private static MainViewModelFixture OpenWithApproved()
    {
        var catalog = CatalogBuilder.WithEntries(["es", "fi"], "a");
        CatalogBuilder.AddDraft(catalog, "a", "es", "Hola");
        CatalogBuilder.AddDraft(catalog, "a", "fi", "Moi");
        var approve = new ApproveTranslationUseCase();
        Assert.That(approve.Execute(catalog, new ApproveTranslationRequest { Key = "a", Locale = "es" }).Succeeded, Is.True);
        Assert.That(approve.Execute(catalog, new ApproveTranslationRequest { Key = "a", Locale = "fi" }).Succeeded, Is.True);
        return MainViewModelFixture.Open(catalog);
    }

    private static MainViewModelFixture StartGatedDrafting(Catalog catalog)
    {
        var fixture = MainViewModelFixture.Open(catalog);
        fixture.Drafts.Gate = new TaskCompletionSource();
        fixture.ViewModel.Drafting.DraftMissingAndStaleCommand.Execute(null);
        fixture.PumpUntil(() => fixture.ViewModel.Activity.IsBusy && fixture.Drafts.Started.Task.IsCompleted);
        return fixture;
    }

    private static void FinishDrafting(MainViewModelFixture fixture)
    {
        fixture.Drafts.Gate!.SetResult();
        fixture.PumpUntil(() => !fixture.ViewModel.Activity.IsBusy);
    }

    private static CreateCatalogRequest NewCatalogRequest() =>
        new() { CatalogId = "fresh", SourceLocale = "en", RequiredLocales = ["es"] };
}
