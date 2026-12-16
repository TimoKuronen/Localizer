using System.Text;
using System.Text.Json;
using Localizer.Application.Persistence;
using Localizer.Infrastructure.Persistence.Json;

namespace Localizer.Infrastructure.Tests.Persistence;

public sealed class JsonCatalogStoreTests
{
    private readonly JsonCatalogStore _store = new();
    private readonly CatalogJsonMapper _mapper = new();

    [Test]
    public async Task SaveAsyncLoadAsync_RoundTripsCatalog()
    {
        var catalog = CatalogTestData.CreateSampleCatalog();
        var path = CreateTempCatalogPath();

        await _store.SaveAsync(path, catalog);
        var restored = await _store.LoadAsync(path);

        CatalogTestData.AssertCatalogsEquivalent(catalog, restored);
    }

    [Test]
    public async Task SaveAsyncLoadAsync_RoundTripsDraftGuidance()
    {
        var catalog = CatalogTestData.CreateSampleCatalog();
        catalog.SetDraftGuidance("A calm habit app.", "fi: habit = tapa");
        var path = CreateTempCatalogPath();

        await _store.SaveAsync(path, catalog);
        var restored = await _store.LoadAsync(path);

        Assert.That(restored.ProjectContext, Is.EqualTo("A calm habit app."));
        Assert.That(restored.Glossary, Is.EqualTo("fi: habit = tapa"));
    }

    [Test]
    public async Task SaveAsync_OmitsDraftGuidanceWhenUnset()
    {
        var path = CreateTempCatalogPath();

        await _store.SaveAsync(path, CatalogTestData.CreateSampleCatalog());
        var json = await File.ReadAllTextAsync(path);

        Assert.That(json, Does.Not.Contain("projectContext"));
        Assert.That(json, Does.Not.Contain("glossary"));
    }

    [Test]
    public async Task SaveAsync_WritesUtf8WithoutByteOrderMarkAndTrailingNewline()
    {
        var path = CreateTempCatalogPath();
        await _store.SaveAsync(path, CatalogTestData.CreateSampleCatalog());

        var bytes = await File.ReadAllBytesAsync(path);

        Assert.That(bytes.Length, Is.GreaterThan(0));
        Assert.That(bytes[0], Is.Not.EqualTo(0xEF));
        Assert.That(bytes[^1], Is.EqualTo((byte)'\n'));
    }

    [Test]
    public async Task LoadAsync_RejectsByteOrderMark()
    {
        var path = CreateTempCatalogPath();
        var json = JsonSerializer.Serialize(
            _mapper.ToDocument(CatalogTestData.CreateSampleCatalog()),
            CatalogJsonSerializerOptions.Create());
        var jsonBytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(json);
        var bytes = new byte[jsonBytes.Length + 3];
        bytes[0] = 0xEF;
        bytes[1] = 0xBB;
        bytes[2] = 0xBF;
        Array.Copy(jsonBytes, 0, bytes, 3, jsonBytes.Length);
        await File.WriteAllBytesAsync(path, bytes);

        var exception = Assert.ThrowsAsync<CatalogPersistenceException>(() => _store.LoadAsync(path));

        Assert.That(exception!.Code, Is.EqualTo(CatalogPersistenceErrorCodes.ByteOrderMarkPresent));
    }

    [Test]
    public async Task LoadAsync_RejectsMalformedJson()
    {
        var path = CreateTempCatalogPath();
        await File.WriteAllTextAsync(path, "{ not valid json }\n", new UTF8Encoding(false));

        var exception = Assert.ThrowsAsync<CatalogPersistenceException>(() => _store.LoadAsync(path));

        Assert.That(exception!.Code, Is.EqualTo(CatalogPersistenceErrorCodes.Malformed));
    }

    [Test, Explicit("Regenerates the committed golden fixture.")]
    public async Task GenerateGoldenFixture()
    {
        var fixturePath = Path.GetFullPath(Path.Combine(
            TestContext.CurrentContext.TestDirectory,
            "..", "..", "..",
            "Fixtures",
            "sample-catalog.v1.json"));
        Directory.CreateDirectory(Path.GetDirectoryName(fixturePath)!);
        await _store.SaveAsync(fixturePath, CatalogTestData.CreateSampleCatalog());
    }

    [Test]
    public async Task SaveAsync_ProducesGoldenBytes()
    {
        var path = CreateTempCatalogPath();
        await _store.SaveAsync(path, CatalogTestData.CreateSampleCatalog());

        var expectedPath = Path.Combine(
            TestContext.CurrentContext.TestDirectory,
            "Fixtures",
            "sample-catalog.v1.json");
        var expectedBytes = await File.ReadAllBytesAsync(expectedPath);
        var actualBytes = await File.ReadAllBytesAsync(path);

        Assert.That(actualBytes, Is.EqualTo(expectedBytes));
    }

    [Test]
    public async Task LoadAsync_LoadsGoldenFixture()
    {
        var fixturePath = Path.Combine(
            TestContext.CurrentContext.TestDirectory,
            "Fixtures",
            "sample-catalog.v1.json");

        var catalog = await _store.LoadAsync(fixturePath);

        Assert.That(catalog.CatalogId.Value, Is.EqualTo("runner-game"));
        Assert.That(catalog.Entries.Count, Is.EqualTo(2));
    }

    [Test]
    public async Task SaveAsync_DoesNotCorruptExistingCatalogWhenTempWriteFails()
    {
        var path = CreateTempCatalogPath();
        await _store.SaveAsync(path, CatalogTestData.CreateSampleCatalog());
        var originalBytes = await File.ReadAllBytesAsync(path);

        Directory.CreateDirectory(path + ".tmp");

        var exception = Assert.ThrowsAsync<CatalogPersistenceException>(
            () => _store.SaveAsync(path, CatalogTestData.CreateAlternateCatalog()));

        Assert.That(exception!.Code, Is.EqualTo(CatalogPersistenceErrorCodes.IoFailed));
        Assert.That(await File.ReadAllBytesAsync(path), Is.EqualTo(originalBytes));
    }

    private static string CreateTempCatalogPath()
    {
        return Path.Combine(TempDirectory.Create("localizer-tests"), "catalog.json");
    }
}
