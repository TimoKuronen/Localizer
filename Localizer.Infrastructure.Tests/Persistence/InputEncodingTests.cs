using Localizer.Application.Persistence;
using Localizer.Infrastructure.Import;
using Localizer.Infrastructure.Persistence.Json;

namespace Localizer.Infrastructure.Tests.Persistence;

public sealed class InputEncodingTests
{
    private static readonly byte[] InvalidUtf8 = [0x7B, 0x22, 0xC3, 0x28, 0x22, 0x7D];

    [Test]
    public void Catalog_WithInvalidUtf8_IsRejected()
    {
        var path = Write("catalog.json", InvalidUtf8);

        var exception = Assert.ThrowsAsync<CatalogPersistenceException>(() => new JsonCatalogStore().LoadAsync(path));

        Assert.That(exception!.Message, Does.Contain("UTF-8"));
    }

    [Test]
    public void SourceStrings_WithInvalidUtf8_AreRejected()
    {
        var path = Write("source.json", InvalidUtf8);

        var exception = Assert.ThrowsAsync<CatalogPersistenceException>(
            () => new SourceStringsJsonReader().ReadAsync(path));

        Assert.That(exception!.Message, Does.Contain("UTF-8"));
    }

    [Test]
    public void Csv_WithInvalidUtf8_IsRejected()
    {
        var path = Write("strings.csv", [0x4B, 0x65, 0x79, 0x2C, 0xC3, 0x28, 0x0A]);

        var exception = Assert.ThrowsAsync<CatalogPersistenceException>(
            () => new UnityCsvReader().ReadAsync(path, "en"));

        Assert.That(exception!.Message, Does.Contain("UTF-8"));
    }

    [Test]
    public void Settings_WithInvalidUtf8_AreReportedAsSettingsFailure()
    {
        var path = Write("draft-model.json", InvalidUtf8);

        Assert.ThrowsAsync<SettingsStoreException>(() => new JsonDraftModelPreferenceStore(path).GetAsync());
    }

    [Test]
    public void Catalog_WithTranslationLocalesThatNormalizeToOneTag_IsRejected()
    {
        var path = Write(
            "catalog.json",
            System.Text.Encoding.UTF8.GetBytes(
                """
                {"schemaVersion":1,"catalogId":"demo","sourceLocale":"en","requiredLocales":["pt-BR"],"defaultSyntaxProfile":"plain",
                 "entries":[{"key":"a","sourceText":"x","translations":{
                   "pt-br":{"text":"um","state":"draft","origin":"human","basedOnFingerprint":"sha256:0000000000000000000000000000000000000000000000000000000000000000"},
                   "pt-BR":{"text":"dois","state":"draft","origin":"human","basedOnFingerprint":"sha256:0000000000000000000000000000000000000000000000000000000000000000"}}}]}
                """));

        var exception = Assert.ThrowsAsync<CatalogPersistenceException>(() => new JsonCatalogStore().LoadAsync(path));

        Assert.That(exception!.Code, Is.EqualTo(CatalogPersistenceErrorCodes.MapFailed), exception.Message);
        Assert.That(exception.Message, Does.Contain("more than one translation"));
    }

    private static string Write(string name, byte[] bytes)
    {
        var path = Path.Combine(TempDirectory.Create("localizer-tests"), name);
        File.WriteAllBytes(path, bytes);
        return path;
    }
}
