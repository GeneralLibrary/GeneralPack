using CommunityToolkit.Mvvm.ComponentModel;
using GeneralPack.Core.Storage;

namespace GeneralPack.ViewModels;

/// <summary>导航页基类：标题 + 图标枚举名。</summary>
public abstract class PageViewModel : ObservableObject
{
    public abstract string Title { get; }
}

public partial class MainWindowViewModel : ObservableObject
{
    public MainWindowViewModel()
    {
        var settings = AppSettings.Load();
        ProjectsPage = new ProjectsPageViewModel(settings);
        BuildPage = new BuildPageViewModel(settings);
        SettingsPage = new SettingsPageViewModel(settings);
        CurrentPage = ProjectsPage;

        // 启动恢复：最近项目存在时直接回到制作页（项目已加载），常见编辑器行为
        if (settings.RecentProjects.Count > 0 && File.Exists(settings.RecentProjects[0]))
        {
            BuildPage.OpenFrom(settings.RecentProjects[0]);
            CurrentPage = BuildPage;
        }

        // 项目页打开/新建后：先把项目加载进制作页，再切换过去（只切页不加载是交互断裂）
        ProjectsPage.OpenRequested += path =>
        {
            BuildPage.OpenFrom(path);
            CurrentPage = BuildPage;
        };
    }

    public ProjectsPageViewModel ProjectsPage { get; }
    public BuildPageViewModel BuildPage { get; }
    public SettingsPageViewModel SettingsPage { get; }

    [ObservableProperty]
    private PageViewModel _currentPage;

    /// <summary>侧栏导航项（与页面一一对应）。</summary>
    public IReadOnlyList<PageViewModel> Pages => [ProjectsPage, BuildPage, SettingsPage];

    public void SaveSettings()
    {
        SettingsPage.Save();
        ProjectsPage.SaveSettings();
    }
}
