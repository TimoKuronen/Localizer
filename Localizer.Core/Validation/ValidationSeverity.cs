namespace Localizer.Core.Validation;

/// <summary>
/// How serious a validation finding is for reviewers and export checks.
/// Errors block approval and export; warnings are reported but do not block.
/// </summary>
public enum ValidationSeverity
{
    Error,
    Warning
}
