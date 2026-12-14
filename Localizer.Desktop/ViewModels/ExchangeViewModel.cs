using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Localizer.Application.Persistence;
using Localizer.Application.Project;
using Localizer.Application.UseCases;
using Localizer.Desktop.Services;

namespace Localizer.Desktop.ViewModels;

/// <summary>
/// Exchanging the catalog with files: project folder, imports, exports and source cleanup.
/// </summary>
public partial class ExchangeViewModel : ViewModelBase
{
    private const string NoProjectFolderText = "No project folder";
    private const string NoProjectFolderToolTip = "Set a project folder to import and export Unity CSV.";

    private readonly CatalogDocumentViewModel _document;
    private readonly IFilePickers _pickers;
    private readonly IPrompts _prompts;
    private readonly IMessageWindows _messages;
    private readonly RemoveCatalogEntryUseCase _removeEntry;

    private ActivityViewModel Activity => _document.Activity;

    public ExchangeViewModel(
        CatalogDocumentViewModel document,
        IFilePickers pickers,
        IPrompts prompts,
        IMessageWindows messages,
        RemoveCatalogEntryUseCase removeEntry)
    {
        _document = document;
        _pickers = pickers;
        _prompts = prompts;
        _messages = messages;
        _removeEntry = removeEntry;
        document.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CatalogDocumentViewModel.CanRunCatalogCommands))
            {
                SetProjectFolderCommand.NotifyCanExecuteChanged();
                ImportSourceStringsCommand.NotifyCanExecuteChanged();
                ExportCatalogCommand.NotifyCanExecuteChanged();
                ExportDraftPreviewCommand.NotifyCanExecuteChanged();
                RemoveEntriesNotInSourceCommand.NotifyCanExecuteChanged();
                NotifyProjectCommands();
            }
        };
    }

    [ObservableProperty]
    public partial bool HasProjectFolder { get; set; }

    [ObservableProperty]
    public partial string ProjectFolderText { get; set; } = NoProjectFolderText;

    [ObservableProperty]
    public partial string ProjectFolderToolTip { get; set; } = NoProjectFolderToolTip;

    public bool CanRunProjectCommands => HasProjectFolder && !Activity.IsBusy;

    private bool CanRunCatalogCommands => _document.CanRunCatalogCommands;

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private async Task SetProjectFolderAsync(CancellationToken cancellationToken)
    {
        var folder = await _pickers.PickProjectDirectoryAsync(cancellationToken).ConfigureAwait(true);
        if (folder is null)
        {
            return;
        }

        var binding = await _prompts
            .PromptProjectFolderAsync(folder, _document.Session.ProjectFolderBinding)
            .ConfigureAwait(true);
        if (binding is null)
        {
            return;
        }

        binding = binding with { CatalogId = _document.Session.Catalog!.CatalogId.Value };

        try
        {
            await _document.Session.SaveProjectFolderBindingAsync(binding, cancellationToken).ConfigureAwait(true);
        }
        catch (SettingsStoreException exception)
        {
            await _messages.ShowMessageAsync("Set project folder failed", exception.Message).ConfigureAwait(true);
            return;
        }

        ApplyProjectFolderBinding(binding);
        Activity.StatusText = $"Project folder set to {folder}.";
    }

    [RelayCommand(CanExecute = nameof(CanRunProjectCommands))]
    private async Task ImportFromProjectAsync(CancellationToken cancellationToken)
    {
        if (!await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var importPath = _document.Session.ProjectFolderBinding!.ImportFilePath;
        if (!File.Exists(importPath))
        {
            await _messages.ShowMessageAsync(
                "Import failed",
                $"{UseCaseErrorCodes.ProjectFileNotFound}: Expected import file was not found at '{importPath}'.").ConfigureAwait(true);
            return;
        }

        await Activity.RunAsync(async token =>
        {
            var outcome = await _document.Session.ImportStringTableCsvAsync(importPath, token).ConfigureAwait(true);
            if (!outcome.Result.Succeeded)
            {
                await _messages.ShowMessageAsync(
                    "Import failed",
                    UseCaseErrorText.Format(outcome.Result)).ConfigureAwait(true);
                return;
            }

            _document.IsDirty = true;
            _document.Refresh(selectKey: _document.EntryList.SelectedEntry?.Key);
            _document.Validate();
            Activity.StatusText =
                $"Imported Unity CSV from {importPath}. Added {outcome.MergeOutcome.AddedCount}, updated {outcome.MergeOutcome.UpdatedCount}, unchanged {outcome.MergeOutcome.UnchangedCount}.";
        }, cancellationToken).ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private async Task ImportSourceStringsAsync(CancellationToken cancellationToken)
    {
        if (!await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var path = await _pickers.PickSourceStringsPathAsync(cancellationToken).ConfigureAwait(true);
        if (path is null)
        {
            return;
        }

        await Activity.RunAsync(async token =>
        {
            var outcome = await _document.Session.ImportSourceStringsAsync(path, token).ConfigureAwait(true);
            if (!outcome.Result.Succeeded)
            {
                var message = string.IsNullOrWhiteSpace(outcome.Result.ErrorCode)
                    ? outcome.Result.ErrorMessage ?? "Import failed."
                    : $"{outcome.Result.ErrorCode}: {outcome.Result.ErrorMessage}";
                await _messages.ShowMessageAsync("Import failed", message).ConfigureAwait(true);
                return;
            }

            _document.IsDirty = true;
            _document.Refresh(selectKey: _document.EntryList.SelectedEntry?.Key);
            _document.Validate();
            Activity.StatusText =
                $"Imported source strings from {path}. Added {outcome.AddedCount}, updated {outcome.UpdatedCount}, unchanged {outcome.UnchangedCount}.";
        }, cancellationToken).ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(CanRunProjectCommands))]
    private async Task ExportToProjectAsync(CancellationToken cancellationToken)
    {
        if (!await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var exportPath = _document.Session.ProjectFolderBinding!.ExportFilePath;

        await Activity.RunAsync(async token =>
        {
            var outcome = await _document.Session.ExportStringTableCsvAsync(exportPath, token).ConfigureAwait(true);
            if (!outcome.Result.Succeeded)
            {
                await _messages.ShowMessageAsync("Export failed", UseCaseErrorText.Format(outcome.Result)).ConfigureAwait(true);
                return;
            }

            Activity.StatusText = $"Exported Unity CSV to {exportPath}.";
            await _messages.ShowMessageAsync("Export complete", exportPath).ConfigureAwait(true);
        }, cancellationToken).ConfigureAwait(true);
    }

    // The catalog is usable without its project folder, so unreadable settings are reported and
    // the catalog stays open with no folder bound.
    public async Task LoadProjectFolderBindingAsync(string catalogId)
    {
        ProjectFolderBinding? binding = null;
        string? failure = null;
        try
        {
            binding = await _document.Session.LoadProjectFolderBindingAsync(catalogId).ConfigureAwait(true);
        }
        catch (SettingsStoreException exception)
        {
            failure = exception.Message;
        }

        ApplyProjectFolderBinding(binding);
        if (failure is not null)
        {
            await _messages.ShowMessageAsync("Project folder not loaded", failure).ConfigureAwait(true);
        }
    }

    private void ApplyProjectFolderBinding(ProjectFolderBinding? binding)
    {
        HasProjectFolder = binding?.IsConfigured == true;
        if (binding?.IsConfigured != true)
        {
            ProjectFolderText = NoProjectFolderText;
            ProjectFolderToolTip = NoProjectFolderToolTip;
            return;
        }

        ProjectFolderText = $"Project: {GetFolderDisplayName(binding.FolderPath)}";
        ProjectFolderToolTip =
            $"{binding.FolderPath}{Environment.NewLine}Import: {binding.ImportFileName}{Environment.NewLine}Export: {binding.ExportFileName}";
    }

    private static string GetFolderDisplayName(string folderPath)
    {
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(folderPath));
        return string.IsNullOrEmpty(name) ? folderPath : name;
    }

    partial void OnHasProjectFolderChanged(bool value) => NotifyProjectCommands();

    private void NotifyProjectCommands()
    {
        OnPropertyChanged(nameof(CanRunProjectCommands));
        ImportFromProjectCommand.NotifyCanExecuteChanged();
        ExportToProjectCommand.NotifyCanExecuteChanged();
    }
}
