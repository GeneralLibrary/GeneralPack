using System.Diagnostics;
using System.Text;
using GeneralPack.Core.Backends.Nsis;

namespace GeneralPack.Core.Build;

/// <summary>实时进度：已压缩字节 / 总字节（SourceScanner 的 TotalBytes 为分母）。非 solid 模式下可靠。</summary>
public sealed record BuildProgress(long CompressedBytes, long TotalBytes, double Percent, string? CurrentFile);

/// <summary>
/// 一条编译错误。Message 为原始文本；Core 自产的错误（非 makensis 输出）填 Code+Args，
/// 由 UI 按当前语言渲染——Message 保持原样便于日志排查。
/// </summary>
public sealed record BuildErrorEntry(int? Line, string Message, string? Code = null, object[]? Args = null);

/// <summary>一次编译的最终结果。</summary>
public sealed record BuildResult(
    int ExitCode,
    TimeSpan Duration,
    bool Success,
    string? OutputPath,
    long? TotalSize,
    long? UncompressedSize,
    IReadOnlyList<BuildErrorEntry> Errors,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Log);

public sealed record BuildRequest(
    string MakensisPath,
    string ScriptPath,
    /// <summary>进度分母：源文件总字节数（扫描所得）。</summary>
    long TotalBytes,
    /// <summary>进程启动回调（供 MetricsSampler 挂句柄）；后台线程触发。</summary>
    Action<System.Diagnostics.Process>? OnProcessStarted = null);

/// <summary>
/// 驱动 makensis 编译：启动进程、逐行解析 stdout（UTF-8）、汇总进度与错误、支持取消（杀整个进程树）。
/// 参数一律走 ArgumentList，天然安全处理含空格/中文的路径。
/// </summary>
public sealed class BuildRunner
{
    public async Task<BuildResult> RunAsync(BuildRequest request, IProgress<BuildProgress>? progress = null, IProgress<string>? log = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var scriptDir = Path.GetDirectoryName(Path.GetFullPath(request.ScriptPath))!;
        var psi = new ProcessStartInfo
        {
            FileName = request.MakensisPath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            // /OUTPUTCHARSET UTF8 让重定向 stdout 为 UTF-8（本机默认 GBK 会让中文路径/日志乱码）
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true,
            WorkingDirectory = scriptDir,
        };
        psi.ArgumentList.Add("/V4");
        psi.ArgumentList.Add("/INPUTCHARSET");
        psi.ArgumentList.Add("UTF8");
        psi.ArgumentList.Add("/OUTPUTCHARSET");
        psi.ArgumentList.Add("UTF8");
        psi.ArgumentList.Add(request.ScriptPath);

        var errors = new List<BuildErrorEntry>();
        var warnings = new List<string>();
        var lines = new List<string>(2048);
        string? outputPath = null;
        long? totalSize = null;
        long? uncompressedSize = null;
        long compressedBytes = 0;
        long compressedTotal = 0;
        string? currentFile = null;
        var stopwatch = Stopwatch.StartNew();

        using var process = new Process { StartInfo = psi };
        process.Start();
        request.OnProcessStarted?.Invoke(process);

        var stdoutTask = PumpStdoutAsync(process, request, progress, log, lines, errors, warnings,
            value =>
            {
                if (value.OutputPath is not null)
                {
                    outputPath = value.OutputPath;
                }
                if (value.TotalSize is not null)
                {
                    totalSize = value.TotalSize;
                }
                if (value.UncompressedSize is not null)
                {
                    uncompressedSize = value.UncompressedSize;
                }
            },
            (bytes, file) =>
            {
                // 解析到的 bytes 是"该文件的字节数"，进度需要累计值
                compressedTotal += bytes;
                compressedBytes = compressedTotal;
                currentFile = file;
                progress?.Report(new BuildProgress(compressedTotal, request.TotalBytes, Percent(compressedTotal, request.TotalBytes), file));
            });

        // makensis 把脚本错误写到 stderr（实测 NSIS 3.13）；排空并解析，避免管道写满阻塞
        var stderrTask = PumpStderrAsync(process, log, lines, errors);

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // 用户取消：杀掉整个进程树（makensis 不派生进程，但树级杀更保险），再让收尾逻辑正常走完
            TryKillTree(process);
            await stdoutTask.ConfigureAwait(false);
            try
            {
                await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch
            {
                // 已尽力终止
            }
        }

        await stdoutTask.ConfigureAwait(false);
        await stderrTask.ConfigureAwait(false);
        stopwatch.Stop();

        var exitCode = process.HasExitCode(out var code) ? code : -1;
        var success = exitCode == 0;
        if (!success && errors.Count == 0)
        {
            errors.Add(new BuildErrorEntry(null, $"makensis exited with code {exitCode}.", "core_exit_code_fmt", [exitCode]));
        }
        return new BuildResult(
            exitCode,
            stopwatch.Elapsed,
            success,
            success ? outputPath : outputPath,
            totalSize,
            uncompressedSize,
            errors,
            warnings,
            lines);
    }

    private static async Task PumpStdoutAsync(
        Process process,
        BuildRequest request,
        IProgress<BuildProgress>? progress,
        IProgress<string>? log,
        List<string> lines,
        List<BuildErrorEntry> errors,
        List<string> warnings,
        Action<MakensisEvent> onTerminal,
        Action<long, string?> onCompressed)
    {
        while (await process.StandardOutput.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            lines.Add(line);
            log?.Report(line);
            var @event = MakensisOutputParser.ParseLine(line);
            if (@event is null)
            {
                continue;
            }
            switch (@event.Kind)
            {
                case MakensisEventKind.FileCompressed when @event.Bytes is not null:
                    onCompressed(@event.Bytes.Value, @event.File);
                    break;
                case MakensisEventKind.OutputWritten:
                case MakensisEventKind.Stats:
                    onTerminal(@event);
                    break;
                case MakensisEventKind.Error:
                    errors.Add(@event.Text is null
                        ? new BuildErrorEntry(@event.Line, "unknown error", "core_unknown_error")
                        : new BuildErrorEntry(@event.Line, @event.Text));
                    break;
                case MakensisEventKind.Warning:
                    warnings.Add(@event.Text ?? line);
                    break;
            }
        }
    }

    private static async Task PumpStderrAsync(
        Process process,
        IProgress<string>? log,
        List<string> lines,
        List<BuildErrorEntry> errors)
    {
        try
        {
            while (await process.StandardError.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                lines.Add(line);
                log?.Report(line);
                var @event = MakensisOutputParser.ParseLine(line);
                if (@event is { Kind: MakensisEventKind.Error })
                {
                    errors.Add(@event.Text is null
                        ? new BuildErrorEntry(@event.Line, "unknown error", "core_unknown_error")
                        : new BuildErrorEntry(@event.Line, @event.Text));
                }
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
        {
            // stderr 流已随进程退出关闭
        }
    }

    private static double Percent(long bytes, long total) =>
        total <= 0 ? 0 : Math.Clamp(bytes * 100.0 / total, 0, 100);

    private static void TryKillTree(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // 进程已退出
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            Debug.WriteLine($"Kill failed: {ex.Message}");
        }
    }
}

file static class ProcessExitCodeExtensions
{
    public static bool HasExitCode(this Process process, out int exitCode)
    {
        try
        {
            exitCode = process.ExitCode;
            return true;
        }
        catch (InvalidOperationException)
        {
            // 句柄未就绪（极端情况：进程尚未完全退出）
            exitCode = -1;
            return false;
        }
    }
}
