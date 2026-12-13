using Avalonia.Controls;

namespace Localizer.Desktop.Services;

/// <summary>
/// The window that pickers and dialogs open over, attached once it exists.
/// </summary>
public sealed class DialogOwner
{
    private Window? _window;

    public Window Window =>
        _window ?? throw new InvalidOperationException("Dialogs are not attached to a window.");

    public void Attach(Window window) =>
        _window = window ?? throw new ArgumentNullException(nameof(window));
}
