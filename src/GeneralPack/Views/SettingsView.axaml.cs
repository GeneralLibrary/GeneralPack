using Avalonia.Controls;
using Avalonia.Interactivity;
using GeneralPack.ViewModels;

namespace GeneralPack.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsPageViewModel vm)
        {
            vm.Save();
        }
    }
}
