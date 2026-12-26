using Microsoft.Extensions.FileSystemGlobbing;
using Microsoft.Extensions.FileSystemGlobbing.Abstractions;

namespace GeneralPack.Core.Files;

/// <summary>扫描出的单个文件。RelativePath 以安装根为基准（含 TargetDir 前缀），用 '\' 分隔。</summary>
public sealed record ScannedFile(string AbsolutePath, string RelativePath, long Length);

/// <summary>扫描结果：文件列表 + 总字节数（进度百分比与压缩比的分母）。</summary>
public sealed class ScanResult
{
    public required IReadOnlyList<ScannedFile> Files { get; init; }
    public required long TotalBytes { get; init; }
    public int Count => Files.Count;
}

/// <summary>
/// 源文件枚举器。展开每个源目录（应用 exclude glob），并按 TargetDir 计算安装相对路径。
/// 拒绝目录间的相对路径冲突与同名覆盖——宁可失败也不生成会互相覆盖文件的安装包。
/// </summary>
public static class SourceScanner
{
    public static ScanResult Scan(IReadOnlyList<Models.SourceFolder> sources, IProgress<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var files = new List<ScannedFile>();
        var byRelative = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var source in sources)
        {
            var root = Path.GetFullPath(source.Path);
            var targetDir = NormalizeTargetDir(source.TargetDir);
            var matcher = new Matcher(StringComparison.OrdinalIgnoreCase);
            matcher.AddInclude("**/*");
            if (source.Exclude.Count > 0)
            {
                matcher.AddExcludePatterns(source.Exclude);
            }

            var directory = new DirectoryInfoWrapper(new DirectoryInfo(root));
            var matches = matcher.Execute(directory).Files;
            foreach (var match in matches)
            {
                // GetFullPath 归一化分隔符：glob 返回的 match.Path 用 '/'，混合分隔符会让
                // NSIS 的 File 指令找不到文件（实测踩坑）
                var absolute = Path.GetFullPath(Path.Combine(root, match.Path));
                if (File.GetAttributes(absolute).HasFlag(FileAttributes.Directory))
                {
                    continue; // matcher 只应返回文件，防御目录符号链接等情况
                }
                var relative = string.IsNullOrEmpty(targetDir)
                    ? match.Path.Replace('/', '\\')
                    : $"{targetDir}\\{match.Path.Replace('/', '\\')}";
                if (byRelative.TryGetValue(relative, out var owner))
                {
                    throw new InvalidOperationException(
                        $"安装路径冲突：\"{relative}\" 同时来自 \"{owner}\" 与 \"{source.Path}\"（文件会互相覆盖）。请调整源目录或目标子目录。");
                }
                byRelative[relative] = source.Path;
                var length = new FileInfo(absolute).Length;
                files.Add(new ScannedFile(absolute, relative, length));
                log?.Report($"扫描：{relative}（{length} 字节）");
            }
        }

        var ordered = files.OrderBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase).ToList();
        return new ScanResult { Files = ordered, TotalBytes = ordered.Sum(f => f.Length) };
    }

    /// <summary>目标子目录规范化：统一 '\'/去首尾分隔符；根目录返回空串。</summary>
    public static string NormalizeTargetDir(string? targetDir)
    {
        if (string.IsNullOrWhiteSpace(targetDir))
        {
            return "";
        }
        return targetDir.Trim().Replace('/', '\\').Trim('\\');
    }
}
