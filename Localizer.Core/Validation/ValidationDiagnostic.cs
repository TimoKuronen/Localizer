using Localizer.Core.Identity;

namespace Localizer.Core.Validation;

/// <summary>
/// One validation finding with a stable code, message, and optional entry, locale, and location.
/// Findings are read-only reports; they never change catalog content by themselves.
/// </summary>
public sealed record ValidationDiagnostic(
    string Code,
    ValidationSeverity Severity,
    string Message,
    EntryKey? EntryKey = null,
    Locale? Locale = null,
    ValidationLocation? Location = null);
