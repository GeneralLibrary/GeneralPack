using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GeneralPack.Core;
using GeneralPack.Core.Backends.Nsis;
using GeneralPack.Core.Build;
using GeneralPack.Core.Files;
using GeneralPack.Core.Models;
using GeneralPack.Core.Storage;
using GeneralPack.Core.Validation;
using GeneralPack.Localization;

namespace GeneralPack.ViewModels;

/// <summary>制作流程阶段（等待提示与进度条文案）。</summary>
public enum BuildStage
{
    Idle,
    Validating,
    Scanning,
    Generating,
    Compiling,
    Done,
}

/// <summary>校验结果展示项（UI 层按当前语言渲染 ValidationIssue；语言切换时由 VM 重建）。</summary>
public sealed record IssueItem(string DisplayText);

/// <summary>
/// 制作页：项目编辑 + 制作流水线（校验 → 扫描 → 生成脚本 → makensis 编译 → 采样）。
/// 点击「制作」立即置 IsBuilding 弹出等待遮罩；重活全部在后台线程；
/// 采样由 MetricsSampler 后台定时进行，UI 用渲染定时器拉快照（编译再重也不卡界面）。
/// 用户可见文案走 L.S；状态类文本用 factory 模式（赋值时 + 语言切换时各求值一次）。
/// </summary>
public partial class BuildPageViewModel : PageViewModel
{
    private readonly AppSettings _settings;

    public BuildPageViewModel(AppSettings settings)
    {
        _settings = settings;
        Project = NewDefaultProject();
        _issues = [];
        SetTitleKey("nav_build");
        SetStatus(() => L.S("status_fresh"));

        // 语言切换：重算阶段/状态/结果/校验列表等缓存文本（标题基类已自理）
        L.CultureChanged += OnLanguageChanged;
    }

    /// <summary>当前编辑的项目模型。</summary>
    public InstallerProject Project { get; private set; }

    /// <summary>.gpack 文件路径；null 表示尚未保存过。</summary>
    [ObservableProperty]
    private string? _projectFilePath;

    [ObservableProperty]
    private string? _projectName;

    /// <summary>校验结果（原始 issue，供语言切换重渲染）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIssues))]
    private ObservableCollection<ValidationIssue> _issues;

    /// <summary>校验结果的本地化展示列表（校验完成与语言切换时重建）。</summary>
    [ObservableProperty]
    private ObservableCollection<IssueItem> _issueItems = [];

    public bool HasIssues => Issues.Count > 0;

    /// <summary>状态栏文字（赋值须经 SetStatus，保留 factory 供语言切换重算）。</summary>
    [ObservableProperty]
    private string _statusText = "";

    private Func<string>? _statusFactory;

    private void SetStatus(Func<string> factory)
    {
        _statusFactory = factory;
        StatusText = factory();
    }

    /// <summary>操作栏标题。</summary>
    public string ProjectTitle => ProjectFilePath ?? L.S("status_unsaved_new");

    partial void OnProjectFilePathChanged(string? value) => OnPropertyChanged(nameof(ProjectTitle));

    // ==================== 制作状态机 ====================

    /// <summary>制作进行中（等待遮罩与按钮禁用开关）。</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BuildCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    [NotifyPropertyChangedFor(nameof(ShowBuildPanel))]
    [NotifyPropertyChangedFor(nameof(PanelRows))]
    private bool _isBuilding;

    /// <summary>制作面板可见性：制作中或刚完成（结果卡要留在面板里，不能随 IsBuilding 消失）。</summary>
    public bool ShowBuildPanel => IsBuilding || HasResult;

    /// <summary>
    /// 制作面板行高：制作中曲线区占满剩余（*,*）；完成后曲线区收起为自适应（结果卡紧凑，不产生大片留白）。
    /// </summary>
    public string PanelRows => HasResult ? "Auto,Auto,Auto,Auto" : "Auto,Auto,*,Auto";

    public BuildStage Stage
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(StageText));
            }
        }
    } = BuildStage.Idle;

    public string StageText => Stage switch
    {
        BuildStage.Validating => L.S("stage_validating"),
        BuildStage.Scanning => L.S("stage_scanning"),
        BuildStage.Generating => L.S("stage_generating"),
        BuildStage.Compiling => L.S("stage_compiling"),
        BuildStage.Done => L.S("stage_done"),
        _ => "",
    };

    /// <summary>总体进度 0–100（非 solid 编译期按已压缩字节估算）。</summary>
    [ObservableProperty]
    private double _buildPercent;

    [ObservableProperty]
    private string _currentFileText = "";

    [ObservableProperty]
    private string _cpuText = "—";

    [ObservableProperty]
    private string _memText = "—";

    [ObservableProperty]
    private string _sizeText = "—";

    /// <summary>日志面板（追加式纯文本，量级可控；保持发出时语言，不随切换回溯翻译）。</summary>
    [ObservableProperty]
    private string _logText = "";

    /// <summary>结果卡（成功/失败共用，null 隐藏；赋值须经 SetResult 保留 factory）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult))]
    [NotifyPropertyChangedFor(nameof(ShowBuildPanel))]
    [NotifyPropertyChangedFor(nameof(PanelRows))]
    private string? _resultSummary;

    private Func<string>? _resultFactory;

    private void SetResult(Func<string> factory)
    {
        _resultFactory = factory;
        ResultSummary = factory();
    }

    [ObservableProperty]
    private string? _outputFilePath;

    public bool HasResult => ResultSummary is not null;

    /// <summary>采样快照（View 的渲染定时器拉取，UI 线程安全副本）。</summary>
    public IReadOnlyList<MetricsSample> Samples { get; private set; } = [];

    public MetricsSample? LatestSample { get; private set; }

    private CancellationTokenSource? _buildCts;
    /// <summary>最新已压缩字节（编译输出线程与采样线程并发访问，用 Interlocked）。</summary>
    private long _latestCompressedBytes;

    partial void OnProjectNameChanged(string? value)
    {
        if (value is not null)
        {
            Project.Name = value;
        }
    }

    // ==================== 语言切换 ====================

    private void OnLanguageChanged()
    {
        OnPropertyChanged(nameof(ProjectTitle));
        OnPropertyChanged(nameof(StageText));
        RefreshIssueItems();
        if (_statusFactory is not null)
        {
            StatusText = _statusFactory();
        }
        if (_resultFactory is not null)
        {
            ResultSummary = _resultFactory();
        }
    }

    /// <summary>校验 issue → 当前语言的展示行（含严重级标签与字段定位）。</summary>
    private static IssueItem ToIssueItem(ValidationIssue i) => new(
        $"{L.S(i.Severity == ValidationSeverity.Error ? "common_error" : "common_warning")} [{i.Field}] {L.S(i.Code, i.Args)}");

    /// <summary>校验 issue → 当前语言的正文（[field] 文案，不含严重级前缀）。</summary>
    private static string IssueBody(ValidationIssue i) => $"[{i.Field}] {L.S(i.Code, i.Args)}";

    private void RefreshIssueItems() => IssueItems = [.. Issues.Select(ToIssueItem)];

    // ==================== 项目文件 ====================

    public static BuildPageViewModel Load(AppSettings settings, string path)
    {
        var project = ProjectStore.Load(path);
        if (project.Sources.Count == 0)
        {
            project.Sources.Add(new SourceFolder());
        }
        var vm = new BuildPageViewModel(settings)
        {
            ProjectFilePath = Path.GetFullPath(path),
            Project = project,
        };
        vm.ProjectName = vm.Project.Name;
        vm.SetStatus(() => L.S("status_opened"));
        return vm;
    }

    private static InstallerProject NewDefaultProject()
    {
        var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        return new InstallerProject
        {
            Sources = [new SourceFolder()],
            Build = { OutputDir = Path.Combine(docs, "GeneralPack Output") },
        };
    }

    public bool Save()
    {
        if (string.IsNullOrEmpty(ProjectFilePath))
        {
            SetStatus(() => L.S("status_need_save_path"));
            return false;
        }
        Project.Name = ProjectName ?? Project.Name;
        ProjectStore.Save(ProjectFilePath, Project);
        var fileName = Path.GetFileName(ProjectFilePath);
        SetStatus(() => L.S("status_saved_fmt", fileName));
        return true;
    }

    public void SaveTo(string path)
    {
        ProjectFilePath = Path.GetFullPath(path);
        Save();
    }

    public void OpenFrom(string path)
    {
        ProjectFilePath = Path.GetFullPath(path);
        Project = ProjectStore.Load(path);
        if (Project.Sources.Count == 0)
        {
            Project.Sources.Add(new SourceFolder());
        }
        ProjectName = Project.Name;
        Issues.Clear();
        RefreshIssueItems();
        SetStatus(() => L.S("status_opened"));
        OnPropertyChanged(nameof(Project));
        OnPropertyChanged(nameof(ModeIndex));
        OnPropertyChanged(nameof(ArchIndex));
        OnPropertyChanged(nameof(HasIssues));
    }

    /// <summary>安装范围下拉的索引（ComboBox ↔ 枚举的桥）。</summary>
    public int ModeIndex
    {
        get => (int)Project.Install.Mode;
        set
        {
            if (value >= 0)
            {
                Project.Install.Mode = (InstallScope)value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>体系结构下拉的索引。</summary>
    public int ArchIndex
    {
        get => (int)Project.Install.Arch;
        set
        {
            if (value >= 0)
            {
                Project.Install.Arch = (AppArch)value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>压缩算法下拉的索引（BuildView 的 LZMA/zlib/bzip2 顺序）。</summary>
    public int CompressorIndex
    {
        get => Project.Build.Compressor switch
        {
            NsisCompressor.Lzma => 0,
            NsisCompressor.Zlib => 1,
            _ => 2,
        };
        set
        {
            Project.Build.Compressor = value switch
            {
                1 => NsisCompressor.Zlib,
                2 => NsisCompressor.BZip2,
                _ => NsisCompressor.Lzma,
            };
            OnPropertyChanged();
        }
    }

    // ==================== 命令 ====================

    [RelayCommand]
    private void Validate()
    {
        Project.Name = ProjectName ?? Project.Name;
        var issues = ProjectValidator.Validate(Project);
        Issues = [.. issues];
        RefreshIssueItems();
        SetStatus(() => issues.Count == 0
            ? L.S("status_validate_ok")
            : L.S("status_validate_issues_fmt",
                issues.Count(i => i.Severity == ValidationSeverity.Error),
                issues.Count(i => i.Severity == ValidationSeverity.Warning)));
    }

    /// <summary>为弹窗生成 NSIS 脚本预览。返回 false 时 error 含原因（基本信息缺失或生成异常）。</summary>
    public bool TryGenerateScriptPreview(out string script, out string error)
    {
        script = "";
        error = "";
        Project.Name = ProjectName ?? Project.Name;
        var issues = ProjectValidator.Validate(Project);
        var errors = issues.Where(i => i.Severity == ValidationSeverity.Error && !i.Field.StartsWith("sources", StringComparison.Ordinal)).ToList();
        if (errors.Count > 0)
        {
            error = L.S("result_fix_first_fmt", string.Join(Environment.NewLine, errors.Select(i => "- " + L.S(i.Code, i.Args))));
            return false;
        }
        try
        {
            var existing = Project.Sources.Where(s => !string.IsNullOrWhiteSpace(s.Path) && Directory.Exists(s.Path)).ToList();
            var scan = SourceScanner.Scan(existing);
            script = NsisScriptGenerator.Generate(Project, scan, ResolveOutputPath(scan), Project.Install.LicenseFile, Project.Build.Icon);
            return true;
        }
        catch (LocalizedException lex)
        {
            error = L.S("result_gen_failed_fmt", L.S(lex.Code, lex.Args));
            return false;
        }
        catch (Exception ex)
        {
            error = L.S("result_gen_failed_fmt", ex.Message);
            return false;
        }
    }

    private string ResolveOutputPath(ScanResult scan)
    {
        var fileName = NsisScriptGenerator.ExpandPlaceholders(
            string.IsNullOrWhiteSpace(Project.Build.FileName) ? "{name}-Setup-{version}.exe" : Project.Build.FileName, Project);
        var outputDir = string.IsNullOrWhiteSpace(Project.Build.OutputDir) ? "." : Project.Build.OutputDir;
        return Path.Combine(outputDir, fileName);
    }

    /// <summary>点击「制作」：立即进入等待态，然后后台执行 校验→扫描→生成→编译。</summary>
    [RelayCommand(CanExecute = nameof(CanBuild))]
    private async Task BuildAsync()
    {
        Project.Name = ProjectName ?? Project.Name;
        IsBuilding = true;
        HasOutputPath = false;
        _resultFactory = null;
        ResultSummary = null;
        LogText = "";
        BuildPercent = 0;
        CurrentFileText = "";
        _latestCompressedBytes = 0;
        Samples = [];
        LatestSample = null;
        _buildCts = new CancellationTokenSource();

        try
        {
            // 1. 校验（快，仍在后台跑，保证遮罩出现的第一帧没有同步开销）
            Stage = BuildStage.Validating;
            var validationErrors = await Task.Run(() =>
                ProjectValidator.Validate(Project).Where(i => i.Severity == ValidationSeverity.Error).ToList(),
                _buildCts.Token);
            if (validationErrors.Count > 0)
            {
                Issues = [.. validationErrors];
                RefreshIssueItems();
                Finish(false, () => L.S("result_validate_failed_fmt", string.Join("\n", validationErrors.Select(IssueBody))));
                return;
            }

            // 2. 扫描（可能很慢：大目录）
            Stage = BuildStage.Scanning;
            LogLine(L.S("log_scanning"));
            var scan = await Task.Run(() => SourceScanner.Scan(Project.Sources), _buildCts.Token);
            LogLine(L.S("log_files_fmt", scan.Count, FormatBytes(scan.TotalBytes)));

            // 3. 生成脚本
            Stage = BuildStage.Generating;
            var makensis = NsisToolchain.Locate(string.IsNullOrWhiteSpace(_settings.NsisPath) ? null : _settings.NsisPath);
            if (makensis is null)
            {
                Finish(false, () => L.S("result_makensis_missing"));
                return;
            }
            var buildDir = Path.Combine(string.IsNullOrWhiteSpace(Project.Build.OutputDir) ? "." : Project.Build.OutputDir, ".gp-build");
            Directory.CreateDirectory(buildDir);
            var scriptPath = Path.Combine(buildDir, $"{SanitizeFileName(Project.Name)}-{Project.Version}.nsi");
            var outputPath = ResolveOutputPath(scan);
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
            await Task.Run(() => File.WriteAllText(scriptPath, NsisScriptGenerator.Generate(Project, scan, outputPath, Project.Install.LicenseFile, Project.Build.Icon)), _buildCts.Token);
            LogLine(L.S("log_script_fmt", scriptPath));

            // 4. 编译 + 采样
            Stage = BuildStage.Compiling;
            var progress = new Progress<BuildProgress>(p =>
            {
                _latestCompressedBytes = p.CompressedBytes;
                BuildPercent = p.Percent;
                CurrentFileText = p.CurrentFile is null ? "" : L.S("status_current_fmt", p.CurrentFile);
            });
            var log = new Progress<string>(LogLine);
            var runner = new BuildRunner();
            var cts = _buildCts;

            var result = await runner.RunAsync(
                new BuildRequest(makensis, scriptPath, scan.TotalBytes, OnProcessStarted),
                progress,
                log,
                cts.Token);

            void OnProcessStarted(System.Diagnostics.Process process)
            {
                // 后台线程触发：进程一启动就挂采样，500ms 一次 CPU/内存/已压缩字节
                DetachSampler();
                var sampler = MetricsSampler.Start(process, () => Interlocked.Read(ref _latestCompressedBytes));
                AttachSampler(sampler);
            }

            if (result.Success)
            {
                BuildPercent = 100;
                Finish(true, () =>
                {
                    var ratio = result.UncompressedSize is > 0 && result.TotalSize is > 0
                        ? L.S("result_ratio_fmt", (double)result.TotalSize.Value / result.UncompressedSize.Value)
                        : "";
                    return L.S("result_success_fmt",
                        Path.GetFileName(result.OutputPath ?? outputPath),
                        FormatBytes(result.TotalSize ?? 0),
                        result.Duration.TotalSeconds.ToString("F1"),
                        ratio);
                });
                OutputFilePath = result.OutputPath ?? outputPath;
                HasOutputPath = true;
            }
            else
            {
                Finish(false, () => L.S("result_failed_fmt", FormatBuildErrors(result)));
            }
        }
        catch (OperationCanceledException)
        {
            LogLine(L.S("log_cancelled"));
            Finish(false, () => L.S("result_cancelled"));
        }
        catch (LocalizedException lex)
        {
            Finish(false, () => L.S("result_failed_with_fmt", L.S(lex.Code, lex.Args)));
        }
        catch (Exception ex)
        {
            Finish(false, () => L.S("result_failed_with_fmt", ex.Message));
        }
    }

    /// <summary>编译错误列表 → 当前语言文本（Core 自产错误带键，makensis 输出保持原文）。</summary>
    private static string FormatBuildErrors(BuildResult result)
    {
        var errors = result.Errors.Select(e =>
            (e.Line is null ? "" : L.S("result_line_fmt", e.Line)) + (e.Code is null ? e.Message : L.S(e.Code, e.Args ?? [])));
        var text = string.Join("\n", errors);
        return text.Length == 0 ? L.S("result_makensis_crashed") : text;
    }

    private bool CanBuild() => !IsBuilding;

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel()
    {
        _buildCts?.Cancel();
    }

    private bool CanCancel() => IsBuilding;

    /// <summary>关闭结果面板回到编辑区（完成/失败/取消后的闭环出口），并复位制作状态。</summary>
    [RelayCommand]
    private void CloseResult()
    {
        DetachSampler();
        _resultFactory = null;
        ResultSummary = null;
        OutputFilePath = null;
        HasOutputPath = false;
        Stage = BuildStage.Idle;
        SetStatus(() => L.S("status_ready"));
    }

    /// <summary>打开制作产物所在文件夹并选中安装包（资源管理器）。</summary>
    [RelayCommand(CanExecute = nameof(CanOpenOutputFolder))]
    private void OpenOutputFolder()
    {
        if (OutputFilePath is { } path && File.Exists(path))
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"/select,\"{path}\"")
            {
                UseShellExecute = true,
            });
        }
    }

    private bool CanOpenOutputFolder() => HasOutputPath;

    private void Finish(bool success, Func<string> summaryFactory)
    {
        Stage = BuildStage.Done;
        CurrentFileText = "";
        if (!success)
        {
            BuildPercent = 0;
        }
        SetResult(summaryFactory);
        SetStatus(() => L.S(success ? "status_build_done" : "status_build_failed"));
        IsBuilding = false;
    }

    private void LogLine(string line)
    {
        // Progress<T> 回调已在 UI 线程；直接追加。日志上限 4000 行防失控。
        LogText = LogText.Length > 262144 ? LogText[^131072..] : LogText;
        LogText += line + "\n";
    }

    /// <summary>MetricsSampler 每次采样回调（后台线程）：文本更新调度到 UI 线程，快照集合由渲染定时器拉取。</summary>
    public void OnSample(MetricsSample sample)
    {
        LatestSample = sample;
        void Apply()
        {
            CpuText = $"{sample.CpuPercent:F0}%";
            MemText = $"{sample.WorkingSetBytes / 1048576:F0} MB";
            SizeText = FormatBytes(Interlocked.Read(ref _latestCompressedBytes));
        }
        if (Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            Apply();
        }
        else
        {
            try
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(Apply);
            }
            catch
            {
                // 纯 VM 场景（无运行中的 UI 线程，如测试/无头 harness）：跳过文本刷新
            }
        }
    }

    public void RefreshSamples()
    {
        if (_sampler is not null)
        {
            Samples = _sampler.Snapshot();
        }
    }

    private MetricsSampler? _sampler;

    /// <summary>由 View 在编译进程就绪后挂采样（需要 Process 句柄）。</summary>
    public void AttachSampler(MetricsSampler sampler)
    {
        _sampler = sampler;
        sampler.Sampled += OnSample;
    }

    public void DetachSampler()
    {
        if (_sampler is not null)
        {
            _sampler.Sampled -= OnSample;
            _sampler.Dispose();
            _sampler = null;
        }
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(name.Where(c => !invalid.Contains(c)).ToArray());
    }

    internal static string FormatBytes(long bytes) => bytes switch
    {
        >= 1073741824 => $"{bytes / 1073741824.0:F2} GB",
        >= 1048576 => $"{bytes / 1048576.0:F1} MB",
        >= 1024 => $"{bytes / 1024.0:F1} KB",
        _ => $"{bytes} B",
    };

    [ObservableProperty]
    private bool _hasOutputPath;

    partial void OnHasOutputPathChanged(bool value) => OpenOutputFolderCommand?.NotifyCanExecuteChanged();
}
