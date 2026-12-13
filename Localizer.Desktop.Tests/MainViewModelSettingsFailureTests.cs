using Avalonia.Headless.NUnit;
using Localizer.Application.Project;
using Localizer.Application.UseCases;
using Localizer.Core.Syntax;
using Localizer.Desktop.Services;
using Localizer.Desktop.Tests.Fakes;

namespace Localizer.Desktop.Tests;

public sealed class MainViewModelSettingsFailureTests
{
    private const string Failure = "settings file is damaged";

    private static readonly ProjectFolderBinding Binding = new()
    {
        CatalogId = "catalog",
        FolderPath = "project",
        ImportFileName = "in.csv",
        ExportFileName = "out.csv"
    };

    [AvaloniaTest]
    public void OpenCatalog_UnreadableProjectFolders_OpensWithoutAFolderAndExplains()
    {
        var fixture = MainViewModelFixture.Open(CatalogBuilder.WithEntries(["es"], "a"), Binding);
        Assert.That(fixture.ViewModel.HasProjectFolder, Is.True);
        fixture.ProjectSettings.FailureMessage = Failure;

        fixture.ViewModel.OpenCatalogCommand.Execute(null);
        fixture.PumpUntil(() => !fixture.ViewModel.OpenCatalogCommand.IsRunning);

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Dialogs.Messages, Has.One.Contains(Failure));
            Assert.That(fixture.ViewModel.HasCatalog, Is.True);
            Assert.That(fixture.ViewModel.HasProjectFolder, Is.False);
            Assert.That(fixture.ViewModel.StatusText, Does.StartWith("Opened"));
        });
    }

    [AvaloniaTest]
    public void NewCatalog_UnreadableProjectFolders_CreatesTheCatalogAndExplains()
    {
        var fixture = new MainViewModelFixture();
        fixture.ProjectSettings.FailureMessage = Failure;
        fixture.Dialogs.CreateResult = new CreateCatalogRequest
        {
            CatalogId = "catalog",
            SourceLocale = "en",
            RequiredLocales = ["es"],
            DefaultSyntaxProfile = MessageSyntaxProfile.Plain
        };

        fixture.ViewModel.NewCatalogCommand.Execute(null);
        fixture.PumpUntil(() => !fixture.ViewModel.NewCatalogCommand.IsRunning);

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Dialogs.Messages, Has.One.Contains(Failure));
            Assert.That(fixture.ViewModel.HasCatalog, Is.True);
        });
    }

    [AvaloniaTest]
    public void SetProjectFolder_UnwritableSettings_ExplainsAndKeepsThePreviousState()
    {
        var fixture = MainViewModelFixture.Open(CatalogBuilder.WithEntries(["es"], "a"));
        fixture.ProjectSettings.FailureMessage = Failure;
        fixture.Dialogs.ProjectDirectory = "project";
        fixture.Dialogs.ProjectFolderResult = Binding;

        fixture.ViewModel.SetProjectFolderCommand.Execute(null);
        fixture.PumpUntil(() => !fixture.ViewModel.SetProjectFolderCommand.IsRunning);

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Dialogs.Messages, Has.One.Contains(Failure));
            Assert.That(fixture.ViewModel.HasProjectFolder, Is.False);
        });
    }

    [AvaloniaTest]
    public void ChooseModel_UnreadableChoice_ExplainsAndLetsTheUserChooseAgain()
    {
        var fixture = new MainViewModelFixture();
        fixture.ModelCatalog.Models = ["mistral:latest"];
        fixture.ModelPreference.ReadFailureMessage = Failure;
        fixture.Dialogs.ModelResult = new DraftModelChoice("mistral:latest");

        fixture.ViewModel.ChooseDraftModelCommand.Execute(null);
        fixture.PumpUntil(() => !fixture.ViewModel.ChooseDraftModelCommand.IsRunning);

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Dialogs.Messages, Has.One.Contains(Failure));
            Assert.That(fixture.ModelPreference.ModelName, Is.EqualTo("mistral:latest"));
        });
    }

    [AvaloniaTest]
    public void ChooseModel_UnwritableChoice_Explains()
    {
        var fixture = new MainViewModelFixture();
        fixture.ModelCatalog.Models = ["mistral:latest"];
        fixture.ModelPreference.WriteFailureMessage = Failure;
        fixture.Dialogs.ModelResult = new DraftModelChoice("mistral:latest");

        fixture.ViewModel.ChooseDraftModelCommand.Execute(null);
        fixture.PumpUntil(() => !fixture.ViewModel.ChooseDraftModelCommand.IsRunning);

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Dialogs.Messages, Has.One.Contains(Failure));
            Assert.That(fixture.ViewModel.StatusText, Does.Not.StartWith("Draft model:"));
        });
    }
}
