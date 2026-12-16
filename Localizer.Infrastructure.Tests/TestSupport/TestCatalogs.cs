using Localizer.Core.Catalogs;
using Localizer.Core.Identity;
using Localizer.Core.Syntax;

namespace Localizer.Infrastructure.Tests;

internal static class TestCatalogs
{
    public static Catalog Create(
        string catalogId,
        string[] locales,
        MessageSyntaxProfile syntax = MessageSyntaxProfile.Composite) =>
        new(
            schemaVersion: 1,
            catalogId: CatalogId.Create(catalogId),
            sourceLocale: Locale.Create("en"),
            requiredLocales: locales.Select(Locale.Create).ToList(),
            defaultSyntaxProfile: syntax);
}
