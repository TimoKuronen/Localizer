using Localizer.Core.Catalogs;
using Localizer.Core.Identity;

namespace Localizer.Application.UseCases;

public sealed record ClearTranslationRequest
{
    public required string Key { get; init; }

    public required string Locale { get; init; }
}

/// <summary>
/// Removes a translation so the locale is Missing again. An absent translation stays absent.
/// </summary>
public sealed class ClearTranslationUseCase
{
    public UseCaseResult Execute(Catalog catalog, ClearTranslationRequest request)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(request);

        return DomainGuard.Try(() =>
        {
            var key = EntryKey.Create(request.Key);
            var locale = Locale.Create(request.Locale);

            if (!catalog.Entries.TryGetValue(key, out var existing))
            {
                throw new Core.Errors.DomainValidationException(
                    UseCaseErrorCodes.EntryNotFound,
                    $"No entry with key '{request.Key}' exists.");
            }

            if (!existing.Translations.ContainsKey(locale))
            {
                return;
            }

            var translations = new Dictionary<Locale, Translation>(existing.Translations);
            translations.Remove(locale);
            catalog.ReplaceEntry(existing with { Translations = translations });
        });
    }
}
