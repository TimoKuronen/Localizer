using CommunityToolkit.Mvvm.Input;
using Localizer.Application.Drafting;
using Localizer.Application.Persistence;
using Localizer.Application.UseCases;
using Localizer.Desktop.Services;

namespace Localizer.Desktop.ViewModels;

/// <summary>
/// Requesting local model drafts and choosing the model.
/// </summary>
public partial class DraftingViewModel : ViewModelBase
{
    private readonly CatalogDocumentViewModel _document;
    private readonly IPrompts _prompts;
    private readonly IMessageWindows _messages;
    private readonly RequestTranslationDraftsUseCase _requestTranslationDrafts;
    private readonly DraftModelSettings _draftModels;

    private ActivityViewModel Activity => _document.Activity;

    public DraftingViewModel(
        CatalogDocumentViewModel document,
        IPrompts prompts,
        IMessageWindows messages,
        RequestTranslationDraftsUseCase requestTranslationDrafts,
        DraftModelSettings draftModels)
    {
        _document = document;
        _prompts = prompts;
        _messages = messages;
        _requestTranslationDrafts = requestTranslationDrafts;
        _draftModels = draftModels;
        document.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CatalogDocumentViewModel.CanRunCatalogCommands))
            {
                DraftMissingAndStaleCommand.NotifyCanExecuteChanged();
                DraftAllCommand.NotifyCanExecuteChanged();
                ChooseDraftModelCommand.NotifyCanExecuteChanged();
            }
        };
    }

    private bool CanRunCatalogCommands => _document.CanRunCatalogCommands;

    private bool CanChooseDraftModel => !Activity.IsBusy;

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private async Task DraftMissingAndStaleAsync(CancellationToken cancellationToken) =>
        await DraftAsync(
            WorkQueueFilter.Missing | WorkQueueFilter.Stale,
            "Requesting local model drafts for Missing and Stale items",
            cancellationToken).ConfigureAwait(true);

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private async Task DraftAllAsync(CancellationToken cancellationToken) =>
        await DraftAsync(
            WorkQueueFilter.AllStatuses,
            "Requesting local model drafts for all locales",
            cancellationToken).ConfigureAwait(true);

    private async Task DraftAsync(
        WorkQueueFilter filter,
        string busyStatus,
        CancellationToken cancellationToken)
    {
        if (!await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        if (!await ConfirmReplacingApprovedAsync(filter).ConfigureAwait(true))
        {
            return;
        }

        var selectedKey = _document.EntryList.SelectedEntry?.Key;
        var progress = new Progress<TranslationDraftProgress>(ReportDraftProgress);

        Activity.BeginStatus(busyStatus);
        await Activity.RunAsync(async token =>
        {
            var catalog = _document.Session.Catalog!;
            var received = await _requestTranslationDrafts
                .RequestAsync(catalog, new RequestTranslationDraftsRequest { Filter = filter }, progress, token)
                .ConfigureAwait(true);

            if (!received.Succeeded || received.Value is null)
            {
                await _messages.ShowMessageAsync("Draft failed", UseCaseErrorText.Format(received)).ConfigureAwait(true);
                Activity.StatusText = "Drafting failed.";
                return;
            }

            // The provider call can resume on a pool thread; the catalog is written here, on the UI thread.
            var result = _requestTranslationDrafts.Apply(catalog, received.Value);
            if (!result.Succeeded)
            {
                await _messages.ShowMessageAsync("Draft failed", UseCaseErrorText.Format(result)).ConfigureAwait(true);
                Activity.StatusText = "Drafting failed.";
                return;
            }

            var outcome = result.Value!;
            _document.IsDirty = outcome.AppliedCount > 0 || _document.IsDirty;
            _document.Refresh(selectKey: selectedKey);
            _document.Validate();

            Activity.StatusText = outcome.RequestedCount == 0
                ? "No matching items to draft."
                : $"Drafted {outcome.AppliedCount} of {outcome.RequestedCount} item(s).";
            if (outcome.ReusedCount > 0)
            {
                Activity.StatusText += $" {outcome.ReusedCount} copied from approved matches.";
            }

            if (outcome.RejectionMessages.Count > 0)
            {
                var detail = string.Join(Environment.NewLine, outcome.RejectionMessages.Take(12));
                if (outcome.RejectionMessages.Count > 12)
                {
                    detail += $"{Environment.NewLine}...and {outcome.RejectionMessages.Count - 12} more.";
                }

                await _messages.ShowMessageAsync(
                    "Drafting finished with rejections",
                    detail).ConfigureAwait(true);
            }
        }, cancellationToken).ConfigureAwait(true);
    }

    private async Task<bool> ConfirmReplacingApprovedAsync(WorkQueueFilter filter)
    {
        if (!filter.HasFlag(WorkQueueFilter.Approved))
        {
            return true;
        }

        var approved = _document.ApprovedCount;
        return approved == 0
            || await _prompts.ConfirmAsync(
                "Replace Approved translations",
                $"Drafting all locales replaces {approved} Approved translation(s) with new drafts. Continue?")
                .ConfigureAwait(true);
    }

    // Progress<T> posts to the UI thread, so a late report can arrive after the operation ended.
    private void ReportDraftProgress(TranslationDraftProgress value)
    {
        if (!Activity.IsBusy || value.Total <= 0)
        {
            return;
        }

        Activity.IsBusyProgressIndeterminate = false;
        Activity.BusyProgressMaximum = value.Total;
        Activity.BusyProgressValue = value.Completed;
        Activity.BeginStatus($"Drafting {value.Completed} of {value.Total}");
    }

    [RelayCommand(CanExecute = nameof(CanChooseDraftModel))]
    private async Task ChooseDraftModelAsync(CancellationToken cancellationToken)
    {
        if (_draftModels.IsFixedByEnvironment)
        {
            await _messages.ShowMessageAsync(
                "Draft model",
                $"The draft model is fixed to '{_draftModels.EnvironmentModel}' by LOCALIZER_OLLAMA_MODEL. Unset the variable to choose a model here.").ConfigureAwait(true);
            return;
        }

        IReadOnlyList<string> models;
        try
        {
            models = await _draftModels.ListModelsAsync(cancellationToken).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await _messages.ShowMessageAsync("Draft model", ex.Message).ConfigureAwait(true);
            return;
        }

        if (models.Count == 0)
        {
            await _messages.ShowMessageAsync(
                "Draft model",
                "No chat-capable models are installed on the Ollama server.").ConfigureAwait(true);
            return;
        }

        // An unreadable choice does not stop the dialog: saving a new choice replaces the file.
        string? saved = null;
        try
        {
            saved = await _draftModels.GetSavedAsync(cancellationToken).ConfigureAwait(true);
        }
        catch (SettingsStoreException exception)
        {
            await _messages.ShowMessageAsync("Draft model", exception.Message).ConfigureAwait(true);
        }

        var choice = await _prompts.PromptDraftModelAsync(models, saved).ConfigureAwait(true);
        if (choice is null)
        {
            return;
        }

        try
        {
            await _draftModels.SaveAsync(choice.ModelName, cancellationToken).ConfigureAwait(true);
        }
        catch (SettingsStoreException exception)
        {
            await _messages.ShowMessageAsync("Draft model", exception.Message).ConfigureAwait(true);
            return;
        }

        Activity.StatusText = choice.ModelName is null
            ? "Draft model: automatic."
            : $"Draft model: {choice.ModelName}.";
    }
}
