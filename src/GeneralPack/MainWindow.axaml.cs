using Avalonia;
using Avalonia.VisualTree;
using GeneralPack.Core.Storage;
using GeneralPack.ViewModels;
using GeneralPack.Views;
using Avalonia.Media;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using GeneralPack.ViewModels;

namespace GeneralPack;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        // 图标从输出目录文件加载（ico 以 Content 拷贝分发，不走 AvaloniaResource——会破坏 axaml 预编译）
        var iconPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
        if (System.IO.File.Exists(iconPath))
        {
            Icon = new WindowIcon(iconPath);
        }
        // 拖放事件需在 code-behind 用 DragDrop 静态类注册（XAML 属性方式在 Avalonia 12 不可用）
        Avalonia.Input.DragDrop.AddDragOverHandler(this, OnGpackDragOver);
        Avalonia.Input.DragDrop.AddDropHandler(this, OnGpackDrop);
        // 临时诊断：dump 可视树确认 PART_Indicator 是否存在
        Activated += (_, _) =>
        {
            var sb = new System.Text.StringBuilder();
            DumpVisual(this, sb, 0);
            System.IO.File.WriteAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "vistree.txt"), sb.ToString());
        };
        DataContext = new MainWindowViewModel();
        Closed += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.SaveSettings();
            }
        };
        // 最大化：取消透明留白/圆角/阴影，窗体贴合工作区（留 8px 底色边维持卡片呼吸感）
        PropertyChanged += (_, e) =>
        {
            if (e.Property.Name == nameof(WindowState))
            {
                var maximized = WindowState == WindowState.Maximized;
                RootChrome.Margin = maximized ? new Thickness(0) : ChromeMargin;
                if (maximized)
                {
                    RootFrame.CornerRadius = new CornerRadius(0);
                    RootFrame.BoxShadow = default;
                    RootFrame.Padding = new Thickness(0);
                }
                else
                {
                    RootFrame.CornerRadius = new CornerRadius(18);
                    Application.Current!.TryGetResource("GeneralPackShadowWindow", ActualThemeVariant, out var shadow);
                    RootFrame.BoxShadow = (BoxShadows)shadow!;
                    RootFrame.Padding = new Thickness(6);
                }
                Root.Margin = maximized ? new Thickness(8) : InnerMargin;
                MaximizeIcon.IsVisible = !maximized;
                RestoreIcon.IsVisible = maximized;
            }
        };
    }

    /// <summary>透明窗口四周的留白：给窗体投影留出绘制空间（≥ 偏移+模糊）。</summary>
    private static readonly Thickness ChromeMargin = new(24);
    /// <summary>窗框内的三区间距（窗框 Padding 6 + 内部 16 = 视觉 22，与设计稿页面外边距一致）。</summary>
    private static readonly Thickness InnerMargin = new(16);

    private MainWindowViewModel ViewModel => (MainWindowViewModel)DataContext!;

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    private void OnTitleBarDoubleTapped(object? sender, TappedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeRestoreClick(object? sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    // ==================== 全局交互 ====================

    /// <summary>Ctrl+S：制作页保存（未保存过会弹保存对话框）。</summary>
    protected override async void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key is Key.S && e.KeyModifiers.HasFlag(KeyModifiers.Control)
            && DataContext is MainWindowViewModel { CurrentPage: BuildPageViewModel })
        {
            var view = this.GetVisualDescendants().OfType<BuildView>().FirstOrDefault();
            if (view is not null)
            {
                await view.SaveAsync();
                e.Handled = true;
            }
        }
    }

    /// <summary>拖拽悬停：仅当包含 .gpack 文件时接受。</summary>
    private void OnGpackDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = ExtractDroppedGpack(e) is not null ? DragDropEffects.Copy : DragDropEffects.None;
    }

    /// <summary>拖放 .gpack：走项目页的打开链路（登记最近 + 加载进制作页）。</summary>
    private void OnGpackDrop(object? sender, DragEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm && ExtractDroppedGpack(e) is { } path)
        {
            vm.ProjectsPage.OpenExisting(path);
            e.Handled = true;
        }
    }

    /// <summary>
    /// 从拖拽数据提取 .gpack 路径。Avalonia 12 新 API：DataTransfer.Items + TryGetRaw(DataFormat.File)，
    /// raw 可能为单个路径字符串或路径集合（防御两种形态）。
    /// </summary>
    private static string? ExtractDroppedGpack(DragEventArgs e)
    {
        var paths = e.DataTransfer.Items
            .Select(item => item.TryGetRaw(Avalonia.Input.DataFormat.File))
            .Select(v => v switch
            {
                string s => s,
                System.Collections.IEnumerable list when v is not string =>
                    list.Cast<object?>().OfType<string>().FirstOrDefault(),
                _ => null,
            })
            .Where(p => !string.IsNullOrEmpty(p));
        return paths.FirstOrDefault(p => p!.EndsWith(".gpack", StringComparison.OrdinalIgnoreCase));
    }

    private static void DumpVisual(Visual v, System.Text.StringBuilder sb, int depth)
    {
        var indent = new string(' ', depth * 2);
        var clip = (v as Control)?.ClipToBounds;
        var info = v switch
        {
            Control c => $"{c.GetType().Name} name={c.Name} visible={c.IsVisible} clip={clip} bounds={c.Bounds}",
            _ => v.GetType().Name,
        };
        sb.AppendLine(indent + info);
        foreach (var child in v.GetVisualChildren())
        {
            DumpVisual(child, sb, depth + 1);
        }
    }
}
