using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Localizer.Application.UseCases;

namespace Localizer.Desktop.ViewModels;

/// <summary>
/// A live source text search whose ticked matches can be marked Stale, or one match opened.
/// </summary>
public partial class FindInSourceViewModel : ViewModelBase
{
    public const string AllLocales = "All locales";

    private readonly Func<string, bool, IReadOnlyList<SourceMatch>> _search;
    private bool _selectingAll;

    public FindInSourceViewModel(
        IReadOnlyList<string> locales,
        Func<string, bool, IReadOnlyList<SourceMatch>> search,
        string term = "",
        bool wholeWord = true)
    {
        _search = search ?? throw new ArgumentNullException(nameof(search));
        LocaleOptions = [AllLocales, .. locales];
        SelectedLocale = AllLocales;
        WholeWord = wholeWord;
        Term = term;
        Refresh();
    }

    /// <summary>
    /// Raised when the user picks an action that ends the search.
    /// </summary>
    public event EventHandler? CloseRequested;

    public IReadOnlyList<string> LocaleOptions { get; }

    public ObservableCollection<FindMatchRowViewModel> Rows { get; } = [];

    [ObservableProperty]
    public partial string Term { get; set; }

    [ObservableProperty]
    public partial bool WholeWord { get; set; }

    [ObservableProperty]
    public partial string SelectedLocale { get; set; }

    [ObservableProperty]
    public partial string GlossaryLine { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CountText { get; set; } = string.Empty;

    /// <summary>
    /// The match to show in the editor, when that is the chosen action.
    /// </summary>
    public SourceMatch? OpenRequest { get; private set; }

    public bool MarkRequested { get; private set; }

    public IReadOnlyList<(string Key, string Locale)> SelectedTargets =>
        Rows.Where(row => row.IsSelected).Select(row => (row.Match.Key, row.Match.Locale)).ToList();

    public string MarkText => $"Mark {SelectedTargets.Count} Stale";

    private bool CanMark => SelectedTargets.Count > 0;

    partial void OnTermChanged(string value) => Refresh();

    partial void OnWholeWordChanged(bool value) => Refresh();

    partial void OnSelectedLocaleChanged(string value) => Refresh();

    [RelayCommand(CanExecute = nameof(CanMark))]
    private void Mark()
    {
        MarkRequested = true;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Open(FindMatchRowViewModel row)
    {
        OpenRequest = row.Match;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void SelectAll() => SetSelection(true);

    [RelayCommand]
    private void SelectNone() => SetSelection(false);

    private void SetSelection(bool selected)
    {
        // Counting the ticked rows is linear, so a bulk change reports once at the end.
        _selectingAll = true;
        foreach (var row in Rows.Where(row => row.CanSelect))
        {
            row.IsSelected = selected;
        }

        _selectingAll = false;
        RefreshMarkState();
    }

    // Properties change during construction, before every one of them has a value.
    private void Refresh()
    {
        if (Term is null || SelectedLocale is null)
        {
            return;
        }

        foreach (var row in Rows)
        {
            row.PropertyChanged -= OnRowChanged;
        }

        Rows.Clear();
        foreach (var match in _search(Term, WholeWord))
        {
            if (SelectedLocale != AllLocales && match.Locale != SelectedLocale)
            {
                continue;
            }

            var row = new FindMatchRowViewModel(match);
            row.PropertyChanged += OnRowChanged;
            Rows.Add(row);
        }

        var entries = Rows.Select(row => row.Match.Key).Distinct(StringComparer.Ordinal).Count();
        var translations = Rows.Count(row => row.Match.Translation is not null);
        CountText = string.IsNullOrWhiteSpace(Term)
            ? "Type a word to search the source text."
            : $"Matching entries: {entries} | Translations: {translations}";
        RefreshMarkState();
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_selectingAll)
        {
            RefreshMarkState();
        }
    }

    private void RefreshMarkState()
    {
        OnPropertyChanged(nameof(MarkText));
        MarkCommand.NotifyCanExecuteChanged();
    }
}
