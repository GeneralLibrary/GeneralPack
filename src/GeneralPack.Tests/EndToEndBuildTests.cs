using GeneralPack.Core.Backends.Nsis;
using GeneralPack.Core.Build;
using GeneralPack.Core.Files;
using GeneralPack.Core.Models;
using GeneralPack.Core.Validation;
using Xunit;
using Xunit.Abstractions;

namespace GeneralPack.Tests;

/// <summary>
/// 端到端测试：仓库内真实 makensis 编译生成的脚本（阶段 1 验收的自动化形态）。
/// makensis 缺失时这些用例自动跳过。
/// </summary>
public class EndToEndBuildTests
{
    private readonly ITestOutputHelper _output;

    public EndToEndBuildTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static string? Makensis() => NsisToolchain.Locate();

    [Fact]
    public async Task Toolchain_finds_repo_bundled_makensis()
    {
        var makensis = Makensis();
        Assert.True(makensis is not null, $"makensis 未找到；仓库 tools/nsis 未就绪？");
        _output.WriteLine($"makensis = {makensis}");
    }

    [Fact]
    public async Task Fixture_script_compiles_successfully_with_progress()
    {
        var makensis = Makensis();
        if (makensis is null)
        {
            _output.WriteLine("makensis 不可用，跳过。");
            return;
        }

        var fixture = FindFixture("sample-ok.nsi");
        var runner = new BuildRunner();
        var progresses = new List<BuildProgress>();
        var result = await runner.RunAsync(
            new BuildRequest(makensis, fixture, TotalBytes: 100),
            progress: new Progress<BuildProgress>(progresses.Add),
            log: new Progress<string>(line => _output.WriteLine(line)));

        Assert.True(result.Success, $"编译失败：{string.Join("; ", result.Errors.Select(e => e.Message))}");
        Assert.Equal(0, result.ExitCode);
        Assert.NotNull(result.OutputPath);
        Assert.True(File.Exists(result.OutputPath), "输出 exe 应存在");
        // 夹具脚本会写 sample-ok-setup.exe 到夹具目录，测试后清理（gitignore 已覆盖，但保持目录干净）
        try
        {
            File.Delete(result.OutputPath);
        }
        catch (IOException)
        {
            _output.WriteLine("清理输出 exe 失败（可能被占用）。");
        }
        _output.WriteLine($"耗时 {result.Duration.TotalMilliseconds:F0}ms，进度事件 {progresses.Count} 个");
    }

    [Fact]
    public async Task Generated_script_from_project_compiles_and_reports_compressed_bytes()
    {
        var makensis = Makensis();
        if (makensis is null)
        {
            _output.WriteLine("makensis 不可用，跳过。");
            return;
        }

        using var dir = new TempDir();
        // 构造源文件：2 个 64KB 随机文件（非固体 lzma 压缩即时完成，但足以验证 FileCompressed 解析链路）
        var payload = RandomBytes(64 * 1024);
        File.WriteAllBytes(Path.Combine(dir.Path, "app.bin"), payload);
        File.WriteAllBytes(Path.Combine(dir.Path, "data.bin"), payload);
        var scan = SourceScanner.Scan([new SourceFolder { Path = dir.Path }]);

        var project = new InstallerProject
        {
            Name = "GenTest",
            Version = "0.1.0",
            Publisher = "GeneralPack Tests",
            Sources = [new SourceFolder { Path = dir.Path }],
            Install = new InstallOptions { Dir = "$PROGRAMFILES64\\GenTest", Languages = ["English"], Uninstall = false },
            Shortcuts = new ShortcutOptions { Desktop = false, StartMenu = false }, // 无快捷方式
            Build = new BuildOptions { OutputDir = Path.Combine(dir.Path, "out"), FileName = "{name}-{version}-setup.exe", Compressor = NsisCompressor.Lzma },
        };
        var issues = ProjectValidator.Validate(project);
        Assert.DoesNotContain(issues, i => i.Severity == ValidationSeverity.Error);

        Directory.CreateDirectory(project.Build.OutputDir);
        var outFile = Path.Combine(project.Build.OutputDir, "GenTest-0.1.0-setup.exe");
        var script = NsisScriptGenerator.Generate(project, scan, outFile, null, null);
        var scriptPath = Path.Combine(dir.Path, "GenTest.gp.nsi");
        await File.WriteAllTextAsync(scriptPath, script);

        var runner = new BuildRunner();
        var compressed = 0L;
        var result = await runner.RunAsync(
            new BuildRequest(makensis, scriptPath, scan.TotalBytes),
            progress: new Progress<BuildProgress>(p => Interlocked.Exchange(ref compressed, p.CompressedBytes)),
            log: new Progress<string>(line => _output.WriteLine(line)));

        Assert.True(result.Success, string.Join("; ", result.Errors.Select(e => e.Message)));
        Assert.True(File.Exists(outFile));
        // TotalSize 由 makensis 统计行提供
        Assert.True(result.TotalSize is > 0, $"应有 TotalSize 统计，实际 {result.TotalSize}");
        await Task.Delay(100); // Progress<T> 回调是异步排队的，稍等落定
        Assert.True(Interlocked.Read(ref compressed) > 0, "应解析到 FileCompressed 进度字节");
    }

    [Fact]
    public async Task Broken_script_reports_error_with_line_number()
    {
        var makensis = Makensis();
        if (makensis is null)
        {
            _output.WriteLine("makensis 不可用，跳过。");
            return;
        }

        var fixture = FindFixture("sample-fail.nsi");
        var runner = new BuildRunner();
        var result = await runner.RunAsync(new BuildRequest(makensis, fixture, 100));

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Line == 10);
    }

    [Fact]
    public async Task Generated_script_with_wizard_shortcuts_icon_and_license_compiles()
    {
        var makensis = Makensis();
        if (makensis is null)
        {
            _output.WriteLine("makensis 不可用，跳过。");
            return;
        }

        using var dir = new TempDir();
        File.WriteAllBytes(Path.Combine(dir.Path, "app.exe"), RandomBytes(32 * 1024));
        var iconPath = Path.Combine(dir.Path, "icon.ico");
        await File.WriteAllBytesAsync(iconPath, MinimalIconBytes());
        File.WriteAllText(Path.Combine(dir.Path, "license.txt"), "Sample license text.");
        var scan = SourceScanner.Scan([new SourceFolder { Path = dir.Path }]);

        var project = new InstallerProject
        {
            Name = "WizardTest",
            Version = "1.0.0",
            Publisher = "GeneralPack Tests",
            Sources = [new SourceFolder { Path = dir.Path }],
            Install = new InstallOptions
            {
                Dir = "$LOCALAPPDATA\\WizardTest",
                Mode = InstallScope.PerUser,
                Languages = ["English"],
                LicenseFile = Path.Combine(dir.Path, "license.txt"),
            },
            Shortcuts = new ShortcutOptions
            {
                MainExe = "app.exe",
                Desktop = true,
                StartMenu = true,
                Icon = iconPath,
                RunAfter = "app.exe",
            },
            Build = new BuildOptions { OutputDir = Path.Combine(dir.Path, "out"), FileName = "{name}-setup.exe", Compressor = NsisCompressor.Lzma },
        };
        var issues = ProjectValidator.Validate(project);
        Assert.DoesNotContain(issues, i => i.Severity == ValidationSeverity.Error);

        Directory.CreateDirectory(project.Build.OutputDir);
        var outFile = Path.Combine(project.Build.OutputDir, "WizardTest-setup.exe");
        var script = NsisScriptGenerator.Generate(project, scan, outFile, project.Install.LicenseFile, null);
        var scriptPath = Path.Combine(dir.Path, "WizardTest.gp.nsi");
        await File.WriteAllTextAsync(scriptPath, script);

        var runner = new BuildRunner();
        var result = await runner.RunAsync(
            new BuildRequest(makensis, scriptPath, scan.TotalBytes),
            log: new Progress<string>(line => _output.WriteLine(line)));

        Assert.True(result.Success, $"编译失败：{string.Join("; ", result.Errors.Select(e => e.Message))}");
        Assert.True(File.Exists(outFile));
    }

    /// <summary>1×1 32bpp 最小 ICO（ICONDIR + ICONDIRENTRY + BITMAPINFOHEADER + 像素 + AND mask）。</summary>
    private static byte[] MinimalIconBytes()
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)1);              // ICONDIR: reserved/type/count
        w.Write((byte)1); w.Write((byte)1); w.Write((byte)0); w.Write((byte)0); // entry: width/height/colors/reserved
        w.Write((ushort)1); w.Write((ushort)32);                                 // planes / bit count
        w.Write(48); w.Write(22);                                                // bytes in image / offset
        w.Write(40); w.Write(1); w.Write(2); w.Write((ushort)1); w.Write((ushort)32); // BITMAPINFOHEADER（高度=2：XOR+AND）
        w.Write(0L); w.Write(0L); w.Write(0L);                                   // header 其余 24 字节
        w.Write(0u); w.Write(0u);                                                // XOR：1 px BGRA
        w.Write(0u);                                                             // AND mask
        return ms.ToArray();
    }

    private static string FindFixture(string name)
    {
        // 从测试程序目录向上定位仓库的 tests/fixtures/nsis
        var dir = AppContext.BaseDirectory;
        while (dir is not null)
        {
            var candidate = Path.Combine(dir, "tests", "fixtures", "nsis", name);
            if (File.Exists(candidate))
            {
                return candidate;
            }
            dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
        }
        throw new FileNotFoundException($"夹具未找到：{name}");
    }

    private static byte[] RandomBytes(int length)
    {
        var bytes = new byte[length];
        Random.Shared.NextBytes(bytes);
        return bytes;
    }
}
