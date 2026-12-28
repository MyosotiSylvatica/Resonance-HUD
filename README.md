![Resonance HUD](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.5/media/cover.jpg)

## Resonance HUD

A standalone client HUD for SPT 5.0.x. No server plugin or battle pass required.
适用于 SPT 5.0.x 的独立客户端 HUD，无需服务端插件或通行证。

## 1.1.0 · Magazine and squad layout fixes

- **Quick reloads** — Only compatible magazines directly in the tactical rig or pockets appear on the HUD. Backpack magazines no longer inflate the count. Loose ammo counts and totals follow the same rule. Reload priority applies only to accessible stacks.
- **Spare magazines** — Fixed clipped magazine icons, fill bars and round counts on weapons such as the TRG M10. When both spare magazines and loose ammunition are available, the magazines use a compact row above the loose rounds. With no loose rounds, magazines keep the full-height layout.
- **Squad panel** — The health readout and status badges now sit flush against the health bar. The bar also reaches the end marker without a gap.
- Existing HUD settings are preserved. Please include the weapon, reserve loadout, resolution and HUD scale when reporting layout issues.

## 1.1.0 · 弹匣与队友栏排版修复

- **快速换弹** — 只显示胸挂和口袋内直接存放的兼容弹匣，背包里的弹匣不再计入。散装弹药的弹种、数量和总数也只统计胸挂和口袋内可直接装填的兼容弹药。
- **备用弹匣** — 修复 TRG M10 等武器的弹匣图标、余量条和数字被裁切的问题。同时携带备用弹匣与散装备弹时，弹匣在上排紧凑显示，散装备弹信息单独放在下排。没有散装备弹时，弹匣恢复正常高度。
- **队友栏** — 血量数字底板和状态标记贴紧血条，消除血条与末端标记之间的空隙。
- 保留原有 HUD 设置。如仍有排版问题，欢迎附上武器、备弹组合、分辨率和 HUD 缩放比例。

# Resonance HUD 1.0.9

## Reloading and chamber status
- The Mosin, SKS and shotguns now show individual rounds or magazines according to the feed system and reload action. Slots fill one at a time and retain the loaded count if you interrupt a reload.
- The +1 appears only above the round counter. The blue chamber icon stands on its own. The next round stays in the magazine display until chambering is confirmed. Chamber tracking now checks shot, ejection and feed events against the live round to address premature bolt-action indicators and missing shotgun indicators.
- Rifle rounds have a tapered neck and pointed tip. Shotgun shells have a distinct base and rim. The chamber flashes red on firing, then fades outward to both sides.

## Launchers and revolvers
- The GL40 and M32A1 show separate labels for the current round and the preferred reload type. This makes mixed loads easier to read.
- The reserve display follows the first entry in the game’s reload list. If the list is empty, it falls back to the most plentiful compatible loose round.
- M433 ×4 | +9 means four M433 rounds out of nine compatible loose rounds in total. The total includes those four and may include backpack rounds that are unavailable for a quick reload.
- The GL40 silhouette expands on firing and leaves a hollow outline with a red slash. Revolvers and revolving launchers show a ripple around the fired chamber as the cylinder turns.

## Other changes
- Added a thin black outline to the equipped weapon silhouette for better contrast on bright backgrounds, with a slightly stronger edge on compact weapons.
- Split 10–20 cartridge slots across two rows with equal divider gaps. Enlarged revolver and revolving shotgun cylinders below the rail, with inventory ammo icons on the right. Linked chambers now rotate with the active ring.
- Tightened spacing between the ammo type, stack count and total using measured text widths.
- The weapon HUD shows zeroing distance for iron sights when the game exposes it.
- At full health, the usual up or down indicator remains visible when the game reports a nonzero health rate.

The GIFs are UI mockups. Firing effects are shown in slow motion. If you spot an issue, please share your weapon, magazine, ammo type and reload sequence.

# Resonance HUD 1.0.9 更新日志

## 逐发装填与膛内状态
- 莫辛、SKS 和霰弹枪等武器按实际供弹方式显示弹列或弹匣。逐发装填时，弹位随装填进度逐个亮起，中断后保留已经装入的数量。
- +1 仅显示在余弹数字右上角，独立膛位只用蓝色图标表示。逐发装填时，待送弹的那一发保留在弹仓栏，确认上膛后才扣除。击发后检查退壳、送弹与膛内实弹，修正未拉栓时重复显示和霰弹枪补弹时漏显的问题。
- 步枪弹改用尖头收颈剪影，霰弹改用分段弹壳。击发时膛内弹短暂闪红，向左右扩散后淡出。

## 榴弹与转轮
- GL40 和 M32A1 分别标出「当前」和「换弹」弹种，混装时可直接查看型号。
- 备弹栏优先显示游戏换弹列表中的第一种弹药。没有可用列表时，优先显示数量最多的兼容散装弹药。
- 例如 M433 ×4 | +9 表示有 4 发 M433，共有 9 发兼容备弹。总数已包含这 4 发，也可能包含背包内无法直接按 R 装填的弹药。
- GL40 击发时榴弹剪影向外扩散，空心轮廓上出现红色斜杠。左轮和六管榴弹的扩散环从击发仓位向外展开，弹巢随当前仓位转动。

## 其他调整
- 当前武器剪影增加细黑色描边，小型武器的边缘略加粗，改善亮背景下的辨识度。
- 弹仓 10～20 发自动分两排，竖线两侧等距。左轮和转轮霰弹枪的弹巢移至下方，放大弹位，右侧显示库存备弹图标。转轮增加连线，外圈跟随当前弹位。
- 备弹栏按文字宽度紧凑排列，缩短弹种名称、数量和总数之间的间距。
- 支持读取归零距离的机械瞄具也可在武器栏显示距离。
- 满血时，若游戏仍提供非零生命变化速率，沿用生命条旁的上升或下降角标。

动图为界面示意，击发反馈部分经过慢放。欢迎反馈具体武器、弹匣和弹种组合，以及出现问题时的装填步骤。



![Individual loading and chamber timing / 逐发装填与上膛](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.9/media/109-01-feed.gif)

![Firing feedback in slow motion / 击发反馈慢放](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.9/media/109-02-flash.gif)

![GL40 and M32A1 reserves / 榴弹备弹](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.9/media/109-03-launchers.gif)

## Previous versions / 历史版本

## 1.0.8 · Tube magazines, break actions and revolvers

- **Tube and fixed magazines** show filled and empty slots as you reload. On the MP-153, 05 / 8 +1 means five shells in the tube and one in the chamber. Capacities above 20 use a proportional bar.
- **MP-18 and MP-43** use individual chamber indicators. On the MP-43, L and R show each barrel's load separately, including mixed loads.
- **Five- and six-shot cylinders** follow the active chamber on the MTs-255-12, RSh-12, Rhino and M32A1. White means live, gray means empty and red means a spent case when reported by the game. The mint ring marks the active chamber.
- **Reserve ammo** shows up to two loose ammo types in selector order when available. +N counts additional types, not rounds. Weapons that support both reload methods keep spare magazines visible. Single-use signal devices without chambers show SINGLE USE.
- Please report unexpected chamber order, ammo selection or Fika behavior with the weapon, magazine and ammo types.

## 1.0.8 · 逐发装填、折开式武器与转轮

- **管式与固定弹仓**随装填逐格更新。以 MP-153 为例，05 / 8 +1 表示弹仓内有 5 发，膛内另有 1 发。容量超过 20 发时改用比例条。
- **MP-18 和 MP-43** 独立显示弹膛状态。双管的 L、R 分别显示两侧弹种，混装时也能区分。
- **五发与六发转轮**跟随当前仓位转动，适用于 MTs-255-12、RSh-12、Rhino 和 M32A1。白色表示实弹，灰色表示空位，游戏返回已击发弹壳时显示红色。薄荷绿圆环标记当前仓位。
- **备用散装弹药**优先按游戏选择器顺序显示前两种，+N 表示其他弹种数。兼容两种装填方式的武器保留备用弹匣显示。无独立弹膛的一次性信号弹显示 SINGLE USE。
- 欢迎反馈仓位顺序、换弹优先级及 Fika 联机表现，请附上武器、弹匣和弹种。

### Animation mockup · 动画示意

![MP-153, MP-18, MP-43 and MTs-255-12](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/3e3735ae969fc513c5c34088ffdecf28536bfceb/media/Resonance-HUD-108.gif)

## 1.0.7 · HUD layout editor and standalone launchers / 布局编辑器与独立榴弹发射器

- Move and resize 14 HUD elements in F12, including the compass, squad list, zoom, reticle, hit marker, kill banner and armor indicators. The weapon panel stays together. Shift-click to move several elements, scroll to resize and use the arrow keys to fine-tune. Select overlapping elements from the menu.
- Set up the squad panel solo with sample teammates and matching compass markers. Fixed clipped arrows, reticles, kill previews and magnification labels in the editor.
- FN40GL and M32A1 now have dedicated ammo displays. The six-chamber cylinder follows the game's chamber index. White means loaded, red means spent and gray means empty. Reloading changes the affected chamber immediately. The first two reserve types follow the game's ammo selector order. +N counts additional types.
- Updated SPT patch integration, idle GUI handling and cleanup between raids. More testing is welcome, especially with Fika and mixed 40 mm loads. Please include your SPT version and reproduction steps.

- F12 布局编辑器支持单独移动和缩放 14 个元素，包括罗盘、队友栏、倍率、准星、命中、击杀及护甲提示。武器栏保持整体。Shift + 单击多选后可一起拖动，滚轮缩放，方向键微调，重叠时可从列表选取。
- 单人也能通过模拟队友及对应罗盘标记调整布局。修复编辑器中箭头、准星、击杀提示和倍率显示不全的问题。
- FN40GL 和 M32A1 新增专属弹药显示。六仓转轮跟随游戏仓位旋转，白色为实弹，红色为已击发，灰色为空仓。装卸直接更新对应仓位。备用弹药按游戏选择器顺序显示前两种，+N 表示其他弹种数。
- 更新 SPT 补丁接入方式、空闲界面处理及跨局缓存清理。欢迎反馈，尤其是 Fika 联机及 40 毫米混装弹药的表现，请附 SPT 版本和复现步骤。

### Layout mockups · 布局示意图

**Illustrations with sample data. The in-game controls may differ.** / 以下为模拟数据示意图，具体控件以游戏内为准。

![Multi-select / 多选拖动](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.7/media/HUD-layout-group.png)

![Compass at 125% / 罗盘缩放](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.7/media/HUD-layout-compass.png)

### Cylinder animation simulation · 转轮动画模拟

![M32A1 simulation / 转轮模拟](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.7/media/M32-rotation.gif)

### Weapon alerts · 武器提示

![JAM animation preview](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.5/media/jam.gif)

**Animation preview.** A red JAM replaces the fire mode during a malfunction. Press the trigger again to repeat the double outline pulse. Empty spare magazines and unloaded underbarrel launchers have red outlines.

**动画示意。** 枪械故障时显示红色 JAM，再次扣动扳机会重播双层轮廓扩散。空弹匣和未装填的下挂榴弹显示红色描边。

![Clear sight preview](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.5/media/clear-sight.gif)

Adjust hit marker opacity, gap, outlines and motion in F12. Save a custom preset for each style. The same settings apply when aiming down sights.
在 F12 调整命中提示的不透明度、间距、描边和动画。每个样式可保存自定义预设，开镜时沿用同一套设置。

### Weapon and grenades · 武器与手雷

![Continuous and stepped zoom with load warnings](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.5/media/zoom.gif)

**Animation demo.** Smooth zoom updates in tenths. Stepped changes roll vertically. The lightning bolt and arrows show increasing load penalties.
**动画演示。** 无级变倍按 0.1× 更新，分档切换时数字上下滚动。闪电和向下箭头提示负重惩罚档位。

![Switching to the underbarrel launcher](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.5/media/launcher.gif)

**Animation demo.** Switch to the underbarrel launcher to see the loaded grenade count in place of rifle ammo.
**动画演示。** 切换至下挂榴弹发射器时，步枪余弹位置改为榴弹剪影与装填数量。

![Left and right alignment with EMPTY preview](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.5/media/weapon.png)

**Layout preview.** Choose left or right grenade alignment next to magnification, or move the grenade display independently. Your last weapon stays visible while holding a grenade. +1 indicates a chambered round. Red EMPTY means the magazine and chamber are both empty.

**布局示意。** 手雷栏可在倍率旁左对齐、右对齐或独立拖动。手持手雷时保留上一把武器的信息。+1 表示膛内有弹，红色 EMPTY 表示弹匣与枪膛均已空。

### Vitals and layout · 状态与布局

![Vitals in game](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.5/media/vitals.png)

**In game.** Customize colors in F12. Overweight warnings show one to three arrows. Drag and resize health, energy, hydration and weight separately. Weight markers reflect your character's thresholds. Prefer icons? Try Classic.
**实机截图。** F12 可分项调色，超重时显示一至三个向下箭头。生命、能量、水分和负重可以独立拖动和缩放。负重分段按角色阈值变化，也可切换经典图标样式。

### Squad and hit feedback · 队友与命中反馈

![Squad layout with sample data](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.5/media/squad.png)

**Sample data.** The arrow points towards your teammate relative to your view. The panel shows range, health and supported effects. Use outlines only with your host's permission. Fika compatibility testing passed for 1.0.3.<br>
**模拟数据。** 指针按视角显示队友方向，列表提供距离、血量和可读取的状态。请征得房主同意后再使用队友轮廓。1.0.3 已通过 Fika 兼容性测试。

Choose from six muzzle reticles and preview eight hit and kill effects in the main menu. Adjust sounds, size and placement. The reticle follows the muzzle and does not predict bullet drop.
可选六种枪口准星，主菜单可预览八种命中和击杀效果并调节音量、大小和位置。准星沿枪口投射，不预测弹道下坠。

### Installation · 安装

Close the game and merge the ZIP's **BepInEx** folder into the game root. Keep only one ResonanceHUD.dll. Open **F12 → Echo-ResonanceHUD → Open HUD settings**. Settings are available in English, Chinese and Russian.
关闭游戏，把压缩包内的 **BepInEx** 合并到游戏根目录。升级时只保留一份 ResonanceHUD.dll。按 **F12 → Echo-ResonanceHUD → Open HUD settings**，可切换中英俄三语。

Feedback is welcome in the comments. For bugs, include your SPT version and steps to reproduce.
欢迎在评论区留下建议。反馈问题时请附上 SPT 版本和复现步骤。

## Build / 构建

Use PowerShell, the .NET SDK Roslyn compiler and a local SPT installation with generated BepInEx interop assemblies. Run from the repository folder. / 使用 PowerShell、.NET SDK 的 Roslyn 编译器和已生成 BepInEx 互操作程序集的本地 SPT 客户端，在仓库目录运行。

Download SPTushonka.Analyzers.IL2CPP 1.3.5.1-48982.8 from the SPT NuGet feed and extract the package into ./analyzer/ before building. / 编译前将上述分析器包解压到 ./analyzer/。

    ./build.ps1 -root 'D:\SPT' -compiler 'C:\path\to\Roslyn\bincore\csc.dll'

MIT © 2026 Echo. No game assemblies or third-party sounds are bundled. / MIT 许可。未附带游戏程序集或第三方音效。
