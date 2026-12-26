using System.Globalization;
using System.Reflection;
using Irihi.Lingua;

namespace GeneralPack.Localization;

/// <summary>
/// Lingua 语言管理器：JSON 资源在编译期生成强类型 key（Instance / Keys / UpdateCulture）。
/// 基底（invariant）= 简体中文；Strings.en.json = English。
/// </summary>
[LinguaManager("./Resources/Strings.json")]
public partial class LanguageManager;

/// <summary>
/// 本地化取值助手：启动时订阅全部 key 缓存当前值（语言切换时 BehaviorSubject 自动推送更新），
/// 供 ViewModel / code-behind 命令式取值；XAML 内静态文本用 {Translate {x:Static ...}} 标记扩展。
/// </summary>
public static class L
{
    private static readonly Dictionary<string, string> Cache = new(StringComparer.Ordinal);
    private static readonly List<IDisposable> Subscriptions = [];

    /// <summary>编译期冒烟：确认 generator 产出成员（构建失败即 API 变更信号）。</summary>
    private static readonly IObservable<string?> Smoke = LanguageManager.Instance.app_title;

    /// <summary>程序启动时调用一次：订阅全部 key 并缓存当前值。</summary>
    public static void Initialize()
    {
        if (Subscriptions.Count > 0)
        {
            return;
        }
        foreach (var field in typeof(LanguageManager.Keys).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.GetValue(null) is not LinguaKey key)
            {
                continue;
            }
            Subscriptions.Add(Observe(key.Key, v =>
            {
                if (v is not null)
                {
                    Cache[key.Key] = v;
                }
            }));
        }
    }

    /// <summary>按 key 订阅语言变化（onNext 在切换与初始化时各收到一次当前值）。</summary>
    public static IDisposable Observe(string key, Action<string?> onNext) =>
        LanguageManager.Instance!.GetObservable(key).Subscribe(new ActionObserver(onNext));

    /// <summary>取当前语言字符串（支持 {0} 占位插值）；key 缺失时回退原样输出便于发现问题。</summary>
    public static string S(string key, params object[] args)
    {
        var text = Cache.TryGetValue(key, out var v) ? v : key;
        return args.Length == 0 ? text : string.Format(text, args);
    }

    /// <summary>语言切换完成事件（UpdateCulture 返回、全部 key 缓存落定后同步触发；VM 在此重算缓存文本）。</summary>
    public static event Action? CultureChanged;

    /// <summary>应用语言：null = 跟随系统（zh 系→中文基底，其余→英文）。</summary>
    public static void ApplyLanguage(string? language)
    {
        var name = language ?? (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("zh", StringComparison.OrdinalIgnoreCase)
            ? "zh-Hans"
            : "en");
        LanguageManager.Instance!.UpdateCulture(new CultureInfo(name));
        // UpdateCulture 同步完成所有 key 的推送后缓存已是新语言；此时再广播，VM 重算不会读到旧值
        CultureChanged?.Invoke();
    }

    /// <summary>缓存观察者：语言切换推送的新值写进缓存（BehaviorSubject 语义，订阅即收当前值）。</summary>
    private sealed class ActionObserver(Action<string?> onNext) : IObserver<string?>
    {
        public void OnNext(string? value) => onNext(value);

        public void OnError(Exception error) { }

        public void OnCompleted() { }
    }
}
