# 换角贴图规格

按[换角提示词](character-prompts.md)画完角色，把 39 张同名 PNG 放进同一目录，保留文件名大小写。8K 立绘和程序图标单独放在目录外。

## 替换前检查

在 Windows 上用 PowerShell 7 打开仓库根目录，指定候选目录。例如把文件直接放在 `artifacts/character-candidate/` 下。

```powershell
pwsh -File ./scripts/Test-Character.ps1 -Path ./artifacts/character-candidate
```

省略 `-Path` 时检查仓库内的 [assets/character](../assets/character/)。[预检脚本](../scripts/Test-Character.ps1)只读、离线运行，检查文件名、画布尺寸和每通道 8 位的 RGBA PNG 格式。它会解码 39 张图，逐一检查 127 个打包图格，每格都应同时含有可见像素和全透明像素。出错时按文件名和格子位置修改，行号与列号从 1 开始。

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
| 1254 × 1254 | — | — | [climbDetails](../assets/character/climbDetails.png)、[cornerLeft](../assets/character/cornerLeft.png)、[cornerRight](../assets/character/cornerRight.png) |
| 1254 × 1254 | 627 | 627 | [cornerLeftActs](../assets/character/cornerLeftActs.png)、[cornerRightActs](../assets/character/cornerRightActs.png)、[cornerRightFall](../assets/character/cornerRightFall.png)、[cornerRightFriends](../assets/character/cornerRightFriends.png)、[cornerRightPlay](../assets/character/cornerRightPlay.png)、[cornerRightRest](../assets/character/cornerRightRest.png)、[cornerRightTouch](../assets/character/cornerRightTouch.png)、[ropeSlide](../assets/character/ropeSlide.png) |
| 1254 × 1254 | 627 | 624 | [trailWalk](../assets/character/trailWalk.png) |
| 1086 × 1448 | — | — | [climbCore](../assets/character/climbCore.png)、[climbFlinch](../assets/character/climbFlinch.png) |

[打包器](../native/bailong_pixels/src/bin/pack.rs#L20-L27)先按分格线切图，渲染时再从格内取需要的区域。**保留模板的透明留白**，这样同一个角色换姿势时，眼睛、手和脚才能留在原位。尤其注意 `masterPlay` 的左右两格宽度不同，`trailWalk` 的上下两排高度不同。

## 画面应该对齐哪里

| 场景 | 检查方法 |
| --- | --- |
| 站立、跑步和视线 | 打开 [Clips.json](../assets/Clips.json)，按 `Sheet` 查文件名。`X、Y、W、H` 是原图裁切框，`Scale、Center、Bottom` 决定画到窗口时的大小、水平中心和底边。先在裁切框里对齐鞋底，再核对发梢和衣摆。 |
| 正坐、斜坐和眨眼 | 正坐时裙摆贴着 `y=1261`，鞋底到 `y=1370`。眨眼会从 `blink` 取眼部贴到坐姿上。把睁眼图和眨眼图叠起来看眼角，再核对[正坐和斜坐的瞳孔位置](../src/BailongPet/Rendering/Layer.cs#L246-L318)。 |
| 点按和长按 | [Expressions 表](../src/BailongPet/Rendering/Layer.cs#L124-L178)中，`A、B` 是左右列各自的横向锚点，`Base、Base2` 是上下排的纵向基线，均按整张原图计。正面看脚底，坐姿看坐面，斜坐看贴墙的外轮廓。部位位置变化时一起核对[触摸区域](../src/BailongPet/Animation/Reactions.cs#L56)。 |
| 散步和滑绳 | [步态定位](../src/BailongPet/Rendering/Layer.cs#L206-L244)按每一步的脚底线对齐。滑绳按每格左上角计算，短绳两端约在 `(237, 64)` 和 `(407, 64)`，与[两边的长绳](../src/BailongPet/Rendering/EdgeEffects.cs#L32-L53)连起来。 |
| 气球和飞艇 | `airborne` 上排两格的握绳点按各格左上角计算，分别约在 `(122, 150)` 和 `(110, 150)`，见[握点与裁切](../src/BailongPet/Rendering/Layer.cs#L182-L204)。[飞艇](../src/BailongPet/Rendering/SkyBoat.cs#L121-L145)复用 `cornerRight` 上部，重点看手与船舷的接触。 |
| 攀爬 | `climbCore` 和 `climbFlinch` 的肩、腰重合。`climbDetails` 按整张图打包，手、鞋和饰物分别按[四个裁切框](../src/BailongPet/Rendering/ClimbRig.cs#L15-L18)取图，运动时围绕各自的固定点旋转。 |

<details>
<summary>查看攀爬部件的四个固定点</summary>

在 `climbDetails.png` 上用辅助线标记下面的点。每个坐标都从整张图左上角量起。

| 部件 | 对齐位置 | 代码位置 |
| --- | --- | --- |
| 鞋 | 鞋尖 `(506, 400)` | [Calf](../src/BailongPet/Rendering/ClimbRig.cs#L166) |
| 装饰 | 纹样中心 `(941, 326)` | [Skirt](../src/BailongPet/Rendering/ClimbRig.cs#L143-L144) |
| 握拳 | 贴墙一侧 `(444, 884)` | [Arm](../src/BailongPet/Rendering/ClimbRig.cs#L203) |
| 伸手 | 指尖一侧 `(1132, 921)` | [Arm](../src/BailongPet/Rendering/ClimbRig.cs#L201) |

</details>

预检通过后，在项目副本中替换同名文件。按[开发指南](development.md)选对应动作导出预览，观察角色眨眼时脸部、坐下时裙摆、换脚时鞋尖是否稳定。
