using Localizer.Core.Identity;
using Localizer.Core.Syntax;
using Localizer.Core.Validation;

namespace Localizer.Core.Tests;

public sealed class CompositeMessageParserTests
{
    private static CompositeMessageParser CreateParser() => new();

    [Test]
    public void Parse_AcceptsIndexedPlaceholder()
    {
        var result = CreateParser().Parse("Score: {0}");

        Assert.That(result.Success, Is.True);
        Assert.That(result.Message!.PlaceholderIndices, Is.EqualTo(new[] { 0 }));
    }

    [Test]
    public void Parse_AcceptsFormatterOptionsWithoutTreatingThemAsSeparatePlaceholders()
    {
        var result = CreateParser().Parse("Value: {0:N2}");

        Assert.That(result.Success, Is.True);
        Assert.That(result.Message!.PlaceholderIndices, Is.EqualTo(new[] { 0 }));
    }

    [Test]
    public void Parse_AcceptsEscapedBraces()
    {
        var result = CreateParser().Parse("Use {{name}} here, not {0}.");

        Assert.That(result.Success, Is.True);
        Assert.That(result.Message!.PlaceholderIndices, Is.EqualTo(new[] { 0 }));
        var literalText = string.Concat(result.Message.Segments.OfType<LiteralSegment>().Select(segment => segment.Text));
        Assert.That(literalText, Is.EqualTo("Use {name} here, not ."));
    }

    [Test]
    public void Parse_RejectsUnbalancedOpeningBrace()
    {
        var result = CreateParser().Parse("Hello {0");

        Assert.That(result.Success, Is.False);
        Assert.That(result.Diagnostics[0].Code, Is.EqualTo(DiagnosticCodes.SyntaxCompositeUnbalancedBrace));
    }

    [Test]
    public void Parse_RejectsUnexpectedClosingBrace()
    {
        var result = CreateParser().Parse("Hello } there");

        Assert.That(result.Success, Is.False);
        Assert.That(result.Diagnostics[0].Code, Is.EqualTo(DiagnosticCodes.SyntaxCompositeUnexpectedClosingBrace));
    }

    [Test]
    public void Parse_RejectsNamedPlaceholder()
    {
        var result = CreateParser().Parse("Hello {name}");

        Assert.That(result.Success, Is.False);
        Assert.That(result.Diagnostics[0].Code, Is.EqualTo(DiagnosticCodes.SyntaxCompositeNamedPlaceholderUnsupported));
    }

    [Test]
    public void Parse_RejectsEmptyPlaceholder()
    {
        var result = CreateParser().Parse("Hello {}");

        Assert.That(result.Success, Is.False);
        Assert.That(result.Diagnostics[0].Code, Is.EqualTo(DiagnosticCodes.SyntaxCompositeInvalidPlaceholder));
    }

    [TestCase("Hi {0", 3, 2)]
    [TestCase("Hi }", 3, 1)]
    [TestCase("Hi {}", 3, 2)]
    [TestCase("Hi {name}", 3, 6)]
    [TestCase("Hi {0?}", 3, 4)]
    [TestCase("Hi {99999999999}", 3, 13)]
    [TestCase("Hi {\u0661}", 3, 3)]
    public void Parse_EveryErrorNamesItsEntryLocaleAndLocation(string text, int start, int length)
    {
        var key = EntryKey.Create("greeting");
        var locale = Locale.Create("fi");

        var diagnostic = CreateParser().Parse(text, key, locale).Diagnostics.Single();

        Assert.Multiple(() =>
        {
            Assert.That(diagnostic.EntryKey, Is.EqualTo(key));
            Assert.That(diagnostic.Locale, Is.EqualTo(locale));
            Assert.That(diagnostic.Location, Is.EqualTo(new ValidationLocation(start, length)));
        });
    }
}
