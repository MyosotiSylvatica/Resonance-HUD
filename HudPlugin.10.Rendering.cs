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

// Use the same layout coordinates for the live HUD and the settings preview.
static partial class Hud
{
    static void DrawRectangle(float x, float y, float w, float h, int c, float a = 1)
    {
        BattleUI.color = new Color((c >> 16) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f, a);
        BattleUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
    }

    static void DrawLabel(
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
            style = styles[size] = new GUIStyle(BattleUI.Template)
            {
                fontSize = size,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Clip,
            };
            style.normal.textColor = Color.white;
        }
        BattleUI.color = new Color(
            (color >> 16) / 255f,
            (color >> 8 & 255) / 255f,
            (color & 255) / 255f,
            alpha
        );
        if (style.font != Typeface(textGroup))
        {
            style.font = Typeface(textGroup);
        }
        BattleUI.Label(new Rect(x, y, width, size + 8), text, style);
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
            {
                first = list[0];
            }
            if (list != null && first != null)
            {
                foreach (var grenade in list)
                {
                    if (grenade == null || grenade.StringTemplateId != first.StringTemplateId)
                    {
                        continue;
                    }
                    amount++;
                    if (held != null && grenade.Id.Equals(held.Id))
                    {
                        heldListed = true;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            if (!grenadeWarning)
            {
                Debug.LogWarning("[Resonance HUD] grenade list: " + ex.Message);
            }
            grenadeWarning = true;
            first = held;
            heldListed = false;
            amount = 0;
        }
        if (held != null && !heldListed)
        {
            amount++;
        }
        string key = first?.StringTemplateId;
        var old = currentGrenade;
        if (old?.key == key && amount == (old?.amount ?? 0))
        {
            if (old != null)
            {
                old.item = first;
            }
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

    static void DrawGrenadePanel(bool demo)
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
                DrawRectangle(6, 10, 16, 18, grenadeInk);
                DrawRectangle(10, 5, 8, 5, grenadeInk);
                DrawRectangle(14, 4, 10, 2, grenadeInk);
                DrawRectangle(22, 5, 2, 12, grenadeInk);
            }
            DrawReadout(32, 5, 56, currentGrenade?.label ?? "F-1", 16, grenadeInk);
            DrawReadout(91, 5.5f, 14, "×", 15, Tint(Shade.Grenade, 0x90ffed));
            DrawReadout(
                107,
                2.5f,
                32,
                HudRules.CountText(currentGrenade?.amount ?? 2),
                21,
                grenadeInk
            );
            return;
        }
        var a = priorGrenade;
        var b = currentGrenade;
        float t = HudRules.GrenadeSlide(Time.unscaledTime - grenadeStart);
        if (t >= 1)
        {
            priorGrenade = a = null;
        }
        if (a == null && b == null)
        {
            return;
        }
        void Slide(GrenadeView v, float offset)
        {
            if (v == null)
            {
                return;
            }
            v.icon.Draw(v.item, new Rect(offset, 0, 28, 32), 1, false, Shade.Grenade);
            if (grenadeSwitch)
            {
                DrawReadout(offset + 32, 5, 56, v.label, 16, grenadeInk);
            }
        }
        BattleUI.BeginGroup(new Rect(0, 0, grenadeSwitch ? 89 : 29, 32));
        try
        {
            float pitch = grenadeSwitch ? 92 : 32;
            Slide(a, -pitch * t);
            Slide(b, pitch * (1 - t));
        }
        finally
        {
            BattleUI.EndGroup();
        }
        var view = b ?? a;
        float alpha = b == null ? 1 - t : 1;
        if (!grenadeSwitch)
        {
            DrawReadout(32, 5, 56, view.label, 16, grenadeInk, alpha);
        }
        DrawReadout(91, 5.5f, 14, "×", 15, Tint(Shade.Grenade, 0x90ffed), alpha);
        BattleUI.BeginGroup(new Rect(107, 2.5f, 32, 28));
        try
        {
            if (grenadeSwitch && a != null && a.amount != b.amount)
            {
                DrawReadout(0, 28 * t, 32, HudRules.CountText(a.amount), 21, grenadeInk);
                DrawReadout(0, 28 * (t - 1), 32, HudRules.CountText(b.amount), 21, grenadeInk);
            }
            else
            {
                DrawReadout(
                    0,
                    0,
                    32,
                    HudRules.CountText((t < .5f && a != null ? a : view).amount),
                    21,
                    grenadeInk,
                    alpha
                );
            }
        }
        finally
        {
            BattleUI.EndGroup();
        }
    }

    static void DrawWeaponPanel(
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
            DrawReadout(u, baseY - 60, 186, gun, 32, Tint(Shade.Gun, White));
        }
        else if (!demo && !ShowGun(u, baseY - 6))
        {
            DrawReadout(u, baseY - 60, 186, gun, 26, Tint(Shade.Gun, White));
        }
        DrawReadout(u, baseY + 5, 156, gun, 23, Tint(Shade.Gun, White));
        bool empty = !demo && (inGL ? !glLoaded : emptyAmmo);
        if (!demo && inGL)
        {
            caliber = empty ? glText : "";
            ammo = glText;
        }
        if (empty)
        {
            ammo = "EMPTY";
        }
        if (!demo && !inGL && feed == Feed.Signal)
        {
            DrawReadout(0, 111, 156, caliber, 16, Tint(Shade.Ammo, White));
        }
        else
        {
            float ammoX = 0;
            if (!demo && !inGL && GrenadeStock)
            {
                ammoX = 53;
                DrawReadout(
                    u,
                    baseY + 35,
                    50,
                    Plugin.Localize("NOW", "当前", "СЕЙЧАС"),
                    12,
                    0xc4d1d3
                );
            }
            else if (caliber.Length > 0 && !ammo.Contains(caliber))
            {
                ammoX =
                    caliber.Length <= 5 ? 58
                    : caliber.Length <= 7 ? 75
                    : 85;
                DrawReadout(u, baseY + 35, ammoX - 5, caliber, 16, Tint(Shade.Ammo, White));
            }
            DrawReadout(
                u + ammoX,
                baseY + 35,
                156 - ammoX,
                ammo,
                17,
                empty ? Tint(Shade.Empty, 0xff6552) : Tint(Shade.Ammo, 0xb5fff3)
            );
        }
        if (demo)
        {
            DrawReadout(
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
        }
        else
        {
            DrawWeaponStatusLine(right, baseY - 75);
        }
        DrawRectangle(u, baseY, HudRules.PanelWidth, 1, White, .74f);
        slotIndex = 12;
        if (!demo && !inGL && feed == Feed.Signal)
        {
            DrawReadout(192, 26, 149, "SINGLE USE", 21, White, 1, true, TextAnchor.MiddleRight);
            return;
        }
        DrawAmmoCounter(right, baseY, rounds, capacity, demo);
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
                BattleUI.color = Ink(Shade.Mag, Color.white);
                BattleUI.DrawTexture(new Rect(mx + 5, baseY + 6, 30, 34), Icon(3));
                DrawReadout(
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
        DrawReservePanel(false);
    }

    internal static readonly Rect[] defaults = new Rect[Plugin.places.Length],
        placed = new Rect[Plugin.places.Length];

    internal static void DrawStatusAndWeaponPanels(float W, float H, bool demo)
    {
        if (demo)
        {
            PlaceExtras(W, H, true);
        } // Keep transient ammo animation labels separate from reserves, optics and grenades.
        slotIndex = 0;
        float k = Scale,
            x = (demo ? Plugin.marginLeft : Plugin.left.Value),
            y = H - (demo ? Plugin.marginBottom : Plugin.bottom.Value);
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
            {
                l = Mathf.Max(l, edge + 12);
            }
        }
        float Factor(int i) => (demo ? Plugin.draftSize[i] : Plugin.places[i].Size.Value) * .01f;
        bool Visible(int i) =>
            demo && Plugin.AllInPreview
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
                {
                    bottom = LowerEdge(stance, k, H);
                }
            }
            var layout = HudRules.VitalLayout(
                top,
                bottom,
                H,
                (demo ? Plugin.marginBottom : Plugin.bottom.Value),
                (demo ? Plugin.adjustY : Plugin.vitalY.Value)
            );
            l = Mathf.Clamp(l + (demo ? Plugin.adjustX : Plugin.vitalX.Value), 0, W - BarWidth);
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
            var native = HudRules.VitalLayout(
                top,
                bottom,
                H,
                (demo ? Plugin.marginBottom : Plugin.bottom.Value),
                0
            );
            baseline = native.top + 4 * native.row + 3 * native.gap;
        }
        else
        {
            float width =
                style == VitalStyle.Icons ? 48
                : style == VitalStyle.Compact ? 186
                : 224;
            l = Mathf.Clamp(l + (demo ? Plugin.adjustX : Plugin.vitalX.Value), 0, W - width);
            float extent = Space(0, step) + Space(1, step) + Space(2, step) + Space(4, 42);
            baseline = y - 12;
            t = Mathf.Clamp(
                baseline - extent + (demo ? Plugin.adjustY : Plugin.vitalY.Value),
                4,
                H - extent
            );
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
                    (demo ? Plugin.dockLeft : Plugin.grenadeLeft.Value),
                    manual,
                    hasGrenade
                );
                defaults[i] = new Rect(row.grenadeX, row.grenadeY, 139, 32);
                opticDivider = row.divider;
                defaults[8] = new Rect(row.opticX, row.opticY - 11 * Factor(8), 76, 22);
            }
            if (!Visible(i) && (!demo || i != 3))
            {
                continue;
            }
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
                demo
                && !Plugin.AllInPreview
                && (i == 3 && !Plugin.weapon.Value || i == 5 && !Plugin.grenades.Value)
            )
            {
                continue;
            }
            if (
                !BattleUI.Active && Event.current.type != EventType.Repaint
                || !demo
                    && (
                        i == 3 && (!Plugin.weapon.Value || gun == "")
                        || i == 5 && !Plugin.grenades.Value
                    )
            )
            {
                continue;
            }
            float opacity = !demo && (i == 3 || i == 5) ? HandOpacity : 1;
            if (opacity <= 0)
                continue;
            var prior = BattleUI.matrix;
            var color = BattleUI.color;
            try
            {
                BattleUI.PanelOpacity = opacity;
                BattleUI.color = color;
                BattleUI.matrix =
                    prior
                    * Matrix4x4.TRS(
                        new Vector3(px, py, 0),
                        Quaternion.identity,
                        new Vector3(factor, factor, 1)
                    );
                textGroup = i;
                if (i == 5)
                {
                    slotIndex = 72;
                    DrawGrenadePanel(demo);
                }
                else if (i == 4)
                {
                    WeightBar(0, 0, basis.height, demo);
                }
                else if (i == 3)
                {
                    if (demo && gun == "")
                    {
                        DrawWeaponPanel(true, "M4A1", "5.56×45", "SOST", 27, 30);
                    }
                    else if (demo && feed == Feed.Magazine && !inGL)
                    {
                        DrawWeaponPanel(
                            true,
                            gun,
                            caliber,
                            emptyAmmo || ammo == "—" ? "FMJ" : ammo,
                            27,
                            30
                        );
                    }
                    else
                    {
                        DrawWeaponPanel(false, gun, caliber, ammo, rounds, capacity);
                    }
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
                    {
                        DrawVitalBar(i, 0, 0, basis.height, value, limit, rate, tint, demo);
                    }
                    else
                    {
                        DrawVitalValue(i, 0, 0, value, limit, rate, tint);
                    }
                }
            }
            finally
            {
                BattleUI.PanelOpacity = 1;
                BattleUI.matrix = prior;
                BattleUI.color = color;
            }
        }
    }

    internal static bool NeedsCameraRepaint =>
        Plugin.aim.Value
        || Plugin.outlines.Value
            && liveMates
            && friends.Count > 0
            && (outlinedFrame == Time.frameCount || IsAimingDownSights());

    public static void DrawHudRepaint()
    {
        if (!HasVisuals)
            return;
        var savedTint = BattleUI.color;
        BattleUI.SceneOpacity = rangeAlpha;
        try
        {
            DrawRepaintCore();
        }
        finally
        {
            BattleUI.SceneOpacity = 1;
            if (inRange)
                BattleUI.color = savedTint;
        }
    }

    static void DrawRepaintCore()
    {
        if (!BattleUI.Live)
        {
            DrawCombat();
            return;
        }
        if (
            !me
            || Cursor.visible
            || Plugin.mode.Value == HudMode.Vanilla
            || Screen.width <= 0
            || Screen.height <= 0
        )
        {
            return;
        }
        var cam = View();
        if (!cam)
        {
            return;
        }
        bool drawSquad = Plugin.outlines.Value && liveMates;
        bool aiming = drawSquad && IsAimingDownSights();
        if (drawSquad && !aiming)
        {
            PaintCurrentOutline(cam);
        }
        var old = BattleUI.matrix;
        var color = BattleUI.color;
        float scale = Scale;
        try
        {
            BattleUI.matrix = Matrix4x4.TRS(
                Vector3.zero,
                Quaternion.identity,
                new Vector3(scale, scale, 1)
            );
            if (aiming)
            {
                TeamBadges(cam, true);
            }
            if (Plugin.aim.Value)
            {
                float width = Screen.width / scale;
                float height = Screen.height / scale;
                var anchor = new Vector2(width / 2, height / 2);
                DrawMuzzleReticle(cam, width, height, ref anchor);
                if (Plugin.hits.Value)
                {
                    DrawAnchoredFeedback(width, height, false, anchor);
                }
            }
        }
        finally
        {
            BattleUI.color = color;
            BattleUI.matrix = old;
        }
    }

    static void DrawCombat()
    {
        if (
            !BattleUI.Active && Event.current.type != EventType.Repaint
            || !me
            || Cursor.visible
            || Plugin.mode.Value == HudMode.Vanilla
            || !me.gameObject.activeInHierarchy
            || me.HealthController?.IsAlive != true
            || Screen.width < 1
            || Screen.height < 1
        )
        {
            return;
        }
        var old = BattleUI.matrix;
        var c = BattleUI.color;
        try
        {
            float k = Scale,
                W = Screen.width / k,
                H = Screen.height / k,
                x = Plugin.left.Value,
                y = H - Plugin.bottom.Value;
            BattleUI.matrix = Matrix4x4.TRS(
                Vector3.zero,
                Quaternion.identity,
                new Vector3(k, k, 1)
            );
            var anchor = new Vector2(W / 2, H / 2);
            var cam = View();
            PlaceExtras(W, H, false);
            if (cam)
            {
                bearing = Mathf.RoundToInt(cam.transform.eulerAngles.y) % 360;
                if (Plugin.outlines.Value)
                {
                    DrawSquadIndicators(cam);
                }
                if (Plugin.aim.Value && !BattleUI.Active)
                {
                    DrawMuzzleReticle(cam, W, H, ref anchor);
                }
            }
            if (VitalsEnabled || Plugin.weapon.Value || Plugin.grenades.Value)
                DrawStatusAndWeaponPanels(W, H, false);
            DrawTacticalPanels(W, H, false, anchor);
        }
        catch (Exception e)
        {
            if (BattleUI.Active)
            {
                throw;
            }
            if (!drawFailed)
            {
                Debug.LogWarning("[Resonance HUD] draw " + e);
            }
            drawFailed = true;
        }
        finally
        {
            BattleUI.color = c;
            BattleUI.matrix = old;
        }
    }
}


// Build the existing two-weight alpha atlas once from the local Windows font.
