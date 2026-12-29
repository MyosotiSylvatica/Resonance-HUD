![Resonance HUD](media/cover.jpg)

[Download · 下载](https://github.com/MyosotiSylvatica/Resonance-HUD/releases/latest) · [SPT Forge](https://sp-mod.com/mod/3793/resonance-hud)

## Resonance HUD

**1.1.5 source review** · [Build, test and verify](BUILD.md) · [MIT license](LICENSE)

**1.1.5 源码整理** · [构建与验证](BUILD.md) · [MIT 许可证](LICENSE)

**SPT 5.0.x · Client only · English / 中文 / Русский**

Track your chamber, reload options and squad at a glance. Move the information you need into view and clear the center for aiming.

查看膛内状态、可用备弹和小队动向。自由调整布局，为瞄准留出视野。独立客户端模组，无需服务端插件或通行证。

### Quick start · 快速上手

1. Close the game and merge the ZIP’s **BepInEx** folder into the game root. Keep one copy of **ResonanceHUD.dll**.  
   关闭游戏，将压缩包里的 **BepInEx** 合并到游戏根目录。升级时只保留一份 **ResonanceHUD.dll**。
2. Open **F12 → Echo-ResonanceHUD → Open HUD settings**. Drag to move, scroll to resize, Shift-click to group and use arrow keys for fine adjustments.  
   打开 HUD 设置，进入布局编辑器。拖动定位、滚轮缩放、Shift 加单击多选、方向键微调。单人也能预览队友栏。

### Compass and squad · 罗盘与小队

**1.1.4** expands the compass when you turn or take fire. Red heading numbers indicate incoming bullet hits. Use Flip compass and Center snap in the layout editor. Chevrons count additional teammates on the same bearing. Check the squad panel for distance.

转向或受击时罗盘展开，红色航向数字提示子弹大致来向。布局编辑器可翻转罗盘、开关中线吸附。菱形旁每档箭头代表同方向多一名队友，具体距离看左上角。

![Compass preview · 罗盘离线示意](media/HUD-111-tactical.gif)

- **Orange / 橙闪** — Firing · 正在开火
- **Red pulse / 红色脉冲** — Taking damage · 受到伤害
- **Hollow red / 红色空心** — Below 40% health · 生命低于 40%
- **Gray cross / 灰叉** — Confirmed death · 确认阵亡

Use outlines with your host’s permission. Aiming switches to small overhead markers. Fika-confirmed extractions clear the card without renumbering the squad.

请征得房主同意后开启队友轮廓。开镜时改用头顶小角标。Fika 确认撤离后，卡片收起，其余队友编号不变。

[Extraction animation · 撤离动图](media/HUD-111-four-exits.gif) · [Marker guide · 箭头示意](media/HUD-111-direction.png)

### Weapons and ammunition · 武器与弹药

The chamber indicator is separate from magazine capacity. Spare magazines and loose rounds count compatible items directly in your rig and pockets. Shotguns, bolt actions, revolvers and launchers have dedicated loading displays.

膛内弹单独显示。备弹只统计胸挂和口袋里直接存放的兼容弹匣及散装弹药。霰弹枪、栓动步枪、左轮和榴弹发射器分别显示装填状态。

![M4A1 at the shooting range · M4A1 靶场实机截图](media/M4A1-range.png)

![Chamber and reload preview · 逐发装填示意](media/109-01-feed.gif)

[Launchers · 榴弹](media/109-03-launchers.gif) · [JAM · 故障](media/jam.gif) · [Optics · 倍率](media/zoom.gif)

### Layout and feedback · 布局与反馈

Adjust 14 elements, including vitals, stamina, weight, the compass and hit feedback. The weapon panel moves as a unit. Tune hit marker opacity, gap, outline, motion and sounds in F12.

可调整 14 个元素，包括生命、体力、负重、罗盘和命中反馈。武器栏整体移动。F12 可调整命中标记透明度、间距、描边、动画和音效。

[Layout preview · 布局示意](media/HUD-layout-group.png) · [Hit markers · 命中示意](media/clear-sight.gif) · [Vitals · 状态栏](media/vitals.png)

### Testing and feedback · 测试反馈

The animations are offline previews. Live Fika extraction, scope alignment and performance still need testing. Please include your versions, map, host or client role and steps to reproduce.

动图为离线示意。Fika 撤离、倍镜定位及性能仍需实测。欢迎附上版本、地图、主客机身份和复现步骤。

[Full changelog · 完整更新记录](https://github.com/MyosotiSylvatica/Resonance-HUD/blob/main/CHANGELOG.md) · [All releases · 历史版本](https://github.com/MyosotiSylvatica/Resonance-HUD/releases)

## Build / 构建

Use PowerShell, the .NET SDK Roslyn compiler and a local SPT installation with generated BepInEx interop assemblies. Run from the repository folder. / 使用 PowerShell、.NET SDK 的 Roslyn 编译器和已生成 BepInEx 互操作程序集的本地 SPT 客户端，在仓库目录运行。

Download SPTushonka.Analyzers.IL2CPP 1.3.5.1-48982.8 from the SPT NuGet feed and extract the package into ./analyzer/ before building. / 编译前将上述分析器包解压到 ./analyzer/。

    ./build.ps1 -root 'D:\SPT' -compiler 'C:\path\to\Roslyn\bincore\csc.dll'

MIT © 2026 Echo. No game assemblies or third-party sounds are bundled. / MIT 许可。未附带游戏程序集或第三方音效。
