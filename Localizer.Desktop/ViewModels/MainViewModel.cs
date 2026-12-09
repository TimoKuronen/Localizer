using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Desktop.Services;

namespace Localizer.Desktop.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private const string NoProjectFolderText = "No project folder";
    private const string NoProjectFolderToolTip = "Set a project folder to import and export Unity CSV.";

    private readonly IUiDialogs _dialogs;
    private readonly CatalogSession _session;
    private readonly DraftModelSettings _draftModels;
    private readonly AddCatalogEntryUseCase _addEntry;
    private readonly UpdateCatalogEntryUseCase _updateEntry;
    private readonly RemoveCatalogEntryUseCase _removeEntry;
    private readonly SetTranslationDraftUseCase _setTranslationDraft;
    private readonly ClearTranslationUseCase _clearTranslation;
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
    private bool _suppressSelectionLoad;
    private readonly BusyStatusAnimator _busyStatus;

    public MainViewModel(
        IUiDialogs dialogs,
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
        _dialogs = dialogs;
        _session = session;
        _draftModels = draftModels;
        _addEntry = addEntry;
        _updateEntry = updateEntry;
        _removeEntry = removeEntry;
        _setTranslationDraft = setTranslationDraft;
        _clearTranslation = clearTranslation;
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
    }

    public ObservableCollection<EntryRowViewModel> Entries { get; } = [];

    public ObservableCollection<TranslationEditViewModel> Translations { get; } = [];

    public ObservableCollection<DiagnosticRowViewModel> Diagnostics { get; } = [];

    [ObservableProperty]
    public partial EntryRowViewModel? SelectedEntry { get; set; }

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
    public partial string EditorKey { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string EditorSourceText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string EditorDeveloperNotes { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool CanEditEntry { get; set; }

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
    public bool CanEditSelectedEntry => CanEditEntry && !IsBusy;

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(CanRunCatalogCommands));
        OnPropertyChanged(nameof(CanRunProjectCommands));
        OnPropertyChanged(nameof(CanEditSelectedEntry));
        RefreshSaveCommandState();
        if (value)
        {
            IsBusyProgressIndeterminate = true;
            BusyProgressValue = 0;
        }

        _busyStatus.SetBusy(value);
    }

    partial void OnCanEditEntryChanged(bool value)
    {
        OnPropertyChanged(nameof(CanEditSelectedEntry));
    }

    partial void OnHasCatalogChanged(bool value)
    {
        OnPropertyChanged(nameof(CanRunCatalogCommands));
        RefreshSaveCommandState();
    }

    partial void OnIsDirtyChanged(bool value)
    {
        RefreshSaveCommandState();
        UpdateWindowTitle();
    }

    partial void OnEditorSourceTextChanged(string value) => OnEditorContentChanged();

    partial void OnEditorDeveloperNotesChanged(string value) => OnEditorContentChanged();

    private void OnEditorContentChanged()
    {
        RefreshSaveCommandState();
        UpdateWindowTitle();
    }

    partial void OnHasProjectFolderChanged(bool value)
    {
        OnPropertyChanged(nameof(CanRunProjectCommands));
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
        if (_session.Catalog is null)
        {
            Entries.Clear();
            Translations.Clear();
            ReplaceDiagnostics([]);
            CanEditEntry = false;
            SummaryText = string.Empty;
            return;
        }

        var catalog = _session.Catalog;
        var summary = _getStatusSummary.Execute(catalog);
        SummaryText =
            $"Entries {summary.EntryCount} | Missing {summary.MissingCount} | Stale {summary.StaleCount} | Draft {summary.DraftCount} | Approved {summary.ApprovedCount}";

        SyncEntriesFromCatalog(catalog);

        var previousKey = selectKey ?? SelectedEntry?.Key;
        var target = Entries.FirstOrDefault(entry => entry.Key == previousKey) ?? Entries.FirstOrDefault();

        if (!ReferenceEquals(SelectedEntry, target))
        {
            SetSelectedEntryWithoutLoad(target);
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

    // Mutate existing row VMs instead of clearing the collection so the DataGrid keeps scroll/selection.
    private void SyncEntriesFromCatalog()
    {
        if (_session.Catalog is null)
        {
            Entries.Clear();
            return;
        }

        SyncEntriesFromCatalog(_session.Catalog);
    }

    private void SyncEntriesFromCatalog(Catalog catalog)
    {
        var ordered = catalog.Entries.Values
            .OrderBy(entry => entry.Key.Value, StringComparer.Ordinal)
            .ToList();

        var desiredKeys = new HashSet<string>(
            ordered.Select(entry => entry.Key.Value),
            StringComparer.Ordinal);

        for (var index = Entries.Count - 1; index >= 0; index--)
        {
            if (!desiredKeys.Contains(Entries[index].Key))
            {
                Entries.RemoveAt(index);
            }
        }

        var rowsByKey = Entries.ToDictionary(row => row.Key, StringComparer.Ordinal);
        var repeatCounts = RepeatedSources.CountByEntry(catalog);

        for (var index = 0; index < ordered.Count; index++)
        {
            var entry = ordered[index];
            var key = entry.Key.Value;
            var localeStatuses = FormatLocaleStatuses(catalog, entry);
            var sameSource = repeatCounts[entry.Key] > 1 ? $"x{repeatCounts[entry.Key]}" : string.Empty;

            if (rowsByKey.TryGetValue(key, out var existing))
            {
                existing.SourceText = entry.SourceText;
                existing.LocaleStatuses = localeStatuses;
                existing.SameSource = sameSource;

                var currentIndex = Entries.IndexOf(existing);
                if (currentIndex != index && currentIndex >= 0)
                {
                    Entries.Move(currentIndex, index);
                }
            }
            else
            {
                var row = new EntryRowViewModel(key, entry.SourceText, localeStatuses) { SameSource = sameSource };
                Entries.Insert(index, row);
                rowsByKey[key] = row;
            }
        }
    }

    private void SetSelectedEntryWithoutLoad(EntryRowViewModel? target)
    {
        _suppressSelectionLoad = true;
        SelectedEntry = target;
        _suppressSelectionLoad = false;
    }

    private static string FormatLocaleStatuses(Catalog catalog, CatalogEntry entry)
    {
        var statuses = catalog.RequiredLocales
            .OrderBy(locale => locale.Value, StringComparer.Ordinal)
            .Select(locale => $"{locale.Value}:{catalog.GetEffectiveStatus(entry, locale)}");

        return string.Join(" | ", statuses);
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
