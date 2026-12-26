using System.Text.RegularExpressions;

namespace GeneralPack.Core.Backends.Nsis;

public enum MakensisEventKind
{
    /// <summary>一般输出行（V4 的指令回显等），交给日志面板。</summary>
    Log,
    /// <summary>File: "name" [compress] N bytes —— 非固体压缩模式下随进度逐条出现。</summary>
    FileCompressed,
    /// <summary>Output: "path" —— 输出文件路径（编译收尾时）。</summary>
    OutputWritten,
    /// <summary>Total size: X / Y bytes (Z%) —— 结束统计。</summary>
    Stats,
    /// <summary>脚本错误（带行号，可恢复多条）。</summary>
    Error,
    /// <summary>警告。</summary>
    Warning,
}

public sealed record MakensisEvent(
    MakensisEventKind Kind,
    string? Text = null,
    string? File = null,
    long? Bytes = null,
    int? Line = null,
    string? OutputPath = null,
    long? TotalSize = null,
    long? UncompressedSize = null);

/// <summary>
/// makensis stdout 行解析器。行为契约（NSIS 3.13 / /OUTPUTCHARSET UTF8 实测，见 docs/落地方案.md §3.6）：
/// File: "f00.dat" [compress] 3145728 bytes ｜ Output: "C:\x\y.exe" ｜
/// Error in script "a.nsi" on line 10 -- aborting creation process ｜ Warning: ... ｜
/// Total size: 85062938 / 83928946 bytes (101.3%)
/// </summary>
public static partial class MakensisOutputParser
{
    // 两种实测形态（NSIS 3.13 /V4）：
    //   File: "f00.dat" [compress] 3145728 bytes
    //   File: "/oname=a.dll"->"a.dll" [compress] 401795/1406976 bytes
    // 第二个数字是该文件压缩前大小；进度累计取第一个数字（压缩后增量）。
    // 目标文件名优先取 -> 后面的（/oname 的真实落盘名）。
    [GeneratedRegex("^File: \"(?:/oname=)?([^\"]+)\"(?:->\"([^\"]+)\")? \\[compress\\] (\\d+)(?:/\\d+)? bytes$", RegexOptions.CultureInvariant)]
    private static partial Regex FileCompressedPattern();

    [GeneratedRegex("^Output: \"(.+)\"$", RegexOptions.CultureInvariant)]
    private static partial Regex OutputPattern();

    [GeneratedRegex("^Error in script \".+\" on line (\\d+) -- (.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex ScriptErrorPattern();

    [GeneratedRegex("^Total size:\\s+(\\d+) / (\\d+) bytes \\(([\\d.]+)%\\)$", RegexOptions.CultureInvariant)]
    private static partial Regex TotalSizePattern();

    public static MakensisEvent? ParseLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return null;
        }

        var match = FileCompressedPattern().Match(line);
        if (match.Success)
        {
            var file = match.Groups[2].Success ? match.Groups[2].Value : match.Groups[1].Value;
            return new MakensisEvent(MakensisEventKind.FileCompressed, File: file, Bytes: long.Parse(match.Groups[3].Value));
        }

        match = OutputPattern().Match(line);
        if (match.Success)
        {
            return new MakensisEvent(MakensisEventKind.OutputWritten, OutputPath: match.Groups[1].Value);
        }

        match = TotalSizePattern().Match(line);
        if (match.Success)
        {
            return new MakensisEvent(MakensisEventKind.Stats,
                TotalSize: long.Parse(match.Groups[1].Value),
                UncompressedSize: long.Parse(match.Groups[2].Value));
        }

        match = ScriptErrorPattern().Match(line);
        if (match.Success)
        {
            return new MakensisEvent(MakensisEventKind.Error, Text: match.Groups[2].Value, Line: int.Parse(match.Groups[1].Value));
        }

        if (line.StartsWith("Error: ", StringComparison.Ordinal))
        {
            return new MakensisEvent(MakensisEventKind.Error, Text: line["Error: ".Length..]);
        }

        // File 指令失败的真实原因行（错误详情行在 "Error in script ... on line N" 之前）
        if (line.Contains("-> no files found.", StringComparison.Ordinal))
        {
            return new MakensisEvent(MakensisEventKind.Error, Text: line);
        }

        if (line.StartsWith("Warning: ", StringComparison.Ordinal))
        {
            return new MakensisEvent(MakensisEventKind.Warning, Text: line["Warning: ".Length..]);
        }

        return new MakensisEvent(MakensisEventKind.Log, Text: line);
    }
}
