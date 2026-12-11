using CommunityToolkit.Mvvm.Input;
using Localizer.Application.Persistence;
using Localizer.Application.Project;
using Localizer.Application.UseCases;

namespace Localizer.Desktop.ViewModels;

public partial class MainViewModel
{
    [RelayCommand]
    private async Task SetProjectFolderAsync(CancellationToken cancellationToken)
    {
        if (_session.Catalog is null)
        {
            return;
        }

        var folder = await _dialogs.PickExportDirectoryAsync(cancellationToken).ConfigureAwait(true);
        if (folder is null)
        {
            return;
        }

        var binding = await _dialogs
            .PromptProjectFolderAsync(folder, _session.ProjectFolderBinding)
            .ConfigureAwait(true);
        if (binding is null)
        {
            return;
        }

        binding = binding with { CatalogId = _session.Catalog.CatalogId.Value };

        try
        {
            await _session.SaveProjectFolderBindingAsync(binding, cancellationToken).ConfigureAwait(true);
        }
        catch (SettingsStoreException exception)
        {
            await _dialogs.ShowMessageAsync("Set project folder failed", exception.Message).ConfigureAwait(true);
            return;
        }

        ApplyProjectFolderBinding(binding);
        StatusText = $"Project folder set to {folder}.";
    }

    [RelayCommand]
    private async Task ImportFromProjectAsync(CancellationToken cancellationToken)
    {
        if (_session.Catalog is null || _session.ProjectFolderBinding is null || !_session.ProjectFolderBinding.IsConfigured)
        {
            return;
        }

        if (!await CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var importPath = _session.ProjectFolderBinding.ImportFilePath;
        if (!File.Exists(importPath))
        {
            await _dialogs.ShowMessageAsync(
                "Import failed",
                $"{UseCaseErrorCodes.ProjectFileNotFound}: Expected import file was not found at '{importPath}'.").ConfigureAwait(true);
            return;
        }

        await RunIoAsync(async token =>
        {
            var outcome = await _session.ImportStringTableCsvAsync(importPath, token).ConfigureAwait(true);
            if (!outcome.Result.Succeeded)
            {
                await _dialogs.ShowMessageAsync(
                    "Import failed",
                    UseCaseErrorText.Format(outcome.Result)).ConfigureAwait(true);
                return;
            }

            IsDirty = true;
            RefreshFromCatalog(selectKey: SelectedEntry?.Key);
            RunValidation();
            StatusText =
                $"Imported Unity CSV from {importPath}. Added {outcome.MergeOutcome.AddedCount}, updated {outcome.MergeOutcome.UpdatedCount}, unchanged {outcome.MergeOutcome.UnchangedCount}.";
        }, cancellationToken).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task ImportSourceStringsAsync(CancellationToken cancellationToken)
    {
        if (_session.Catalog is null)
        {
            return;
        }

        if (!await CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var path = await _dialogs.PickSourceStringsPathAsync(cancellationToken).ConfigureAwait(true);
        if (path is null)
        {
            return;
        }

        await RunIoAsync(async token =>
        {
            var outcome = await _session.ImportSourceStringsAsync(path, token).ConfigureAwait(true);
            if (!outcome.Result.Succeeded)
            {
                var message = string.IsNullOrWhiteSpace(outcome.Result.ErrorCode)
                    ? outcome.Result.ErrorMessage ?? "Import failed."
                    : $"{outcome.Result.ErrorCode}: {outcome.Result.ErrorMessage}";
                await _dialogs.ShowMessageAsync("Import failed", message).ConfigureAwait(true);
                return;
            }

            IsDirty = true;
            RefreshFromCatalog(selectKey: SelectedEntry?.Key);
            RunValidation();
            StatusText =
                $"Imported source strings from {path}. Added {outcome.AddedCount}, updated {outcome.UpdatedCount}, unchanged {outcome.UnchangedCount}.";
        }, cancellationToken).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task ExportToProjectAsync(CancellationToken cancellationToken)
    {
        if (_session.Catalog is null || _session.ProjectFolderBinding is null || !_session.ProjectFolderBinding.IsConfigured)
        {
            return;
        }

        if (!await CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var exportPath = _session.ProjectFolderBinding.ExportFilePath;

        await RunIoAsync(async token =>
        {
            var outcome = await _session.ExportStringTableCsvAsync(exportPath, token).ConfigureAwait(true);
            if (!outcome.Result.Succeeded)
            {
                await _dialogs.ShowMessageAsync("Export failed", UseCaseErrorText.Format(outcome.Result)).ConfigureAwait(true);
                return;
            }

            StatusText = $"Exported Unity CSV to {exportPath}.";
            await _dialogs.ShowMessageAsync("Export complete", exportPath).ConfigureAwait(true);
        }, cancellationToken).ConfigureAwait(true);
    }

    // The catalog is usable without its project folder, so unreadable settings are reported and
    // the catalog stays open with no folder bound.
    private async Task LoadProjectFolderBindingAsync(string catalogId)
    {
        ProjectFolderBinding? binding = null;
        string? failure = null;
        try
        {
            binding = await _session.LoadProjectFolderBindingAsync(catalogId).ConfigureAwait(true);
        }
        catch (SettingsStoreException exception)
        {
            failure = exception.Message;
        }

        ApplyProjectFolderBinding(binding);
        if (failure is not null)
        {
            await _dialogs.ShowMessageAsync("Project folder not loaded", failure).ConfigureAwait(true);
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
}
