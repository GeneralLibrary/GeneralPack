<div align="center">

# GeneralPack

**Turn a folder into a Windows installer**

A visual installer builder on top of NSIS — fill in a form and get a `.exe` with a full setup
wizard, without ever touching a script or a command line.

![Platform](https://img.shields.io/badge/platform-Windows%2010%2B-blue)
[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)](https://dotnet.microsoft.com/download)
[![NSIS](https://img.shields.io/badge/kernel-NSIS%203.x-E3252C)](https://nsis.sourceforge.io)
[![License](https://img.shields.io/badge/license-MIT-green)](LICENSE)

[简体中文](README.md) | **English**

![GeneralPack](docs/screenshots/overview.png)

</div>

## ✨ Features

- **One folder in, one installer out** — point it at the directory you want to distribute; GeneralPack writes the NSIS script, compiles it, and produces a `.exe` with a complete setup wizard
- **Fully graphical, zero scripting** — name, version, install path, shortcuts, run-after-install: every aspect of the wizard is a form field; preview the generated NSIS source with one click
- **See the whole build live** — overall progress, CPU / memory / package-size curves and a scrolling compile log, so you always know the stage and the file being processed
- **Smart validation before you commit** — a dozen checks (name / version format, source folder existence, path conflicts, icon and license files) reported one by one with the offending field
- **Project management** — projects are saved as `.gpack` files (JSON — hand-editable and diff-friendly); reopen recent projects with one click or drag a `.gpack` onto the window
- **A complete install experience out of the box** — generated installers include the welcome → license → folder → install → finish wizard, desktop / start-menu shortcuts, an uninstaller with "Add or Remove Programs" registry entries, and silent installation via `/S`
- **A polished modern UI** — card-based three-pane layout, branded accent theme, borderless rounded window; no black console windows anywhere

## 📸 Screenshots

| Projects | Building (live curves) | Result |
| :---: | :---: | :---: |
| ![Projects](docs/screenshots/projects.png) | ![Building](docs/screenshots/build.png) | ![Overview](docs/screenshots/overview.png) |

## 🚀 Quick start

1. **Create a project** — click "新建项目" (New Project) on the Projects page and pick a location;
2. **Fill the form** — set the app name / version / source folder (the folder containing the files you want to distribute), then hit "校验" (Validate);
3. **Build** — hit "制作安装包" (Build), wait for the result card, then "打开所在文件夹" (Open Folder) to find your installer.

## 📥 Installation

No prebuilt releases yet — build from source:

**Prerequisites**

- Windows 10/11
- [.NET SDK 10.0](https://dotnet.microsoft.com/download) (pinned by `global.json`)
- [NSIS 3.x](https://nsis.sourceforge.io) — the app locates makensis in common places automatically, or download it into `tools/nsis/` with the bundled script:

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\get-nsis.ps1
  ```

**Build and run**

```bash
git clone <repository url>
cd GeneralPack
dotnet build -c Debug
dotnet run --project src/GeneralPack
```

**Tests**

```bash
dotnet test src/GeneralPack.Tests -c Debug
```

The suite includes end-to-end cases that run a real makensis compile, so the NSIS toolchain must
be present (run `get-nsis.ps1` above if it is missing).

## 🧭 Project layout

```
src/
├── GeneralPack/            # Avalonia UI layer (pages, view models)
├── GeneralPack.Core/       # Build pipeline (validate, scan, script gen, compile) — UI-free, testable standalone
├── GeneralPack.Themes/     # Theme library (semantic color tokens + Semi/Ursa bridges + control themes)
└── GeneralPack.Tests/      # Unit & end-to-end tests
tools/
└── get-nsis.ps1            # Downloads NSIS into tools/nsis (no system install needed)
docs/screenshots/           # UI screenshots
```

## 🤝 Contributing

Issues and PRs are welcome. Before submitting, make sure:

```bash
dotnet build -c Debug && dotnet test src/GeneralPack.Tests -c Debug
```

passes; attach screenshots for UI changes.

## 📄 License

This project is licensed under the [MIT](LICENSE) license.

The bundled [NSIS](https://nsis.sourceforge.io) is distributed under its own
[zlib/libpng license](https://nsis.sourceforge.io/License).

## 🙏 Acknowledgements

- [NSIS](https://nsis.sourceforge.io) — the battle-tested Windows installer compiler
- [Avalonia](https://avaloniaui.net) · [Semi.Avalonia](https://github.com/irihitech/Semi.Avalonia) · [Ursa](https://github.com/irihitech/Ursa.Avalonia) — cross-platform UI framework and control themes
- [ScottPlot](https://scottplot.net) — high-performance live charts
- [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) — modern MVVM toolkit
