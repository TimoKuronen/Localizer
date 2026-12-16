using Localizer.Core.Identity;
using Localizer.Core.Syntax;
using Localizer.Core.Validation;

namespace Localizer.Core.Tests;

public sealed class PlaceholderStructureValidatorTests
{
    private static ParsedMessage ParseComposite(string text)
    {
        var result = new CompositeMessageParser().Parse(text);
        Assert.That(result.Success, Is.True);
        return result.Message!;
    }

    [Test]
    public void Compare_AcceptsMatchingPlaceholderSequence()
    {
        var source = ParseComposite("Score: {0}");
        var translation = ParseComposite("Pisteet: {0}");
        var entryKey = EntryKey.Create("score_label");
        var locale = Locale.Create("fi");

        var diagnostics = PlaceholderStructureValidator.Compare(source, translation, entryKey, locale);

        Assert.That(diagnostics, Is.Empty);
    }

    [TestCase("{0} of {1}", "{1}: {0}")]
    [TestCase("{0} {1} {0}", "{0} {0} {1}")]
    public void Compare_AcceptsReorderedPlaceholders(string source, string translation)
    {
        var diagnostics = PlaceholderStructureValidator.Compare(
            ParseComposite(source),
            ParseComposite(translation),
            EntryKey.Create("progress_label"),
            Locale.Create("fi"));

        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public void Compare_ReportsOneFindingPerPlaceholder()
    {
        var diagnostics = PlaceholderStructureValidator.Compare(
            ParseComposite("{0} {0} {0} {1}"),
            ParseComposite("{1} {1} {2} {2}"),
            EntryKey.Create("progress_label"),
            Locale.Create("fi"));

        Assert.That(diagnostics.Select(diagnostic => diagnostic.Code), Is.EqualTo(new[]
        {
            DiagnosticCodes.SyntaxPlaceholderMissing,
            DiagnosticCodes.SyntaxPlaceholderExtra,
            DiagnosticCodes.SyntaxPlaceholderExtra
        }));
    }

    [Test]
    public void Compare_RejectsRenamedPlaceholderIndex()
    {
        var source = ParseComposite("Items: {0}");
        var translation = ParseComposite("Kohteet: {1}");
        var entryKey = EntryKey.Create("items_label");
        var locale = Locale.Create("fi");

        var diagnostics = PlaceholderStructureValidator.Compare(source, translation, entryKey, locale);

        Assert.That(diagnostics.Select(diagnostic => diagnostic.Code), Is.EqualTo(new[]
        {
            DiagnosticCodes.SyntaxPlaceholderMissing,
            DiagnosticCodes.SyntaxPlaceholderExtra
        }));
    }

    [Test]
    public void Compare_RejectsMissingPlaceholder()
    {
        var source = ParseComposite("{0} and {1}");
        var translation = ParseComposite("vain {0}");
        var entryKey = EntryKey.Create("pair_label");
        var locale = Locale.Create("fi");

        var diagnostics = PlaceholderStructureValidator.Compare(source, translation, entryKey, locale);

        Assert.That(diagnostics.Select(diagnostic => diagnostic.Code), Does.Contain(DiagnosticCodes.SyntaxPlaceholderMissing));
    }

    [Test]
    public void Compare_RejectsExtraPlaceholder()
    {
        var source = ParseComposite("Only {0}");
        var translation = ParseComposite("{0} plus {1}");
        var entryKey = EntryKey.Create("extra_label");
        var locale = Locale.Create("fi");

        var diagnostics = PlaceholderStructureValidator.Compare(source, translation, entryKey, locale);

        Assert.That(diagnostics.Select(diagnostic => diagnostic.Code), Does.Contain(DiagnosticCodes.SyntaxPlaceholderExtra));
    }

    [Test]
    public void Compare_RejectsMultiplicityMismatch()
    {
        var source = ParseComposite("{0} and {0}");
        var translation = ParseComposite("vain {0}");
        var entryKey = EntryKey.Create("repeat_label");
        var locale = Locale.Create("fi");

        var diagnostics = PlaceholderStructureValidator.Compare(source, translation, entryKey, locale);

        Assert.That(diagnostics.Select(diagnostic => diagnostic.Code), Does.Contain(DiagnosticCodes.SyntaxPlaceholderMissing));
    }
}
