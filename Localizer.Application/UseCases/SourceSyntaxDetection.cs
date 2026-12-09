using System.Text.RegularExpressions;
using Localizer.Core.Syntax;

namespace Localizer.Application.UseCases;

/// <summary>
/// Selects the composite profile for imported source text that contains an indexed placeholder.
/// Works on tokens instead of a full parse, so that text with a placeholder and a syntax error
/// still becomes composite and the error is reported.
/// </summary>
internal static partial class SourceSyntaxDetection
{
    public static MessageSyntaxProfile? DetectOverride(
        string sourceText,
        MessageSyntaxProfile? existingOverride)
    {
        if (existingOverride is not null)
        {
            return existingOverride;
        }

        return BraceTokenPattern().Matches(sourceText).Any(token => token.Groups["placeholder"].Success)
            ? MessageSyntaxProfile.Composite
            : null;
    }

    // Escaped pairs are consumed first, so the braces of "{{0}}" never read as a placeholder.
    [GeneratedRegex(@"\{\{|\}\}|(?<placeholder>\{[0-9]+(?::[^{}]*)?\})", RegexOptions.CultureInvariant)]
    private static partial Regex BraceTokenPattern();
}
