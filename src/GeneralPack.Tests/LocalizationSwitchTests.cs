using GeneralPack.Core.Storage;
using GeneralPack.Localization;
using GeneralPack.ViewModels;
using Xunit;

namespace GeneralPack.Tests;

/// <summary>
/// 运行时语言切换：L.ApplyLanguage 后 VM 的标题/状态/阶段文本要在当前线程内同步更新
/// （factory 模式 + SetTitleKey 订阅的效果验证；axaml 的 {Translate} 由 Lingua 框架保证）。
/// 测试进程独立，不影响真实应用设置。
/// </summary>
public class LocalizationSwitchTests
{
    [Fact]
    public void Language_switch_updates_build_page_texts()
    {
        L.Initialize();
        try
        {
            var vm = new BuildPageViewModel(new AppSettings());

            L.ApplyLanguage("en");
            Assert.Equal("Build", vm.Title);
            Assert.Equal("New project not saved", vm.StatusText);
            Assert.Equal("Unsaved new project", vm.ProjectTitle);
            vm.Stage = BuildStage.Compiling;
            Assert.Equal("Compiling installer…", vm.StageText);

            L.ApplyLanguage("zh-Hans");
            Assert.Equal("制作", vm.Title);
            Assert.Equal("新建项目尚未保存", vm.StatusText);
            Assert.Equal("未保存的新项目", vm.ProjectTitle);
            Assert.Equal("正在编译安装包…", vm.StageText);

            // 校验结果列表的语言切换重渲染（factory 的另一条路径）
            vm.Project.Name = "$app"; // 以 $ 开头触发 name 校验错误
            vm.ValidateCommand.Execute(null);
            Assert.Contains(vm.IssueItems, i => i.DisplayText.Contains("应用名称"));
            L.ApplyLanguage("en");
            Assert.Contains(vm.IssueItems, i => i.DisplayText.Contains("cannot start with"));
        }
        finally
        {
            L.ApplyLanguage("zh-Hans"); // 还原，避免影响同进程内依赖默认语言的用例
        }
    }
}
