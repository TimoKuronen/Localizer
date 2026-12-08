using Localizer.Application.Import;
using Localizer.Application.Persistence;
using Localizer.Infrastructure.Import;

namespace Localizer.Infrastructure.Tests.Import;

public sealed class UnityCsvReaderInputTests
{
    private const string Header = "Key,Id,English(en),Spanish(es)\n";

    [TestCase("a,1,\"Hello,\nb,2,Two,\n", "row 2", TestName = "Read_RejectsUnclosedQuote")]
    [TestCase("a,1,One,\nb,2,Hello, world,\n", "row 3", TestName = "Read_RejectsExtraField")]
    [TestCase("a,1,One,\nb,2,Hello\n", "row 3", TestName = "Read_RejectsMissingField")]
    [TestCase("a,1,Say \"hi\" now,\n", "row 2", TestName = "Read_RejectsQuoteInsideUnquotedField")]
    [TestCase("a,1,\"Say \"hi,\n", "row 2", TestName = "Read_RejectsTextAfterClosingQuote")]
    [TestCase("a b,1,One,\n", "'a b'", TestName = "Read_RejectsInvalidKey")]
    public void Read_RejectsDamagedRows(string rows, string expectedMessagePart)
    {
        var exception = Assert.ThrowsAsync<CatalogPersistenceException>(() => ReadAsync(Header + rows));

        Assert.That(exception!.Code, Is.EqualTo(CatalogPersistenceErrorCodes.Malformed));
        Assert.That(exception.Message, Does.Contain(expectedMessagePart));
    }

    [TestCase("\"Hello, world\"", "Hello, world")]
    [TestCase("\"Say \"\"hi\"\" now\"", "Say \"hi\" now")]
    [TestCase("\"One\nTwo\"", "One\nTwo")]
    [TestCase("\"\"", "")]
    [TestCase("\"\"\"\"", "\"")]
    public async Task Read_UnescapesQuotedFields(string field, string expected)
    {
        var document = await ReadAsync($"{Header}a,1,{field},\n");

        Assert.That(document.Rows.Single().SourceText, Is.EqualTo(expected));
    }

    [TestCase("\n")]
    [TestCase("\r\n")]
    public async Task Read_AcceptsEitherLineEndingAndSkipsBlankRows(string newline)
    {
        var csv = string.Join(newline, "Key,Id,English(en),Spanish(es)", "a,1,One,", "", ",,,", "b,2,Two,");

        var document = await ReadAsync(csv);

        Assert.That(document.Rows.Select(row => row.SourceText), Is.EqualTo(new[] { "One", "Two" }));
    }

    [TestCase("Filipino(fil)", "fil")]
    [TestCase("Chinese (Traditional, Taiwan)(zh-Hant-TW)", "zh-Hant-TW")]
    public async Task Read_AcceptsEveryValidLocaleInHeaders(string header, string expectedLocale)
    {
        var document = await ReadAsync($"Key,Id,English(en),\"{header}\"\na,1,One,\n");

        Assert.That(document.TargetLocales, Is.EqualTo(new[] { expectedLocale }));
    }

    [Test]
    public void Read_RejectsInvalidLocaleInHeader()
    {
        var exception = Assert.ThrowsAsync<CatalogPersistenceException>(
            () => ReadAsync("Key,Id,English(en),Other(../x)\na,1,One,\n"));

        Assert.That(exception!.Message, Does.Contain("not a recognized locale column"));
    }

    private static async Task<StringTableCsvDocument> ReadAsync(string csv)
    {
        var path = Path.Combine(TempDirectory.Create("localizer-unity-csv-tests"), "input.csv");
        await File.WriteAllTextAsync(path, csv);
        return await new UnityCsvReader().ReadAsync(path, sourceLocale: "en");
    }
}
