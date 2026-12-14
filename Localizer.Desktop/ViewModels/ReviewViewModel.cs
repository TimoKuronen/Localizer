using CommunityToolkit.Mvvm.Input;
using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Desktop.Services;

namespace Localizer.Desktop.ViewModels;

/// <summary>
/// Walking the review queue, approving and marking translations for redraft.
/// </summary>
public partial class ReviewViewModel : ViewModelBase
{
    private readonly CatalogDocumentViewModel _document;
    private readonly IPrompts _prompts;
    private readonly IMessageWindows _messages;
    private readonly ApproveTranslationUseCase _approveTranslation;
    private readonly ApproveStaleTranslationUseCase _approveStaleTranslation;
    private readonly InvalidateTranslationUseCase _invalidateTranslation;
    private readonly FindAdjacentReviewItemUseCase _findAdjacentReviewItem;
    private readonly FindMatchingTranslationsUseCase _findMatchingTranslations;
    private readonly ApproveMatchingTranslationsUseCase _approveMatchingTranslations;

    private ActivityViewModel Activity => _document.Activity;

    public ReviewViewModel(
        CatalogDocumentViewModel document,
        IPrompts prompts,
        IMessageWindows messages,
        ApproveTranslationUseCase approveTranslation,
        ApproveStaleTranslationUseCase approveStaleTranslation,
        InvalidateTranslationUseCase invalidateTranslation,
        FindAdjacentReviewItemUseCase findAdjacentReviewItem,
        FindMatchingTranslationsUseCase findMatchingTranslations,
        ApproveMatchingTranslationsUseCase approveMatchingTranslations)
    {
        _document = document;
        _prompts = prompts;
        _messages = messages;
        _approveTranslation = approveTranslation;
        _approveStaleTranslation = approveStaleTranslation;
        _invalidateTranslation = invalidateTranslation;
        _findAdjacentReviewItem = findAdjacentReviewItem;
        _findMatchingTranslations = findMatchingTranslations;
        _approveMatchingTranslations = approveMatchingTranslations;
        document.Editor.ApproveRowAsync = ApproveTranslationRowAsync;
        document.Editor.InvalidateRowAsync = InvalidateTranslationRowAsync;
        document.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CatalogDocumentViewModel.CanRunCatalogCommands))
            {
                NextReviewItemCommand.NotifyCanExecuteChanged();
                PreviousReviewItemCommand.NotifyCanExecuteChanged();
                ApproveReviewTargetCommand.NotifyCanExecuteChanged();
                EditTranslationCommand.NotifyCanExecuteChanged();
            }
        };
    }

    /// <summary>
    /// Raised when the view should move keyboard focus into a translation text box.
    /// </summary>
    public event EventHandler? TranslationEditRequested;

    private bool CanRunCatalogCommands => _document.CanRunCatalogCommands;

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private Task NextReviewItemAsync() => MoveToReviewItemAsync(_findAdjacentReviewItem.FindNext);

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private Task PreviousReviewItemAsync() => MoveToReviewItemAsync(_findAdjacentReviewItem.FindPrevious);

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private async Task ApproveReviewTargetAsync()
    {
        var target = _document.Editor.Translations.FirstOrDefault(translation => translation.IsReviewTarget);
        if (target is null)
        {
            Activity.StatusText = "Nothing highlighted to approve. Press F6 for the next item to review.";
            return;
        }

        if (!target.CanApprove)
        {
            Activity.StatusText = target.ApproveHint;
            return;
        }

        await ApproveTranslationRowAsync(target).ConfigureAwait(true);
    }

    private async Task MoveToReviewItemAsync(Func<Catalog, string?, string?, WorkQueueItem?> findItem)
    {
        if (!await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var catalog = _document.Session.Catalog!;

        var currentKey = string.IsNullOrWhiteSpace(_document.Editor.Key) ? null : _document.Editor.Key;
        _document.StaleConfirmation = null;
        var item = findItem(catalog, currentKey, _document.ReviewLocale);
        if (item is null)
        {
            Activity.StatusText = "Nothing left to review.";
            return;
        }

        var key = item.Key.Value;
        if (key != _document.Editor.Key)
        {
            _document.SelectWithoutCommit(_document.EntryList.Find(key));
        }

        _document.SelectReviewTarget(item.Locale.Value);
        Activity.StatusText = $"Reviewing '{key}' ({item.Locale.Value}, {item.Status}).";
        _document.RequestReviewFocus();
    }

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private void EditTranslation() => TranslationEditRequested?.Invoke(this, EventArgs.Empty);

    private async Task ApproveTranslationRowAsync(TranslationEditViewModel row)
    {
        await TryApproveTranslationRowAsync(row).ConfigureAwait(true);
        _document.RequestReviewFocus();
    }

    private async Task TryApproveTranslationRowAsync(TranslationEditViewModel row)
    {
        if (_document.Session.Catalog is null || string.IsNullOrWhiteSpace(_document.Editor.Key))
        {
            return;
        }

        var key = _document.Editor.Key;

        if (string.IsNullOrEmpty(row.Text))
        {
            await _messages.ShowMessageAsync(
                "Approve failed",
                "Translation text is empty. Enter text before approving.").ConfigureAwait(true);
            return;
        }

        if (!await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        // Checked after the commit, which turns edited text into a Draft and edited source into Stale.
        var keepsStaleText = row.IsStale;
        if (keepsStaleText && !ReferenceEquals(_document.StaleConfirmation, row))
        {
            _document.SelectReviewTarget(row.Locale);
            _document.StaleConfirmation = row;
            Activity.StatusText =
                $"Source of '{key}' changed since the {row.Locale} text was written. Press F8 or Approve again to keep it.";
            return;
        }

        _document.StaleConfirmation = null;
        var approveResult = keepsStaleText
            ? _approveStaleTranslation.Execute(_document.Session.Catalog, new ApproveStaleTranslationRequest
            {
                Key = key,
                Locale = row.Locale
            })
            : _approveTranslation.Execute(_document.Session.Catalog, new ApproveTranslationRequest
            {
                Key = key,
                Locale = row.Locale
            });

        if (!approveResult.Succeeded)
        {
            await _messages.ShowMessageAsync("Approve failed", UseCaseErrorText.Format(approveResult)).ConfigureAwait(true);
            _document.Validate();
            return;
        }

        _document.IsDirty = true;
        _document.RefreshInPlace();
        _document.SelectReviewTarget(row.Locale);
        Activity.StatusText = $"Approved '{key}' for {row.Locale}.";
        await OfferMatchingApprovalsAsync(_document.Session.Catalog, key, row.Locale).ConfigureAwait(true);
    }

    private async Task InvalidateTranslationRowAsync(TranslationEditViewModel row)
    {
        await TryInvalidateTranslationRowAsync(row).ConfigureAwait(true);
        _document.RequestReviewFocus();
    }

    private async Task TryInvalidateTranslationRowAsync(TranslationEditViewModel row)
    {
        if (_document.Session.Catalog is null
            || string.IsNullOrWhiteSpace(_document.Editor.Key)
            || !await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var key = _document.Editor.Key;
        var result = _invalidateTranslation.Execute(_document.Session.Catalog, new InvalidateTranslationRequest
        {
            Key = key,
            Locale = row.Locale
        });

        if (!result.Succeeded)
        {
            await _messages.ShowMessageAsync("Invalidate failed", UseCaseErrorText.Format(result)).ConfigureAwait(true);
            return;
        }

        _document.IsDirty = true;
        _document.RefreshInPlace();
        _document.SelectReviewTarget(row.Locale);
        Activity.StatusText = $"Marked '{key}' ({row.Locale}) as Stale for re-draft.";
    }
}
