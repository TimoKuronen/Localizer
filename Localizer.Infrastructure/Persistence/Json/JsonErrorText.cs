using System.Text.Json;

namespace Localizer.Infrastructure.Persistence.Json;

/// <summary>
/// Describes where a JSON document could not be read. The serializer's own message names .NET types.
/// </summary>
internal static class JsonErrorText
{
    public static string Describe(JsonException exception)
    {
        var path = string.IsNullOrEmpty(exception.Path) ? "$" : exception.Path;
        return exception.LineNumber is { } line
            ? $"invalid content at {path}, line {line + 1}."
            : $"invalid content at {path}.";
    }
}
