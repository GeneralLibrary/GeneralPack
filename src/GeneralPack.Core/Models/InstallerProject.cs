namespace GeneralPack.Core.Models;

/// <summary>安装范围：全机（需管理员）或当前用户。</summary>
public enum InstallScope
{
    PerMachine,
    PerUser,
}

/// <summary>目标体系结构，决定默认安装根目录与注册表视图。</summary>
public enum AppArch
{
    X64,
    X86,
}

/// <summary>NSIS 压缩算法。注意 makensis 的 SetCompressor 只支持 zlib / bzip2 / lzma。</summary>
public enum NsisCompressor
{
    Zlib,
    BZip2,
    Lzma,
}

/// <summary>
/// 安装包项目模型（.gpack 文件内容）。所有集合属性非 null（反序列化由 ProjectStore 保证）。
/// </summary>
public sealed class InstallerProject
{
    public string Name { get; set; } = "";
    public string Version { get; set; } = "1.0.0";
    public string Publisher { get; set; } = "";
    public string? Description { get; set; }

    public List<SourceFolder> Sources { get; set; } = [];
    public InstallOptions Install { get; set; } = new();
    public ShortcutOptions Shortcuts { get; set; } = new();
    public AdvancedOptions Advanced { get; set; } = new();
    public BuildOptions Build { get; set; } = new();
}

/// <summary>一个待安装的源目录。Exclude 为 glob 模式（相对该目录）。</summary>
public sealed class SourceFolder
{
    public string Path { get; set; } = "";
    /// <summary>安装目录下的目标子目录；null / 空表示安装根目录。</summary>
    public string? TargetDir { get; set; }
    public List<string> Exclude { get; set; } = [];
}

public sealed class InstallOptions
{
    public InstallScope Mode { get; set; } = InstallScope.PerMachine;
    public AppArch Arch { get; set; } = AppArch.X64;
    /// <summary>安装目录。可用占位符 {name}（项目名），如 "$PROGRAMFILES64\{name}"。</summary>
    public string Dir { get; set; } = "$PROGRAMFILES64\\{name}";
    public List<string> Languages { get; set; } = ["SimpChinese", "English"];
    /// <summary>许可文件（rtf/txt）；null 表示无许可页。</summary>
    public string? LicenseFile { get; set; }
    /// <summary>是否生成卸载段与卸载注册表项。</summary>
    public bool Uninstall { get; set; } = true;
}

public sealed class ShortcutOptions
{
    /// <summary>快捷方式指向的可执行文件（相对安装根目录），如 "MyApp.exe"。</summary>
    public string? MainExe { get; set; }
    /// <summary>是否提供对应快捷方式选项：true 时安装向导选项页显示该项且默认勾选（用户可取消），false 则完全不出现。</summary>
    public bool Desktop { get; set; } = true;
    public bool StartMenu { get; set; } = true;
    /// <summary>快捷方式显示的图标 .ico 文件路径；null 时用主程序自身图标。打包时嵌入安装包并释放到临时目录。</summary>
    public string? Icon { get; set; }
    /// <summary>装完后运行的可执行文件（相对安装根目录）；null 表示不运行（完成页无启动勾选）。</summary>
    public string? RunAfter { get; set; }
}

public sealed class AdvancedOptions
{
    /// <summary>自定义 NSIS 片段：安装动作之前（Section 内、文件复制前）。</summary>
    public string? BeforeInstall { get; set; }
    /// <summary>自定义 NSIS 片段：安装动作之后（文件复制完成后）。</summary>
    public string? AfterInstall { get; set; }
    /// <summary>自定义 NSIS 片段：卸载段末尾。</summary>
    public string? UninstallHook { get; set; }
}

public sealed class BuildOptions
{
    public string OutputDir { get; set; } = "";
    /// <summary>输出文件名模板，可用 {name} {version}。</summary>
    public string FileName { get; set; } = "{name}-Setup-{version}.exe";
    public NsisCompressor Compressor { get; set; } = NsisCompressor.Lzma;
    /// <summary>
    /// 固实压缩：压缩率略高，但压缩集中在编译末段且无法报告实时进度（makensis 实测，见 docs/落地方案.md §3.6）。
    /// 默认 false 以获得实时进度。
    /// </summary>
    public bool Solid { get; set; } = false;
    /// <summary>LZMA 字典大小（MB），仅 Compressor=Lzma 时生效。</summary>
    public int DictSizeMB { get; set; } = 16;
    public string? Icon { get; set; }
    /// <summary>制作成功后执行的命令（用于挂 signtool 签名），支持 {output} 占位符。</summary>
    public string? PostBuildCommand { get; set; }
}
