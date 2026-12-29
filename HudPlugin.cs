// Resonance HUD | Copyright (c) 2026 Echo
// SPDX-License-Identifier: MIT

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

[assembly: System.Reflection.AssemblyVersion("1.1.5.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.1.5.0")]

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

[BepInDependency("com.sptushonka.core")]
[BepInPlugin("resonance.standalone.hud", "Echo-ResonanceHUD", "1.1.5")]
public sealed partial class Plugin : BasePlugin
{
    internal static ConfigEntry<Reticle> reticle;
    internal static ConfigEntry<HitStyle> hitStyle;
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
                    return;
                v = new int[9];
                for (int i = 0; i < 9; i++)
                    if (!int.TryParse(fields[i], out v[i]))
                        return;
            }
            else
                v = index switch
                {
                    0 => new[] { 75, 4, 75, 80, 80, 55, 65, 3, 1 },
                    1 => new[] { 100, 0, 100, 100, 100, 100, 100, 0, 1 },
                    _ => new[] { 100, 5, 80, 90, 65, 90, 85, 2, 0 },
                };
            for (int i = 0; i < values.Length; i++)
                values[i].Value = v[i];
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
    internal static ConfigEntry<HudMode> mode;
    internal static ConfigEntry<bool> hitAudio,
        hideNativeAmmo,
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
    internal static ConfigEntry<VitalStyle> vitalStyle;
    internal static ConfigEntry<bool> fullVitals,
        showHealth,
        showEnergy,
        showWater,
        showWeight;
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
                return;
            try
            {
                if (
                    Type.GetType("Fika.Core.Main.Utils.FikaBackendUtils, Fika.Core", false)
                        ?.GetProperty("IsHeadless")
                        ?.GetValue(null)
                    is true
                )
                    return;
            }
            catch (Exception ex)
            {
                Warn(ex);
            }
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
                continue;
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
            dimReticles[i] = ClearOption(
                "Dim reticle " + (Reticle)i,
                "减少遮挡时淡化准星 / Dim this reticle in reduced clutter mode"
            );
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
        volume = Config.Bind(
            "02 Modules",
            "Hit volume",
            36,
            new ConfigDescription(
                "音效音量 / Hit volume",
                new AcceptableValueRange<int>(0, 100),
                new ConfigurationManagerAttributes { Browsable = false }
            )
        );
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
            true,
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
        ConfigEntry<bool> Panel(string key) =>
            Config.Bind(
                "02 Modules",
                key,
                true,
                new ConfigDescription(
                    key,
                    null,
                    new ConfigurationManagerAttributes { Browsable = false }
                )
            );
        showHealth = Panel("Show health");
        showEnergy = Panel("Show energy");
        showWater = Panel("Show hydration");
        showWeight = Panel("Show weight");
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
            true,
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
            Hud.Tick();
        }
        catch (Exception e)
        {
            Plugin.Warn(e);
        }
        try
        {
            Feedback.Tick(this);
        }
        catch (Exception e)
        {
            Plugin.Warn(e);
        }
        try
        {
            bool show = Hud.HasPlayer || Plugin.NeedsGui || Hud.WarmPending;
            if (Plugin.gui.enabled != show)
                Plugin.gui.enabled = show;
        }
        catch (Exception e)
        {
            Plugin.Warn(e);
        }
    }

    public void OnDestroy()
    {
        try
        {
            Hud.Stop();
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
        if (Hud.WarmPending && Event.current.type == EventType.Repaint)
            Hud.WarmKill();
        try
        {
            if (Hud.HasPlayer && Event.current.type == EventType.Repaint)
                Hud.Draw();
        }
        catch (Exception e)
        {
            Plugin.Warn(e);
        }
        try
        {
            if (Plugin.NeedsGui)
                Plugin.Settings();
        }
        catch (Exception e)
        {
            Plugin.Warn(e);
        }
    }
}

public static partial class HudRules
{
    public struct JamAlert
    {
        public bool active;
        public float start;
        bool held;

        public void Sample(bool malfunction, float time)
        {
            if (malfunction && !active)
                start = time;
            active = malfunction;
        }

        public void Trigger(bool pressed, float time)
        {
            if (pressed && !held && active)
                start = time;
            held = pressed;
        }
    }

    public static (float scale, float rise, float tilt) JamPose(float t)
    {
        if (t < 0 || t >= .28f)
            return (1, 0, 0);
        float p = (t - .065f) / .05f,
            q = (t - .19f) / .045f;
        return (
            1 + .185f * MathF.Exp(-p * p) - .03f * MathF.Exp(-q * q),
            t < .18f
                ? 3.3f * MathF.Sin(MathF.PI * t / .18f)
                : -.42f * MathF.Sin(MathF.PI * (t - .18f) / .1f),
            2.6f * MathF.Sin(42 * t) * MathF.Exp(-9 * t)
        );
    }

    public static (float scale, float alpha) JamRing(float t)
    {
        float u = t / .25f;
        return u > 0 && u < 1 ? (1.08f + .65f * u * (2 - u), 0.80f * (1 - u)) : (1, 0);
    }

    // One glyph mask for the solid label and its two expanding hollow echoes.
    public const int JamW = 208,
        JamH = 84;

    public static byte[] JamGlyph()
    {
        var data = new byte[JamW * JamH];
        for (int y = 0; y < 72; y++)
        for (int x = 0; x < 196; x++)
        {
            float j = (x - 26f) / 26f,
                k = (y - 24f) / 24f;
            float a = Math.Abs(x - 90f),
                v = 35 - y * .36f;
            float m = Math.Abs(x - 161f);
            bool ink =
                (x >= 36 && x < 52 && y >= 24)
                || (x < 52 && y <= 24 && j * j + k * k <= 1 && j * j + k * k >= .15f)
                || (x >= 55 && x <= 125 && a < v && (a >= v - 16 || y >= 14 && y <= 27))
                || (x >= 127 && x <= 195 && (m >= 20 || m <= 7 + .27f * y && m >= .27f * y - 7));
            if (ink)
                data[(y + 6) * JamW + x + 6] = 255;
        }
        return data;
    }

    public static int LoadTier(bool burden, bool disabled, float kg, float lo, float hi, float cap)
    {
        if (disabled || !burden || !float.IsFinite(kg))
            return 0;
        if (cap > 0 && kg >= cap)
            return 3;
        if (!float.IsFinite(lo) || !float.IsFinite(hi) || hi <= lo || kg <= lo)
            return 1;
        return kg < (lo + hi) * .5f ? 2 : 3;
    }

    public static int ZoomStep(int from, int to, bool smooth, bool same) =>
        !same || smooth || from <= 0 || to <= 0 || Math.Abs(to - from) <= 1
            ? 0
            : Math.Sign(to - from);

    public static bool BurstRead(float now, float shot, float sampled, float nextFull) =>
        now - shot < .16f && now - sampled >= 1f / 30 && nextFull - now > .016f;

    public static bool RollAmmo(int before, int after, bool same, bool launcher) =>
        same && !launcher && after >= 0 && before > after;

    // The weapon fields, icon and spare strip already retain their last sample.
    // Only bridge empty hands briefly while EFT swaps hands controllers.
    public struct GrenadeCarry
    {
        string label;
        float seen;

        public void Remember(string name, float time)
        {
            label = name;
            seen = time;
        }

        public string WhileSwitching(bool grenade, bool empty, float time)
        {
            if (label == null)
                return "";
            if (grenade)
            {
                seen = time;
                return label;
            }
            if (empty && time >= seen && time - seen <= .45f)
                return label;
            this = default;
            return "";
        }
    }

    // The gameplay camera may render into the lower-left part of a full-size
    // target before upscaling. The outline mask already spans the whole projection.
    public static (float x, float y, float width, float height) Output(
        float x,
        float y,
        float w,
        float h,
        int width,
        int height,
        bool gameplay
    )
    {
        if (width <= 0 || height <= 0 || !(w > 0 && h > 0))
            return default;
        float tolerance = 1.5f / System.Math.Min(width, height);
        if (
            gameplay
            && System.Math.Abs(x) * width < .5f
            && System.Math.Abs(y) * height < .5f
            && w < 1
            && h < 1
            && System.Math.Abs(w - h) <= tolerance
        )
            return (0, 0, width, height);
        return (x * width, (1f - (y + h)) * height, w * width, h * height);
    }

    public static int SkinPriority(int lod, bool visible) => visible ? lod : lod + 65536;

    public static bool FreshOutline(
        int frame,
        int current,
        int camera,
        int active,
        int w,
        int h,
        int screenW,
        int screenH
    ) => frame >= 0 && frame == current && camera == active && w == screenW && h == screenH;

    public static bool InkBounds(
        byte[] alpha,
        int w,
        int h,
        out int x,
        out int y,
        out int width,
        out int height
    )
    {
        x = w;
        y = h;
        width = height = 0;
        if (w <= 0 || h <= 0 || alpha.Length < (long)w * h)
            return false;
        int maxX = -1,
            maxY = -1;
        for (int i = 0; i < w * h; i++)
        {
            if (alpha[i] < 24)
                continue;
            int px = i % w,
                py = i / w;
            x = Math.Min(x, px);
            y = Math.Min(y, py);
            maxX = Math.Max(maxX, px);
            maxY = Math.Max(maxY, py);
        }
        if (maxX < 0)
            return false;
        x = Math.Max(0, x - 1);
        y = Math.Max(0, y - 1);
        width = Math.Min(w, maxX + 2) - x;
        height = Math.Min(h, maxY + 2) - y;
        return true;
    }

    // Visual continuity only. Never use this grace period to infer a loaded chamber.
    public struct BonusDisplay
    {
        float until;
        int remaining;

        public bool Held(float time) => time < until;

        public void Sample(bool live, bool automatic, int count, float time)
        {
            if (!automatic)
            {
                this = default;
                return;
            }
            if (live)
            {
                until = 0;
                remaining = count;
            }
            else if (!Held(time))
                remaining = 0;
        }

        public void Shot(bool live, float time)
        {
            if (remaining <= 0 || (!live && !Held(time)))
            {
                this = default;
                return;
            }
            remaining--;
            until = time + .22f;
        }
    }

    public struct ChamberCycle
    {
        IntPtr spent;
        bool awaiting,
            fed,
            ejected,
            shown,
            emptyAfterEject;
        public bool Pending => awaiting;

        // Inventory may reserve the next cartridge before the bolt moves.
        public int VisibleCount(int previous, int actual, bool loading)
        {
            if ((awaiting || loading && !shown) && previous > 0 && actual == previous - 1)
                return previous;
            return actual;
        }

        public void Fire(IntPtr round)
        {
            spent = round;
            awaiting = true;
            shown = fed = ejected = emptyAfterEject = false;
        }

        public void FeedRound()
        {
            fed = true;
        }

        public void Eject()
        {
            if (awaiting)
                ejected = true;
        }

        public void BeginReload()
        {
            fed = false;
        }

        public bool Read(IntPtr live, bool reload, bool manual)
        {
            if (live == IntPtr.Zero)
            {
                if (ejected)
                    emptyAfterEject = true;
                if (shown)
                    fed = false;
                shown = false;
                return false;
            }
            if (awaiting && (live == spent || manual && !fed && !emptyAfterEject))
                return false;
            if (!shown && reload && !fed)
                return false;
            shown = true;
            awaiting = fed = ejected = false;
            spent = IntPtr.Zero;
            return true;
        }
    }

    public static bool ChamberBonus(bool separate, int chambers, int loaded, bool liveRound) =>
        separate && chambers == 1 && loaded == 1 && liveRound;

    public struct MountedIndicator
    {
        IntPtr weapon,
            belt;
        float until;
        int previous;

        public bool Sample(
            IntPtr gun,
            IntPtr mag,
            int displayed,
            int count,
            int chambers,
            bool live,
            float time
        )
        {
            if (
                gun == IntPtr.Zero
                || mag == IntPtr.Zero
                || chambers != 1
                || count < 0
                || displayed != count
            )
            {
                this = default;
                return false;
            }
            if (live)
                until = time + .22f;
            else if (
                weapon != gun
                || belt != mag
                || count == 0
                || count > previous
                || time >= until
            )
            {
                this = default;
                return false;
            }
            weapon = gun;
            belt = mag;
            previous = count;
            return true;
        }
    }

    public static (int count, int capacity) MountedAmmo(
        int native,
        int magazine,
        int limit,
        int magazineLimit
    )
    {
        int max = magazineLimit > 0 ? magazineLimit : limit;
        int n = native >= 0 ? native : magazine;
        return (n, max >= n && max > 0 ? max : 0);
    }

    public static (float x, float y) PreviewKill(
        float w,
        float h,
        int dx,
        int dy,
        float size,
        bool compass
    )
    {
        // Map the live anchor into the preview, reserving room for the skull and folding edges.
        float x = KillX(w, dx, size),
            y = KillY(h, dy, size, compass);
        float pad = 140 * size * .54f;
        return (
            206 + Math.Clamp((x - w * .5f) * 344 / w, pad - 172, 172 - pad),
            Math.Clamp(155 + y * 190 / h, 155 + 46 * size * .54f, 345 - 36 * size * .54f)
        );
    }

    public static float GrenadeSlide(float age)
    {
        float t = Math.Clamp(age / .48f, 0, 1);
        return t * t * (3 - 2 * t);
    }

    // The zeroing column spans the last 80 weapon units. Keep its center fixed.
    public static (
        float grenadeX,
        float grenadeY,
        float opticX,
        float opticY,
        bool divider
    ) OpticDock(
        float x,
        float y,
        float screen,
        float weapon,
        float grenade,
        bool leftAligned,
        bool manual,
        bool visible
    )
    {
        float height = 148 * weapon,
            split = x + (PanelWidth - 80) * weapon;
        float gx = split - 139 * grenade;
        if (leftAligned)
            gx = Math.Min(x, gx);
        bool paired = !manual && gx >= 0;
        if (!paired)
            gx = x;
        float half = Math.Max(11 * weapon, paired ? 16 * grenade : 0);
        float center = y - 4 * weapon - half;
        if (center < half)
            center = y + height + 4 * weapon + half;
        float gy = GrenadeY(y, height, screen, grenade, false);
        if (paired)
            gy = center - 16 * grenade;
        // At the far left, put an oversized grenade on the opposite side vertically.
        if (
            !manual
            && visible
            && !paired
            && Math.Abs(gy + 16 * grenade - center) < 16 * grenade + 11 * weapon
            && x + 139 * grenade > split
        )
        {
            gy = center < y ? y + height : y - 36 * grenade;
            if (gy < 0 || gy + 32 * grenade > screen)
            {
                gy = GrenadeY(y, height, screen, grenade, false);
                gx = x + PanelWidth * weapon + 4;
            }
        }
        return (gx, gy, split, center, paired && visible);
    }

    public static float GrenadeY(float top, float height, float screen, float scale, bool below)
    {
        float above = top - 36 * scale,
            under = top + height;
        return Math.Clamp(
            (below && under + 32 * scale <= screen) || above < 0 ? under : above,
            0,
            screen - 32 * scale
        );
    }

    public static bool EmptyAmmo(int count, bool live, bool sourceKnown) =>
        sourceKnown && count == 0 && !live;

    public static int MagOrder(
        bool quick,
        bool other,
        int native,
        int n,
        int otherN,
        int cap,
        int otherCap
    )
    {
        if (quick != other)
            return quick ? -1 : 1;
        if (native != 0)
            return native;
        return n != otherN ? otherN.CompareTo(n) : otherCap.CompareTo(cap);
    }

    public readonly struct ReserveRow
    {
        public readonly int height,
            icon,
            bar,
            text,
            font;

        public ReserveRow(bool compact)
        {
            height = compact ? 41 : 65;
            icon = compact ? 22 : 36;
            bar = compact ? 22 : 38;
            text = compact ? 24 : 40;
            font = compact ? 11 : 15;
        }
    }

    public static bool MagazineSource(string root) => root is "TacticalVest" or "Pockets";

    public static float MagX(float edge, int count, int index, float ease, bool old) =>
        edge - MagStep * (count - index + (old ? ease : ease - 1));

    // Keep the label clear of the 190-unit weapon area and 8 units from the right edge.
    public static float ModeWidth(float right) => right - 190 - 4 - 8;

    public const int MagStep = 40,
        OverflowWidth = 56,
        PanelWidth = 344,
        ReserveStart = 162;

    public static string Caliber(string raw)
    {
        string key = (raw ?? "").Replace("Caliber", "");
        return key switch
        {
            "556x45NATO" => "5.56×45",
            "545x39" => "5.45×39",
            "762x54R" => "7.62×54R",
            "762x35" => ".300 BLK",
            "1143x23ACP" => ".45 ACP",
            "9x19PARA" => "9×19",
            "9x18PM" or "9x18PMM" or "9mm_PM" => "9×18",
            "762x25TT" => "7.62×25",
            "9x33R" => ".357 MAG",
            "127x33" => ".50 AE",
            "366TKM" => ".366 TKM",
            "68x51" => "6.8×51",
            "58x42" => "5.8×42",
            "93x64" => "9.3×64",
            "86x70" => "8.6×70",
            "57x28" => "5.7×28",
            "46x30" => "4.6×30",
            "784x49" => "7.84×49",
            "40mmRU" => "40 mm",
            "12g" => "12 GA",
            "20g" => "20 GA",
            _ when key.StartsWith("762x") => "7.62×" + key.Substring(4),
            _ when key.StartsWith("127x") => "12.7×" + key.Substring(4),
            _ when key.Contains("x") && key.Length <= 10 && char.IsDigit(key[0]) => key.Replace(
                'x',
                '×'
            ),
            _ => "",
        };
    }

    public static bool SuppressZero(
        bool vanilla,
        bool weapon,
        bool hide,
        bool local,
        bool active
    ) => !vanilla && weapon && hide && local && active;

    public static bool ZoomLabel(string text, out float zoom)
    {
        zoom = 0;
        if (string.IsNullOrWhiteSpace(text) || text.Length > 128)
            return false;
        Span<char> digits = stackalloc char[16];
        int count = 0;
        bool tag = false,
            unit = false;
        foreach (char c in text)
        {
            if (c == '<')
            {
                tag = true;
                continue;
            }
            if (tag)
            {
                if (c == '>')
                    tag = false;
                continue;
            }
            if (char.IsWhiteSpace(c))
                continue;
            if (c is 'x' or 'X' or '×' or 'х' or 'Х' or 'ｘ' or 'Ｘ')
            {
                if (unit)
                    return false;
                unit = true;
                if (count > 0)
                    digits[count++] = 'x';
            }
            else
            {
                if (count >= 14 || count > 0 && digits[count - 1] == 'x')
                    return false;
                digits[count++] = c == ',' ? '.' : c;
            }
        }
        if (count > 0 && digits[count - 1] == 'x')
            count--;
        return !tag
            && unit
            && float.TryParse(
                digits[..count],
                System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture,
                out zoom
            )
            && zoom >= .1f
            && zoom <= 100;
    }

    public static bool UseOpticSample(bool notified, bool same, float previous, float sample) =>
        !notified || !same || Math.Abs(previous - sample) > .001f;

    // Adjustable sights store camera FOV in ScopeZoomValue. Calibrate reciprocal
    // FOV against both optical stops because the template endpoints are rounded.
    public static float OpticValue(
        float preset,
        float fov,
        float minimum,
        float maximum,
        float firstFov,
        float secondFov
    )
    {
        float low = Math.Min(minimum, maximum),
            high = Math.Max(minimum, maximum);
        float wide = Math.Max(firstFov, secondFov),
            narrow = Math.Min(firstFov, secondFov);
        if (
            low >= .1f
            && high <= 100
            && high > low
            && narrow > 0
            && wide > narrow
            && float.IsFinite(wide)
            && fov > 0
            && float.IsFinite(fov)
            && fov >= narrow * .98f
            && fov <= wide * 1.02f
        )
        {
            if (fov >= wide)
                return low;
            if (fov <= narrow)
                return high;
            float t = (wide - fov) / (wide - narrow) * (narrow / fov);
            return low + (high - low) * t;
        }
        return preset >= .1f && preset <= 100 && (preset > 1 || high > 1) ? preset : 0;
    }

    public static int ZeroRange(int live, int selected, int reported, int baseline, bool iron)
    {
        if (live is > 0 and <= 9999)
            return live;
        if (selected is > 0 and <= 9999)
            return selected;
        if (reported is > 0 and <= 9999)
            return reported;
        return iron && baseline is > 0 and <= 9999 ? baseline : 0;
    }

    public static bool DistanceLabel(string value) => ParseDistance(value) > 0;

    public static int ParseDistance(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return 0;
        var raw = value.Trim().TrimEnd('m', 'M', 'м', '米').Trim();
        return int.TryParse(raw, out int meters) && meters > 0 && meters <= 9999 ? meters : 0;
    }

    public static int ZeroDirection(int previous, int current, bool sameSight) =>
        sameSight && previous > 0 && current > 0 ? Math.Sign(current - previous) : 0;

    public static float ZeroSlide(float age) => Open(age / .21f);

    public static string ItemLabel(string key, string localized, string raw, string fallback)
    {
        bool Valid(string v) =>
            !string.IsNullOrWhiteSpace(v)
            && v != key
            && !v.Contains("_")
            && !v.EndsWith(" ShortName", StringComparison.Ordinal);
        return Valid(localized) ? localized
            : Valid(raw) ? raw
            : fallback;
    }

    public static int HitKind(
        bool broken,
        bool deflected,
        bool armored,
        bool penetrated,
        bool head
    ) =>
        broken ? 3
        : deflected ? 4
        : armored ? (penetrated ? 2 : 1)
        : head ? 5
        : 0;

    public static float MarkerLife(int kind, bool alternative) =>
        kind >= 6 ? 0.48f
        : alternative ? 0.36f
        : .28f;

    public static float MarkerDuration(int kind, bool alt, bool clear, bool burst) =>
        !clear || kind >= 6 ? MarkerLife(kind, alt)
        : kind == 3 || kind == 5 ? 0.20f
        : burst ? 0.105f
        : .155f;

    public static bool BurstHit(int last, int kind, float delta) =>
        last < 6 && kind < 6 && delta >= 0 && delta < .19f;

    public static float AimOpacity(float age, int kind, int dx, int dy) =>
        age < 0 || age >= .20f || kind >= 6 || dx * dx + dy * dy > 32 * 32
            ? 1f
            : .60f + .40f * Math.Clamp((age - .10f) / .10f, 0, 1);

    // Preserve a central opening even when the user shrinks the marker.
    public static float ClearRadius(float size, float progress, bool alt) =>
        Math.Max(15f, 18f * size) + (alt ? 5f * size * progress : 0);

    public static float StrokeGap(float original, int offset) => Math.Max(3f, original + offset);

    public static int VisualGroup(int k) =>
        k switch
        {
            1 or 2 or 4 => 1,
            3 => 2,
            5 => 3,
            6 => 4,
            7 => 5,
            8 => 6,
            _ => 0,
        };

    // Inner edge, independent of fill level. The input uses Unity's bottom-up texture order.
    public static void OutlineMask(byte[] alpha, int w, int h, int r, Span<byte> rgba)
    {
        if (w <= 0 || h <= 0 || alpha.Length < (long)w * h || rgba.Length != 4L * w * h || r < 1)
            throw new ArgumentException("outline dimensions");
        int diag = Math.Max(1, (int)(r * .707f + .5f));
        rgba.Fill(255);
        for (int y = 0, i = 0; y < h; y++)
        for (int x = 0; x < w; x++, i++)
        {
            int a = alpha[i];
            if (a > 0 && x >= r && y >= r && x < w - r && y < h - r)
            {
                int inner = Math.Min(
                    Math.Min(alpha[i - r], alpha[i + r]),
                    Math.Min(alpha[i - w * r], alpha[i + w * r])
                );
                inner = Math.Min(
                    inner,
                    Math.Min(
                        Math.Min(alpha[i - diag * w - diag], alpha[i - diag * w + diag]),
                        Math.Min(alpha[i + diag * w - diag], alpha[i + diag * w + diag])
                    )
                );
                a = Math.Max(0, a - inner);
            }
            rgba[i * 4 + 3] = (byte)a;
        }
    }

    public static float MagazineFill(float ratio, bool hollow) => hollow ? ratio : 1f;

    public static int AmmoTier(float ratio) =>
        ratio == 0 ? 2
        : ratio > 0 && ratio <= .33f ? 1
        : 0;

    public static void SmoothMask(byte[] alpha, int w, int h, Span<byte> rgba)
    {
        int count = checked(w * h);
        if (w <= 0 || h <= 0 || alpha.Length < count || rgba.Length != checked(4 * count))
            throw new ArgumentException("mask dimensions");
        rgba.Fill(255);
        for (int i = 0; i < count; i++)
            rgba[i * 4 + 3] = alpha[i];
        for (int row = 1; row < h - 1; row++)
        for (int i = row * w + 1; i < (row + 1) * w - 1; i++)
        {
            int sides = alpha[i - 1] + alpha[i + 1] + alpha[i - w] + alpha[i + w];
            int corners = alpha[i - w - 1] + alpha[i - w + 1] + alpha[i + w - 1] + alpha[i + w + 1];
            rgba[i * 4 + 3] = (byte)((alpha[i] * 12 + sides * 2 + corners + 12) / 24);
        }
    }

    public static float StrokeMotion(int motion, float p) =>
        motion == 1 ? 6 * (1 - p)
        : motion == 2 ? 6 * p
        : 0;

    public static float StrokeLife(int kind, bool alt, bool clear, bool burst, int percent) =>
        MarkerDuration(kind, alt, clear, burst) * (kind >= 6 ? 1f : percent * .01f);

    public static float KillX(float w, int dx, float size) =>
        Math.Clamp(w * .5f + dx, 140 * size, w - 140 * size);

    public static float KillY(float h, int dy, float size, bool compass) =>
        Math.Clamp(h * (718f / 1080) + dy, 46 * size, h - (compass ? 112 : 10) - 36 * size);

    // One atlas for status numbers, independent of Unity's IMGUI text cache.
    public static class Numerals
    {
        public const string Symbols = "0123456789./kg- ";
        public const int Cell = 40,
            Height = 56,
            Width = Cell * 16;

        // Polyline strokes in half-cell units. Negative x starts a new stroke.
        static readonly int[][] strokes =
        {
            new[]
            {
                7,
                0,
                3,
                0,
                1,
                1,
                0,
                3,
                0,
                12,
                1,
                14,
                3,
                15,
                7,
                15,
                9,
                14,
                10,
                12,
                10,
                3,
                9,
                1,
                7,
                0,
            },
            new[] { 1, 4, 6, 0, 6, 15 },
            new[] { 0, 3, 1, 1, 3, 0, 7, 0, 9, 1, 10, 3, 10, 5, 9, 7, 0, 15, 10, 15 },
            new[]
            {
                0,
                1,
                2,
                0,
                7,
                0,
                9,
                1,
                10,
                3,
                10,
                5,
                9,
                6,
                7,
                7,
                4,
                7,
                -1,
                0,
                7,
                7,
                9,
                8,
                10,
                10,
                10,
                12,
                9,
                14,
                7,
                15,
                2,
                15,
                0,
                14,
            },
            new[] { 6, 0, 0, 10, 0, 11, 11, 11, -1, 0, 8, 6, 8, 15 },
            new[]
            {
                10,
                0,
                1,
                0,
                0,
                7,
                3,
                6,
                7,
                6,
                9,
                7,
                10,
                9,
                10,
                12,
                9,
                14,
                7,
                15,
                2,
                15,
                0,
                14,
            },
            new[]
            {
                8,
                0,
                5,
                0,
                2,
                2,
                0,
                6,
                0,
                12,
                1,
                14,
                3,
                15,
                7,
                15,
                9,
                14,
                10,
                12,
                10,
                9,
                9,
                7,
                7,
                6,
                4,
                6,
                0,
                8,
            },
            new[] { 0, 0, 10, 0, 4, 15 },
            new[]
            {
                3,
                7,
                1,
                6,
                0,
                4,
                0,
                3,
                1,
                1,
                3,
                0,
                7,
                0,
                9,
                1,
                10,
                3,
                10,
                4,
                9,
                6,
                7,
                7,
                3,
                7,
                1,
                8,
                0,
                10,
                0,
                12,
                1,
                14,
                3,
                15,
                7,
                15,
                9,
                14,
                10,
                12,
                10,
                10,
                9,
                8,
                7,
                7,
            },
            new[]
            {
                2,
                15,
                5,
                15,
                8,
                13,
                10,
                9,
                10,
                3,
                9,
                1,
                7,
                0,
                3,
                0,
                1,
                1,
                0,
                3,
                0,
                6,
                1,
                8,
                3,
                9,
                6,
                9,
                10,
                7,
            },
            new[] { 0, 14, 0, 15 },
            new[] { 7, -1, 0, 16 },
            new[] { 0, 0, 0, 15, -1, 0, 9, 5, 0, 12, -1, 0, 4, 9, 9, 15 },
            new[]
            {
                9,
                5,
                9,
                17,
                8,
                19,
                6,
                20,
                1,
                20,
                -1,
                0,
                9,
                7,
                6,
                5,
                3,
                5,
                1,
                6,
                0,
                8,
                0,
                12,
                1,
                14,
                3,
                15,
                6,
                15,
                9,
                13,
            },
            new[] { 0, 8, 8, 8 },
        };

        public static float Step(char c) =>
            c switch
            {
                '.' => .25f,
                ' ' => .23f,
                '/' => .49f,
                _ => .61f,
            };

        public static byte[] Bake()
        {
            var alpha = new byte[Width * Height * 2];
            for (int row = 0; row < 2; row++)
            for (int i = 0; i < strokes.Length; i++)
            {
                var s = strokes[i];
                float radius = row == 0 ? 1.85f : 3.4f;
                for (int j = 2; j < s.Length; j += 2)
                {
                    if (s[j - 2] < 0 || s[j] < 0)
                        continue;
                    int x0 = 7 + s[j - 2] * 2,
                        y0 = 7 + s[j - 1] * 2,
                        dx = s[j] * 2 + 7 - x0,
                        dy = s[j + 1] * 2 + 7 - y0;
                    for (int y = y0 + Math.Min(0, dy) - 4; y <= y0 + Math.Max(0, dy) + 4; y++)
                    for (int x = x0 + Math.Min(0, dx) - 4; x <= x0 + Math.Max(0, dx) + 4; x++)
                    {
                        float t = Math.Clamp(
                            ((x - x0) * dx + (y - y0) * dy) / (float)(dx * dx + dy * dy),
                            0,
                            1
                        );
                        float u = x - x0 - t * dx,
                            v = y - y0 - t * dy;
                        int k = (Height - 1 - y + row * Height) * Width + i * Cell + x;
                        alpha[k] = Math.Max(
                            alpha[k],
                            (byte)(255 * Math.Clamp(radius + .5f - MathF.Sqrt(u * u + v * v), 0, 1))
                        );
                    }
                }
            }
            return alpha;
        }
    }

    public static int Bearing(int degrees) => ((degrees % 360) + 360) % 360;

    static readonly string[] degreesText = new string[360],
        counts = new string[512],
        padded = new string[10];

    public static string Heading(int value)
    {
        int i = Bearing(value);
        return degreesText[i] ??= i.ToString("000") + "°";
    }

    public static string CountText(int value, bool pad = false)
    {
        if ((uint)value >= counts.Length)
            return value.ToString();
        if (pad && value < 10)
            return padded[value] ??= value.ToString("00");
        return counts[value] ??= value.ToString();
    }

    public const float KillLife = 2.02f;

    public static int Chain(int prior, float gap) => gap >= 0 && gap < KillLife ? prior + 1 : 1;

    public static float Open(float v)
    {
        float t = 1 - Math.Clamp(v, 0f, 1f);
        return 1 - t * t * t;
    }

    public static bool Skull(float x, float y)
    {
        x = Math.Abs(x);
        if (y < -15 || y > 14)
            return false;
        if (y < -6)
        {
            float t = MathF.Sqrt((y + 15) / 9);
            if (x > 26 * t - 12 * t * t)
                return false;
        }
        else if (y > 7)
        {
            if (x > 7 - (y - 7) / 7 || y >= 10 && x > 1 && x < 3)
                return false;
        }
        else if (y > 6)
        {
            if (x > 11 - 4 * (y - 6))
                return false;
        }
        else if (x > 14 - Math.Max(0, y - 1) * .6f)
            return false;
        if (y >= 2 && y <= 7 && x < .4f * (y - 2))
            return false;
        if (
            y >= -4
            && y <= 3
            && x >= (y < -1 ? 3 + (-1 - y) * 8 / 3 : 3 + (y + 1) / 4)
            && x <= 11 - Math.Max(0, y - 1)
        )
            return false;
        return true;
    }

    public const float PreviewGap = .79f;
    public const float BurstGap = .095f;

    public static int PreviewKind(int sample, int step) =>
        sample == 10 ? 0
        : sample == 9 ? (step == 1 ? 7 : 6)
        : sample;

    public static int PreviewStep(int sample, float elapsed) =>
        sample == 10 ? Math.Clamp((int)(elapsed / BurstGap), 0, 7)
        : sample == 9 ? Math.Clamp((int)(elapsed / PreviewGap), 0, 2)
        : 0;

    public static int Cue(int kind) =>
        kind >= 6 ? 3
        : kind == 3 ? 2
        : kind == 5 ? 1
        : 0;

    public static bool Project(
        float cx,
        float cy,
        float cw,
        float width,
        float height,
        out float x,
        out float y
    )
    {
        x = y = 0;
        if (!(cw > 0 && Math.Abs(cx) < cw && Math.Abs(cy) < cw))
            return false;
        x = (1 + cx / cw) * .5f * width;
        y = (1 - cy / cw) * .5f * height;
        return true;
    }

    public static bool VisibleRate(int id, int value, int cap, float rate) =>
        float.IsFinite(rate)
        && Math.Abs(rate) >= .005f
        && (rate < 0 ? value > 0 : id == 0 || value < cap);

    public static int StatusIndex(string name) =>
        name switch
        {
            "HeavyBleeding" => 0,
            "LightBleeding" or "Bleeding" => 1,
            "Intoxication" or "LethalIntoxication" => 2,
            "Fracture" => 3,
            "Dehydration" => 4,
            "Exhaustion" => 5,
            "Pain" or "MusclePain" or "SevereMusclePain" or "MildMusclePain" => 6,
            "Tremor" => 7,
            "Contusion" => 8,
            "PainKiller" or "PerkPainKillerEffect" => 9,
            "Regeneration"
            or "FullHealthRegenerationEffect"
            or "PerkHealthRegenerationEffect"
            or "ScavRegeneration" => 10,
            "Stimulator" => 11,
            _ => -1,
        };

    public static float Offset(float heading, float target) =>
        ((target - heading) % 360 + 540) % 360 - 180;

    public static bool ShowShot(
        string local,
        string shooter,
        bool ai,
        bool self,
        bool bullet,
        bool result
    ) => !string.IsNullOrEmpty(local) && local == shooter && ai && !self && bullet && result;

    public static bool Squad(string mine, string other, bool ai, bool self) =>
        !ai && !self && !string.IsNullOrWhiteSpace(mine) && mine != "0" && mine == other;

    public const int DefaultScale = 85;

    public static (float x, float y, float scale) SquadLayout(float left, float height) =>
        (Math.Max(0, left - 8.75f), Math.Max(193.5f, height * 344 / 1440), 0.85f);

    public static float PreviewTrackX(float origin, float height, int line, int lines) =>
        origin + .3f * height * (1 - (line + .5f) / lines);

    public static (float top, float row, float gap) VitalLayout(
        float top,
        float bottom,
        float screen,
        float margin,
        float offset
    )
    {
        if (
            !(top > screen * .45f && bottom <= screen && bottom - top >= 117 && bottom - top <= 198)
        )
        {
            top = screen - 184;
            bottom = screen - 30;
        }
        float height = bottom - top,
            gap = height * .036f;
        return (
            Math.Clamp(top + (18 - margin) + offset, 0, screen - height),
            (height - gap * 3) / 4,
            gap
        );
    }

    // One independent timeline per bar. Reading twice in one frame is idempotent.
    public struct VitalMotion
    {
        int maximum;
        float last,
            start,
            from,
            target,
            duration,
            trail,
            hitAt;

        static float Ease(float t)
        {
            t = Math.Clamp(t, 0, 1);
            return t * t * (3 - 2 * t);
        }

        float Level(float time) =>
            duration <= 0 ? target : from + (target - from) * Ease((time - start) / duration);

        float Damage(float time, float level) =>
            Math.Max(0, trail - level) * (1 - Ease((time - hitAt - .14f) / .46f));

        public (float fill, float glow, float loss) Sample(
            int value,
            int limit,
            bool health,
            float time
        )
        {
            float next = Ratio(value, limit);
            if (maximum != limit || limit <= 0 || time < last || time - last > 1f)
            {
                maximum = limit;
                last = start = time;
                target = from = next;
                trail = duration = 0;
                return (next, 0, 0);
            }
            last = time;
            float level = Level(time);
            if (next != target)
            {
                bool down = next < target;
                if (health && down)
                {
                    trail = Math.Max(level + Damage(time, level), target);
                    hitAt = time;
                    level = next;
                    duration = 0;
                }
                else
                {
                    // Do not continue moving up if a recovery is interrupted by consumption.
                    if (down)
                        level = Math.Max(level, next);
                    duration = down ? 0.32f : .7f;
                }
                start = time;
                from = level;
                target = next;
            }
            float glow =
                target > from ? (level - from) * (1 - Ease((time - start - .4f) / .3f)) : 0;
            return (level, glow, health ? Damage(time, level) : 0);
        }
    }

    public static int EncodeAxis(float pos, float available) =>
        available <= 0 ? 0 : (int)Math.Round(Math.Clamp(pos / available, 0, 1) * 10000);

    public static float DecodeAxis(int anchor, float available, float fallback) =>
        Math.Max(0, anchor < 0 ? Math.Min(available, fallback) : available * (anchor / 10000f));

    public static int WeightCuts(
        float[] result,
        float max,
        float baseStart,
        float sprintStart,
        float sprintEnd,
        float walkStart,
        float walkEnd,
        float slowStart,
        float slowEnd
    )
    {
        if (!float.IsFinite(max) || max <= 0)
            return 0;
        int n = 0;
        void Add(float kg)
        {
            if (!float.IsFinite(kg) || kg <= 0 || kg >= max)
                return;
            int j = n;
            while (j > 0 && result[j - 1] > kg)
            {
                result[j] = result[j - 1];
                j--;
            }
            result[j] = kg;
            n++;
        }
        Add(baseStart);
        Add(sprintStart);
        Add(sprintEnd);
        Add(walkStart);
        Add(walkEnd);
        Add(slowStart);
        Add(slowEnd);
        int count = 0;
        for (int i = 0; i < n; i++)
        {
            float v = result[i] / max;
            if (v >= .018f && v <= .982f && (count == 0 || v - result[count - 1] >= .018f))
                result[count++] = v;
        }
        return count;
    }

    public static float Ratio(int current, int max) =>
        max <= 0 ? 0 : Math.Clamp((float)current / max, 0, 1);
}

static partial class Hud
{
    internal static bool HasPlayer => local != null;
    static bool patched,
        broken,
        drawFailed;
    static GameWorld world;
    static Player me;
    static string local;
    static float next,
        scan,
        now;
    static bool hitWarning;

    static RectTransform stance,
        stanceHead,
        feetBar,
        handsBar;

    static void ReadStance(BattleStancePanel panel)
    {
        stance = panel.GetComponent<RectTransform>();
        feetBar = panel._sprintFillImage?.rectTransform;
        handsBar = panel._handsFillImage?.rectTransform;
        stanceHead = null;
        // Use the tallest pose slot so crouching does not move the entire HUD.
        var slots = panel._battleStances;
        float highest = float.MinValue;
        if (slots == null)
            return;
        for (int i = 0; i < slots.Count; i++)
        {
            var obj = slots[i]?.StanceObject;
            if (!obj)
                continue;
            var rt = obj.GetComponent<RectTransform>();
            if (!rt || rt.rect.height < 1)
                continue;
            float top = rt.TransformPoint(new Vector3(0, rt.rect.yMax, 0)).y;
            if (top > highest)
            {
                highest = top;
                stanceHead = rt;
            }
        }
    }

    static float LowerEdge(RectTransform bar, float k, float height)
    {
        if (!bar)
            return 0;
        return height - bar.TransformPoint(new Vector3(0, bar.rect.yMin, 0)).y / k;
    }

    static bool chamberBonus;
    static HudRules.BonusDisplay bonusDisplay;
    static HudRules.ChamberCycle cycle;

    static bool ConfirmChamber(Player.FirearmController fc, Ammo liveRound, bool manual)
    {
        bool loading = false;
        if (liveRound != null && !chamberBonus && fc != null)
        {
            try
            {
                loading = fc.IsInReloadOperation();
            }
            catch (Exception e)
            {
                WarnMotion(e);
                loading = true;
            }
        }
        return cycle.Read(liveRound?.Pointer ?? IntPtr.Zero, loading, manual);
    }

    static int hp,
        max,
        food,
        water,
        rounds,
        capacity,
        bearing;
    static string gun = "",
        ammo = "",
        fire = "";
    static bool emptyAmmo;
    static HudRules.GrenadeCarry carry;

    static readonly GUIStyle[] styles = new GUIStyle[32];
    const int White = 0xeeeadd,
        Khaki = 0xc4b89b,
        Olive = 0xb3bc94;
    static int maxFood,
        maxWater;
    static float hpRate,
        foodRate,
        waterRate;

    internal static void Preview()
    {
        if (Plugin.vitalStyle.Value == VitalStyle.Standard)
        {
            BarStack(47, 183, 45, 7, true);
            WeightBar(47, 339, 45, true);
            GUI.color = Color.white;
            return;
        }
        float step = Plugin.vitalStyle.Value == VitalStyle.Compact ? 46 : 58;
        Vital(0, 45, 190, 394, 440, 1.2f, 0xbde45e);
        Vital(1, 45, 190 + step, 72, 100, -3.75f, 0xffd47c);
        Vital(2, 45, 190 + 2 * step, 34, 100, -3.16f, 0x65d7ff);
        WeightBar(45, 190 + 3 * step, 42, true);
        GUI.color = Color.white;
    }

    static Sprite nativeUp,
        nativeDown;

    static void BindNativePanels(Player player)
    {
        if (now < scan)
            return;
        scan = now + 1;
        bool needsStance = Plugin.mode.Value == HudMode.Full && !stance;
        if (!needsStance && weightPanel && nativeUp && nativeDown)
            return;
        try
        {
            if (!CommonUI.Instantiated)
                return;
            var ui = CommonUI.Instance;
            if (!ui)
                return;
            if (needsStance)
            {
                var battle = ui.EftBattleUIScreen;
                var panel = battle ? battle._battleStancePanel : null;
                if (panel && panel._player == player)
                    ReadStance(panel);
            }
            if (weightPanel && nativeUp && nativeDown)
                return;
            var inventory = ui.InventoryScreen;
            var items = inventory ? inventory._itemsPanel : null;
            var health = items ? items._healthParametersPanel : null;
            if (!health)
                return;
            if (!weightPanel && health._weight)
            {
                weightPanel = health._weight;
                nextPalette = 0;
            }
            if (!nativeUp || !nativeDown)
            {
                var arrows = health._overallHealth;
                if (!arrows || !arrows._upBuffArrow || !arrows._downBuffArrow)
                    arrows = health._energy;
                if (arrows && arrows._upBuffArrow && arrows._downBuffArrow)
                {
                    nativeUp = arrows._upBuffArrow.sprite;
                    nativeDown = arrows._downBuffArrow.sprite;
                }
            }
        }
        catch (Exception e)
        {
            scan = now + 10;
            if (!arrowError)
                Debug.LogWarning("[Resonance HUD] native panels unavailable: " + e.Message);
            arrowError = true;
        }
    }

    static bool arrowError;

    static bool NativeArrow(float x, float y, float size, bool up)
    {
        try
        {
            var sprite = up ? nativeUp : nativeDown;
            if (!sprite || !sprite.texture)
                return false;
            var tex = sprite.texture;
            var src = sprite.textureRect;
            if (src.width <= 0 || src.height <= 0)
                return false;
            float scale = size / Math.Max(src.width, src.height);
            float w = src.width * scale,
                h = src.height * scale;
            var uv = new Rect(
                src.x / tex.width,
                src.y / tex.height,
                src.width / tex.width,
                src.height / tex.height
            );
            if (!up && nativeUp == nativeDown)
            {
                uv.y += uv.height;
                uv.height = -uv.height;
            }
            GUI.DrawTextureWithTexCoords(
                new Rect(x + (size - w) / 2, y + (size - h) / 2, w, h),
                tex,
                uv
            );
            return true;
        }
        catch (Exception e)
        {
            nativeUp = nativeDown = null;
            scan = Time.unscaledTime + 15;
            if (!arrowError)
                Debug.LogWarning("[Resonance HUD] fallback arrows " + e.Message);
            arrowError = true;
            return false;
        }
    }

    static readonly float[] cuts = new float[7],
        demoCuts =  { 25f / 78, 48f / 78, 60f / 78 };
    static int cutCount,
        weightColor;
    static float weightKg,
        weightMax,
        nextPalette;
    static EFT.UI.Health.HealthParameterPanel weightPanel;
    static int normalWeight = 0xe4e6dd,
        amberWeight = 0xf6c44f,
        redWeight = 0xf36c56;
    static bool weightError;
    static Texture2D kettlebell;

    static int Rgb(Color c) =>
        Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255) << 16
        | Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255) << 8
        | Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255);

    static void ReadWeight(Player p)
    {
        weightMax = 0;
        try
        {
            var phys = p.Physical;
            var inv = p.Inventory;
            if (phys == null || inv == null)
                return;
            var b = phys.BaseOverweightLimits;
            if (!float.IsFinite(b.y) || b.y <= 0)
                return;
            float kg =
                p.Skills?.StrengthBuffElite?.Value == true
                    ? inv.TotalWeightEliteSkill.Value
                    : inv.TotalWeight.Value;
            if (!float.IsFinite(kg) || kg < 0)
                return;
            loadTier = 0;
            var sp = phys.SprintOverweightLimits;
            var walk = phys.WalkOverweightLimits;
            var slow = phys.WalkSpeedOverweightLimits;
            loadTier = HudRules.LoadTier(
                phys.IsEncumbered || kg > b.x,
                phys.EncumberDisabled,
                kg,
                slow.x,
                slow.y,
                b.y
            );
            cutCount = HudRules.WeightCuts(
                cuts,
                b.y,
                b.x,
                sp.x,
                sp.y,
                walk.x,
                walk.y,
                slow.x,
                slow.y
            );
            weightKg = kg;
            weightMax = b.y;
            // Use the already modified limits, including gear, skills and other mods.
            weightColor = normalWeight;
            if (now >= nextPalette)
            {
                nextPalette = now + 10;
                if (weightPanel)
                {
                    var a = weightPanel._warningColor;
                    var z = weightPanel._alternativeWarningColor;
                    if (Rgb(a) != 0 && Rgb(z) != 0 && Rgb(a) != Rgb(z))
                    {
                        bool red = a.r - a.g > z.r - z.g;
                        amberWeight = Rgb(red ? z : a);
                        redWeight = Rgb(red ? a : z);
                    }
                    var plain = weightPanel._defaultColor;
                    if (plain.grayscale > .3f)
                        normalWeight = Rgb(plain);
                }
            }
            weightColor =
                phys.EncumberDisabled ? normalWeight
                : kg >= b.y || phys.Overweight >= 1 ? redWeight
                : phys.IsEncumbered || kg > b.x ? amberWeight
                : normalWeight;
            if (
                weightPanel
                && weightPanel.isActiveAndEnabled
                && Math.Abs(weightPanel._cachedCurrentValue - kg) < .06f
                && weightPanel._currentValue
            )
                weightColor = Rgb(weightPanel._currentValue.color);
        }
        catch (Exception e)
        {
            if (!weightError)
                Debug.LogWarning("[Resonance HUD] weight " + e.Message);
            weightError = true;
        }
    }

    static Color Symbol(int rgb, float alpha = 1) =>
        ((rgb >> 16) * 299 + (rgb >> 8 & 255) * 587 + (rgb & 255) * 114) < 108000
            ? new Color(0.98f, 0.99f, 1, alpha)
            : new Color(0.03f, 0.06f, 0.075f, alpha);

    static void DrawDown(float x, float y, int tint)
    {
        GUI.color = new Color(0.02f, 0.05f, 0.07f, 0.8f);
        if (!NativeArrow(x - 5, y - 4, 10, false))
            GUI.DrawTexture(new Rect(x - 5, y - 4, 10, 10), Icon(7));
        GUI.color = new Color((tint >> 16) / 255f, (tint >> 8 & 255) / 255f, (tint & 255) / 255f);
        if (!NativeArrow(x - 5, y - 5, 10, false))
            GUI.DrawTexture(new Rect(x - 5, y - 5, 10, 10), Icon(7));
    }

    static void WeightBar(float x, float y, float h, bool demo)
    {
        if (!demo && weightMax <= 0)
            return;
        float kg = demo ? 37.6f : weightKg,
            cap = demo ? 78 : weightMax;
        int tone = demo ? amberWeight : weightColor;
        tone = Tint(
            tone == redWeight ? Shade.Critical
                : tone == amberWeight ? Shade.Heavy
                : Shade.Weight,
            tone
        );
        var marks = demo ? demoCuts : cuts;
        int n = demo ? marks.Length : cutCount;
        float start = h * .96f,
            span = BarWidth - start - 5,
            th = h * .226f,
            ty = y + h - th;

        if (!kettlebell)
        {
            kettlebell = new Texture2D(96, 96, TextureFormat.RGBA32, true);
            var pixels = new Color[96 * 96];
            for (int j = 0; j < 96; j++)
            for (int i = 0; i < 96; i++)
            {
                float u = Math.Abs(i - 47.5f),
                    v = j - 70;
                float d = u * u + v * v;
                pixels[j * 96 + i] = new Color(
                    1,
                    1,
                    1,
                    (j >= 8 && j <= 59 && u <= 41 - j * .19f) || (d < 289 && d > 64) ? 1 : 0
                );
            }
            kettlebell.SetPixels(pixels);
            kettlebell.Apply(true, true);
        }
        bool classic = Plugin.vitalStyle.Value != VitalStyle.Standard;
        var ink = new Color((tone >> 16) / 255f, (tone >> 8 & 255) / 255f, (tone & 255) / 255f);
        if (classic)
        {
            bool compact = Plugin.vitalStyle.Value == VitalStyle.Compact;
            float side = compact ? 25 : 32;
            start = compact ? 39 : 48;
            span = BarWidth - start - 5;
            th = 4;
            ty = y + h - th;
            var r = new Rect(x + 8, y + (h - side) * .5f, side, side);
            GUI.color = new Color(0.02f, 0.05f, 0.07f, 0.8f);
            for (int j = 0; j < 4; j++)
                GUI.DrawTexture(
                    new Rect(
                        r.x
                            + (
                                j == 0 ? -1
                                : j == 1 ? 1
                                : 0
                            ),
                        r.y
                            + (
                                j == 2 ? -1
                                : j == 3 ? 1
                                : 0
                            ),
                        side,
                        side
                    ),
                    kettlebell
                );
            GUI.color = ink;
            GUI.DrawTexture(r, kettlebell);
        }
        else
        {
            Box(x, y, start + .3f, h, tone);
            GUI.color = Symbol(tone);
            GUI.DrawTexture(
                new Rect(x + start * .1f, y + h * .1f, start * .8f, h * .8f),
                kettlebell
            );
        }
        float fill = Mathf.Clamp01(kg / cap) * span;
        for (int j = 0; j <= n; j++)
        {
            float a = j == 0 ? 0 : marks[j - 1] * span + 1.1f,
                b = j == n ? span : marks[j] * span - 1.1f;
            float width = Mathf.Clamp(fill - a, 0, b - a);
            Box(x + start + a, ty, b - a, th, 0x849fa4, 0.45f);
            if (width > 0)
            {
                Box(x + start + a, ty, width, th, tone);
            }
            if (!classic)
                SatinTrack(x + start + a, ty, b - a, th);
        }
        Box(x + BarWidth - 3, ty, 1.5f, th, 0xeff7f9, 0.72f);
        if (!classic)
            SatinTab(x, y, h, true);
        float mid = y + (h - th) * .5f;
        int level = demo ? 1 : loadTier;
        if (level > 0)
        {
            float px = x + BarWidth - 33;
            int warning = Tint(
                level == 3 ? Shade.Critical : Shade.Heavy,
                level == 3 ? redWeight
                    : level == 2 ? 0xff9953
                    : amberWeight
            );
            GUI.color = new Color(0.03f, 0.05f, 0.07f, 0.8f);
            GUI.DrawTexture(new Rect(px + 1, mid - 9, 20, 20), Icon(1));
            GUI.color = new Color(
                (warning >> 16) / 255f,
                (warning >> 8 & 255) / 255f,
                (warning & 255) / 255f
            );
            GUI.DrawTexture(new Rect(px, mid - 10, 20, 20), Icon(1));
            for (int j = 0; j < level; j++)
                DrawDown(px + 23, mid + (j - (level - 1) * .5f) * 6, warning);
        }
        var weight = demo ? previewWeight : liveWeight;
        if (weight.kg != kg || weight.cap != cap)
        {
            weight.digits.Update(
                kg.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
            );
            weight.limit.Update(
                "/ "
                    + cap.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                    + " kg"
            );
            weight.width = weight.digits.Width(22);
            weight.kg = kg;
            weight.cap = cap;
        }
        float left = x + (classic ? start : h * 1.2f + 5);
        BarLabel(left, mid, weight.width + 4, weight.digits, 22, classic ? ink : Color.white);
        BarLabel(
            left + weight.width + 4,
            mid + 2,
            Math.Max(1, BarWidth - (left - x) - weight.width - 4 - (level > 0 ? 36 : 0)),
            weight.limit,
            15,
            new Color(0.85f, 0.88f, 0.89f)
        );
    }

    sealed class BarField
    {
        public string content;
        float units;

        public void Update(string text)
        {
            content = text;
            units = 0;
            foreach (char c in text)
                units += HudRules.Numerals.Step(c);
        }

        public float Width(int size) => units * size;
    }

    static Texture2D barAtlas;

    static void BarLabel(float pos, float center, float width, BarField field, int size, Color ink)
    {
        if (width <= 0 || string.IsNullOrEmpty(field.content))
            return;
        const int w = HudRules.Numerals.Width,
            h = HudRules.Numerals.Height;
        if (!barAtlas)
        {
            var a = LocalDigits.TryBake();
            Debug.Log("[Resonance HUD] digits " + (a == null ? "fallback" : "DIN Next LT Pro"));
            a ??= HudRules.Numerals.Bake();
            var pixels = new Color32[a.Length];
            for (int i = 0; i < a.Length; i++)
            {
                byte shade =
                    i + w < a.Length && i % 40 > 0 && i / w % h < h - 1 ? a[i + w - 1] : (byte)0;
                int alpha = a[i] + shade * (255 - a[i]) / 320;
                byte v = alpha > 0 ? (byte)(255 * a[i] / alpha) : (byte)0;
                pixels[i] = new Color32(v, v, v, (byte)alpha);
            }
            barAtlas = new Texture2D(w, h * 2, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            barAtlas.SetPixels32(pixels);
            barAtlas.Apply(true, true);
        }
        GUI.color = ink;
        float scale = Math.Min(1, width / field.Width(size)) * size;
        float x = pos - .1f * scale,
            y = center - .5f * scale;
        foreach (char c in field.content)
        {
            int index = HudRules.Numerals.Symbols.IndexOf(c);
            if (index >= 0 && index < 15)
                GUI.DrawTextureWithTexCoords(
                    new Rect(x, y, scale * 40 / 44, scale * 56 / 44),
                    barAtlas,
                    new Rect(index / 16f, size >= 18 ? 0.5f : 0, 1 / 16f, 0.5f)
                );
            x += HudRules.Numerals.Step(c) * scale;
        }
    }

    sealed class WeightText
    {
        public float kg = -1,
            cap,
            width;
        public readonly BarField digits = new(),
            limit = new();
    }

    static readonly WeightText liveWeight = new(),
        previewWeight = new();
    const float BarWidth = 222;

    // Cached satin overlays. Leave the lower-right join open to the fill rail.
    static readonly Texture2D[] satin = new Texture2D[3];

    static Texture2D Satin(int kind)
    {
        if (satin[kind])
            return satin[kind];
        bool rail = kind == 2;
        int w = rail ? 1
            : kind == 0 ? 180
            : 144,
            h = rail ? 34 : 150;
        var pixels = new Color[w * h];
        for (int j = 0; j < h; j++)
        {
            float v = (j + .5f) / h;
            float light = .046f - .085f * v + .032f * Mathf.Clamp01(1 - Math.Abs(v - .77f) * 13);
            for (int i = 0; i < w; i++)
            {
                float edge = Math.Min(j, h - 1 - j);
                if (!rail)
                {
                    float side = w - i - .5f - (kind == 0 ? 0.3f * (j + .5f) : 0);
                    if (v < .774f && side < 0)
                        continue;
                    edge = Math.Min(edge, i);
                    if (v < .774f)
                        edge = Math.Min(edge, side);
                    else if (side < 0)
                        continue;
                }
                pixels[(h - 1 - j) * w + i] =
                    edge < 1 ? new Color(0.04f, 0.08f, 0.11f, 0.48f)
                    : edge < 2.5f
                        ? new Color(
                            0.91f,
                            0.96f,
                            1,
                            rail
                                ? 0.38f
                                : .24f
                                    + .25f * (1 - v)
                                    + .13f * Mathf.Clamp01(1 - Math.Abs(v - .77f) * 14)
                        )
                    : light > 0 ? new Color(1, 1, 1, light)
                    : new Color(0, 0, 0, -light);
            }
        }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
        };
        tex.SetPixels(pixels);
        tex.Apply(true, true);
        return satin[kind] = tex;
    }

    static void SatinTab(float x, float y, float h, bool square)
    {
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(x, y, h * (square ? 0.96f : 1.2f), h), Satin(square ? 1 : 0));
    }

    static void SatinTrack(float x, float y, float w, float h)
    {
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(x, y, w, h), Satin(2));
    }

    static Texture2D tabMask;

    static Texture2D SlantedTab()
    {
        if (tabMask)
            return tabMask;
        const int w = 192,
            h = 128;
        var pixels = new Color[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            pixels[y * w + x] = new Color(1, 1, 1, Mathf.Clamp01(w - x - (h - 1 - y) * .38f));
        tabMask = new Texture2D(w, h, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
        };
        tabMask.SetPixels(pixels);
        tabMask.Apply(true, true);
        return tabMask;
    }

    sealed class BarText
    {
        public int value = int.MinValue,
            limit = int.MinValue;
        public float rate = float.NaN;
        public readonly BarField digits = new(),
            cap = new(),
            delta = new();
        public float digitsWidth,
            capWidth,
            deltaWidth;
        public int deltaSize;
    }

    static readonly BarText[] barText = { new(), new(), new() };
    static readonly BarText[] previewText = { new(), new(), new() };
    static readonly HudRules.VitalMotion[] liveMotion = new HudRules.VitalMotion[3],
        previewMotion = new HudRules.VitalMotion[3];

    static void BarStack(float x, float y, float h, float gap, bool demo)
    {
        float pitch = h + gap;
        float phase = Time.unscaledTime % 5;
        bool hurt = phase >= 1 && phase < 2.6f,
            drink = phase >= 2.6f;
        VitalBar(
            0,
            x,
            y,
            h,
            demo ? (hurt ? 292 : 394) : hp,
            demo ? 440 : max,
            demo ? 1.2f : hpRate,
            0xbde45e,
            demo,
            true
        );
        VitalBar(
            1,
            x,
            y + pitch,
            h,
            demo ? (drink ? 94 : 72) : food,
            demo ? 100 : maxFood,
            demo ? (drink ? 2.2f : -3.75f) : foodRate,
            0xffc454,
            demo,
            true
        );
        VitalBar(
            2,
            x,
            y + 2 * pitch,
            h,
            demo ? (drink ? 84 : 34) : water,
            demo ? 100 : maxWater,
            demo ? (drink ? 4.5f : -3.16f) : waterRate,
            0x65d7ff,
            demo,
            true
        );
    }

    static void VitalBar(
        int id,
        float x,
        float y,
        float h,
        int current,
        int limit,
        float rate,
        int tint,
        bool demo,
        bool localPreview = false
    )
    {
        tint = Tint((Shade)id, tint);
        var motion = (demo ? previewMotion : liveMotion)[id]
            .Sample(current, limit, id == 0, Time.unscaledTime);
        float pct = motion.fill;
        float tab = h * 1.2f,
            left = x + tab + 5,
            right = x + BarWidth - 6;
        var accent = new Color(
            (tint >> 16) / 255f,
            (tint >> 8 & 255) / 255f,
            (tint & 255) / 255f,
            1
        );

        GUI.color = accent;
        GUI.DrawTexture(new Rect(x, y, tab, h), SlantedTab());
        float size = Mathf.Min(31, h * .72f),
            ix = x + tab * .43f - size / 2,
            iy = y + (h - size) / 2;
        var icon = Icon(id);
        GUI.color = Symbol(tint, Plugin.fullVitals.Value ? 1 : .35f);
        GUI.DrawTexture(new Rect(ix, iy, size, size), icon);
        if (!Plugin.fullVitals.Value && pct > 0)
        {
            GUI.color = Symbol(tint);
            GUI.DrawTextureWithTexCoords(
                new Rect(ix, iy + size * (1 - pct), size, size * pct),
                icon,
                new Rect(0, 0, 1, pct)
            );
        }
        float th = h * .226f,
            trackY = y + h - th,
            trackX = x + tab * .74f;
        float span = right - trackX;
        var original = GUI.matrix;
        try
        {
            // A window origin is included in IMGUI shear. Draw the settings sample
            // directly in local coordinates so its rails stay attached at any window Y.

            if (!localPreview)
            {
                var skew = Matrix4x4.identity;
                skew.m01 = -.3f;
                skew.m03 = trackX + .3f * th;
                skew.m13 = trackY;
                GUI.matrix = original * skew;
            }
            int lines = localPreview ? Mathf.CeilToInt(th) : 1;
            for (int line = 0; line < lines; line++)
            {
                float dx = localPreview ? HudRules.PreviewTrackX(trackX, th, line, lines) : 0;
                float dy = localPreview ? trackY + line * th / lines : 0;
                float height = th / lines;
                for (int j = 0; j < 2; j++)
                {
                    float a = j == 0 ? 0 : span * .5f + 1.2f,
                        b = j == 0 ? span * .5f - 1.2f : span;
                    Box(dx + a, dy, b - a, height, 0x849fa4, 0.45f);
                    float edge = Mathf.Clamp(span * pct, a, b);
                    if (edge > a)
                        Box(dx + a, dy, edge - a, height, tint);
                    if (localPreview)
                    {
                        GUI.color = Color.white;
                        GUI.DrawTextureWithTexCoords(
                            new Rect(dx + a, dy, b - a, height),
                            Satin(2),
                            new Rect(0, 1 - (line + 1f) / lines, 1, 1f / lines)
                        );
                    }
                    else
                        SatinTrack(a, 0, b - a, th);
                    float glowStart = Mathf.Clamp(span * (pct - motion.glow), a, edge);
                    float lossEnd = Mathf.Clamp(span * (pct + motion.loss), edge, b);
                    if (edge > glowStart)
                        Box(dx + glowStart, dy, edge - glowStart, height, White, 0.43f);
                    if (lossEnd > edge)
                        Box(dx + edge, dy, lossEnd - edge, height, White, 0.85f);
                }
                Box(dx + span + 1.6f, dy, 1.4f, height, 0xeff7f9, 0.72f);
            }
        }
        finally
        {
            GUI.matrix = original;
        }
        float mid = y + (h - th) * .5f;
        SatinTab(x, y, h, false);
        var large = current >= 1000 ? 19 : 22;
        var small = limit >= 1000 ? 13 : 15;
        var cache = (demo ? previewText : barText)[id];
        if (cache.value != current || cache.limit != limit)
        {
            cache.digits.Update(HudRules.CountText(current));
            cache.cap.Update("/ " + HudRules.CountText(limit));
            cache.digitsWidth = cache.digits.Width(large);
            cache.capWidth = cache.cap.Width(small);
            cache.value = current;
            cache.limit = limit;
            cache.rate = float.NaN;
        }
        float split = left + cache.digitsWidth + 4;
        BarLabel(left, mid, split - left, cache.digits, large, Color.white);
        BarLabel(split, mid + 2, 57, cache.cap, small, new Color(0.81f, 0.85f, 0.86f));
        if (!HudRules.VisibleRate(id, current, limit, rate))
            return;
        var tone = Ink(
            rate > 0 ? Shade.Gain : Shade.Loss,
            rate > 0 ? new Color(0.5f, 1, 0.77f) : new Color(1, 0.55f, 0.46f)
        );
        if (cache.rate != rate)
        {
            cache.delta.Update(
                Math.Abs(rate).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
            );

            cache.deltaSize = 15;
            cache.deltaWidth = cache.delta.Width(15) + 2;
            if (cache.deltaWidth + 17 > right - split - cache.capWidth)
            {
                cache.deltaSize = 12;
                cache.deltaWidth = cache.delta.Width(12) + 2;
            }
            cache.rate = rate;
        }
        float arrow = right - cache.deltaWidth - 15;
        if (arrow < split + cache.capWidth + 2)
            return;
        GUI.color = tone;
        if (!NativeArrow(arrow, mid - 6, 13, rate > 0))
            GUI.DrawTexture(new Rect(arrow, mid - 6, 13, 13), Icon(rate > 0 ? 5 : 6));
        BarLabel(
            right - cache.deltaWidth,
            mid,
            cache.deltaWidth,
            cache.delta,
            cache.deltaSize,
            tone
        );
    }

    static readonly BarText[] alternateText = { new(), new(), new() };

    static void Vital(int icon, float x, float y, int value, int limit, float rate, int color)
    {
        color = Tint((Shade)icon, color);
        var style = Plugin.vitalStyle.Value;
        bool compact = style == VitalStyle.Compact;
        float size = compact ? 25 : 32;
        Gauge(
            icon,
            x + 8,
            y + (compact ? 12 : 14),
            size,
            size,
            Plugin.fullVitals.Value ? 1f : HudRules.Ratio(value, limit),
            color
        );
        if (style == VitalStyle.Icons)
            return;
        float left = x + (compact ? 39 : 48);
        int font = compact ? 21 : 27;
        var cached = alternateText[icon];
        if (cached.value != value)
        {
            cached.digits.Update(HudRules.CountText(value));
            cached.value = value;
        }
        if (cached.limit != limit)
        {
            cached.cap.Update("/" + HudRules.CountText(limit));
            cached.limit = limit;
        }
        float right = left + cached.digits.Width(font) + 3;
        BarLabel(
            left,
            y + (compact ? 24 : 29),
            88,
            cached.digits,
            font,
            new Color((color >> 16) / 255f, (color >> 8 & 255) / 255f, (color & 255) / 255f)
        );
        BarLabel(
            right,
            y + (compact ? 29 : 36),
            76,
            cached.cap,
            compact ? 14 : 17,
            new Color(0.835f, 0.875f, 0.882f)
        );
        if (!(Mathf.Abs(rate) >= .005f) || float.IsInfinity(rate))
            return;
        int tone = Tint(rate > 0 ? Shade.Gain : Shade.Loss, rate > 0 ? 0x81f6bd : 0xff8c7d);
        float arrow = compact ? 12 : 15;
        GUI.color = new Color(
            (tone >> 16) / 255f,
            (tone >> 8 & 255) / 255f,
            (tone & 255) / 255f,
            1
        );
        if (!NativeArrow(right, y + 2, arrow, rate > 0))
            GUI.DrawTexture(new Rect(right, y + 2, arrow, arrow), Icon(rate > 0 ? 5 : 6));
        if (cached.rate != rate)
        {
            cached.delta.Update(
                Math.Abs(rate).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
            );
            cached.rate = rate;
        }
        BarLabel(
            right + arrow + 1,
            y + (compact ? 8 : 10),
            compact ? 72 : 86,
            cached.delta,
            compact ? 13 : 16,
            new Color((tone >> 16) / 255f, (tone >> 8 & 255) / 255f, (tone & 255) / 255f)
        );
    }

    static float nextInventory;
    static IntPtr lastWeapon;
    static bool inventoryWarned;
    static readonly System.Collections.Generic.List<(
        string id,
        int n,
        int cap,
        Magazine item,
        NativePicture pic
    )> reserves = new(),
        found = new(),
        previous = new();
    static float motionStart = -10;
    static string inserted;
    static readonly System.Collections.Generic.HashSet<string> quickIds = new();
    static bool compareFailed,
        selectorFailed;
    static float emptySince = -1;

    static int NativeCompare(Magazine a, Magazine b) =>
        FirearmHandsInputTranslator.__c.__9._ReloadExternalMagazine_b__31_1(a, b);

    static void TrackInventory(bool reload)
    {
        // Stable insertion sort keeps the game's enumeration order for equivalent magazines.
        for (int i = 1; i < found.Count; i++)
        {
            var m = found[i];
            int j = i;
            while (j > 0)
            {
                var b = found[j - 1];
                bool quick = quickIds.Contains(m.id),
                    other = quickIds.Contains(b.id);
                int order = 0;
                if (quick && other && !compareFailed)
                {
                    try
                    {
                        order = NativeCompare(m.item, b.item);
                    }
                    catch (Exception e)
                    {
                        compareFailed = true;
                        Debug.LogWarning("[Resonance HUD] Reload priority fallback: " + e.Message);
                    }
                }
                if (HudRules.MagOrder(quick, other, order, m.n, b.n, m.cap, b.cap) >= 0)
                    break;
                found[j] = b;
                j--;
            }
            found[j] = m;
        }
        bool changed = reserves.Count != found.Count;
        for (int i = 0; !changed && i < found.Count; i++)
            changed = reserves[i].id != found[i].id;
        if (changed || reload)
        {
            previous.Clear();
            previous.AddRange(reserves);
            motionStart = previous.Count > 0 ? Time.unscaledTime : -10;
        }
        reserves.Clear();
        reserves.AddRange(found);
    }

    static string DisplayName(Item item, string fallback)
    {
        if (item == null)
            return fallback;
        string key = item.StringTemplateId + " ShortName";
        return HudRules.ItemLabel(key, key.Localized(), item.ShortName, fallback);
    }

    static void ReadInventory(Player p, Weapon weapon, Magazine mag)
    {
        string active = mag?.Id.ToString();
        if (lastWeapon == weapon.Pointer && inserted == active && now < nextInventory)
            return;
        bool sameWeapon = lastWeapon == weapon.Pointer;
        if (!sameWeapon)
        {
            reserves.Clear();
            previous.Clear();
            motionStart = -10;
            emptySince = -1;
            inserted = null;
        }
        // During a reload the slot is briefly empty. Don't animate that intermediate snapshot.
        if (active == null && inserted != null)
        {
            if (emptySince < 0)
                emptySince = now;
            if (now - emptySince < 2.5f)
                return;
        }
        else
            emptySince = -1;
        bool reload = sameWeapon && active != null && inserted != active;
        lastWeapon = weapon.Pointer;
        nextInventory = now + .4f;
        found.Clear();
        quickIds.Clear();
        try
        {
            var slot = weapon.GetMagazineSlot();
            var equipment = p.Inventory?.Equipment;
            if (slot == null || equipment == null)
            {
                reserves.Clear();
                previous.Clear();
                inserted = null;
                return;
            }
            void AddSpare(Item candidate, bool quick)
            {
                var spare = candidate?.TryCast<Magazine>();
                if (spare == null || !slot.CheckCompatibility(spare))
                    return;
                string id = spare.Id.ToString();
                if (id == active)
                    return;
                if (quick)
                {
                    quickIds.Add(id);
                    return;
                }
                foreach (var seen in found)
                    if (seen.id == id)
                        return;
                NativePicture pic = null;
                foreach (var old in reserves)
                    if (old.id == id)
                    {
                        pic = old.pic;
                        break;
                    }
                found.Add((id, spare.Count, spare.MaxCount, spare, pic ?? new NativePicture()));
            }
            if (!selectorFailed && p.InventoryController != null)
            {
                try
                {
                    var choices = AmmoSelector.FindAmmoForWeapon(p.InventoryController, weapon);
                    if (choices != null)
                        foreach (var choice in choices)
                            AddSpare(choice, true);
                }
                catch (Exception e)
                {
                    selectorFailed = true;
                    Debug.LogWarning("[Resonance HUD] Ammo selector fallback: " + e.Message);
                }
            }
            // Selector supplies priority only. Membership requires a directly accessible grid.
            foreach (var root in equipment.Slots)
            {
                if (!HudRules.MagazineSource(root.ID))
                    continue;
                var grids = root.ContainedItem?.TryCast<CompoundItem>()?.Grids;
                if (grids == null)
                    continue;
                foreach (var grid in grids)
                foreach (var candidate in grid.Items)
                    AddSpare(candidate, false);
            }
            if (selectorFailed || quickIds.Count == 0)
                foreach (var m in found)
                    quickIds.Add(m.id);
            TrackInventory(reload);
            inserted = active;
        }
        catch (Exception ex)
        {
            previous.Clear();
            reserves.Clear();
            if (!inventoryWarned)
                Debug.LogWarning("[Resonance HUD] inventory " + ex);
            inventoryWarned = true;
        }
    }

    static readonly Texture2D[] icons = new Texture2D[8];
    static readonly Texture2D[] strokes = new Texture2D[3];

    static bool Inside(int id, float a, float b) =>
        id switch
        {
            0 => Math.Max(Math.Abs(a), Math.Abs(b)) < .82f
                && Math.Min(Math.Abs(a), Math.Abs(b)) < .26f,
            1 => b > 0
                ? (a > b * .55f - .74f && a < .52f * b + .16f && b < .84f)
                : (a > b * .48f - .16f && a < .74f + b * .6f && b > -.84f),
            2 => b < -.03f
                ? a * a + (b + .25f) * (b + .25f) < .34f
                : Math.Abs(a) < .54f * (0.88f - b) / .91f && b < .88f,
            _ => Math.Abs(a - .28f * (1 - b) * (1 - b) + .35f) < .45f,
        };

    static Texture2D Icon(int id)
    {
        if (icons[id])
            return icons[id];
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
        var rim = id < 3 ? new Texture2D(n, n, TextureFormat.RGBA32, true) : null;
        var ink = new Color[n * n];
        var bounds = rim ? new Color[n * n] : null;
        var circle = new Vector2[20];
        for (int i = 0; i < circle.Length; i++)
            circle[i] = new Vector2(Mathf.Cos(i * Mathf.PI / 10), Mathf.Sin(i * Mathf.PI / 10));
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float a = (x - 63.5f) / 61,
                b = (y - 63.5f) / 61;
            int index = y * n + x;
            if (id >= 5)
            {
                float up = id == 5 ? b : -b;
                bool arrow =
                    id == 7
                        ? b >= -.65f && b < .65f && Math.Abs(a) < (b + .65f) * .72f
                        : up < .88f
                            && up > -.85f
                            && (up > 0 ? Math.Abs(a) < .88f - up : Math.Abs(a) < .21f);
                ink[index] = new Color(1, 1, 1, arrow ? 1 : 0);
                continue;
            }
            bool on = Inside(id, a, b);
            float across = a - .28f * (1 - b) * (1 - b) + .35f;
            float opacity =
                id == 4 ? Mathf.SmoothStep(1, 0, Mathf.InverseLerp(-.28f, 0, across)) : 1;
            ink[index] = new Color(1, 1, 1, on ? opacity : 0);
            if (!rim)
                continue;
            bool inner = on,
                outer = on;
            if (!on)
                foreach (var d in circle)
                {
                    if (Inside(id, a + d.x * .06f, b + d.y * .06f))
                    {
                        inner = true;
                        break;
                    }
                    if (Inside(id, a + d.x * .125f, b + d.y * .125f))
                        outer = true;
                }
            bounds[index] = inner
                ? new Color(0.94f, 0.98f, 1, 0.94f)
                : new Color(0.02f, 0.06f, 0.09f, outer ? 0.98f : 0);
        }
        if (rim)
        {
            rim.filterMode = FilterMode.Trilinear;
            rim.SetPixels(bounds);
            rim.Apply(true, true);
            strokes[id] = rim;
        }
        tex.filterMode = FilterMode.Trilinear;
        tex.SetPixels(ink);
        tex.Apply(true, true);
        icons[id] = tex;
        return tex;
    }

    static void Gauge(
        int id,
        float x,
        float y,
        float w,
        float h,
        float pct,
        int color,
        float alpha = 1
    )
    {
        var icon = Icon(id);
        var rect = new Rect(x, y, w, h);
        if (id < 3)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(rect, strokes[id]);
        }
        GUI.color = new Color(0.06f, 0.1f, 0.12f, 0.88f * alpha);
        GUI.DrawTexture(rect, icon);
        GUI.color = new Color(1, 1, 1, (id < 3 ? 0.16f : .45f) * alpha);
        GUI.DrawTexture(rect, icon);
        if (pct <= 0)
            return;
        GUI.color = new Color(
            (color >> 16) / 255f,
            (color >> 8 & 255) / 255f,
            (color & 255) / 255f,
            alpha
        );
        GUI.DrawTextureWithTexCoords(
            new Rect(x, y + h * (1 - pct), w, h * pct),
            icon,
            new Rect(0, 0, 1, pct)
        );
    }

    static readonly System.Collections.Generic.Dictionary<
        (int size, bool bold, TextAnchor align),
        GUIStyle
    > faces = new();

    static GUIStyle ReadoutStyle(int size, bool bold, TextAnchor align)
    {
        var key = (size, bold, align);
        if (faces.TryGetValue(key, out var style))
            return style;
        style = new GUIStyle(GUI.skin.label)
        {
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0),
            alignment = align,
            fontSize = size,
            fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
        };
        style.normal.textColor = Color.white;
        return faces[key] = style;
    }

    // Reuse a bounded set of labels, one per draw position in the current repaint.
    sealed class ReadoutSlot
    {
        public GUIContent content;
        public string text;
        public float width;
        public GUIStyle original,
            fitted;
    }

    static readonly ReadoutSlot[] slots = new ReadoutSlot[128];
    static int slotIndex;
    static Texture2D zeroIcon;

    static void Readout(
        float x,
        float y,
        float width,
        string text,
        int size,
        int color = White,
        float alpha = 1,
        bool bold = true,
        TextAnchor align = TextAnchor.MiddleLeft,
        bool shadow = true,
        bool measure = false
    )
    {
        if (string.IsNullOrEmpty(text) || alpha <= 0)
            return;
        var style = ReadoutStyle(size, bold, align);
        var slot = slots[slotIndex++ % slots.Length] ??= new ReadoutSlot();
        if (slot.text != text || slot.original != style || slot.width != width)
        {
            if (slot.content == null)
                slot.content = new GUIContent(text);
            else if (slot.text != text)
                slot.content.text = text;
            slot.fitted = style;
            if (measure || text.Length * size * .76f > width)
            {
                float measured = style.CalcSize(slot.content).x;
                if (measured > width)
                    slot.fitted = ReadoutStyle(
                        Math.Max(11, (int)(size * width / measured)),
                        bold,
                        align
                    );
            }
            slot.original = style;
            slot.text = text;
            slot.width = width;
        }
        if (shadow)
        {
            GUI.color = new Color(0.012f, 0.025f, 0.04f, 0.88f * alpha);
            GUI.Label(new Rect(x + 1, y + 1.25f, width, size + 6), slot.content, slot.fitted);
        }
        GUI.color = new Color(
            (color >> 16) / 255f,
            (color >> 8 & 255) / 255f,
            (color & 255) / 255f,
            alpha
        );
        GUI.Label(new Rect(x, y, width, size + 6), slot.content, slot.fitted);
    }

    static Texture2D SightGlyph()
    {
        if (zeroIcon)
            return zeroIcon;
        const int n = 96;
        var pixels = new Color[n * n];
        for (int i = 0; i < pixels.Length; i++)
        {
            float x = Math.Abs(i % n + .5f - 48),
                y = Math.Abs(i / n + .5f - 48);
            float r = MathF.Sqrt(x * x + y * y),
                a = Math.Max(x, y),
                b = Math.Min(x, y);
            float along = Math.Max(0, Math.Max(24 - a, a - 44));
            float d = Math.Min(
                Math.Abs(r - 34) - 2.6f,
                Math.Min(r - 5, MathF.Sqrt(along * along + b * b) - 2.7f)
            );
            pixels[i].r = pixels[i].g = pixels[i].b = 1;
            pixels[i].a = Math.Clamp(0.5f - d, 0f, 1f);
        }
        zeroIcon = new Texture2D(n, n, TextureFormat.RGBA32, true);
        zeroIcon.filterMode = FilterMode.Trilinear;
        zeroIcon.SetPixels(pixels);
        zeroIcon.Apply(true, true);
        return zeroIcon;
    }

    static void FireLine(float right, float y)
    {
        if (zeroMeters <= 0)
        {
            ModeLine(right, y);
            return;
        }
        float split = right - 80;
        ModeLine(split, y);
        Box(split, y + 3, 1, 16, White, 0.78f);
        var glyph = SightGlyph();
        GUI.color = new Color(0, 0, 0, 0.85f);
        GUI.DrawTexture(new Rect(split + 9, y + 3, 18, 18), glyph);
        GUI.color = Ink(Shade.Zero, Color.white);
        GUI.DrawTexture(new Rect(split + 8, y + 2, 18, 18), glyph);
        float t = zeroDir == 0 ? 1 : HudRules.ZeroSlide(Time.unscaledTime - zeroAt);
        GUI.BeginGroup(new Rect(split + 29, y, 53, 22));
        try
        {
            if (t < 1)
                Readout(
                    0,
                    -zeroDir * 22 * t,
                    53,
                    oldZeroText,
                    15,
                    Tint(Shade.Zero, White),
                    1 - t,
                    false
                );
            Readout(
                0,
                zeroDir * 22 * (1 - t),
                53,
                zeroText,
                15,
                Tint(Shade.Zero, t < 1 ? 0x90ffed : White),
                t,
                false
            );
        }
        finally
        {
            GUI.EndGroup();
        }
    }

    static void WeaponText(float x, float y, float width, string str, int size, int color = White)
    {
        Label(x + 1, y + 1, width, str, size, 0x04090c);
        Label(x, y, width, str, size, color);
    }

    static readonly string[] directions = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
    static readonly string[] scales = Enumerable
        .Range(0, 24)
        .Select(i => i % 3 == 0 ? directions[i / 3] : (i * 15).ToString())
        .ToArray();
    static GUIStyle headingStyle;
    static readonly string[] degreeNames = Enumerable
        .Range(0, 24)
        .Select(i => (i * 15).ToString())
        .ToArray();

    static void Compass(float cx, float h, bool demo)
    {
        float baseline = h - 48,
            t = Time.unscaledTime;
        for (int i = bearing / 5 * 5 - 60; i <= bearing + 60; i += 5)
        {
            float dx = (i - bearing) * 4.5f,
                dist = Math.Abs(dx);
            if (dist > 270 || dist < 43)
                continue;
            float alpha = (1 - dist / 300) * HudRules.CompassReach(demo ? 1 : opened, dist);
            if (alpha <= 0)
                continue;
            Box(
                cx + dx - 1,
                CompassY(baseline, i % 15 == 0 ? 10 : 5),
                1.5f,
                i % 15 == 0 ? 10 : 5,
                Tint(Shade.Scale, White),
                alpha
            );
            if (i % 15 != 0 || dist < 56)
                continue;
            float hit = demo ? 0 : HitDigit(i - bearing, t);
            int index = HudRules.Bearing(i) / 15;
            var name = hit > 0 ? degreeNames[index] : scales[index];
            alpha = Math.Max(alpha, hit);
            float y = CompassY(baseline + 12, 21);
            float x = cx + dx - 4 * name.Length - 3;
            Label(x + 1, y + 1, 42, name, 13, 0x141618, alpha);
            Label(x, y, 42, name, 13, Tint(Shade.Scale, White), alpha);
            if (hit > 0)
                Label(x, y, 42, name, 13, 0xff493f, hit);
        }
        if (headingStyle == null)
        {
            headingStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 28,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(0, 0, 0, 0),
                wordWrap = false,
            };
            headingStyle.normal.textColor = Color.white;
        }
        string value = HudRules.Heading(bearing);
        GUI.color = new Color(0.015f, 0.045f, 0.06f, 0.9f);
        GUI.Label(new Rect(cx - 49, CompassY(baseline - 3, 39) + 1, 100, 39), value, headingStyle);
        GUI.color = Color.Lerp(
            Ink(Shade.Compass, new Color(0.57f, 1, 0.91f, 1)),
            new Color(1, 0.286f, 0.247f, 1),
            demo ? 0 : HitDigit(0, t)
        );
        GUI.Label(new Rect(cx - 50, CompassY(baseline - 3, 39), 100, 39), value, headingStyle);
        for (int j = 0; j < 6; j++)
            Box(
                cx - 5 + j,
                CompassY(baseline - 8 + j, 1),
                11 - 2 * j,
                1,
                Tint(Shade.Compass, 0x91ffe7)
            );
    }

    static int AmmoTint(float fraction, Shade normal) =>
        HudRules.AmmoTier(fraction) switch
        {
            2 => Tint(Shade.Empty, 0xff6552),
            1 => Tint(Shade.Low, 0xffd27b),
            _ => Tint(normal, White),
        };

    static void ReserveStrip(bool compact)
    {
        var row = new HudRules.ReserveRow(compact);
        const int width = HudRules.PanelWidth - HudRules.ReserveStart;
        GUI.BeginGroup(new Rect(HudRules.ReserveStart, compact ? 81 : 82, width, row.height));
        try
        {
            DrawReserves(width - 4, 0, row);
        }
        finally
        {
            GUI.EndGroup();
        }
    }

    static void DrawReserves(float right, float top, HudRules.ReserveRow row)
    {
        int visible = Math.Min(3, reserves.Count);
        float edge = right - (reserves.Count > 3 ? HudRules.OverflowWidth : 0);
        float u = Mathf.Clamp01((Time.unscaledTime - motionStart) / .55f);
        float ease = u * u * (3 - 2 * u);
        float stretch = 1 + .14f * Mathf.Sin(Mathf.PI * u);
        void DrawOne(
            float x,
            float y,
            Magazine item,
            NativePicture pic,
            int n,
            int cap,
            float alpha,
            bool moving
        )
        {
            if (alpha <= 0 || y < 0)
                return;
            float ratio = HudRules.Ratio(n, cap);
            int col = AmmoTint(cap > 0 ? ratio : -1, Shade.Mag);
            float width = moving ? 34 * stretch : 34;
            pic.Draw(
                item,
                new Rect(x + 20 - width / 2, y, width, row.icon),
                alpha,
                fill: cap > 0 ? ratio : -1
            );
            Box(x + 7, y + row.bar, 26, 1, White, 0.28f * alpha);
            if (n > 0)
                Box(x + 7, y + row.bar, 26 * ratio, 1, col, alpha);
            Readout(
                x,
                y + row.text,
                40,
                HudRules.CountText(n),
                row.font,
                col,
                alpha,
                true,
                TextAnchor.MiddleCenter
            );
        }
        // The whole strip travels one pitch. Shared slots keep their picture throughout.
        int oldCount = Math.Min(3, previous.Count);
        float oldEdge = right - (previous.Count > 3 ? HudRules.OverflowWidth : 0);
        float blend = Mathf.SmoothStep(0, 1, (ease - .2f) / .6f);
        bool aligned = oldEdge == edge && oldCount == visible;
        if (u < 1)
            for (int i = 0; i < oldCount; i++)
            {
                var old = previous[i];
                bool shared = aligned && i > 0 && old.id == reserves[i - 1].id;
                if (shared)
                    continue;
                float at = HudRules.MagX(oldEdge, oldCount, i, ease, true);
                DrawOne(at, top, old.item, old.pic, old.n, old.cap, 1 - blend, true);
            }
        for (int i = 0; i < visible; i++)
        {
            var m = reserves[i];
            bool shared = aligned && i + 1 < oldCount && previous[i + 1].id == m.id;
            float at = HudRules.MagX(edge, visible, i, ease, false);
            float alpha = shared ? 1 : blend;
            DrawOne(at, top, m.item, m.pic, m.n, m.cap, alpha, u < 1);
        }
        if (reserves.Count > 3)
        {
            var more = reserves[3];
            float alpha = u >= 1 ? 1 : Mathf.SmoothStep(0, 1, (ease - .34f) / .66f);
            more.pic.Draw(
                more.item,
                new Rect(edge + HudRules.MagStep * (1 - ease), top, 34, row.icon),
                alpha,
                true,
                fill: more.cap > 0 ? HudRules.Ratio(more.n, more.cap) : -1
            );
            Readout(
                edge + 24,
                top + (row.icon - 18) / 2,
                36,
                "+" + (reserves.Count - visible),
                12,
                Tint(Shade.Mag, 0xe1e9ef),
                alpha
            );
        }
    }

    static float killTime = -10;
    static string killTitle = "",
        killDetail = "";
    static int chain;
    static bool killHead;
    static bool killWarning;

    static double KillPoints(Player player)
    {
        var c = player.Profile.EftStats.SessionCounters;
        double parts =
            c.Get(PredefinedCounters.ExpKillBase)
            + c.Get(PredefinedCounters.ExpKillBodyPartBonus)
            + c.Get(PredefinedCounters.ExpKillStreakBonus);
        return parts;
    }

    sealed class KillSample
    {
        internal int victims;
        internal string weapon;
        internal double points = double.NaN,
            total = double.NaN;
    }

    static void KillError(Exception e)
    {
        if (!killWarning)
            Debug.LogWarning("[Resonance HUD] kill feedback " + e);
        killWarning = true;
    }

    static void BeforeKill(BaseStatisticsManager __instance, DamageInfo __0, out KillSample __state)
    {
        __state = null;
        try
        {
            if (
                !me
                || __instance.Player != me
                || !me.IsYourPlayer
                || (!Plugin.hits.Value && !Feedback.Enabled)
            )
                return;
            var stats = me.Profile.EftStats;
            __state = new KillSample { victims = stats.Victims.Count };
            __state.weapon = DisplayName(__0?.Weapon, "");
            __state.points = KillPoints(me);
            __state.total = stats.SessionCounters.Get(PredefinedCounters.ExpKill);
        }
        catch (Exception e)
        {
            KillError(e);
        }
    }

    static void AfterKill(BaseStatisticsManager __instance, KillSample __state)
    {
        if (__state == null)
            return;
        try
        {
            if (!me || __instance.Player != me)
                return;
            var stats = me.Profile.EftStats;
            if (stats.Victims.Count != __state.victims + 1)
                return;
            var victim = stats.Victims[__state.victims];
            if (victim == null)
                return;
            killHead = victim.BodyPart == EBodyPart.Head;
            killTitle =
                victim.Side == EPlayerSide.Savage
                    ? (victim.Role.ToString() == "assault" ? "Scav" : victim.Role.ToString())
                    : victim.Side.ToString().ToUpperInvariant();
            string weapon = __state.weapon;
            if (
                string.IsNullOrWhiteSpace(weapon)
                && !string.IsNullOrWhiteSpace(victim.Weapon)
                && victim.Weapon.Length < 22
                && !victim.Weapon.Contains("_")
            )
                weapon = victim.Weapon;
            killDetail =
                (string.IsNullOrWhiteSpace(weapon) ? "" : weapon + "   /   ")
                + Mathf.RoundToInt(victim.Distance)
                + " m";
            float time = Time.unscaledTime;
            chain = HudRules.Chain(chain, time - killTime);
            killTime = time;
            Pulse(killHead ? 7 : 6);
            double delta = stats.SessionCounters.Get(PredefinedCounters.ExpKill) - __state.total;
            if (!(delta > 0))
                delta = KillPoints(me) - __state.points;
            if (delta >= .5 && delta < int.MaxValue)
                killDetail += "   /   +" + Math.Round(delta) + " XP";
            if (chain > 1)
                killDetail += "     × " + chain;
        }
        catch (Exception e)
        {
            KillError(e);
        }
    }

    static Texture2D skull,
        killShade;
    static Font killFont;
    static GUIStyle caption;
    static int warmStep,
        warmFrame = -1;
    internal static bool WarmPending =>
        warmStep < 8 && Plugin.hits.Value && Time.unscaledTime >= 3f;

    internal static void WarmKill()
    {
        int frame = Time.frameCount;
        if (frame == warmFrame)
            return;
        warmFrame = frame;
        try
        {
            int step = warmStep++;
            if (step < 3)
            {
                PrepareKill(step);
                return;
            }
            if (!killFont)
                return;
            const string letters =
                "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789.- ";
            const string detail =
                "0123456789 m/XP+×.- ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
            int size = step switch
            {
                3 => 21,
                4 => 22,
                5 => 15,
                6 => 14,
                _ => 13,
            };
            killFont.RequestCharactersInTexture(
                step == 3 ? "KILLHEADSHOT确认击杀爆头ХЕДШОТУБИЙСТВО"
                    : step == 5 || step == 7 ? detail
                    : letters,
                size,
                FontStyle.Bold
            );
        }
        catch (Exception e)
        {
            warmStep = 8;
            KillError(e);
        }
    }

    static void PrepareKill(int stage = -1)
    {
        if (!skull)
        {
            const int n = 128;
            var pixels = new Color[n * n];
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
                pixels[j * n + i] = new Color(
                    1,
                    1,
                    1,
                    HudRules.Skull((i + .5f) / 4 - 16, 16 - (j + .5f) / 4) ? 1 : 0
                );
            skull = new Texture2D(n, n, TextureFormat.RGBA32, true)
            {
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            skull.SetPixels(pixels);
            skull.filterMode = FilterMode.Trilinear;
            skull.Apply(true, true);
        }
        if (stage == 0)
            return;
        if (!killShade)
        {
            var ramp = new Color[128];
            for (int i = 0; i < 128; i++)
                ramp[i] = new Color(
                    0.024f,
                    0.063f,
                    0.102f,
                    0.392f * Mathf.Clamp01(Math.Min(i, 127 - i) / 40.64f)
                );
            killShade = new Texture2D(128, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            killShade.SetPixels(ramp);
            killShade.Apply(false, true);
        }
        if (stage == 1)
            return;
        if (caption == null)
        {
            caption = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0),
            };
            caption.normal.textColor = Color.white;
            try
            {
                killFont = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 22);
                if (killFont)
                {
                    killFont.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                    caption.font = killFont;
                }
            }
            catch (Exception e)
            {
                KillError(e);
            }
        }
    }

    // IMGUI applies GUI.matrix after adding the modal window's clip origin.
    // Conjugate the local transform so scaling and rotation stay relative to the preview.
    static Vector3 WindowOrigin(Matrix4x4 saved)
    {
        try
        {
            GUI.matrix = Matrix4x4.identity;
            return GUIUtility.GUIToScreenPoint(Vector2.zero);
        }
        finally
        {
            GUI.matrix = saved;
        }
    }

    static void DrawKill(
        float cx,
        float cy,
        float age,
        bool killHead,
        string killTitle,
        string killDetail,
        float sizeFactor,
        bool preview = false
    )
    {
        if (age < 0 || age >= HudRules.KillLife)
            return;
        PrepareKill();
        float Open(float t) => HudRules.Open(t);
        float x = Open((age - .03f) / .23f) * Open((2.02f - age) / .24f);
        float y = Open((age - .09f) / .21f) * Open((1.94f - age) / .24f);
        float alpha = Open(age / .075f) * Mathf.Clamp01((2.02f - age) / .17f);
        int tint = Tint(killHead ? Shade.HeadKill : Shade.Banner, killHead ? 0xffcb72 : 0xecfaff);
        var matrix = GUI.matrix;
        var color = GUI.color;
        try
        {
            // The original confirmation canvas was 1920 x 1080, HUD units are 1440 x 810.
            // ModalWindow clips negative local coordinates before the GUI matrix is applied.
            // Keep all geometry in a positive canvas, then translate the pivot back.
            const float ox = 192,
                oy = 64;
            var origin = preview ? WindowOrigin(matrix) : Vector3.zero;
            GUI.matrix =
                matrix
                * Matrix4x4.TRS(
                    origin + new Vector3(cx, cy, 0),
                    Quaternion.identity,
                    new Vector3(0.75f * sizeFactor, 0.75f * sizeFactor, 1)
                )
                * Matrix4x4.Translate(-origin - new Vector3(ox, oy, 0));
            GUI.color = new Color(1, 1, 1, alpha);
            if (x * y > 0)
                GUI.DrawTexture(new Rect(ox - 183 * x, oy - 38 * y, 366 * x, 76 * y), killShade);
            for (int dx = -1; dx <= 1; dx += 2)
            for (int dy = -1; dy <= 1; dy += 2)
            {
                float px = ox + dx * (18 + 145 * x),
                    py = oy + dy * (3 + 29 * y);
                Box(px - (dx > 0 ? 19 : 1), py - (dy < 0 ? 1.6f : 0), 20, 1.6f, tint, alpha);
                if (y > 0)
                    Box(
                        px - (dx < 0 ? 1.6f : 0),
                        py - (dy > 0 ? 8 * y : 0),
                        1.6f,
                        8 * y,
                        tint,
                        alpha
                    );
            }
            float size =
                32
                * (
                    0.55f
                    + .45f * Open(age / .085f)
                    + .26f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / .225f))
                )
                * (0.6f + .4f * y);
            var ink = killHead
                ? new Color(1, 0.796f, 0.447f, alpha)
                : new Color(0.925f, 0.98f, 1, alpha);
            GUI.color = new Color(0, 0, 0, 0.8f * alpha);
            GUI.DrawTexture(
                new Rect(ox - size / 2 - 1, oy - 31 * y - size / 2, size + 2, size + 2),
                skull
            );
            ink = Ink(killHead ? Shade.HeadKill : Shade.Banner, ink);
            GUI.color = ink;
            GUI.DrawTexture(new Rect(ox - size / 2, oy - 31 * y - size / 2, size, size), skull);
            if (y <= 0 || x <= 0)
                return;
            GUI.BeginGroup(new Rect(ox - 145 * x, oy - 17 * y, 290 * x, 49 * y));
            try
            {
                void Text(
                    string value,
                    float left,
                    float top,
                    float width,
                    int font,
                    TextAnchor align,
                    Color fg
                )
                {
                    caption.alignment = align;
                    caption.fontSize = font;
                    var r = new Rect(145 * x + left, 17 * y + top, width, font + 4);
                    GUI.color = new Color(0.027f, 0.063f, 0.098f, 0.83f * alpha * y);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        GUI.Label(new Rect(r.x + i, r.y, r.width, r.height), value, caption);
                        GUI.Label(new Rect(r.x, r.y + i, r.width, r.height), value, caption);
                    }
                    fg.a = alpha * y;
                    GUI.color = fg;
                    GUI.Label(r, value, caption);
                }
                float gap = 12 + 36 * (1 - x);
                Text(
                    preview
                            ? Plugin.L(
                                killHead ? "HEADSHOT" : "KILL",
                                killHead ? "爆头击杀" : "确认击杀",
                                killHead ? "ХЕДШОТ" : "УБИЙСТВО"
                            )
                        : killFont && Plugin.language.Value == 1
                            ? (killHead ? "爆头击杀" : "确认击杀")
                        : (killHead ? "HEADSHOT" : "KILL"),
                    -130 - gap,
                    -15,
                    130,
                    21,
                    TextAnchor.MiddleRight,
                    ink
                );
                Text(
                    killTitle,
                    gap,
                    -15,
                    132,
                    killTitle.Length > 10 ? 14 : 22,
                    TextAnchor.MiddleLeft,
                    Color.white
                );
                Box(145 * x - 1, 17 * y - 10, 2, 17, 0xffffff, 0.63f * alpha * y);
                Text(
                    killDetail,
                    -145,
                    13,
                    290,
                    killDetail.Length > 34 ? 13 : 15,
                    TextAnchor.MiddleCenter,
                    Color.white
                );
            }
            finally
            {
                GUI.EndGroup();
            }
        }
        finally
        {
            GUI.matrix = matrix;
            GUI.color = color;
        }
    }

    static int loadTier,
        zoom10,
        zoomDirection,
        priorRounds;
    static float zoomAt,
        roundAt = -10,
        launcherAt = -10,
        lastFast,
        fromGL;
    static string zeroText = "",
        oldZeroText = "";
    static string zoomLabel = "",
        priorZoom = "",
        glText = "";
    static bool inGL,
        glLoaded,
        fastWarn;
    static IntPtr activeGun,
        lastShell;
    static bool lastLoaded;
    static Magazine liveMagazine;
    static Texture2D shellMask,
        shellOutline;
    static HudRules.JamAlert jam;
    static IntPtr gunController;
    static Texture2D jamSolid,
        jamEdge;

    static void TriggerEdge(Player.FirearmController __instance, bool __0)
    {
        if (__instance.Pointer == gunController && !inGL)
        {
            if (__0)
                pressedAt = Time.unscaledTime;
            jam.Trigger(__0, Time.unscaledTime);
        }
    }

    static void DrawJam(float cx, float cy)
    {
        if (!jamSolid || !jamEdge)
        {
            const int w = HudRules.JamW,
                h = HudRules.JamH;
            var glyph = HudRules.JamGlyph();
            var pixels = new Color32[w * h];
            var bytes = MemoryMarshal.AsBytes(pixels.AsSpan());
            HudRules.SmoothMask(glyph, w, h, bytes);
            if (!jamSolid)
                jamSolid = UploadIcon(w, h, pixels);
            HudRules.OutlineMask(glyph, w, h, 5, bytes);
            if (!jamEdge)
                jamEdge = UploadIcon(w, h, pixels);
        }
        float t = Time.unscaledTime - jam.start;
        var pose = HudRules.JamPose(t);
        cy -= pose.rise;
        var matrix = GUI.matrix;
        var color = GUI.color;
        try
        {
            for (int i = 0; i < 2 && t < .322f; i++)
            {
                var ring = HudRules.JamRing(t - i * .072f);
                if (ring.alpha <= 0)
                    continue;
                GUI.color = new Color(1, 0.37f, 0.30f, ring.alpha);
                GUI.DrawTexture(
                    new Rect(
                        cx - 17 * ring.scale,
                        cy - 6.86f * ring.scale,
                        34 * ring.scale,
                        13.72f * ring.scale
                    ),
                    jamEdge
                );
            }
            if (pose.tilt != 0)
                GUIUtility.RotateAroundPivot(pose.tilt, new Vector2(cx, cy));
            float w = 34 * pose.scale,
                h = 13.72f * pose.scale;
            GUI.color = new Color(0, 0, 0, 0.75f);
            GUI.DrawTexture(new Rect(cx - w / 2 + .6f, cy - h / 2 + .85f, w, h), jamSolid);
            GUI.color = new Color(1, 0.35f, 0.30f, 1);
            GUI.DrawTexture(new Rect(cx - w / 2, cy - h / 2, w, h), jamSolid);
        }
        finally
        {
            GUI.matrix = matrix;
            GUI.color = color;
        }
    }

    static void ResetMotion()
    {
        reportedRange = 0;
        cycle = default;
        bonusDisplay = default;
        chamberBonus = false;
        ForgetLauncher();
        jam = default;
        gunController = IntPtr.Zero;
        zoomSight = IntPtr.Zero;
        eventZoom = false;
        lastOpticValue = 0;
        liveMagazine = null;
        activeGun = IntPtr.Zero;
        zoom10 = zoomDirection = 0;
        inGL = glLoaded = false;
        fromGL = 0;
        roundAt = launcherAt = -10;
    }

    static void SampleCount(int n, bool same)
    {
        if (same && n > rounds && CellRow)
        {
            MarkFill(HudRules.Cells(n) & ~HudRules.Cells(rounds));
        }
        if (!same || n > rounds)
            roundAt = -10;
        else if (HudRules.RollAmmo(rounds, n, same, inGL))
        {
            priorRounds = rounds;
            roundAt = now;
        }
        rounds = n;
    }

    static void QuickRead()
    {
        if (
            inserts.Active
            || SeparateChamber
            || cycle.Pending
            || !HudRules.BurstRead(now, roundAt, lastFast, next)
            || inGL
            || liveMagazine == null
            || !Plugin.weapon.Value
            || Cursor.visible
        )
            return;
        lastFast = now;
        try
        {
            SampleCount(liveMagazine.Count, true);
        }
        catch (Exception e)
        {
            liveMagazine = null;
            WarnMotion(e);
        }
    }

    static void WarnMotion(Exception e)
    {
        if (!fastWarn)
            Debug.LogWarning("[Resonance HUD] weapon readout " + e.Message);
        fastWarn = true;
    }

    static float LauncherMix() =>
        Mathf.Lerp(
            fromGL,
            inGL ? 1 : 0,
            Mathf.SmoothStep(0, 1, (Time.unscaledTime - launcherAt) / .24f)
        );

    static int SampleGun(
        Player player,
        Weapon item,
        Magazine mag,
        int count,
        out bool sameMagazine,
        out bool loading
    )
    {
        loading = false;
        bool same = activeGun == item.Pointer;
        if (!same)
        {
            ResetMotion();
            activeGun = item.Pointer;
        }
        bool gl = false;
        try
        {
            var fc = player.HandsController?.TryCast<Player.FirearmController>();
            var controller = fc?.Pointer ?? IntPtr.Zero;
            if (controller != gunController)
            {
                cycle = default;
                bonusDisplay = default;
                chamberBonus = false;
                jam = default;
                gunController = controller;
            }
            jam.Sample(
                item.MalfState is { } fault && fault.State != Weapon.EMalfunctionState.None,
                now
            );
            if (
                same
                && mag != null
                && feedMag == mag.Pointer
                && (feed == Feed.Fixed || looseAction || magSwap)
                && fc != null
            )
            {
                loading = fc.IsInReloadOperation();
                if (!loading && now >= actionGrace)
                {
                    if (looseAction && feed == Feed.Magazine)
                    {
                        shells.Clear();
                        stockTotal = null;
                        nextShells = 0;
                    }
                    looseAction = magSwap = false;
                }
                if (CellRow)
                    count = inserts.Sample(rounds, count, capacity, loading);
                else
                    inserts = default;
            }
            if (fc != null && fc.IsInLauncherMode() && fc.UnderbarrelWeapon is { } launcher)
            {
                var shell = launcher.Chamber?.ContainedItem?.TryCast<Ammo>();
                glLoaded = shell != null && !shell.IsUsed;
                var key = shell?.Pointer ?? IntPtr.Zero;
                if (
                    !inGL
                    || zeroSight != launcher.Pointer
                    || key != lastShell
                    || lastLoaded != glLoaded
                )
                {
                    glText = glLoaded
                        ? DisplayName(launcher.Item, "GL") + "  " + DisplayName(shell, "GL")
                        : DisplayName(launcher.Item, "GL");
                    lastShell = key;
                    lastLoaded = glLoaded;
                }

                int meters = (int)launcher.RangeValue;
                SetZero(launcher.Pointer, item.Pointer, -2, meters);
                gl = true;
            }
        }
        catch (Exception e)
        {
            WarnMotion(e);
        }
        if (gl != inGL)
        {
            fromGL =
                same ? LauncherMix()
                : gl ? 1
                : 0;
            launcherAt = now;
            inGL = gl;
            roundAt = -10;
        }
        sameMagazine = same && mag != null && liveMagazine?.Pointer == mag.Pointer;
        liveMagazine = mag;
        lastFast = now;
        if (gl)
        {
            zoom10 = zoomDirection = 0;
            zoomSight = IntPtr.Zero;
            eventZoom = false;
        }
        else
            ReadZero(player, item);
        return count;
    }

    static void SetZero(IntPtr ptr, IntPtr weapon, int slot, int meters)
    {
        bool same = zeroWeapon == weapon && zeroSight == ptr && slot == zeroSlot;
        if (same && meters == zeroMeters)
            return;
        zeroDir = HudRules.ZeroDirection(zeroMeters, meters, same);
        oldZeroText = zeroText;
        zeroText = meters + " m";
        zeroMeters = meters;
        zeroAt = Time.unscaledTime;
        zeroWeapon = weapon;
        zeroSight = ptr;
        zeroSlot = slot;
    }

    static void SetZoom(float zoom, bool smooth, bool same)
    {
        int n =
            float.IsFinite(zoom) && zoom >= .1f && zoom <= 100 ? Mathf.RoundToInt(zoom * 10) : 0;
        if (same && n == zoom10)
            return;
        zoomDirection = HudRules.ZoomStep(zoom10, n, smooth, same);
        priorZoom = zoomLabel;
        zoom10 = n;
        zoomAt = Time.unscaledTime;
        zoomLabel =
            n == 0
                ? ""
                : (
                    zoomText[n] ??=
                        (n / 10f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                        + "×"
                );
    }

    static void OpticRow(float split, float center, float scale, bool divider, bool demo)
    {
        var matrix = GUI.matrix;
        var saved = GUI.color;
        try
        {
            GUI.matrix =
                matrix
                * Matrix4x4.TRS(
                    new Vector3(split, center - 11 * scale, 0),
                    Quaternion.identity,
                    new Vector3(scale, scale, 1)
                );
            if (divider)
                Box(0, 3, 1, 16, White, 0.72f);
            if (demo)
            {
                Readout(
                    4,
                    0,
                    72,
                    "4.5×",
                    17,
                    Tint(Shade.Fire, 0x90ffed),
                    1,
                    true,
                    TextAnchor.MiddleCenter
                );
                return;
            }
            GUI.BeginGroup(new Rect(4, 0, 72, 22));
            try
            {
                int accent = Tint(Shade.Fire, 0x90ffed);
                float t =
                    demo || zoomDirection == 0
                        ? 1
                        : Mathf.SmoothStep(0, 1, (Time.unscaledTime - zoomAt) / .22f);
                if (t < 1)
                    Readout(
                        0,
                        -zoomDirection * 22 * t,
                        72,
                        priorZoom,
                        17,
                        accent,
                        1 - t,
                        true,
                        TextAnchor.MiddleCenter
                    );
                Readout(
                    0,
                    zoomDirection * 22 * (1 - t),
                    72,
                    demo ? "4.5×" : zoomLabel,
                    17,
                    accent,
                    t,
                    true,
                    TextAnchor.MiddleCenter
                );
            }
            finally
            {
                GUI.EndGroup();
            }
        }
        finally
        {
            GUI.matrix = matrix;
            GUI.color = saved;
        }
    }

    static void ModeLine(float right, float y)
    {
        if (!inGL && jam.active)
        {
            DrawJam(right - 30, y + 11);
            return;
        }
        float width = HudRules.ModeWidth(right);
        Readout(
            right - 8 - width,
            y,
            width,
            inGL ? "GL" : fire,
            16,
            Tint(Shade.Fire, 0x90ffed),
            1,
            true,
            TextAnchor.MiddleRight,
            measure: true
        );
    }

    static Texture2D ShellMask()
    {
        if (shellMask && shellOutline)
            return glLoaded ? shellMask : shellOutline;
        const int w = 96,
            h = 144;
        var alpha = new byte[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float d = Math.Abs(x - 47.5f);
            bool on =
                y < 6 ? d < 41
                : y < 10 ? false
                : y < 65 ? d < 36
                : y < 70 ? false
                : y < 84 ? d < 33
                : y < 89 ? false
                : d * d / 1089 + (y - 89) * (y - 89) / 2916f <= 1;
            alpha[y * w + x] = (byte)(on ? 255 : 0);
        }
        var pixels = new Color32[w * h];
        var bytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(pixels.AsSpan());
        HudRules.SmoothMask(alpha, w, h, bytes);
        shellMask = UploadIcon(w, h, pixels);
        HudRules.OutlineMask(alpha, w, h, 5, bytes);
        shellOutline = UploadIcon(w, h, pixels);
        return glLoaded ? shellMask : shellOutline;
    }

    static void RoundDigits(float right, float y, int value, int tint, float opacity, bool demo)
    {
        float t = demo ? 1 : Mathf.Clamp01((Time.unscaledTime - roundAt) / .068f);
        string digits = value < 0 ? "—" : HudRules.CountText(value, true);
        if (t >= 1)
        {
            Readout(right - 139, y, 77, digits, 40, tint, opacity, true, TextAnchor.MiddleRight);
            return;
        }
        GUI.BeginGroup(new Rect(right - 139, y, 78, 46));
        try
        {
            float q = t * (2 - t),
                blur = 4 * q * (1 - q);
            void Row(string label, float pos, float a)
            {
                if (a <= .01f)
                    return;
                if (blur > .12f && a >= .45f)
                {
                    Readout(
                        0,
                        pos - 2.4f,
                        77,
                        label,
                        40,
                        tint,
                        a * .15f * blur,
                        true,
                        TextAnchor.MiddleRight,
                        false
                    );
                    Readout(
                        0,
                        pos + 2.4f,
                        77,
                        label,
                        40,
                        tint,
                        a * .15f * blur,
                        true,
                        TextAnchor.MiddleRight,
                        false
                    );
                }
                Readout(
                    0,
                    pos,
                    77,
                    label,
                    40,
                    tint,
                    a * (1 - .25f * blur),
                    true,
                    TextAnchor.MiddleRight
                );
            }
            Row(HudRules.CountText(priorRounds, true), 32 * q, (1 - q) * opacity);
            Row(digits, -32 * (1 - q), q * opacity);
        }
        finally
        {
            GUI.EndGroup();
        }
    }

    static void Counter(float right, float baseY, int value, int cap, bool demo)
    {
        float mix = demo ? 0 : LauncherMix(),
            normal = 1 - Mathf.SmoothStep(0, 1, mix / .58f);
        float ratio = HudRules.Ratio(value, cap);
        int tint = AmmoTint(
            value == 0 ? 0
                : value < 0 || cap <= 0 ? -1
                : ratio,
            Shade.Rounds
        );
        if (normal > 0)
        {
            float dx = 18 * mix;
            RoundDigits(right - dx, baseY - 51, value, tint, normal, demo);
            if (demo || chamberBonus || bonusDisplay.Held(Time.unscaledTime))
                Readout(
                    right - 60 + dx,
                    baseY - 54,
                    30,
                    "+1",
                    15,
                    Tint(Shade.Fire, 0x90ffed),
                    normal
                );
            Readout(
                right - 57 + dx,
                baseY - 34,
                12,
                "/",
                21,
                Tint(Shade.Rounds, White),
                normal,
                false
            );
            Readout(
                right - 42 + dx,
                baseY - 35,
                44,
                cap > 0 ? HudRules.CountText(cap) : "—",
                22,
                Tint(Shade.Rounds, White),
                normal
            );
        }
        if (mix > .32f)
        {
            float a = Mathf.SmoothStep(0, 1, (mix - .32f) / .68f),
                dx = 24 * (1 - a);
            int c = glLoaded ? Tint(Shade.Rounds, White) : Tint(Shade.Empty, 0xff6552);
            var matrix = GUI.matrix;
            var old = GUI.color;
            var center = new Vector2(right - 94 - dx, baseY - 29);
            try
            {
                GUIUtility.RotateAroundPivot(24, center);
                GUI.color = new Color(0, 0, 0, 0.76f * a);
                GUI.DrawTexture(new Rect(center.x - 12, center.y - 18, 26, 39), ShellMask());
                GUI.color = new Color((c >> 16) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f, a);
                GUI.DrawTexture(new Rect(center.x - 13, center.y - 19, 26, 39), ShellMask());
            }
            finally
            {
                GUI.matrix = matrix;
                GUI.color = old;
            }
            Readout(
                right - 65 + dx,
                baseY - 49,
                58,
                glLoaded ? "×1" : "×0",
                35,
                c,
                a,
                true,
                TextAnchor.MiddleCenter
            );
        }
        float fill = Mathf.Lerp(ratio, glLoaded ? 1 : 0, mix);
        if (fill > 0)
            Box(
                right - 139,
                baseY - 1,
                139 * fill,
                2.5f,
                mix > .5f || ratio > .33f ? Tint(Shade.Rail, 0x91ffe7) : tint
            );
    }

    static IntPtr zeroWeapon,
        zeroSight;
    static int zeroSlot,
        zeroMeters,
        zeroDir;
    static float zeroAt;
    static string caliber = "";
    static bool zeroWarn;
    static IntPtr zoomSight;
    static int zoomSlot;
    static float lastOpticValue;
    static bool eventZoom,
        reportedOptic;
    static readonly string[] zoomText = new string[1001];
    static int reportedRange;

    static void ReadZero(Player player, Weapon item)
    {
        try
        {
            var animation = player.ProceduralWeaponAnimation;
            var scope = animation?.CurrentScope;
            var sight = scope?.Mod ?? animation?.CurrentAimingMod;
            int slot = sight?.SelectedScopeIndex ?? -1;
            var ptr = sight?.Pointer ?? IntPtr.Zero;
            bool valid = slot >= 0 && slot < sight.ScopesCount;
            bool same = activeGun == item.Pointer && zoomSight == ptr && slot == zoomSlot;
            if (!same)
            {
                eventZoom = false;
                zoomSight = ptr;
                zoomSlot = slot;
            }
            if (zeroWeapon != item.Pointer || zeroSight != ptr || zeroSlot != slot)
                reportedRange = 0;
            int meters = 0,
                selected = 0;
            if (valid)
            {
                try
                {
                    meters = sight.GetCurrentOpticCalibrationDistance();
                }
                catch (Exception e)
                {
                    WarnMotion(e);
                }
            }
            if (valid && meters is <= 0 or > 9999)
            {
                try
                {
                    var ranges = sight.GetScopeCalibrationDistances(slot);
                    if (ranges != null && ranges.Length > 0)
                    {
                        int index =
                            ranges.Length == 1
                                ? 0
                                : sight.GetCurrentOpticCalibrationPointIndex(slot);
                        if ((uint)index < ranges.Length)
                            selected = ranges[index];
                    }
                }
                catch (Exception e)
                {
                    WarnMotion(e);
                }
            }
            bool iron = scope?.IsOptic != true && scope?.UsesOpticCamera != true;
            int baseline = iron && meters <= 0 && selected <= 0 ? item.Template.IronSightRange : 0;
            SetZero(
                ptr,
                item.Pointer,
                slot,
                HudRules.ZeroRange(meters, selected, reportedRange, baseline, iron)
            );
            if (!valid)
            {
                eventZoom = false;
                SetZoom(0, false, false);
                return;
            }
            var data = sight.AdjustableOpticData;
            bool smooth = data?.IsAdjustableOptic == true;
            var stops = smooth ? data.MinMaxFov : default;
            float z = HudRules.OpticValue(
                sight.GetCurrentOpticZoom(),
                smooth ? sight.ScopeZoomValue : 0,
                smooth ? sight.GetMinOpticZoom() : 0,
                sight.GetMaxOpticZoom(),
                stops.x,
                stops.y
            );
            // A native zoom notification may arrive before the inventory sight is updated.
            // Do not overwrite that notification with the same stale sample every tick.
            if (HudRules.UseOpticSample(eventZoom, same, lastOpticValue, z))
            {
                eventZoom = false;
                SetZoom(z, smooth && Math.Abs(zoom10 - z * 10) < 10, same);
            }
            lastOpticValue = z;
        }
        catch (Exception e)
        {
            if (zeroWeapon != item.Pointer)
                SetZero(IntPtr.Zero, item.Pointer, -1, 0);
            if (!zeroWarn)
                Debug.LogWarning("[Resonance HUD] optic read " + e.Message);
            zeroWarn = true;
        }
    }

    // Equip events may precede the first inventory sample. Only gate the local UI,
    // never the player's calibration event or its other subscribers.
    static bool SuppressNativeZero(Player owner = null)
    {
        if (
            Plugin.mode.Value == HudMode.Vanilla
            || !Plugin.weapon.Value
            || !Plugin.hideNativeAmmo.Value
        )
            return false;
        var current = Singleton<GameWorld>.Instance;
        if (!current || current.TryCast<HideoutGameWorld>() != null)
            return false;
        var player = current.MainPlayer;
        return HudRules.SuppressZero(
            Plugin.mode.Value == HudMode.Vanilla,
            Plugin.weapon.Value,
            Plugin.hideNativeAmmo.Value,
            player && player.IsYourPlayer && (owner == null || owner == player),
            player && player.HealthController?.IsAlive == true
        );
    }

    static bool AllowZeroMessage(GamePlayerOwner __instance, string label)
    {
        try
        {
            var owner = __instance.Player;
            if (!owner || !owner.IsYourPlayer)
                return true;
            int meters = HudRules.ParseDistance(label);
            if (
                meters > 0
                && !inGL
                && activeGun != IntPtr.Zero
                && owner.HandsController?.Item?.Pointer == activeGun
                && zeroWeapon == activeGun
            )
            {
                reportedRange = meters;
                SetZero(zeroSight, activeGun, zeroSlot, meters);
            }
            return !SuppressNativeZero(owner);
        }
        catch
        {
            return true;
        }
    }

    static bool AllowAmmoMessage(string __0)
    {
        try
        {
            if (HudRules.DistanceLabel(__0) && SuppressNativeZero())
                return false;
        }
        catch
        {
            return true;
        }
        return AllowAmmoPanel();
    }

    static bool AllowOpticNumber(AnimatedTextPanel __instance, string __0)
    {
        try
        {
            var screen = __instance.GetComponentInParent<EftBattleUIScreen>();
            if (!screen || screen._opticCratePanel != __instance)
                return true;
            // Only this panel belongs to magnification. Tactical interaction text shares Show().
            if (
                !inGL
                && me
                && activeGun != IntPtr.Zero
                && Plugin.weapon.Value
                && HudRules.ZoomLabel(__0, out float value)
            )
            {
                eventZoom = true;
                SetZoom(value, false, zoom10 > 0);
            }
            bool hide = SuppressNativeZero();
            if (!reportedOptic)
            {
                reportedOptic = true;
                Debug.Log("[Resonance HUD] optic panel " + __0 + " / hidden=" + hide);
            }
            return !hide;
        }
        catch
        {
            return true;
        }
    }

    static bool AllowAmmoPanel() =>
        !me
        || !world
        || Plugin.mode.Value == HudMode.Vanilla
        || !Plugin.weapon.Value
        || !Plugin.hideNativeAmmo.Value
        || rounds < 0
        || string.IsNullOrEmpty(gun);

    static int pulseKind;
    static float pulseAt = -10;
    static bool burstHit;

    static void Pulse(int kind)
    {
        float time = Time.unscaledTime;
        if (
            time == pulseAt
            && (pulseKind == kind || pulseKind >= 6 && kind < 6 || pulseKind == 3 && kind < 6)
        )
            return;

        Feedback.Queue(HudRules.Cue(kind));
        if (time != pulseAt)
            burstHit = HudRules.BurstHit(pulseKind, kind, time - pulseAt);
        pulseAt = time;
        pulseKind = kind;
    }

    static void Marker(
        Vector2 anchor,
        int k,
        float age,
        float sizeFactor,
        bool preview = false,
        bool demoBurst = false
    )
    {
        bool alt = Plugin.hitStyle.Value == HitStyle.Alternative,
            kill = k >= 6,
            head = k == 5 || k == 7;
        bool clear = Plugin.clearSight.Value && !kill,
            burst = clear && (preview ? demoBurst : burstHit);
        if (age < 0 || age >= 1f)
            return; // Skip inactive pulses before reading per-style settings.
        var line = Plugin.stroke;
        float p = age / HudRules.StrokeLife(k, alt, clear, burst, line.duration.Value);
        if (p < 0 || p >= 1)
            return;
        float alpha = Mathf.Min(1, (1 - p) * 2.5f);
        float inner =
            clear ? HudRules.ClearRadius(sizeFactor, p, alt) / sizeFactor
            : alt ? 10 + 10 * Mathf.Exp(-age / .044f) + (kill ? p * 12 : 0)
            : 8;
        if (clear)
            alpha *=
                (
                    k == 3 || head ? 0.91f
                    : burst ? 0.59f
                    : .80f
                ) * (1 - p);
        if (!kill)
        {
            alpha *= line.opacity.Value * .01f;
            int direction = line.motion.Value;
            if (direction != 0)
                inner =
                    (
                        clear ? Math.Max(15f / sizeFactor, 18f)
                        : alt ? 10
                        : 8
                    ) + HudRules.StrokeMotion(direction, p);
            inner = HudRules.StrokeGap(inner, line.gap.Value);
        }
        alpha *= Plugin.strength[HudRules.VisualGroup(k)].Value * .01f;
        if (alpha <= 0)
            return;
        int col = k switch
        {
            1 => 0x81ceff,
            2 => 0xbcecff,
            3 => ShieldAmber,
            4 => 0xffe498,
            5 => 0xffcf68,
            6 => 0xff6355,
            7 => 0xff945c,
            _ => 0xffffff,
        };
        col = Tint(
            k switch
            {
                1 or 2 or 4 => Shade.Armor,
                3 => Shade.Break,
                5 => Shade.Head,
                6 => Shade.Kill,
                7 => Shade.HeadKill,
                _ => Shade.Hit,
            },
            col
        );
        var matrix = GUI.matrix;
        // Compose rotation in HUD units before applying the resolution scale.
        var origin = preview ? WindowOrigin(matrix) : Vector3.zero;
        var offset = origin + new Vector3(anchor.x, anchor.y, 0);
        const float pivot = 64;
        var localFrame = Matrix4x4.Translate(-origin - new Vector3(pivot, pivot, 0));
        void Rotate(float angle)
        {
            GUI.matrix =
                matrix
                * Matrix4x4.TRS(
                    offset,
                    Quaternion.Euler(0, 0, angle),
                    new Vector3(sizeFactor, sizeFactor, 1)
                )
                * localFrame;
        }
        try
        {
            float length = alt ? 14 : 10,
                thick = alt ? 3 : 2.4f;
            if (clear)
            {
                length =
                    burst ? 5
                    : alt ? 8
                    : 7;
                thick = burst ? 1.35f : 1.65f;
            }
            if (!kill)
            {
                length *= line.length.Value * .01f;
                thick *= line.width.Value * .01f;
            }
            float rim = kill ? 1 : (clear ? 0.5f : 1) * line.rim.Value * .01f;
            float shadow = alpha * (clear ? 0.44f : .72f) * (kill ? 1 : line.rimAlpha.Value * .01f);
            for (int i = 0; i < 4; i++)
            {
                Rotate(45 + 90 * i);
                float start = inner + (alt && k == 4 && i % 2 == 1 ? 5 : 0);
                if (rim > 0 && shadow > 0)
                    Box(
                        pivot + start - rim,
                        pivot - thick / 2 - rim,
                        length + 2 * rim,
                        thick + 2 * rim,
                        0,
                        shadow
                    );
                Box(pivot + start, pivot - thick / 2, length, thick, col, alpha);
                if (!clear && alt && (head || k == 2))
                    Box(
                        pivot + start + length + 3,
                        pivot - 1,
                        5,
                        2,
                        Tint(k == 2 ? Shade.Armor : Shade.Head, k == 2 ? 0x58d9ff : 0xffdc83),
                        alpha
                    );
            }
            if (!clear && alt && (kill || k == 3 && line.motion.Value == 0))
                for (int i = 0; i < 10; i++)
                {
                    Rotate(15 + i * 36 + (i % 3) * 7);
                    float r =
                        (kill ? 19 : HudRules.StrokeGap(19, line.gap.Value))
                        + (9 + i * 17 % 24) * (1 - (1 - p) * (1 - p) * (1 - p));
                    Box(pivot + r, pivot - .8f, 5, 1.6f, col, alpha);
                }
        }
        finally
        {
            GUI.matrix = matrix;
        }
    }

    // Preview uses the same painters, without modifying combat timers, counters or diagnostics.
    internal static void PreviewFeedback(int sample, float elapsed, ref int played, int edit)
    {
        bool category = edit == 5,
            strokes = edit >= 3;
        if (strokes)
            edit = 1;
        float hs = Plugin.hitSize.Value * .01f,
            ks = Plugin.killSize.Value * .01f;
        bool still =
            edit != 0
            && (
                sample < 0
                || elapsed
                    >= (sample == 9 ? 2 * HudRules.PreviewGap : 0)
                        + (sample >= 6 ? HudRules.KillLife : .8f)
            );
        if (still)
        {
            sample = edit == 1 ? 0 : 6;
            elapsed =
                edit == 1
                    ? (Plugin.clearSight.Value ? 0.025f : .11f)
                        * Plugin.stroke.duration.Value
                        * .01f
                    : .5f;
        }
        if (category && still)
        {
            sample = Plugin.categorySample;
            if (sample >= 6)
                elapsed = .075f;
        }
        var center = new Vector2(206, edit == 1 ? 250 : 210);
        if (Plugin.aim.Value && !(still && edit == 2))
        {
            int tick = HudRules.PreviewStep(sample, elapsed);
            float dt = elapsed - tick * (sample == 10 ? HudRules.BurstGap : HudRules.PreviewGap);
            float opacity =
                sample >= 0 && Plugin.clearSight.Value && Plugin.dimReticle.Value
                    ? HudRules.AimOpacity(
                        dt,
                        HudRules.PreviewKind(sample, tick),
                        Plugin.hitX.Value,
                        Plugin.hitY.Value
                    )
                    : 1;
            ReticleAt(center.x, center.y, Plugin.reticle.Value, opacity);
        }
        if (sample < 0 || elapsed < 0)
            return;
        int step = HudRules.PreviewStep(sample, elapsed);
        int kind = HudRules.PreviewKind(sample, step);
        float age = elapsed - step * (sample == 10 ? HudRules.BurstGap : HudRules.PreviewGap);
        if (age >= HudRules.KillLife)
            return;
        if (!still && played != step)
        {
            played = step;
            Feedback.Queue(kind == 8 ? 4 : HudRules.Cue(kind));
        }
        // The adjustment pane magnifies the selected element within its available space.
        float zoom = edit == 1 ? 0.86f : .65f;
        // Keep the stroke sample centered even if a player moved the marker to the edge.
        var at = strokes
            ? center
            : center
                + new Vector2(
                    Mathf.Clamp(Plugin.hitX.Value * (edit == 1 ? 0.50f : .36f), -106, 106),
                    Mathf.Clamp(Plugin.hitY.Value * (edit == 1 ? 0.22f : .13f), -58, 58)
                );
        if (!strokes && kind < 6)
        {
            float extent =
                hs
                * zoom
                * (
                    Math.Max(0, Plugin.stroke.gap.Value)
                    + (
                        Plugin.clearSight.Value
                            ? 23 + 8 * Plugin.stroke.length.Value * .01f
                            : 28 + 14 * Plugin.stroke.length.Value * .01f
                    )
                )
                * .74f;
            if (extent > 0)
                zoom *= Mathf.Min(1, (102 - Mathf.Abs(at.y - center.y)) / extent);
        }
        if (kind != 8)
            Marker(at, kind, age, hs * zoom, true, sample == 10 && step > 0);
        if (kind == 8 || ((kind == 1 || kind == 3) && Plugin.armor.Value))
            PaintShields(
                at.x,
                at.y,
                center.x,
                center.y,
                kind == 8 ? 10 : age,
                kind == 3,
                kind == 8 ? age : 10,
                hs * zoom
            );
        if (kind == 6 || kind == 7)
        {
            string detail =
                kind == 7 ? "MPX   /   86 m   /   +120 XP" : "MPX   /   86 m   /   +80 XP";
            if (step > 0)
                detail += "     × " + (step + 1);
            float scale = ks * .54f;
            float w = Screen.width / Scale,
                h = Screen.height / Scale;
            var pos = HudRules.PreviewKill(
                w,
                h,
                Plugin.killX.Value,
                Plugin.killY.Value,
                ks,
                Plugin.compass.Value
            );
            DrawKill(
                pos.x,
                pos.y,
                age,
                kind == 7,
                step == 0 ? "Scav"
                    : step == 1 ? "BEAR"
                    : "USEC",
                detail,
                scale,
                true
            );
        }
    }

    static void Shot(Player __instance, DamageInfo __0, EBodyPart __1, PlayerHitInfo __result)
    {
        if (__result != null)
            Capture(__instance, __0, __1, __result);
    }

    static void Damage(Player __instance, DamageInfo __0, EBodyPart __1) =>
        Capture(__instance, __0, __1, null);

    static void Capture(Player target, DamageInfo d, EBodyPart part, PlayerHitInfo result)
    {
        try
        {
            Incoming(target, d);
            if (local == null || (!Plugin.hits.Value && !Feedback.Enabled) || d == null || !target)
                return;
            if (
                !HudRules.ShowShot(
                    local,
                    d.Player?.iPlayer?.ProfileId,
                    target.IsAI,
                    target.IsYourPlayer,
                    d.DamageType == EDamageType.Bullet,
                    result != null || d.Damage > 0 || d.DidArmorDamage > 0
                )
            )
                return;
            bool deflected = d.DeflectedBy?.HasValue == true;
            bool armored =
                result?.HitArmorID?.HasValue == true
                || d.DidArmorDamage > 0
                || d.BlockedBy?.HasValue == true
                || deflected;
            bool brokenNow = cracked && armorTime == Time.unscaledTime;
            Pulse(
                HudRules.HitKind(
                    brokenNow,
                    deflected,
                    armored,
                    result?.Penetrated ?? d.Penetrated,
                    part == EBodyPart.Head
                )
            );
            if (Plugin.armor.Value && armored)
                MarkArmor(false);
        }
        catch (Exception e)
        {
            if (!hitWarning)
                Debug.LogWarning("[Resonance HUD] hit capture " + e);
            hitWarning = true;
        }
    }

    static void Clear()
    {
        ClearEvents();
        candidates.Clear();
        visibleParts.Clear();
        pinPositions.Clear();
        quickIds.Clear();
        inserted = null;
        emptySince = -1;
        nextInventory = 0;
        zeroSight = IntPtr.Zero;
        zoomLabel = priorZoom = "";
        demoFriends.Clear();
        Array.Clear(styles, 0, styles.Length);
        headingStyle = caption = null;
        faces.Clear();
        Array.Clear(slots, 0, slots.Length);
        slotIndex = 0;
        mountedIndicator = default;
        ResetMotion();
        carry = default;
        currentGrenade = priorGrenade = null;
        weightMax = 0;
        weightPanel = null;
        nativeUp = nativeDown = null;
        nextPalette = 0;
        Array.Clear(liveMotion, 0, liveMotion.Length);
        zeroWeapon = IntPtr.Zero;
        zeroMeters = zeroDir = 0;
        Feedback.Cancel();
        projectionLogged = false;
        pulseAt = armorTime = selfTime = -10;
        cracked = false;
        ResetIcon();
        friends.Clear();
        FreeOutline();
        retryOutline = 0;
        killTime = -10;
        chain = 0;
        motionStart = -10;
        previous.Clear();
        reserves.Clear();
        found.Clear();
        lastWeapon = IntPtr.Zero;
        stance = stanceHead = feetBar = handsBar = null;
        world = null;
        me = null;
        local = null;
        hitWarning = false;
        scan = 0;
        gun = "";
    }

    // These objects belong to this raid. Release the Unity instances before
    // clearing references so they cannot carry over to the next raid.
    public static void Stop()
    {
        foreach (var cartridge in cartridges)
            if (cartridge)
                UnityEngine.Object.Destroy(cartridge);
        foreach (var disc in discs)
            if (disc)
                UnityEngine.Object.Destroy(disc);
        Uninstall();
        Clear();
        if (jamSolid)
            UnityEngine.Object.Destroy(jamSolid);
        if (jamEdge)
            UnityEngine.Object.Destroy(jamEdge);
        Feedback.Stop();
        foreach (var tex in pinMasks)
            if (tex)
                UnityEngine.Object.Destroy(tex);
        if (pulseCircle)
            UnityEngine.Object.Destroy(pulseCircle);
        if (badgeMask)
            UnityEngine.Object.Destroy(badgeMask);
        if (mateArrow)
            UnityEngine.Object.Destroy(mateArrow);
        foreach (var tex in satin)
            if (tex)
                UnityEngine.Object.Destroy(tex);
        if (barAtlas)
            UnityEngine.Object.Destroy(barAtlas);
        if (kettlebell)
            UnityEngine.Object.Destroy(kettlebell);
        if (tabMask)
            UnityEngine.Object.Destroy(tabMask);
        if (shellMask)
            UnityEngine.Object.Destroy(shellMask);
        if (shellOutline)
            UnityEngine.Object.Destroy(shellOutline);
        if (zeroIcon)
            UnityEngine.Object.Destroy(zeroIcon);
        if (skull)
            UnityEngine.Object.Destroy(skull);
        if (killShade)
            UnityEngine.Object.Destroy(killShade);
        if (killFont)
            UnityEngine.Object.Destroy(killFont);
        caption = null;
        foreach (var tex in shields)
            if (tex)
                UnityEngine.Object.Destroy(tex);
        foreach (var tex in icons)
            if (tex)
                UnityEngine.Object.Destroy(tex);
        foreach (var tex in strokes)
            if (tex)
                UnityEngine.Object.Destroy(tex);
    }

    static float Scale => Math.Min(Screen.width / 1440f, Screen.height / 810f);

    public static void Tick()
    {
        if (readingIcon)
            FinishIcon();
        now = Time.unscaledTime;
        if (now < next)
        {
            QuickRead();
            SampleOneFriend();
            return;
        }
        next = now + .1f;
        try
        {
            if (!patched)
                Patch();
            var w = Singleton<GameWorld>.Instance;
            var p = w ? w.MainPlayer : null;
            if (
                !p
                || w.TryCast<HideoutGameWorld>() != null
                || Plugin.mode.Value == HudMode.Vanilla
                || p.HealthController == null
                || !p.HealthController.IsAlive
            )
            {
                if (world || local != null)
                    Clear();
                return;
            }
            if (world != w || me != p)
            {
                Clear();
                world = w;
            }
            me = p;
            local = p.ProfileId;
            var h = p.HealthController;
            var v = h.GetBodyPartHealth(EBodyPart.Common, false);
            var energy = h.Energy;
            var hydration = h.Hydration;
            maxFood = Mathf.RoundToInt(energy.Maximum);
            maxWater = Mathf.RoundToInt(hydration.Maximum);
            hp = Mathf.CeilToInt(v.Current);
            max = Mathf.RoundToInt(v.Maximum);
            food = Mathf.CeilToInt(energy.Current);
            water = Mathf.CeilToInt(hydration.Current);
            BindNativePanels(p);
            ReadWeight(p);
            try
            {
                ReadGrenades(p);
            }
            catch (Exception ex)
            {
                currentGrenade = priorGrenade = null;
                if (!grenadeWarning)
                    Debug.LogWarning("[Resonance HUD] grenade hands: " + ex.Message);
                grenadeWarning = true;
            }
            hpRate = h.HealthRate;
            foodRate = h.EnergyRate;
            waterRate = h.HydrationRate;
            bearing = (int)p.transform.eulerAngles.y;
            if (Plugin.mode.Value != HudMode.Full)
                stance = stanceHead = feetBar = handsBar = null;
            gun = "";
            var mount =
                Plugin.weapon.Value && p.MovementContext?.IsStationaryWeaponInHands == true
                    ? p.MovementContext.StationaryWeapon
                    : null;
            var hands = p.HandsController;
            var held = hands?.Item;
            bool holdingGrenade =
                hands?.TryCast<Player.BaseGrenadeHandsController>() != null
                || held?.TryCast<ThrowWeap>() != null;
            var heldWeapon =
                Plugin.weapon.Value && !holdingGrenade ? held?.TryCast<Weapon>() : null;
            var stationary =
                mount?.Item?.TryCast<Weapon>()
                ?? (heldWeapon?.IsStationaryWeapon == true ? heldWeapon : null);
            if (!mount && stationary == null)
                mountedIndicator = default;
            if (mount || stationary != null)
            {
                carry = default;
                ResetMotion();
                ReadMounted(stationary, mount);
            }
            else if (heldWeapon is { } item)
            {
                carry = default;
                var mag = item.GetCurrentMagazine();
                Feed mode = DetectFeed(item, mag);
                if (mode is Feed.Magazine or Feed.Hybrid)
                    ReadInventory(p, item, mag);
                else if (lastWeapon != item.Pointer || mode != feed)
                {
                    inserted = null;
                    reserves.Clear();
                    previous.Clear();
                    lastWeapon = IntPtr.Zero;
                    motionStart = -10;
                }
                RequestIcon(item);
                bool detachable = item.GetMagazineSlot() != null;
                int sampled = SampleGun(
                    p,
                    item,
                    mag,
                    mag?.Count ?? (detachable ? 0 : item.ChamberAmmoCount),
                    out bool sameMag,
                    out bool loading
                );
                if (mode != feed || feedMag != (mag?.Pointer ?? IntPtr.Zero))
                    ForgetLauncher();
                if (!sameMag || mode != feed || inGL || !hasChamber)
                    bonusDisplay = default;
                classified = true;
                feed = mode;
                feedMag = mag?.Pointer ?? IntPtr.Zero;
                capacity = mag?.MaxCount ?? (detachable ? 0 : (item.Chambers?.Length ?? 0));
                gun = DisplayName(item, "—");
                caliber = HudRules.Caliber(item.AmmoCaliber);
                if (mode is Feed.Signal or Feed.Barrel or Feed.Cylinder or Feed.Disposable)
                    SampleCount(sampled, sameMag);
                if (mode == Feed.Signal)
                {
                    rounds = capacity = 0;
                    liveMagazine = null;
                    emptyAmmo = chamberBonus = false;
                    ammo = "—";
                }
                else if (mode is Feed.Barrel or Feed.Cylinder or Feed.Disposable)
                {
                    chamberBonus = false;
                    emptyAmmo = rounds == 0;
                    ammo = "—";
                    try
                    {
                        ReadLauncher(
                            p,
                            item,
                            mag,
                            mode == Feed.Cylinder
                                ? mag.TryCast<CylinderMagazine>().Camoras.Length
                                : item.Chambers.Length
                        );
                    }
                    catch (Exception e)
                    {
                        ForgetLauncher();
                        WarnMotion(e);
                    }
                }
                else
                {
                    if (
                        (mode != Feed.Magazine || looseAction || HudRules.ShotShell(caliber))
                        && now >= nextShells
                    )
                        ScanShells(p, item);
                    var chambers = item.Chambers;
                    hasChamber = chambers?.Length == 1;
                    var chamber = (
                        hasChamber ? chambers[0]
                        : item.HasChambers ? item.FirstLoadedChamberSlot
                        : null
                    )?.ContainedItem?.TryCast<Ammo>();
                    bool live = chamber != null && !chamber.IsUsed;
                    bool eligible = hasChamber && (detachable || mag != null) && live;
                    chamberBonus = ConfirmChamber(
                        eligible && !chamberBonus
                            ? hands?.TryCast<Player.FirearmController>()
                            : null,
                        eligible ? chamber : null,
                        item.BoltAction || CellRow
                    );
                    bonusDisplay.Sample(
                        chamberBonus,
                        hasChamber
                            && mag != null
                            && !item.BoltAction
                            && !CellRow
                            && !loading
                            && !magSwap
                            && !looseAction
                            && !jam.active
                            && !inGL,
                        sampled,
                        now
                    );
                    if (sameMag && hasChamber && !magSwap && !inGL && (CellRow || item.BoltAction))
                        sampled = cycle.VisibleCount(rounds, sampled, loading);
                    SampleCount(sampled, sameMag);
                    if (hasChamber)
                        live = chamberBonus;
                    var nextRound = live ? chamber : mag?.Cartridges?.Last;
                    emptyAmmo = HudRules.EmptyAmmo(
                        rounds,
                        live,
                        mag != null || !detachable && item.HasChambers
                    );
                    ammo = DisplayName(nextRound, "—");
                }
                fire = item.SelectedFireMode switch
                {
                    Weapon.EFireMode.fullauto => "AUTO",
                    Weapon.EFireMode.single or Weapon.EFireMode.semiauto => "SEMI",
                    Weapon.EFireMode.burst => "BURST",
                    Weapon.EFireMode.doubleaction => "DA",
                    Weapon.EFireMode.doublet => "2×",
                    var other => other.ToString().ToUpperInvariant(),
                };

                carry.Remember(gun, now);
            }
            else
            {
                gunController = IntPtr.Zero;
                jam = default;
                gun = carry.WhileSwitching(holdingGrenade, held == null, now);
                liveMagazine = null;
                if (gun == "")
                {
                    ResetMotion();
                    zeroWeapon = IntPtr.Zero;
                    zeroMeters = zeroDir = 0;
                }
            }
            UpdateFriends();
            SampleOneFriend();
        }
        catch (Exception e)
        {
            friends.Clear();
            FreeOutline();
            if (!broken)
                Debug.LogWarning("[Resonance HUD] " + e);
            broken = true;
            next = now + 1;
        }
    }

    static HudRules.MountedIndicator mountedIndicator;
    static bool mountWarning;

    static void ReadMounted(Weapon item, EFT.Interactive.StationaryWeapon mount)
    {
        // Count only the mounted belt and its own chamber.
        lastWeapon = IntPtr.Zero;
        inserted = null;
        motionStart = -10;
        previous.Clear();
        reserves.Clear();
        zeroWeapon = IntPtr.Zero;
        zeroMeters = zeroDir = 0;
        bonusDisplay = default;
        chamberBonus = false;
        fire = Plugin.L("MOUNTED", "固定武器", "СТАНКОВОЕ");
        gun = DisplayName(item, fire);
        ammo = "—";
        caliber = "";
        emptyAmmo = false;
        if (item == null || iconWeapon != item.Pointer)
        {
            gunItem = null;
            gunView = null;
            iconWeapon = IntPtr.Zero;
        }
        rounds = -1;
        capacity = 0;
        void Warn(Exception e)
        {
            if (!mountWarning)
                Debug.LogWarning("[Resonance HUD] mounted weapon " + e.Message);
            mountWarning = true;
        }
        // ObserverMagazineAmmoCount is replicated spectator state, not the local belt.
        if (mount)
        {
            try
            {
                rounds = mount.GetMagazineCount();
            }
            catch (Exception e)
            {
                Warn(e);
            }
        }
        if (item == null)
        {
            mountedIndicator = default;
            return;
        }
        try
        {
            var mag = item.GetCurrentMagazine();
            int limit = mag?.MaxCount ?? 0;
            int beltCount = mag?.Count ?? -1;
            (rounds, capacity) = HudRules.MountedAmmo(rounds, beltCount, 0, limit);
            if (rounds < 0)
                rounds = item.GetCurrentMagazineCount();
            if (capacity == 0)
                capacity = HudRules.MountedAmmo(rounds, -1, item.GetMaxMagazineCount(), 0).capacity;
            RequestIcon(item);
            caliber = HudRules.Caliber(item.AmmoCaliber);
            var chambers = item.Chambers;
            int slots = chambers?.Length ?? 0;
            var round = slots == 1 ? chambers[0]?.ContainedItem?.TryCast<Ammo>() : null;
            bool live = round != null && !round.IsUsed && item.ChamberAmmoCount == 1;
            emptyAmmo = HudRules.EmptyAmmo(rounds, live, capacity > 0);
            ammo = DisplayName(live ? round : mag?.Cartridges?.Last, "—");
            chamberBonus = mountedIndicator.Sample(
                item.Pointer,
                mag?.Pointer ?? IntPtr.Zero,
                rounds,
                beltCount,
                slots,
                live,
                now
            );
        }
        catch (Exception e)
        {
            mountedIndicator = default;
            Warn(e);
        }
    }

    static void Box(float x, float y, float w, float h, int c, float a = 1)
    {
        GUI.color = new Color((c >> 16) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f, a);
        GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
    }

    static void Label(
        float x,
        float y,
        float width,
        string text,
        int size = 14,
        int color = White,
        float alpha = 1
    )
    {
        var style = styles[size];
        if (style == null)
        {
            style = styles[size] = new GUIStyle(GUI.skin.label)
            {
                fontSize = size,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Clip,
            };
            style.normal.textColor = Color.white;
        }
        GUI.color = new Color(
            (color >> 16) / 255f,
            (color >> 8 & 255) / 255f,
            (color & 255) / 255f,
            alpha
        );
        GUI.Label(new Rect(x, y, width, size + 8), text, style);
    }

    sealed class GrenadeView
    {
        internal ThrowWeap item;
        internal string key,
            label;
        internal int amount;
        internal NativePicture icon = new();
    }

    static GrenadeView currentGrenade,
        priorGrenade;
    static float grenadeStart = -1;
    static bool grenadeSwitch,
        grenadeWarning;

    static void ReadGrenades(Player p)
    {
        if (!Plugin.grenades.Value)
        {
            currentGrenade = priorGrenade = null;
            return;
        }
        var hands = p.HandsController;
        var held =
            hands?.TryCast<Player.BaseGrenadeHandsController>()?.Item
            ?? hands?.Item?.TryCast<ThrowWeap>();
        var first = held;
        int amount = 0;
        bool heldListed = false;
        try
        {
            var list =
                p.InventoryController == null
                    ? null
                    : InventoryExtension.GetThrowablePriorityGrenadesList(p.InventoryController);
            if (first == null && list != null && list.Count > 0)
                first = list[0];
            if (list != null && first != null)
                foreach (var grenade in list)
                {
                    if (grenade == null || grenade.StringTemplateId != first.StringTemplateId)
                        continue;
                    amount++;
                    if (held != null && grenade.Id.Equals(held.Id))
                        heldListed = true;
                }
        }
        catch (Exception ex)
        {
            if (!grenadeWarning)
                Debug.LogWarning("[Resonance HUD] grenade list: " + ex.Message);
            grenadeWarning = true;
            first = held;
            heldListed = false;
            amount = 0;
        }
        if (held != null && !heldListed)
            amount++;
        string key = first?.StringTemplateId;
        var old = currentGrenade;
        if (old?.key == key && amount == (old?.amount ?? 0))
        {
            if (old != null)
                old.item = first;
            return;
        }
        priorGrenade = old;
        currentGrenade =
            first == null
                ? null
                : new GrenadeView
                {
                    key = key,
                    item = first,
                    label = DisplayName(first, "—"),
                    amount = amount,
                };
        grenadeSwitch = old != null && old.key != key && key != null;
        grenadeStart = old != null ? Time.unscaledTime : -1;
    }

    static void GrenadeRow(bool demo)
    {
        int grenadeInk = Tint(Shade.Grenade, White);
        if (demo)
        {
            if (
                currentGrenade == null
                || !currentGrenade.icon.Draw(
                    currentGrenade.item,
                    new Rect(0, 0, 28, 32),
                    1,
                    false,
                    Shade.Grenade
                )
            )
            {
                Box(6, 10, 16, 18, grenadeInk);
                Box(10, 5, 8, 5, grenadeInk);
                Box(14, 4, 10, 2, grenadeInk);
                Box(22, 5, 2, 12, grenadeInk);
            }
            Readout(32, 5, 56, currentGrenade?.label ?? "F-1", 16, grenadeInk);
            Readout(91, 5.5f, 14, "×", 15, Tint(Shade.Grenade, 0x90ffed));
            Readout(107, 2.5f, 32, HudRules.CountText(currentGrenade?.amount ?? 2), 21, grenadeInk);
            return;
        }
        var a = priorGrenade;
        var b = currentGrenade;
        float t = HudRules.GrenadeSlide(Time.unscaledTime - grenadeStart);
        if (t >= 1)
            priorGrenade = a = null;
        if (a == null && b == null)
            return;
        void Slide(GrenadeView v, float offset)
        {
            if (v == null)
                return;
            v.icon.Draw(v.item, new Rect(offset, 0, 28, 32), 1, false, Shade.Grenade);
            if (grenadeSwitch)
                Readout(offset + 32, 5, 56, v.label, 16, grenadeInk);
        }
        GUI.BeginGroup(new Rect(0, 0, grenadeSwitch ? 89 : 29, 32));
        try
        {
            float pitch = grenadeSwitch ? 92 : 32;
            Slide(a, -pitch * t);
            Slide(b, pitch * (1 - t));
        }
        finally
        {
            GUI.EndGroup();
        }
        var view = b ?? a;
        float alpha = b == null ? 1 - t : 1;
        if (!grenadeSwitch)
            Readout(32, 5, 56, view.label, 16, grenadeInk, alpha);
        Readout(91, 5.5f, 14, "×", 15, Tint(Shade.Grenade, 0x90ffed), alpha);
        GUI.BeginGroup(new Rect(107, 2.5f, 32, 28));
        try
        {
            if (grenadeSwitch && a != null && a.amount != b.amount)
            {
                Readout(0, 28 * t, 32, HudRules.CountText(a.amount), 21, grenadeInk);
                Readout(0, 28 * (t - 1), 32, HudRules.CountText(b.amount), 21, grenadeInk);
            }
            else
                Readout(
                    0,
                    0,
                    32,
                    HudRules.CountText((t < .5f && a != null ? a : view).amount),
                    21,
                    grenadeInk,
                    alpha
                );
        }
        finally
        {
            GUI.EndGroup();
        }
    }

    static void WeaponBlock(
        bool demo,
        string gun,
        string caliber,
        string ammo,
        int rounds,
        int capacity
    )
    {
        const float u = 0,
            right = HudRules.PanelWidth,
            baseY = 76;
        if (demo && !ShowGun(u, baseY - 6))
        {
            Readout(u, baseY - 60, 186, gun, 32, Tint(Shade.Gun, White));
        }
        else if (!demo && !ShowGun(u, baseY - 6))
            Readout(u, baseY - 60, 186, gun, 26, Tint(Shade.Gun, White));
        Readout(u, baseY + 5, 156, gun, 23, Tint(Shade.Gun, White));
        bool empty = !demo && (inGL ? !glLoaded : emptyAmmo);
        if (!demo && inGL)
        {
            caliber = empty ? glText : "";
            ammo = glText;
        }
        if (empty)
            ammo = "EMPTY";
        if (!demo && !inGL && feed == Feed.Signal)
        {
            Readout(0, 111, 156, caliber, 16, Tint(Shade.Ammo, White));
        }
        else if (!demo && !inGL && feed == Feed.Barrel && tubes == 2)
        {
            Readout(0, 107, 156, leftBarrel, 13, BarrelTint(0));
            Readout(0, 124, 156, rightBarrel, 13, BarrelTint(1));
        }
        else
        {
            float ammoX = 0;
            if (!demo && !inGL && GrenadeStock)
            {
                ammoX = 53;
                Readout(u, baseY + 35, 50, Plugin.L("NOW", "当前", "СЕЙЧАС"), 12, 0xc4d1d3);
            }
            else if (caliber.Length > 0 && !ammo.Contains(caliber))
            {
                ammoX =
                    caliber.Length <= 5 ? 58
                    : caliber.Length <= 7 ? 75
                    : 85;
                Readout(u, baseY + 35, ammoX - 5, caliber, 16, Tint(Shade.Ammo, White));
            }
            Readout(
                u + ammoX,
                baseY + 35,
                156 - ammoX,
                ammo,
                17,
                empty ? Tint(Shade.Empty, 0xff6552) : Tint(Shade.Ammo, 0xb5fff3)
            );
        }
        if (demo)
            Readout(
                right - 146,
                baseY - 75,
                146,
                "AUTO   |   50 m",
                16,
                Tint(Shade.Fire, 0x90ffed),
                1,
                true,
                TextAnchor.MiddleRight
            );
        else
            FireLine(right, baseY - 75);
        Box(u, baseY, HudRules.PanelWidth, 1, White, 0.74f);
        slotIndex = 12;
        if (!demo && !inGL && feed == Feed.Signal)
        {
            Readout(192, 26, 149, "SINGLE USE", 21, White, 1, true, TextAnchor.MiddleRight);
            return;
        }
        Counter(right, baseY, rounds, capacity, demo);
        slotIndex = 32;
        if (
            !demo
            && !inGL
            && (
                feed != Feed.Magazine
                || looseAction
                || shells.Count > 0 && HudRules.ShotShell(caliber)
            )
        )
        {
            DrawLauncher();
            return;
        }

        if (demo)
        {
            for (int j = 0; j < 3; j++)
            {
                float mx = right - 124 + j * 40;
                GUI.color = Ink(Shade.Mag, Color.white);
                GUI.DrawTexture(new Rect(mx + 5, baseY + 6, 30, 34), Icon(3));
                Readout(
                    mx,
                    baseY + 46,
                    40,
                    j == 2 ? "16" : "30",
                    15,
                    Tint(Shade.Mag, White),
                    1,
                    true,
                    TextAnchor.MiddleCenter
                );
            }
            return;
        }
        ReserveStrip(false);
    }

    internal static readonly Rect[] defaults = new Rect[Plugin.places.Length],
        placed = new Rect[Plugin.places.Length];

    internal static void Widgets(float W, float H, bool demo)
    {
        if (demo)
            PlaceExtras(W, H, true);
        // Keep transient ammo animation labels separate from reserves, optics and grenades.
        slotIndex = 0;
        float k = Scale,
            x = Plugin.left.Value,
            y = H - Plugin.bottom.Value;
        var style = Plugin.vitalStyle.Value;
        float step = style == VitalStyle.Compact ? 46 : 58;
        float l = x + 165,
            t;
        // Keep the readout clear of the native stance and stamina panels.
        if (stance && stance.gameObject.activeInHierarchy)
        {
            var bounds = stance.rect;
            float edge = stance.TransformPoint(new Vector3(bounds.xMax, bounds.center.y, 0)).x / k;
            if (edge > 0 && edge < W * .35f)
                l = Mathf.Max(l, edge + 12);
        }
        float Factor(int i) => (demo ? Plugin.draftSize[i] : Plugin.places[i].Size.Value) * .01f;
        bool Visible(int i) =>
            demo
            || (
                i switch
                {
                    0 => Plugin.showHealth.Value,
                    1 => Plugin.showEnergy.Value,
                    2 => Plugin.showWater.Value,
                    4 => Plugin.showWeight.Value,
                    _ => true,
                }
            );
        float Space(int i, float h, float gap = 0) => Visible(i) ? h * Factor(i) + gap : 0;
        float baseline;
        if (style == VitalStyle.Standard)
        {
            float top = 0,
                bottom = 0;
            if (stance && stance.gameObject.activeInHierarchy)
            {
                var head = stanceHead ? stanceHead : stance;
                top = H - head.TransformPoint(new Vector3(0, head.rect.yMax, 0)).y / k;
                bottom = Mathf.Max(LowerEdge(feetBar, k, H), LowerEdge(handsBar, k, H));
                if (bottom <= 0)
                    bottom = LowerEdge(stance, k, H);
            }
            var layout = HudRules.VitalLayout(
                top,
                bottom,
                H,
                Plugin.bottom.Value,
                Plugin.vitalY.Value
            );
            l = Mathf.Clamp(l + Plugin.vitalX.Value, 0, W - BarWidth);
            float row = layout.row / (HudRules.DefaultScale * .01f);
            float cursor = layout.top,
                total = Math.Max(
                    0,
                    Space(0, row, layout.gap)
                        + Space(1, row, layout.gap)
                        + Space(2, row, layout.gap)
                        + Space(4, row, layout.gap)
                        - layout.gap
                );
            cursor = Mathf.Clamp(cursor, 0, Math.Max(0, H - total));
            for (int j = 0; j < 4; j++)
            {
                int i = j == 3 ? 4 : j;
                defaults[i] = new Rect(l, cursor, BarWidth, row);
                cursor += Space(i, row, layout.gap);
            }
            var native = HudRules.VitalLayout(top, bottom, H, Plugin.bottom.Value, 0);
            baseline = native.top + 4 * native.row + 3 * native.gap;
        }
        else
        {
            float width =
                style == VitalStyle.Icons ? 48
                : style == VitalStyle.Compact ? 186
                : 224;
            l = Mathf.Clamp(l + Plugin.vitalX.Value, 0, W - width);
            float extent = Space(0, step) + Space(1, step) + Space(2, step) + Space(4, 42);
            baseline = y - 12;
            t = Mathf.Clamp(baseline - extent + Plugin.vitalY.Value, 4, H - extent);
            for (int i = 0; i < 3; i++)
            {
                defaults[i] = new Rect(l, t, width, step);
                t += Space(i, step);
            }
            defaults[4] = new Rect(Math.Min(W - BarWidth, l), t, BarWidth, 42);
        }
        // The last visible magazine digits end at 140. Keep the extra editor padding below them.
        defaults[3] = new Rect(
            W - 41 - HudRules.PanelWidth * Factor(3),
            baseline - 140 * Factor(3),
            HudRules.PanelWidth + 3,
            148
        );
        for (int i = 0; i < 6; i++)
        {
            if (i == 5)
            {
                var dock = placed[3];
                bool manual = demo
                    ? Plugin.draftX[i] >= 0 || Plugin.draftY[i] >= 0
                    : Plugin.places[i].X.Value >= 0 || Plugin.places[i].Y.Value >= 0;
                bool hasGrenade = demo || Plugin.grenades.Value && currentGrenade != null;

                var row = HudRules.OpticDock(
                    dock.x,
                    dock.y,
                    H,
                    Factor(3),
                    Factor(i),
                    Plugin.grenadeLeft.Value,
                    manual,
                    hasGrenade
                );
                defaults[i] = new Rect(row.grenadeX, row.grenadeY, 139, 32);
                opticDivider = row.divider;
                defaults[8] = new Rect(row.opticX, row.opticY - 11 * Factor(8), 76, 22);
            }
            if (!Visible(i))
                continue;
            var basis = defaults[i];
            var cfg = Plugin.places[i];
            int size = demo ? Plugin.draftSize[i] : cfg.Size.Value;
            int ax = demo ? Plugin.draftX[i] : cfg.X.Value,
                ay = demo ? Plugin.draftY[i] : cfg.Y.Value;
            float factor = size * .01f,
                w = basis.width * factor,
                h = basis.height * factor;
            float px = HudRules.DecodeAxis(ax, W - w, basis.x),
                py = HudRules.DecodeAxis(ay, H - h, basis.y);
            placed[i] = new Rect(px, py, w, h);
            if (
                Event.current.type != EventType.Repaint
                || !demo
                    && (
                        i == 3 && (!Plugin.weapon.Value || gun == "")
                        || i == 5 && !Plugin.grenades.Value
                    )
            )
                continue;
            var prior = GUI.matrix;
            var color = GUI.color;
            try
            {
                GUI.matrix =
                    prior
                    * Matrix4x4.TRS(
                        new Vector3(px, py, 0),
                        Quaternion.identity,
                        new Vector3(factor, factor, 1)
                    );
                if (i == 5)
                {
                    slotIndex = 72;
                    GrenadeRow(demo);
                }
                else if (i == 4)
                    WeightBar(0, 0, basis.height, demo);
                else if (i == 3)
                {
                    if (demo && gun == "")
                        WeaponBlock(true, "M4A1", "5.56×45", "SOST", 27, 30);
                    else if (demo && feed == Feed.Magazine && !inGL)
                        WeaponBlock(
                            true,
                            gun,
                            caliber,
                            emptyAmmo || ammo == "—" ? "FMJ" : ammo,
                            27,
                            30
                        );
                    else
                        WeaponBlock(false, gun, caliber, ammo, rounds, capacity);
                }
                else
                {
                    int value = demo
                        ? (
                            i == 0 ? 394
                            : i == 1 ? 72
                            : 34
                        )
                        : (
                            i == 0 ? hp
                            : i == 1 ? food
                            : water
                        );
                    int limit = demo
                        ? (i == 0 ? 440 : 100)
                        : (
                            i == 0 ? max
                            : i == 1 ? maxFood
                            : maxWater
                        );
                    float rate = demo
                        ? (
                            i == 0 ? 1.2f
                            : i == 1 ? -3.75f
                            : -3.16f
                        )
                        : (
                            i == 0 ? hpRate
                            : i == 1 ? foodRate
                            : waterRate
                        );
                    int tint =
                        i == 0 ? 0xbde45e
                        : i == 1 ? 0xffc454
                        : 0x65d7ff;
                    if (style == VitalStyle.Standard)
                        VitalBar(i, 0, 0, basis.height, value, limit, rate, tint, demo);
                    else
                        Vital(i, 0, 0, value, limit, rate, tint);
                }
            }
            finally
            {
                GUI.matrix = prior;
                GUI.color = color;
            }
        }
    }

    public static void Draw()
    {
        if (
            Event.current.type != EventType.Repaint
            || !me
            || Cursor.visible
            || Plugin.mode.Value == HudMode.Vanilla
            || !me.gameObject.activeInHierarchy
            || me.HealthController?.IsAlive != true
            || Screen.width < 1
            || Screen.height < 1
        )
            return;
        var old = GUI.matrix;
        var c = GUI.color;
        try
        {
            float k = Scale,
                W = Screen.width / k,
                H = Screen.height / k,
                x = Plugin.left.Value,
                y = H - Plugin.bottom.Value;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(k, k, 1));
            var anchor = new Vector2(W / 2, H / 2);
            var cam = View();
            PlaceExtras(W, H, false);
            if (cam)
            {
                bearing = Mathf.RoundToInt(cam.transform.eulerAngles.y) % 360;
                if (Plugin.outlines.Value)
                    Outline(cam);
                if (Plugin.aim.Value)
                    Aim(cam, W, H, ref anchor);
            }
            Widgets(W, H, false);
            ExtraWidgets(W, H, false, anchor);
        }
        catch (Exception e)
        {
            if (!drawFailed)
                Debug.LogWarning("[Resonance HUD] draw " + e);
            drawFailed = true;
        }
        finally
        {
            GUI.color = c;
            GUI.matrix = old;
        }
    }
}

// Build the existing two-weight alpha atlas once from the local Windows font.
// No font file is packaged. Keep the vector fallback on machines without DIN.
public static class LocalDigits
{
    const string Lib = "gdi32.dll",
        Face = "DIN Next LT Pro";

    [DllImport(Lib)]
    static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport(Lib)]
    static extern bool DeleteDC(IntPtr dc);

    [DllImport(Lib)]
    static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);

    [DllImport(Lib)]
    static extern bool DeleteObject(IntPtr obj);

    [DllImport(Lib)]
    static extern IntPtr CreateDIBSection(
        IntPtr dc,
        int[] info,
        uint usage,
        out IntPtr data,
        IntPtr section,
        uint offset
    );

    [DllImport(Lib, CharSet = CharSet.Unicode)]
    static extern IntPtr CreateFontW(
        int height,
        int width,
        int angle,
        int orientation,
        int weight,
        uint italic,
        uint under,
        uint strike,
        uint charset,
        uint output,
        uint clip,
        uint quality,
        uint pitch,
        string face
    );

    [DllImport(Lib, CharSet = CharSet.Unicode)]
    static extern int GetTextFaceW(IntPtr dc, int size, System.Text.StringBuilder face);

    [DllImport(Lib)]
    static extern int SetTextColor(IntPtr dc, int color);

    [DllImport(Lib)]
    static extern int SetBkMode(IntPtr dc, int mode);

    [DllImport(Lib, CharSet = CharSet.Unicode)]
    static extern bool TextOutW(IntPtr dc, int x, int y, string text, int count);

    [DllImport(Lib)]
    static extern uint SetTextAlign(IntPtr dc, uint align);

    [DllImport(Lib)]
    static extern bool GdiFlush();

    public static byte[] TryBake()
    {
        const int w = 640,
            h = 112;
        IntPtr dc = IntPtr.Zero,
            bitmap = IntPtr.Zero;
        try
        {
            dc = CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero)
                return null;
            bitmap = CreateDIBSection(
                dc,
                new[] { 40, w, h, 0x200001, 0, 0, 0, 0, 0, 0 },
                0,
                out var ptr,
                IntPtr.Zero,
                0
            );
            if (
                bitmap == IntPtr.Zero
                || ptr == IntPtr.Zero
                || SelectObject(dc, bitmap) == IntPtr.Zero
            )
                return null;
            int[] pixels = new int[w * h];
            Marshal.Copy(pixels, 0, ptr, pixels.Length);
            SetBkMode(dc, 1);
            SetTextColor(dc, 0xffffff);
            SetTextAlign(dc, 24);
            for (int row = 0; row < 2; row++)
            {
                var font = CreateFontW(
                    -44,
                    0,
                    0,
                    0,
                    row == 0 ? 700 : 400,
                    0,
                    0,
                    0,
                    1,
                    0,
                    0,
                    4,
                    0,
                    Face
                );
                if (font == IntPtr.Zero)
                    return null;
                var old = SelectObject(dc, font);
                try
                {
                    var face = new System.Text.StringBuilder(64);
                    if (
                        old == IntPtr.Zero
                        || GetTextFaceW(dc, 64, face) == 0
                        || face.ToString() != Face
                    )
                        return null;
                    const string symbols = "0123456789./kg-";
                    for (int i = 0; i < symbols.Length; i++)
                        if (!TextOutW(dc, 40 * i + 4, 37 + 56 * row, symbols[i].ToString(), 1))
                            return null;
                }
                finally
                {
                    SelectObject(dc, old);
                    DeleteObject(font);
                }
            }
            GdiFlush();
            Marshal.Copy(ptr, pixels, 0, pixels.Length);
            var a = new byte[pixels.Length];
            for (int i = 0; i < a.Length; i++)
                a[i] = (byte)(pixels[i] & 255);
            return a;
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            if (dc != IntPtr.Zero)
                DeleteDC(dc);
            if (bitmap != IntPtr.Zero)
                DeleteObject(bitmap);
        }
    }
}
