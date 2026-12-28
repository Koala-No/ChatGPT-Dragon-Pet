<p align="center">
  <img src="assets/readme/hero.gif" width="100%" alt="白龙娘坐在任务栏上，抱住小云，裙摆两边陆续开出花来">
</p>

<p align="center">
  <a href="https://github.com/Koala-No/ChatGPT-Dragon-Pet/releases/latest/download/BailongPet-Setup-win-x64.exe"><strong>下载 EXE 安装包</strong></a> ·
  <a href="https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe">.NET 10 桌面运行时</a><br>
  <a href="assets/readme/trailer.mp4"><strong>宣传片</strong></a> ·
  <a href="assets/readme/lap.mp4">完整绕屏</a> ·
  <a href="assets/readme/flight.mp4">气球飞艇</a> ·
  <a href="docs/character-prompts.md">换角提示词</a>
</p>

# 白龙娘

住在 Windows 任务栏上的 Q 版 ChatGPT 龙娘。她带着一朵小云，走过的地方会冒出花草。把她拖到屏幕角落，她就侧过身，倚着屏幕边坐下。

![白龙娘在任务栏左端、中央和右端的三种坐姿](assets/readme/perch.png)

## 接她到桌面

适用于 **Windows 11 x64**。

1. 下载并双击 [白龙娘安装程序（EXE）](https://github.com/Koala-No/ChatGPT-Dragon-Pet/releases/latest/download/BailongPet-Setup-win-x64.exe)。
2. 如果提示缺少运行时，安装微软的 [.NET 10 桌面运行时 x64](https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe)，回到安装窗口点「重试」。也可以在[微软下载页](https://dotnet.microsoft.com/zh-cn/download/dotnet/10.0)选择 **.NET Desktop Runtime → Windows → x64**。
3. 拖住她放到任务栏上沿，松手。想让她站起来，往上拖一点就行。

安装完成后她会自动出现，桌面和开始菜单里都会多一个「白龙娘」快捷方式。点一下托盘图标可以隐藏或叫回她，右键角色或托盘图标能打开菜单。只有设置窗口会出现在任务栏上。

[发布页](https://github.com/Koala-No/ChatGPT-Dragon-Pet/releases/latest)也提供 ZIP 和 SHA-256 校验文件。使用 ZIP 安装时，完整解压后双击 **安装.cmd**。两种安装方式都保留已有设置。

## 和她玩一会儿

安静待着时，她会偶尔动动耳朵、伸个懒腰，或者抱着小云打盹。坐在任务栏和靠在角落时，她会保持原来的坐姿，接连两次的小动作各有不同。

| 试试这样做 | 她的反应 |
| --- | --- |
| 摸摸龙角，再戳一下脸颊 | 护住龙角、鼓脸，连点和长按还有别的表情 |
| 点她手边的小云 | 抛起来再接住，长按会把小云抱进怀里 |
| 右键选「沿任务栏散步」 | 一路开花。坐下后，两边的花丛还会陪她约 20 秒 |
| 右键选「绕屏一圈」 | 爬墙或拉着气球上升，滑绳或坐飞艇横穿屏幕，再从另一边下来 |
| 下爬时失手了，点点她 | 落地后可能眼泪汪汪，也可能晕头转向。轻点就能安慰她 |

开启「自动绕屏」后，她站在桌面上也会自己出发，绕完回到原位。每趟分三段独立随机选择。爬墙和气球各占一半，滑绳和飞艇也各占一半。开启「偶尔摔落」后，下爬时有 32% 的概率失手。想看指定路线，可以在「更多动作」里直接选。

双击跳跃，滚轮调整大小。右键「查看 8K 立绘」能打开 [5120 × 7680 的角色大图](assets/portrait-8k.png)。

<details>
<summary>看 16 种互动表情</summary>

![站姿、坐姿和斜坐时的互动差分](assets/readme/reactions.png)

</details>

## 调成你喜欢的样子

右键打开「设置」，也可以在桌宠获得焦点时按 <kbd>Ctrl</kbd> + <kbd>,</kbd>。

- **常规**　大小从 60% 到 200%，动画可选 15、30、60、90 或 120 FPS。开机启动可选登录即启、启动文件夹、延迟 15 秒，也可以关闭。
- **互动**　分别控制视线跟随、偶尔散步、自动绕屏、偶尔摔落和任务栏开花。需要安静时，可以暂停自动动作。
- **额度**　按需开启 Codex 和 DeepSeek Harness。可以显示在她头顶，也可以只在设置里看。
- **更新**　启动 30 秒后检查一次 GitHub 正式版，此后每 12 小时检查一次。发现新版会在托盘提醒。点「下载更新」，校验解压完成后双击「安装.cmd」即可保留设置升级。
- **关于**　查看当前版本、作者主页和项目仓库。

<details>
<summary>查看右键菜单和五个设置页面</summary>

<p align="center">
  <img src="assets/readme/menu.png" width="25%" alt="Windows 原生右键菜单">
  <img src="assets/readme/settings.png" width="68%" alt="大小、帧率和开机启动设置">
</p>

<p align="center">
  <img src="assets/readme/play.png" width="48%" alt="互动设置">
  <img src="assets/readme/usage.png" width="48%" alt="可选的额度与余额显示">
</p>

<p align="center">
  <img src="assets/readme/updates.png" width="48%" alt="GitHub 更新检查">
  <img src="assets/readme/about.png" width="48%" alt="作者和项目主页">
</p>

</details>

<details>
<summary>额度和余额从哪里来？</summary>

两项默认关闭。开启后，桌宠约每 15 秒查看对应应用是否在运行，运行期间每 3 分钟刷新一次。退出对应应用后，气泡会自动收起。

**Codex** 使用本机已登录的 [Codex App Server](https://developers.openai.com/codex/app-server/) 读取账户提供的 5 小时和每周剩余比例及重置时间。

**DeepSeek Harness** 使用用户环境变量 `DEEPSEEK_API_KEY` 查询 [DeepSeek 官方 API 余额](https://api-docs.deepseek.com/zh-cn/api/get-user-balance/)。点「环境变量」可打开 Windows 设置，配置好后点「立即刷新」。密钥保存在环境变量中。

</details>

## 换成自己的角色

准备一张全身参考图，复制[通用换角提示词](docs/character-prompts.md)，从第一张站姿画到坐姿、攀爬和互动差分。[贴图规格](docs/character-assets.md)列出了 39 张 PNG 的尺寸、分格和动作锚点。替换前可以先用[离线预检脚本](scripts/Test-Character.ps1)找出漏图和空白帧。

## 开发与计划

C# 负责 Windows 窗口、托盘和动作时序，Rust 负责贴图打包、解码与缩放。8K 立绘单独存放，桌宠按当前显示尺寸加载动作资源。

[构建与发布](docs/development.md) · [开发计划](docs/roadmap.md) · [问题反馈](https://github.com/Koala-No/ChatGPT-Dragon-Pet/issues)

## 作者与致谢

由 [Koa · @Koala-No](https://github.com/Koala-No) 制作。角色造型参考 [Pixiv 作品 148186519 的第 4 张图](https://www.pixiv.net/artworks/148186519)，桌宠设计受到 [bailong-desktop-pet](https://github.com/jingh12312-rgb/bailong-desktop-pet) 启发。

项目代码和文档采用 [MIT-FC 1.0](LICENSE)。角色、标识和依赖的来源见[素材与第三方组件](THIRD-PARTY-NOTICES.md)。
