using System.ComponentModel;
using System.Windows;

namespace DungeonForge.Desktop;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    private async void WindowLoaded(object sender, RoutedEventArgs e) =>
        await ((StudioViewModel)DataContext).InitializeAsync();

    private async void WindowClosing(object? sender, CancelEventArgs e)
    {
        var vm = (StudioViewModel)DataContext;
        if (!vm.IsBusy) return;
        e.Cancel = true;
        await vm.PauseAndWaitAsync();
        await Dispatcher.InvokeAsync(Close);
    }
}
