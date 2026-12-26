using System.Diagnostics;

namespace GeneralPack.Core.Build;

/// <summary>一次采样：CPU%（单核口径，100%=占满 1 核）、工作集字节、已压缩字节、编译已进行秒数。</summary>
public sealed record MetricsSample(double CpuPercent, double WorkingSetBytes, long CompressedBytes, double ElapsedSeconds);

/// <summary>
/// 编译过程指标采样器：固定间隔采集 makensis 进程的 CPU 时间差分与工作集。
/// 采样与 UI 解耦：UI 端用自己的渲染定时器拉取快照，编译再重也不会卡界面。
/// </summary>
public sealed class MetricsSampler : IDisposable
{
    private readonly Process _process;
    private readonly Func<long> _compressedBytesProvider;
    private readonly System.Threading.Timer _timer;
    private readonly List<MetricsSample> _samples = [];
    private readonly object _gate = new();
    private readonly long _startTimestamp;
    private TimeSpan _lastCpuTime;
    private DateTime _lastWall;
    private bool _disposed;

    private MetricsSampler(Process process, Func<long> compressedBytesProvider, TimeSpan interval)
    {
        _process = process;
        _compressedBytesProvider = compressedBytesProvider;
        _startTimestamp = Stopwatch.GetTimestamp();
        _lastCpuTime = process.TotalProcessorTime;
        _lastWall = DateTime.UtcNow;
        _timer = new System.Threading.Timer(Tick, null, interval, interval);
    }

    /// <summary>启动采样。进程须已启动。</summary>
    public static MetricsSampler Start(Process process, Func<long> compressedBytesProvider, int intervalMs = 500)
    {
        ArgumentNullException.ThrowIfNull(process);
        ArgumentNullException.ThrowIfNull(compressedBytesProvider);
        return new MetricsSampler(process, compressedBytesProvider, TimeSpan.FromMilliseconds(intervalMs));
    }

    /// <summary>快照（副本，UI 线程可安全遍历）。</summary>
    public IReadOnlyList<MetricsSample> Snapshot()
    {
        lock (_gate)
        {
            return _samples.ToArray();
        }
    }

    /// <summary>累计峰值工作集（字节）。</summary>
    public long PeakWorkingSetBytes { get; private set; }

    private void Tick(object? state)
    {
        try
        {
            var cpuTime = _process.TotalProcessorTime;
            var now = DateTime.UtcNow;
            var wallDelta = (now - _lastWall).TotalMilliseconds;
            if (wallDelta <= 0)
            {
                return;
            }
            // 单核口径：CPU 时间差 / 墙钟差 × 100。makensis 基本单线程，满载时接近 100。
            var cpuPercent = Math.Clamp((cpuTime - _lastCpuTime).TotalMilliseconds / wallDelta * 100.0, 0, 400);
            _lastCpuTime = cpuTime;
            _lastWall = now;

            long workingSet;
            try
            {
                workingSet = _process.WorkingSet64;
            }
            catch (InvalidOperationException)
            {
                Dispose(); // 进程已退出
                return;
            }
            if (workingSet > PeakWorkingSetBytes)
            {
                PeakWorkingSetBytes = workingSet;
            }

            var elapsed = Stopwatch.GetElapsedTime(_startTimestamp).TotalSeconds;
            var sample = new MetricsSample(cpuPercent, workingSet, _compressedBytesProvider(), elapsed);
            lock (_gate)
            {
                _samples.Add(sample);
            }
            Sampled?.Invoke(sample);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // 进程在采样瞬间退出——正常结束路径，停止采样
            Dispose();
        }
    }

    /// <summary>每个采样点的回调（后台线程触发，UI 侧自行调度到主线程）。</summary>
    public event Action<MetricsSample>? Sampled;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _timer.Dispose();
    }
}
