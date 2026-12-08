using System.Text;
using Localizer.Application.Persistence;
using Localizer.Infrastructure.Persistence.Json;

namespace Localizer.Infrastructure.Tests.Persistence;

public sealed class JsonDraftModelPreferenceStoreTests
{
    [Test]
    public async Task GetAsync_ReturnsNullWhenFileIsMissing()
    {
        var store = new JsonDraftModelPreferenceStore(CreateTempSettingsPath());

        Assert.That(await store.GetAsync(), Is.Null);
    }

    [Test]
    public async Task SaveAsync_GetAsync_RoundTripsModelName()
    {
        var store = new JsonDraftModelPreferenceStore(CreateTempSettingsPath());

        await store.SaveAsync("qwen3.5:4b");

        Assert.That(await store.GetAsync(), Is.EqualTo("qwen3.5:4b"));
    }

    [Test]
    public async Task SaveAsync_NullClearsThePreference()
    {
        var store = new JsonDraftModelPreferenceStore(CreateTempSettingsPath());
        await store.SaveAsync("qwen3.5:4b");

        await store.SaveAsync(null);

        Assert.That(await store.GetAsync(), Is.Null);
    }

    [Test]
    public async Task SaveAsync_WritesUtf8WithoutByteOrderMarkAndTrailingNewline()
    {
        var path = CreateTempSettingsPath();

        await new JsonDraftModelPreferenceStore(path).SaveAsync("mistral:latest");

        var bytes = await File.ReadAllBytesAsync(path);
        Assert.That(bytes.Take(3), Is.Not.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }));
        Assert.That(Encoding.UTF8.GetString(bytes), Does.EndWith("\n"));
    }

    [Test]
    public async Task GetAsync_RejectsByteOrderMark()
    {
        var path = CreateTempSettingsPath();
        await File.WriteAllBytesAsync(path, [0xEF, 0xBB, 0xBF, (byte)'{', (byte)'}']);

        Assert.That(
            async () => await new JsonDraftModelPreferenceStore(path).GetAsync(),
            Throws.TypeOf<SettingsStoreException>());
    }

    [Test]
    public async Task DamagedFile_IsReportedAndReplacedByTheNextSave()
    {
        var path = CreateTempSettingsPath();
        await File.WriteAllTextAsync(path, "{ broken");
        var store = new JsonDraftModelPreferenceStore(path);

        var error = Assert.ThrowsAsync<SettingsStoreException>(() => store.GetAsync());
        await store.SaveAsync("mistral:latest");

        Assert.That(error!.Message, Does.Contain(path));
        Assert.That(await store.GetAsync(), Is.EqualTo("mistral:latest"));
    }

    [Test]
    public void SaveAsync_ReportsAnUnwritableFile()
    {
        var path = CreateTempSettingsPath();
        Directory.CreateDirectory(path + ".tmp");

        Assert.ThrowsAsync<SettingsStoreException>(() => new JsonDraftModelPreferenceStore(path).SaveAsync("model"));
    }

    private static string CreateTempSettingsPath()
    {
        return Path.Combine(TempDirectory.Create("localizer-draft-model-tests"), "draft-model.json");
    }
}
