using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Ballistics;
using EFT.Counters;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

namespace ResonanceHUD;

using static ResonanceHUD.Plugin;

// Bind local health panels and render health, energy, hydration and weight.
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

    static void ReadPlayerStance(BattleStancePanel panel)
    {
        stance = panel.GetComponent<RectTransform>();
        feetBar = LegacyRead<UnityEngine.UI.Image >(panel, "_sprintFillImage")?.rectTransform;
        handsBar = LegacyRead<UnityEngine.UI.Image >(panel, "_handsFillImage")?.rectTransform;
        stanceHead = null;
        // Use the tallest pose slot so crouching does not move the entire HUD.
        var slots = LegacyRead<System.Collections.Generic.List<EFT.UI.BattleStance> >(panel, "_battleStances");
        float highest = float.MinValue;
        if (slots == null)
        {
            return;
        }
        for (int i = 0; i < slots.Count; i++)
        {
            var obj = slots[i]?.StanceObject;
            if (!obj)
            {
                continue;
            }
            var rt = obj.GetComponent<RectTransform>();
            if (!rt || rt.rect.height < 1)
            {
                continue;
            }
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
        {
            return 0;
        }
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
        return cycle.Read(liveRound?.HudId() ?? IntPtr.Zero, loading, manual);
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
            BattleUI.color = Color.white;
            return;
        }
        float step = Plugin.vitalStyle.Value == VitalStyle.Compact ? 46 : 58;
        DrawVitalValue(0, 45, 190, 394, 440, 1.2f, 0xbde45e);
        DrawVitalValue(1, 45, 190 + step, 72, 100, -3.75f, 0xffd47c);
        DrawVitalValue(2, 45, 190 + 2 * step, 34, 100, -3.16f, 0x65d7ff);
        WeightBar(45, 190 + 3 * step, 42, true);
        BattleUI.color = Color.white;
    }

    static Sprite nativeUp,
        nativeDown;

    static void BindNativePanels(Player player)
    {
        if (now < scan)
        {
            return;
        }
        scan = now + 1;
        bool needsStance = Plugin.mode.Value == HudMode.Full && !stance;
        if (!needsStance && weightPanel && nativeUp && nativeDown)
        {
            return;
        }
        try
        {
            if (!CommonUI.Instantiated)
            {
                return;
            }
            var ui = CommonUI.Instance;
            if (!ui)
            {
                return;
            }
            if (needsStance)
            {
                var battle = ui.EftBattleUIScreen;
                var panel = battle ? LegacyRead<EFT.UI.BattleStancePanel >(battle, "_battleStancePanel") : null;
                if (panel && LegacyRead<EFT.Player >(panel, "_player") == player)
                {
                    ReadPlayerStance(panel);
                }
            }
            if (weightPanel && nativeUp && nativeDown)
            {
                return;
            }
            var inventory = ui.InventoryScreen;
            var items = inventory ? LegacyRead<EFT.UI.ItemsPanel >(inventory, "_itemsPanel") : null;
            var health = items ? LegacyRead<EFT.UI.Health.HealthParametersPanel >(items, "_healthParametersPanel") : null;
            if (!health)
            {
                return;
            }
            if (!weightPanel && LegacyRead<EFT.UI.Health.HealthParameterPanel >(health, "_weight"))
            {
                weightPanel = LegacyRead<EFT.UI.Health.HealthParameterPanel >(health, "_weight");
                nextPalette = 0;
            }
            if (!nativeUp || !nativeDown)
            {
                var arrows = LegacyRead<EFT.UI.Health.BuffableHealthParameterPanel >(health, "_overallHealth");
                if (!arrows || !LegacyRead<UnityEngine.UI.Image >(arrows, "_upBuffArrow") || !LegacyRead<UnityEngine.UI.Image >(arrows, "_downBuffArrow"))
                {
                    arrows = LegacyRead<EFT.UI.Health.BuffableHealthParameterPanel >(health, "_energy");
                }
                if (arrows && LegacyRead<UnityEngine.UI.Image >(arrows, "_upBuffArrow") && LegacyRead<UnityEngine.UI.Image >(arrows, "_downBuffArrow"))
                {
                    nativeUp = LegacyRead<UnityEngine.UI.Image >(arrows, "_upBuffArrow").sprite;
                    nativeDown = LegacyRead<UnityEngine.UI.Image >(arrows, "_downBuffArrow").sprite;
                }
            }
        }
        catch (Exception e)
        {
            scan = now + 10;
            if (!arrowError)
            {
                Debug.LogWarning("[Resonance HUD] native panels unavailable: " + e.Message);
            }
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
            {
                return false;
            }
            var tex = sprite.texture;
            var src = sprite.textureRect;
            if (src.width <= 0 || src.height <= 0)
            {
                return false;
            }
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
            BattleUI.DrawTextureWithTexCoords(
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
            {
                Debug.LogWarning("[Resonance HUD] fallback arrows " + e.Message);
            }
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
            {
                return;
            }
            var b = phys.BaseOverweightLimits;
            if (!float.IsFinite(b.y) || b.y <= 0)
            {
                return;
            }
            float kg =
                p.Skills?.StrengthBuffElite?.Value == true
                    ? inv.TotalWeightEliteSkill.Value
                    : inv.TotalWeight.Value;
            if (!float.IsFinite(kg) || kg < 0)
            {
                return;
            }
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
                    var a = LegacyRead<UnityEngine.Color >(weightPanel, "_warningColor");
                    var z = LegacyRead<UnityEngine.Color >(weightPanel, "_alternativeWarningColor");
                    if (Rgb(a) != 0 && Rgb(z) != 0 && Rgb(a) != Rgb(z))
                    {
                        bool red = a.r - a.g > z.r - z.g;
                        amberWeight = Rgb(red ? z : a);
                        redWeight = Rgb(red ? a : z);
                    }
                    var plain = LegacyRead<UnityEngine.Color >(weightPanel, "_defaultColor");
                    if (plain.grayscale > .3f)
                    {
                        normalWeight = Rgb(plain);
                    }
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
                && Math.Abs(LegacyRead<System.Single >(weightPanel, "_cachedCurrentValue") - kg) < .06f
                && LegacyRead<TMPro.TMP_Text >(weightPanel, "_currentValue")
            )
            {
                weightColor = Rgb(LegacyRead<TMPro.TMP_Text >(weightPanel, "_currentValue").color);
            }
        }
        catch (Exception e)
        {
            if (!weightError)
            {
                Debug.LogWarning("[Resonance HUD] weight " + e.Message);
            }
            weightError = true;
        }
    }

    static Color Symbol(int rgb, float alpha = 1) =>
        ((rgb >> 16) * 299 + (rgb >> 8 & 255) * 587 + (rgb & 255) * 114) < 108000
            ? new Color(.98f, .99f, 1, alpha)
            : new Color(.03f, .06f, .075f, alpha);

    static void DrawDown(float x, float y, int tint)
    {
        BattleUI.color = new Color(.02f, .05f, .07f, .8f);
        if (!NativeArrow(x - 5, y - 4, 10, false))
        {
            BattleUI.DrawTexture(new Rect(x - 5, y - 4, 10, 10), Icon(7));
        }
        BattleUI.color = new Color(
            (tint >> 16) / 255f,
            (tint >> 8 & 255) / 255f,
            (tint & 255) / 255f
        );
        if (!NativeArrow(x - 5, y - 5, 10, false))
        {
            BattleUI.DrawTexture(new Rect(x - 5, y - 5, 10, 10), Icon(7));
        }
    }

    static void WeightBar(float x, float y, float h, bool demo)
    {
        if (!demo && weightMax <= 0)
        {
            return;
        }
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
            {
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
            BattleUI.color = new Color(.02f, .05f, .07f, .8f);
            for (int j = 0; j < 4; j++)
            {
                BattleUI.DrawTexture(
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
            }
            BattleUI.color = ink;
            BattleUI.DrawTexture(r, kettlebell);
        }
        else
        {
            DrawRectangle(x, y, start + .3f, h, tone);
            BattleUI.color = Symbol(tone);
            BattleUI.DrawTexture(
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
            DrawRectangle(x + start + a, ty, b - a, th, 0x849fa4, .45f);
            if (width > 0)
            {
                DrawRectangle(x + start + a, ty, width, th, tone);
            }
            if (!classic)
            {
                DrawBarTrack(x + start + a, ty, b - a, th);
            }
        }
        DrawRectangle(x + BarWidth - 3, ty, 1.5f, th, 0xeff7f9, .72f);
        if (!classic)
        {
            DrawBarTab(x, y, h, true);
        }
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
            BattleUI.color = new Color(.03f, .05f, .07f, .8f);
            BattleUI.DrawTexture(new Rect(px + 1, mid - 9, 20, 20), Icon(1));
            BattleUI.color = new Color(
                (warning >> 16) / 255f,
                (warning >> 8 & 255) / 255f,
                (warning & 255) / 255f
            );
            BattleUI.DrawTexture(new Rect(px, mid - 10, 20, 20), Icon(1));
            for (int j = 0; j < level; j++)
            {
                DrawDown(px + 23, mid + (j - (level - 1) * .5f) * 6, warning);
            }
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
            new Color(.85f, .88f, .89f)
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
            {
                units += HudRules.Numerals.Step(c);
            }
        }

        public float Width(int size) => units * size;
    }

    static Texture2D barAtlas;

    static void BarLabel(float pos, float center, float width, BarField field, int size, Color ink)
    {
        if (width <= 0 || string.IsNullOrEmpty(field.content))
        {
            return;
        }
        if (Typeface(textGroup))
        {
            int col =
                (Mathf.RoundToInt(ink.r * 255) << 16)
                | (Mathf.RoundToInt(ink.g * 255) << 8)
                | Mathf.RoundToInt(ink.b * 255);
            DrawReadout(
                pos,
                center - (size + 6) * .5f,
                width,
                field.content,
                size,
                col,
                ink.a,
                true,
                TextAnchor.MiddleLeft,
                false,
                true
            );
            return;
        }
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
        BattleUI.color = ink;
        float scale = Math.Min(1, width / field.Width(size)) * size;
        float x = pos - .1f * scale,
            y = center - .5f * scale;
        foreach (char c in field.content)
        {
            int index = HudRules.Numerals.Symbols.IndexOf(c);
            if (index >= 0 && index < 15)
            {
                BattleUI.DrawTextureWithTexCoords(
                    new Rect(x, y, scale * 40 / 44, scale * 56 / 44),
                    barAtlas,
                    new Rect(index / 16f, size >= 18 ? .5f : 0, 1 / 16f, .5f)
                );
            }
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
        {
            return satin[kind];
        }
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
                    float side = w - i - .5f - (kind == 0 ? .3f * (j + .5f) : 0);
                    if (v < .774f && side < 0)
                    {
                        continue;
                    }
                    edge = Math.Min(edge, i);
                    if (v < .774f)
                    {
                        edge = Math.Min(edge, side);
                    }
                    else if (side < 0)
                    {
                        continue;
                    }
                }
                pixels[(h - 1 - j) * w + i] =
                    edge < 1 ? new Color(.04f, .08f, .11f, .48f)
                    : edge < 2.5f
                        ? new Color(
                            .91f,
                            .96f,
                            1,
                            rail
                                ? .38f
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

    static void DrawBarTab(float x, float y, float h, bool square)
    {
        BattleUI.color = Color.white;
        BattleUI.DrawTexture(new Rect(x, y, h * (square ? .96f : 1.2f), h), Satin(square ? 1 : 0));
    }

    static void DrawBarTrack(float x, float y, float w, float h)
    {
        BattleUI.color = Color.white;
        BattleUI.DrawTexture(new Rect(x, y, w, h), Satin(2));
    }

    static Texture2D tabMask;

    static Texture2D SlantedTab()
    {
        if (tabMask)
        {
            return tabMask;
        }
        const int w = 192,
            h = 128;
        var pixels = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                pixels[y * w + x] = new Color(1, 1, 1, Mathf.Clamp01(w - x - (h - 1 - y) * .38f));
            }
        }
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
        DrawVitalBar(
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
        DrawVitalBar(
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
        DrawVitalBar(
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

    static void DrawVitalBar(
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

        BattleUI.color = accent;
        BattleUI.DrawTexture(new Rect(x, y, tab, h), SlantedTab());
        float size = Mathf.Min(31, h * .72f),
            ix = x + tab * .43f - size / 2,
            iy = y + (h - size) / 2;
        var icon = Icon(id);
        BattleUI.color = Symbol(tint, Plugin.fullVitals.Value ? 1 : .35f);
        BattleUI.DrawTexture(new Rect(ix, iy, size, size), icon);
        if (!Plugin.fullVitals.Value && pct > 0)
        {
            BattleUI.color = Symbol(tint);
            BattleUI.DrawTextureWithTexCoords(
                new Rect(ix, iy + size * (1 - pct), size, size * pct),
                icon,
                new Rect(0, 0, 1, pct)
            );
        }
        float th = h * .226f,
            trackY = y + h - th,
            trackX = x + tab * .74f;
        float span = right - trackX;
        var original = BattleUI.matrix;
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
                BattleUI.matrix = original * skew;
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
                    DrawRectangle(dx + a, dy, b - a, height, 0x849fa4, .45f);
                    float edge = Mathf.Clamp(span * pct, a, b);
                    if (edge > a)
                    {
                        DrawRectangle(dx + a, dy, edge - a, height, tint);
                    }
                    if (localPreview)
                    {
                        BattleUI.color = Color.white;
                        BattleUI.DrawTextureWithTexCoords(
                            new Rect(dx + a, dy, b - a, height),
                            Satin(2),
                            new Rect(0, 1 - (line + 1f) / lines, 1, 1f / lines)
                        );
                    }
                    else
                    {
                        DrawBarTrack(a, 0, b - a, th);
                    }
                    float glowStart = Mathf.Clamp(span * (pct - motion.glow), a, edge);
                    float lossEnd = Mathf.Clamp(span * (pct + motion.loss), edge, b);
                    if (edge > glowStart)
                    {
                        DrawRectangle(dx + glowStart, dy, edge - glowStart, height, White, .43f);
                    }
                    if (lossEnd > edge)
                    {
                        DrawRectangle(dx + edge, dy, lossEnd - edge, height, White, .85f);
                    }
                }
                DrawRectangle(dx + span + 1.6f, dy, 1.4f, height, 0xeff7f9, .72f);
            }
        }
        finally
        {
            BattleUI.matrix = original;
        }
        float mid = y + (h - th) * .5f;
        DrawBarTab(x, y, h, false);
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
        BarLabel(split, mid + 2, 57, cache.cap, small, new Color(.81f, .85f, .86f));
        if (!HudRules.VisibleRate(id, current, limit, rate))
        {
            return;
        }
        var tone = Ink(
            rate > 0 ? Shade.Gain : Shade.Loss,
            rate > 0 ? new Color(.5f, 1, .77f) : new Color(1, .55f, .46f)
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
        {
            return;
        }
        BattleUI.color = tone;
        if (!NativeArrow(arrow, mid - 6, 13, rate > 0))
        {
            BattleUI.DrawTexture(new Rect(arrow, mid - 6, 13, 13), Icon(rate > 0 ? 5 : 6));
        }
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

    static void DrawVitalValue(
        int icon,
        float x,
        float y,
        int value,
        int limit,
        float rate,
        int color
    )
    {
        color = Tint((Shade)icon, color);
        var style = Plugin.vitalStyle.Value;
        bool compact = style == VitalStyle.Compact;
        float size = compact ? 25 : 32;
        DrawGauge(
            icon,
            x + 8,
            y + (compact ? 12 : 14),
            size,
            size,
            Plugin.fullVitals.Value ? 1f : HudRules.Ratio(value, limit),
            color
        );
        if (style == VitalStyle.Icons)
        {
            return;
        }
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
            new Color(.835f, .875f, .882f)
        );
        if (!(Mathf.Abs(rate) >= .005f) || float.IsInfinity(rate))
        {
            return;
        }
        int tone = Tint(rate > 0 ? Shade.Gain : Shade.Loss, rate > 0 ? 0x81f6bd : 0xff8c7d);
        float arrow = compact ? 12 : 15;
        BattleUI.color = new Color(
            (tone >> 16) / 255f,
            (tone >> 8 & 255) / 255f,
            (tone & 255) / 255f,
            1
        );
        if (!NativeArrow(right, y + 2, arrow, rate > 0))
        {
            BattleUI.DrawTexture(new Rect(right, y + 2, arrow, arrow), Icon(rate > 0 ? 5 : 6));
        }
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
}
