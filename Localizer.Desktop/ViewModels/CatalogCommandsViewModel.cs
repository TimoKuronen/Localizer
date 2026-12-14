using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Core.Identity;
using Localizer.Desktop.Services;

namespace Localizer.Desktop.ViewModels;

/// <summary>
/// Creating, opening, saving and editing the structure of the catalog.
/// </summary>
public partial class CatalogCommandsViewModel : ViewModelBase
{
    private readonly CatalogDocumentViewModel _document;
    private readonly ExchangeViewModel _exchange;
    private readonly IFilePickers _pickers;
    private readonly IPrompts _prompts;
    private readonly IMessageWindows _messages;
    private readonly AddCatalogEntryUseCase _addEntry;
    private readonly RemoveCatalogEntryUseCase _removeEntry;

    private ActivityViewModel Activity => _document.Activity;

    public CatalogCommandsViewModel(
        CatalogDocumentViewModel document,
        ExchangeViewModel exchange,
        IFilePickers pickers,
        IPrompts prompts,
        IMessageWindows messages,
        AddCatalogEntryUseCase addEntry,
        RemoveCatalogEntryUseCase removeEntry)
    {
        _document = document;
        _exchange = exchange;
        _pickers = pickers;
        _prompts = prompts;
        _messages = messages;
        _addEntry = addEntry;
        _removeEntry = removeEntry;
        document.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CatalogDocumentViewModel.CanRunCatalogCommands))
            {
                ConfigureCatalogCommand.NotifyCanExecuteChanged();
                AddEntryCommand.NotifyCanExecuteChanged();
                ValidateCatalogCommand.NotifyCanExecuteChanged();
                RefreshSaveCommandState();
            }
            else if (e.PropertyName == nameof(CatalogDocumentViewModel.HasUnsavedChanges))
            {
                RefreshSaveCommandState();
            }
            else if (e.PropertyName == nameof(CatalogDocumentViewModel.CanEditSelectedEntry))
            {
                RemoveEntryCommand.NotifyCanExecuteChanged();
            }
        };
    }

    [ObservableProperty]
    public partial bool CanSave { get; set; }

    [ObservableProperty]
    public partial bool CanSaveAs { get; set; }

    private bool CanRunCatalogCommands => _document.CanRunCatalogCommands;

    private bool CanEditSelectedEntry => _document.CanEditSelectedEntry;

    [RelayCommand]
    private async Task NewCatalogAsync(CancellationToken cancellationToken)
    {
        if (!await ResolveUnsavedChangesAsync("creating a new catalog", cancellationToken).ConfigureAwait(true))
        {
            return;
        }

        var request = await _prompts.PromptCreateCatalogAsync().ConfigureAwait(true);
        if (request is null)
        {
            return;
        }

        var result = _document.Session.Create(request);
        if (!result.Succeeded || result.Value is null)
        {
            await _messages.ShowMessageAsync("Create catalog failed", UseCaseErrorText.Format(result)).ConfigureAwait(true);
            return;
        }

        _document.Show(result.Value, dirty: true);
        await _exchange.LoadProjectFolderBindingAsync(result.Value.CatalogId.Value).ConfigureAwait(true);
        Activity.StatusText = "Created new catalog.";
    }

    [RelayCommand]
    private async Task OpenCatalogAsync(CancellationToken cancellationToken)
    {
        if (!await ResolveUnsavedChangesAsync("opening another catalog", cancellationToken).ConfigureAwait(true))
        {
            return;
        }

        var path = await _pickers.PickOpenCatalogPathAsync(cancellationToken).ConfigureAwait(true);
        if (path is null)
        {
            return;
        }

        await OpenCatalogFileAsync(path, cancellationToken).ConfigureAwait(true);
    }

    public async Task OpenCatalogFileAsync(string path, CancellationToken cancellationToken = default)
    {
        await Activity.RunAsync(async token =>
        {
            var result = await _document.Session.OpenAsync(path, token).ConfigureAwait(true);
            if (!result.Succeeded || result.Value is null)
            {
                await _messages.ShowMessageAsync("Open catalog failed", UseCaseErrorText.Format(result)).ConfigureAwait(true);
                return;
            }

            _document.Show(result.Value, dirty: false);
            await _exchange.LoadProjectFolderBindingAsync(result.Value.CatalogId.Value).ConfigureAwait(true);
            Activity.StatusText = $"Opened {path}";
        }, cancellationToken).ConfigureAwait(true);
    }

    // Save only when there are unsaved changes and a known path (Save As handles first path).
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveCatalogAsync(CancellationToken cancellationToken)
    {
        if (!await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        await SaveToPathAsync(_document.Session.Path!, cancellationToken).ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(CanSaveAs))]
    private async Task SaveCatalogAsAsync(CancellationToken cancellationToken)
    {
        if (!await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var path = await _pickers.PickSaveCatalogPathAsync(
            suggestedFileName: $"{_document.Session.Catalog!.CatalogId.Value}.json",
            cancellationToken).ConfigureAwait(true);
        if (path is null)
        {
            return;
        }

        await SaveToPathAsync(path, cancellationToken).ConfigureAwait(true);
    }

    /// <summary>
    /// Asks what to do with unsaved changes before the window closes; false keeps it open.
    /// </summary>
    public Task<bool> ConfirmCloseAsync(CancellationToken cancellationToken = default) =>
        ResolveUnsavedChangesAsync("closing", cancellationToken);

    // True when the caller may replace or close the open catalog: nothing unsaved, changes
    // discarded on request, or changes saved first. A running operation works on the open catalog
    // and saving would cancel it, so the action is refused while one runs, saved or not.
    private async Task<bool> ResolveUnsavedChangesAsync(string action, CancellationToken cancellationToken)
    {
        if (Activity.IsBusy)
        {
            await _messages.ShowMessageAsync(
                "Operation in progress",
                $"Wait for the current operation to finish, or cancel it, before {action}.").ConfigureAwait(true);
            return false;
        }

        if (_document.Session.Catalog is null || !_document.HasUnsavedChanges)
        {
            return true;
        }

        var name = _document.Session.Path ?? $"{_document.Session.Catalog.CatalogId.Value} (unsaved)";
        var choice = await _prompts
            .PromptUnsavedChangesAsync($"Save changes to {name} before {action}?")
            .ConfigureAwait(true);

        return choice switch
        {
            UnsavedChangesChoice.Discard => true,
            UnsavedChangesChoice.Save => await SaveBeforeLeavingAsync(cancellationToken).ConfigureAwait(true),
            _ => false
        };
    }

    private async Task<bool> SaveBeforeLeavingAsync(CancellationToken cancellationToken)
    {
        if (_document.Session.Catalog is null || !await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return false;
        }

        var path = _document.Session.Path ?? await _pickers.PickSaveCatalogPathAsync(
            suggestedFileName: $"{_document.Session.Catalog.CatalogId.Value}.json",
            cancellationToken).ConfigureAwait(true);
        if (path is null)
        {
            return false;
        }

        await SaveToPathAsync(path, cancellationToken).ConfigureAwait(true);
        return !_document.IsDirty;
    }

    private async Task SaveToPathAsync(string path, CancellationToken cancellationToken)
    {
        await Activity.RunAsync(async token =>
        {
            var result = await _document.Session.SaveAsync(path, token).ConfigureAwait(true);
            if (!result.Succeeded)
            {
                await _messages.ShowMessageAsync("Save catalog failed", UseCaseErrorText.Format(result)).ConfigureAwait(true);
                return;
            }

            _document.MarkSaved();
            Activity.StatusText = $"Saved {path}";
        }, cancellationToken).ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private async Task ConfigureCatalogAsync()
    {
        if (!await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var catalog = _document.Session.Catalog!;

        var current = new ConfigureCatalogSettingsRequest
        {
            SourceLocale = catalog.SourceLocale.Value,
            RequiredLocales = catalog.RequiredLocales.Select(locale => locale.Value).ToList(),
            DefaultSyntaxProfile = catalog.DefaultSyntaxProfile,
            ProjectContext = catalog.ProjectContext,
            Glossary = catalog.Glossary
        };

        var request = await _prompts.PromptCatalogSettingsAsync(current).ConfigureAwait(true);
        if (request is null)
        {
            return;
        }

        if (IsUnchanged(current, request))
        {
            Activity.StatusText = "Catalog settings unchanged.";
            return;
        }

        var result = _document.Session.ConfigureSettings(request);
        if (!result.Succeeded)
        {
            await _messages.ShowMessageAsync("Catalog settings failed", UseCaseErrorText.Format(result)).ConfigureAwait(true);
            return;
        }

        _document.IsDirty = true;
        _document.Refresh(selectKey: _document.EntryList.SelectedEntry?.Key);
        _document.Validate();
        Activity.StatusText = "Updated catalog settings.";
    }

    private static string? NormalizeGuidance(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool IsUnchanged(ConfigureCatalogSettingsRequest current, ConfigureCatalogSettingsRequest request) =>
        string.Equals(current.SourceLocale, request.SourceLocale, StringComparison.OrdinalIgnoreCase)
        && current.DefaultSyntaxProfile == request.DefaultSyntaxProfile
        && NormalizeGuidance(current.ProjectContext) == NormalizeGuidance(request.ProjectContext)
        && NormalizeGuidance(current.Glossary) == NormalizeGuidance(request.Glossary)
        && current.RequiredLocales.Order(StringComparer.OrdinalIgnoreCase)
            .SequenceEqual(request.RequiredLocales.Order(StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private async Task AddEntryAsync()
    {
        var request = await _prompts.PromptAddEntryAsync().ConfigureAwait(true);
        if (request is null)
        {
            return;
        }

        if (!await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var result = _addEntry.Execute(_document.Session.Catalog!, request);
        if (!result.Succeeded)
        {
            await _messages.ShowMessageAsync("Add entry failed", UseCaseErrorText.Format(result)).ConfigureAwait(true);
            return;
        }

        _document.IsDirty = true;
        _document.Refresh(selectKey: request.Key);
        _document.Validate();
        Activity.StatusText = $"Added entry '{request.Key}'.";
    }

    [RelayCommand(CanExecute = nameof(CanEditSelectedEntry))]
    private async Task RemoveEntryAsync()
    {
        var catalog = _document.Session.Catalog!;
        var key = _document.EntryList.SelectedEntry!.Key;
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

        _document.IsDirty = true;
        _document.Refresh(selectKey: null);
        _document.Validate();
        Activity.StatusText = $"Removed entry '{key}'.";
    }

    private static bool HasTranslations(Catalog catalog, string key) =>
        catalog.Entries.TryGetValue(EntryKey.Create(key), out var entry) && entry.Translations.Count > 0;

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private async Task ValidateCatalogAsync()
    {
        if (!await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        _document.Validate();
        Activity.StatusText = _document.Diagnostics.Count == 0
            ? "Validation found no diagnostics."
            : $"Validation reported {_document.Diagnostics.Count} diagnostic(s).";
    }

    partial void OnCanSaveChanged(bool value) => SaveCatalogCommand.NotifyCanExecuteChanged();

    partial void OnCanSaveAsChanged(bool value) => SaveCatalogAsCommand.NotifyCanExecuteChanged();

    // Save needs a known path; new catalogs stay Save-As-only until first write.
    // Saving while busy would cancel the running operation, since IO scopes replace each other.
    private void RefreshSaveCommandState()
    {
        CanSaveAs = _document.CanRunCatalogCommands;
        CanSave = CanSaveAs && _document.HasUnsavedChanges && !string.IsNullOrWhiteSpace(_document.Session.Path);
    }
}
