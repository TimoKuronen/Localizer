using CommunityToolkit.Mvvm.Input;
using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;

namespace Localizer.Desktop.ViewModels;

public partial class MainViewModel
{
    private string _findTerm = string.Empty;
    private bool _findWholeWord = true;

    /// <summary>
    /// Raised when the view should show the highlighted translation and put keyboard focus in it.
    /// </summary>
    public event EventHandler? TranslationOpenRequested;

    // Guards CanRunCatalogCommands because keyboard shortcuts bypass the menu item's enabled state.
    [RelayCommand]
    private async Task FindInSourceAsync()
    {
        if (_session.Catalog is not { } catalog
            || !CanRunCatalogCommands
            || !await CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var search = new FindInSourceViewModel(
            catalog.RequiredLocales.Select(locale => locale.Value).Order(StringComparer.Ordinal).ToList(),
            (term, wholeWord) => _findSourceMatches.Execute(catalog, term, wholeWord),
            _findTerm,
            _findWholeWord);
        await _dialogs.ShowFindInSourceAsync(search).ConfigureAwait(true);
        _findTerm = search.Term;
        _findWholeWord = search.WholeWord;

        if (search.MarkRequested)
        {
            await MarkMatchesStaleAsync(catalog, search).ConfigureAwait(true);
        }
        else if (search.OpenRequest is { } match)
        {
            var row = Entries.FirstOrDefault(entry => entry.Key == match.Key);
            SetSelectedEntryWithoutLoad(row);
            LoadSelectedEntry(row);
            SelectReviewTarget(match.Locale);
            TranslationOpenRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private async Task MarkMatchesStaleAsync(Catalog catalog, FindInSourceViewModel search)
    {
        var outcome = _markForRedraft.Execute(catalog, new MarkForRedraftRequest
        {
            Targets = search.SelectedTargets,
            GlossaryLine = search.GlossaryLine
        });

        IsDirty = outcome.MarkedCount > 0 || outcome.GlossaryChanged || IsDirty;
        RefreshFromCatalog(selectKey: SelectedEntry?.Key);
        RunValidation();

        var glossary = outcome.GlossaryChanged ? " Added the glossary line." : string.Empty;
        StatusText = $"Marked {outcome.MarkedCount} translations Stale.{glossary} Press F6 to review them.";
        ReviewFocusRequested?.Invoke(this, EventArgs.Empty);

        if (outcome.FailureMessages.Count > 0)
        {
            await _dialogs.ShowReportAsync(
                "Translations left unchanged",
                string.Join(Environment.NewLine, outcome.FailureMessages)).ConfigureAwait(true);
        }
    }
}
