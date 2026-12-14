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
            Assert.That(viewModel.Commands.AddEntryCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.Review.NextReviewItemCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.Commands.RemoveEntryCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.Exchange.ImportFromProjectCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.Drafting.ChooseDraftModelCommand.CanExecute(null), Is.True);
            Assert.That(viewModel.Commands.NewCatalogCommand.CanExecute(null), Is.True);
        });
    }

    [AvaloniaTest]
    public void WhileBusy_CommandsThatChangeTheCatalogAreUnavailable()
    {
        var viewModel = MainViewModelFixture.Open(CatalogBuilder.WithEntries(["es"], "a")).ViewModel;
        Assert.That(viewModel.Commands.RemoveEntryCommand.CanExecute(null), Is.True);

        viewModel.Activity.IsBusy = true;

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.Commands.AddEntryCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.Commands.RemoveEntryCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.Drafting.DraftMissingAndStaleCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.Drafting.ChooseDraftModelCommand.CanExecute(null), Is.False);
            Assert.That(viewModel.Commands.OpenCatalogCommand.CanExecute(null), Is.True);
        });
    }
}
