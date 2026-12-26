namespace GeneralPack.Core;

/// <summary>
/// 带本地化键的异常：Message 存资源键（如 "core_conflict_fmt"），Args 供插值。
/// Core 不引用 UI 框架，具体文案由 UI 层按当前语言渲染（GeneralPack 的 L.S）。
/// </summary>
public sealed class LocalizedException : Exception
{
    public LocalizedException(string code, params object[] args) : base(code)
    {
        Code = code;
        Args = args;
    }

    /// <summary>资源键（JSON 分组展平后的下划线形式）。</summary>
    public string Code { get; }

    /// <summary>插值参数（对应键文案中的 {0} {1}…）。</summary>
    public object[] Args { get; }
}
