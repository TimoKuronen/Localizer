using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;

namespace Localizer.Desktop.ViewModels;

/// <summary>
/// The entry rows of the open catalog and the selected one.
/// </summary>
public partial class EntryListViewModel : ViewModelBase
{
    private bool _selectingSilently;

    /// <summary>
    /// Raised when the selection changes other than through <see cref="SelectSilently"/>.
    /// </summary>
    public event EventHandler? SelectionChanged;

    public ObservableCollection<EntryRowViewModel> Entries { get; } = [];

    [ObservableProperty]
    public partial EntryRowViewModel? SelectedEntry { get; set; }

    public EntryRowViewModel? Find(string? key) => Entries.FirstOrDefault(entry => entry.Key == key);

    public void SelectSilently(EntryRowViewModel? target)
    {
        _selectingSilently = true;
        SelectedEntry = target;
        _selectingSilently = false;
    }

    // Mutates existing row view models instead of clearing the collection, so the grid keeps scroll and selection.
    public void Sync(Catalog catalog)
    {
        var ordered = catalog.Entries.Values
            .OrderBy(entry => entry.Key.Value, StringComparer.Ordinal)
            .ToList();

        var desiredKeys = new HashSet<string>(
            ordered.Select(entry => entry.Key.Value),
            StringComparer.Ordinal);

        for (var index = Entries.Count - 1; index >= 0; index--)
        {
            if (!desiredKeys.Contains(Entries[index].Key))
            {
                Entries.RemoveAt(index);
            }
        }

        var rowsByKey = Entries.ToDictionary(row => row.Key, StringComparer.Ordinal);
        var repeatCounts = RepeatedSources.CountByEntry(catalog);

        for (var index = 0; index < ordered.Count; index++)
        {
            var entry = ordered[index];
            var key = entry.Key.Value;
            var localeStatuses = FormatLocaleStatuses(catalog, entry);
            var sameSource = repeatCounts[entry.Key] > 1 ? $"x{repeatCounts[entry.Key]}" : string.Empty;

            if (rowsByKey.TryGetValue(key, out var existing))
            {
                existing.SourceText = entry.SourceText;
                existing.LocaleStatuses = localeStatuses;
                existing.SameSource = sameSource;

                // Searching the list is linear, so only a row out of place is looked up.
                if (!ReferenceEquals(Entries[index], existing))
                {
                    Entries.Move(Entries.IndexOf(existing), index);
                }
            }
            else
            {
                var row = new EntryRowViewModel(key, entry.SourceText, localeStatuses) { SameSource = sameSource };
                Entries.Insert(index, row);
                rowsByKey[key] = row;
            }
        }
    }

    partial void OnSelectedEntryChanged(EntryRowViewModel? value)
    {
        if (!_selectingSilently)
        {
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private static string FormatLocaleStatuses(Catalog catalog, CatalogEntry entry)
    {
        var statuses = catalog.RequiredLocales
            .OrderBy(locale => locale.Value, StringComparer.Ordinal)
            .Select(locale => $"{locale.Value}:{catalog.GetEffectiveStatus(entry, locale)}");

        return string.Join(" | ", statuses);
    }
}
