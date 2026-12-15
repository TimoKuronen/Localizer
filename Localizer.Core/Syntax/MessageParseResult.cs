using Localizer.Core.Validation;

namespace Localizer.Core.Syntax;

/// <summary>
/// Wraps a parse attempt with success status and any syntax diagnostics found along the way.
/// A failed parse still returns diagnostics but does not expose a usable parsed message.
/// </summary>
public sealed class MessageParseResult
{
    private MessageParseResult(
        bool success,
        ParsedMessage? message,
        IReadOnlyList<ValidationDiagnostic> diagnostics)
    {
        Success = success;
        Message = message;
        Diagnostics = diagnostics;
    }

    public bool Success { get; }

    public ParsedMessage? Message { get; }

    public IReadOnlyList<ValidationDiagnostic> Diagnostics { get; }

    public static MessageParseResult Succeeded(ParsedMessage message) =>
        new(true, message, []);

    public static MessageParseResult Failed(IReadOnlyList<ValidationDiagnostic> diagnostics) =>
        new(false, null, diagnostics);
}
