# 换角贴图规格

## 伙伴图集

星眠的 Q 版使用[独立的分层贴图](#星眠的-q-版贴图)。其他角色按下表组织，文件名前缀分别为星眠 `Bailong`、澜汐 `Lanxi`、琉光 `Liuguang`、豆芽 `Douya`。构建时会把 PNG 打包成独立分块的贴图，运行时只解码当前需要的区域。

| 版本 | 动作图集 | 立绘和图标 |
| --- | --- | --- |
| 澜汐、琉光、豆芽的 Q 版 | [assets/companions](../assets/companions/)，每人 24 张，如 `LanxiPerch.png` | [assets](../assets/) 下的角色同名 PNG 和 ICO |
| 四位角色的原画比例版 | [assets/originals](../assets/originals/)，每人 23 张，如 `BailongOriginalPerch.png` | [assets/classic](../assets/classic/) 下的角色同名 PNG、`Preview.png` 缩略图和 `Original.ico` 图标 |

这两类角色的高清立绘由 [Portrait.cs](../src/BailongPet/Rendering/Portrait.cs) 在首次导出时等比缩放至长边 8192 像素。

| 文件后缀 | 分格和用途 |
| --- | --- |
| `Row00` 至 `Row10` | 每行 4 × 2。前九行使用 Pets 动作时序，首行第七格为中性站姿。最后两行从正上方顺时针覆盖十六个方向 |
| `Seat` | 2 × 2。正面坐姿、眨眼和两帧挥手 |
| `Perch` | 2 × 2。上排靠右墙，下排靠左墙，每排分别为睁眼、闭眼。近侧脚垂过任务栏，远侧鞋底留在上沿 |
| `Corner` | 2 × 2。三位 Q 版伙伴的飞艇和坐骑乘姿。原画版直接从 `Perch` 取乘姿 |
| `ClimbR`、`ClimbL` | 2 × 2。手掌对齐对应屏幕边缘，上下爬时按相反顺序换步 |
| `Air`、`Rail`、`Land` | 2 × 2。握气球与坠落、双向滑索、落地反应 |
| `StandA`、`StandB`、`SitA`、`SitB`、`LookSeat` | 4 × 2。站姿和坐姿各十六个互动差分，另有坐姿八向注视 |

重新制作时，[Prepare-PartnerRows.ps1](../scripts/Prepare-PartnerRows.ps1) 读取已验收的 Pets 工作目录，[CompanionPack](../scripts/CompanionPack/) 按连通区域给桌面姿势分格。制作原画版时分别传入 `-Original` 和 `--original`。Q 版的坐面与握点见 [SeatFrame.cs](../src/BailongPet/Rendering/SeatFrame.cs) 和 [CompanionArt.cs](../src/BailongPet/Rendering/CompanionArt.cs)，原画版见 [OriginalLayout.cs](../src/BailongPet/Rendering/OriginalLayout.cs)。滑索两端始终延伸到屏幕边缘。

## 星眠的 Q 版贴图

按[换角提示词](character-prompts.md)画完角色，把下表的 **40 张同名 PNG** 放进同一目录，保留文件名大小写。8K 立绘和程序图标单独放在目录外。

侧坐使用 8 张 `perch` 贴图。`cornerRight.png` 用于飞艇乘姿，`cornerRightFall.png` 用于摔落后的表情。仓库还保留了 7 张旧版 `corner` 参考图，[Windows 项目](../src/BailongPet/BailongPet.csproj)嵌入资源和仓库预检时都会跳过它们。

## 替换前检查

在 Windows 上用 PowerShell 7 打开仓库根目录，指定候选目录。例如把文件直接放在 `artifacts/character-candidate/` 下。

```powershell
pwsh -File ./scripts/Test-Character.ps1 -Path ./artifacts/character-candidate
```

省略 `-Path` 时检查仓库内的 [assets/character](../assets/character/)。[预检脚本](../scripts/Test-Character.ps1)只读、离线运行，检查文件名、画布尺寸和每通道 8 位的 RGBA PNG 格式。它会解码 40 张图，逐一检查 128 个打包图格，每格都应同时含有可见像素和全透明像素。出错时按文件名和格子位置修改，行号与列号从 1 开始。

## 画布和分格

点文件名可查看原图。表中的尺寸和分格线来自[贴图清单](character-assets.json)，单位为像素。左上角为 `(0, 0)`，X 向右，Y 向下。分格线上的像素归右侧或下方，横杠表示该轴整段使用。四格图通常从左上到右下按行排列。

| 宽 × 高 | X 分格 | Y 分格 | 文件名（省略 `.png`） |
| --- | ---: | ---: | --- |
| 1024 × 1536 | — | — | [master](../assets/character/master.png) |
| 1024 × 1536 | 512 | 768 | [greet](../assets/character/greet.png)、[leftA](../assets/character/leftA.png)、[leftB](../assets/character/leftB.png)、[rightA](../assets/character/rightA.png)、[rightB](../assets/character/rightB.png)、[sad](../assets/character/sad.png)、[think](../assets/character/think.png)、[watch](../assets/character/watch.png) |
| 1510 × 1041 | 755 | — | [blink](../assets/character/blink.png) |
| 1402 × 1122 | 701 | 561 | [lt](../assets/character/lt.png)、[rt](../assets/character/rt.png) |
| 1065 × 1477 | — | — | [seated](../assets/character/seated.png)、[seatedWave](../assets/character/seatedWave.png)、[seatedWaveOut](../assets/character/seatedWaveOut.png) |
| 1122 × 1402 | 561 | 701 | [airborne](../assets/character/airborne.png)、[hop](../assets/character/hop.png)、[masterFriends](../assets/character/masterFriends.png)、[masterRest](../assets/character/masterRest.png)、[masterTouch](../assets/character/masterTouch.png)、[seatedFriends](../assets/character/seatedFriends.png)、[seatedPlay](../assets/character/seatedPlay.png)、[seatedRest](../assets/character/seatedRest.png)、[seatedTouch](../assets/character/seatedTouch.png) |
| 1122 × 1402 | 580 | 701 | [masterPlay](../assets/character/masterPlay.png) |
| 1254 × 1254 | — | — | [climbDetails](../assets/character/climbDetails.png)、[cornerRight](../assets/character/cornerRight.png)、[perchLeft](../assets/character/perchLeft.png)、[perchRight](../assets/character/perchRight.png) |
| 1254 × 1254 | 627 | 627 | [cornerRightFall](../assets/character/cornerRightFall.png)、[perchLeftActs](../assets/character/perchLeftActs.png)、[perchRightActs](../assets/character/perchRightActs.png)、[ropeSlide](../assets/character/ropeSlide.png) |
| 1152 × 1224 | 576 | 612 | [perchTouch](../assets/character/perchTouch.png) |
| 1204 × 1244 | 602 | 622 | [perchPlay](../assets/character/perchPlay.png) |
| 1156 × 1240 | 578 | 620 | [perchRest](../assets/character/perchRest.png) |
| 1156 × 1236 | 578 | 618 | [perchFriends](../assets/character/perchFriends.png) |
| 1254 × 1254 | 627 | 624 | [trailWalk](../assets/character/trailWalk.png) |
| 1086 × 1448 | — | — | [climbCore](../assets/character/climbCore.png)、[climbFlinch](../assets/character/climbFlinch.png) |

[打包器](../native/bailong_pixels/src/bin/pack.rs#L20-L27)先按分格线切图，渲染时再从格内取需要的区域。**保留模板的透明留白**，这样同一个角色换姿势时，眼睛、手和脚才能留在原位。尤其注意 `masterPlay` 的左右两格宽度不同，`trailWalk` 的上下两排高度不同。

## 画面应该对齐哪里

| 场景 | 检查方法 |
| --- | --- |
| 站立、跑步和视线 | 打开 [Clips.json](../assets/Clips.json)，按 `Sheet` 查文件名。`X、Y、W、H` 是原图裁切框，`Scale、Center、Bottom` 决定画到窗口时的大小、水平中心和底边。先在裁切框里对齐鞋底，再核对发梢和衣摆。 |
| 正坐和眨眼 | 正坐时裙摆贴着 `y=1261`，鞋底到 `y=1370`。眨眼会从 `blink` 取眼部贴到坐姿上。叠放两张图，核对[正坐的眼角和瞳孔位置](../src/BailongPet/Rendering/Layer.cs#L382-L403)。 |
| 斜坐、眨眼和挥手 | [左右斜坐的坐面](../src/BailongPet/Rendering/Layer.cs#L345-L380)分别在 `perchLeft` 的 `y=989` 和 `perchRight` 的 `y=1027`。两张 `Acts` 图里每格为母版的半尺寸。叠放各帧时，臀部和远侧鞋底应贴着同一水平线，近侧脚垂过线。 |
| 点按和长按 | [Expressions 表](../src/BailongPet/Rendering/Layer.cs#L202-L256)中，`A、B` 是左右列各自的横向锚点，`Base、Base2` 是上下排的纵向基线，均按整张原图计。正面看脚底，坐姿看坐面，斜坐还要看贴墙的外轮廓。部位位置变化时一起核对[触摸区域](../src/BailongPet/Animation/Reactions.cs#L174)。 |
| 散步和滑绳 | [步态定位](../src/BailongPet/Rendering/Layer.cs#L281-L326)按每一步的脚底线对齐。滑绳按每格左上角计算，短绳两端约在 `(237, 64)` 和 `(407, 64)`，与[两边的长绳](../src/BailongPet/Rendering/EdgeEffects.cs#L56-L105)连起来。 |
| 气球和飞艇 | `airborne` 上排两格的握绳点按各格左上角计算，分别约在 `(122, 150)` 和 `(110, 150)`，见[握点与裁切](../src/BailongPet/Rendering/Layer.cs#L258-L279)。[飞艇](../src/BailongPet/Rendering/SkyBoat.cs#L167-L184)复用 `cornerRight` 上部，重点看手与船舷的接触。 |
| 攀爬 | `climbCore` 和 `climbFlinch` 的肩、腰重合。`climbDetails` 按整张图打包，手、鞋和饰物分别按[四个裁切框](../src/BailongPet/Rendering/ClimbRig.cs#L15-L18)取图，运动时围绕各自的固定点旋转。 |

<details>
<summary>查看攀爬部件的四个固定点</summary>

在 `climbDetails.png` 上用辅助线标记下面的点。每个坐标都从整张图左上角量起。

| 部件 | 对齐位置 | 代码位置 |
| --- | --- | --- |
| 鞋 | 鞋尖 `(506, 400)` | [Calf](../src/BailongPet/Rendering/ClimbRig.cs#L198) |
| 装饰 | 纹样中心 `(941, 326)` | [Skirt](../src/BailongPet/Rendering/ClimbRig.cs#L184-L185) |
| 握拳 | 贴墙一侧 `(444, 884)` | [Arm](../src/BailongPet/Rendering/ClimbRig.cs#L232) |
| 伸手 | 指尖一侧 `(1132, 921)` | [Arm](../src/BailongPet/Rendering/ClimbRig.cs#L230) |

</details>

预检通过后，在项目副本中替换同名文件。按[开发指南](development.md)选对应动作导出预览，观察角色眨眼时脸部、坐下时裙摆、换脚时鞋尖是否稳定。
