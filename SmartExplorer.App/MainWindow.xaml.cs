using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using SmartExplorer.App.ViewModels;

namespace SmartExplorer.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;

        Loaded += async (_, _) => await _viewModel.InitializeAsync();
        PreviewKeyDown += OnPreviewKeyDown;
        StateChanged += OnWindowStateChanged;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.E && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void MaxRestoreButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

private void OnWindowStateChanged(object? sender, EventArgs e)
{
    if (WindowState == WindowState.Maximized)
    {
        RootBorder.BorderThickness = new Thickness(7);
        MaxRestoreIcon.Data = Geometry.Parse("M2,0 H10 V8 H8 V2 H2 Z M0,2 H8 V10 H0 Z");
        MaxRestoreButton.ToolTip = "Restore";
    }
    else
    {
        RootBorder.BorderThickness = new Thickness(1);
        MaxRestoreIcon.Data = Geometry.Parse("M0,0 H10 V10 H0 Z");
        MaxRestoreButton.ToolTip = "Maximize";
    }
}

    private void FileRow_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2 && sender is FrameworkElement el && el.DataContext is RecentFileItem item)
        {
            _viewModel.OpenFileCommand.Execute(item);
        }
    }
}