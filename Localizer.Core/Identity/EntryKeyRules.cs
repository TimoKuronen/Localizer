namespace Localizer.Core.Identity;

public static class EntryKeyRules
{
    public const string InvalidKeyCode = Errors.DomainErrorCodes.EntryKeyInvalid;
    public const string DuplicateKeyCode = Errors.DomainErrorCodes.EntryKeyDuplicate;
    public const string CaseInsensitiveCollisionCode = Errors.DomainErrorCodes.EntryKeyCaseInsensitiveCollision;

    private static readonly System.Text.RegularExpressions.Regex ValidPattern =
        new(@"\A[A-Za-z0-9._-]+\z", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    public static bool IsValid(string value) =>
        !string.IsNullOrWhiteSpace(value) && ValidPattern.IsMatch(value);
}
