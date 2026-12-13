using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Desktop.Services;

namespace Localizer.Desktop.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private const string NoProjectFolderText = "No project folder";
    private const string NoProjectFolderToolTip = "Set a project folder to import and export Unity CSV.";

    private readonly IFilePickers _pickers;
    private readonly IPrompts _prompts;
    private readonly IMessageWindows _messages;
    private readonly CatalogSession _session;
    private readonly DraftModelSettings _draftModels;
    private readonly AddCatalogEntryUseCase _addEntry;
    private readonly RemoveCatalogEntryUseCase _removeEntry;
    private readonly ApproveTranslationUseCase _approveTranslation;
    private readonly ApproveStaleTranslationUseCase _approveStaleTranslation;
    private readonly FindMatchingTranslationsUseCase _findMatchingTranslations;
    private readonly ApproveMatchingTranslationsUseCase _approveMatchingTranslations;
    private readonly FindSourceMatchesUseCase _findSourceMatches;
    private readonly MarkForRedraftUseCase _markForRedraft;
    private readonly InvalidateTranslationUseCase _invalidateTranslation;
    private readonly RequestTranslationDraftsUseCase _requestTranslationDrafts;
    private readonly GetCatalogStatusSummaryUseCase _getStatusSummary;
    private readonly ValidateCatalogUseCase _validateCatalog;
    private readonly FindAdjacentReviewItemUseCase _findAdjacentReviewItem;

    private CancellationTokenSource? _ioCts;
    private readonly BusyStatusAnimator _busyStatus;

    public MainViewModel(
        IFilePickers pickers,
        IPrompts prompts,
        IMessageWindows messages,
        CatalogSession session,
        DraftModelSettings draftModels,
        AddCatalogEntryUseCase addEntry,
        UpdateCatalogEntryUseCase updateEntry,
        RemoveCatalogEntryUseCase removeEntry,
        SetTranslationDraftUseCase setTranslationDraft,
        ClearTranslationUseCase clearTranslation,
        ApproveTranslationUseCase approveTranslation,
        ApproveStaleTranslationUseCase approveStaleTranslation,
        FindMatchingTranslationsUseCase findMatchingTranslations,
        ApproveMatchingTranslationsUseCase approveMatchingTranslations,
        FindSourceMatchesUseCase findSourceMatches,
        MarkForRedraftUseCase markForRedraft,
        InvalidateTranslationUseCase invalidateTranslation,
        RequestTranslationDraftsUseCase requestTranslationDrafts,
        GetCatalogStatusSummaryUseCase getStatusSummary,
        ValidateCatalogUseCase validateCatalog,
        FindAdjacentReviewItemUseCase findAdjacentReviewItem)
    {
        _busyStatus = new BusyStatusAnimator(text => StatusText = text);
        _pickers = pickers;
        _prompts = prompts;
        _messages = messages;
        _session = session;
        _draftModels = draftModels;
        _addEntry = addEntry;
        _removeEntry = removeEntry;
        _approveTranslation = approveTranslation;
        _approveStaleTranslation = approveStaleTranslation;
        _findMatchingTranslations = findMatchingTranslations;
        _approveMatchingTranslations = approveMatchingTranslations;
        _findSourceMatches = findSourceMatches;
        _markForRedraft = markForRedraft;
        _invalidateTranslation = invalidateTranslation;
        _requestTranslationDrafts = requestTranslationDrafts;
        _getStatusSummary = getStatusSummary;
        _validateCatalog = validateCatalog;
        _findAdjacentReviewItem = findAdjacentReviewItem;

        Editor = new EntryEditorViewModel(
            messages,
            updateEntry,
            setTranslationDraft,
            clearTranslation,
            ApproveTranslationRowAsync,
            InvalidateTranslationRowAsync);
        Editor.ContentChanged += (_, _) => OnEditorContentChanged();
        Editor.PropertyChanged += OnEditorPropertyChanged;
        EntryList.SelectionChanged += OnEntrySelectionChanged;
    }

    public EntryListViewModel EntryList { get; } = new();

    public EntryEditorViewModel Editor { get; }

    public ObservableCollection<DiagnosticRowViewModel> Diagnostics { get; } = [];

    [ObservableProperty]
    public partial string WindowTitle { get; set; } = AppVersion.ProductName;

    [ObservableProperty]
    public partial string StatusText { get; set; } = "No catalog open.";

    [ObservableProperty]
    public partial string SummaryText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial bool HasCatalog { get; set; }

    [ObservableProperty]
    public partial bool IsDirty { get; set; }

    [ObservableProperty]
    public partial bool CanSave { get; set; }

    [ObservableProperty]
    public partial bool CanSaveAs { get; set; }

    [ObservableProperty]
    public partial bool HasProjectFolder { get; set; }

    [ObservableProperty]
    public partial string ProjectFolderText { get; set; } = NoProjectFolderText;

    [ObservableProperty]
    public partial string ProjectFolderToolTip { get; set; } = NoProjectFolderToolTip;

    [ObservableProperty]
    public partial string DiagnosticsHeaderText { get; set; } = "Diagnostics";

    [ObservableProperty]
    public partial bool IsBusyProgressIndeterminate { get; set; } = true;

    [ObservableProperty]
    public partial double BusyProgressValue { get; set; }

    [ObservableProperty]
    public partial double BusyProgressMaximum { get; set; } = 1;

    public bool HasUnsavedChanges => IsDirty || HasPendingEditorChanges();

    public bool CanRunCatalogCommands => HasCatalog && !IsBusy;

    public bool CanRunProjectCommands => HasProjectFolder && !IsBusy;

    // Drafting writes into the open catalog off the UI thread, so editing waits until it finishes.
    public bool CanEditSelectedEntry => Editor.CanEditEntry && !IsBusy;

    public bool CanChooseDraftModel => !IsBusy;

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(CanRunCatalogCommands));
        OnPropertyChanged(nameof(CanRunProjectCommands));
        OnPropertyChanged(nameof(CanEditSelectedEntry));
        RefreshSaveCommandState();
        NotifyCommandStates();
        if (value)
        {
            IsBusyProgressIndeterminate = true;
            BusyProgressValue = 0;
        }

        _busyStatus.SetBusy(value);
    }

    partial void OnHasCatalogChanged(bool value)
    {
        OnPropertyChanged(nameof(CanRunCatalogCommands));
        RefreshSaveCommandState();
        NotifyCommandStates();
    }

    partial void OnIsDirtyChanged(bool value)
    {
        RefreshSaveCommandState();
        UpdateWindowTitle();
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EntryEditorViewModel.CanEditEntry))
        {
            OnPropertyChanged(nameof(CanEditSelectedEntry));
            RemoveEntryCommand.NotifyCanExecuteChanged();
        }
    }

    private void OnEditorContentChanged()
    {
        RefreshSaveCommandState();
        UpdateWindowTitle();
    }

    partial void OnHasProjectFolderChanged(bool value)
    {
        OnPropertyChanged(nameof(CanRunProjectCommands));
        NotifyCommandStates();
    }

    partial void OnCanSaveChanged(bool value) => SaveCatalogCommand.NotifyCanExecuteChanged();

    partial void OnCanSaveAsChanged(bool value) => SaveCatalogAsCommand.NotifyCanExecuteChanged();

    // Menu items, toolbar buttons and window shortcuts all follow the command, so each guard is stated once.
    private void NotifyCommandStates()
    {
        IRelayCommand[] commands =
        [
            ImportSourceStringsCommand,
            ConfigureCatalogCommand,
            AddEntryCommand,
            RemoveEntryCommand,
            FindInSourceCommand,
            RemoveEntriesNotInSourceCommand,
            DraftMissingAndStaleCommand,
            DraftAllCommand,
            ChooseDraftModelCommand,
            NextReviewItemCommand,
            PreviousReviewItemCommand,
            EditTranslationCommand,
            ApproveReviewTargetCommand,
            ValidateCatalogCommand,
            SetProjectFolderCommand,
            ImportFromProjectCommand,
            ExportToProjectCommand,
            ExportCatalogCommand,
            ExportDraftPreviewCommand
        ];

        foreach (var command in commands)
        {
            command.NotifyCanExecuteChanged();
        }
    }

    // Save needs a known path; new catalogs stay Save-As-only until first write.
    // Saving while busy would cancel the running operation, since IO scopes replace each other.
    private void RefreshSaveCommandState()
    {
        CanSaveAs = HasCatalog && !IsBusy;
        CanSave = HasCatalog && !IsBusy && HasUnsavedChanges && !string.IsNullOrWhiteSpace(_session.Path);
    }

    // One in-flight IO scope at a time; a newer scope cancels the older one, which then leaves the
    // busy state and the status alone. Cancel I/O cancels the current scope.
    private async Task RunIoAsync(Func<CancellationToken, Task> action, CancellationToken externalToken)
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

    private void ShowCatalog(Catalog catalog, bool dirty)
    {
        HasCatalog = true;
        IsDirty = dirty;
        RefreshSaveCommandState();
        RefreshFromCatalog(selectKey: catalog.Entries.Keys.Select(key => key.Value).OrderBy(key => key, StringComparer.Ordinal).FirstOrDefault());
        RunValidation();
        UpdateWindowTitle();
        ReviewFocusRequested?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshFromCatalog(string? selectKey, bool reloadEditor = true)
    {
        if (_session.Catalog is not { } catalog)
        {
            EntryList.Entries.Clear();
            Editor.Translations.Clear();
            ReplaceDiagnostics([]);
            Editor.CanEditEntry = false;
            SummaryText = string.Empty;
            return;
        }

        var summary = _getStatusSummary.Execute(catalog);
        SummaryText =
            $"Entries {summary.EntryCount} | Missing {summary.MissingCount} | Stale {summary.StaleCount} | Draft {summary.DraftCount} | Approved {summary.ApprovedCount}";

        EntryList.Sync(catalog);

        var previousKey = selectKey ?? EntryList.SelectedEntry?.Key;
        var target = EntryList.Find(previousKey) ?? EntryList.Entries.FirstOrDefault();

        if (!ReferenceEquals(EntryList.SelectedEntry, target))
        {
            EntryList.SelectSilently(target);
        }

        if (target is null)
        {
            ClearEditor();
            return;
        }

        if (reloadEditor)
        {
            LoadSelectedEntry(target);
        }
    }

    private void UpdateWindowTitle()
    {
        if (_session.Catalog is null)
        {
            WindowTitle = AppVersion.ProductName;
            return;
        }

        var name = _session.Path ?? $"{_session.Catalog.CatalogId.Value} (unsaved)";
        var title = $"{AppVersion.ProductName} - {name}";
        WindowTitle = HasUnsavedChanges ? $"{title}*" : title;
    }
}
