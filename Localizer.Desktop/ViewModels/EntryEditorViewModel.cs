using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Core.Identity;
using Localizer.Desktop.Services;

namespace Localizer.Desktop.ViewModels;

/// <summary>
/// The source, notes and translation rows of one entry, and the writing of pending edits to the catalog.
/// </summary>
public partial class EntryEditorViewModel : ViewModelBase
{
    private readonly IMessageWindows _messages;
    private readonly UpdateCatalogEntryUseCase _updateEntry;
    private readonly SetTranslationDraftUseCase _setTranslationDraft;
    private readonly ClearTranslationUseCase _clearTranslation;

    public EntryEditorViewModel(
        IMessageWindows messages,
        UpdateCatalogEntryUseCase updateEntry,
        SetTranslationDraftUseCase setTranslationDraft,
        ClearTranslationUseCase clearTranslation)
    {
        _messages = messages;
        _updateEntry = updateEntry;
        _setTranslationDraft = setTranslationDraft;
        _clearTranslation = clearTranslation;
    }

    /// <summary>
    /// Raised when the loaded entry or any editable text changes.
    /// </summary>
    public event EventHandler? ContentChanged;

    public ObservableCollection<TranslationEditViewModel> Translations { get; } = [];

    /// <summary>
    /// Action behind the Approve button of each row loaded afterwards.
    /// </summary>
    public Func<TranslationEditViewModel, Task>? ApproveRowAsync { get; set; }

    /// <summary>
    /// Action behind the Mark for Redraft button of each row loaded afterwards.
    /// </summary>
    public Func<TranslationEditViewModel, Task>? InvalidateRowAsync { get; set; }

    [ObservableProperty]
    public partial string Key { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SourceText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DeveloperNotes { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool CanEditEntry { get; set; }

    public void Load(Catalog catalog, CatalogEntry entry)
    {
        Key = entry.Key.Value;
        SourceText = entry.SourceText;
        DeveloperNotes = entry.DeveloperNotes ?? string.Empty;
        CanEditEntry = true;

        Translations.Clear();
        foreach (var locale in catalog.RequiredLocales.OrderBy(locale => locale.Value, StringComparer.Ordinal))
        {
            entry.Translations.TryGetValue(locale, out var translation);
            Translations.Add(new TranslationEditViewModel(
                locale.Value,
                translation?.Text ?? string.Empty,
                catalog.GetEffectiveStatus(entry, locale),
                ApproveRowAsync,
                InvalidateRowAsync,
                OnContentChanged));
        }
    }

    public void Clear()
    {
        Key = string.Empty;
        SourceText = string.Empty;
        DeveloperNotes = string.Empty;
        CanEditEntry = false;
        Translations.Clear();
    }

    /// <summary>
    /// Updates the existing rows rather than rebuilding them, which would drop keyboard focus
    /// from the editor and reset the grid scroll position.
    /// </summary>
    public void RefreshRows(Catalog catalog)
    {
        if (string.IsNullOrWhiteSpace(Key)
            || !catalog.Entries.TryGetValue(EntryKey.Create(Key), out var entry))
        {
            return;
        }

        foreach (var row in Translations)
        {
            var locale = Locale.Create(row.Locale);
            entry.Translations.TryGetValue(locale, out var translation);
            row.Refresh(translation?.Text ?? string.Empty, catalog.GetEffectiveStatus(entry, locale));
        }
    }

    public bool HasPendingChanges(Catalog catalog)
    {
        if (string.IsNullOrWhiteSpace(Key)
            || !catalog.Entries.TryGetValue(EntryKey.Create(Key), out var existing))
        {
            return false;
        }

        if (!string.Equals(SourceText, existing.SourceText, StringComparison.Ordinal))
        {
            return true;
        }

        var notes = string.IsNullOrWhiteSpace(DeveloperNotes) ? null : DeveloperNotes;
        if (!string.Equals(notes, existing.DeveloperNotes, StringComparison.Ordinal))
        {
            return true;
        }

        return Translations.Any(translation => translation.HasTextChanged);
    }

    /// <summary>
    /// Writes the edited entry and translation texts to the catalog; false after reporting a refusal.
    /// </summary>
    public async Task<bool> TryApplyAsync(Catalog catalog)
    {
        var key = Key;
        return await TryUpdateEntryAsync(catalog, key).ConfigureAwait(true)
            && await TryApplyChangedTranslationsAsync(catalog, key).ConfigureAwait(true);
    }

    /// <summary>
    /// The row to edit next: the one after the row already being edited, otherwise the highlighted
    /// row, the first one awaiting review, or the first one.
    /// </summary>
    public TranslationEditViewModel? FindEditTarget(TranslationEditViewModel? editing)
    {
        if (editing is not null && Translations.IndexOf(editing) is var index and >= 0)
        {
            return Translations[(index + 1) % Translations.Count];
        }

        return Translations.FirstOrDefault(translation => translation.IsReviewTarget)
            ?? Translations.FirstOrDefault(translation => translation.IsDraft || translation.IsStale)
            ?? Translations.FirstOrDefault();
    }

    partial void OnSourceTextChanged(string value) => OnContentChanged();

    partial void OnDeveloperNotesChanged(string value) => OnContentChanged();

    private void OnContentChanged() => ContentChanged?.Invoke(this, EventArgs.Empty);

    private async Task<bool> TryUpdateEntryAsync(Catalog catalog, string key)
    {
        if (!catalog.Entries.TryGetValue(EntryKey.Create(key), out var existing))
        {
            await _messages.ShowMessageAsync("Apply failed", $"No entry with key '{key}' exists.").ConfigureAwait(true);
            return false;
        }

        var updateResult = _updateEntry.Execute(catalog, new UpdateCatalogEntryRequest
        {
            Key = key,
            SourceText = SourceText,
            Category = existing.Category,
            AllowEmptyText = existing.AllowEmptyText,
            DeveloperNotes = string.IsNullOrWhiteSpace(DeveloperNotes) ? null : DeveloperNotes,
            Context = existing.Context,
            Constraints = existing.Constraints,
            SyntaxProfileOverride = existing.SyntaxProfileOverride,
            ExternalIds = existing.ExternalIds
        });

        if (!updateResult.Succeeded)
        {
            await _messages.ShowMessageAsync("Apply failed", UseCaseErrorText.Format(updateResult)).ConfigureAwait(true);
            return false;
        }

        return true;
    }

    private async Task<bool> TryApplyChangedTranslationsAsync(Catalog catalog, string key)
    {
        if (!catalog.Entries.TryGetValue(EntryKey.Create(key), out var existing))
        {
            return false;
        }

        foreach (var translation in Translations)
        {
            if (!translation.HasTextChanged)
            {
                continue;
            }

            // Cleared text removes the translation unless the entry allows empty text, which is then stored.
            var draftResult = string.IsNullOrEmpty(translation.Text) && !existing.AllowEmptyText
                ? _clearTranslation.Execute(catalog, new ClearTranslationRequest
                {
                    Key = key,
                    Locale = translation.Locale
                })
                : _setTranslationDraft.Execute(catalog, new SetTranslationDraftRequest
                {
                    Key = key,
                    Locale = translation.Locale,
                    Text = translation.Text
                });

            if (!draftResult.Succeeded)
            {
                await _messages
                    .ShowMessageAsync("Apply translation failed", UseCaseErrorText.Format(draftResult))
                    .ConfigureAwait(true);
                return false;
            }
        }

        return true;
    }
}
