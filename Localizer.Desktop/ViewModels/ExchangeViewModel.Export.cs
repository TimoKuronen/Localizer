using CommunityToolkit.Mvvm.Input;

namespace Localizer.Desktop.ViewModels;

public partial class ExchangeViewModel
{
    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private async Task ExportCatalogAsync(CancellationToken cancellationToken)
    {
        if (!await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var directory = await _pickers.PickExportDirectoryAsync(cancellationToken).ConfigureAwait(true);
        if (directory is null)
        {
            return;
        }

        await Activity.RunAsync(async token =>
        {
            var outcome = await _document.Session.ExportAsync(directory, token).ConfigureAwait(true);
            if (!outcome.Result.Succeeded)
            {
                _document.ReplaceDiagnostics(outcome.Validation.Diagnostics);

                var message = string.IsNullOrWhiteSpace(outcome.Result.ErrorCode)
                    ? outcome.Result.ErrorMessage ?? "Export failed."
                    : $"{outcome.Result.ErrorCode}: {outcome.Result.ErrorMessage}";
                if (outcome.Validation.Diagnostics.Count > 0)
                {
                    message += $"{Environment.NewLine}{Environment.NewLine}See diagnostics panel for {outcome.Validation.Diagnostics.Count} finding(s).";
                }

                await _messages.ShowMessageAsync("Export failed", message).ConfigureAwait(true);
                Activity.StatusText = "Export blocked.";
                return;
            }

            Activity.StatusText = $"Exported {outcome.WrittenFiles.Count} locale file(s) to {directory}.";
            await _messages.ShowMessageAsync(
                "Export complete",
                string.Join(Environment.NewLine, outcome.WrittenFiles)).ConfigureAwait(true);
        }, cancellationToken).ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(CanRunCatalogCommands))]
    private async Task ExportDraftPreviewAsync(CancellationToken cancellationToken)
    {
        if (!await _document.CommitPendingEditsAsync().ConfigureAwait(true))
        {
            return;
        }

        var directory = await _pickers.PickPreviewDirectoryAsync(cancellationToken).ConfigureAwait(true);
        if (directory is null)
        {
            return;
        }

        await Activity.RunAsync(async token =>
        {
            var outcome = await _document.Session.ExportDraftPreviewAsync(directory, token).ConfigureAwait(true);
            if (!outcome.Result.Succeeded)
            {
                var message = string.IsNullOrWhiteSpace(outcome.Result.ErrorCode)
                    ? outcome.Result.ErrorMessage ?? "Draft preview failed."
                    : $"{outcome.Result.ErrorCode}: {outcome.Result.ErrorMessage}";
                await _messages.ShowMessageAsync("Draft preview failed", message).ConfigureAwait(true);
                return;
            }

            Activity.StatusText = $"Draft preview written to {directory}.";
            await _messages.ShowReportAsync(
                "Draft preview report",
                DraftPreviewReportText.Build(outcome, directory)).ConfigureAwait(true);
        }, cancellationToken).ConfigureAwait(true);
    }
}
