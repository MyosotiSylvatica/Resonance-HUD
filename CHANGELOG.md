## 1.0.3 · HUD numbers and performance / 状态栏数字与性能优化

**Fika compatibility testing passed. This build still needs more in-raid testing.** Please leave a comment if you see incorrect numbers or frame drops. Include your HUD preset, the action that triggered it and, if possible, a screenshot or before-and-after FPS.

- Health, energy, hydration and weight now use a dedicated set of digits to address reports of compass headings or ammo counts appearing on the bars.
- The icon cache now replaces one old entry at a time. The HUD also skips duplicate squad outline passes for the same camera and frame, and reuses frequently displayed text.

**Fika 联机兼容性测试已通过。本版仍需更多实战测试，欢迎在评论区反馈。** 如果遇到数字串位或掉帧，请注明 HUD 预设、触发操作，最好附上截图或更新前后的帧率。

- 生命、能量、水分和负重改用独立数字图集，针对状态栏误显示罗盘角度或弹药数的问题做了调整。
- 图标缓存满后逐个替换旧图标，跳过同一帧同一相机的重复队友轮廓绘制，并复用常用数字文本。

## 1.0.2 · Grenade HUD, mounted ammo and feedback preview / 手雷栏、固定武器余弹与反馈预览

- The grenade widget can be moved and resized independently. Holding a grenade keeps the last firearm readout visible.
- Mounted weapons use the emplacement ammo counter and skip personal reserve magazines and chamber bonuses.
- Corrected the F12 hit and kill preview origin and unified the kill position across preview tabs.
- Isolated weight and vital text from demo and other HUD labels. Intermittent incorrect readings still need in-game confirmation.

- 手雷栏可独立拖动、缩放。手持手雷时保留切换前的武器信息。
- 固定武器优先读取自身余弹，不显示个人备用弹匣和膛内加一。
- 调整 F12 命中和击杀预览的坐标，统一不同预览页的击杀位置。
- 隔离负重和各状态栏数字与预览、其他 HUD 文本，偶发串值仍需实机复核。

## 1.0.1 · Grenades, squad status and layout

- See the selected grenade and count above or below your weapon. Switching types slides the label and icon left. Throwing another of the same type moves only the icon. Adjust the scale in F12.
- Track health, energy, hydration and carried weight with four movable bars. Weight segments follow your character's limits.
- The weapon panel shows a chambered +1 separately. Spare magazines follow reload priority and slide together.
- The squad panel now shows direction, distance, health and supported effects below the injury display. Fixed the F12 bar preview.

## 1.0.1 · 手雷、队友状态与布局

- 手雷栏显示当前型号、剪影和同型号数量。切换型号时图文左移，投出同型号时仅剪影滑动。F12 可调上下位置和大小。
- 生命、能量、水分和负重可分别拖动。负重分段跟随角色阈值。
- 单独标记膛内实弹 +1，备用弹匣按换弹优先级整排移动。
- 队友栏下移，显示方向、距离、血量及支持的状态。修复 F12 梯形条预览溢出。

Fika compatibility is unverified. Please share feedback and bug reports in the comments.  
Fika 联机兼容性待验证。欢迎在评论区提出建议或反馈问题。
