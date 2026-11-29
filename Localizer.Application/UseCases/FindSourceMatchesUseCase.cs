using System.Text.RegularExpressions;
using Localizer.Core.Catalogs;

namespace Localizer.Application.UseCases;

/// <summary>
/// Finds entries whose source text contains a term, ignoring case, and lists each required locale of
/// every hit in key and locale order. A whole-word search rejects hits that continue into a letter,
/// digit or underscore on either side.
/// </summary>
public sealed class FindSourceMatchesUseCase
{
    private const string WordCharacter = @"[\p{L}\p{M}\p{Nd}_]";

    public IReadOnlyList<SourceMatch> Execute(Catalog catalog, string term, bool wholeWord)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        if (string.IsNullOrWhiteSpace(term))
        {
            return [];
        }

        var literal = Regex.Escape(term.Trim());
        var pattern = new Regex(
            wholeWord ? $"(?<!{WordCharacter}){literal}(?!{WordCharacter})" : literal,
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var locales = catalog.RequiredLocales.OrderBy(locale => locale.Value, StringComparer.Ordinal).ToList();

        return catalog.Entries.Values
            .Where(entry => pattern.IsMatch(entry.SourceText))
            .OrderBy(entry => entry.Key.Value, StringComparer.Ordinal)
            .SelectMany(entry => locales.Select(locale => new SourceMatch
            {
                Key = entry.Key.Value,
                SourceText = entry.SourceText,
                Locale = locale.Value,
                Status = catalog.GetEffectiveStatus(entry, locale),
                Translation = entry.Translations.GetValueOrDefault(locale)?.Text
            }))
            .ToList();
    }
}
