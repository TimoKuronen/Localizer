using System.Runtime.CompilerServices;
using Localizer.Core.Errors;
using Localizer.Core.Fingerprints;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;
using Localizer.Core.Syntax;

namespace Localizer.Core.Catalogs;

public sealed partial class Catalog
{
    private readonly Dictionary<EntryKey, CatalogEntry> _entries = new();

    private readonly HashSet<string> _keysIgnoringCase = new(StringComparer.OrdinalIgnoreCase);

    // Hashing the inputs dominates status lookups. An edit replaces the entry instance, so only the
    // catalog-wide inputs require clearing.
    private readonly ConditionalWeakTable<CatalogEntry, Fingerprint> _fingerprints = new();

    public Catalog(
        int schemaVersion,
        CatalogId catalogId,
        Locale sourceLocale,
        IReadOnlyList<Locale> requiredLocales,
        MessageSyntaxProfile defaultSyntaxProfile)
    {
        if (schemaVersion <= 0)
        {
            throw new DomainValidationException(
                DomainErrorCodes.SchemaVersionInvalid,
                "Schema version must be a positive integer.");
        }

        if (requiredLocales.Count == 0)
        {
            throw new DomainValidationException(
                DomainErrorCodes.RequiredLocalesEmpty,
                "At least one required locale must be configured.");
        }

        ValidateRequiredLocales(sourceLocale, requiredLocales);

        SchemaVersion = schemaVersion;
        CatalogId = catalogId;
        SourceLocale = sourceLocale;
        RequiredLocales = requiredLocales.ToList();
        DefaultSyntaxProfile = defaultSyntaxProfile;
    }

    public int SchemaVersion { get; }

    public CatalogId CatalogId { get; }

    public Locale SourceLocale { get; private set; }

    public IReadOnlyList<Locale> RequiredLocales { get; private set; }

    public MessageSyntaxProfile DefaultSyntaxProfile { get; private set; }

    /// <summary>
    /// Free-text description of the product, audience and tone given to translation drafting.
    /// Not part of any entry fingerprint.
    /// </summary>
    public string? ProjectContext { get; private set; }

    /// <summary>
    /// Free-text term list given to translation drafting, one preferred translation per line.
    /// Not part of any entry fingerprint.
    /// </summary>
    public string? Glossary { get; private set; }

    public IReadOnlyDictionary<EntryKey, CatalogEntry> Entries => _entries;

    public void AddEntry(CatalogEntry entry)
    {
        if (_entries.ContainsKey(entry.Key))
        {
            throw new DomainValidationException(
                EntryKeyRules.DuplicateKeyCode,
                $"An entry with key '{entry.Key.Value}' already exists.");
        }

        EnsureNoCaseInsensitiveCollision(entry.Key);
        ValidateEntryText(entry);
        ValidateTranslations(entry);

        _entries.Add(entry.Key, entry);
        _keysIgnoringCase.Add(entry.Key.Value);
    }

    public void ReplaceEntry(CatalogEntry entry)
    {
        if (!_entries.TryGetValue(entry.Key, out var previous))
        {
            throw new DomainValidationException(
                DomainErrorCodes.EntryNotFound,
                $"No entry with key '{entry.Key.Value}' exists.");
        }

        ValidateEntryText(entry);
        ValidateTranslations(entry);
        EnsureNewApprovalsAreValid(previous, entry);

        _entries[entry.Key] = entry;
    }

    public void RemoveEntry(EntryKey key)
    {
        if (!_entries.Remove(key))
        {
            throw new DomainValidationException(
                DomainErrorCodes.EntryNotFound,
                $"No entry with key '{key.Value}' exists.");
        }

        _keysIgnoringCase.Remove(key.Value);
    }

    public void ConfigureLocales(Locale sourceLocale, IReadOnlyList<Locale> requiredLocales)
    {
        if (requiredLocales.Count == 0)
        {
            throw new DomainValidationException(
                DomainErrorCodes.RequiredLocalesEmpty,
                "At least one required locale must be configured.");
        }

        ValidateRequiredLocales(sourceLocale, requiredLocales);

        SourceLocale = sourceLocale;
        RequiredLocales = requiredLocales.ToList();
        _fingerprints.Clear();
    }

    public void SetDefaultSyntaxProfile(MessageSyntaxProfile defaultSyntaxProfile)
    {
        DefaultSyntaxProfile = defaultSyntaxProfile;
        _fingerprints.Clear();
    }

    public void SetDraftGuidance(string? projectContext, string? glossary)
    {
        ProjectContext = NormalizeGuidance(projectContext);
        Glossary = NormalizeGuidance(glossary);
    }

    public Fingerprint GetCurrentFingerprint(CatalogEntry entry) =>
        _fingerprints.GetValue(entry, ComputeFingerprint);

    public MessageSyntaxProfile GetEffectiveSyntaxProfile(CatalogEntry entry) =>
        entry.SyntaxProfileOverride ?? DefaultSyntaxProfile;

    public TranslationEffectiveStatus GetEffectiveStatus(CatalogEntry entry, Locale targetLocale)
    {
        entry.Translations.TryGetValue(targetLocale, out var translation);
        var currentFingerprint = GetCurrentFingerprint(entry);
        return TranslationStatusCalculator.GetEffectiveStatus(translation, currentFingerprint);
    }

    private Fingerprint ComputeFingerprint(CatalogEntry entry) =>
        FingerprintCanonicalization.ComputeForEntry(entry, SourceLocale, DefaultSyntaxProfile);

    // Runs after the exact duplicate check, so a hit differs from the key in case only.
    private void EnsureNoCaseInsensitiveCollision(EntryKey key)
    {
        if (_keysIgnoringCase.TryGetValue(key.Value, out var existing))
        {
            throw new DomainValidationException(
                EntryKeyRules.CaseInsensitiveCollisionCode,
                $"Entry key '{key.Value}' collides case-insensitively with '{existing}'.");
        }
    }

    private static string? NormalizeGuidance(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void ValidateRequiredLocales(Locale sourceLocale, IReadOnlyList<Locale> requiredLocales)
    {
        if (requiredLocales.Any(locale => locale.Value.Equals(sourceLocale.Value, StringComparison.Ordinal)))
        {
            throw new DomainValidationException(
                DomainErrorCodes.RequiredLocalesIncludeSource,
                "The source locale cannot also be listed as a required target locale.");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var locale in requiredLocales)
        {
            if (!seen.Add(locale.Value))
            {
                throw new DomainValidationException(
                    DomainErrorCodes.RequiredLocalesDuplicate,
                    $"Required locale '{locale.Value}' is listed more than once.");
            }
        }
    }

    private static void ValidateEntryText(CatalogEntry entry)
    {
        if (!entry.AllowEmptyText && string.IsNullOrEmpty(entry.SourceText))
        {
            throw new DomainValidationException(
                DomainErrorCodes.EntrySourceTextEmpty,
                $"Entry '{entry.Key.Value}' cannot have empty source text unless allow-empty is enabled.");
        }
    }

    private static void ValidateTranslations(CatalogEntry entry)
    {
        foreach (var translation in entry.Translations.Values)
        {
            if (!entry.AllowEmptyText && string.IsNullOrEmpty(translation.Text))
            {
                throw new DomainValidationException(
                    DomainErrorCodes.TranslationTextEmpty,
                    $"Translation for entry '{entry.Key.Value}' cannot have empty text unless allow-empty is enabled.");
            }
        }
    }
}
