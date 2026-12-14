using CommunityToolkit.Mvvm.Input;
using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Desktop.Services;

namespace Localizer.Desktop.ViewModels;

/// <summary>
/// Finding a word in the source text and marking its translations Stale.
/// </summary>
public partial class SearchViewModel : ViewModelBase
{
    private readonly CatalogDocumentViewModel _document;
    private readonly IPrompts _prompts;
    private readonly IMessageWindows _messages;
    private readonly FindSourceMatchesUseCase _findSourceMatches;
    private readonly MarkForRedraftUseCase _markForRedraft;
    private string _findTerm = string.Empty;
    private bool _findWholeWord = true;

    private ActivityViewModel Activity => _document.Activity;

    public SearchViewModel(
        CatalogDocumentViewModel document,
        IPrompts prompts,
        IMessageWindows messages,
        FindSourceMatchesUseCase findSourceMatches,
        MarkForRedraftUseCase markForRedraft)
    {
        _document = document;
        _prompts = prompts;
        _messages = messages;
        _findSourceMatches = findSourceMatches;
        _markForRedraft = markForRedraft;
        document.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CatalogDocumentViewModel.CanRunCatalogCommands))
            {
                FindInSourceCommand.NotifyCanExecuteChanged();
            }
        };
    }

    /// <summary>
    /// Raised when the view should show the highlighted translation and put keyboard focus in it.
    /// </summary>
    public event EventHandler? TranslationOpenRequested;

    private bool CanRunCatalogCommands => _document.CanRunCatalogCommands;

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private async Task FindInSourceAsync()
    {
        if (!await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var catalog = _document.Session.Catalog!;

        var search = new FindInSourceViewModel(
            catalog.RequiredLocales.Select(locale => locale.Value).Order(StringComparer.Ordinal).ToList(),
            (term, wholeWord) => _findSourceMatches.Execute(catalog, term, wholeWord),
            _findTerm,
            _findWholeWord);
        await _prompts.ShowFindInSourceAsync(search).ConfigureAwait(true);
        _findTerm = search.Term;
        _findWholeWord = search.WholeWord;

        if (search.MarkRequested)
        {
            await MarkMatchesStaleAsync(catalog, search).ConfigureAwait(true);
        }
        else if (search.OpenRequest is { } match)
        {
            _document.SelectWithoutCommit(_document.EntryList.Find(match.Key));
            _document.SelectReviewTarget(match.Locale);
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

        _document.IsDirty = outcome.MarkedCount > 0 || outcome.GlossaryChanged || _document.IsDirty;
        _document.Refresh(selectKey: _document.EntryList.SelectedEntry?.Key);
        _document.Validate();

        var glossary = outcome.GlossaryChanged ? " Added the glossary line." : string.Empty;
        Activity.StatusText = $"Marked {outcome.MarkedCount} translations Stale.{glossary} Press F6 to review them.";
        _document.RequestReviewFocus();

        if (outcome.FailureMessages.Count > 0)
        {
            await _messages.ShowReportAsync(
                "Translations left unchanged",
                string.Join(Environment.NewLine, outcome.FailureMessages)).ConfigureAwait(true);
        }
    }
}
