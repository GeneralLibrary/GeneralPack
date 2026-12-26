using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GeneralPack.Core.Backends.Nsis;
using GeneralPack.Core.Storage;
using GeneralPack.Localization;

namespace GeneralPack.ViewModels;

public partial class SettingsPageViewModel : PageViewModel
{
    private readonly AppSettings _settings;

    /// <summary>最近一次 Detect 的结果路径（null = 未找到；语言切换时用于重写提示文案）。</summary>
    private string? _lastDetectFound;

    public SettingsPageViewModel(AppSettings settings)
    {
        _settings = settings;
        _nsisPath = settings.NsisPath ?? "";
        _defaultOutputDir = settings.DefaultOutputDir ?? "";
        SetTitleKey("nav_settings");
        // 语言切换：未找到 makensis 的提示要跟着换语言
        L.CultureChanged += () =>
        {
            if (_lastDetectFound is null)
            {
                DetectedNsisPath = L.S("settings_nsis_not_found");
            }
        };
        Detect();
    }

    /// <summary>makensis.exe 显式路径（留空 = 自动定位）。</summary>
    [ObservableProperty]
    private string _nsisPath;

    [ObservableProperty]
    private string _defaultOutputDir;

    /// <summary>自动定位结果（展示用）。</summary>
    [ObservableProperty]
    private string _detectedNsisPath = "";

    [ObservableProperty]
    private string _detectedVersion = "";

    /// <summary>
    /// 界面语言下拉索引：0=跟随系统（null）/ 1=简体中文 / 2=English。
    /// 切换即时生效并立即落盘（不等离开页面）。
    /// </summary>
    public int LanguageIndex
    {
        get => _settings.Language switch
        {
            "zh-Hans" => 1,
            "en" => 2,
            _ => 0,
        };
        set
        {
            if (value < 0)
            {
                return;
            }
            _settings.Language = value switch
            {
                1 => "zh-Hans",
                2 => "en",
                _ => null,
            };
            _settings.Save();
            L.ApplyLanguage(_settings.Language);
            OnPropertyChanged();
        }
    }

    [RelayCommand]
    private void Detect()
    {
        var found = NsisToolchain.Locate(string.IsNullOrWhiteSpace(NsisPath) ? null : NsisPath.Trim());
        _lastDetectFound = found;
        DetectedNsisPath = found ?? L.S("settings_nsis_not_found");
        DetectedVersion = found is not null ? NsisToolchain.QueryVersion(found) ?? "" : "";
    }

    public void Save()
    {
        _settings.NsisPath = string.IsNullOrWhiteSpace(NsisPath) ? null : NsisPath.Trim();
        _settings.DefaultOutputDir = string.IsNullOrWhiteSpace(DefaultOutputDir) ? null : DefaultOutputDir.Trim();
        _settings.Save();
    }
}
