using GeneralPack.Core.Backends.Nsis;
using GeneralPack.Core.Files;
using GeneralPack.Core.Models;
using Xunit;
using Xunit.Abstractions;

namespace GeneralPack.Tests;

public class NsisScriptGeneratorTests
{
    private readonly ITestOutputHelper _output;

    public NsisScriptGeneratorTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Nsis_string_escapes_dollars_and_quotes()
    {
        Assert.Equal("$$price is $$5$\\\" now", NsisString.Escape("$price is $5\" now"));
    }

    [Fact]
    public void Placeholders_are_expanded()
    {
        var project = new InstallerProject { Name = "My App", Version = "2.0.1" };
        Assert.Equal("My App-2.0.1", NsisScriptGenerator.ExpandPlaceholders("{name}-{version}", project));
    }

    private static (InstallerProject Project, ScanResult Scan) BuildSample()
    {
        var project = new InstallerProject
        {
            Name = "MyApp",
            Version = "1.2.0",
            Publisher = "Acme",
            Sources = [new SourceFolder { Path = @"D:\publish" }],
            Install = new InstallOptions
            {
                Dir = "$PROGRAMFILES64\\{name}",
                Languages = ["SimpChinese", "English"],
                LicenseFile = null,
            },
            Shortcuts = new ShortcutOptions { MainExe = "MyApp.exe", Desktop = true, StartMenu = true, RunAfter = "MyApp.exe" },
            Build = new BuildOptions { Compressor = NsisCompressor.Lzma, Solid = false, DictSizeMB = 16 },
        };
        var scan = new ScanResult
        {
            Files =
            [
                new ScannedFile(@"D:\publish\MyApp.exe", "MyApp.exe", 4096),
                new ScannedFile(@"D:\publish\plugins\a.dll", @"plugins\a.dll", 1024),
                new ScannedFile(@"D:\publish\plugins\b.dll", @"plugins\b.dll", 2048),
            ],
            TotalBytes = 7168,
        };
        return (project, scan);
    }

    [Fact]
    public void Script_contains_expected_structure()
    {
        var (project, scan) = BuildSample();
        var script = NsisScriptGenerator.Generate(project, scan, @"D:\out\MyApp-Setup-1.2.0.exe", null, null);
        _output.WriteLine(script);

        Assert.Contains("Unicode true", script);
        Assert.Contains("!define APPNAME \"MyApp\"", script);
        Assert.Contains("Name \"${APPNAME} ${APPVERSION}\"", script);
        Assert.Contains("OutFile \"D:\\out\\MyApp-Setup-1.2.0.exe\"", script);
        Assert.Contains("InstallDir \"$PROGRAMFILES64\\MyApp\"", script);
        Assert.Contains("RequestExecutionLevel admin", script);
        Assert.Contains("SetCompressor lzma", script);
        Assert.Contains("SetCompressorDictSize 16", script);
        Assert.Contains("!insertmacro MUI_LANGUAGE \"SimpChinese\"", script);
        // 逐文件 File 指令 + SetOutPath 切换
        Assert.Contains("File \"/oname=MyApp.exe\" \"D:\\publish\\MyApp.exe\"", script);
        Assert.Contains("SetOutPath \"$INSTDIR\\plugins\"", script);
        Assert.Contains("File \"/oname=a.dll\" \"D:\\publish\\plugins\\a.dll\"", script);
        // 快捷方式与注册表
        Assert.Contains("CreateShortcut \"$DESKTOP\\${APPNAME}.lnk\"", script);
        Assert.Contains("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\MyApp", script);
        Assert.Contains("EstimatedSize", script);
        // 卸载段逐文件删除 + 目录倒序
        Assert.Contains("Delete \"$INSTDIR\\plugins\\a.dll\"", script);
        Assert.Contains("RMDir \"$INSTDIR\\plugins\"", script);
        Assert.Contains("WriteUninstaller \"$INSTDIR\\Uninstall.exe\"", script);
    }

    [Fact]
    public void Solid_mode_and_compressor_variants()
    {
        var (project, scan) = BuildSample();
        project.Build.Solid = true;
        project.Build.Compressor = NsisCompressor.Zlib;
        var script = NsisScriptGenerator.Generate(project, scan, @"D:\out\setup.exe", null, null);
        Assert.Contains("SetCompressor /SOLID zlib", script);
    }

    [Fact]
    public void Per_user_mode_uses_current_privilege()
    {
        var (project, scan) = BuildSample();
        project.Install.Mode = InstallScope.PerUser;
        project.Install.Dir = "$LOCALAPPDATA\\{name}";
        var script = NsisScriptGenerator.Generate(project, scan, @"D:\out\setup.exe", null, null);
        Assert.Contains("RequestExecutionLevel user", script);
        Assert.Contains("InstallDir \"$LOCALAPPDATA\\MyApp\"", script);
        Assert.Contains("DeleteRegKey HKCU", script);
    }

    [Fact]
    public void License_and_icon_are_included_when_present()
    {
        var (project, scan) = BuildSample();
        var script = NsisScriptGenerator.Generate(project, scan, @"D:\out\setup.exe", @"D:\assets\lic.rtf", @"D:\assets\app.ico");
        Assert.Contains("!insertmacro MUI_PAGE_LICENSE \"D:\\assets\\lic.rtf\"", script);
        Assert.Contains("!define MUI_ICON \"D:\\assets\\app.ico\"", script);
    }

    [Fact]
    public void Custom_snippets_are_inserted_at_right_positions()
    {
        var (project, scan) = BuildSample();
        project.Advanced.BeforeInstall = "DetailPrint \"before\"";
        project.Advanced.AfterInstall = "DetailPrint \"after\"";
        project.Advanced.UninstallHook = "DetailPrint \"uninstall hook\"";
        var script = NsisScriptGenerator.Generate(project, scan, @"D:\out\setup.exe", null, null);

        var beforePos = script.IndexOf("DetailPrint \"before\"", StringComparison.Ordinal);
        var filePos = script.IndexOf("File \"/oname=MyApp.exe\"", StringComparison.Ordinal);
        var afterPos = script.IndexOf("DetailPrint \"after\"", StringComparison.Ordinal);
        Assert.True(beforePos < filePos && filePos < afterPos, "片段应位于文件指令前后");
        var hookPos = script.IndexOf("DetailPrint \"uninstall hook\"", StringComparison.Ordinal);
        var uninstallPos = script.IndexOf("Section \"Uninstall\"", StringComparison.Ordinal);
        Assert.True(uninstallPos > 0 && hookPos > uninstallPos, "卸载钩子应在卸载段内");
    }
}
