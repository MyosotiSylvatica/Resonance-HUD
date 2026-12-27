![Resonance HUD](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.1/media/cover.jpg)

## Resonance HUD

A standalone client HUD for SPT 5.0.x. No server plugin or battle pass required.  
适用于 SPT 5.0.x 的独立客户端 HUD，无需服务端插件或通行证。

### Weapon and grenades · 武器与手雷

![Grenade animation demo](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.1/media/grenades.gif)

**Animation preview.** Switching types slides the silhouette and name left. Throwing one of the same type moves just the icon. The count updates in place. The grenade widget and the last firearm readout stay visible while holding a grenade. Drag or resize it independently in F12.

**动画演示。** 切换型号时剪影和名称向左滑动。投出同型号手雷时只移动剪影，数量原地更新。手持手雷时独立显示，保留切换前的武器信息，可在 F12 布局编辑器中单独拖动和缩放。

![Weapon HUD in game](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.1/media/weapon.png)

**In game.** Read the chambered +1 separately from magazine ammo. Check the fire mode, zeroing distance and up to three spare magazines. The strip slides together on reload.  
**实机截图。** 膛内实弹以 +1 单独标注。显示射击模式、归零距离和前三个备用弹匣的余弹，换弹时整排移动。

### Vitals and layout · 状态与布局

![Vitals and weight design preview](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.1/media/vitals.png)

**Layout preview.** Drag and resize health, energy, hydration and weight separately. Weight markers reflect your character's thresholds. Prefer icons? Try Classic.  
**布局示意。** 生命、能量、水分和负重可以独立拖动和缩放。负重分段按角色阈值变化，也可切换经典图标样式。

### Squad and hit feedback · 队友与命中反馈

![Squad layout with sample data](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.0.1/media/squad.png)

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
