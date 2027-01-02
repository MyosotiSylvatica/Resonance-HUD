using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using Comfort.Common;
using EFT;
using EFT.Ballistics;
using EFT.Counters;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

[assembly: System.Reflection.AssemblyVersion("1.5.0.2")]
[assembly: System.Reflection.AssemblyFileVersion("1.5.0.2")]

namespace ResonanceHUD;

using static ResonanceHUD.Plugin;

public enum Reticle
{
    Original,
    Black,
    Cross,
    Open,
    Ring,
    Cyan,
}

public enum HitStyle
{
    Classic,
    Alternative,
}

public enum VitalStyle
{
    Standard,
    Compact,
    Icons,
    Classic,
}

public sealed class ConfigurationManagerAttributes
{
    public Action<ConfigEntryBase> CustomDrawer;
    public bool? Browsable,
        HideDefaultButton,
        HideSettingName;
}

public enum HudMode
{
    Full,
    Compact,
    Vanilla,
}

[BepInDependency("com.sptushonka.core", "~5.0.0")]
[BepInPlugin("resonance.standalone.hud", "Echo-ResonanceHUD", "1.5.0.2")]
public sealed partial class Plugin : BasePlugin
{
    internal static ConfigEntry<Reticle> reticle;
    internal static ConfigEntry<HitStyle> hitStyle;
    internal static ConfigEntry<int> bannerTenths;
    internal static float BannerSeconds => bannerTenths.Value / 10f;
    static ConfigEntry<bool> classicClear,
        alternativeClear;

    internal sealed class StrokeSettings
    {
        internal readonly ConfigEntry<int> opacity,
            gap,
            length,
            width,
            duration,
            rim,
            rimAlpha,
            motion;
        readonly ConfigEntry<string> custom;
        readonly ConfigEntry<int>[] values;

        internal StrokeSettings(ConfigFile file, string style)
        {
            ConfigEntry<int> Bind(string key, int initial, int min, int max) =>
                file.Bind(
                    "02 Modules",
                    style + " " + key,
                    initial,
                    new ConfigDescription(
                        key,
                        new AcceptableValueRange<int>(min, max),
                        new ConfigurationManagerAttributes { Browsable = false }
                    )
                );
            opacity = Bind("Hit opacity", 100, 0, 100);
            gap = Bind("Hit gap offset", 0, -12, 20);
            length = Bind("Hit length", 100, 50, 160);
            width = Bind("Hit thickness", 100, 50, 160);
            duration = Bind("Hit duration", 100, 50, 175);
            rim = Bind("Outline width", 100, 0, 200);
            rimAlpha = Bind("Outline opacity", 100, 0, 100);
            motion = Bind("Motion", 0, 0, 3);
            values = new[] { opacity, gap, length, width, duration, rim, rimAlpha, motion };
            custom = file.Bind(
                "02 Modules",
                style + " Custom preset",
                "",
                new ConfigDescription(
                    "Saved marker profile",
                    null,
                    new ConfigurationManagerAttributes { Browsable = false }
                )
            );
        }

        internal void Reset()
        {
            gap.Value = 0;
            opacity.Value = length.Value = width.Value = duration.Value = 100;
        }

        internal bool HasCustom => !string.IsNullOrEmpty(custom.Value);

        internal void SaveCustom()
        {
            custom.Value =
                string.Join(",", values.Select(v => v.Value)) + (clearSight.Value ? ",1" : ",0");
        }

        internal void Apply(int index)
        {
            int[] v;
            if (index == 3)
            {
                string[] fields = custom.Value.Split(',');
                if (fields.Length != 9)
                {
                    return;
                }
                v = new int[9];
                for (int i = 0; i < 9; i++)
                {
                    if (!int.TryParse(fields[i], out v[i]))
                    {
                        return;
                    }
                }
            }
            else
            {
                v = index switch
                {
                    0 => new[] { 75, 4, 75, 80, 80, 55, 65, 3, 1 },
                    1 => new[] { 100, 0, 100, 100, 100, 100, 100, 0, 1 },
                    _ => new[] { 100, 5, 80, 90, 65, 90, 85, 2, 0 },
                };
            }
            for (int i = 0; i < values.Length; i++)
            {
                values[i].Value = v[i];
            }
            clearSight.Value = v[8] == 1;
        }
    }

    internal static readonly ConfigEntry<int>[] strength = new ConfigEntry<int>[7];
    static StrokeSettings classicStroke,
        alternativeStroke;
    internal static StrokeSettings stroke =>
        hitStyle.Value == HitStyle.Alternative ? alternativeStroke : classicStroke;
    internal static ConfigEntry<bool> clearSight =>
        hitStyle.Value == HitStyle.Alternative ? alternativeClear : classicClear;
    static readonly ConfigEntry<bool>[] dimReticles = new ConfigEntry<bool>[6];
    internal static ConfigEntry<bool> dimReticle =>
        dimReticles[Math.Clamp((int)reticle.Value, 0, dimReticles.Length - 1)];
    internal static ConfigEntry<bool> overlayTest;
    internal static ConfigEntry<HudMode> mode;
    internal static ConfigEntry<bool> gameAudio,
        hitAudio,
        hideNativeAmmo,
        targetVitals,
        damageNumbers,
        sumDamage,
        rangeTest,
        hits,
        armor,
        weapon,
        team,
        compass,
        aim,
        markers,
        outlines;
    internal static ConfigEntry<int> hitSize,
        hitX,
        hitY,
        killSize,
        killX,
        killY;
    internal static ConfigEntry<bool> grenades,
        grenadeLeft,
        hollowMag;
    internal static ConfigEntry<int> grenadeSize;
    internal static ConfigEntry<int> volume,
        alpha,
        left,
        bottom,
        vitalX,
        vitalY;
    internal static ConfigEntry<int> compassDesign;
    internal static ConfigEntry<bool> softEdges,
        numericScale;
    internal static ConfigEntry<VitalStyle> vitalStyle;
    internal static ConfigEntry<bool> fullVitals,
        showHealth,
        showEnergy,
        showWater,
        showWeight,
        stowFade,
        idleFade;
    static bool expanded;
    static int mainId,
        warnings;
    internal static bool MainThread => Environment.CurrentManagedThreadId == mainId;
    internal static bool NeedsGui => expanded || pending >= 0;
    internal static OverlayGui gui;

    internal static void Warn(Exception e)
    {
        if (MainThread && warnings < 6)
        {
            warnings++;
            try
            {
                Debug.LogWarning("[Resonance HUD] " + e);
            }
            catch { }
        }
    }

    public override void Load()
    {
        mainId = Environment.CurrentManagedThreadId;
        try
        {
            if (Application.isBatchMode)
            {
                return;
            }
            try
            {
                if (
                    Type.GetType("Fika.Core.Main.Utils.FikaBackendUtils, Fika.Core", false)
                        ?.GetProperty("IsHeadless")
                        ?.GetValue(null)
                    is true
                )
                {
                    return;
                }
            }
            catch (Exception ex)
            {
                Warn(ex);
            }
            BindMedia();
            InitializeHud();
        }
        catch (Exception e)
        {
            Warn(e);
        }
    }

    void InitializeHud()
    {
        BindPalette();
        classicStroke = new StrokeSettings(Config, "Classic");
        alternativeStroke = new StrokeSettings(Config, "Alternative");
        string[] groups = { "Hit", "Armor", "Break", "Head", "Kill", "Head kill", "Self" };
        for (int i = 0; i < groups.Length; i++)
        {
            strength[i] = Config.Bind(
                "02 Modules",
                groups[i] + " visual intensity",
                100,
                new ConfigDescription(
                    "Visual intensity (%)",
                    new AcceptableValueRange<int>(0, 100),
                    new ConfigurationManagerAttributes { Browsable = false }
                )
            );
        }
        ConfigEntry<int> Position(string name, int min, int max) =>
            Config.Bind(
                "01 HUD",
                name,
                0,
                new ConfigDescription(
                    name,
                    new AcceptableValueRange<int>(min, max),
                    new ConfigurationManagerAttributes { Browsable = false }
                )
            );
        ConfigEntry<int> Size(string name, int initial = 100) =>
            Config.Bind(
                "01 HUD",
                name,
                initial,
                new ConfigDescription(
                    name,
                    new AcceptableValueRange<int>(50, 200),
                    new ConfigurationManagerAttributes { Browsable = false }
                )
            );
        for (int i = 0; i < places.Length; i++)
        {
            string name = new[]
            {
                "Health",
                "Energy",
                "Hydration",
                "Weapon",
                "Weight",
                "Grenade",
                "Compass",
                "Squad",
                "Zoom",
                "Reticle",
                "Hit",
                "Kill",
                "Own shield",
                "Armor hit",
                "Damage numbers",
                "Target health",
                "Hit ammo",
                "Armor damage",
            }[i];
            ConfigEntry<int> Anchor(string axis) =>
                Config.Bind(
                    "04 Layout",
                    name + " " + axis,
                    -1,
                    new ConfigDescription(
                        "Relative position",
                        new AcceptableValueRange<int>(-1, 10000),
                        new ConfigurationManagerAttributes { Browsable = false }
                    )
                );
            if (i == 10 || i == 11)
            {
                continue;
            }
            places[i] = new Place
            {
                X = Anchor("X"),
                Y = Anchor("Y"),
                Size = Size(name + " scale", HudRules.LayoutScale(i)),
            };
        }
        grenades = Config.Bind(
            "02 Modules",
            "Grenade HUD",
            true,
            new ConfigDescription(
                "Grenades",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        grenadeLeft = Config.Bind(
            "02 Modules",
            "Grenades align left",
            false,
            new ConfigDescription(
                "Align grenades to the weapon left edge instead of the zoom divider",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        grenadeSize = places[5].Size;
        hitSize = Size("Hit scale");
        hitX = Position("Hit X", -4096, 4096);
        hitY = Position("Hit Y", -4096, 4096);
        ConfigEntry<bool> ClearOption(string key, string label) =>
            Config.Bind(
                "02 Modules",
                key,
                true,
                new ConfigDescription(
                    label,
                    null,
                    new ConfigurationManagerAttributes { Browsable = false }
                )
            );
        classicClear = ClearOption(
            "Reduce hit obstruction Classic",
            "经典减少遮挡 / Reduce Classic marker clutter"
        );
        alternativeClear = ClearOption(
            "Reduce hit obstruction Alternative",
            "收缩减少遮挡 / Reduce Alternative marker clutter"
        );
        for (int i = 0; i < dimReticles.Length; i++)
        {
            dimReticles[i] = ClearOption(
                "Dim reticle " + (Reticle)i,
                "减少遮挡时淡化准星 / Dim this reticle in reduced clutter mode"
            );
        }
        killSize = Size("Kill scale");
        killX = Position("Kill X", -4096, 4096);
        killY = Position("Kill Y", -4096, 4096);
        places[10] = new Place
        {
            X = hitX,
            Y = hitY,
            Size = hitSize,
        };
        places[11] = new Place
        {
            X = killX,
            Y = killY,
            Size = killSize,
        };
        vitalX = Position("Vitals X", -185, 1200);
        vitalY = Position("Vitals Y", -580, 100);
        fullVitals = Config.Bind(
            "01 HUD",
            "Always fill vital icons",
            false,
            new ConfigDescription(
                "固定填满图标，数值仍实时更新 / Always fill icons, keep live values",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        language = Config.Bind(
            "01 HUD",
            "Language",
            0,
            new ConfigDescription(
                "EN / 中文 / RU",
                new AcceptableValueRange<int>(0, 2),
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        vitalStyle = Config.Bind(
            "01 HUD",
            "Vitals style",
            VitalStyle.Standard,
            new ConfigDescription(
                "Open HUD settings / 打开设置 / Настройки HUD",
                null,
                new ConfigurationManagerAttributes
                {
                    CustomDrawer = DrawStyles,
                    HideDefaultButton = true,
                    HideSettingName = true,
                }
            )
        );
        mode = Config.Bind(
            "01 HUD",
            "Mode",
            HudMode.Full,
            new ConfigDescription(
                "Full 自动避让原版姿态栏 / Compact 精简 / Vanilla 原版",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        alpha = Config.Bind(
            "01 HUD",
            "Opacity",
            40,
            new ConfigDescription(
                "背景不透明度 %",
                new AcceptableValueRange<int>(0, 100),
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        left = Config.Bind(
            "01 HUD",
            "Left",
            20,
            new ConfigDescription(
                "左边距",
                new AcceptableValueRange<int>(0, 300),
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        bottom = Config.Bind(
            "01 HUD",
            "Bottom",
            18,
            new ConfigDescription(
                "底部边距",
                new AcceptableValueRange<int>(0, 160),
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        BindSilhouetteEdges();
        BindFeedbackKit();
        bannerTenths = Config.Bind("02 Modules", "Kill banner tenths", HudRules.DefaultBannerTenths,
            new ConfigDescription("Kill banner duration in tenths of a second",
                new AcceptableValueRange<int>(HudRules.MinBannerTenths, HudRules.MaxBannerTenths),
                new ConfigurationManagerAttributes { Browsable = false }));
        hitStyle = Config.Bind(
            "02 Modules",
            "Hit marker style",
            HitStyle.Classic,
            new ConfigDescription(
                "命中反馈样式 / Hit marker style",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        hitAudio = Config.Bind(
            "02 Modules",
            "Hit sounds",
            true,
            new ConfigDescription(
                "命中音效 / Hit sounds",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        gameAudio = Config.Bind(
            "02 Modules",
            "Use legacy EFT UI audio",
            false,
            new ConfigDescription(
                "Opt into the legacy EFT UI route instead of the independent HUD source",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        volume = Config.Bind(
            "02 Modules",
            "Hit volume",
            36,
            new ConfigDescription(
                "音效音量 / Hit volume",
                new AcceptableValueRange<int>(0, 400),
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        ConfigEntry<bool> Optional(string key) =>
            Config.Bind(
                "02 Modules",
                key,
                false,
                new ConfigDescription(
                    key,
                    null,
                    new ConfigurationManagerAttributes { Browsable = false }
                )
            );
        for (int j = 0; j < 3; j++)
            damageAlpha[j] = Config.Bind(
                "04 Layout",
                new[] { "Hit ammo", "Body damage", "Armor damage" }[j] + " opacity",
                100,
                new ConfigDescription(
                    "Opacity %",
                    new AcceptableValueRange<int>(0, 100),
                    new ConfigurationManagerAttributes { Browsable = false }
                )
            );
        damageNumbers = Optional("Damage numbers");
        sumDamage = Optional("Accumulate damage per target");
        targetVitals = Optional("Target health");
        rangeTest = Optional("Hideout range HUD");
        hits = Config.Bind(
            "02 Modules",
            "Hit marker",
            true,
            new ConfigDescription(
                "本地玩家射中 AI / Local hits on AI",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        armor = Config.Bind(
            "02 Modules",
            "Armor icons",
            true,
            new ConfigDescription(
                "护甲命中和双方破甲图标 / Armor indicators",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        team = Config.Bind(
            "02 Modules",
            "Squad list",
            true,
            new ConfigDescription(
                "Top-left squad list / 左上角队友列表 / Список отряда",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        hideNativeAmmo = Config.Bind(
            "02 Modules",
            "Hide native ammo panel",
            false,
            new ConfigDescription(
                "启用武器 HUD 时隐藏原版倍率、归零、射击模式和查弹提示 / Hide native zoom, zeroing, mode and ammo",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        hollowMag = Config.Bind(
            "02 Modules",
            "Hollow magazines",
            true,
            new ConfigDescription(
                "Hollow magazines",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        ConfigEntry<bool> Panel(string key, bool initial = true) =>
            Config.Bind(
                "02 Modules",
                key,
                initial,
                new ConfigDescription(
                    key,
                    null,
                    new ConfigurationManagerAttributes { Browsable = false }
                )
            );
        gunZoom = Panel("Weapon magnification");
        gunArt = Panel("Weapon silhouette");
        gunTitle = Panel("Weapon name");
        gunAmmo = Panel("Weapon caliber and ammo");
        gunMode = Panel("Weapon fire mode");
        gunZero = Panel("Weapon zeroing");
        gunCount = Panel("Weapon round counter");
        gunReserve = Panel("Weapon reserves");
        gunRule = Panel("Weapon divider");
        ConfigEntry<bool> StanceFeedback(string name) => Config.Bind("14 Stance",name,true,
            new ConfigDescription(name,null,new ConfigurationManagerAttributes{Browsable=false}));
        limbHitEnabled=StanceFeedback("Limb damage flash");
        limbCareEnabled=StanceFeedback("Limb treatment glow");
        stanceLayout = Config.Bind("14 Stance","Layout",0,new ConfigDescription("0 native, 1 thin, 2 segmented",new AcceptableValueRange<int>(0,2),new ConfigurationManagerAttributes{Browsable=false}));
        ConfigEntry<bool> NativeOption(string name,bool initial=false) => Config.Bind("14 Stance",name,initial,
            new ConfigDescription(name,null,new ConfigurationManagerAttributes{Browsable=false}));
        // Carry the previous combined selection over once, without touching existing entries.
        moveBody=NativeOption("Move health silhouette",stanceLayout.Value>0);
        replacePose=NativeOption("Simplified stance",stanceLayout.Value>0);
        moveCommand=NativeOption("Avoid vital overlap",stanceLayout.Value>0);
        statusRow = Panel("Player effect icons",false);
        poseTheme = Panel("Theme native stance",false);

        autoWide = Config.Bind("11 Display", "Automatic ultrawide inset", true,
            new ConfigDescription("Adapt edge panels to the game aspect ratio", null,
                new ConfigurationManagerAttributes { Browsable = false }));
        wideInset = Config.Bind(
            "11 Display",
            "Ultrawide inset percent",
            50,
            new ConfigDescription(
                "0: screen edges, 100: centered 16:9 safe area",
                new AcceptableValueRange<int>(0, 100),
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        showHealth = Panel("Show health");
        showEnergy = Panel("Show energy");
        showWater = Panel("Show hydration");
        showWeight = Panel("Show weight");
        stowFade = Panel("Fade stowed weapon");
        idleFade = Panel("Hide idle weapon HUD", false);
        weapon = Config.Bind(
            "02 Modules",
            "Weapon",
            true,
            new ConfigDescription(
                "武器 / Weapon",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        settingsFile = Config;
        guideConfig = Config.Bind(
            "04 Layout",
            "Show guides",
            true,
            new ConfigDescription(
                "Guides",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        snapLayout = Config.Bind(
            "02 Modules",
            "Layout center snap",
            true,
            new ConfigDescription(
                "Center snap",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        overlayTest = Config.Bind(
            "02 Modules",
            "Full HUD Overlay",
            true,
            new ConfigDescription(
                "Full combat HUD Overlay",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        compassDesign = Config.Bind(
            "02 Modules",
            "Compass design",
            0,
            new ConfigDescription(
                "Compass A-E",
                new AcceptableValueRange<int>(0, 4),
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        softEdges = Config.Bind(
            "02 Modules",
            "Soft compass edges",
            true,
            new ConfigDescription(
                "Fade the outer compass scale",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        numericScale = Config.Bind(
            "02 Modules",
            "Numeric compass",
            false,
            new ConfigDescription(
                "Degrees only",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        flipCompass = Config.Bind(
            "02 Modules",
            "Flip compass",
            false,
            new ConfigDescription(
                "Flip compass",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        compass = Config.Bind(
            "02 Modules",
            "Compass",
            true,
            new ConfigDescription(
                "指南针 / Compass",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        reticle = Config.Bind(
            "03 Tactical",
            "Reticle",
            Reticle.Original,
            new ConfigDescription(
                "准星样式 / Reticle",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        aim = Config.Bind(
            "03 Tactical",
            "Muzzle dot",
            false,
            new ConfigDescription(
                "枪口指向准星，开镜隐藏 / Muzzle ray while hip firing",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        markers = Config.Bind(
            "03 Tactical",
            "Compass teammates",
            true,
            new ConfigDescription(
                "罗盘队友方向，重叠时每多一人增加一档方向箭头 / Squad bearings with directional chevrons for grouped teammates",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        outlines = Config.Bind(
            "03 Tactical",
            "Team outlines",
            true,
            new ConfigDescription(
                "腰射显示队友轮廓，开镜显示头顶角标 / Friendly outlines, overhead markers when aiming",
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
        BindThemes();
        gui = AddComponent<OverlayGui>();
        gui.enabled = false;
        AddComponent<Overlay>();
    }
}

public sealed class Overlay(IntPtr ptr) : MonoBehaviour(ptr)
{
    public void Update()
    {
        try
        {
            Plugin.TrialTick();
            Plugin.MediaTick();
        }
        catch (Exception e)
        {
            Plugin.Warn(e);
        }
        try
        {
            Hud.UpdateHudState();
        }
        catch (Exception e)
        {
            Plugin.Warn(e);
        }
        try
        {
            Feedback.UpdateAudio();
        }
        catch (Exception e)
        {
            Plugin.Warn(e);
        }
        try
        {
            if (HudHost.Registered)
                HudHost.SetVisible(Hud.ExtensionVisible);
            bool show = Hud.HasVisuals || Plugin.NeedsGui || Hud.WarmPending;
            if (Plugin.gui.enabled != show)
            {
                Plugin.gui.enabled = show;
            }
        }
        catch (Exception e)
        {
            Plugin.Warn(e);
        }
    }

    public void LateUpdate()
    {
        Hud.OverlayTick();
    }

    public void OnDestroy()
    {
        try
        {
            HudHost.Shutdown();
            Hud.ReleaseResources();
        }
        catch (Exception e)
        {
            Plugin.Warn(e);
        }
        finally
        {
            Plugin.gui = null;
        }
    }
}

public sealed class OverlayGui(IntPtr ptr) : MonoBehaviour(ptr)
{
    public void OnGUI()
    {
        if (Event.current.type == EventType.Repaint)
        {
            BattleUI.InitializeGuiTemplate();
        }
        if (Hud.WarmPending && Event.current.type == EventType.Repaint)
        {
            Hud.WarmKillAssets();
        }
        try
        {
            if (
                Hud.HasVisuals
                && Event.current.type == EventType.Repaint
                && (!BattleUI.Live || Hud.NeedsCameraRepaint)
            )
            {
                Hud.DrawHudRepaint();
            }
        }
        catch (Exception e)
        {
            Plugin.Warn(e);
        }
        try
        {
            if (HudHost.Registered && Event.current.type == EventType.Repaint)
                Hud.PaintExtension();
            if (Plugin.NeedsGui)
            {
                Plugin.Settings();
            }
        }
        catch (Exception e)
        {
            Plugin.Warn(e);
        }
    }
}
