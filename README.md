![Resonance HUD](media/cover.jpg)

[Download · 下载](https://github.com/MyosotiSylvatica/Resonance-HUD/releases/latest) · [SPT Forge](https://sp-mod.com/mod/3793/resonance-hud)

## Resonance HUD

**F12 → Hit Feedback → Kill styles & mixing / 命中反馈 → 击杀样式与混搭**

![Kill styles](media/feedback-1.png)

![Mixes](media/feedback-2.png)

![Retro row](media/retro-row.png)

**1.4.6** · F12 → Layout → Weapon → Edit parts · 按住 F8 试用布局，松开返回编辑。

[Ultrawide comparison · 超宽屏对比](media/wide-compare.jpg) · [Suit Assistant preview · 可选扩展预告](media/suit-preview.png)

[1.4.6 changes · 更新日志](CHANGELOG.md)

SPT 5.0.x only · [SPT 4.1.6 旧版下载 / previous build](https://github.com/MyosotiSylvatica/Resonance-HUD/releases/tag/v1.4.4)

Keep Defaults next to the DLL. Use F12 → Panels for stow and idle fade settings.

请保留 DLL 旁的 Defaults 文件夹。收枪渐隐和空闲隐藏可在 F12 的显示面板调整。

**1.4.6** · [Build, test and verify](BUILD.md) · [MIT license](LICENSE)

**1.4.6** · [构建与验证](BUILD.md) · [MIT 许可证](LICENSE)

**SPT 5.0.x · Client only · English / 中文 / Русский**

Track your chamber, reload options and squad at a glance. Move the information you need into view and clear the center for aiming.

查看膛内状态、可用备弹和小队动向。自由调整布局，为瞄准留出视野。独立客户端模组，无需服务端插件或通行证。

F12 → Hit Feedback · Optional damage and target health start off. 命中反馈中的伤害和敌方血量默认关闭。

### Gameplay · 实战演示

**Target health & damage · 敌方血量与伤害**

![Hit feedback](media/damage143.gif)

> **Counter fixed in 1.4.3.** This earlier recording shows M855A1 ×52 from a 40-round magazine. The right-hand counter now counts each confirmed round once per target. Misses do not count.
>
> **右侧命中计数已在 1.4.3 修复。** 旧录像里 40 发弹匣出现了 M855A1 ×52。现在同一发子弹命中同一目标只计一次，脱靶不计。

**Reload · 换弹** — Watch the magazine drop from 40 to 02 and return to 40. The partially used magazine moves into reserve.  
弹匣从 40 发打到 02 发，换弹后回到 40 发，换下的余弹匣进入备弹栏。

![Reload](media/reload143.gif)

[Headshot · 爆头](media/01-headshot.gif) · [Stairs · 楼梯交火](media/02-stairs.gif) · [M67 · 手雷](media/03-boss-M67.gif)

### Quick start · 快速上手

1. Close the game and merge the ZIP’s **BepInEx** folder into the game root. Keep one copy of **ResonanceHUD.dll**.  
   关闭游戏，将压缩包里的 **BepInEx** 合并到游戏根目录。升级时只保留一份 **ResonanceHUD.dll**。
2. Open **F12 → Echo-ResonanceHUD → Open HUD settings**. Drag to move, scroll to resize, Shift-click to group and use arrow keys for fine adjustments.  
   打开 HUD 设置，进入布局编辑器。拖动定位、滚轮缩放、Shift 加单击多选、方向键微调。单人也能预览队友栏。

![In-game layout editor · 游戏内布局编辑器](media/HUD-layout-133.png)

Window preview with simulated squad data · 窗口预览使用模拟队友数据

### Compass and squad · 罗盘与小队

The compass stays expanded with optional edge fading. Red numbers show incoming fire. Flip the compass and snap it to the center line in the editor.

罗盘常驻展开，可开启两侧渐隐。红色航向数字提示受击方向，可在编辑器中翻转罗盘和吸附中线。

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

Adjust vitals, stamina, weight, the compass and hit feedback. The weapon panel moves as a unit. Tune hit marker opacity, gap, outline, motion and sounds in F12.

可调整生命、体力、负重、罗盘和命中反馈。武器栏整体移动。F12 可调整命中标记透明度、间距、描边、动画和音效。

[Layout preview · 布局示意](media/HUD-layout-group.png) · [Hit markers · 命中示意](media/clear-sight.gif) · [Vitals · 状态栏](media/vitals.png)

### Testing and feedback · 测试反馈

The damage and magazine clips show gameplay. Earlier diagrams are offline previews. Live Fika extraction, scope alignment and performance still need testing. Please include your versions, map, host or client role and steps to reproduce.

伤害与弹匣换弹为实战录像，旧版示意图为离线预览。Fika 撤离、倍镜定位及性能仍需实测。欢迎附上版本、地图、主客机身份和复现步骤。

[Full changelog · 完整更新记录](CHANGELOG.md) · [All releases · 历史版本](https://github.com/MyosotiSylvatica/Resonance-HUD/releases)


