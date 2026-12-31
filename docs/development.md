# 白龙娘桌宠 Windows 开发与发布

本文面向 Windows x64。以下命令都在仓库根目录用 PowerShell 7 执行。只想安装桌宠，请到 [GitHub Releases](https://github.com/Koala-No/ChatGPT-Dragon-Pet/releases/latest) 下载 `BailongPet-Setup-win-x64.exe`。

## 从源码构建

- **.NET 10 SDK**　[global.json](../global.json) 指定 10.0.402，允许同一功能带内更高的稳定补丁版本。
- **Rust**　使用 `stable-x86_64-pc-windows-msvc` 工具链。用 `rustc -vV` 确认主机目标，保留 [Cargo.lock](../native/bailong_pixels/Cargo.lock)。
- **Visual Studio**　安装「使用 C++ 的桌面开发」工作负载，包含 MSVC x64 和 Windows SDK。

```powershell
pwsh -File ./scripts/Build.ps1
```

[构建脚本](../scripts/Build.ps1) 优先使用当前 x64 开发环境，也能自动查找 Visual Studio。MSBuild 调用 Cargo 构建原生库。发布目录是 `artifacts/publish/win-x64/`，运行时请把 `BailongPet.exe` 和 `bailong_pixels.dll` 放在一起。调试时可打开 `BailongPet.slnx`。

v1.8.0 的官方二进制包使用 Windows GNU 工具链编译原生解码库，并在应用目录的第三方声明中附上对应许可。此处的 MSVC 步骤用于本机构建，生成的文件哈希会与发布包不同。

## 代码入口

| 想改的行为 | 从哪里读起 |
| --- | --- |
| 点击、拖动、动作切换 | [Companion.cs](../src/BailongPet/Companion.cs) 接收输入，[Activities.cs](../src/BailongPet/Activities.cs) 处理动作的中断与完成 |
| 绕屏和坐姿 | [Animation](../src/BailongPet/Animation/) 计算动作与路线，[Rendering](../src/BailongPet/Rendering/) 绘制每一帧 |
| 云上小站、相框和列车 | [Station.cs](../src/BailongPet/Station.cs) 协调桌宠与窗口。[Shell](../src/BailongPet/Shell/) 里的 `StationPaper.cs` 管理留影草稿，`StationHistory.cs` 管理撤销和重做 |
| 专注、捎信和回信 | [Cloud](../src/BailongPet/Cloud/) 处理计时、消息投递和信箱排序。窗口更新交回 UI 线程 |
| 设置、托盘和用量 | [SettingsWindow.cs](../src/BailongPet/Shell/SettingsWindow.cs) 组织设置页，[LocalSettings.cs](../src/BailongPet/Shell/LocalSettings.cs) 连接相框和信箱，[Usage](../src/BailongPet/Usage/) 安排用量刷新 |
| 原生绘制 | [bailong_pixels](../native/bailong_pixels/) 将像素解码到绘图缓冲区 |

## 按改动选择检查

在 x64 开发终端运行 [BailongPet.Check](../tests/BailongPet.Check/)。检查程序接收两个参数，分别是模式和输出目录。即使只检查逻辑，也要传入目录。下面的例子只检查本机捎信规则。

```powershell
dotnet run --project ./tests/BailongPet.Check/Check.csproj -c Release -- --cloud ./artifacts/check/cloud
```

| 改动 | 选用的检查 |
| --- | --- |
| 留影和打印 | `--station` 检查座位、回退、寄语和邮戳，`--layouts` 检查小屏重排，`--motion-print` 检查动态 PNG、取消和恢复 |
| 回信册 | `--replies` 检查 16 封信、收藏和折页，请指定新的输出目录 |
| 专注与收信 | `--cloud` 检查捎信规则，`--bookmark` 检查窗口书签，`--station-host` 走完真实的一分钟专注 |
| 设置与桌面小窗 | `--pet-settings` 检查角色换色、小站首页、试收信件和相框选项，`--desk-frame` 检查相框，`--train` 检查列车，`--fullscreen` 检查全屏避让 |
| 动作与交互 | `--journey` 检查绕屏和回位，`--idle` 检查待机间隔，`--interactions` 检查互动姿势 |
| 菜单、启动和帧率 | `--shell` 检查桌面与设置，`--submenu` 测量菜单，`--startup` 使用隔离注册表项和临时目录，`--pace` 检查计时与唤醒 |
| 用量与更新 | `--usage` 检查刷新调度，`--codex`、`--deepseek`、`--antigravity` 使用模拟响应，`--updates` 使用模拟发行记录 |

`--station`、`--replies`、`--pet-settings` 等检查会打开真实窗口。涉及窗口、焦点或托盘的检查，请在隔离桌面或独立测试会话中运行。测试输出可放在 `artifacts/check/` 下，便于对照改动前后的结果。

## 打包和校验

在 [BailongPet.csproj](../src/BailongPet/BailongPet.csproj) 设置三段式 `Version`，例如 `1.8.0`。安装 [NSIS 3](https://nsis.sourceforge.io/Download)，将 `makensis.exe` 加入 `PATH`，或将 `NSIS_HOME` 指向安装目录。

```powershell
pwsh -File ./scripts/Build.ps1 -Package
if ($LASTEXITCODE) { throw "构建失败，退出码 $LASTEXITCODE" }

$release = './artifacts/release'
$version = (Get-Item -LiteralPath "$release/BailongPet-Setup-win-x64.exe" -ErrorAction Stop).VersionInfo.ProductVersion
[xml]$project = Get-Content -LiteralPath ./src/BailongPet/BailongPet.csproj -Raw -ErrorAction Stop
if ($project.SelectSingleNode('/Project/PropertyGroup/Version').InnerText -ne $version) {
    throw "安装器版本与项目版本不符 $version"
}
foreach ($name in 'BailongPet-Setup-win-x64.exe', "BailongPet-$version-win-x64.zip") {
    $file = Join-Path $release $name
    $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256 -ErrorAction Stop).Hash
    $expected = (Get-Content -LiteralPath "$file.sha256" -Raw -ErrorAction Stop).Trim()
    if ($expected -ne "$hash  $name") { throw "校验失败 $name" }
    Write-Output "校验通过 $name"
}
```

已有最新的发布目录时可直接运行 `pwsh -File ./scripts/Package.ps1`。[打包脚本](../scripts/Package.ps1) 生成更新 ZIP 和摘要，再调用 [Build-Installer.ps1](../scripts/Build-Installer.ps1) 检查归档摘要、程序版本与文件名，使用同一份 `app/` 生成 EXE。

[安装器](../scripts/Setup.nsi) 按当前用户安装，使用系统自带的 Windows PowerShell 5.1。若缺少 [.NET 10 桌面运行时 x64](https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe)，可按提示前往微软下载，装好后点「重试」。[安装脚本](../scripts/Install.ps1) 核对 `app/SHA256SUMS`，同一用户在默认目录正常升级时保留桌宠位置、偏好和开机启动方式。

## 正式发布

1. 核对提交、程序版本和检查结果。构建缓存、个人设置和安装包留在本机。
2. 在对应提交上创建与版本一致的标签，例如 `v1.8.0`。在 [Releases](https://github.com/Koala-No/ChatGPT-Dragon-Pet/releases) 创建正式发行版，附上 `BailongPet-Setup-win-x64.exe`、`BailongPet-1.8.0-win-x64.zip` 和两份同名的 `.sha256` 文件。ZIP 名称中的版本随发布版本变化。
3. 设为最新正式版，核对下载链接。桌宠在「设置 → 更新」检查后续版本，下载时核对 GitHub 提供的 SHA-256 摘要，解压后再校验文件清单。

若旧版只显示「查看新版」，可以从发行页下载 EXE 安装程序完成升级。
