using Localizer.Core.Identity;
using Localizer.Core.Syntax;

namespace Localizer.Core.Validation;

/// <summary>
/// Compares the placeholders of a source and its translation. Each index must occur equally often in
/// both. Order is free, because word order differs between languages and an index binds its argument
/// regardless of position.
/// </summary>
public static class PlaceholderStructureValidator
{
    public static IReadOnlyList<ValidationDiagnostic> Compare(
        ParsedMessage source,
        ParsedMessage translation,
        EntryKey entryKey,
        Locale locale)
    {
        var sourceCounts = CountByIndex(source);
        var translationCounts = CountByIndex(translation);
        var diagnostics = new List<ValidationDiagnostic>();

        foreach (var index in sourceCounts.Keys.Union(translationCounts.Keys).Order())
        {
            var expected = sourceCounts.GetValueOrDefault(index);
            var actual = translationCounts.GetValueOrDefault(index);
            if (expected == actual)
            {
                continue;
            }

            diagnostics.Add(new ValidationDiagnostic(
                actual < expected ? DiagnosticCodes.SyntaxPlaceholderMissing : DiagnosticCodes.SyntaxPlaceholderExtra,
                ValidationSeverity.Error,
                DescribeDifference(index, expected, actual),
                entryKey,
                locale));
        }

        return diagnostics;
    }

    private static Dictionary<int, int> CountByIndex(ParsedMessage message) =>
        message.PlaceholderIndices.CountBy(index => index).ToDictionary();

    private static string DescribeDifference(int index, int expected, int actual)
    {
        if (actual == 0)
        {
            return $"Translation is missing placeholder {{{index}}}.";
        }

        return expected == 0
            ? $"Translation contains placeholder {{{index}}}, which the source does not have."
            : $"Placeholder {{{index}}} occurs {actual} time(s) in the translation and {expected} time(s) in the source.";
    }
}
