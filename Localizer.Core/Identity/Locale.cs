using Localizer.Core.Errors;

namespace Localizer.Core.Identity;

/// <summary>
/// A language tag in canonical casing. A tag is a language subtag of 2 to 8 ASCII letters, or the
/// private use marker x with at least one subtag, followed by subtags of 1 to 8 ASCII letters or digits.
/// Subtags are not checked against the IANA registry. The value is safe to use as a file name stem.
/// </summary>
public sealed record Locale
{
    private Locale(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Locale Create(string value)
    {
        if (!TryCreate(value, out var locale, out var error))
        {
            throw new DomainValidationException(error!.Code, error.Message);
        }

        return locale!;
    }

    public static bool TryCreate(string value, out Locale? locale, out DomainValidationException? error)
    {
        locale = null;
        error = null;

        var subtags = (value ?? string.Empty)
            .Trim()
            .Replace('_', '-')
            .Split('-', StringSplitOptions.RemoveEmptyEntries);
        if (!IsWellFormed(subtags))
        {
            error = new DomainValidationException(
                DomainErrorCodes.LocaleInvalid,
                $"'{value}' is not a valid locale. Use a BCP 47 tag such as 'en', 'pt-BR' or 'zh-Hant'.");
            return false;
        }

        locale = new Locale(Normalize(subtags));
        return true;
    }

    private static bool IsWellFormed(string[] subtags)
    {
        if (subtags.Length == 0)
        {
            return false;
        }

        var language = subtags[0];
        var hasLanguage = language.Length is >= 2 and <= 8 && language.All(char.IsAsciiLetter);
        var isPrivateUse = language is "x" or "X" && subtags.Length > 1;

        return (hasLanguage || isPrivateUse)
            && subtags.Skip(1).All(subtag => subtag.Length <= 8 && subtag.All(char.IsAsciiLetterOrDigit));
    }

    private static string Normalize(string[] parts)
    {
        parts[0] = parts[0].ToLowerInvariant();

        for (var index = 1; index < parts.Length; index++)
        {
            var part = parts[index];
            if (part.Length == 4 && part.All(char.IsLetter))
            {
                parts[index] = char.ToUpperInvariant(part[0]) + part[1..].ToLowerInvariant();
            }
            else if (part.Length == 2 && part.All(char.IsLetter))
            {
                parts[index] = part.ToUpperInvariant();
            }
            else
            {
                parts[index] = part.ToLowerInvariant();
            }
        }

        return string.Join('-', parts);
    }

    public override string ToString() => Value;
}
