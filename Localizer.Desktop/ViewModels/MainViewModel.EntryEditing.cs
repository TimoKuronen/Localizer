using CommunityToolkit.Mvvm.Input;
using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Core.Identity;

namespace Localizer.Desktop.ViewModels;

public partial class MainViewModel
{
    private void OnEntrySelectionChanged(object? sender, EventArgs e) =>
        _ = HandleEntrySelectionChangedAsync();

    private async Task HandleEntrySelectionChangedAsync()
    {
        try
        {
            await ChangeSelectedEntryAsync(EntryList.SelectedEntry).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            await _messages.ShowMessageAsync("Selection failed", ex.Message).ConfigureAwait(true);
        }
    }

    private async Task ChangeSelectedEntryAsync(EntryRowViewModel? value)
    {
        var previousKey = Editor.Key;
        if (!await CommitPendingEditsAsync().ConfigureAwait(true))
        {
            // Revert selection so the user can fix validation errors before leaving the row.
            EntryList.SelectSilently(EntryList.Find(previousKey));
            return;
        }

        LoadSelectedEntry(value);
    }

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private async Task AddEntryAsync()
    {
        var request = await _prompts.PromptAddEntryAsync().ConfigureAwait(true);
        if (request is null)
        {
            return;
        }

        if (!await CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var result = _addEntry.Execute(_session.Catalog!, request);
        if (!result.Succeeded)
        {
            await _messages.ShowMessageAsync("Add entry failed", UseCaseErrorText.Format(result)).ConfigureAwait(true);
            return;
        }

        IsDirty = true;
        RefreshFromCatalog(selectKey: request.Key);
        RunValidation();
        StatusText = $"Added entry '{request.Key}'.";
    }

    [RelayCommand(CanExecute = nameof(CanEditSelectedEntry))]
    private async Task RemoveEntryAsync()
    {
        var catalog = _session.Catalog!;
        var key = EntryList.SelectedEntry!.Key;
        if (HasTranslations(catalog, key)
            && !await _prompts.ConfirmAsync(
                "Remove entry",
                $"Entry '{key}' has translations. Removing it deletes them too. Continue?").ConfigureAwait(true))
        {
            return;
        }

        var result = _removeEntry.Execute(catalog, key);
        if (!result.Succeeded)
        {
            await _messages.ShowMessageAsync("Remove entry failed", UseCaseErrorText.Format(result)).ConfigureAwait(true);
            return;
        }

        IsDirty = true;
        RefreshFromCatalog(selectKey: null);
        RunValidation();
        StatusText = $"Removed entry '{key}'.";
    }

    private static bool HasTranslations(Catalog catalog, string key) =>
        catalog.Entries.TryGetValue(EntryKey.Create(key), out var entry) && entry.Translations.Count > 0;

    private bool HasPendingEditorChanges() =>
        _session.Catalog is { } catalog && Editor.HasPendingChanges(catalog);

    // Catalog-wide actions call this first so they act on the text shown in the editor.
    private async Task<bool> CommitPendingEditsAsync()
    {
        if (_session.Catalog is not { } catalog || !Editor.CanEditEntry || !HasPendingEditorChanges())
        {
            return true;
        }

        var key = Editor.Key;
        if (!await Editor.TryApplyAsync(catalog).ConfigureAwait(true))
        {
            return false;
        }

        IsDirty = true;
        RefreshEditorInPlace();
        StatusText = $"Applied edits to '{key}'.";
        return true;
    }

    private void RefreshEditorInPlace()
    {
        RefreshFromCatalog(selectKey: EntryList.SelectedEntry?.Key, reloadEditor: false);
        if (_session.Catalog is { } catalog)
        {
            Editor.RefreshRows(catalog);
        }

        RunValidation();
    }

    private void LoadSelectedEntry(EntryRowViewModel? row)
    {
        if (_session.Catalog is not { } catalog
            || row is null
            || !catalog.Entries.TryGetValue(EntryKey.Create(row.Key), out var entry))
        {
            ClearEditor();
            return;
        }

        Editor.Load(catalog, entry);
        SelectReviewTarget(
            Editor.Translations.FirstOrDefault(translation => translation.IsDraft || translation.IsStale)?.Locale);
        OnEditorContentChanged();
    }

    private void ClearEditor()
    {
        Editor.Clear();
        SelectReviewTarget(null);
        OnEditorContentChanged();
    }
}
