using Localizer.Core.Catalogs;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;
using Localizer.Core.Syntax;

namespace Localizer.Core.Tests;

internal static class TestCatalogs
{
    public static Catalog Create(
        string[] locales,
        MessageSyntaxProfile syntax = MessageSyntaxProfile.Composite) =>
        new(
            schemaVersion: 1,
            catalogId: CatalogId.Create("runner-game"),
            sourceLocale: Locale.Create("en"),
            requiredLocales: locales.Select(Locale.Create).ToList(),
            defaultSyntaxProfile: syntax);

    public static Translation Translation(
        Catalog catalog,
        CatalogEntry entry,
        string text,
        TranslationState state = TranslationState.Draft) =>
        new()
        {
            Text = text,
            State = state,
            BasedOnFingerprint = catalog.GetCurrentFingerprint(entry),
            Provenance = new TranslationProvenance { Origin = TranslationOrigin.Human }
        };
}
