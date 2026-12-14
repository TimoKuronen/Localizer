using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Localizer.Desktop.ViewModels;

namespace Localizer.Desktop.Views;

public partial class MainWindow : Window
{
    private MainViewModel? _viewModel;
    private IInputElement? _focusBeforeBusy;
    private bool _closeConfirmed;

    public MainWindow()
    {
        InitializeComponent();
    }

    // Closing is cancelled until the view model has settled unsaved changes, then repeated.
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);

        if (_closeConfirmed || _viewModel is not { Document.HasUnsavedChanges: true } viewModel)
        {
            return;
        }

        e.Cancel = true;
        _ = ConfirmCloseAsync(viewModel);
    }

    private async Task ConfirmCloseAsync(MainViewModel viewModel)
    {
        if (await viewModel.Commands.ConfirmCloseAsync().ConfigureAwait(true))
        {
            _closeConfirmed = true;
            Close();
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel is not null)
        {
            _viewModel.Document.ReviewFocusRequested -= OnReviewFocusRequested;
            _viewModel.Review.TranslationEditRequested -= OnTranslationEditRequested;
            _viewModel.Search.TranslationOpenRequested -= OnTranslationOpenRequested;
            _viewModel.Activity.PropertyChanging -= OnViewModelPropertyChanging;
            _viewModel.Activity.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = DataContext as MainViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Document.ReviewFocusRequested += OnReviewFocusRequested;
            _viewModel.Review.TranslationEditRequested += OnTranslationEditRequested;
            _viewModel.Search.TranslationOpenRequested += OnTranslationOpenRequested;
            _viewModel.Activity.PropertyChanging += OnViewModelPropertyChanging;
            _viewModel.Activity.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    // The editor is disabled while busy, which clears focus, so it is captured before that happens.
    private void OnViewModelPropertyChanging(object? sender, PropertyChangingEventArgs e)
    {
        if (e.PropertyName == nameof(ActivityViewModel.IsBusy) && _viewModel?.Activity.IsBusy == false)
        {
            _focusBeforeBusy = FocusManager?.GetFocusedElement();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ActivityViewModel.IsBusy) && _viewModel?.Activity.IsBusy == false)
        {
            Dispatcher.UIThread.Post(RestoreFocusAfterBusy, DispatcherPriority.Loaded);
        }
    }

    private void RestoreFocusAfterBusy()
    {
        if (_focusBeforeBusy is InputElement { IsEffectivelyEnabled: true } element && this.IsVisualAncestorOf(element))
        {
            element.Focus();
        }
        else if (_focusBeforeBusy is not null)
        {
            EntriesGrid.Focus();
        }

        _focusBeforeBusy = null;
    }

    // Keeps F8 on the locale being edited rather than the one highlighted earlier.
    private void OnTranslationTextGotFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: TranslationEditViewModel translation })
        {
            _viewModel?.Document.SelectReviewTarget(translation.Locale);
        }
    }

    private void OnTranslationEditRequested(object? sender, EventArgs e)
    {
        var editing = (FocusManager?.GetFocusedElement() as TextBox)?.DataContext as TranslationEditViewModel;
        if (_viewModel?.Document.Editor.FindEditTarget(editing) is { } target)
        {
            FocusTranslation(target);
        }
    }

    // Posted so the rows of a newly selected entry exist before one is focused.
    private void OnTranslationOpenRequested(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(
            () =>
            {
                if (_viewModel?.Document.EntryList.SelectedEntry is { } entry)
                {
                    EntriesGrid.ScrollIntoView(entry, null);
                }

                if (_viewModel?.Document.Editor.FindEditTarget(editing: null) is { } target)
                {
                    FocusTranslation(target);
                }
            },
            DispatcherPriority.Loaded);

    private void FocusTranslation(TranslationEditViewModel target)
    {
        var box = TranslationsList.ContainerFromItem(target)?
            .GetVisualDescendants()
            .OfType<TextBox>()
            .FirstOrDefault();
        if (box is null)
        {
            return;
        }

        box.BringIntoView();
        box.Focus();
        box.CaretIndex = box.Text?.Length ?? 0;
    }

    // Posted so rows rebuilt by the action exist before they are scrolled to.
    private void OnReviewFocusRequested(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(ShowReviewPosition, DispatcherPriority.Loaded);

    private void ShowReviewPosition()
    {
        if (_viewModel is null)
        {
            return;
        }

        if (_viewModel.Document.EntryList.SelectedEntry is { } entry)
        {
            EntriesGrid.ScrollIntoView(entry, null);
        }

        var target = _viewModel.Document.Editor.Translations.FirstOrDefault(translation => translation.IsReviewTarget);
        if (target is not null)
        {
            TranslationsList.ContainerFromItem(target)?.BringIntoView();
        }

        EntriesGrid.Focus();
    }
}
