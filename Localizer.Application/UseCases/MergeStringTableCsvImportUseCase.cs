using Localizer.Application.Import;
using Localizer.Core.Catalogs;
using Localizer.Core.Errors;
using Localizer.Core.Identity;
using Localizer.Core.Syntax;

namespace Localizer.Application.UseCases;

public sealed record MergeStringTableCsvImportOutcome
{
    public required bool Succeeded { get; init; }

    public required int AddedCount { get; init; }

    public required int UpdatedCount { get; init; }

    public required int UnchangedCount { get; init; }

    public string? ErrorCode { get; init; }

    public string? ErrorMessage { get; init; }
}

/// <summary>
/// Adds new keys and updates the source text and external id of existing keys. Translations are never
/// touched. A row that fails catalog validation aborts the merge and restores every change made before it.
/// </summary>
public sealed class MergeStringTableCsvImportUseCase
{
    public MergeStringTableCsvImportOutcome Execute(Catalog catalog, StringTableCsvDocument document)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(document);

        if (!string.Equals(document.SourceLocale, catalog.SourceLocale.Value, StringComparison.OrdinalIgnoreCase))
        {
            return new MergeStringTableCsvImportOutcome
            {
                Succeeded = false,
                AddedCount = 0,
                UpdatedCount = 0,
                UnchangedCount = 0,
                ErrorCode = UseCaseErrorCodes.ImportLocaleMismatch,
                ErrorMessage =
                    $"CSV source locale '{document.SourceLocale}' does not match catalog source locale '{catalog.SourceLocale.Value}'."
            };
        }

        foreach (var targetLocale in document.TargetLocales)
        {
            if (!catalog.RequiredLocales.Any(locale =>
                    locale.Value.Equals(targetLocale, StringComparison.OrdinalIgnoreCase)))
            {
                return new MergeStringTableCsvImportOutcome
                {
                    Succeeded = false,
                    AddedCount = 0,
                    UpdatedCount = 0,
                    UnchangedCount = 0,
                    ErrorCode = UseCaseErrorCodes.ImportLocaleMismatch,
                    ErrorMessage =
                        $"CSV target locale '{targetLocale}' is not configured as a required locale for this catalog."
                };
            }
        }

        var merge = new CatalogMerge(catalog);
        var unchanged = 0;

        try
        {
            foreach (var row in document.Rows)
            {
                var key = EntryKey.Create(row.Key);

                if (!catalog.Entries.TryGetValue(key, out var existing))
                {
                    merge.Add(CreateEntryFromRow(document.ExternalIdNamespace, row));
                    continue;
                }

                var mergedExternalIds = MergeExternalIds(existing.ExternalIds, document.ExternalIdNamespace, row.ExternalId);
                var syntaxOverride = DetectSyntaxProfileOverride(row.SourceText, existing.SyntaxProfileOverride);
                var sourceChanged = !string.Equals(existing.SourceText, row.SourceText, StringComparison.Ordinal);
                var externalIdChanged = !string.Equals(
                    existing.ExternalIds.Values.GetValueOrDefault(document.ExternalIdNamespace),
                    row.ExternalId,
                    StringComparison.Ordinal);
                var syntaxChanged = existing.SyntaxProfileOverride != syntaxOverride;

                if (!sourceChanged && !externalIdChanged && !syntaxChanged)
                {
                    unchanged++;
                    continue;
                }

                merge.Replace(existing, existing with
                {
                    SourceText = row.SourceText,
                    ExternalIds = mergedExternalIds,
                    SyntaxProfileOverride = syntaxOverride
                });
            }
        }
        catch (DomainValidationException)
        {
            merge.RollBack();
            throw;
        }

        return new MergeStringTableCsvImportOutcome
        {
            Succeeded = true,
            AddedCount = merge.AddedCount,
            UpdatedCount = merge.UpdatedCount,
            UnchangedCount = unchanged
        };
    }

    private static CatalogEntry CreateEntryFromRow(string externalIdNamespace, StringTableCsvRow row) =>
        new()
        {
            Key = EntryKey.Create(row.Key),
            SourceText = row.SourceText,
            Category = InferCategory(row.Key),
            ExternalIds = MergeExternalIds(new ExternalIds(), externalIdNamespace, row.ExternalId),
            SyntaxProfileOverride = DetectSyntaxProfileOverride(row.SourceText, syntaxProfileOverride: null),
            Translations = new Dictionary<Locale, Translation>()
        };

    private static ExternalIds MergeExternalIds(ExternalIds existing, string externalIdNamespace, string externalId)
    {
        if (string.IsNullOrWhiteSpace(externalId))
        {
            return existing;
        }

        var values = new Dictionary<string, string>(existing.Values, StringComparer.Ordinal)
        {
            [externalIdNamespace] = externalId
        };

        return new ExternalIds { Values = values };
    }

    private static string? InferCategory(string key)
    {
        var separatorIndex = key.IndexOf('.');
        return separatorIndex > 0 ? key[..separatorIndex] : null;
    }

    private static MessageSyntaxProfile? DetectSyntaxProfileOverride(
        string sourceText,
        MessageSyntaxProfile? syntaxProfileOverride)
    {
        return SourceSyntaxDetection.DetectOverride(sourceText, syntaxProfileOverride);
    }
}

