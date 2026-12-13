namespace Localizer.Desktop.ViewModels;

/// <summary>
/// Locale identifiers typed into one text box, separated by commas, semicolons or spaces.
/// </summary>
internal static class LocaleList
{
    public static List<string> Split(string text) =>
        text.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
}
