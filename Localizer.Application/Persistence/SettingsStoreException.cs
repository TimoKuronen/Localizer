namespace Localizer.Application.Persistence;

/// <summary>
/// A settings file could not be read or written. The message names the file.
/// </summary>
public sealed class SettingsStoreException : Exception
{
    public SettingsStoreException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
