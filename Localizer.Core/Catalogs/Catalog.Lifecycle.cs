using Localizer.Core.Errors;
using Localizer.Core.Fingerprints;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;
using Localizer.Core.Validation;

namespace Localizer.Core.Catalogs;

/// <summary>
/// Translation lifecycle transitions. Every transition replaces the entry, so a refused one changes nothing.
/// </summary>
public sealed partial class Catalog
{
    // Marker fingerprints never match a computed one. The second keeps repeated invalidation a visible change.
    private static readonly Fingerprint InvalidatedFingerprint =
        Fingerprint.Create("localizer:invalidated-translation");

    private static readonly Fingerprint InvalidatedAgainFingerprint =
        Fingerprint.Create("localizer:invalidated-translation:2");

    public CatalogEntry GetEntry(EntryKey key) =>
        _entries.TryGetValue(key, out var entry)
            ? entry
            : throw new DomainValidationException(
                DomainErrorCodes.EntryNotFound,
                $"No entry with key '{key.Value}' exists.");

    /// <summary>
    /// Stores the text as a Draft based on the current inputs of the entry.
    /// </summary>
    public void SetDraft(EntryKey key, Locale locale, string text, TranslationProvenance provenance)
    {
        var entry = GetEntry(key);
        EnsureRequiredLocale(locale);

        ReplaceEntry(WithTranslation(entry, locale, new Translation
        {
            Text = text,
            State = TranslationState.Draft,
            BasedOnFingerprint = GetCurrentFingerprint(entry),
            Provenance = provenance
        }));
    }

    /// <summary>
    /// Approves a Draft that passes blocking validation.
    /// </summary>
    public void Approve(EntryKey key, Locale locale)
    {
        var (entry, translation) = GetRequiredTranslation(key, locale);

        var status = GetEffectiveStatus(entry, locale);
        if (status != TranslationEffectiveStatus.Draft)
        {
            throw new DomainValidationException(
                DomainErrorCodes.TranslationNotDraft,
                $"Translation for key '{key.Value}' and locale '{locale.Value}' is '{status}' and cannot be approved.");
        }

        ReplaceEntry(WithTranslation(entry, locale, translation with { State = TranslationState.Approved }));
    }

    /// <summary>
    /// Keeps the text of a Stale translation and approves it against the current inputs.
    /// </summary>
    public void ApproveStale(EntryKey key, Locale locale)
    {
        var (entry, translation) = GetRequiredTranslation(key, locale);

        var status = GetEffectiveStatus(entry, locale);
        if (status != TranslationEffectiveStatus.Stale)
        {
            throw new DomainValidationException(
                DomainErrorCodes.TranslationNotStale,
                $"Translation for key '{key.Value}' and locale '{locale.Value}' is '{status}', not Stale.");
        }

        ReplaceEntry(WithTranslation(entry, locale, translation with
        {
            State = TranslationState.Approved,
            BasedOnFingerprint = GetCurrentFingerprint(entry)
        }));
    }

    /// <summary>
    /// Stores a copy of an existing translation, with its state and provenance, based on the current inputs
    /// of the target entry. A copy that fails blocking validation is refused with the first finding as the message.
    /// </summary>
    public void CopyTranslation(EntryKey targetKey, Locale locale, Translation source)
    {
        var target = GetEntry(targetKey);
        EnsureRequiredLocale(locale);

        var candidate = WithTranslation(
            target,
            locale,
            source with { BasedOnFingerprint = GetCurrentFingerprint(target) });

        var validation = ApprovalValidationPolicy.Evaluate(this, candidate, locale);
        if (validation.HasBlockingErrors)
        {
            var first = validation.Diagnostics[0];
            throw new DomainValidationException(DomainErrorCodes.ValidationBlocked, $"{first.Code}: {first.Message}");
        }

        ReplaceEntry(candidate);
    }

    /// <summary>
    /// Makes a translation Stale while keeping its text and state. A Stale one is unchanged.
    /// </summary>
    public void Invalidate(EntryKey key, Locale locale)
    {
        var (entry, translation) = GetRequiredTranslation(key, locale);
        if (GetEffectiveStatus(entry, locale) == TranslationEffectiveStatus.Stale)
        {
            return;
        }

        var marker = translation.BasedOnFingerprint.Equals(InvalidatedFingerprint)
            ? InvalidatedAgainFingerprint
            : InvalidatedFingerprint;

        ReplaceEntry(WithTranslation(entry, locale, translation with { BasedOnFingerprint = marker }));
    }

    /// <summary>
    /// Removes a translation so the locale is Missing. An absent translation stays absent.
    /// </summary>
    public void ClearTranslation(EntryKey key, Locale locale)
    {
        var entry = GetEntry(key);
        if (!entry.Translations.ContainsKey(locale))
        {
            return;
        }

        var translations = new Dictionary<Locale, Translation>(entry.Translations);
        translations.Remove(locale);
        ReplaceEntry(entry with { Translations = translations });
    }

    private static CatalogEntry WithTranslation(CatalogEntry entry, Locale locale, Translation translation) =>
        entry with
        {
            Translations = new Dictionary<Locale, Translation>(entry.Translations) { [locale] = translation }
        };

    private void EnsureRequiredLocale(Locale locale)
    {
        if (!RequiredLocales.Any(required => required.Value.Equals(locale.Value, StringComparison.Ordinal)))
        {
            throw new DomainValidationException(
                DomainErrorCodes.LocaleNotRequired,
                $"Locale '{locale.Value}' is not a required target locale for this catalog.");
        }
    }

    private (CatalogEntry Entry, Translation Translation) GetRequiredTranslation(EntryKey key, Locale locale)
    {
        var entry = GetEntry(key);
        EnsureRequiredLocale(locale);

        return entry.Translations.TryGetValue(locale, out var translation)
            ? (entry, translation)
            : throw new DomainValidationException(
                DomainErrorCodes.TranslationNotFound,
                $"No translation exists for key '{key.Value}' and locale '{locale.Value}'.");
    }

    // A translation that arrives as current Approved text must pass the same validation as an approval.
    // Translations already stored unchanged are not re-judged.
    private void EnsureNewApprovalsAreValid(CatalogEntry previous, CatalogEntry entry)
    {
        foreach (var (locale, translation) in entry.Translations)
        {
            if (translation.State != TranslationState.Approved
                || (previous.Translations.TryGetValue(locale, out var stored) && stored == translation)
                || GetEffectiveStatus(entry, locale) != TranslationEffectiveStatus.Approved)
            {
                continue;
            }

            var validation = ApprovalValidationPolicy.Evaluate(this, entry, locale);
            if (validation.HasBlockingErrors)
            {
                var first = validation.Diagnostics[0];
                throw new DomainValidationException(
                    DomainErrorCodes.ValidationBlocked,
                    $"Translation for key '{entry.Key.Value}' and locale '{locale.Value}' failed approval validation ({first.Code}: {first.Message}).");
            }
        }
    }
}
