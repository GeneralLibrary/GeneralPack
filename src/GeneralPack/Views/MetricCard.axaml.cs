using Avalonia.Controls;
using ScottPlot;

namespace GeneralPack.Views;

/// <summary>
/// 指标卡：标题 + 实时值 + 60 秒滚动曲线。
/// ScottPlot 用最小 API 面（Clear/Add.Scatter/SetLimits/Refresh），每次重建点数组——
/// 采样量级（≤ 千点）下成本可忽略，避开 DataLogger 高级自动轴在不同 5.x 小版本间的行为差异。
/// </summary>
public partial class MetricCard : UserControl
{
    private const double WindowSeconds = 60;
    private readonly List<double> _xs = [];
    private readonly List<double> _ys = [];

    public MetricCard()
    {
        InitializeComponent();
        Plot.UserInputProcessor?.Disable();
        Plot.Plot.Grid.MajorLineColor = new("#E8EDF5");
        Plot.Plot.Axes.Color(new("#99A2B3"));
    }

    /// <summary>标题（构建后设置，XAML 里用 Title 属性）。</summary>
    public string Title
    {
        get => TitleText.Text ?? "";
        set => TitleText.Text = value;
    }

    /// <summary>实时值文本（由宿主绑定或直接赋值）。</summary>
    public string Value
    {
        get => ValueText.Text ?? "";
        set => ValueText.Text = value;
    }

    /// <summary>曲线颜色（"#RRGGBB"）。</summary>
    public string LineColorHex
    {
        get;
        set
        {
            field = value;
            if (_plottable is not null)
            {
                _plottable.Color = new(value);
                Plot.Refresh();
            }
        }
    } = "#1F69E0";

    private ScottPlot.Plottables.Scatter? _plottable;

    /// <summary>追加一个采样点并重绘（UI 线程）。旧窗口外的点只保留最近 600 个。</summary>
    public void UpdateSample(double elapsedSeconds, double value)
    {
        _xs.Add(elapsedSeconds);
        _ys.Add(value);
        if (_xs.Count > 600)
        {
            _xs.RemoveRange(0, _xs.Count - 600);
            _ys.RemoveRange(0, _ys.Count - 600);
        }

        Plot.Plot.Clear();
        var xs = _xs.ToArray();
        var ys = _ys.ToArray();
        _plottable = Plot.Plot.Add.Scatter(xs, ys);
        _plottable.Color = new(LineColorHex);
        _plottable.LineWidth = 2;
        _plottable.MarkerSize = 0;

        var xMax = Math.Max(elapsedSeconds, 10);
        Plot.Plot.Axes.SetLimitsX(Math.Max(0, xMax - WindowSeconds), xMax);
        var yMax = Math.Max(1, _ys.Max());
        Plot.Plot.Axes.SetLimitsY(0, yMax * 1.25);
        Plot.Refresh();
    }

    /// <summary>清空曲线（新一次制作开始时）。</summary>
    public void Reset()
    {
        _xs.Clear();
        _ys.Clear();
        Plot.Plot.Clear();
        Plot.Refresh();
    }
}
