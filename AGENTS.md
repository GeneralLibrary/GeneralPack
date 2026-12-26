# AGENTS.md — GeneralPack 项目须知（改动任何代码前必读）

## 分层与红线

- 三层依赖：`GeneralPack`（App）→ `GeneralPack.Themes` / `GeneralPack.Core`；**Core 禁止引用任何 UI 框架**（可单独测试），**Themes 不得引用业务层**。
- 中央包版本在 `src/Directory.Packages.props`；`global.json` 锁 SDK 10.0.x；公共 TFM/语言特性在根 `Directory.Build.props`（其中已禁用 SourceLink——SDK 10 对本仓库误报 RevisionId，勿删）。
- 每次改动后验证：`dotnet build -c Debug` + `dotnet test src/GeneralPack.Tests -c Debug --no-build`（43 项，含真实 makensis 编译）。
- NSIS 工具链在 `tools/nsis/nsis-3.13/`（gitignore，不入库）；缺失时跑 `tools/get-nsis.ps1`（默认走 socks5h://127.0.0.1:10808 代理）。

## UI（视觉基线 docs/UI设计规范.md）

- 业务 axaml 只允许 `GeneralPack*` token 与文字角色类（`PageTitle`/`SectionCaption`/`MetricValue`…），不写死颜色/字号/圆角；新颜色先在 `Themes/Tokens/Colors.axaml` 登记。
- 基座主题只挂一行 `<themes:GeneralPackTheme />`（Semi+Ursa 都在内），不要再并列放 Semi/Ursa 主题；外壳固定 `RequestedThemeVariant="Light"`。
- 换肤桥接 `Themes/Bridges/Semi.axaml` 是**按 Semi 12.2.0 源码统计生成的**（palette 对象键 + 82 条控件级字符串键）；升级 Semi/Ursa 后用 `tools/gen-bridge.py <semi Themes 目录> <ursa Themes 目录>` 重新生成，否则主色回退成 Semi 默认蓝。
- 已踩坑：`Styles/_index.axaml` 必须 `Styles` 根 + `StyleInclude`；`"{StaticResource A,*}"` 复合字符串不被编译 XAML 支持；`DataTemplates` 挂 `Window.DataTemplates`；`ItemsControl` 无 `Spacing`；`TextBox.Watermark` 已改名 `PlaceholderText`；`GridLength` token 不能用 Double 代替；`DynamicResource` 不做类型转换。
- **ControlTheme 内嵌选择器**（2026-12-26 实测崩溃/踩坑）：
  - 模板内部元素（`#PART_xxx`）必须走 `/template/` 且伪类在控件上：`^:pointerover /template/ Border#PART_Border`；写成 `^ /template/:pointerover` 或省略 `/template/` 都会启动即抛「ControlTheme style may not directly contain a child or descendent selector」并**静默死进程**（WinExe 无控制台，靠 Program.cs 的 crash.log 兜底定位）。
  - ControlTheme 内**不允许**直接嵌套命中 ItemTemplate 内容的后代选择器（`Border#NavIconBox` 这类）——内容层变色移到 `Styles/Nav.axaml` 用普通 `ListBoxItem:selected Border#NavIconBox` 后代选择器（规范 §6.6 条件类模式）。
  - **按钮上不要叠加 Semi 变体类**（`Classes="Primary"` 等）：类样式对 `/template/` 部件的前景 setter 会压过 ControlTheme 的根 Foreground——Semi 把按钮文字前景写在 `PART_ContentPresenter` 上（键经桥接层已变主色蓝），曾导致主按钮「蓝底蓝字看不见」。前景覆盖必须写到 `^ /template/ ContentPresenter#PART_ContentPresenter`（Button.axaml 已做）。
  - `ItemContainerTheme` 放在**元素上**设置（MainWindow 的 ListBox）；ControlTheme Setter 内 StaticResource 引用其它主题的容器主题可能不生效。
- **自绘窗体（Avalonia 12 变更）**：`ExtendClientAreaChromeHints` 在 Avalonia 12 已**移除**（编译错误），替代为 `Window.WindowDecorations`（None/BorderOnly/Full）。MainWindow 用 `ExtendClientAreaToDecorationsHint=True + WindowDecorations=None` 全自绘：页头即标题栏（空白区拖动 `BeginMoveDrag`、双击最大化）、右上三键用 `GeneralPackCaptionButton`（36×36 r9、关闭悬停 DangerSoft 红）；最大化时根容器边距 22→8、最大化/还原图标在 code-behind 切换。应用图标 `Assets/app.ico`（PIL 生成，csproj `AvaloniaResource Include="Assets\**"`）。
- **窗体圆角与阴影**：`WindowDecorations=None` 下 DWM 圆角/系统阴影失效 → 透明窗口方案：`TransparencyLevelHint="Transparent" + Background/Fallback=Transparent`，外层 `RootChrome` Grid 留白 24px（投影绘制空间），内层 `RootFrame` Border 承担圆角（r18）+ `GeneralPackShadowWindow`（0 10 30 #291C2B4C）+ Padding 6；最大化时 code-behind 全部归零（margin 0 / r0 / 无阴影 / 贴边，内容留 8px 底色边）。PrintWindow 截图不保留 alpha（透明区黑填充），验证窗体外观要用 `PIL.ImageGrab.grab` 抓屏幕区域。导航项常显圆角底（未选中 SurfaceMuted、hover 转 SurfaceSubtle 提亮、选中主色），图标底框改白色保持层次。
- **模板根容器选 Grid 不选 Panel**：ControlTemplate 根用 `Panel` 时子元素按 desired size 摆放（Panel 不做拉伸排列）——导航项背景 Border 收缩成内容宽（灰底块右半空白、光晕贴内容发成歪扭直角块、项与项视觉错位）。改 `Grid` 后 Border 拉满 item 宽，光晕/指示条/圆角底全部整齐。这类布局错位用像素扫描定位最快（逐行扫描特定颜色的 min/max x）。
- **Avalonia 样式命中/优先级（2026-12-26 指示条五方案实测总结）**：
  1) ControlTheme 内**不带伪类的直连 `/template/` 子样式不生效**（带伪类的生效，如 `^:selected /template/ Border#PART_Border`）；
  2) 顶层 Styles（非 ControlTheme）的**普通后代选择器进不了 ControlTemplate 模板内部**（对模板内元素无效），模板内元素只能靠 ControlTheme 内 `/template/`；
  3) 元素本地值（如 `IsVisible="False"`）优先级高于任何样式 setter——状态切换属性（IsVisible/Visibility/Opacity）**不要写元素本地值**；
  4) 综合可靠模式：模板部件的显隐/颜色切换 → 放 **ItemTemplate 内容层**（后代选择器顶层 Styles 已验证生效）或嵌套进伪类样式；本项目侧栏指示条五种方案（本地值+样式、Opacity 0/1、Visibility Hidden/Visible、交换顺序、/template/ 顶层）均无法稳定渲染，**已改用「选中光晕」作为选中标识，指示条移除**。
- **Path 图标居中**：`Stretch="None"` 时几何按 Data 原始坐标渲染（手写坐标不在元素中心就会偏移）——图标 Data 一律按 **24×24 网格**书写 + `Stretch="Uniform"`（自动缩放居中）。固定尺寸子元素在 Stretch 对齐下靠左上放置（非 WPF 的居中），需显式 `HorizontalAlignment/VerticalAlignment=Center`。
- **UI 点击自动化调试**（2026-12-26 脚本预览"失效"排查）：Avalonia Button 用 `Content="字符串"` 时 Content 是 **string**（可视化包装成 AccessText，不是 TextBlock）——harness 按 Content 过滤按钮要用 `b.Content is string`。**GetWindowRect 返回的窗口矩形含 Avalonia 12 客户端装饰的不可见阴影边**（比内容区大 ~18×47 物理），SendInput 点击坐标必须用 `window.Position`（内容区真实屏幕 DIP 位置）+ TranslatePoint 计算。**「脚本预览」按钮是切换开关**：PostMessage/SendInput 反复点击会反复翻转面板，截图抓在关闭态会误判"按钮失效"——单次点击验证即可。UI 层命令诊断：命令入口加 UiLog 文件日志，点击后查日志即可判定是否执行。
- **新增 .axaml 文件可静默破坏 XamlIl 预编译**（2026-12-26 ScriptPreviewWindow 实测）：显式 `<AvaloniaResource Include="Assets\**"/>` 项与 axaml 的 XamlIl 编译冲突——表现为构建 0 错误但运行时 `App.Initialize` 抛「No precompiled XAML found」+ dll 异常小（112KB vs 正常 158KB）。**修法**：ico 等资源用 `<Content Include="..." CopyToOutputDirectory="PreserveNewest"/>` 拷贝 + 运行时 `new WindowIcon(path)` 加载；新增 axaml 文件后构建要验证 dll 大小是否正常（GeneralPack.dll ≈160KB）。弹窗 UI 可用纯代码构建（ScriptPreviewWindow 模式）规避。
- 脚本预览是**弹窗**（ScriptPreviewWindow，由 BuildView 的 OnPreviewScriptClick 打开），不是页面内面板——VM 的 `TryGenerateScriptPreview` 是公开方法。
- WinExe 静默崩溃排查：`Program.cs` 已挂 `UnhandledException` → 写 `crash.log` 到 exe 旁（只读目录失败则放弃）。
- 曲线控件 `Views/MetricCard`（ScottPlot 最小 API 面：Clear/Add.Scatter/SetLimits/Refresh）——不要引入 DataLogger 的高级自动轴（各 5.x 小版本行为有差异）。

## NSIS 后端（makensis 行为契约，NSIS 3.13 实测）

- 重定向 stdout **无百分比**（V3/V4 都没有，`\r` 全是 CRLF）；进度只能靠逐文件行累计。
- `File:` 行两种形态都要兼容（`MakensisOutputParser` 正则）：`File: "f.dat" [compress] N bytes` 与 `File: "/oname=a"->"a" [compress] N/M bytes`（N 是该文件压缩后增量，进度要**累加**）。
- **脚本错误走 stderr**（stdout 只有统计），BuildRunner 双泵解析；exit code 0=成功。
- 输出 exe 是编译结束**一次性落盘**（期间 0 字节），不能轮询 exe 画大小曲线。
- `Install.Dir` 是 NSIS 表达式（`$PROGRAMFILES64` 等），**禁止 `$` 转义**；`RequestExecutionLevel` 合法值是 `user|admin|...`（没有 `current`）。
- 源文件绝对路径必须全反斜杠（glob 的 `/` 会混进路径，NSIS File 指令找不到文件）。
- `Uninstall=false` 时不能插 MUI_UNPAGE（警告 6020）。
- solid 压缩集中在末尾静默期（实测 80MB 数据静默 45s），进度不可行——默认非 solid。
- 命令行直接调 makensis 时参数带 `/` 开头（bash 需 `MSYS_NO_PATHCONV=1 MSYS2_ARG_CONV_EXCL="*"`）；生成的安装器支持 `/S` 静默安装。

## 制作流水线（BuildPageViewModel.BuildAsync）

校验 → 扫描（FileSystemGlobbing，多源目标子目录冲突会拒装）→ 生成脚本到 `{输出目录}\.gp-build\` → BuildRunner 编译 + MetricsSampler 采样（500ms，后台 Timer）→ UI 100ms 渲染定时器拉快照。采样回调在后台线程，更新 UI 属性必须 `Dispatcher.UIThread.Post`。制作面板可见性 = `ShowBuildPanel`（IsBuilding || HasResult，结果卡要留存）。

**完成闭环（2026-12-26 补）**：结果面板盖住编辑区，三个出口缺一不可——「返回编辑」（`CloseResultCommand`：清 ResultSummary/OutputFilePath、Stage 复位 Idle，HasResult=false 后编辑区自然恢复）、「重新制作」（直接绑 BuildCommand，BuildAsync 开头自带清态）、「打开所在文件夹」（仅成功时显示）。成功/失败/取消三态都必须能回到编辑区，否则用户被困死在完成界面。

## 环境备注

- 本机 SDK 10.0.202 + 11.0.100；net11 的 apphost 与 net10 self-contained publish 目录混跑会报缺 runtime（harness/临时工具放 tmp 目录，勿拷进 publish）。
- 验证 UI 用 `C:\Users\zhuzh\.zcode\scripts\ui_shot.py`（截图）+ `px_dominant.py`（像素比对主色 `#1F69E0`）；开发机 125% 缩放，截图尺寸 ×1.25。
- Git Bash 调 PowerShell 脚本/带 `/` 参数的 exe 时注意 MSYS 路径转换。
