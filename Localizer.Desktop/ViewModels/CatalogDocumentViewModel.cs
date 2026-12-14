using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Core.Identity;
using Localizer.Core.Validation;
using Localizer.Desktop.Services;

namespace Localizer.Desktop.ViewModels;

/// <summary>
/// The open catalog as presented: entry list, editor, diagnostics and unsaved state.
/// </summary>
public partial class CatalogDocumentViewModel : ViewModelBase
{
    private readonly IMessageWindows _messages;
    private readonly GetCatalogStatusSummaryUseCase _getStatusSummary;
    private readonly ValidateCatalogUseCase _validateCatalog;

    public CatalogDocumentViewModel(
        CatalogSession session,
        ActivityViewModel activity,
        IMessageWindows messages,
        EntryEditorViewModel editor,
        GetCatalogStatusSummaryUseCase getStatusSummary,
        ValidateCatalogUseCase validateCatalog)
    {
        Session = session;
        Activity = activity;
        _messages = messages;
        Editor = editor;
        _getStatusSummary = getStatusSummary;
        _validateCatalog = validateCatalog;
        editor.ContentChanged += (_, _) => NotifyUnsavedChanges();
        editor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(EntryEditorViewModel.CanEditEntry))
            {
                OnPropertyChanged(nameof(CanEditSelectedEntry));
            }
        };
        activity.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ActivityViewModel.IsBusy))
            {
                OnPropertyChanged(nameof(CanRunCatalogCommands));
                OnPropertyChanged(nameof(CanEditSelectedEntry));
            }
        };
        EntryList.SelectionChanged += OnEntrySelectionChanged;
    }

    /// <summary>
    /// Raised when the view should return keyboard focus to the entry list and show the review position.
    /// </summary>
    public event EventHandler? ReviewFocusRequested;

    public CatalogSession Session { get; }

    public ActivityViewModel Activity { get; }

    public EntryListViewModel EntryList { get; } = new();

    public EntryEditorViewModel Editor { get; }

    public ObservableCollection<DiagnosticRowViewModel> Diagnostics { get; } = [];

    [ObservableProperty]
    public partial string DiagnosticsHeaderText { get; set; } = "Diagnostics";

    [ObservableProperty]
    public partial string SummaryText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasCatalog { get; set; }

    [ObservableProperty]
    public partial bool IsDirty { get; set; }

    public bool HasUnsavedChanges => IsDirty || HasPendingEditorChanges();

    public bool CanRunCatalogCommands => HasCatalog && !Activity.IsBusy;

    // Drafting writes into the open catalog off the UI thread, so editing waits until it finishes.
    public bool CanEditSelectedEntry => Editor.CanEditEntry && !Activity.IsBusy;

    /// <summary>
    /// Locale of the highlighted translation row.
    /// </summary>
    public string? ReviewLocale { get; private set; }

    /// <summary>
    /// Row whose unchanged Stale text has been asked about; approving it again keeps the text.
    /// </summary>
    public TranslationEditViewModel? StaleConfirmation { get; set; }

    public int ApprovedCount =>
        Session.Catalog is { } catalog ? _getStatusSummary.Execute(catalog).ApprovedCount : 0;

    public void RequestReviewFocus() => ReviewFocusRequested?.Invoke(this, EventArgs.Empty);

    public void SelectReviewTarget(string? locale)
    {
        ReviewLocale = locale;
        if (StaleConfirmation?.Locale != locale)
        {
            StaleConfirmation = null;
        }

        foreach (var translation in Editor.Translations)
        {
            translation.IsReviewTarget = locale is not null && translation.Locale == locale;
        }
    }

    /// <summary>
    /// Presents a newly created or opened catalog.
    /// </summary>
    public void Show(Catalog catalog, bool dirty)
    {
        HasCatalog = true;
        IsDirty = dirty;
        NotifyUnsavedChanges();
        Refresh(selectKey: catalog.Entries.Keys.Select(key => key.Value).OrderBy(key => key, StringComparer.Ordinal).FirstOrDefault());
        Validate();
        RequestReviewFocus();
    }

    /// <summary>
    /// Records that the catalog now matches the file it was written to.
    /// </summary>
    public void MarkSaved()
    {
        IsDirty = false;
        NotifyUnsavedChanges();
    }

    /// <summary>
    /// Selects and loads a row without committing the editor first.
    /// </summary>
    public void SelectWithoutCommit(EntryRowViewModel? row)
    {
        EntryList.SelectSilently(row);
        LoadSelectedEntry(row);
    }

    public void Refresh(string? selectKey, bool reloadEditor = true)
    {
        if (Session.Catalog is not { } catalog)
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

    // Catalog-wide actions call this first so they act on the text shown in the editor.
    public async Task<bool> CommitPendingEditsAsync()
    {
        if (Session.Catalog is not { } catalog || !Editor.CanEditEntry || !HasPendingEditorChanges())
        {
            return true;
        }

        var key = Editor.Key;
        if (!await Editor.TryApplyAsync(catalog).ConfigureAwait(true))
        {
            return false;
        }

        IsDirty = true;
        RefreshInPlace();
        Activity.StatusText = $"Applied edits to '{key}'.";
        return true;
    }

    public void RefreshInPlace()
    {
        Refresh(selectKey: EntryList.SelectedEntry?.Key, reloadEditor: false);
        if (Session.Catalog is { } catalog)
        {
            Editor.RefreshRows(catalog);
        }

        Validate();
    }

    public void Validate()
    {
        if (Session.Catalog is null)
        {
            ReplaceDiagnostics([]);
            return;
        }

        ReplaceDiagnostics(_validateCatalog.Execute(Session.Catalog).Diagnostics);
    }

    public void ReplaceDiagnostics(IEnumerable<ValidationDiagnostic> diagnostics)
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

    partial void OnHasCatalogChanged(bool value) => OnPropertyChanged(nameof(CanRunCatalogCommands));

    partial void OnIsDirtyChanged(bool value) => NotifyUnsavedChanges();

    private void NotifyUnsavedChanges() => OnPropertyChanged(nameof(HasUnsavedChanges));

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

    private bool HasPendingEditorChanges() =>
        Session.Catalog is { } catalog && Editor.HasPendingChanges(catalog);

    private void LoadSelectedEntry(EntryRowViewModel? row)
    {
        if (Session.Catalog is not { } catalog
            || row is null
            || !catalog.Entries.TryGetValue(EntryKey.Create(row.Key), out var entry))
        {
            ClearEditor();
            return;
        }

        Editor.Load(catalog, entry);
        SelectReviewTarget(
            Editor.Translations.FirstOrDefault(translation => translation.IsDraft || translation.IsStale)?.Locale);
        NotifyUnsavedChanges();
    }

    private void ClearEditor()
    {
        Editor.Clear();
        SelectReviewTarget(null);
        NotifyUnsavedChanges();
    }
}
