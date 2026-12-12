using System.Text;
using Localizer.Application.Persistence;

namespace Localizer.Infrastructure.Files;

/// <summary>
/// Reads a text file that must be UTF-8 without a byte order mark. A file that is not is rejected rather than
/// decoded with replacement characters.
/// </summary>
internal static class StrictTextFile
{
    private static readonly UTF8Encoding StrictUtf8 =
        new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <param name="description">Names the file in the message, such as "Catalog JSON".</param>
    /// <exception cref="CatalogPersistenceException">The file has a byte order mark or is not valid UTF-8.</exception>
    public static async Task<string> ReadAllTextAsync(
        string path,
        string description,
        CancellationToken cancellationToken)
    {
        var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);

        if (bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble))
        {
            throw new CatalogPersistenceException(
                CatalogPersistenceErrorCodes.ByteOrderMarkPresent,
                $"{description} must be UTF-8 without a byte order mark.");
        }

        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException exception)
        {
            throw new CatalogPersistenceException(
                CatalogPersistenceErrorCodes.Malformed,
                $"{description} is not valid UTF-8.",
                exception);
        }
    }
}
