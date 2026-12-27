# Resonance HUD

Standalone client HUD for SPT 5.0.x. No server plugin or battle pass required. Fika compatibility is unknown.

Close the game and merge the **BepInEx** folder from the release ZIP into your SPT game folder. If upgrading from a test build, replace the old DLL and keep only one copy. Open **F12 → Echo-ResonanceHUD → Open HUD settings**. Use EN / 中文 / RU at the top of the panel. Changes save automatically.

Try **Hits** in the main menu before a raid. The preview uses sample data. In raids, markers are intended for your own bullet hits on AI. The reticle follows the muzzle ray and does not predict spread or bullet drop. Disable duplicate features if you use another HUD. To uninstall, remove **BepInEx/plugins/ResonanceHUD/ResonanceHUD.dll**.

## 安装与使用

独立客户端 HUD，适用于 SPT 5.0.x，无需安装服务端插件或通行证。Fika 兼容性待验证。

关闭游戏，将发行包里的 **BepInEx** 文件夹合并到 SPT 游戏根目录。测试版用户替换旧 DLL，只保留一份。按 **F12 → Echo-ResonanceHUD → Open HUD settings**，在面板顶部选择中文，设置自动保存。

主菜单可在「命中」页用示例数据预览效果。战局内用于提示自己开枪命中 AI。准星沿枪口方向投射，不预测散布或弹道下坠。与其他 HUD 同用时可关闭重复功能。卸载时移除 **BepInEx/plugins/ResonanceHUD/ResonanceHUD.dll**。

## 1.0.0 · First public release

- Track health, energy and hydration with trend arrows. Choose a fixed or dynamic icon fill.
- See your equipped weapon, ammo type, animated zeroing distance and up to three compatible spare magazines with remaining rounds. A counter shows additional magazines.
- Preview eight hit and kill effects from the menu. Adjust marker and kill notification size and position separately, choose Classic or Alternative, and set sound volume.
- Choose from six muzzle reticles. The bottom compass includes optional squad markers. Use teammate outlines only with your host’s permission.
- The top-left squad list starts hidden. Teammate outlines use the current world-camera frame.
- Switch the F12 panel between English, Chinese and Russian. Feedback and Fika compatibility have not been tested in a co-op session.

Feedback is welcome in the comments. For bugs, please include your SPT version, other HUD mods and steps to reproduce.

## 1.0.0 · 首次公开发布

- 血量、能量和水分带变化箭头，图标可固定填满或跟随数值。
- 显示当前武器、弹种和归零距离，切换距离时有方向动画。最多展示三个兼容备用弹匣及余弹，更多弹匣以数量表示。
- 在菜单预览八种命中和击杀效果，独立调整命中标记与击杀提示的大小和位置，可切换两种样式并调节音量。
- 提供六种枪口准星、底部罗盘与可选队友标记。请在房主允许时使用队友轮廓。
- 左上角队友列表默认关闭，可在战术页开启。队友轮廓按当前主相机帧绘制。
- F12 面板支持英、中、俄三语。尚未实测 Fika 联机和联机命中反馈。

欢迎在评论区提出建议。反馈问题时请附上 SPT 版本、其他 HUD 模组和复现步骤。

## Build / 构建

Use PowerShell, the .NET SDK Roslyn compiler and a local SPT installation with generated BepInEx interop assemblies. Run from the repository folder. / 使用 PowerShell、.NET SDK 的 Roslyn 编译器和已生成 BepInEx 互操作程序集的本地 SPT 客户端，在仓库目录运行。

    ./build.ps1 -root 'D:\SPT' -compiler 'C:\path\to\Roslyn\bincore\csc.dll'

MIT © 2026 Echo. No game assemblies or third-party sounds are bundled. / MIT 许可。未附带游戏程序集或第三方音效。
