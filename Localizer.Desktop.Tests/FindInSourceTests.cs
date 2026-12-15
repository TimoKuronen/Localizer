using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Localizer.Core.Catalogs;
using Localizer.Desktop.Tests.Fakes;
using Localizer.Desktop.ViewModels;
using Localizer.Desktop.Views;

namespace Localizer.Desktop.Tests;

public sealed class FindInSourceTests
{
    [AvaloniaTest]
    public void FindKey_MarksTheTickedMatchesStale()
    {
        using var window = ReviewWindowHarness.Open(CreateCatalog());
        window.Dialogs.FindAction = search =>
        {
            search.Term = "save";
            search.Rows.Single(row => row.Match.Key == "b" && row.Match.Locale == "es").IsSelected = false;
            search.MarkCommand.Execute(null);
        };

        window.Press(PhysicalKey.F, RawInputModifiers.Control);

        Assert.That(
            window.ViewModel.Document.EntryList.Entries.Select(entry => entry.LocaleStatuses),
            Is.EqualTo(new[] { "es:Stale | fr:Missing", "es:Draft | fr:Missing", "es:Draft | fr:Missing" }));
        Assert.That(window.ViewModel.Document.IsDirty, Is.True);
    }

    [AvaloniaTest]
    public void GoTo_SelectsTheEntryAndFocusesItsTranslation()
    {
        using var window = ReviewWindowHarness.Open(CreateCatalog());
        window.Dialogs.FindAction = search =>
        {
            search.Term = "save";
            search.OpenCommand.Execute(search.Rows.Single(row => row.Match.Key == "b" && row.Match.Locale == "fr"));
        };

        window.Press(PhysicalKey.F, RawInputModifiers.Control);

        Assert.That(window.SelectedKey, Is.EqualTo("b"));
        Assert.That(window.FocusedElement, Is.SameAs(window.TranslationTextBox("fr")));
        Assert.That(window.ViewModel.Document.IsDirty, Is.False);
    }

    [AvaloniaTest]
    public void Search_CountsMatchesAndFiltersByLocale()
    {
        using var window = ReviewWindowHarness.Open(CreateCatalog());
        window.Press(PhysicalKey.F, RawInputModifiers.Control);
        var search = window.Dialogs.Searches.Single();

        search.Term = "save";

        Assert.That(search.CountText, Is.EqualTo("Matching entries: 2 | Translations: 2"));
        Assert.That(search.MarkText, Is.EqualTo("Mark 2 Stale"));

        search.SelectedLocale = "fr";

        Assert.That(search.Rows, Has.Count.EqualTo(2));
        Assert.That(search.MarkCommand.CanExecute(null), Is.False);
    }

    [AvaloniaTest]
    public void SelectNoneAndAll_ReportTheSelectionOnce()
    {
        using var window = ReviewWindowHarness.Open(CreateCatalog());
        window.Press(PhysicalKey.F, RawInputModifiers.Control);
        var search = window.Dialogs.Searches.Single();
        search.Term = "save";
        var reports = new List<string>();
        search.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(FindInSourceViewModel.MarkText))
            {
                reports.Add(search.MarkText);
            }
        };

        search.SelectNoneCommand.Execute(null);
        search.SelectAllCommand.Execute(null);

        Assert.That(reports, Is.EqualTo(new[] { "Mark 0 Stale", "Mark 2 Stale" }));
    }

    [AvaloniaTest]
    public void SearchWindow_ListsRowsAndItsGoToButtonOpensTheRow()
    {
        using var window = ReviewWindowHarness.Open(CreateCatalog());
        window.Press(PhysicalKey.F, RawInputModifiers.Control);
        var search = window.Dialogs.Searches.Single();
        search.Term = "save";
        var dialog = new FindInSourceWindow { DataContext = search };
        dialog.Show();
        Dispatcher.UIThread.RunJobs();
        dialog.UpdateLayout();

        var goTo = dialog.GetVisualDescendants()
            .OfType<Button>()
            .First(button => button.Content as string == "Go to");
        goTo.Command!.Execute(goTo.CommandParameter);

        Assert.That(search.OpenRequest?.Key, Is.EqualTo("a"));
    }

    private static Catalog CreateCatalog()
    {
        var catalog = CatalogBuilder.Create(["es", "fr"]);
        CatalogBuilder.AddEntry(catalog, "a", "Save");
        CatalogBuilder.AddEntry(catalog, "b", "Save game");
        CatalogBuilder.AddEntry(catalog, "c", "Quit");
        foreach (var key in new[] { "a", "b", "c" })
        {
            CatalogBuilder.AddDraft(catalog, key, "es", $"Texto {key}");
        }

        return catalog;
    }
}
