using Avalonia.Headless.NUnit;
using Localizer.Application.UseCases;
using Localizer.Desktop.Tests.Fakes;

namespace Localizer.Desktop.Tests;

public sealed class MainViewModelSaveTests
{
    [AvaloniaTest]
    public void OpenedCatalog_StartsCleanWithSaveDisabled()
    {
        var fixture = MainViewModelFixture.Open(CatalogBuilder.WithEntries(["es"], "a"));

        Assert.Multiple(() =>
        {
            Assert.That(fixture.ViewModel.Document.IsDirty, Is.False);
            Assert.That(fixture.ViewModel.Commands.CanSave, Is.False);
            Assert.That(fixture.ViewModel.Commands.CanSaveAs, Is.True);
            Assert.That(fixture.ViewModel.WindowTitle, Is.EqualTo($"Localizer {AppVersion.Current} - {MainViewModelFixture.CatalogPath}"));
        });
    }

    [AvaloniaTest]
    public void EditingTranslationText_EnablesSaveAndMarksTheTitle()
    {
        var fixture = MainViewModelFixture.Open(CatalogBuilder.WithEntries(["es"], "a"));

        fixture.Translation("es").Text = "Hola";

        Assert.Multiple(() =>
        {
            Assert.That(fixture.ViewModel.Commands.CanSave, Is.True);
            Assert.That(fixture.ViewModel.WindowTitle, Does.EndWith("*"));
        });
    }

    [AvaloniaTest]
    public void Save_WritesToTheKnownPathWithoutAskingForOne()
    {
        var fixture = MainViewModelFixture.Open(CatalogBuilder.WithEntries(["es"], "a"));
        fixture.Translation("es").Text = "Hola";

        fixture.ViewModel.Commands.SaveCatalogCommand.Execute(null);
        fixture.PumpUntil(() => !fixture.ViewModel.Document.IsDirty && !fixture.ViewModel.Activity.IsBusy);

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Store.SavedPaths, Is.EqualTo(new[] { MainViewModelFixture.CatalogPath }));
            Assert.That(fixture.Dialogs.SavePickCount, Is.Zero);
            Assert.That(fixture.ViewModel.Commands.CanSave, Is.False);
            Assert.That(fixture.ViewModel.Activity.StatusText, Is.EqualTo($"Saved {MainViewModelFixture.CatalogPath}"));
        });
    }

    [AvaloniaTest]
    public void Save_WithNothingToSave_DoesNotWrite()
    {
        var fixture = MainViewModelFixture.Open(CatalogBuilder.WithEntries(["es"], "a"));

        Assert.That(fixture.ViewModel.Commands.SaveCatalogCommand.CanExecute(null), Is.False);
    }

    [AvaloniaTest]
    public void NewCatalog_IsDirtyButNeedsSaveAs()
    {
        var fixture = new MainViewModelFixture();
        fixture.Dialogs.CreateResult = NewCatalogRequest();

        fixture.ViewModel.Commands.NewCatalogCommand.Execute(null);
        fixture.PumpUntil(() => fixture.ViewModel.Document.HasCatalog);

        Assert.Multiple(() =>
        {
            Assert.That(fixture.ViewModel.Document.IsDirty, Is.True);
            Assert.That(fixture.ViewModel.Commands.CanSave, Is.False);
            Assert.That(fixture.ViewModel.Commands.CanSaveAs, Is.True);
            Assert.That(fixture.ViewModel.WindowTitle, Does.Contain("(unsaved)"));
        });
    }

    [AvaloniaTest]
    public void SaveAs_OnNewCatalog_WritesAndClearsDirty()
    {
        var fixture = new MainViewModelFixture();
        fixture.Dialogs.CreateResult = NewCatalogRequest();
        fixture.ViewModel.Commands.NewCatalogCommand.Execute(null);
        fixture.PumpUntil(() => fixture.ViewModel.Document.HasCatalog);
        fixture.Dialogs.SavePath = "memory/new.json";

        fixture.ViewModel.Commands.SaveCatalogAsCommand.Execute(null);
        fixture.PumpUntil(() => !fixture.ViewModel.Document.IsDirty && !fixture.ViewModel.Activity.IsBusy);

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Store.SavedPaths, Is.EqualTo(new[] { "memory/new.json" }));
            Assert.That(fixture.ViewModel.WindowTitle, Is.EqualTo($"Localizer {AppVersion.Current} - memory/new.json"));
        });
    }

    [AvaloniaTest]
    public void SaveAs_CancelledPicker_KeepsTheCatalogDirty()
    {
        var fixture = new MainViewModelFixture();
        fixture.Dialogs.CreateResult = NewCatalogRequest();
        fixture.ViewModel.Commands.NewCatalogCommand.Execute(null);
        fixture.PumpUntil(() => fixture.ViewModel.Document.HasCatalog);
        fixture.Dialogs.SavePath = null;

        fixture.ViewModel.Commands.SaveCatalogAsCommand.Execute(null);
        fixture.Pump();

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Dialogs.SavePickCount, Is.EqualTo(1));
            Assert.That(fixture.Store.SavedPaths, Is.Empty);
            Assert.That(fixture.ViewModel.Document.IsDirty, Is.True);
        });
    }

    private static CreateCatalogRequest NewCatalogRequest() =>
        new()
        {
            CatalogId = "fresh",
            SourceLocale = "en",
            RequiredLocales = ["es"]
        };
}
