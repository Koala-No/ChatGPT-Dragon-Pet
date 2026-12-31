<p align="center">
  <img src="assets/readme/hero.gif" width="100%" alt="星眠坐在任务栏上，怀里抱着小云，裙摆两边开出小花">
</p>

<p align="center">
  <a href="https://github.com/Koala-No/ChatGPT-Dragon-Pet/releases/download/v1.8.0/BailongPet-Setup-win-x64.exe"><strong>下载白龙娘 v1.8.0 · Windows x64</strong></a> ·
  <a href="https://github.com/Koala-No/ChatGPT-Dragon-Pet/releases/tag/v1.8.0">发行说明与校验文件</a> ·
  <a href="https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe">.NET 10 桌面运行时</a><br>
  <a href="assets/readme/trailer.mp4">宣传片</a> ·
  <a href="assets/readme/lap.mp4">完整绕屏</a> ·
  <a href="assets/readme/flight.mp4">气球飞艇</a> ·
  <a href="docs/云上小站.md">云上小站使用手册</a>
</p>

# 白龙娘

把星眠拖到任务栏上沿，她会抱着小云坐下。再往角落挪一点，她就倚着屏幕侧坐，一只脚踩在边沿，另一只脚自然垂下。等她去散步，身后还会开出一串小花。

**v1.8.0** 把星眠、澜汐、琉光和豆芽接到了同一扇窗前。右键桌宠，打开「云上小站」，给四位伙伴拍张合影，或者挑个安静的下午，拆一封她们寄来的信。

## 云上小站

在「留影」选「星海邮局」，点一下窗外的夜空。等烟花绽开，点「存动图」，就能把它存成一张循环播放的明信片。点「合影」，四位伙伴就都坐上窗台了。拖一拖，给她们换个座，再写一句寄语。

[![星海邮局窗台上的星眠和一朵烟花](assets/readme/station.png)](docs/云上小站.md#留一张明信片)

在星海邮局选中星眠，点照片右下角的邮戳，就能读到她的《落款》。信纸上多了一滴墨，她索性添了两只角，画成一条小龙。

四站共 **16 封回信**，都能离线读。喜欢哪封就收藏起来。点「保存折页」，把存下来的图单面打印，沿虚线对折，照片和信就各占一面了。

<details>
<summary>拆开星眠从海风车站寄来的《歪了几行》</summary>

[![星眠在信里解释最后几行字为什么写歪了](assets/readme/station-reply.png)](docs/云上小站.md#翻开回信册)

</details>

想让照片留在桌面，点「桌面相框」。在「回信册」点「星轨列车」，四季星轨号就停在桌面上。点车头放星星，双击车窗，读读窗边那位伙伴的信。

<p align="center">
  <img src="assets/readme/star-train.webp" width="640" alt="豆芽、澜汐、琉光和星眠坐在四季星轨号的窗边，小云开着车穿过夜空。">
  <br><em>四位乘客，怎么会有第五张车票？</em>
</p>

开始专注后，相框或列车上的时钟会换成倒计时。小云把新信悄悄收好，等你忙完再提醒。时间到了，给明信片盖一枚邮戳，记下这次专注了多久。

[把原图拖回来接着改](docs/云上小站.md#把原图拖回来接着改) · [让构建或训练任务给你捎信](docs/云上小站.md#小云捎信) · [记住上次写到哪儿](docs/云上小站.md#记住写到哪儿)

## 安装与更新

1. 在 Windows x64 上运行 [BailongPet-Setup-win-x64.exe](https://github.com/Koala-No/ChatGPT-Dragon-Pet/releases/download/v1.8.0/BailongPet-Setup-win-x64.exe)。
2. 如果提示缺少运行时，安装微软的 [.NET 10 桌面运行时 x64](https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe)，回到安装窗口点「重试」。
3. 安装完成后桌宠会自动出现。以后可以从桌面或开始菜单的「白龙娘」快捷方式启动。单击托盘图标让她隐藏或回来，右键打开菜单。

[发布页](https://github.com/Koala-No/ChatGPT-Dragon-Pet/releases/tag/v1.8.0)也提供 `BailongPet-1.8.0-win-x64.zip` 和两种安装包各自的 `.sha256` 文件。使用 ZIP 时，请完整解压后双击「安装.cmd」。可以在下载目录打开 PowerShell，运行 `Get-FileHash .\BailongPet-Setup-win-x64.exe -Algorithm SHA256`，把结果与对应校验文件中的摘要比较。校验 ZIP 时换成 ZIP 文件名。

**从旧版升级**，先保存手头的明信片，再直接运行新版安装程序。使用同一 Windows 账户覆盖安装会保留设置。v1.5.0 的更新器有 128 MiB 的大小限制，请直接从发布页下载新版 EXE。

主程序位于 `%LOCALAPPDATA%\Programs\BailongPet\BailongPet.exe`，偏好保存在 `%LOCALAPPDATA%\BailongPet\settings.json`。卸载会移除偏好，需要保留时请先备份。

## 四位伙伴，两种比例

右键桌宠，打开「切换角色」，选择伙伴和比例。从上到下依次是白龙娘星眠、小鲸娘澜汐、小猫娘琉光和豆包豆芽。左边是 Q 版，右边是原画比例。

<p align="center">
  <a href="assets/readme/seats.png"><img src="assets/readme/seats.png" width="49%" alt="四位伙伴的 Q 版左靠、正坐和右靠姿势"></a>
  <a href="assets/readme/originals.png"><img src="assets/readme/originals.png" width="49%" alt="四位伙伴原画比例的左靠、正坐和右靠姿势"></a>
</p>

右键选「查看 8K 立绘」可单独查看当前角色的大图。星眠的 Q 版立绘为 5120 × 7680，其余七张按各自原图等比放大。桌面动画使用独立的小尺寸动作帧。

「切换角色」里还有「小云贴纸」和「小星贴纸」。拖动可以换位置，右键可以调整大小、置顶或关闭。贴纸可以和动画角色一起留在桌面。

| 试试这样做 | 她的反应 |
| --- | --- |
| 摸摸星眠的龙角，再戳一下脸颊 | 护住龙角、鼓起脸颊。连点和长按还有别的表情 |
| 点星眠手边的小云 | 把小云抛起再接住，长按会把它抱进怀里 |
| 轻点澜汐的鲸尾、琉光的猫耳或豆芽的发圈 | 看看每位伙伴的小动作 |
| 双击桌宠，或用滚轮滚一下 | 双击会跳起来，滚轮能调整大小 |
| 右键选「沿任务栏散步」 | 一路开花，坐下后两侧的花丛还会陪她约 20 秒 |
| 右键选「绕屏一圈」 | 从一侧升到屏幕顶部，横穿屏幕，再从另一边下来 |
| 下爬时失手了，点点她 | 落地后可能眼泪汪汪，也可能晕头转向。轻点就能安慰她 |

在「更多动作」里可以指定路线，试试「爬墙滑绳」或「气球飞艇」。澜汐还能「骑鲸巡游」，琉光可以「乘星巡游」。想让她提前回来，右键选「停止绕屏」。

<details>
<summary>看看星眠的互动表情</summary>

![星眠站立、坐下和斜坐时的互动表情](assets/readme/reactions.png)

</details>

## 七个设置页面

右键桌宠或托盘图标选「设置」。在小站里也可以按 <kbd>Ctrl</kbd> + <kbd>,</kbd>。设置窗口里按 Ctrl + 1 至 Ctrl + 7，可以按下表顺序切换页面。

![白龙娘设置窗口](assets/readme/station-settings.png)

| 页面 | 可以调整的内容 |
| --- | --- |
| 常规 | 大小、帧率、置顶、全屏时隐藏和开机启动。支持登录即启、启动文件夹和延迟启动 |
| 互动 | 视线跟随、偶尔散步、自动绕屏、偶尔摔落、完整显示道具和任务栏开花，也可以暂停自动动作 |
| 额度 | 按需开启 Codex、DeepSeek Harness 和 Antigravity，选择是否显示在头顶 |
| 更新 | 手动检查或开启自动检查。点「下载更新」后，桌宠会校验并解压，打开目录后双击「安装.cmd」完成升级 |
| 关于 | 查看版本、作者主页和项目仓库 |
| 相框 | 选择桌面相框或四季星轨号，调整时钟、置顶和动效，也能指定下次打开小站时先看哪一页 |
| 收信 | 试收一封信，分别控制头顶的未读提示和伙伴的表情提醒。关闭提醒仍能收信 |

<details>
<summary>更新和额度查询什么时候联网？</summary>

留影、回信册、专注和本机收信都能离线使用。开启「自动检查更新」后，桌宠在启动约 30 秒后检查 GitHub 正式版，以后每 12 小时检查一次。

三项额度查询默认关闭。按需开启后，桌宠会检测对应应用是否在运行。可以关闭头顶显示，只在「设置 → 额度」里查看。

- **Codex** 使用本机已登录的 Codex App Server，显示账户提供的 5 小时和每周剩余额度及重置时间。
- **DeepSeek Harness** 用环境变量 `DEEPSEEK_API_KEY` 查询官方 API 余额。点「DeepSeek 密钥」打开 Windows 环境变量设置，配置好后点「立即刷新」。
- **Antigravity** 使用本机已登录的 Google 官方 CLI，显示 AI 积分或账户提供的模型额度。点「立即刷新」可以重新查询。

</details>

小站只接收本机当前用户、当前会话主动投递的短消息。退出桌宠后，信件、留言、窗口记录、专注次数和未保存的草稿会清空。**静态和动态明信片原图含明文寄语和编辑信息**，分享前请检查。详见[小站的数据说明](docs/云上小站.md#留在本机的内容)。

## 换成自己的角色

准备一张全身参考图，按[通用换角提示词](docs/character-prompts.md)和[贴图规格](docs/character-assets.md)制作站姿、坐姿、攀爬与互动表情。窗口、托盘和动作时序由 C# 管理，贴图打包、解码与缩放由 Rust 完成。

[构建与发布](docs/development.md) · [问题反馈](https://github.com/Koala-No/ChatGPT-Dragon-Pet/issues)

## 作者与致谢

由 [Koa · @Koala-No](https://github.com/Koala-No) 制作。角色造型参考 [Pixiv 作品 148186519](https://www.pixiv.net/artworks/148186519) 中的四张插画，桌宠互动设计受到 [bailong-desktop-pet](https://github.com/jingh12312-rgb/bailong-desktop-pet) 启发。

项目代码和文档采用 [MIT-FC 1.0](LICENSE)。角色、标识、插画和依赖的来源及许可见[素材与第三方组件](THIRD-PARTY-NOTICES.md)。
