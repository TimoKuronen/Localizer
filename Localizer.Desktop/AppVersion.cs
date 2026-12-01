namespace Localizer.Desktop;

/// <summary>
/// The major.minor.patch version the application was built with.
/// </summary>
public static class AppVersion
{
    public static string Current { get; } =
        typeof(AppVersion).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    public static string ProductName { get; } = $"Localizer {Current}";
}
