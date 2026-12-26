using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Layout;
using Avalonia.Styling;
using GeneralPack.Localization;

namespace GeneralPack.Views;

/// <summary>
/// NSIS 脚本预览弹窗。UI 用纯代码构建（不引入新 .axaml 文件）：
/// 实测新增 axaml 文件会静默破坏本程序集的 XamlIl 预编译（App 报 No precompiled XAML），见 AGENTS.md。
/// 颜色取自 GeneralPack token（TryGetResource，缺失时回退字面量）。
/// </summary>
public class ScriptPreviewWindow : Window
{

    private static IBrush ResBrush(string key, string fallback)
    {
        if (Application.Current?.TryGetResource(key, null, out var v) == true && v is IBrush b)
        {
            return b;
        }
        return new SolidColorBrush(Color.Parse(fallback));
    }

    private static TextBlock MakeText(string s, double size, IBrush fg, bool bold = false)
    {
        var tb = new TextBlock { Text = s, FontSize = size, Foreground = fg };
        if (bold)
        {
            tb.FontWeight = FontWeight.Bold;
        }
        return tb;
    }

    public ScriptPreviewWindow(string script)
    {
        Title = L.S("dialog_preview_title");
        Width = 1268;
        Height = 820;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ExtendClientAreaToDecorationsHint = true;
        WindowDecorations = WindowDecorations.None;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        TransparencyBackgroundFallback = Brushes.Transparent;
        Background = Brushes.Transparent;

        // ---- 外层留白（阴影绘制空间）→ 圆角窗框（规范 §6.8 弹窗投影）----
        var chrome = new Grid { Margin = new Thickness(24) };
        var frame = new Border
        {
            CornerRadius = new CornerRadius(18),
            Background = ResBrush("GeneralPackColorPageBackground", "#F3F6FB"),
            BoxShadow = BoxShadows.Parse("0 20 70 0 #331C2B4C"),
            Padding = new Thickness(6),
        };
        chrome.Children.Add(frame);

        var root = new Grid
        {
            Margin = new Thickness(16),
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            RowSpacing = 16,
        };
        frame.Child = root;

        // ---- 弹窗头（84 高）：DockPanel（关闭键 dock 右缘绝对可靠），其余为标题块 + 热区 ----
        var header = new DockPanel { LastChildFill = true };
        var closeButton = Application.Current?.TryGetResource("GeneralPackCaptionButton", null, out var captionTheme) == true
            ? new Button { Theme = (ControlTheme)captionTheme, Width = 36, Height = 36, Margin = new Thickness(0, 0, 8, 0) }
            : new Button { Width = 36, Height = 36, Margin = new Thickness(0, 0, 8, 0) };
        closeButton.Classes.Add("Caption");
        closeButton.Classes.Add("Close");
        closeButton.Content = new TextBlock
        {
            Text = "✕",
            FontSize = 14,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        };
        closeButton.Click += (_, _) => Close();
        DockPanel.SetDock(closeButton, Dock.Right);
        header.Children.Add(closeButton);

        var titleBlock = new TextBlock
        {
            Text = L.S("dialog_preview_title"),
            FontSize = 22,
            FontWeight = FontWeight.Bold,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Foreground = ResBrush("GeneralPackColorText", "#293650"),
        };
        header.Children.Add(titleBlock);

        var dragArea = new Border { Background = Brushes.Transparent };
        dragArea.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                BeginMoveDrag(e);
            }
        };
        header.Children.Add(dragArea);

        var headerHost = new Border
        {
            MinHeight = 84,
            Child = header,
        };
        root.Children.Add(headerHost);

        // ---- 正文：卡片内只读脚本（自带滚动）----
        var scriptCard = Application.Current?.TryGetResource("GeneralPackCard", null, out var cardTheme) == true
            ? new Border { Theme = (ControlTheme)cardTheme }
            : new Border();
        var scriptBox = new TextBox
        {
            Text = script,
            IsReadOnly = true,
            FontFamily = new FontFamily("Consolas, monospace"),
            FontSize = 13,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
        };
        scriptCard.Child = scriptBox;
        root.Children.Add(scriptCard);
        Grid.SetRow(scriptCard, 1);

        // ---- 底栏：右对齐关闭按钮（规范 §6.1 次级按钮 46 高）----
        var footer = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Spacing = 10,
        };
        var closeFooter = Application.Current?.TryGetResource("GeneralPackSecondaryButton", null, out var secondaryTheme) == true
            ? new Button { Theme = (ControlTheme)secondaryTheme, MinWidth = 110, Content = L.S("common_close") }
            : new Button { MinWidth = 110, Content = L.S("common_close") };
        closeFooter.Click += (_, _) => Close();
        footer.Children.Add(closeFooter);
        root.Children.Add(footer);
        Grid.SetRow(footer, 2);

        Content = chrome;
    }
}