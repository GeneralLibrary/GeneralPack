namespace GeneralPack.Core.Backends.Nsis;

/// <summary>
/// makensis.exe 定位。优先级：显式路径（设置）→ 仓库 tools/nsis（随工具内置）→ PATH → 常见安装位置。
/// </summary>
public static class NsisToolchain
{
    public static string? Locate(string? explicitPath = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath) && File.Exists(explicitPath))
        {
            return Path.GetFullPath(explicitPath);
        }

        // 仓库内 tools/nsis（get-nsis.ps1 的下载目标）。从程序目录逐级向上找，兼容 bin/Debug/net10.0 等输出层级。
        foreach (var root in EnumerateAncestors(AppContext.BaseDirectory))
        {
            var found = FindInToolsDir(Path.Combine(root, "tools", "nsis"));
            if (found is not null)
            {
                return found;
            }
        }

        // PATH
        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in pathEnv.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var candidate = Path.Combine(dir, "makensis.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        // 传统安装位置（用户另行安装 NSIS 的情况）
        foreach (var base_ in new[]
                 {
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                 })
        {
            if (string.IsNullOrEmpty(base_))
            {
                continue;
            }
            var candidate = Path.Combine(base_, "NSIS", "makensis.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>查询 makensis 版本（/VERSION 输出形如 v3.13）；失败返回 null。</summary>
    public static string? QueryVersion(string makensisPath)
    {
        try
        {
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = makensisPath,
                ArgumentList = { "/VERSION" },
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            });
            if (process is null)
            {
                return null;
            }
            var output = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit(5000);
            return output.Length > 0 ? output : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>tools/nsis 目录：兼容 nsis-&lt;ver&gt;/makensis.exe 与直接铺开的 makensis.exe，多版本时取最高。</summary>
    private static string? FindInToolsDir(string toolsDir)
    {
        if (!Directory.Exists(toolsDir))
        {
            return null;
        }
        var direct = Path.Combine(toolsDir, "makensis.exe");
        if (File.Exists(direct))
        {
            return direct;
        }
        var best = Directory.GetDirectories(toolsDir, "nsis-*")
            .Select(d => (Path: Path.Combine(d, "makensis.exe"), Name: Path.GetFileName(d)))
            .Where(x => File.Exists(x.Path))
            .OrderByDescending(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        return best.Path;
    }

    private static IEnumerable<string> EnumerateAncestors(string start)
    {
        var dir = start;
        while (!string.IsNullOrEmpty(dir))
        {
            yield return dir;
            var parent = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
            if (parent == dir || string.IsNullOrEmpty(parent))
            {
                yield break;
            }
            dir = parent;
        }
    }
}
