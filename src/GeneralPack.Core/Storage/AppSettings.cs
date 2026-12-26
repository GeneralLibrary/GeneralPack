using System.Text.Json;
using System.Text.Json.Serialization;

namespace GeneralPack.Core.Storage;

/// <summary>
/// 应用级设置与最近项目列表，存于 %APPDATA%\GeneralPack\。
/// </summary>
public sealed class AppSettings
{
    /// <summary>makensis.exe 显式路径；null 时按 NsisToolchain 的顺序自动定位。</summary>
    public string? NsisPath { get; set; }

    /// <summary>默认输出目录（新建项目时预填）。</summary>
    public string? DefaultOutputDir { get; set; }

    /// <summary>界面语言："zh-Hans" / "en"；null = 跟随系统（由 UI 层解析并应用）。</summary>
    public string? Language { get; set; }

    /// <summary>最近打开的项目（最多 10 条，新的在前）。</summary>
    public List<string> RecentProjects { get; set; } = [];

    public static string GetDirectory()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "GeneralPack");
    }

    public static string GetFilePath() => Path.Combine(GetDirectory(), "settings.json");

    public static AppSettings Load()
    {
        var path = GetFilePath();
        if (!File.Exists(path))
        {
            return new AppSettings();
        }
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options);
            settings ??= new AppSettings();
            settings.RecentProjects ??= [];
            return settings;
        }
        catch (JsonException)
        {
            // 设置文件损坏时回退到默认值，不让用户开不了应用；下次保存会覆盖
            return new AppSettings();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(GetDirectory());
        File.WriteAllText(GetFilePath(), JsonSerializer.Serialize(this, Options), Json.UTF8NoBom);
    }

    /// <summary>登记最近项目：去重、置顶、截断到 10 条。返回是否发生变化。</summary>
    public bool PushRecentProject(string path)
    {
        RecentProjects.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        RecentProjects.Insert(0, path);
        if (RecentProjects.Count > MaxRecent)
        {
            RecentProjects.RemoveRange(MaxRecent, RecentProjects.Count - MaxRecent);
        }
        return true;
    }

    public const int MaxRecent = 10;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };
}

