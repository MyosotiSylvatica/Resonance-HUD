## Resonance HUD 1.5.0.2 · SPT 5.0.x only / 仅限 SPT 5.0.x

### Special weapons / 特殊武器
- Melee weapons show the item silhouette and name. RSP-30 flares show the signal color or holiday variant and a single-use label. The SP-81 shows the chambered round separately from the total compatible spare rounds. Disposable launchers show ready or empty status. These layouts hide unrelated firearm controls.
- 近战仅保留剪影和名称。RSP-30 显示信号颜色或节日款标识及一次性提示。SP-81 单独显示膛内弹种与全部兼容散装备弹总数。一次性发射器显示待发或空置状态。特殊布局会隐藏无关的射击模式和归零信息。

### Health and stamina / 健康与耐力
- New installs keep native UI components. Choose replacements independently under F12 → Layout Editor → Display → Native game UI. Switching layout or color presets preserves your choices.
- 新装默认保留原生组件。在 F12 → 布局编辑 → 显示 → 游戏原生 UI 中逐项切换，横竖排和配色预设保留个人选择。
- The optional body display uses native artwork and colors for destroyed limbs. Damage flashes and treatment glow have separate switches. Losses below 1 HP per limb per sample no longer retrigger flashes during gradual damage such as M.U.L.E. use.
- 可选健康人形沿用原生损毁贴图和颜色。受伤闪红与治疗绿光可独立开关。单部位单次采样掉血不足 1 点时不再闪红，减少使用 M.U.L.E. 等持续扣血效果带来的反复闪烁。
- Thin and segmented stamina bars show a red × when sprinting is unavailable. Status icons wrap upwards and preserve their original padding. Adjust silhouette outlines and kill notification duration in the HUD settings.
- 细双线与复古分段耐力条在无法冲刺时显示红色 ×。状态图标向上换行并保留原图留白。可调整武器和手雷剪影描边、击杀提示时长。

Close the game, merge BepInEx into the game root and keep one ResonanceHUD.dll with Defaults beside it. Special weapon layouts still need in-game feedback.
退出游戏后合并 BepInEx，只保留一份 ResonanceHUD.dll 和同目录的 Defaults。特殊武器布局仍欢迎实机反馈。

## Resonance HUD 1.4.6 · Kill feedback / 击杀反馈

**SPT 5.0.x · Client only / 仅客户端**  
**F12 → Resonance HUD → Hit Feedback → Kill styles & mixing**  
**F12 → Resonance HUD → 命中反馈 → 击杀样式与混搭**

### 01 · Pick a style / 选择样式

![Default, Battlefield 6, Warzone and Apex](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.4.6/media/feedback-1.png)

Keep **Default** for the original confirmation. **Battlefield 6** adds double strokes, **Warzone** shows the name and role, and **Apex** pairs an elimination caption with cumulative damage.

保留**默认**样式，或选**战地 6** 的双线四角、**战区**的名字与类别、**Apex** 的淘汰文字与累计伤害。

### 02 · Mix or simplify / 混搭与精简

![Mix 01, Mix 02, Icon only and Damage only](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.4.6/media/feedback-2.png)

**Mix 01** shows single hits on the right. **Mix 02** adds up hits per target and uses a medal. **Icon only** drops the caption. **Damage only** keeps the total above the reticle.

**混搭 01** 在右侧显示单发伤害，**混搭 02** 按目标累计并搭配勋章。**极简 · 纯图标** 隐藏击杀文字，**仅伤害** 在准星上方显示累计值。

*Offline illustrations with sample values. Spacing is compressed for comparison. / 离线示意图使用模拟数值，为便于比较缩短了间距。*

### 03 · Fine-tune / 单独混搭

- Customize hit strokes, armor, kill strokes, badge, caption, damage mode, number placement and XP. Try Kill, Headshot or Triple in the preview.
- 可分别调整命中四角、护甲、击杀四角、图标、文字、伤害模式、数字位置和经验显示。点击「击杀」「爆头击杀」或「三连杀」试听并预览。
- Changing number placement can reset manual damage offsets. Save your layout first. Check that Hit marker is enabled for live feedback.
- 切换数字位置可能重置伤害栏的手动偏移，建议先另存布局。实战请确认「实战命中反馈」已开启。

### Installation / 安装

Close the game and merge **BepInEx** from **Echo-ResonanceHUD-1.4.6.zip** into the game folder. Keep one ResonanceHUD.dll with its Defaults folder. Offline checks passed. Live gameplay and Fika feedback welcome.

退出游戏，将安装包中的 **BepInEx** 合并到游戏根目录，保留一份 ResonanceHUD.dll 和随附的 Defaults。已通过离线检查，欢迎反馈实战及 Fika 联机表现。

[Source and checksums / 源码与校验](https://github.com/MyosotiSylvatica/Resonance-HUD/releases/tag/v1.4.6) · [SPT 4.1.6 users should keep the 1.4.4 SPT416 build / 4.1.6 请继续使用旧版专用包](https://github.com/MyosotiSylvatica/Resonance-HUD/releases/tag/v1.4.4)

## Resonance HUD 1.4.5 · Build your own layout / 自由布局

**SPT 5.0.x · Client only / 仅客户端**  
Playing on SPT 4.1.6? Keep the [1.4.4 SPT416 build](https://github.com/MyosotiSylvatica/Resonance-HUD/releases/tag/v1.4.4). 4.1.6 玩家请继续使用上个版本的 SPT416 专用包。

### Start with the layout / 先选布局

![Retro row with standard colors](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.4.5/media/retro-row.png)

*In game · Retro row with standard colors. 原版姿态与耐力条，搭配复古横排和标准配色。*

Open **F12 → Resonance HUD → Layout**. Pick a preset, try the retro row or column, then use **Save as** to name your own version. Adjust each status icon, switch between two lightning bolts and tune glow strength and radius. Retro readouts flash red on loss and brighten on recovery.

进入 **F12 → Resonance HUD → 布局编辑**。选复古横排或竖排，调整每个状态图标、闪电样式、配色与荧光强度，再用「另存为」保存命名预设。复古数值下降时短暂变红，恢复时亮起。姿态和双耐力条沿用游戏原版。

![Retro loss and recovery animation](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.4.5/media/retro-vitals.webp)

*Simulated loss and recovery / 数值变化动效模拟*

### Keep only what you need / 武器栏按需组合

- **Weapon → Edit parts** lets you move, resize, recolor and fade the silhouette, name, caliber and ammo line, fire mode, zeroing, round counter, reserves and divider individually. Move the group to keep their offsets. **Ammo only** also hides grenades and magnification.
- **武器 → 单独排版与配色** 可分别拖动、缩放和调整八个组件的颜色及不透明度。剪影、名称、口径与弹种、射击模式、归零、弹量、备弹和分隔线都能单独调整，也能整组移动。「仅弹量」会一并隐藏手雷与倍率。
- **Hold F8** in the layout editor to try the draft in play. Release to return. Save Layout commits group positions. Component adjustments save automatically.
- 编辑时**按住 F8** 临时回到游戏，松开返回。整组位置请点「保存布局」，组件微调自动保存。全屏工具窗可拖动，调整元素时会淡出。窗口与全屏预览修正了罗盘度数、恢复数值和负重上限的裁剪。

### Ultrawide / 超宽屏安全区

![16 by 9, 21 by 9 and 32 by 9 layout comparison](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.4.5/media/wide-compare.jpg)

*Offline comparison / 离线排版对比*

**Screen** offers automatic placement, screen edges, a centered 16:9 area and custom left and right margins. Moving or resizing switches to manual mode. The image compares layouts at three aspect ratios. Actual offsets depend on your settings.

「屏幕」可选自动识别、贴屏幕两侧、居中 16:9 或自定义左右内收。拖动或缩放后切换为手动模式。上图展示不同屏幕比例下的布局，实际边距以设置为准。

### Installation / 安装

Close the game. Extract **Echo-ResonanceHUD-1.4.5.zip** to the game root. Keep one ResonanceHUD.dll and its Defaults folder. Keep your own Sounds, Fonts and presets. Offline checks passed. F8 input handoff, physical ultrawide displays and Fika sessions still need player feedback.

退出游戏，将 **Echo-ResonanceHUD-1.4.5.zip** 中的 BepInEx 合并到游戏根目录。只保留一份 ResonanceHUD.dll 和随附的 Defaults，保留自定义声音、字体与预设。已通过离线检查，欢迎反馈 F8 操作、超宽屏实机及 Fika 联机体验。


### Preview · Suit Assistant / 防护服助手预告

![Suit Assistant subtitle concept](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/v1.4.5/media/suit-preview.png)

*Work in progress · Optional add-on / 开发中的可选扩展，字幕效果示意*

Resonance HUD now includes an extension interface for an upcoming optional Suit Assistant. The add-on will be released separately. We’re testing spoken alerts for bleeding, critical health and recovery, with optional subtitles that follow your HUD layout. This HUD update includes the interface only. Which alerts would you want to hear, and which would you prefer as text only?

本次 Resonance HUD 更新已预留扩展接口。我们正在测试独立发布的可选「防护服助手」，计划通过语音提醒失血、生命危急和止血等状态，并可搭配跟随 HUD 布局的字幕。本次 HUD 更新仅包含接口。你最希望听到哪些提醒？哪些只显示文字就够了？


## Resonance HUD 1.4.4

**Choose one ZIP for your SPT version. Install only one copy of ResonanceHUD.dll.**  
**请按 SPT 版本二选一，只保留一份 ResonanceHUD.dll。**

- **SPT 5.0.x** — Echo-ResonanceHUD-1.4.4.zip
- **SPT 4.1.6 · experimental / 实验版** — Echo-ResonanceHUD-1.4.4-SPT416.zip

### English

- **Double barrels.** On the full-length and sawed-off MP-43, both shells now sit beside reserve ammo. L and R sit directly underneath. A fired shell turns into a red outline with a matching red letter. An empty chamber is gray.
- **Mixed loads.** Two different rounds display in left-to-right order. After either side fires, the remaining round keeps its ammo name. The reserve row no longer repeats the shell icon.
- **SPT 4.1.6 preview.** A separate Mono build targets client 0.16.9.5.40743. It uses the older reload events, managed audio buffers and scope API. Spare magazine ordering may differ. Offline tests only. In-game behavior and Fika on 4.1.6 are unverified.
- **Install.** Close the game and extract the matching BepInEx folder to the client root. Keep Defaults beside the DLL. Preserve your own Sounds and Fonts.

### 简体中文

- **双管排版**　长管和锯短版 MP-43 的两枚弹壳移到备弹名称旁，L、R 分别居中放在弹壳下方。击发后对应弹壳变为红色空心，字母同步变红，退壳后空膛显示灰色。
- **混装识别**　左右膛弹种不同时按左右顺序显示。任一侧先击发，仍会显示另一侧的弹种。备弹栏去掉重复弹壳图标。
- **SPT 4.1.6 实验版**　独立 Mono 构建，目标客户端 0.16.9.5.40743。适配旧版换弹事件、音频缓冲和瞄具接口。备弹匣排序可能不同。仅通过离线验证，旧版实机和 Fika 联机尚未验证。
- **安装**　退出游戏，选择对应版本，将 BepInEx 解压至客户端根目录。保留 DLL 旁的 Defaults 文件夹和自定义 Sounds、Fonts。

## Resonance HUD 1.4.3

SPT Core dependency · 核心依赖范围 `~5.0.0` (5.0.x)

### English

- **Optional hit details.** In F12 → Hit Feedback, enable damage numbers, per-target accumulation or target health. All three start off. Single hits crossfade. Totals roll upward and separate health damage from armor damage. Ammo silhouettes match the inventory.
- **Hit counting.** Repeated callbacks for the same round on the same target no longer add hits. Mixed ammunition is grouped by type. The seven-part silhouette uses available target health data and marks destroyed limbs.
- **Layout.** Move, scale and style ammo, health damage and armor damage independently. Presets retain fonts and opacity. Adjust colors in Appearance. The target silhouette stays together. The Panels list now scrolls.
- **Combat fixes.** Improved nonlethal hit detection on Fika clients, headshot matching and teammate marker stability while walking with magnified optics.
- **Visibility and performance.** The HUD stays hidden in the hideout unless range testing is enabled in Panels. It fades in and out at the range. Disabled panels skip drawing and shared hooks run only when needed.
- **Install.** Close the game and extract BepInEx from Echo-ResonanceHUD-1.4.3.zip to the client root. Keep Defaults beside the DLL. Fika is optional.

### 简体中文

- **命中详情**　F12 → 命中反馈可开启伤害数字、按目标累计和敌方血量，三项默认关闭。单发快速淡入淡出，累计数字向上滚动，生命伤害与甲伤分开显示。弹药沿用背包剪影。
- **命中计数**　同一发命中同一目标时，重复回调只计一次，混装弹按弹种分别计数。左侧小人按可读取的敌方实际血量显示七个部位，损毁部位标黑。
- **布局编辑**　弹药、生命伤害和甲伤可分别移动、缩放、调整字体与透明度，并保存到预设。配色在外观中调整。左侧小人保持整体。显示面板支持滚轮下翻。
- **战斗反馈**　改进 Fika 客机非致命命中识别、爆头击杀判定，减轻走动时倍率镜内队友角标的抖动。
- **显隐与性能**　藏身处默认隐藏 HUD。可在显示面板开启靶场测试，进出靶场时自动渐显渐隐。关闭的面板跳过绘制，共用监听按需运行。
- **安装**　退出游戏，将 Echo-ResonanceHUD-1.4.3.zip 内的 BepInEx 解压到客户端根目录。保留 DLL 旁的 Defaults 文件夹。无需安装 Fika。

## Resonance HUD 1.4.2

### English

- **Hit and kill sounds.** Fixed a case where F12 previews worked but combat sounds went silent after loading a raid. WAV files are decoded directly. The HUD warms clips one at a time on raid entry and restores unreadable samples from memory before playback. Changing fonts no longer reloads sounds.
- **Squad markers while aiming.** Magnified scopes use the optic camera inside the lens and the main camera outside. Markers fade near the rim. Small lens movements are smoothed and switching magnification resets the filter.
- **Weapon HUD visibility.** In F12 → Panels, fade the weapon, grenade and magnification displays when stowing a weapon (on by default), or hide them after 5 seconds of inactivity (off by default). Firing, reloading, switching weapons, aiming or changing zoom brings them back in about 90 ms. Vitals and the compass stay visible.
- **Ammo.** Mounted weapons, revolvers, single and double barrels, and underbarrel launchers now use the same downward count animation. Loose reserves follow individual inserts. Finishing or interrupting a reload reconciles the display with accessible ammo in pockets and the rig. This changes only the HUD.
- **Fonts.** Select a text element in the layout editor to search, preview and reset its font in either layout mode. Font choices save automatically.
- **Install.** Close the game and extract BepInEx into the client folder. Keep Defaults beside ResonanceHUD.dll. Custom audio and fonts go in Sounds and Fonts. Fika is optional.

### 中文

- **命中与击杀音效**　修复 F12 试听正常、进战局后无声的问题。直接解码 WAV，进局后分帧预加载，播放前发现采样失效会从内存恢复。调整字体不再触发音效重载。
- **开镜队友角标**　倍率镜内外分别使用瞄具相机和主相机定位。角标靠近镜框时渐隐，轻微晃动会平滑处理，切换倍率时重新校准。
- **武器栏显隐**　F12 → 显示面板新增两个独立开关。收枪渐隐默认开启，空闲 5 秒隐藏默认关闭。开火、换弹、切枪、开镜或切换倍率后，武器、手雷和倍率栏约 90 毫秒恢复。生命状态与罗盘保持可见。
- **弹药显示**　固定武器、转轮、单管和双管武器、下挂榴弹统一使用数字下滚动画。逐发装填时同步扣减显示的备弹，完成或中断后重新核对口袋和胸挂。仅影响 HUD。
- **区块字体**　在布局编辑器选中文字区块，即可搜索、预览和恢复默认字体。窗口和全屏布局均可使用，字体选择自动保存。
- **安装**　关闭游戏，将 BepInEx 解压至客户端根目录。保留 DLL 旁的 Defaults 文件夹。自定义音效和字体分别放在 Sounds 和 Fonts 中。无需安装 Fika。

## 1.3.3 · HUD editor, combat feedback and reproducible builds
Changes since the public 1.1.5 release. Intermediate test builds are grouped here.

### Source review and verification
- Split the HUD into named sections for player state, inventory, ammunition, compass, combat feedback and rendering. Separated settings pages and expanded abbreviated names and control flow for review.
- Centralized 23 ModulePatch classes and kept optional Fika integration separate from solo play. Included readable C# sources, seven image resources, offline tests and build instructions.
- Pinned compiler and SPT IL2CPP analyzer versions. The build checks tool hashes, fixes input order and records SHA-256 manifests for references, inputs and the DLL. Rebuilding from the source ZIP reproduced the packaged DLL exactly. This is a local verification result, not a Forge approval.

### Layout and customization
- Open F12 → Echo-ResonanceHUD → Open HUD settings. The redesigned editor supports a window preview and full-screen editing over the live game. Save layout presets, reset one element or the whole layout, and use guides, center snapping, group selection and fine adjustment.
- Choose fonts per HUD section from installed fonts or local TTF/OTF files. Add custom OGG/WAV feedback sounds. Fonts, Sounds and Layouts are beside the plugin DLL. Back up those folders before replacing an installation.
- The main HUD uses Overlay. Camera-dependent indicators are projected at repaint. The squad display uses overhead indicators while aiming.

### Compass and combat
- Choose segmented, curved, amber or minimal styles. The compass stays expanded with optional edge fading. Flip it for a top layout. Red heading numbers indicate incoming fire.
- The hip-fire reticle follows the muzzle continuously, smooths recoil recovery and fades during sprint. It no longer switches to a different ray on each shot. Attached hit and armor markers follow the same anchor. No changes to ballistics or recoil.
- Kill banners read the recorded victim side and game role translations. USEC and BEAR display as PMC. Special Scav roles retain game labels. Adjusted feedback audio fallback and clip recovery across raids.

## 1.3.3 · 布局编辑、战斗反馈与源码规范化
以下内容合并了公开版 1.1.5 以来的测试版改动。

### 源码与构建验证
- 按玩家状态、物品栏、弹药、罗盘、战斗反馈及渲染拆分代码。设置页按功能独立，展开缩写和紧凑的控制流程，方便逐项审阅。
- 集中管理 23 个 ModulePatch 补丁，保留单人模式与可选 Fika 支持。提供可读的 C# 源码、7 份图像资源、离线测试和构建说明。
- 固定编译器及 SPT IL2CPP 分析器版本，构建时核对工具哈希并固定输入顺序。分别记录引用、输入文件和 DLL 的 SHA-256。从源码包独立重建后，DLL 与安装包内文件一致。此项为本地验证，尚不代表 Forge 官方审核结果。

### 编辑器与个性化
- 按 F12 进入 Echo-ResonanceHUD 设置，可在窗口预览或当前游戏全屏画面中编辑。支持布局预设、重置所选、重置全部布局、参考线、中线吸附、多选和方向键微调。
- 各区块可选系统字体或自定义 TTF、OTF 字体，反馈音效支持 OGG、WAV。Fonts、Sounds、Layouts 位于插件 DLL 同级目录，升级前建议备份。
- 主体 HUD 使用 Overlay。依赖相机的指示器在重绘阶段投影，开镜时队友轮廓切换为头顶标记。

### 罗盘与战斗
- 罗盘提供分段、弧形、琥珀、极简四种样式，保持展开，可选两端渐隐、上下翻转。受击时对应航向数字变红。
- 腰射准星持续跟随枪口，取消开火当帧切换射线，后坐期间平滑回落，奔跑时渐隐。命中与护甲提示同步跟随，不改变枪械后坐力和弹道。
- 击杀横幅读取结算记录和游戏角色翻译。USEC、BEAR 统一显示 PMC，特殊 Scav 沿用游戏类别。调整跨局音效缓存恢复与异常音频回退。

## 1.1.5 · Spare magazine icon fix

- Fixed dark vertical seams in the faded magazine next to the white +N count. The fourth magazine still fades out in place, now with a continuous gradient across its outline and fill.
- The first three magazines, spare counts and the cyan +1 chamber indicator are unchanged.

## 1.1.5 · 备用弹匣残影修复

- 修复白色 +N 旁的弹匣残影出现黑色竖纹的问题。保留第四个弹匣的半幅剪影和原有间距，描边与填充一起平滑淡出。
- 前三个弹匣的显示、备用弹匣计数和青色膛内弹 +1 提示保持不变。

Offline checks passed. In-game verification is pending. / 离线测试通过，尚未实机验证。

## 1.1.4 · Compass and layout editor

- Incoming bullet hits turn nearby heading numbers red for up to 1.45 seconds. Hits outside the visible range highlight the nearest edge. The damage arc is gone. Tick marks and squad indicators retain their normal colors.
- Flip the compass vertically in the layout editor for a top-of-screen layout. Text stays upright. Position remains under your control.
- Center snap works on both axes for individual elements and group bounds. Drag within 10 screen pixels to snap, then move beyond 18 to release. Hold Alt to bypass or use arrow keys to nudge. Save layout to retain both settings.

## 1.1.4 · 罗盘与布局编辑

- 子弹命中自身时，来弹方向附近的航向数字变红并淡出，最长持续 1.45 秒。超出可见范围时提示对应一侧的边缘。移除受击红弧，刻度和队友标记保持原色。
- 新增罗盘上下翻转，适合将罗盘拖到屏幕上方。数字保持正向，翻转不会改变面板位置。
- 全部可拖动元素支持水平和垂直中线吸附。多选时按整体外框居中，保留相对间距。默认开启，靠近 10 像素吸附，拖出 18 像素松开。按住 Alt 暂停吸附，方向键可微调。点击保存布局可保留两项设置。
## 1.1.3 · First-kill performance and mounted weapons

- **First kill** — The HUD prepares the skull, banner background, font and common characters across several frames. With sound enabled, it also prepares the kill sound after checking for custom OGG files. Nothing is played or displayed during warm-up. Removed debug logging for the first four hit markers in each raid.
- **Mounted weapons** — The firing-mode label now uses the available space to the left while keeping its right edge aligned. This prevents longer localized labels from being clipped.
- **Chamber indicator** — On the AGS, NSV and PKTM, the HUD shows +1 only after confirming a live round in a separate chamber and matching the displayed count to the belt count. A short hold reduces flicker during feeding. If the counts disagree, the HUD leaves +1 off to avoid double counting. The ammo name prioritizes the chambered round.

**Testing** — Offline checks passed. Please let us know if the first kill still causes a hitch or if sounds disappear after extraction. Include your map, weapon, SPT version and whether you use Fika or custom OGG files. The frame-time improvement and cross-raid audio behavior still need in-game verification.

## 1.1.3 · 首杀性能与固定武器

- **首杀预热** — 分帧准备骷髅图标、击杀横幅底纹、字体和常用字形。开启音效后，先检查自定义 OGG 文件，再提前准备击杀音效。预热期间不会播放声音或弹出击杀提示。移除每局前四次命中的调试日志。
- **固定武器排版** — 射击模式文字保持右对齐，向左利用剩余空间，修复「固定武器」等较长文字被裁切的问题。
- **膛内弹提示** — AGS、NSV 和 PKTM 在确认独立膛位有实弹、且显示余弹与弹带计数一致时显示 +1。短暂供弹时保留提示，减少闪烁。计数不一致时隐藏 +1，避免重复计算。弹种名称优先显示膛内弹。

**测试说明** — 离线检查已通过，首杀帧时间和跨局音效仍需实机验证。如果首杀仍卡顿或撤离后音效消失，请反馈地图、武器、SPT 版本，以及是否使用 Fika 或自定义 OGG。

## 1.1.2 · Panel visibility and chamber indicator

- Open **F12 → Echo-ResonanceHUD → Open HUD settings → Panels**. Toggle health, energy, hydration and weight separately. Weapon, grenade, compass, squad and combat display switches are together here too.
- Hidden rows close up in the default layout. The editor still shows every panel and preserves custom positions and scale.
- The +1 indicator stays steady through brief self-loading cycles. Manual actions still require a confirmed chambered round.

Offline checks passed without Fika. In-game testing is welcome. We are still investigating some hit and kill sounds going silent after extraction.

## 1.1.2 · 面板显隐与膛内弹提示

- 在 **F12 → Echo-ResonanceHUD → 打开 HUD 设置 → 面板** 中独立开关生命、能量、水分和负重。武器、手雷、罗盘、队友和战斗提示也可在这里统一调整。
- 隐藏状态条后默认布局自动收紧。编辑时仍显示所有面板，并保留自定义位置和缩放。
- 减少自动供弹时 +1 随余弹数字闪烁的问题。手动拉栓仍需确认上膛后才显示。

已通过无 Fika 离线检查，欢迎实机反馈。撤离后部分命中和击杀音效失效的问题仍在排查。

# Resonance HUD · Changelog / 更新记录

## 1.1.1 · Tactical compass and squad feedback

- **Compass** — Turns and combat expand the scale. A red arc shows the approximate direction of incoming bullet hits in 15° steps. Nearby bearings merge into a diamond with up to three chevrons. Distances stay on the squad panel.
- **Squad** — Orange flashes indicate firing. A red pulse signals damage, a hollow red marker means health below 40%, and a gray cross briefly marks a confirmed death. After Fika confirms extraction, the card folds into a line and fades. Other players keep their numbers.
- **Visibility and performance** — Aiming replaces outlines with overhead triangles. Hip fire switches to triangles beyond 100 m and restores outlines within 95 m. The HUD shares position samples and staggers health checks and mesh refreshes.

**Testing** — Offline checks passed. Live Fika behavior, scope alignment and frame times still need testing. Please include your SPT and Fika versions, host or client role, map and squad size when reporting issues.

## 1.1.1 · 战术罗盘与小队反馈

- **罗盘** — 转向或交战时展开，平静后收起。子弹命中时红弧按 15° 分档提示大致来向。相近方位的队友合并为菱形，每多一人增加一档箭头，最多三档。距离保留在队友栏。
- **小队** — 橙闪表示开火，红色脉冲表示受伤，红色空心表示生命低于 40%，灰叉短暂标记确认阵亡的队友。Fika 确认撤离后，队友卡片缩成亮线并淡出，其他队友保留原编号。
- **视野与性能** — 开镜时用头顶倒三角替代轮廓。腰射时超过 100 米切换角标，回到 95 米内恢复轮廓。共享位置读数，错开血量采样和轮廓模型刷新。

**测试情况** — 已通过离线检查，Fika 实战、倍镜定位和帧时间仍需验证。欢迎反馈，请附 SPT 和 Fika 版本、主客机、地图及队伍人数。

[Offline previews · 动画示意](README.md)

<details>
<summary>1.1.0 · Magazine and squad layout fixes / 弹匣与队友栏</summary>

### 1.1.0 · Magazine and squad layout fixes

- **Quick reloads** — Only compatible magazines directly in the tactical rig or pockets appear on the HUD. Backpack magazines no longer inflate the count. Loose ammo counts and totals follow the same rule. Reload priority applies only to accessible stacks.
- **Spare magazines** — Fixed clipped magazine icons, fill bars and round counts on weapons such as the TRG M10. When both spare magazines and loose ammunition are available, the magazines use a compact row above the loose rounds. With no loose rounds, magazines keep the full-height layout.
- **Squad panel** — The health readout and status badges now sit flush against the health bar. The bar also reaches the end marker without a gap.
- Existing HUD settings are preserved. Please include the weapon, reserve loadout, resolution and HUD scale when reporting layout issues.

### 1.1.0 · 弹匣与队友栏排版修复

- **快速换弹** — 只显示胸挂和口袋内直接存放的兼容弹匣，背包里的弹匣不再计入。散装弹药的弹种、数量和总数也只统计胸挂和口袋内可直接装填的兼容弹药。
- **备用弹匣** — 修复 TRG M10 等武器的弹匣图标、余量条和数字被裁切的问题。同时携带备用弹匣与散装备弹时，弹匣在上排紧凑显示，散装备弹信息单独放在下排。没有散装备弹时，弹匣恢复正常高度。
- **队友栏** — 血量数字底板和状态标记贴紧血条，消除血条与末端标记之间的空隙。
- 保留原有 HUD 设置。如仍有排版问题，欢迎附上武器、备弹组合、分辨率和 HUD 缩放比例。


</details>

<details>
<summary>1.0.9 · Chamber timing and launchers / 上膛与榴弹</summary>

### Resonance HUD 1.0.9

### Reloading and chamber status
- The Mosin, SKS and shotguns now show individual rounds or magazines according to the feed system and reload action. Slots fill one at a time and retain the loaded count if you interrupt a reload.
- The +1 appears only above the round counter. The blue chamber icon stands on its own. The next round stays in the magazine display until chambering is confirmed. Chamber tracking now checks shot, ejection and feed events against the live round to address premature bolt-action indicators and missing shotgun indicators.
- Rifle rounds have a tapered neck and pointed tip. Shotgun shells have a distinct base and rim. The chamber flashes red on firing, then fades outward to both sides.

### Launchers and revolvers
- The GL40 and M32A1 show separate labels for the current round and the preferred reload type. This makes mixed loads easier to read.
- The reserve display follows the first entry in the game’s reload list. If the list is empty, it falls back to the most plentiful compatible loose round.
- M433 ×4 | +9 means four M433 rounds out of nine compatible loose rounds in total. The total includes those four and may include backpack rounds that are unavailable for a quick reload.
- The GL40 silhouette expands on firing and leaves a hollow outline with a red slash. Revolvers and revolving launchers show a ripple around the fired chamber as the cylinder turns.

### Other changes
- Added a thin black outline to the equipped weapon silhouette for better contrast on bright backgrounds, with a slightly stronger edge on compact weapons.
- Split 10–20 cartridge slots across two rows with equal divider gaps. Enlarged revolver and revolving shotgun cylinders below the rail, with inventory ammo icons on the right. Linked chambers now rotate with the active ring.
- Tightened spacing between the ammo type, stack count and total using measured text widths.
- The weapon HUD shows zeroing distance for iron sights when the game exposes it.
- At full health, the usual up or down indicator remains visible when the game reports a nonzero health rate.

The GIFs are UI mockups. Firing effects are shown in slow motion. If you spot an issue, please share your weapon, magazine, ammo type and reload sequence.

### Resonance HUD 1.0.9 更新日志

### 逐发装填与膛内状态
- 莫辛、SKS 和霰弹枪等武器按实际供弹方式显示弹列或弹匣。逐发装填时，弹位随装填进度逐个亮起，中断后保留已经装入的数量。
- +1 仅显示在余弹数字右上角，独立膛位只用蓝色图标表示。逐发装填时，待送弹的那一发保留在弹仓栏，确认上膛后才扣除。击发后检查退壳、送弹与膛内实弹，修正未拉栓时重复显示和霰弹枪补弹时漏显的问题。
- 步枪弹改用尖头收颈剪影，霰弹改用分段弹壳。击发时膛内弹短暂闪红，向左右扩散后淡出。

### 榴弹与转轮
- GL40 和 M32A1 分别标出「当前」和「换弹」弹种，混装时可直接查看型号。
- 备弹栏优先显示游戏换弹列表中的第一种弹药。没有可用列表时，优先显示数量最多的兼容散装弹药。
- 例如 M433 ×4 | +9 表示有 4 发 M433，共有 9 发兼容备弹。总数已包含这 4 发，也可能包含背包内无法直接按 R 装填的弹药。
- GL40 击发时榴弹剪影向外扩散，空心轮廓上出现红色斜杠。左轮和六管榴弹的扩散环从击发仓位向外展开，弹巢随当前仓位转动。

### 其他调整
- 当前武器剪影增加细黑色描边，小型武器的边缘略加粗，改善亮背景下的辨识度。
- 弹仓 10～20 发自动分两排，竖线两侧等距。左轮和转轮霰弹枪的弹巢移至下方，放大弹位，右侧显示库存备弹图标。转轮增加连线，外圈跟随当前弹位。
- 备弹栏按文字宽度紧凑排列，缩短弹种名称、数量和总数之间的间距。
- 支持读取归零距离的机械瞄具也可在武器栏显示距离。
- 满血时，若游戏仍提供非零生命变化速率，沿用生命条旁的上升或下降角标。

动图为界面示意，击发反馈部分经过慢放。欢迎反馈具体武器、弹匣和弹种组合，以及出现问题时的装填步骤。


</details>

<details>
<summary>1.0.8 · Tube magazines, break actions and revolvers / 逐发装填与转轮</summary>

### 1.0.8 · Tube magazines, break actions and revolvers

- **Tube and fixed magazines** show filled and empty slots as you reload. On the MP-153, 05 / 8 +1 means five shells in the tube and one in the chamber. Capacities above 20 use a proportional bar.
- **MP-18 and MP-43** use individual chamber indicators. On the MP-43, L and R show each barrel's load separately, including mixed loads.
- **Five- and six-shot cylinders** follow the active chamber on the MTs-255-12, RSh-12, Rhino and M32A1. White means live, gray means empty and red means a spent case when reported by the game. The mint ring marks the active chamber.
- **Reserve ammo** shows up to two loose ammo types in selector order when available. +N counts additional types, not rounds. Weapons that support both reload methods keep spare magazines visible. Single-use signal devices without chambers show SINGLE USE.
- Please report unexpected chamber order, ammo selection or Fika behavior with the weapon, magazine and ammo types.

### 1.0.8 · 逐发装填、折开式武器与转轮

- **管式与固定弹仓**随装填逐格更新。以 MP-153 为例，05 / 8 +1 表示弹仓内有 5 发，膛内另有 1 发。容量超过 20 发时改用比例条。
- **MP-18 和 MP-43** 独立显示弹膛状态。双管的 L、R 分别显示两侧弹种，混装时也能区分。
- **五发与六发转轮**跟随当前仓位转动，适用于 MTs-255-12、RSh-12、Rhino 和 M32A1。白色表示实弹，灰色表示空位，游戏返回已击发弹壳时显示红色。薄荷绿圆环标记当前仓位。
- **备用散装弹药**优先按游戏选择器顺序显示前两种，+N 表示其他弹种数。兼容两种装填方式的武器保留备用弹匣显示。无独立弹膛的一次性信号弹显示 SINGLE USE。
- 欢迎反馈仓位顺序、换弹优先级及 Fika 联机表现，请附上武器、弹匣和弹种。

### Animation mockup · 动画示意

![MP-153, MP-18, MP-43 and MTs-255-12](https://raw.githubusercontent.com/MyosotiSylvatica/Resonance-HUD/3e3735ae969fc513c5c34088ffdecf28536bfceb/media/Resonance-HUD-108.gif)


</details>

<details>
<summary>1.0.7 · HUD layout editor and standalone launchers / 布局编辑器与独立榴弹发射器</summary>

### 1.0.7 · HUD layout editor and standalone launchers / 布局编辑器与独立榴弹发射器

- Move and resize 14 HUD elements in F12, including the compass, squad list, zoom, reticle, hit marker, kill banner and armor indicators. The weapon panel stays together. Shift-click to move several elements, scroll to resize and use the arrow keys to fine-tune. Select overlapping elements from the menu.
- Set up the squad panel solo with sample teammates and matching compass markers. Fixed clipped arrows, reticles, kill previews and magnification labels in the editor.
- FN40GL and M32A1 now have dedicated ammo displays. The six-chamber cylinder follows the game's chamber index. White means loaded, red means spent and gray means empty. Reloading changes the affected chamber immediately. The first two reserve types follow the game's ammo selector order. +N counts additional types.
- Updated SPT patch integration, idle GUI handling and cleanup between raids. More testing is welcome, especially with Fika and mixed 40 mm loads. Please include your SPT version and reproduction steps.

- F12 布局编辑器支持单独移动和缩放 14 个元素，包括罗盘、队友栏、倍率、准星、命中、击杀及护甲提示。武器栏保持整体。Shift + 单击多选后可一起拖动，滚轮缩放，方向键微调，重叠时可从列表选取。
- 单人也能通过模拟队友及对应罗盘标记调整布局。修复编辑器中箭头、准星、击杀提示和倍率显示不全的问题。
- FN40GL 和 M32A1 新增专属弹药显示。六仓转轮跟随游戏仓位旋转，白色为实弹，红色为已击发，灰色为空仓。装卸直接更新对应仓位。备用弹药按游戏选择器顺序显示前两种，+N 表示其他弹种数。
- 更新 SPT 补丁接入方式、空闲界面处理及跨局缓存清理。欢迎反馈，尤其是 Fika 联机及 40 毫米混装弹药的表现，请附 SPT 版本和复现步骤。


</details>

<details>
<summary>1.0.6 · Magazine display and silhouette fix / 弹匣显示与剪影修复</summary>

### 1.0.6 · Magazine display and silhouette fix / 弹匣显示与剪影修复

- Restored weapon, grenade and magazine silhouettes on clients missing the previous graphics call. Icon processing keeps the cache and uses deferred readback if asynchronous readback is unavailable.
- Spare magazine icons and counts now follow the ammo counter thresholds. Default colors are white above 33%, yellow at 33% or below and red when empty.
- F12 → HUD settings → Tactical → Hollow magazines is on by default. Turn it off for solid silhouettes while keeping ammo colors and counts.

- 修复部分客户端武器、手雷和弹匣剪影退回原生彩图的问题。保留图标缓存，异步回读不可用时改为延后一帧读取。
- 备用弹匣图标和数字与主余弹指示器使用相同阈值。默认超过 33% 为白色，剩余 33% 及以下为黄色，打空为红色。
- F12 → HUD 设置 → 战术 → 空心弹匣，默认开启并按余弹比例填充。关闭后显示实心剪影，保留颜色提示和余弹数字。

Please share feedback in the comments, especially from Fika sessions. 欢迎在评论区反馈，尤其是 Fika 联机体验。


</details>

<details>
<summary>1.0.5 · Weapon malfunctions, ammo and hit feedback / 枪械故障、余弹与命中反馈</summary>

### 1.0.5 · Weapon malfunctions, ammo and hit feedback / 枪械故障、余弹与命中反馈

- A red JAM replaces the fire mode when the held firearm reports a malfunction. The label hops and sends out two hollow outlines. Release and press the trigger again to replay the warning. Clearing the fault restores the fire mode. JAM covers all reported malfunction types.
- Spare magazines fill from the bottom according to remaining rounds and turn red as they run low. Empty magazines and empty underbarrel launchers show a red outline. Counts and reload animations remain visible.
- Both hit marker styles support reduced clutter, opacity, center gap, stroke length and thickness, duration, outline controls, animation direction, category settings and presets. Hip fire and ADS share the same settings.
- Adjusted hit audio to avoid dropping rapid hits across consecutive updates. Duplicate callbacks within one update can still share a sound.
- Removed repeated scene-wide HUD searches. Icon masks now use asynchronous GPU readback and caching, with native icons as a fallback.
- This build still needs in-raid and Fika testing. Please share suggestions in the comments. For issues, include your weapon, SPT version and steps to reproduce.

- 手持枪械出现故障时，射击模式位置显示红色 JAM。文字轻跳并向外扩散两层空心轮廓。松开再扣扳机会重播，排除故障后恢复射击模式。各类枪械故障统一显示 JAM。
- 备用弹匣按剩余比例从下往上填充，余弹越少越红。空弹匣和打空的下挂榴弹显示红色空心轮廓，保留数字与换弹动画。
- 两种命中样式均支持减少遮挡、不透明度、中心间距、线条长短与粗细、持续时间、描边、动画方向、分类设置和预设。腰射和开镜共用一套设置。
- 调整连续命中的音效触发逻辑，减少相邻更新之间的漏播。同一次更新内的重复事件仍可能合并播放。
- 移除重复的全场景 HUD 查找，图标改用异步回读和缓存，不支持时回退到原生图标。
- 本版仍需实战和 Fika 联机验证，欢迎在评论区留下建议。反馈问题时请附上武器、SPT 版本和复现步骤。


</details>

<details>
<summary>1.0.4 · Optics and weapon HUD / 倍率与武器栏</summary>

### 1.0.4 · Optics and weapon HUD / 倍率与武器栏

- Scope magnification now sits above zeroing. Continuous zoom updates in tenths, while stepped changes roll up or down. A 1–6× optic now reads 1.0× to 6.0× instead of showing field-of-view angles.
- Align grenades left or right in F12, or move them independently. Underbarrel launchers show a grenade icon and loaded count. Ammo rolls down on firing, and EMPTY appears in red when both magazine and chamber are empty.
- Customize HUD colors in F12 or restore the defaults. Overweight warnings show one to three arrows. Squad markers on the compass have smoother edges.
- Extra ammo checks run only during firing bursts. Fika testing passed on 1.0.3. Please help test 1.0.4 in raids, especially with Fika or modded optics. Suggestions are welcome in the comments. For zoom issues, include the optic name and expected and displayed values.

- 倍率移到归零距离上方。无级变倍按 0.1× 更新，切换固定档位时数字上下滚动。修正将视场角当作倍率显示的问题，1–6 倍镜现在显示 1.0× 至 6.0×。
- 手雷栏可在 F12 选择左对齐、右对齐或单独拖动。切换下挂榴弹时显示榴弹图标和装填数量。开火时余弹数字向下滚动，弹匣和枪膛都空时显示红色 EMPTY。
- F12 支持分项配色和恢复默认。超重提醒按档位显示一至三个向下箭头，罗盘队友标记边缘更平滑。
- 仅在连续开火期间额外检查余弹。1.0.3 已通过 Fika 测试，1.0.4 仍需更多实战验证，尤其是联机和模组瞄具。欢迎在评论区留下建议。遇到倍率异常时，请附上瞄具名称、实际档位和 HUD 读数。


</details>

<details>
<summary>1.0.3 · HUD numbers and performance / 状态栏数字与性能优化</summary>

### 1.0.3 · HUD numbers and performance / 状态栏数字与性能优化

**Fika compatibility testing passed. This build still needs more in-raid testing.** Please leave a comment if you see incorrect numbers or frame drops. Include your HUD preset, the action that triggered it and, if possible, a screenshot or before-and-after FPS.

- Health, energy, hydration and weight now use a dedicated set of digits to address reports of compass headings or ammo counts appearing on the bars.
- The icon cache now replaces one old entry at a time. The HUD also skips duplicate squad outline passes for the same camera and frame, and reuses frequently displayed text.

**Fika 联机兼容性测试已通过。本版仍需更多实战测试，欢迎在评论区反馈。** 如果遇到数字串位或掉帧，请注明 HUD 预设、触发操作，最好附上截图或更新前后的帧率。

- 生命、能量、水分和负重改用独立数字图集，针对状态栏误显示罗盘角度或弹药数的问题做了调整。
- 图标缓存满后逐个替换旧图标，跳过同一帧同一相机的重复队友轮廓绘制，并复用常用数字文本。


</details>

<details>
<summary>1.0.2 · Grenade HUD, mounted ammo and feedback preview / 手雷栏、固定武器余弹与反馈预览</summary>

### 1.0.2 · Grenade HUD, mounted ammo and feedback preview / 手雷栏、固定武器余弹与反馈预览

- The grenade widget can be moved and resized independently. Holding a grenade keeps the last firearm readout visible.
- Mounted weapons use the emplacement ammo counter and skip personal reserve magazines and chamber bonuses.
- Corrected the F12 hit and kill preview origin and unified the kill position across preview tabs.
- Isolated weight and vital text from demo and other HUD labels. Intermittent incorrect readings still need in-game confirmation.

- 手雷栏可独立拖动、缩放。手持手雷时保留切换前的武器信息。
- 固定武器优先读取自身余弹，不显示个人备用弹匣和膛内加一。
- 调整 F12 命中和击杀预览的坐标，统一不同预览页的击杀位置。
- 隔离负重和各状态栏数字与预览、其他 HUD 文本，偶发串值仍需实机复核。


</details>

<details>
<summary>1.0.1 · Grenades, squad status and layout / 手雷与小队</summary>

### 1.0.1 · Grenades, squad status and layout

- See the selected grenade and count above or below your weapon. Switching types slides the label and icon left. Throwing another of the same type moves only the icon. Adjust the scale in F12.
- Track health, energy, hydration and carried weight with four movable bars. Weight segments follow your character's limits.
- The weapon panel shows a chambered +1 separately. Spare magazines follow reload priority and slide together.
- The squad panel now shows direction, distance, health and supported effects below the injury display. Fixed the F12 bar preview.

### 1.0.1 · 手雷、队友状态与布局

- 手雷栏显示当前型号、剪影和同型号数量。切换型号时图文左移，投出同型号时仅剪影滑动。F12 可调上下位置和大小。
- 生命、能量、水分和负重可分别拖动。负重分段跟随角色阈值。
- 单独标记膛内实弹 +1，备用弹匣按换弹优先级整排移动。
- 队友栏下移，显示方向、距离、血量及支持的状态。修复 F12 梯形条预览溢出。

Fika compatibility is unverified. Please share feedback and bug reports in the comments.  
Fika 联机兼容性待验证。欢迎在评论区提出建议或反馈问题。

</details>



