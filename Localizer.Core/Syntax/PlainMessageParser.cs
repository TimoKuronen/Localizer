using Localizer.Core.Identity;

namespace Localizer.Core.Syntax;

/// <summary>
/// Parses plain text as one literal segment with no placeholder slots.
/// Used when an entry uses the plain syntax profile.
/// </summary>
public sealed class PlainMessageParser : IMessageSyntaxParser
{
    public MessageParseResult Parse(
        string text,
        EntryKey? entryKey = null,
        Locale? locale = null)
    {
        var segments = new MessageSegment[] { new LiteralSegment(text) };
        var message = new ParsedMessage(segments, []);
        return MessageParseResult.Succeeded(message);
    }
}
