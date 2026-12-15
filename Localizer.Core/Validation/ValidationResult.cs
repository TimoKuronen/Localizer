namespace Localizer.Core.Validation;

/// <summary>
/// A sorted collection of distinct validation findings returned from a read-only validation pass.
/// A source error is found again for each translation checked against it but is listed once.
/// Callers use HasBlockingErrors to decide whether approval or export may proceed.
/// </summary>
public sealed class ValidationResult
{
    private ValidationResult(IReadOnlyList<ValidationDiagnostic> diagnostics)
    {
        Diagnostics = diagnostics;
    }

    public IReadOnlyList<ValidationDiagnostic> Diagnostics { get; }

    public bool HasBlockingErrors =>
        Diagnostics.Any(diagnostic => diagnostic.Severity == ValidationSeverity.Error);

    public static ValidationResult Empty { get; } = new([]);

    public static ValidationResult FromDiagnostics(IEnumerable<ValidationDiagnostic> diagnostics) =>
        new(ValidationOrdering.Sort(diagnostics.Distinct()));
}
