using CommunityToolkit.Mvvm.Input;
using Localizer.Core.Validation;

namespace Localizer.Desktop.ViewModels;

public partial class MainViewModel
{
    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private async Task ValidateCatalogAsync()
    {
        if (!await CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        RunValidation();
        StatusText = Diagnostics.Count == 0
            ? "Validation found no diagnostics."
            : $"Validation reported {Diagnostics.Count} diagnostic(s).";
    }

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private async Task ExportCatalogAsync(CancellationToken cancellationToken)
    {
        if (!await CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var directory = await _pickers.PickExportDirectoryAsync(cancellationToken).ConfigureAwait(true);
        if (directory is null)
        {
            return;
        }

        await RunIoAsync(async token =>
        {
            var outcome = await _session.ExportAsync(directory, token).ConfigureAwait(true);
            if (!outcome.Result.Succeeded)
            {
                ReplaceDiagnostics(outcome.Validation.Diagnostics);

                var message = string.IsNullOrWhiteSpace(outcome.Result.ErrorCode)
                    ? outcome.Result.ErrorMessage ?? "Export failed."
                    : $"{outcome.Result.ErrorCode}: {outcome.Result.ErrorMessage}";
                if (outcome.Validation.Diagnostics.Count > 0)
                {
                    message += $"{Environment.NewLine}{Environment.NewLine}See diagnostics panel for {outcome.Validation.Diagnostics.Count} finding(s).";
                }

                await _messages.ShowMessageAsync("Export failed", message).ConfigureAwait(true);
                StatusText = "Export blocked.";
                return;
            }

            StatusText = $"Exported {outcome.WrittenFiles.Count} locale file(s) to {directory}.";
            await _messages.ShowMessageAsync(
                "Export complete",
                string.Join(Environment.NewLine, outcome.WrittenFiles)).ConfigureAwait(true);
        }, cancellationToken).ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private async Task ExportDraftPreviewAsync(CancellationToken cancellationToken)
    {
        if (!await CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var directory = await _pickers.PickPreviewDirectoryAsync(cancellationToken).ConfigureAwait(true);
        if (directory is null)
        {
            return;
        }

        await RunIoAsync(async token =>
        {
            var outcome = await _session.ExportDraftPreviewAsync(directory, token).ConfigureAwait(true);
            if (!outcome.Result.Succeeded)
            {
                var message = string.IsNullOrWhiteSpace(outcome.Result.ErrorCode)
                    ? outcome.Result.ErrorMessage ?? "Draft preview failed."
                    : $"{outcome.Result.ErrorCode}: {outcome.Result.ErrorMessage}";
                await _messages.ShowMessageAsync("Draft preview failed", message).ConfigureAwait(true);
                return;
            }

            StatusText = $"Draft preview written to {directory}.";
            await _messages.ShowReportAsync(
                "Draft preview report",
                DraftPreviewReportText.Build(outcome, directory)).ConfigureAwait(true);
        }, cancellationToken).ConfigureAwait(true);
    }

    private void RunValidation()
    {
        if (_session.Catalog is null)
        {
            ReplaceDiagnostics([]);
            return;
        }

        ReplaceDiagnostics(_validateCatalog.Execute(_session.Catalog).Diagnostics);
    }

    private void ReplaceDiagnostics(IEnumerable<ValidationDiagnostic> diagnostics)
    {
        Diagnostics.Clear();
        var errorCount = 0;
        var warningCount = 0;

        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Severity == ValidationSeverity.Error)
            {
                errorCount++;
            }
            else
            {
                warningCount++;
            }

            Diagnostics.Add(new DiagnosticRowViewModel(
                diagnostic.Severity.ToString(),
                diagnostic.Code,
                diagnostic.Message,
                diagnostic.EntryKey?.Value,
                diagnostic.Locale?.Value));
        }

        DiagnosticsHeaderText = FormatDiagnosticsHeader(errorCount, warningCount);
    }

    private static string FormatDiagnosticsHeader(int errorCount, int warningCount)
    {
        if (errorCount == 0 && warningCount == 0)
        {
            return "Diagnostics: none";
        }

        var parts = new List<string>(2);
        if (errorCount > 0)
        {
            parts.Add(errorCount == 1 ? "1 error" : $"{errorCount} errors");
        }

        if (warningCount > 0)
        {
            parts.Add(warningCount == 1 ? "1 warning" : $"{warningCount} warnings");
        }

        return $"Diagnostics: {string.Join(", ", parts)}";
    }
}
