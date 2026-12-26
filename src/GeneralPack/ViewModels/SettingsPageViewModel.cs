using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GeneralPack.Core.Backends.Nsis;
using GeneralPack.Core.Storage;

namespace GeneralPack.ViewModels;

public partial class SettingsPageViewModel : PageViewModel
{
    private readonly AppSettings _settings;

    public SettingsPageViewModel(AppSettings settings)
    {
        _settings = settings;
        _nsisPath = settings.NsisPath ?? "";
        _defaultOutputDir = settings.DefaultOutputDir ?? "";
        Detect();
    }

    public override string Title => "设置";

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

    [RelayCommand]
    private void Detect()
    {
        var found = NsisToolchain.Locate(string.IsNullOrWhiteSpace(NsisPath) ? null : NsisPath.Trim());
        DetectedNsisPath = found ?? "未找到 makensis.exe（请在下方填写路径，或运行 tools/get-nsis.ps1）";
        if (found is not null)
        {
            DetectedVersion = NsisToolchain.QueryVersion(found) ?? "";
        }
        else
        {
            DetectedVersion = "";
        }
    }

    public void Save()
    {
        _settings.NsisPath = string.IsNullOrWhiteSpace(NsisPath) ? null : NsisPath.Trim();
        _settings.DefaultOutputDir = string.IsNullOrWhiteSpace(DefaultOutputDir) ? null : DefaultOutputDir.Trim();
        _settings.Save();
    }
}
