using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Localizer.Desktop.ViewModels;

/// <summary>
/// The status line, the busy state and the one cancellable operation in flight.
/// </summary>
public partial class ActivityViewModel : ViewModelBase
{
    private readonly BusyStatusAnimator _busyStatus;
    private CancellationTokenSource? _ioCts;

    public ActivityViewModel() =>
        _busyStatus = new BusyStatusAnimator(text => StatusText = text);

    [ObservableProperty]
    public partial string StatusText { get; set; } = "No catalog open.";

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial bool IsBusyProgressIndeterminate { get; set; } = true;

    [ObservableProperty]
    public partial double BusyProgressValue { get; set; }

    [ObservableProperty]
    public partial double BusyProgressMaximum { get; set; } = 1;

    public void BeginStatus(string text) => _busyStatus.Begin(text);

    // One in-flight IO scope at a time; a newer scope cancels the older one, which then leaves the
    // busy state and the status alone. Cancel I/O cancels the current scope.
    public async Task RunAsync(Func<CancellationToken, Task> action, CancellationToken externalToken)
    {
        var previous = _ioCts;
        previous?.Cancel();
        previous?.Dispose();
        var scope = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
        _ioCts = scope;
        var token = scope.Token;

        IsBusy = true;
        try
        {
            await action(token).ConfigureAwait(true);
        }
        catch (OperationCanceledException ex) when (ReferenceEquals(_ioCts, scope))
        {
            var timedOut = !token.IsCancellationRequested
                && (ex is TaskCanceledException
                    || ex.InnerException is TimeoutException
                    || ex.Message.Contains("HttpClient.Timeout", StringComparison.Ordinal));

            StatusText = timedOut
                ? "Drafting timed out waiting for Ollama. Try again or Cancel I/O and check the model."
                : "Operation cancelled.";
        }
        catch (OperationCanceledException)
        {
            // A newer operation replaced this one and owns the busy state and the status.
        }
        finally
        {
            if (ReferenceEquals(_ioCts, scope))
            {
                IsBusy = false;
            }
        }
    }

    [RelayCommand]
    private void CancelIo()
    {
        var ioCts = _ioCts;
        ioCts?.Cancel();
    }

    partial void OnIsBusyChanged(bool value)
    {
        if (value)
        {
            IsBusyProgressIndeterminate = true;
            BusyProgressValue = 0;
        }

        _busyStatus.SetBusy(value);
    }
}
