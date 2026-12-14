using Avalonia.Headless.NUnit;
using Localizer.Application.Drafting;
using Localizer.Application.Project;
using Localizer.Desktop.Tests.Fakes;

namespace Localizer.Desktop.Tests;

public sealed class MainViewModelDraftingTests
{
    [AvaloniaTest]
    public void WhileDrafting_EditingSavingAndCatalogCommandsAreBlocked()
    {
        var fixture = OpenWithPendingEdit();
        fixture.Drafts.Gate = new TaskCompletionSource();

        fixture.ViewModel.Drafting.DraftMissingAndStaleCommand.Execute(null);
        fixture.PumpUntil(() => fixture.ViewModel.Activity.IsBusy && fixture.Drafts.Started.Task.IsCompleted);

        Assert.Multiple(() =>
        {
            Assert.That(fixture.ViewModel.Document.IsDirty, Is.True);
            Assert.That(fixture.ViewModel.Commands.CanSave, Is.False);
            Assert.That(fixture.ViewModel.Commands.CanSaveAs, Is.False);
            Assert.That(fixture.ViewModel.Document.CanEditSelectedEntry, Is.False);
            Assert.That(fixture.ViewModel.Document.CanRunCatalogCommands, Is.False);
            Assert.That(fixture.ViewModel.Exchange.CanRunProjectCommands, Is.False);
        });

        fixture.Drafts.Gate.SetResult();
        fixture.PumpUntil(() => !fixture.ViewModel.Activity.IsBusy);

        Assert.Multiple(() =>
        {
            Assert.That(fixture.ViewModel.Commands.CanSave, Is.True);
            Assert.That(fixture.ViewModel.Document.CanEditSelectedEntry, Is.True);
            Assert.That(fixture.ViewModel.Document.CanRunCatalogCommands, Is.True);
            Assert.That(fixture.ViewModel.Exchange.CanRunProjectCommands, Is.True);
        });
    }

    [AvaloniaTest]
    public void WhileDrafting_ProgressShowsCompletedOfTotal()
    {
        var fixture = OpenWithPendingEdit();
        fixture.Drafts.Gate = new TaskCompletionSource();

        fixture.ViewModel.Drafting.DraftMissingAndStaleCommand.Execute(null);
        fixture.PumpUntil(() => !fixture.ViewModel.Activity.IsBusyProgressIndeterminate);

        Assert.Multiple(() =>
        {
            Assert.That(fixture.ViewModel.Activity.StatusText, Does.StartWith("Drafting 1 of 1"));
            Assert.That(fixture.ViewModel.Activity.BusyProgressMaximum, Is.EqualTo(1));
            Assert.That(fixture.ViewModel.Activity.BusyProgressValue, Is.EqualTo(1));
        });

        fixture.Drafts.Gate.SetResult();
        fixture.PumpUntil(() => !fixture.ViewModel.Activity.IsBusy);
    }

    [AvaloniaTest]
    public void AfterDrafting_StatusReportsAppliedCount()
    {
        var fixture = OpenWithPendingEdit();

        fixture.ViewModel.Drafting.DraftMissingAndStaleCommand.Execute(null);
        fixture.PumpUntil(() => !fixture.ViewModel.Activity.IsBusy && fixture.ViewModel.Activity.StatusText.StartsWith("Drafted", StringComparison.Ordinal));

        Assert.That(fixture.ViewModel.Activity.StatusText, Is.EqualTo("Drafted 1 of 1 item(s)."));
        Assert.That(fixture.Translation("es").Text, Is.EqualTo("Hola"));
    }

    [AvaloniaTest]
    public void LateProgressReport_IsIgnoredOnceDraftingEnded()
    {
        var fixture = OpenWithPendingEdit();
        fixture.ViewModel.Drafting.DraftMissingAndStaleCommand.Execute(null);
        fixture.PumpUntil(() => !fixture.ViewModel.Activity.IsBusy && fixture.ViewModel.Activity.StatusText.StartsWith("Drafted", StringComparison.Ordinal));
        var statusBefore = fixture.ViewModel.Activity.StatusText;

        fixture.Drafts.LastProgress!.Report(new TranslationDraftProgress(3, 9));
        fixture.Pump();

        Assert.Multiple(() =>
        {
            Assert.That(fixture.ViewModel.Activity.StatusText, Is.EqualTo(statusBefore));
            Assert.That(fixture.ViewModel.Activity.BusyProgressMaximum, Is.EqualTo(1));
        });
    }

    [AvaloniaTest]
    public void ProjectCommands_FollowTheProjectFolderBinding()
    {
        var folder = Path.Combine(Path.GetTempPath(), "game");
        var bound = MainViewModelFixture.Open(
            CatalogBuilder.WithEntries(["es"], "a"),
            new ProjectFolderBinding
            {
                CatalogId = "catalog",
                FolderPath = folder,
                ImportFileName = "UI.csv",
                ExportFileName = "UI.csv"
            });
        var unbound = MainViewModelFixture.Open(CatalogBuilder.WithEntries(["es"], "a"));

        Assert.Multiple(() =>
        {
            Assert.That(bound.ViewModel.Exchange.HasProjectFolder, Is.True);
            Assert.That(bound.ViewModel.Exchange.CanRunProjectCommands, Is.True);
            Assert.That(bound.ViewModel.Exchange.ProjectFolderText, Is.EqualTo("Project: game"));
            Assert.That(bound.ViewModel.Exchange.ProjectFolderToolTip, Does.Contain("Import: UI.csv"));
            Assert.That(unbound.ViewModel.Exchange.HasProjectFolder, Is.False);
            Assert.That(unbound.ViewModel.Exchange.CanRunProjectCommands, Is.False);
            Assert.That(unbound.ViewModel.Exchange.ProjectFolderText, Is.EqualTo("No project folder"));
        });
    }

    private static MainViewModelFixture OpenWithPendingEdit()
    {
        var catalog = CatalogBuilder.WithEntries(["es"], "a", "b");
        var fixture = MainViewModelFixture.Open(
            catalog,
            new ProjectFolderBinding
            {
                CatalogId = "catalog",
                FolderPath = Path.Combine(Path.GetTempPath(), "game"),
                ImportFileName = "UI.csv",
                ExportFileName = "UI.csv"
            });
        fixture.Translation("es").Text = "Hola";
        return fixture;
    }
}
