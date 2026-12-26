<div align="center">

# GeneralPack

**把一个文件夹变成一个 Windows 安装包**

基于 NSIS 内核的可视化安装包制作工具 —— 填个表单，得到一个带完整安装向导的 `.exe`，全程无需接触脚本与命令行。

![Platform](https://img.shields.io/badge/platform-Windows%2010%2B-blue)
[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)](https://dotnet.microsoft.com/download)
[![NSIS](https://img.shields.io/badge/kernel-NSIS%203.x-E3252C)](https://nsis.sourceforge.io)
[![License](https://img.shields.io/badge/license-MIT-green)](LICENSE)

**简体中文** | [English](README.en.md)

![GeneralPack](docs/screenshots/overview.png)

</div>

## ✨ 特性

- **一个文件夹 → 一个安装包** — 指定要分发的目录，其余交给 GeneralPack：自动生成 NSIS 脚本、自动编译，产出带完整安装向导的 `.exe`
- **全图形化，零脚本门槛** — 名称、版本、安装路径、快捷方式、装后运行……向导的每个要素都是表单项；也可一键预览底层生成的 NSIS 脚本源码
- **制作过程全程可见** — 实时呈现总进度、CPU / 内存 / 安装包体积三条曲线与滚动编译日志，进行到哪个阶段、处理哪个文件一目了然
- **制作前智能校验** — 名称 / 版本格式、源目录存在性、路径冲突、图标与许可文件等十余项检查，逐条指明问题字段，不把低级错误留到编译时
- **项目管理** — 项目保存为 `.gpack`（JSON，可手工编辑、可进版本管理）；最近项目一键重开，支持拖拽 `.gpack` 进窗口打开
- **开箱即用的安装体验** — 生成的安装包自带欢迎 → 许可 → 目录 → 安装 → 完成的完整向导、桌面 / 开始菜单快捷方式、卸载程序与「添加或删除程序」注册表项，支持 `/S` 静默安装
- **精致的现代界面** — 卡片式三区布局、品牌主题、无边框自绘圆角窗体，全程没有"黑框命令行"

## 📸 界面预览

| 项目管理 | 制作中（实时曲线） | 完成结果 |
| :---: | :---: | :---: |
| ![项目页](docs/screenshots/projects.png) | ![制作中](docs/screenshots/build.png) | ![总览](docs/screenshots/overview.png) |

## 🚀 快速开始

1. **新建项目** — 「项目」页点「新建项目」，选择保存位置；
2. **填表** — 制作页填「应用名称 / 版本号 / 源目录」（源目录即你要分发的文件所在文件夹），点「校验」确认无误；
3. **制作** — 点「制作安装包」，等结果卡出现 →「打开所在文件夹」，安装包就在里面。

## 📥 获取应用

当前尚未提供预编译发行版，请从源码构建：

**环境要求**

- Windows 10/11
- [.NET SDK 10.0](https://dotnet.microsoft.com/download)（仓库由 `global.json` 锁定版本）
- [NSIS 3.x](https://nsis.sourceforge.io) — 应用会在常见位置自动定位 makensis；也可用仓库自带脚本下载到 `tools/nsis/` 免安装使用：

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\get-nsis.ps1
  ```

**构建与运行**

```bash
git clone <仓库地址>
cd GeneralPack
dotnet build -c Debug
dotnet run --project src/GeneralPack
```

**测试**

```bash
dotnet test src/GeneralPack.Tests -c Debug
```

测试套件包含真实 makensis 编译的端到端用例，需要 NSIS 工具链就绪（缺失时先跑上面的 `get-nsis.ps1`）。

## 🧭 项目结构

```
src/
├── GeneralPack/            # Avalonia UI 层（页面、ViewModel）
├── GeneralPack.Core/       # 核心流水线（校验、扫描、脚本生成、编译）——不依赖 UI，可独立测试
├── GeneralPack.Themes/     # 主题库（语义色 token + Semi/Ursa 桥接 + 控件主题）
└── GeneralPack.Tests/      # 单元与端到端测试
tools/
└── get-nsis.ps1            # 下载 NSIS 到 tools/nsis（免系统安装）
docs/screenshots/           # 界面截图
```

## 🤝 贡献

欢迎 Issue 与 PR。提交前请确保：

```bash
dotnet build -c Debug && dotnet test src/GeneralPack.Tests -c Debug
```

全部通过；涉及界面的改动请附截图。

## 📄 许可

本项目代码基于 [MIT](LICENSE) 许可开源。

内置分发的 [NSIS](https://nsis.sourceforge.io) 遵循其自身的 [zlib/libpng 许可](https://nsis.sourceforge.io/License)。

## 🙏 致谢

- [NSIS](https://nsis.sourceforge.io) — 久经考验的 Windows 安装包编译内核
- [Avalonia](https://avaloniaui.net) · [Semi.Avalonia](https://github.com/irihitech/Semi.Avalonia) · [Ursa](https://github.com/irihitech/Ursa.Avalonia) — 跨平台 UI 框架与控件主题
- [ScottPlot](https://scottplot.net) — 高性能实时曲线
- [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) — 现代 MVVM 工具链
