using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Localizer.Desktop.Composition;
using Localizer.Desktop.Views;

namespace Localizer.Desktop;

public partial class App : Avalonia.Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var (mainViewModel, dialogOwner) = AppComposition.Create();
            var mainWindow = new MainWindow
            {
                DataContext = mainViewModel
            };

            dialogOwner.Attach(mainWindow);
            desktop.MainWindow = mainWindow;

            // Waits for Opened because a failed open reports through a dialog owned by the window.
            var startupCatalogPath = desktop.Args?.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(startupCatalogPath))
            {
                mainWindow.Opened += async (_, _) =>
                    await mainViewModel.Commands.OpenCatalogFileAsync(startupCatalogPath).ConfigureAwait(true);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}
