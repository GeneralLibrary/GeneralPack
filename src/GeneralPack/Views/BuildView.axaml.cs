using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using GeneralPack.ViewModels;

namespace GeneralPack.Views;

public partial class BuildView : UserControl
{
    /// <summary>曲线与实时值刷新节奏（10fps）：从 VM 拉采样快照，制作再重也不卡界面。</summary>
    private readonly DispatcherTimer _renderTimer = new(DispatcherPriority.Background)
    {
        Interval = TimeSpan.FromMilliseconds(100),
    };

    public BuildView()
    {
        InitializeComponent();
        _renderTimer.Tick += OnRenderTick;
        DataContextChanged += (_, _) =>
        {
            if (DataContext is BuildPageViewModel vm)
            {
                // 页面加载后开始渲染循环；IsBuilding 时才有意义，但常开成本低
                _renderTimer.Start();
            }
        };
        DetachedFromVisualTree += (_, _) => _renderTimer.Stop();
        AttachedToVisualTree += (_, _) =>
        {
            if (DataContext is BuildPageViewModel)
            {
                _renderTimer.Start();
            }
        };
    }

    private BuildPageViewModel ViewModel => (BuildPageViewModel)DataContext!;

    private void OnRenderTick(object? sender, EventArgs e)
    {
        if (DataContext is not BuildPageViewModel vm)
        {
            return;
        }
        vm.RefreshSamples();
        var latest = vm.LatestSample;
        if (latest is null)
        {
            return;
        }
        CpuCard.Value = vm.CpuText;
        MemCard.Value = vm.MemText;
        SizeCard.Value = vm.SizeText;
        CpuCard.UpdateSample(latest.ElapsedSeconds, latest.CpuPercent);
        MemCard.UpdateSample(latest.ElapsedSeconds, latest.WorkingSetBytes / 1048576.0);
        SizeCard.UpdateSample(latest.ElapsedSeconds, latest.CompressedBytes / 1048576.0);
        LogBox.CaretIndex = int.MaxValue; // 日志自动滚到底
    }

    private async void OnSaveClick(object? sender, RoutedEventArgs e) => await SaveAsync();

    /// <summary>保存：已有关联文件直接写盘，否则弹保存对话框（Ctrl+S 与按钮共用）。</summary>
    public async Task SaveAsync()
    {
        if (!ViewModel.Save())
        {
            await SaveAsAsync();
        }
    }

    private async Task SaveAsAsync()
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null)
        {
            return;
        }
        var options = new FilePickerSaveOptions
        {
            Title = "保存安装包项目",
            SuggestedFileName = ViewModel.ProjectName is { Length: > 0 } n ? n : "新项目",
            DefaultExtension = ".gpack",
            FileTypeChoices = [new FilePickerFileType("GeneralPack 项目") { Patterns = ["*.gpack"] }],
        };
        var file = await storage.SaveFilePickerAsync(options);
        if (file?.Path.LocalPath is { Length: > 0 } path)
        {
            ViewModel.SaveTo(path);
        }
    }

    private async void OnPickSourceClick(object? sender, RoutedEventArgs e)
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null)
        {
            return;
        }
        var files = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "选择安装源目录",
            AllowMultiple = false,
        });
        if (files.Count > 0)
        {
            ViewModel.Project.Sources[0].Path = files[0].Path.LocalPath;
        }
    }

    private async void OnPickOutputClick(object? sender, RoutedEventArgs e)
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null)
        {
            return;
        }
        var files = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "选择输出目录",
            AllowMultiple = false,
        });
        if (files.Count > 0)
        {
            ViewModel.Project.Build.OutputDir = files[0].Path.LocalPath;
        }
    }

    /// <summary>脚本预览：生成当前项目脚本并弹窗展示。</summary>
    private void OnPreviewScriptClick(object? sender, RoutedEventArgs e)
    {
        if (!ViewModel.TryGenerateScriptPreview(out var script, out var error))
        {
            ViewModel.StatusText = error.Replace(Environment.NewLine, "；");
            return;
        }
        var owner = TopLevel.GetTopLevel(this) as Window;
        new ScriptPreviewWindow(script).Show(owner);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel.CancelCommand.CanExecute(null))
        {
            ViewModel.CancelCommand.Execute(null);
        }
    }
}
