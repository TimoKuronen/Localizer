using Localizer.Core.Identity;

namespace Localizer.Core.Syntax;

/// <summary>
/// Contract for parsing source or translation text according to a message syntax profile.
/// Parsers are read-only and report structural problems as validation diagnostics.
/// </summary>
public interface IMessageSyntaxParser
{
    MessageParseResult Parse(
        string text,
        EntryKey? entryKey = null,
        Locale? locale = null);
}
