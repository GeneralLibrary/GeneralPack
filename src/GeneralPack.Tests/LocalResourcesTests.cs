using System.Text.Json;
using Xunit;

namespace GeneralPack.Tests;

/// <summary>
/// 本地化资源完整性：中英两份 JSON 的键集合必须一致、值非空。
/// 键名即 Lingua 生成的强类型 key（分组展平为下划线形式）。
/// </summary>
public class LocalResourcesTests
{
    private static string FindResource(string fileName)
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null)
        {
            var candidate = Path.Combine(dir, "src", "GeneralPack", "Resources", fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
            dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
        }
        throw new FileNotFoundException($"资源文件未找到：{fileName}");
    }

    private static Dictionary<string, string> Flatten(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        Walk(doc.RootElement, "", result);
        return result;

        static void Walk(JsonElement element, string prefix, Dictionary<string, string> result)
        {
            foreach (var property in element.EnumerateObject())
            {
                var key = prefix.Length == 0 ? property.Name : prefix + "_" + property.Name;
                switch (property.Value.ValueKind)
                {
                    case JsonValueKind.String:
                        result[key] = property.Value.GetString()!;
                        break;
                    case JsonValueKind.Object:
                        Walk(property.Value, key, result);
                        break;
                    default:
                        Assert.Fail($"资源值必须是字符串：{key}");
                        break;
                }
            }
        }
    }

    [Fact]
    public void Zh_and_en_have_identical_key_sets()
    {
        var zh = Flatten(FindResource("Strings.json"));
        var en = Flatten(FindResource("Strings.en.json"));
        Assert.Equal(zh.Keys.OrderBy(k => k), en.Keys.OrderBy(k => k));
    }

    [Fact]
    public void Values_are_not_empty()
    {
        foreach (var (path, name) in new[] { (FindResource("Strings.json"), "zh"), (FindResource("Strings.en.json"), "en") })
        {
            foreach (var (key, value) in Flatten(path))
            {
                Assert.True(value.Length > 0, $"{name} 资源值为空：{key}");
            }
        }
    }

    [Fact]
    public void Key_groups_referenced_by_code_exist()
    {
        // 代码引用的高频 key 抽查（含 validator / core / status / dialog 组），防止改名后引用悬空
        var zh = Flatten(FindResource("Strings.json"));
        string[] expected =
        [
            "common_save", "common_validate", "common_choose", "common_error", "common_warning",
            "nav_build", "nav_projects", "nav_settings",
            "build_title", "build_label_compressor", "build_metric_cpu", "build_result_back",
            "stage_validating", "stage_done",
            "status_opened", "status_fresh", "status_ready",
            "result_success_fmt", "result_failed_fmt", "result_makensis_missing",
            "dialog_save_title", "dialog_preview_title",
            "validator_name_required", "validator_icon_ignored", "validator_target_conflict_fmt",
            "core_conflict_fmt", "core_exit_code_fmt", "core_unknown_error",
            "settings_label_language", "settings_lang_auto",
        ];
        foreach (var key in expected)
        {
            Assert.True(zh.ContainsKey(key), $"缺少资源键：{key}");
        }
    }
}
