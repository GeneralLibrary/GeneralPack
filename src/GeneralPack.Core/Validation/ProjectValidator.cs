namespace GeneralPack.Core.Validation;

public enum ValidationSeverity
{
    Error,
    Warning,
}

/// <summary>一条校验结果。Field 用点号路径表示模型位置（如 "sources[0].path"），供 UI 定位到具体控件。</summary>
public sealed record ValidationIssue(ValidationSeverity Severity, string Field, string Message)
{
    public override string ToString() => $"{Severity switch { ValidationSeverity.Error => "错误", _ => "警告" }} [{Field}] {Message}";
}

/// <summary>
/// 项目校验：制作前必须无 Error 级问题。纯函数式（不修改模型、不做 IO 之外的检查——目录存在性属于 IO 检查）。
/// </summary>
public static class ProjectValidator
{
    public static IReadOnlyList<ValidationIssue> Validate(Models.InstallerProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var issues = new List<ValidationIssue>();

        // 基本信息
        if (string.IsNullOrWhiteSpace(project.Name))
        {
            issues.Add(new(ValidationSeverity.Error, "name", "应用名称不能为空。"));
        }
        else if (project.Name.AsSpan().IndexOfAny(InvalidNameChars) >= 0)
        {
            issues.Add(new(ValidationSeverity.Error, "name", $"应用名称含非法字符：{InvalidNameCharsAsString}"));
        }
        else if (project.Name.StartsWith('$'))
        {
            // NSIS 里 $ 是变量前缀，作为产物名与安装目录一部分都会出问题
            issues.Add(new(ValidationSeverity.Error, "name", "应用名称不能以 $ 开头。"));
        }

        if (string.IsNullOrWhiteSpace(project.Version))
        {
            issues.Add(new(ValidationSeverity.Error, "version", "版本号不能为空。"));
        }
        else if (!IsVersionLike(project.Version))
        {
            issues.Add(new(ValidationSeverity.Error, "version", "版本号格式应为 x.y.z（数字与点组成，如 1.2.0）。"));
        }
        if (string.IsNullOrWhiteSpace(project.Publisher))
        {
            issues.Add(new(ValidationSeverity.Warning, "publisher", "未填写出版者，卸载注册表信息将不完整。"));
        }

        // 源目录
        if (project.Sources.Count == 0)
        {
            issues.Add(new(ValidationSeverity.Error, "sources", "至少需要添加一个安装源目录。"));
        }
        for (var i = 0; i < project.Sources.Count; i++)
        {
            var source = project.Sources[i];
            var field = $"sources[{i}]";
            if (string.IsNullOrWhiteSpace(source.Path))
            {
                issues.Add(new(ValidationSeverity.Error, field + ".path", "源目录路径不能为空。"));
                continue;
            }
            if (!Directory.Exists(source.Path))
            {
                issues.Add(new(ValidationSeverity.Error, field + ".path", $"源目录不存在：{source.Path}"));
            }
            if (!string.IsNullOrEmpty(source.TargetDir) && source.TargetDir.AsSpan().IndexOfAny(InvalidRelPathChars) >= 0)
            {
                issues.Add(new(ValidationSeverity.Error, field + ".targetDir", $"目标子目录含非法字符（不能使用 : * ? \" < > |）：{source.TargetDir}"));
            }
        }

        // 安装选项
        var install = project.Install;
        if (string.IsNullOrWhiteSpace(install.Dir))
        {
            issues.Add(new(ValidationSeverity.Error, "install.dir", "安装目录不能为空。"));
        }
        else if (install.Dir.Contains('"'))
        {
            // 目录会以 InstallDir "..." 内联进脚本，引号会破坏语句（$ 等按 NSIS 表达式原样输出，属合法用法）
            issues.Add(new(ValidationSeverity.Error, "install.dir", "安装目录不能包含引号。"));
        }
        if (install.Languages.Count == 0)
        {
            issues.Add(new(ValidationSeverity.Error, "install.languages", "至少选择一种安装界面语言。"));
        }
        if (!string.IsNullOrEmpty(install.LicenseFile) && !File.Exists(install.LicenseFile))
        {
            issues.Add(new(ValidationSeverity.Error, "install.licenseFile", $"许可文件不存在：{install.LicenseFile}"));
        }

        // 快捷方式
        var shortcuts = project.Shortcuts;
        var wantsShortcut = shortcuts.Desktop || shortcuts.StartMenu || !string.IsNullOrWhiteSpace(shortcuts.RunAfter);
        if (wantsShortcut)
        {
            if (string.IsNullOrWhiteSpace(shortcuts.MainExe))
            {
                issues.Add(new(ValidationSeverity.Error, "shortcuts.mainExe", "使用快捷方式或装后运行时，必须指定主程序（相对安装目录的路径）。"));
            }
            else if (shortcuts.MainExe.AsSpan().IndexOfAny(InvalidRelPathChars) >= 0)
            {
                issues.Add(new(ValidationSeverity.Error, "shortcuts.mainExe", $"主程序路径含非法字符：{shortcuts.MainExe}"));
            }
        }

        // 构建选项
        var build = project.Build;
        if (string.IsNullOrWhiteSpace(build.OutputDir))
        {
            issues.Add(new(ValidationSeverity.Error, "build.outputDir", "输出目录不能为空。"));
        }
        else
        {
            var root = Path.GetPathRoot(Path.GetFullPath(build.OutputDir));
            if (root is null || !Directory.Exists(root))
            {
                issues.Add(new(ValidationSeverity.Error, "build.outputDir", $"输出目录所在磁盘不可用：{build.OutputDir}"));
            }
        }
        if (string.IsNullOrWhiteSpace(build.FileName))
        {
            issues.Add(new(ValidationSeverity.Error, "build.fileName", "输出文件名不能为空。"));
        }
        else if (build.FileName.AsSpan().IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            issues.Add(new(ValidationSeverity.Error, "build.fileName", "输出文件名包含路径分隔符或其它非法字符（请只填文件名，目录由输出目录决定）。"));
        }
        if (build.DictSizeMB is < 1 or > 256)
        {
            issues.Add(new(ValidationSeverity.Error, "build.dictSizeMB", "LZMA 字典大小应在 1–256 MB 之间。"));
        }
        if (!string.IsNullOrEmpty(build.Icon) && !File.Exists(build.Icon))
        {
            issues.Add(new(ValidationSeverity.Error, "build.icon", $"图标文件不存在：{build.Icon}"));
        }
        else if (!string.IsNullOrEmpty(build.Icon) && !Path.GetExtension(build.Icon).Equals(".ico", StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new(ValidationSeverity.Error, "build.icon", "图标必须是 .ico 文件。"));
        }

        // 多源目录的目标子目录冲突（两个源都映射到同一子目录会导致同名文件互相覆盖）
        var targetDirs = project.Sources
            .Where(s => !string.IsNullOrWhiteSpace(s.TargetDir))
            .GroupBy(s => s.TargetDir, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        foreach (var dir in targetDirs)
        {
            issues.Add(new(ValidationSeverity.Error, "sources", $"多个源目录映射到同一目标子目录：{dir}"));
        }

        return issues;
    }

    public static bool HasErrors(IReadOnlyList<ValidationIssue> issues) =>
        issues.Any(i => i.Severity == ValidationSeverity.Error);

    private static bool IsVersionLike(string version)
    {
        // 宽松校验：数字与点组成、2–4 段、每段非空且不超过 8 位
        var parts = version.Split('.');
        return parts.Length is >= 2 and <= 4 && parts.All(p => p.Length is >= 1 and <= 8 && p.All(char.IsDigit));
    }

    private const string InvalidNameChars = "\\/:*?\"<>|";
    private const string InvalidNameCharsAsString = "\\/:*?\"<>|";
    private const string InvalidRelPathChars = ":*?\"<>|";
}
