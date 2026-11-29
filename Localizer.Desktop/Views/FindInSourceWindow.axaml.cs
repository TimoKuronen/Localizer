using Avalonia.Controls;
using Avalonia.Interactivity;
using Localizer.Desktop.ViewModels;

namespace Localizer.Desktop.Views;

public partial class FindInSourceWindow : Window
{
    private FindInSourceViewModel? _viewModel;

    public FindInSourceWindow()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel is not null)
        {
            _viewModel.CloseRequested -= OnCloseRequested;
        }

        _viewModel = DataContext as FindInSourceViewModel;
        if (_viewModel is not null)
        {
            _viewModel.CloseRequested += OnCloseRequested;
        }
    }

    // Focus starts in the search box with any earlier term selected, ready to be replaced.
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        TermBox.Focus();
        TermBox.SelectAll();
    }

    private void OnCloseRequested(object? sender, EventArgs e) => Close();

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
