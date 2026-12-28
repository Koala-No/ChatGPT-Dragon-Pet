# 白龙娘开发与发布

在 Windows 11 x64 上打开仓库根目录，用 PowerShell 7 执行下文命令。要用 IDE 调试，可以打开 `BailongPet.slnx`。

## 从源码构建

准备 .NET 10 SDK、Rust stable 的 `x86_64-pc-windows-msvc` 工具链和 Visual Studio 的「使用 C++ 的桌面开发」工作负载，包含 MSVC x64 和 Windows SDK。[global.json](../global.json) 以 10.0.402 为基准，允许同一功能带内更新的稳定补丁。

```powershell
pwsh -File ./scripts/Build.ps1
```

脚本优先使用当前 x64 开发环境，也能自动定位 Visual Studio。MSBuild 按 `Cargo.lock` 构建原生库和贴图打包器，将动作图转成嵌入程序的资源。发布结果在 `artifacts/publish/win-x64/`，运行时把 `BailongPet.exe` 和 `bailong_pixels.dll` 放在同一目录。

## 改动从哪里入手

| 位置 | 职责 |
| --- | --- |
| [src/BailongPet](../src/BailongPet/) | `Program.cs` 处理单实例和偏好设置，`Companion.cs` 与 `Travel.cs` 协调交互和绕屏 |
| [Animation](../src/BailongPet/Animation/) 和 [Rendering](../src/BailongPet/Rendering/) | 前者决定动作、阶段和轨迹，后者绘制角色、花朵、气球与用量提示 |
| [Shell](../src/BailongPet/Shell/) 和 [Usage](../src/BailongPet/Usage/) | 前者管理窗口、菜单和开机启动，后者查询用量并安排刷新 |
| [native/bailong_pixels](../native/bailong_pixels/) | `src/bin/pack.rs` 负责贴图编码，`src/lib.rs` 把像素解码到绘图缓冲区 |
| [assets](../assets/) | `character/` 存放动作原图，`Clips.json` 记录帧位置，`portrait-8k.png` 单独随安装包分发 |
| [tests/BailongPet.Check](../tests/BailongPet.Check/) 和 [scripts](../scripts/) | 前者提供专项检查和画面导出，后者负责构建、打包、安装和卸载 |

## 只检查这次改动

按最可能受影响的行为选一个模式。比如改了气球松手后的落地动作，可以在 x64 开发终端运行下面的命令，再看输出目录里的 `journey.png`。

```powershell
dotnet run --project ./tests/BailongPet.Check/Check.csproj -c Release -- --journey ./artifacts/check/journey
```

| 改动 | 可选模式 |
| --- | --- |
| 路线与动作 | `--journey` 检查随机路线和回位，`--idle` 检查待机动作与间隔，`--climb` 检查攀爬，`--interactions` 查看互动姿势 |
| 桌面与菜单 | `--shell` 查看设置和坐姿，`--submenu` 测量子菜单，`--overlays` 检查窗口叠放 |
| 启动与帧率 | `--startup` 使用隔离注册表项和临时目录，`--pace` 检查计时与唤醒 |
| 用量显示 | `--codex` 和 `--deepseek` 用模拟响应检查各自协议，`--usage` 检查刷新调度，`--cancel` 检查管道取消 |
| 版本更新 | `--updates` 使用模拟发行记录检查版本比较、提醒去重、取消与安装包校验 |
| 预览素材 | `--readme` 导出首页 PNG 序列，`--movie` 与 `--balloon-movie` 分别导出普通绕屏和气球路线 |

导出影片时把 `FFMPEG_PATH` 指向支持 `libx264` 的 FFmpeg。两种影片都命名为 `白龙娘-绕屏一圈.mp4`，需要同时保留时选不同目录。

```powershell
$env:FFMPEG_PATH = (Get-Command ffmpeg.exe -CommandType Application -ErrorAction Stop).Source
dotnet run --project ./tests/BailongPet.Check/Check.csproj -c Release -- --balloon-movie ./artifacts/check/balloon
```

## 打包与校验

打包需要 [NSIS 3](https://nsis.sourceforge.io/Download)。可将 `makensis.exe` 加入 `PATH`，或将 `NSIS_HOME` 指向安装目录。脚本也会查找 NSIS 默认安装目录和本地 Tauri 缓存。

在 [BailongPet.csproj](../src/BailongPet/BailongPet.csproj) 更新 `Version`。打包脚本从发布后的程序读取版本，生成供用户直接运行的 EXE 和供桌宠更新的 ZIP。以 1.5.0 为例，执行以下命令生成两种安装包并核对摘要。

```powershell
pwsh -File ./scripts/Build.ps1 -Package
foreach ($name in 'BailongPet-Setup-win-x64.exe', 'BailongPet-1.5.0-win-x64.zip') {
    $file = Join-Path './artifacts/release' $name
    $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
    if ((Get-Content -LiteralPath "$file.sha256" -Raw).Trim() -ne "$hash  $name") {
        throw "安装包校验失败 $name"
    }
}
```

已有程序发布目录时，可直接运行 `pwsh -File ./scripts/Package.ps1`。已有 ZIP 和对应摘要时，可用以下命令单独制作 EXE。脚本核对 ZIP 的 SHA-256，使用其中的 `app/` 目录、当前的 [Install.ps1](../scripts/Install.ps1) 和 [Setup.nsi](../scripts/Setup.nsi) 生成安装器。

```powershell
pwsh -File ./scripts/Build-Installer.ps1 -Archive ./artifacts/release/BailongPet-1.5.0-win-x64.zip
```

安装器按当前用户安装，检查 [.NET 10 桌面运行时 x64](https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe) 和 `app/SHA256SUMS`，升级时保留位置、偏好和开机启动方式。缺少运行时时，EXE 提供微软官方下载入口，安装运行时后点「重试」即可继续。

## GitHub 发布与更新

1. 用 Git 命令行将源码推送到 [Koala-No/ChatGPT-Dragon-Pet](https://github.com/Koala-No/ChatGPT-Dragon-Pet)。原尺寸立绘有 27,909,075 字节，建议随源码一起提交。保留 `native/bailong_pixels/` 下的 `Cargo.lock` 和 `src/bin/pack.rs`，构建缓存与安装包留在本地。
2. 在对应提交上创建与程序版本一致的标签，例如 `v1.5.0`。在 [Releases](https://github.com/Koala-No/ChatGPT-Dragon-Pet/releases) 为该标签创建正式发行版，附上 EXE、ZIP 和各自的 `.sha256` 文件。README 使用固定文件名 `BailongPet-Setup-win-x64.exe` 指向最新安装器。
3. 将正式版标记为最新版本。桌宠固定从 [Koala-No/ChatGPT-Dragon-Pet](https://github.com/Koala-No/ChatGPT-Dragon-Pet/releases/latest) 检查更新，发现更高版本时发出通知。点击通知打开「设置 → 更新」。附件沿用脚本生成的文件名，例如 `BailongPet-1.5.0-win-x64.zip`。桌宠用 GitHub 提供的 SHA-256 摘要校验下载内容，解压后再核对文件清单。
