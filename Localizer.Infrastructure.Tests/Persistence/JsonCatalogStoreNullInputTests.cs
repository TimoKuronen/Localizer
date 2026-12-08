using Localizer.Application.Persistence;
using Localizer.Infrastructure.Persistence.Json;

namespace Localizer.Infrastructure.Tests.Persistence;

public sealed class JsonCatalogStoreNullInputTests
{
    [TestCase("null")]
    [TestCase("[null]")]
    [TestCase("""[{"key":null,"sourceText":"x"}]""")]
    [TestCase("""[{"key":"a","sourceText":null}]""")]
    [TestCase("""[{"key":"a","sourceText":null,"allowEmptyText":true}]""")]
    [TestCase("""[{"key":"a","sourceText":"x","context":{"surface":null}}]""")]
    [TestCase("""[{"key":"a","sourceText":"x","externalIds":{"app":null}}]""")]
    [TestCase("""[{"key":"a","sourceText":"x","constraints":{"requiredTerms":[null]}}]""")]
    [TestCase("""[{"key":"a","sourceText":"x","constraints":{"forbiddenTerms":[null]}}]""")]
    [TestCase("""[{"key":"a","sourceText":"x","translations":{"es":null}}]""")]
    [TestCase("""[{"key":"a","sourceText":"x","translations":{"es":{"text":"y","state":"draft","origin":"human","basedOnFingerprint":null}}}]""")]
    public void LoadAsync_RejectsNullEntryValues(string entries) => AssertRejected("[\"es\"]", entries);

    [TestCase("null")]
    [TestCase("[null]")]
    public void LoadAsync_RejectsNullRequiredLocales(string requiredLocales) => AssertRejected(requiredLocales, "[]");

    [Test]
    public void LoadAsync_NamesTheLocationOfANullValue()
    {
        var exception = AssertRejected("[\"es\"]", "null");

        Assert.That(exception.Message, Does.Contain("$.entries, line 1").And.Not.Contain("Dto"));
    }

    private static CatalogPersistenceException AssertRejected(string requiredLocales, string entries)
    {
        var path = Path.Combine(TempDirectory.Create("localizer-tests"), "catalog.json");
        File.WriteAllText(
            path,
            $$"""{"schemaVersion":1,"catalogId":"demo","sourceLocale":"en","requiredLocales":{{requiredLocales}},"defaultSyntaxProfile":"plain","entries":{{entries}}}""");

        var exception = Assert.ThrowsAsync<CatalogPersistenceException>(() => new JsonCatalogStore().LoadAsync(path));

        Assert.That(
            exception!.Code,
            Is.EqualTo(CatalogPersistenceErrorCodes.Malformed));
        return exception;
    }
}
