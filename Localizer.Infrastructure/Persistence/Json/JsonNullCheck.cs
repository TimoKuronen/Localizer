using Localizer.Application.Persistence;

namespace Localizer.Infrastructure.Persistence.Json;

/// <summary>
/// Rejects null list elements and map values, which the serializer accepts even when it enforces
/// nullable annotations on properties.
/// </summary>
internal static class JsonNullCheck
{
    public static void RejectNullItems<T>(IEnumerable<T>? items, string itemName, string? entryKey = null)
    {
        if (items?.Any(item => item is null) == true)
        {
            var owner = entryKey is null ? "The document" : $"Entry '{entryKey}'";
            throw new CatalogPersistenceException(
                CatalogPersistenceErrorCodes.Malformed,
                $"{owner} has a null {itemName}.");
        }
    }
}
