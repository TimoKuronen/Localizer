using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Core.Identity;
using Localizer.Core.Lifecycle;

namespace Localizer.Application.Tests;

public sealed class SourceSearchUseCaseTests
{
    private readonly FindSourceMatchesUseCase _find = new();
    private readonly MarkForRedraftUseCase _mark = new(new InvalidateTranslationUseCase());

    [TestCase(true, new[] { "a", "b", "e" })]
    [TestCase(false, new[] { "a", "b", "c", "d", "e" })]
    public void Find_IgnoresCaseAndRespectsWholeWord(bool wholeWord, string[] expected)
    {
        var catalog = CreateCatalog(
            ("a", "Save"), ("b", "Do not save."), ("c", "Saved"), ("d", "Autosave"), ("e", "save{0}"), ("f", "Load"));

        var matches = _find.Execute(catalog, " save ", wholeWord);

        Assert.That(matches.Select(match => match.Key), Is.EqualTo(expected));
    }

    [Test]
    public void Find_TreatsTheTermAsLiteralText()
    {
        var catalog = CreateCatalog(("a", "Version (beta)"), ("b", "Version beta"));

        var matches = _find.Execute(catalog, "(beta)", wholeWord: true);

        Assert.That(matches.Select(match => match.Key), Is.EqualTo(new[] { "a" }));
        Assert.That(_find.Execute(catalog, "  ", wholeWord: true), Is.Empty);
    }

    [Test]
    public void Mark_MakesTargetsStaleKeepingTextAndAddsTheGlossaryLineOnce()
    {
        var catalog = CreateCatalog(("a", "Save"));
        catalog.SetDraftGuidance("App", "es: load = cargar");
        var drafted = new SetTranslationDraftUseCase().Execute(
            catalog,
            new SetTranslationDraftRequest { Key = "a", Locale = "es", Text = "Salvar" });
        Assert.That(drafted.Succeeded, Is.True, drafted.ErrorMessage);
        var request = new MarkForRedraftRequest
        {
            Targets = [("a", "es"), ("missing", "es")],
            GlossaryLine = "es: save = guardar"
        };

        var first = _mark.Execute(catalog, request);
        var second = _mark.Execute(catalog, request);

        var entry = catalog.Entries[EntryKey.Create("a")];
        Assert.Multiple(() =>
        {
            Assert.That(first.MarkedCount, Is.EqualTo(1));
            Assert.That(first.FailureMessages, Has.Count.EqualTo(1));
            Assert.That(first.GlossaryChanged, Is.True);
            Assert.That(second.GlossaryChanged, Is.False);
            Assert.That(catalog.Glossary, Is.EqualTo("es: load = cargar\nes: save = guardar"));
            Assert.That(catalog.ProjectContext, Is.EqualTo("App"));
            Assert.That(
                catalog.GetEffectiveStatus(entry, Locale.Create("es")),
                Is.EqualTo(TranslationEffectiveStatus.Stale));
            Assert.That(entry.Translations[Locale.Create("es")].Text, Is.EqualTo("Salvar"));
        });
    }

    private static Catalog CreateCatalog(params (string Key, string Source)[] entries)
    {
        var catalog = new CreateCatalogUseCase().Execute(new CreateCatalogRequest
        {
            CatalogId = "catalog",
            SourceLocale = "en",
            RequiredLocales = ["es"]
        }).Value!;
        foreach (var (key, source) in entries)
        {
            var added = new AddCatalogEntryUseCase().Execute(
                catalog,
                new AddCatalogEntryRequest { Key = key, SourceText = source });
            Assert.That(added.Succeeded, Is.True, added.ErrorMessage);
        }

        return catalog;
    }
}
