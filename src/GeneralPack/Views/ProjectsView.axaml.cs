using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using GeneralPack.Localization;
using GeneralPack.ViewModels;

namespace GeneralPack.Views;

public partial class ProjectsView : UserControl
{
    public ProjectsView()
    {
        InitializeComponent();
    }

    private ProjectsPageViewModel ViewModel => (ProjectsPageViewModel)DataContext!;

    private async void OnNewClick(object? sender, RoutedEventArgs e)
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null)
        {
            return;
        }
        var options = new FilePickerSaveOptions
        {
            Title = L.S("dialog_new_title"),
            SuggestedFileName = L.S("dialog_fallback_name"),
            DefaultExtension = ".gpack",
            FileTypeChoices = [new FilePickerFileType(L.S("dialog_type_project")) { Patterns = ["*.gpack"] }],
        };
        var file = await storage.SaveFilePickerAsync(options);
        if (file?.Path.LocalPath is not { Length: > 0 } path)
        {
            return;
        }
        if (!File.Exists(path))
        {
            // 先落一个空项目文件，让它成为有效的最近项
            await File.WriteAllTextAsync(path, "{}");
        }
        ViewModel.OpenExisting(path);
    }

    private async void OnOpenClick(object? sender, RoutedEventArgs e)
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null)
        {
            return;
        }
        var options = new FilePickerOpenOptions
        {
            Title = L.S("dialog_open_title"),
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(L.S("dialog_type_project")) { Patterns = ["*.gpack"] }],
        };
        var files = await storage.OpenFilePickerAsync(options);
        if (files.Count > 0)
        {
            ViewModel.OpenExisting(files[0].Path.LocalPath);
        }
    }

    private void OnOpenPathClick(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.DataContext is string path)
        {
            ViewModel.OpenExisting(path);
        }
    }

    private void OnRowDoubleTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as Border)?.DataContext is string path)
        {
            ViewModel.OpenExisting(path);
        }
    }

    private void OnForgetClick(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.DataContext is string path)
        {
            ViewModel.Forget(path);
        }
    }
}
