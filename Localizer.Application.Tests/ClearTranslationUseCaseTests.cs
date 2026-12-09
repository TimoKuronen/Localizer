using Localizer.Application.UseCases;
using Localizer.Core.Identity;

namespace Localizer.Application.Tests;

public sealed class ClearTranslationUseCaseTests
{
    [Test]
    public void Clear_RemovesTheTranslation()
    {
        var catalog = TestCatalogs.CreatePlain();
        Add(catalog, "a");
        Draft(catalog, "a", "es", "Hola");

        var result = new ClearTranslationUseCase().Execute(
            catalog,
            new ClearTranslationRequest { Key = "a", Locale = "es" });

        Assert.That(result.Succeeded, Is.True);
        Assert.That(catalog.Entries[EntryKey.Create("a")].Translations, Is.Empty);
    }

    [Test]
    public void Clear_OfAnAbsentTranslation_Succeeds()
    {
        var catalog = TestCatalogs.CreatePlain();
        Add(catalog, "a");

        var result = new ClearTranslationUseCase().Execute(
            catalog,
            new ClearTranslationRequest { Key = "a", Locale = "es" });

        Assert.That(result.Succeeded, Is.True);
    }

    [Test]
    public void Clear_OfAnUnknownEntry_Fails()
    {
        var catalog = TestCatalogs.CreatePlain();

        var result = new ClearTranslationUseCase().Execute(
            catalog,
            new ClearTranslationRequest { Key = "missing", Locale = "es" });

        Assert.That(result.ErrorCode, Is.EqualTo(UseCaseErrorCodes.EntryNotFound));
    }

    private static void Add(Core.Catalogs.Catalog catalog, string key) =>
        Assert.That(
            new AddCatalogEntryUseCase().Execute(catalog, new AddCatalogEntryRequest { Key = key, SourceText = "Start" }).Succeeded,
            Is.True);

    private static void Draft(Core.Catalogs.Catalog catalog, string key, string locale, string text) =>
        Assert.That(
            new SetTranslationDraftUseCase().Execute(
                catalog,
                new SetTranslationDraftRequest { Key = key, Locale = locale, Text = text }).Succeeded,
            Is.True);
}
