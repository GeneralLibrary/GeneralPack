using System.Text.Json;
using System.Text.Json.Serialization;
using GeneralPack.Core.Models;

namespace GeneralPack.Core.Storage;

/// <summary>
/// .gpack 项目文件的读写。JSON UTF-8（无 BOM）、camelCase 属性名、缩进两格；
/// 枚举序列化为字符串，保证文件可手工阅读与 diff。
/// </summary>
public static class ProjectStore
{
    public static readonly string DefaultExtension = ".gpack";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static void Save(string path, InstallerProject project)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(project);
        var json = JsonSerializer.Serialize(project, Options);
        File.WriteAllText(path, json, Json.UTF8NoBom);
    }

    public static InstallerProject Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var json = File.ReadAllText(path);
        var project = JsonSerializer.Deserialize<InstallerProject>(json, Options)
                      ?? throw new LocalizedException("core_invalid_project_fmt", path);
        // 反序列化可能留下 null 集合（显式 null 字段），统一恢复为空集合，避免使用方到处判空
        project.Sources ??= [];
        project.Install ??= new InstallOptions();
        project.Install.Languages ??= ["SimpChinese", "English"];
        project.Shortcuts ??= new ShortcutOptions();
        project.Advanced ??= new AdvancedOptions();
        project.Build ??= new BuildOptions();
        return project;
    }
}

internal static class Json
{
    /// <summary>UTF-8 无 BOM：BOM 会让部分工具链（以及某些 NSIS 相关脚本处理）把首字符当乱码。</summary>
    public static readonly System.Text.Encoding UTF8NoBom = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
}
