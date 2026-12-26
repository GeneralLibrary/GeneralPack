namespace GeneralPack.Core.Backends.Nsis;

/// <summary>NSIS 字符串转义：$ 是变量前缀（$ → $$），双引号结束字符串（" → $\"）。</summary>
public static class NsisString
{
    public static string Escape(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Replace("$", "$$").Replace("\"", "$\\\"");
    }
}
