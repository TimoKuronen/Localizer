using Avalonia.Headless.NUnit;
using Localizer.Desktop.Tests.Fakes;

namespace Localizer.Desktop.Tests;

public sealed class MainViewModelCommandStateTests
{
    [AvaloniaTest]
    public void WithoutACatalog_CatalogCommandsAreUnavailable()
    {
        var viewModel = new MainViewModelFixture().ViewModel;

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.AddEntryCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.NextReviewItemCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.RemoveEntryCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.ImportFromProjectCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.ChooseDraftModelCommand.CanExecute(null), Is.True);
            Assert.That(viewModel.NewCatalogCommand.CanExecute(null), Is.True);
        });
    }

    [AvaloniaTest]
    public void WhileBusy_CommandsThatChangeTheCatalogAreUnavailable()
    {
        var viewModel = MainViewModelFixture.Open(CatalogBuilder.WithEntries(["es"], "a")).ViewModel;
        Assert.That(viewModel.RemoveEntryCommand.CanExecute(null), Is.True);

        viewModel.IsBusy = true;

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.AddEntryCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.RemoveEntryCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.DraftMissingAndStaleCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.ChooseDraftModelCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.OpenCatalogCommand.CanExecute(null), Is.True);
        });
    }
}
