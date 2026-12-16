using Localizer.Core.Identity;
using Localizer.Desktop.Tests.Fakes;
using Localizer.Desktop.ViewModels;

namespace Localizer.Desktop.Tests;

public sealed class EntryListViewModelTests
{
    [Test]
    public void Sync_ListsEntriesInKeyOrderWithTheirLocaleStatuses()
    {
        var catalog = CatalogBuilder.WithEntries(["fr", "es"], "b", "a");
        CatalogBuilder.AddDraft(catalog, "a", "es", "Hola");
        var list = new EntryListViewModel();

        list.Sync(catalog);

        Assert.That(list.Entries.Select(row => row.Key), Is.EqualTo(new[] { "a", "b" }));
        Assert.That(list.Entries[0].LocaleStatuses, Is.EqualTo("es:Draft | fr:Missing"));
        Assert.That(list.Entries[1].LocaleStatuses, Is.EqualTo("es:Missing | fr:Missing"));
    }

    [Test]
    public void Sync_KeepsExistingRowsAndInsertsNewOnesInOrder()
    {
        var catalog = CatalogBuilder.WithEntries(["es"], "a", "c");
        var list = new EntryListViewModel();
        list.Sync(catalog);
        var first = list.Entries[0];
        var last = list.Entries[1];

        CatalogBuilder.AddEntry(catalog, "b", "Source b");
        catalog.ReplaceEntry(catalog.GetEntry(EntryKey.Create("c")) with { SourceText = "Changed" });
        list.Sync(catalog);

        Assert.That(list.Entries.Select(row => row.Key), Is.EqualTo(new[] { "a", "b", "c" }));
        Assert.That(list.Entries[0], Is.SameAs(first));
        Assert.That(list.Entries[2], Is.SameAs(last));
        Assert.That(last.SourceText, Is.EqualTo("Changed"));
    }

    [Test]
    public void Sync_RemovesTheRowsOfRemovedEntries()
    {
        var catalog = CatalogBuilder.WithEntries(["es"], "a", "b", "c");
        var list = new EntryListViewModel();
        list.Sync(catalog);

        catalog.RemoveEntry(EntryKey.Create("b"));
        list.Sync(catalog);

        Assert.That(list.Entries.Select(row => row.Key), Is.EqualTo(new[] { "a", "c" }));
    }

    [Test]
    public void Sync_CountsEntriesThatShareASource()
    {
        var catalog = CatalogBuilder.Create(["es"]);
        CatalogBuilder.AddEntry(catalog, "a", "Start");
        CatalogBuilder.AddEntry(catalog, "b", "Start");
        CatalogBuilder.AddEntry(catalog, "c", "Quit");
        var list = new EntryListViewModel();

        list.Sync(catalog);

        Assert.That(list.Entries.Select(row => row.SameSource), Is.EqualTo(new[] { "x2", "x2", string.Empty }));
    }

    [Test]
    public void SelectSilently_DoesNotRaiseSelectionChanged()
    {
        var catalog = CatalogBuilder.WithEntries(["es"], "a", "b");
        var list = new EntryListViewModel();
        list.Sync(catalog);
        var raised = 0;
        list.SelectionChanged += (_, _) => raised++;

        list.SelectSilently(list.Entries[0]);
        list.SelectedEntry = list.Entries[1];

        Assert.That(raised, Is.EqualTo(1));
    }
}
