using Localizer.Core.Catalogs;
using Localizer.Core.Identity;
using Localizer.Core.Validation;

namespace Localizer.Core.Tests;

public sealed class EntryConstraintValidatorTests
{
    private static readonly EntryKey EntryKey = Identity.EntryKey.Create("button_label");
    private static readonly Locale Locale = Identity.Locale.Create("fi");

    [Test]
    public void Validate_CountsCombiningCharactersAsOneGrapheme()
    {
        var text = "e\u0301";
        var constraints = new EntryConstraints { MaxGraphemes = 1 };

        var diagnostics = EntryConstraintValidator.Validate(text, constraints, EntryKey, Locale);

        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public void Validate_RejectsTextThatExceedsGraphemeLimit()
    {
        var constraints = new EntryConstraints { MaxGraphemes = 3 };

        var diagnostics = EntryConstraintValidator.Validate("ABCD", constraints, EntryKey, Locale);

        Assert.That(diagnostics.Single().Code, Is.EqualTo(DiagnosticCodes.ConstraintGraphemeExceeded));
    }

    [Test]
    public void Validate_RejectsTextThatExceedsUtf8ByteLimit()
    {
        var constraints = new EntryConstraints { MaxUtf8Bytes = 3 };

        var diagnostics = EntryConstraintValidator.Validate("Aloita", constraints, EntryKey, Locale);

        Assert.That(diagnostics.Single().Code, Is.EqualTo(DiagnosticCodes.ConstraintUtf8BytesExceeded));
    }

    [Test]
    public void Validate_RejectsTextThatExceedsLineLimit()
    {
        var constraints = new EntryConstraints { MaxLines = 1 };

        var diagnostics = EntryConstraintValidator.Validate("Line one\nLine two", constraints, EntryKey, Locale);

        Assert.That(diagnostics.Single().Code, Is.EqualTo(DiagnosticCodes.ConstraintLinesExceeded));
    }

    [Test]
    public void Validate_RejectsMissingRequiredTerm()
    {
        var constraints = new EntryConstraints { RequiredTerms = ["Steam"] };

        var diagnostics = EntryConstraintValidator.Validate("Buy now", constraints, EntryKey, Locale);

        Assert.That(diagnostics.Single().Code, Is.EqualTo(DiagnosticCodes.ConstraintTermRequiredMissing));
    }

    [Test]
    public void Validate_RejectsForbiddenTerm()
    {
        var constraints = new EntryConstraints { ForbiddenTerms = ["beta"] };

        var diagnostics = EntryConstraintValidator.Validate("beta access", constraints, EntryKey, Locale);

        Assert.That(diagnostics.Single().Code, Is.EqualTo(DiagnosticCodes.ConstraintTermForbiddenPresent));
    }

    [Test]
    public void Validate_ForbiddenTermMatchingIsCaseSensitive()
    {
        var constraints = new EntryConstraints { ForbiddenTerms = ["beta"] };

        var diagnostics = EntryConstraintValidator.Validate("Beta access", constraints, EntryKey, Locale);

        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public void Validate_RequiredTermMatchingIsCaseSensitive()
    {
        var constraints = new EntryConstraints { RequiredTerms = ["Steam"] };

        var diagnostics = EntryConstraintValidator.Validate("Available on steam", constraints, EntryKey, Locale);

        Assert.That(diagnostics.Single().Code, Is.EqualTo(DiagnosticCodes.ConstraintTermRequiredMissing));
    }
}
