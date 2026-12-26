namespace GeneralPack.Core.Validation;

public enum ValidationSeverity
{
    Error,
    Warning,
}

/// <summary>
/// 一条校验结果。Field 用点号路径表示模型位置（如 "sources[0].path"），供 UI 定位到具体控件。
/// Code 是本地化资源键（JSON 展平形式，如 "validator_name_required"），Args 对应文案中的 {0} {1}…；
/// Core 不存具体文案——UI 层按当前语言渲染（GeneralPack 的 L.S）。
/// </summary>
public sealed record ValidationIssue(ValidationSeverity Severity, string Field, string Code, params object[] Args)
{
    public override string ToString() => $"{Severity} [{Field}] {Code}";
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
            issues.Add(new(ValidationSeverity.Error, "name", "validator_name_required"));
        }
        else if (project.Name.AsSpan().IndexOfAny(InvalidNameChars) >= 0)
        {
            issues.Add(new(ValidationSeverity.Error, "name", "validator_name_invalid_fmt", InvalidNameCharsAsString));
        }
        else if (project.Name.StartsWith('$'))
        {
            // NSIS 里 $ 是变量前缀，作为产物名与安装目录一部分都会出问题
            issues.Add(new(ValidationSeverity.Error, "name", "validator_name_dollar"));
        }

        if (string.IsNullOrWhiteSpace(project.Version))
        {
            issues.Add(new(ValidationSeverity.Error, "version", "validator_version_required"));
        }
        else if (!IsVersionLike(project.Version))
        {
            issues.Add(new(ValidationSeverity.Error, "version", "validator_version_format"));
        }
        if (string.IsNullOrWhiteSpace(project.Publisher))
        {
            issues.Add(new(ValidationSeverity.Warning, "publisher", "validator_publisher_missing"));
        }

        // 源目录
        if (project.Sources.Count == 0)
        {
            issues.Add(new(ValidationSeverity.Error, "sources", "validator_sources_required"));
        }
        for (var i = 0; i < project.Sources.Count; i++)
        {
            var source = project.Sources[i];
            var field = $"sources[{i}]";
            if (string.IsNullOrWhiteSpace(source.Path))
            {
                issues.Add(new(ValidationSeverity.Error, field + ".path", "validator_source_path_required"));
                continue;
            }
            if (!Directory.Exists(source.Path))
            {
                issues.Add(new(ValidationSeverity.Error, field + ".path", "validator_source_not_found_fmt", source.Path));
            }
            if (!string.IsNullOrEmpty(source.TargetDir) && source.TargetDir.AsSpan().IndexOfAny(InvalidRelPathChars) >= 0)
            {
                issues.Add(new(ValidationSeverity.Error, field + ".targetDir", "validator_target_invalid_fmt", source.TargetDir));
            }
        }

        // 安装选项
        var install = project.Install;
        if (string.IsNullOrWhiteSpace(install.Dir))
        {
            issues.Add(new(ValidationSeverity.Error, "install.dir", "validator_dir_required"));
        }
        else if (install.Dir.Contains('"'))
        {
            // 目录会以 InstallDir "..." 内联进脚本，引号会破坏语句（$ 等按 NSIS 表达式原样输出，属合法用法）
            issues.Add(new(ValidationSeverity.Error, "install.dir", "validator_dir_quotes"));
        }
        if (install.Languages.Count == 0)
        {
            issues.Add(new(ValidationSeverity.Error, "install.languages", "validator_languages_required"));
        }
        if (!string.IsNullOrEmpty(install.LicenseFile) && !File.Exists(install.LicenseFile))
        {
            issues.Add(new(ValidationSeverity.Error, "install.licenseFile", "validator_license_not_found_fmt", install.LicenseFile));
        }

        // 快捷方式
        var shortcuts = project.Shortcuts;
        var wantsShortcut = shortcuts.Desktop || shortcuts.StartMenu || !string.IsNullOrWhiteSpace(shortcuts.RunAfter);
        if (wantsShortcut)
        {
            if (string.IsNullOrWhiteSpace(shortcuts.MainExe))
            {
                issues.Add(new(ValidationSeverity.Error, "shortcuts.mainExe", "validator_main_exe_required"));
            }
            else if (shortcuts.MainExe.AsSpan().IndexOfAny(InvalidRelPathChars) >= 0)
            {
                issues.Add(new(ValidationSeverity.Error, "shortcuts.mainExe", "validator_main_exe_invalid_fmt", shortcuts.MainExe));
            }
        }
        if (!string.IsNullOrEmpty(shortcuts.Icon))
        {
            if (!File.Exists(shortcuts.Icon))
            {
                issues.Add(new(ValidationSeverity.Error, "shortcuts.icon", "validator_icon_not_found_fmt", shortcuts.Icon));
            }
            else if (!Path.GetExtension(shortcuts.Icon).Equals(".ico", StringComparison.OrdinalIgnoreCase))
            {
                issues.Add(new(ValidationSeverity.Error, "shortcuts.icon", "validator_icon_not_ico"));
            }
            if (!wantsShortcut || string.IsNullOrWhiteSpace(shortcuts.MainExe) || (!shortcuts.Desktop && !shortcuts.StartMenu))
            {
                // 图标只被快捷方式使用；此时不会创建任何快捷方式，设置将被静默忽略
                issues.Add(new(ValidationSeverity.Warning, "shortcuts.icon", "validator_icon_ignored"));
            }
        }

        // 构建选项
        var build = project.Build;
        if (string.IsNullOrWhiteSpace(build.OutputDir))
        {
            issues.Add(new(ValidationSeverity.Error, "build.outputDir", "validator_output_required"));
        }
        else
        {
            var root = Path.GetPathRoot(Path.GetFullPath(build.OutputDir));
            if (root is null || !Directory.Exists(root))
            {
                issues.Add(new(ValidationSeverity.Error, "build.outputDir", "validator_output_drive_fmt", build.OutputDir));
            }
        }
        if (string.IsNullOrWhiteSpace(build.FileName))
        {
            issues.Add(new(ValidationSeverity.Error, "build.fileName", "validator_filename_required"));
        }
        else if (build.FileName.AsSpan().IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            issues.Add(new(ValidationSeverity.Error, "build.fileName", "validator_filename_invalid"));
        }
        if (build.DictSizeMB is < 1 or > 256)
        {
            issues.Add(new(ValidationSeverity.Error, "build.dictSizeMB", "validator_dict_range"));
        }
        if (!string.IsNullOrEmpty(build.Icon) && !File.Exists(build.Icon))
        {
            issues.Add(new(ValidationSeverity.Error, "build.icon", "validator_build_icon_not_found_fmt", build.Icon));
        }
        else if (!string.IsNullOrEmpty(build.Icon) && !Path.GetExtension(build.Icon).Equals(".ico", StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new(ValidationSeverity.Error, "build.icon", "validator_build_icon_not_ico"));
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
            issues.Add(new(ValidationSeverity.Error, "sources", "validator_target_conflict_fmt", dir));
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
