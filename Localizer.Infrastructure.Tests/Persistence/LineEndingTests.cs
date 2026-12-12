using Localizer.Application.Export;
using Localizer.Application.Project;
using Localizer.Infrastructure.Export;
using Localizer.Infrastructure.Persistence.Json;

namespace Localizer.Infrastructure.Tests.Persistence;

public sealed class LineEndingTests
{
    [Test]
    public Task Catalog_UsesLineFeeds() =>
        AssertLineFeedsAsync(path => new JsonCatalogStore().SaveAsync(path, CatalogTestData.CreateSampleCatalog()));

    [Test]
    public Task StringTableCsv_UsesLineFeeds() =>
        AssertLineFeedsAsync(path =>
        {
            var catalog = CatalogTestData.CreateSampleCatalog();
            return new UnityCsvExporter().ExportAsync(path, catalog, ApprovedLocaleTexts.From(catalog));
        });

    [Test]
    public Task DraftModelSettings_UseLineFeeds() =>
        AssertLineFeedsAsync(path => new JsonDraftModelPreferenceStore(path).SaveAsync("test-model"));

    [Test]
    public Task ProjectFolderSettings_UseLineFeeds() =>
        AssertLineFeedsAsync(path => new JsonProjectFolderSettingsStore(path).SaveAsync(new ProjectFolderBinding
        {
            CatalogId = "demo",
            FolderPath = "project",
            ImportFileName = "in.csv",
            ExportFileName = "out.csv"
        }));

    private static async Task AssertLineFeedsAsync(Func<string, Task> writeAsync)
    {
        var path = Path.Combine(TempDirectory.Create("localizer-tests"), "output.txt");

        await writeAsync(path);

        var text = await File.ReadAllTextAsync(path);
        Assert.That(text, Does.Contain("\n").And.Not.Contain("\r"));
    }
}
