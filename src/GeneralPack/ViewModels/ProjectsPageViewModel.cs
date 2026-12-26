using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GeneralPack.Core.Storage;
using GeneralPack.Localization;

namespace GeneralPack.ViewModels;

/// <summary>
/// 项目页：最近项目列表 + 新建/打开。文件对话框由 View 的 code-behind 调 StorageProvider 完成，
/// 结果通过这里的方法接管（VM 不依赖 Window）。
/// </summary>
public partial class ProjectsPageViewModel : PageViewModel
{
    private readonly AppSettings _settings;

    public ProjectsPageViewModel(AppSettings settings)
    {
        _settings = settings;
        _recentProjects = [.. settings.RecentProjects];
        SetTitleKey("nav_projects");
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRecent))]
    private IReadOnlyList<string> _recentProjects;

    public bool HasRecent => RecentProjects.Count > 0;

    /// <summary>新建项目完成后（View 负责对话框与落盘），把文件交给制作页。</summary>
    public event Action<string>? OpenRequested;

    /// <summary>登记最近项目并刷新列表。</summary>
    public void PushRecent(string path)
    {
        _settings.PushRecentProject(path);
        RecentProjects = [.. _settings.RecentProjects];
        SaveSettings();
        OpenRequested?.Invoke(path);
    }

    public void OpenExisting(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }
        PushRecent(Path.GetFullPath(path));
    }

    public void SaveSettings() => _settings.Save();

    public void Forget(string path)
    {
        _settings.RecentProjects.Remove(path);
        RecentProjects = [.. _settings.RecentProjects];
        SaveSettings();
    }
}
