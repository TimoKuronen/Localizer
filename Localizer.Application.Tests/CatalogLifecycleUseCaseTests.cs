using Localizer.Application.Persistence;
using Localizer.Application.UseCases;
using Localizer.Core.Syntax;

namespace Localizer.Application.Tests;

public sealed class CatalogLifecycleUseCaseTests
{
    [Test]
    public void CreateCatalog_SucceedsForValidRequest()
    {
        var result = new CreateCatalogUseCase().Execute(new CreateCatalogRequest
        {
            CatalogId = "runner-game",
            SourceLocale = "en",
            RequiredLocales = ["es"],
            DefaultSyntaxProfile = MessageSyntaxProfile.Plain
        });

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Value!.CatalogId.Value, Is.EqualTo("runner-game"));
        Assert.That(result.Value.SourceLocale.Value, Is.EqualTo("en"));
        Assert.That(result.Value.RequiredLocales.Select(locale => locale.Value), Is.EqualTo(new[] { "es" }));
    }

    [Test]
    public void CreateCatalog_FailsWhenSourceLocaleIsAlsoRequired()
    {
        var result = new CreateCatalogUseCase().Execute(new CreateCatalogRequest
        {
            CatalogId = "runner-game",
            SourceLocale = "en",
            RequiredLocales = ["en"]
        });

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.ErrorCode, Is.EqualTo("catalog.required_locales.includes_source"));
    }

    [Test]
    public async Task OpenAndSaveCatalog_RoundTripThroughStore()
    {
        var store = new InMemoryCatalogStore();
        var catalog = TestCatalogs.Create();
        var save = await new SaveCatalogUseCase(store).ExecuteAsync("mem://runner-game.json", catalog);
        var open = await new OpenCatalogUseCase(store).ExecuteAsync("mem://runner-game.json");

        Assert.That(save.Succeeded, Is.True);
        Assert.That(open.Succeeded, Is.True);
        Assert.That(open.Value, Is.SameAs(catalog));
    }

    [Test]
    public async Task OpenCatalog_FailsWhenStoreReportsMissingFile()
    {
        var result = await new OpenCatalogUseCase(new InMemoryCatalogStore())
            .ExecuteAsync("mem://missing.json");

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.ErrorCode, Is.EqualTo(CatalogPersistenceErrorCodes.IoFailed));
    }

    [Test]
    public void ConfigureCatalogSettings_UpdatesLocalesAndSyntax()
    {
        var catalog = TestCatalogs.Create();
        var result = new ConfigureCatalogSettingsUseCase().Execute(
            catalog,
            new ConfigureCatalogSettingsRequest
            {
                SourceLocale = "en",
                RequiredLocales = ["fi", "es"],
                DefaultSyntaxProfile = MessageSyntaxProfile.Composite
            });

        Assert.That(result.Succeeded, Is.True);
        Assert.That(catalog.RequiredLocales.Select(locale => locale.Value), Is.EqualTo(new[] { "fi", "es" }));
        Assert.That(catalog.DefaultSyntaxProfile, Is.EqualTo(MessageSyntaxProfile.Composite));
    }

    [Test]
    public void ConfigureCatalogSettings_StoresTrimmedDraftGuidanceAndClearsBlank()
    {
        var catalog = TestCatalogs.Create();
        var useCase = new ConfigureCatalogSettingsUseCase();

        useCase.Execute(
            catalog,
            new ConfigureCatalogSettingsRequest
            {
                SourceLocale = "en",
                RequiredLocales = ["es"],
                ProjectContext = "  A calm habit app.  ",
                Glossary = "fi: habit = tapa\n"
            });

        Assert.That(catalog.ProjectContext, Is.EqualTo("A calm habit app."));
        Assert.That(catalog.Glossary, Is.EqualTo("fi: habit = tapa"));

        useCase.Execute(
            catalog,
            new ConfigureCatalogSettingsRequest
            {
                SourceLocale = "en",
                RequiredLocales = ["es"],
                ProjectContext = "   ",
                Glossary = null
            });

        Assert.That(catalog.ProjectContext, Is.Null);
        Assert.That(catalog.Glossary, Is.Null);
    }

}
