using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Core.Identity;
using Localizer.Core.Syntax;

namespace Localizer.Application.Tests;

internal static class TestCatalogs
{
    public static Catalog Create(
        string[]? locales = null,
        MessageSyntaxProfile syntax = MessageSyntaxProfile.Plain) =>
        new(
            schemaVersion: 1,
            catalogId: CatalogId.Create("runner-game"),
            sourceLocale: Locale.Create("en"),
            requiredLocales: (locales ?? ["es"]).Select(Locale.Create).ToList(),
            defaultSyntaxProfile: syntax);

    public static void AddEntry(Catalog catalog, string key, string source)
    {
        var added = new AddCatalogEntryUseCase().Execute(
            catalog,
            new AddCatalogEntryRequest { Key = key, SourceText = source });
        Assert.That(added.Succeeded, Is.True, added.ErrorMessage);
    }

    public static void SetDraft(Catalog catalog, string key, string text, string locale = "es")
    {
        var drafted = new SetTranslationDraftUseCase().Execute(
            catalog,
            new SetTranslationDraftRequest { Key = key, Locale = locale, Text = text });
        Assert.That(drafted.Succeeded, Is.True, drafted.ErrorMessage);
    }

    public static void Approve(Catalog catalog, string key, string locale = "es")
    {
        var approved = new ApproveTranslationUseCase().Execute(
            catalog,
            new ApproveTranslationRequest { Key = key, Locale = locale });
        Assert.That(approved.Succeeded, Is.True, approved.ErrorMessage);
    }

    public static void ApproveText(Catalog catalog, string key, string text, string locale = "es")
    {
        SetDraft(catalog, key, text, locale);
        Approve(catalog, key, locale);
    }
}
