namespace Localizer.Core.Validation;

/// <summary>
/// Points to the part of a string where a validation finding applies.
/// Uses a character offset and length so diagnostics can highlight the exact span.
/// </summary>
public sealed record ValidationLocation(int StartOffset, int Length);
