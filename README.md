![Resonance HUD](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.5/media/cover.jpg)

## Resonance HUD

A standalone client HUD for SPT 5.0.x. No server plugin or battle pass required.
适用于 SPT 5.0.x 的独立客户端 HUD，无需服务端插件或通行证。

## 1.0.6 · Magazine display and silhouette fix / 弹匣显示与剪影修复

- Restored weapon, grenade and magazine silhouettes on clients missing the previous graphics call. Icon processing keeps the cache and uses deferred readback if asynchronous readback is unavailable.
- Spare magazine icons and counts now follow the ammo counter thresholds. Default colors are white above 33%, yellow at 33% or below and red when empty.
- F12 → HUD settings → Tactical → Hollow magazines is on by default. Turn it off for solid silhouettes while keeping ammo colors and counts.

- 修复部分客户端武器、手雷和弹匣剪影退回原生彩图的问题。保留图标缓存，异步回读不可用时改为延后一帧读取。
- 备用弹匣图标和数字与主余弹指示器使用相同阈值。默认超过 33% 为白色，剩余 33% 及以下为黄色，打空为红色。
- F12 → HUD 设置 → 战术 → 空心弹匣，默认开启并按余弹比例填充。关闭后显示实心剪影，保留颜色提示和余弹数字。

Please share feedback in the comments, especially from Fika sessions. 欢迎在评论区反馈，尤其是 Fika 联机体验。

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

    ./build.ps1 -root 'D:\SPT' -compiler 'C:\path\to\Roslyn\bincore\csc.dll'

MIT © 2026 Echo. No game assemblies or third-party sounds are bundled. / MIT 许可。未附带游戏程序集或第三方音效。
