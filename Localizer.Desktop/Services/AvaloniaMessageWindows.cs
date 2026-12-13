using Avalonia.Controls;
using Localizer.Desktop.ViewModels;
using Localizer.Desktop.Views;

namespace Localizer.Desktop.Services;

public sealed class AvaloniaMessageWindows : IMessageWindows
{
    private readonly DialogOwner _owner;

    public AvaloniaMessageWindows(DialogOwner owner) =>
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));

    public Task ShowMessageAsync(string title, string message) =>
        ShowAsync(new MessageWindow { Title = title }, new MessageViewModel { Message = message });

    public Task ShowReportAsync(string title, string report) =>
        ShowAsync(new ReportWindow { Title = title }, new MessageViewModel { Message = report });

    public Task ShowShortcutsAsync(IReadOnlyList<ShortcutInfo> shortcuts) =>
        ShowAsync(new ShortcutsWindow(), new ShortcutsViewModel(shortcuts));

    public Task ShowWorkflowGuideAsync(IReadOnlyList<WorkflowSection> sections) =>
        ShowAsync(new WorkflowGuideWindow(), new WorkflowGuideViewModel(sections));

    private Task ShowAsync(Window window, ViewModelBase viewModel)
    {
        window.DataContext = viewModel;
        return window.ShowDialog(_owner.Window);
    }
}
