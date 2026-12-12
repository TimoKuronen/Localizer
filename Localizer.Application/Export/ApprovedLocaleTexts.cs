using Localizer.Core.Catalogs;
using Localizer.Core.Lifecycle;

namespace Localizer.Application.Export;

/// <summary>
/// Selects the text a production export carries: the Approved translations whose fingerprint is current,
/// for each required locale.
/// </summary>
public static class ApprovedLocaleTexts
{
    public static IReadOnlyList<LocaleTexts> From(Catalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return catalog.RequiredLocales
            .Select(locale => new LocaleTexts
            {
                Locale = locale,
                Texts = catalog.Entries.Values
                    .Where(entry => catalog.GetEffectiveStatus(entry, locale) == TranslationEffectiveStatus.Approved)
                    .Select(entry => new KeyValuePair<string, string>(entry.Key.Value, entry.Translations[locale].Text))
                    .ToList()
            })
            .ToList();
    }
}
