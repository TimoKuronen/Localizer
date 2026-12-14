using CommunityToolkit.Mvvm.Input;
using Localizer.Application.UseCases;

namespace Localizer.Desktop.ViewModels;

public partial class ExchangeViewModel
{
    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private async Task RemoveEntriesNotInSourceAsync(CancellationToken cancellationToken)
    {
        if (!await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var catalog = _document.Session.Catalog!;

        var path = await PickComparisonPathAsync(cancellationToken).ConfigureAwait(true);
        if (path is null)
        {
            return;
        }

        IReadOnlyList<SourceMissingEntry>? missing = null;
        await Activity.RunAsync(async token =>
        {
            var result = await _document.Session.FindEntriesNotInSourceAsync(path, token).ConfigureAwait(true);
            if (!result.Succeeded)
            {
                await _messages
                    .ShowMessageAsync("Compare failed", $"{result.ErrorCode}: {result.ErrorMessage}")
                    .ConfigureAwait(true);
                return;
            }

            missing = result.Value;
        }, cancellationToken).ConfigureAwait(true);

        if (missing is null)
        {
            return;
        }

        if (missing.Count == 0)
        {
            Activity.StatusText = $"Every catalog entry is listed in {path}.";
            return;
        }

        var selected = await _prompts.PromptChecklistAsync(CreateRemovalChecklist(path, missing)).ConfigureAwait(true);
        if (selected is null || selected.Count == 0)
        {
            Activity.StatusText = "No entries removed.";
            return;
        }

        var removedCount = 0;
        foreach (var key in selected)
        {
            var removed = _removeEntry.Execute(catalog, key);
            if (!removed.Succeeded)
            {
                await _messages.ShowMessageAsync("Remove entry failed", UseCaseErrorText.Format(removed)).ConfigureAwait(true);
                break;
            }

            _document.IsDirty = true;
            removedCount++;
        }

        _document.Refresh(selectKey: _document.EntryList.SelectedEntry?.Key);
        _document.Validate();
        Activity.StatusText = $"Removed {removedCount} entries not listed in the source. Save to keep the change.";
    }

    // The bound project file is the source when a folder is set; its absence is an error, not a prompt.
    private async Task<string?> PickComparisonPathAsync(CancellationToken cancellationToken)
    {
        if (_document.Session.ProjectFolderBinding is not { IsConfigured: true } binding)
        {
            return await _pickers.PickComparisonSourcePathAsync(cancellationToken).ConfigureAwait(true);
        }

        if (File.Exists(binding.ImportFilePath))
        {
            return binding.ImportFilePath;
        }

        await _messages.ShowMessageAsync(
            "Compare failed",
            $"{UseCaseErrorCodes.ProjectFileNotFound}: Expected import file was not found at '{binding.ImportFilePath}'.")
            .ConfigureAwait(true);
        return null;
    }

    private static ChecklistViewModel CreateRemovalChecklist(string path, IReadOnlyList<SourceMissingEntry> missing)
    {
        var approved = missing.Count(entry => entry.HasApprovedText);
        var items = missing.Select(entry =>
        {
            var statuses = string.Join(" | ", entry.LocaleStatuses.Select(item => $"{item.Locale}:{item.Status}"));
            var marker = entry.HasApprovedText ? "Has approved text. " : string.Empty;
            return new ChecklistItemViewModel(
                entry.Key,
                $"{marker}{statuses}{Environment.NewLine}{entry.SourceText}",
                isSelected: true);
        }).ToList();

        return new ChecklistViewModel(
            "Remove entries not in source",
            $"{missing.Count} entries are not listed in {path}; {approved} of them have approved text. "
            + "Removing an entry also removes its translations. Untick any entry to keep it.",
            "Remove",
            "Cancel",
            confirmIsDefault: false,
            items);
    }
}
