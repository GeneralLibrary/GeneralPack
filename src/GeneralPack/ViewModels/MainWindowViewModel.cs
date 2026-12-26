using CommunityToolkit.Mvvm.ComponentModel;
using GeneralPack.Core.Storage;
using GeneralPack.Localization;

namespace GeneralPack.ViewModels;

/// <summary>导航页基类：标题（按当前语言本地化）。</summary>
public abstract class PageViewModel : ObservableObject
{
    public string Title { get; private set; } = "";

    /// <summary>设置本地化标题：立即取当前语言值，并在语言切换时自动刷新（BehaviorSubject 推送）。</summary>
    protected void SetTitleKey(string key)
    {
        Title = L.S(key);
        OnPropertyChanged(nameof(Title));
        LanguageManager.Instance.GetObservable(key).Subscribe(new TitleObserver(this));
    }

    private sealed class TitleObserver(PageViewModel owner) : IObserver<string?>
    {
        public void OnNext(string? value)
        {
            if (value is not null)
            {
                owner.Title = value;
                owner.OnPropertyChanged(nameof(Title));
            }
        }

        public void OnError(Exception error) { }

        public void OnCompleted() { }
    }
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
