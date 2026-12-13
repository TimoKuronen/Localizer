using CommunityToolkit.Mvvm.Input;

namespace Localizer.Desktop.ViewModels;

public partial class MainViewModel
{
    [RelayCommand]
    private Task ShowKeyboardShortcutsAsync() =>
        _messages.ShowShortcutsAsync(KeyboardShortcuts.All);

    [RelayCommand]
    private Task ShowWorkflowGuideAsync() =>
        _messages.ShowWorkflowGuideAsync(WorkflowGuide.All);
}
