using Localizer.Desktop.ViewModels;

namespace Localizer.Desktop.Services;

/// <summary>
/// Windows that only show information.
/// </summary>
public interface IMessageWindows
{
    Task ShowMessageAsync(string title, string message);

    Task ShowReportAsync(string title, string report);

    Task ShowShortcutsAsync(IReadOnlyList<ShortcutInfo> shortcuts);

    Task ShowWorkflowGuideAsync(IReadOnlyList<WorkflowSection> sections);
}
