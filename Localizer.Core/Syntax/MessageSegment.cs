namespace Localizer.Core.Syntax;

/// <summary>
/// Parsed pieces of a message string: either literal text or an indexed placeholder slot.
/// Validators compare these segments without requiring translated words to stay identical.
/// </summary>
public abstract record MessageSegment;

public sealed record LiteralSegment(string Text) : MessageSegment;

public sealed record PlaceholderSegment(int Index, string RawFormat) : MessageSegment;
