using GeneralPack.Core.Models;
using GeneralPack.Core.Validation;
using Xunit;

namespace GeneralPack.Tests;

public class ProjectValidatorTests
{
    /// <summary>合法基线项目：源目录必须真实存在（校验含 IO 检查），由 TempDir 提供。</summary>
    private static InstallerProject ValidProject(TempDir dir)
    {
        dir.EnsureDir("src");
        return new InstallerProject
        {
            Name = "MyApp",
            Version = "1.2.0",
            Publisher = "Acme",
            Sources = [new SourceFolder { Path = Path.Combine(dir.Path, "src") }],
            Install = new InstallOptions
            {
                Dir = "$PROGRAMFILES64\\{name}",
                Languages = ["SimpChinese", "English"],
            },
            Shortcuts = new ShortcutOptions { MainExe = "MyApp.exe", Desktop = true },
            Build = new BuildOptions { OutputDir = Path.Combine(dir.Path, "out"), FileName = "{name}-Setup-{version}.exe" },
        };
    }

    [Fact]
    public void Valid_project_has_no_issues()
    {
        using var dir = new TempDir();
        var issues = ProjectValidator.Validate(ValidProject(dir));
        Assert.DoesNotContain(issues, i => i.Severity == ValidationSeverity.Error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("a/b")]
    [InlineData("a?b")]
    [InlineData("$App")]
    public void Bad_name_is_error(string name)
    {
        using var dir = new TempDir();
        var project = ValidProject(dir);
        project.Name = name;
        var issues = ProjectValidator.Validate(project);
        Assert.Contains(issues, i => i.Field == "name" && i.Severity == ValidationSeverity.Error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1")]
    [InlineData("1.2.3.4.5.6.7.8.9")]
    [InlineData("1.2.x")]
    public void Bad_version_is_error(string version)
    {
        using var dir = new TempDir();
        var project = ValidProject(dir);
        project.Version = version;
        var issues = ProjectValidator.Validate(project);
        Assert.Contains(issues, i => i.Field == "version" && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void Missing_source_dir_is_error()
    {
        using var dir = new TempDir();
        var project = ValidProject(dir);
        project.Sources[0].Path = Path.Combine(dir.Path, "not-existing");
        var issues = ProjectValidator.Validate(project);
        Assert.Contains(issues, i => i.Field == "sources[0].path" && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void No_sources_is_error()
    {
        using var dir = new TempDir();
        var project = ValidProject(dir);
        project.Sources.Clear();
        var issues = ProjectValidator.Validate(project);
        Assert.Contains(issues, i => i.Field == "sources" && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void Duplicate_target_dirs_are_error()
    {
        using var dir = new TempDir();
        var project = ValidProject(dir);
        project.Sources.Add(new SourceFolder { Path = Path.Combine(dir.Path, "other"), TargetDir = "bin" });
        project.Sources.Add(new SourceFolder { Path = Path.Combine(dir.Path, "another"), TargetDir = "BIN" });
        var issues = ProjectValidator.Validate(project);
        Assert.Contains(issues, i => i.Code == "validator_target_conflict_fmt");
    }

    [Fact]
    public void Shortcut_without_main_exe_is_error()
    {
        using var dir = new TempDir();
        var project = ValidProject(dir);
        project.Shortcuts.MainExe = null;
        var issues = ProjectValidator.Validate(project);
        Assert.Contains(issues, i => i.Field == "shortcuts.mainExe" && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void Missing_shortcut_icon_is_error()
    {
        using var dir = new TempDir();
        var project = ValidProject(dir);
        project.Shortcuts.Icon = Path.Combine(dir.Path, "no-such.ico");
        var issues = ProjectValidator.Validate(project);
        Assert.Contains(issues, i => i.Field == "shortcuts.icon" && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void Non_ico_shortcut_icon_is_error()
    {
        using var dir = new TempDir();
        var project = ValidProject(dir);
        project.Shortcuts.Icon = dir.CreateFile("icon.png");
        var issues = ProjectValidator.Validate(project);
        Assert.Contains(issues, i => i.Field == "shortcuts.icon" && i.Code == "validator_icon_not_ico");
    }

    [Fact]
    public void Shortcut_icon_without_any_shortcut_is_warning()
    {
        using var dir = new TempDir();
        var project = ValidProject(dir);
        project.Shortcuts.Icon = Path.Combine(dir.Path, "icon.ico");
        dir.CreateFile("icon.ico"); // 存在但只有图标、没有任何快捷方式目标
        project.Shortcuts.MainExe = null;
        project.Shortcuts.Desktop = false;
        project.Shortcuts.StartMenu = false;
        var issues = ProjectValidator.Validate(project);
        Assert.DoesNotContain(issues, i => i.Severity == ValidationSeverity.Error && i.Field == "shortcuts.icon");
        Assert.Contains(issues, i => i.Field == "shortcuts.icon" && i.Severity == ValidationSeverity.Warning);
    }

    [Fact]
    public void Output_filename_with_path_separator_is_error()
    {
        using var dir = new TempDir();
        var project = ValidProject(dir);
        project.Build.FileName = @"sub\setup.exe";
        var issues = ProjectValidator.Validate(project);
        Assert.Contains(issues, i => i.Field == "build.fileName" && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void Dict_size_out_of_range_is_error()
    {
        using var dir = new TempDir();
        var project = ValidProject(dir);
        project.Build.DictSizeMB = 0;
        var issues = ProjectValidator.Validate(project);
        Assert.Contains(issues, i => i.Field == "build.dictSizeMB" && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void Missing_publisher_is_warning_not_error()
    {
        using var dir = new TempDir();
        var project = ValidProject(dir);
        project.Publisher = "";
        var issues = ProjectValidator.Validate(project);
        Assert.Contains(issues, i => i.Field == "publisher" && i.Severity == ValidationSeverity.Warning);
        Assert.DoesNotContain(issues, i => i.Severity == ValidationSeverity.Error && i.Field == "publisher");
    }
}
