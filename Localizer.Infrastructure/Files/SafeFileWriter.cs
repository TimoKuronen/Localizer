using System.Text;

namespace Localizer.Infrastructure.Files;

/// <summary>
/// Replaces a text file without ever leaving a partial one behind: the text goes to a temporary file
/// beside the target, which then takes the target's place. The temporary file is removed when the write
/// fails or is cancelled. Text is UTF-8 without a byte order mark.
/// </summary>
internal static class SafeFileWriter
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public static async Task WriteTextAsync(string path, string text, CancellationToken cancellationToken)
    {
        var tempPath = Prepare(path);
        try
        {
            await File.WriteAllBytesAsync(tempPath, Utf8.GetBytes(text), cancellationToken).ConfigureAwait(false);
            Replace(tempPath, path);
        }
        catch
        {
            TryDelete(tempPath);
            throw;
        }
    }

    public static void WriteText(string path, string text)
    {
        var tempPath = Prepare(path);
        try
        {
            File.WriteAllBytes(tempPath, Utf8.GetBytes(text));
            Replace(tempPath, path);
        }
        catch
        {
            TryDelete(tempPath);
            throw;
        }
    }

    private static string Prepare(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        return path + ".tmp";
    }

    private static void Replace(string tempPath, string path)
    {
        if (File.Exists(path))
        {
            File.Replace(tempPath, path, destinationBackupFileName: null, ignoreMetadataErrors: true);
        }
        else
        {
            File.Move(tempPath, path);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The original failure matters more than a leftover temporary file.
        }
    }
}
