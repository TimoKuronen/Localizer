using Localizer.Application.Import;
using Localizer.Application.UseCases;
using Localizer.Core.Catalogs;
using Localizer.Core.Identity;

namespace Localizer.Application.Tests;

public sealed class MergeStringTableCsvImportUseCaseTests
{
    [TestCase("z.bad", "")]
    [TestCase("z bad", "Text")]
    [TestCase("A.EXISTING", "Text")]
    public async Task Import_InvalidRow_FailsAndRestoresTheCatalog(string badKey, string badSource)
    {
        var catalog = TestCatalogs.CreatePlain();
        var existing = new CatalogEntry { Key = EntryKey.Create("a.existing"), SourceText = "Before" };
        catalog.AddEntry(existing);
        var reader = new FixedReader(
            Row("a.existing", "After"),
            Row("b.new", "New"),
            Row(badKey, badSource));

        var outcome = await new ImportStringTableCsvUseCase(reader, new MergeStringTableCsvImportUseCase())
            .ExecuteAsync(catalog, "table.csv");

        Assert.Multiple(() =>
        {
            Assert.That(outcome.Result.Succeeded, Is.False);
            Assert.That(outcome.Result.ErrorCode, Is.Not.Null.And.Not.Empty);
            Assert.That(outcome.Result.ErrorMessage, Is.Not.Null.And.Not.Empty);
            Assert.That(outcome.MergeOutcome.AddedCount, Is.Zero);
            Assert.That(catalog.Entries.Values, Is.EqualTo(new[] { existing }));
        });
    }

    private static StringTableCsvRow Row(string key, string sourceText) =>
        new() { Key = key, ExternalId = "1", SourceText = sourceText };

    private sealed class FixedReader(params StringTableCsvRow[] rows) : IStringTableCsvReader
    {
        public Task<StringTableCsvDocument> ReadAsync(
            string path,
            string sourceLocale,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new StringTableCsvDocument
            {
                ExternalIdNamespace = "test",
                SourceLocale = sourceLocale,
                TargetLocales = [],
                Rows = rows
            });
    }
}
