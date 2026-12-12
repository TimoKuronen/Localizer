namespace Localizer.Core.Errors;

/// <summary>
/// Stable codes carried by <see cref="DomainValidationException"/>.
/// </summary>
public static class DomainErrorCodes
{
    public const string CatalogIdInvalid = "catalog.id.invalid";
    public const string SchemaVersionInvalid = "catalog.schema_version.invalid";
    public const string RequiredLocalesEmpty = "catalog.required_locales.empty";
    public const string RequiredLocalesIncludeSource = "catalog.required_locales.includes_source";
    public const string RequiredLocalesDuplicate = "catalog.required_locales.duplicate";
    public const string LocaleInvalid = "locale.invalid";
    public const string FingerprintInvalid = "fingerprint.invalid";
    public const string EntryNotFound = "entry.not_found";
    public const string EntryKeyInvalid = "entry.key.invalid";
    public const string EntryKeyDuplicate = "entry.key.duplicate";
    public const string EntryKeyCaseInsensitiveCollision = "entry.key.case_insensitive_collision";
    public const string EntrySourceTextEmpty = "entry.source_text.empty";
    public const string TranslationTextEmpty = "translation.text.empty";
    public const string LocaleNotRequired = "translation.locale_not_required";
    public const string TranslationNotFound = "translation.not_found";
    public const string TranslationNotDraft = "translation.not_draft";
    public const string TranslationNotStale = "translation.not_stale";
    public const string ValidationBlocked = "translation.validation_blocked";
}
