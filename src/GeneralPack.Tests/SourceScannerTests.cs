using GeneralPack.Core.Files;
using GeneralPack.Core.Models;
using Xunit;

namespace GeneralPack.Tests;

public sealed class TempDir : IDisposable
{
    public string Path { get; }

    public TempDir()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "gpack-test-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(Path);
    }

    public string CreateFile(string relativePath, string content = "data")
    {
        var full = System.IO.Path.Combine(Path, relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
        return full;
    }

    /// <summary>仅创建目录（校验类测试需要真实存在的空目录）。</summary>
    public string EnsureDir(string relativePath)
    {
        var full = System.IO.Path.Combine(Path, relativePath);
        Directory.CreateDirectory(full);
        return full;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // 临时目录清理失败不影响测试结果
        }
    }
}

public class SourceScannerTests
{
    [Fact]
    public void Scans_files_with_relative_paths_and_total_bytes()
    {
        using var dir = new TempDir();
        dir.CreateFile(@"root\a.txt", "aaaa");
        dir.CreateFile(@"root\sub\b.txt", "bb");

        var result = SourceScanner.Scan([new SourceFolder { Path = System.IO.Path.Combine(dir.Path, "root") }]);

        Assert.Equal(2, result.Count);
        Assert.Equal(6, result.TotalBytes);
        Assert.Equal(@"a.txt", result.Files[0].RelativePath);
        Assert.Equal(@"sub\b.txt", result.Files[1].RelativePath);
    }

    [Fact]
    public void Exclude_glob_removes_matching_files()
    {
        using var dir = new TempDir();
        dir.CreateFile(@"root\keep.txt");
        dir.CreateFile(@"root\skip.pdb");
        dir.CreateFile(@"root\sub\nested.pdb");

        var result = SourceScanner.Scan([new SourceFolder
        {
            Path = System.IO.Path.Combine(dir.Path, "root"),
            Exclude = ["**/*.pdb"],
        }]);

        var file = Assert.Single(result.Files);
        Assert.Equal("keep.txt", file.RelativePath);
    }

    [Fact]
    public void Target_dir_prefixes_relative_path()
    {
        using var dir = new TempDir();
        dir.CreateFile(@"root\x.dll");

        var result = SourceScanner.Scan([new SourceFolder
        {
            Path = System.IO.Path.Combine(dir.Path, "root"),
            TargetDir = "plugins",
        }]);

        Assert.Equal(@"plugins\x.dll", Assert.Single(result.Files).RelativePath);
    }

    [Fact]
    public void Overlapping_target_dirs_throw()
    {
        using var dir = new TempDir();
        dir.CreateFile(@"one\a.txt");
        dir.CreateFile(@"two\a.txt");

        var ex = Assert.Throws<GeneralPack.Core.LocalizedException>(() => SourceScanner.Scan([
            new SourceFolder { Path = System.IO.Path.Combine(dir.Path, "one"), TargetDir = "same" },
            new SourceFolder { Path = System.IO.Path.Combine(dir.Path, "two"), TargetDir = "same" },
        ]));
        Assert.Equal("core_conflict_fmt", ex.Code);
    }
}
