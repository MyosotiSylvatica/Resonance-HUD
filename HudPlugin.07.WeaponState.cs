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

// Separate the magazine count from chamber state during bolt and reload animations.
static partial class Hud
{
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
        if (__instance.HudId() == gunController && __0)
            WakeWeapon();
        if (__instance.HudId() == gunController && !inGL)
        {
            if (__0)
            {
                pressedAt = Time.unscaledTime;
            }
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
            {
                jamSolid = UploadIcon(w, h, pixels);
            }
            HudRules.OutlineMask(glyph, w, h, 5, bytes);
            if (!jamEdge)
            {
                jamEdge = UploadIcon(w, h, pixels);
            }
        }
        float t = Time.unscaledTime - jam.start;
        var pose = HudRules.JamPose(t);
        cy -= pose.rise;
        var matrix = BattleUI.matrix;
        var color = BattleUI.color;
        try
        {
            for (int i = 0; i < 2 && t < .322f; i++)
            {
                var ring = HudRules.JamRing(t - i * .072f);
                if (ring.alpha <= 0)
                {
                    continue;
                }
                BattleUI.color = new Color(1, .37f, .30f, ring.alpha);
                BattleUI.DrawTexture(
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
            {
                BattleUI.RotateAroundPivot(pose.tilt, new Vector2(cx, cy));
            }
            float w = 34 * pose.scale,
                h = 13.72f * pose.scale;
            BattleUI.color = new Color(0, 0, 0, .75f);
            BattleUI.DrawTexture(new Rect(cx - w / 2 + .6f, cy - h / 2 + .85f, w, h), jamSolid);
            BattleUI.color = new Color(1, .35f, .30f, 1);
            BattleUI.DrawTexture(new Rect(cx - w / 2, cy - h / 2, w, h), jamSolid);
        }
        finally
        {
            BattleUI.matrix = matrix;
            BattleUI.color = color;
        }
    }

    static void ResetWeaponAnimation()
    {
        mountedKey = glCounterKey = IntPtr.Zero;
        glRoundAt = -10;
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

    static void SampleAmmoCount(int n, bool same)
    {
        if (n != rounds)
            WakeWeapon();
        if (same && n > rounds && CellRow)
        {
            MarkFill(HudRules.Cells(n) & ~HudRules.Cells(rounds));
        }
        if (!same || n > rounds)
        {
            roundAt = -10;
        }
        else if (HudRules.RollAmmo(rounds, n, same, inGL))
        {
            priorRounds = rounds;
            roundAt = now;
        }
        rounds = n;
    }

    static void RefreshWeaponState()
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
        {
            return;
        }
        lastFast = now;
        try
        {
            SampleAmmoCount(liveMagazine.Count, true);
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
        {
            Debug.LogWarning("[Resonance HUD] weapon readout " + e.Message);
        }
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
        bool same = activeGun == item.HudId();
        if (!same)
        {
            ResetWeaponAnimation();
            WakeWeapon();
            activeGun = item.HudId();
        }
        bool gl = false;
        try
        {
            var fc = player.HandsController?.TryCast<Player.FirearmController>();
            var controller = fc?.HudId() ?? IntPtr.Zero;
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
                && feedMag == mag.HudId()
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
                {
                    count = inserts.Sample(rounds, count, capacity, loading);
                }
                else
                {
                    inserts = default;
                }
            }
            if (same && fc != null && feed is Feed.Barrel or Feed.Cylinder)
                loading = fc.IsInReloadOperation();
            if (fc != null && fc.IsInLauncherMode() && fc.UnderbarrelWeapon is { } launcher)
            {
                var shell = launcher.Chamber?.ContainedItem?.TryCast<Ammo>();
                bool liveShell = shell != null && !shell.IsUsed;
                if (!inGL || glCounterKey != launcher.HudId() || liveShell)
                    glRoundAt = -10;
                else if (glLoaded)
                    glRoundAt = now;
                glCounterKey = launcher.HudId();
                glLoaded = liveShell;
                var key = shell?.HudId() ?? IntPtr.Zero;
                if (
                    !inGL
                    || zeroSight != launcher.HudId()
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
                SetZero(launcher.HudId(), item.HudId(), -2, meters);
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
            WakeWeapon();
            inGL = gl;
            roundAt = -10;
        }
        sameMagazine = same && mag != null && liveMagazine?.HudId() == mag.HudId();
        liveMagazine = mag;
        lastFast = now;
        if (gl)
        {
            zoom10 = zoomDirection = 0;
            zoomSight = IntPtr.Zero;
            eventZoom = false;
        }
        else
        {
            ReadZeroingDistance(player, item);
        }
        return count;
    }

    static void SetZero(IntPtr ptr, IntPtr weapon, int slot, int meters)
    {
        bool same = zeroWeapon == weapon && zeroSight == ptr && slot == zeroSlot;
        if (same && meters == zeroMeters)
        {
            return;
        }
        WakeWeapon();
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
        {
            return;
        }
        if (n != zoom10)
            WakeWeapon();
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

    static void DrawMagnification(float split, float center, float scale, bool divider, bool demo)
    {
        var matrix = BattleUI.matrix;
        var saved = BattleUI.color;
        try
        {
            BattleUI.matrix =
                matrix
                * Matrix4x4.TRS(
                    new Vector3(split, center - 11 * scale, 0),
                    Quaternion.identity,
                    new Vector3(scale, scale, 1)
                );
            if (divider)
            {
                DrawRectangle(0, 3, 1, 16, White, .72f);
            }
            if (demo)
            {
                DrawReadout(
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
            BattleUI.BeginGroup(new Rect(4, 0, 72, 22));
            try
            {
                int accent = Tint(Shade.Fire, 0x90ffed);
                float t =
                    demo || zoomDirection == 0
                        ? 1
                        : Mathf.SmoothStep(0, 1, (Time.unscaledTime - zoomAt) / .22f);
                if (t < 1)
                {
                    DrawReadout(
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
                }
                DrawReadout(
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
                BattleUI.EndGroup();
            }
        }
        finally
        {
            BattleUI.matrix = matrix;
            BattleUI.color = saved;
        }
    }

    static void DrawFireMode(float right, float y)
    {
        if (!inGL && jam.active)
        {
            DrawJam(right - 30, y + 11);
            return;
        }
        float width = HudRules.ModeWidth(right);
        DrawReadout(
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
        {
            return glLoaded ? shellMask : shellOutline;
        }
        const int w = 96,
            h = 144;
        var alpha = new byte[w * h];
        for (int y = 0; y < h; y++)
        {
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
        }
        var pixels = new Color32[w * h];
        var bytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(pixels.AsSpan());
        HudRules.SmoothMask(alpha, w, h, bytes);
        shellMask = UploadIcon(w, h, pixels);
        HudRules.OutlineMask(alpha, w, h, 5, bytes);
        shellOutline = UploadIcon(w, h, pixels);
        return glLoaded ? shellMask : shellOutline;
    }

    static IntPtr glCounterKey;
    static float glRoundAt = -10;

    static void DrawAmmoDigits(
        float right,
        float y,
        int value,
        int tint,
        float opacity,
        bool demo,
        bool gl = false
    )
    {
        float t = demo
            ? 1
            : Mathf.Clamp01((Time.unscaledTime - (gl ? glRoundAt : roundAt)) / .068f);
        int width = gl ? 58 : 77,
            size = gl ? 35 : 40;
        float left = gl ? right - 65 : right - 139;
        var alignment = gl ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight;
        string digits =
            gl ? (value == 1 ? "×1" : "×0")
            : value < 0 ? "—"
            : HudRules.CountText(value, true);
        if (t >= 1)
        {
            DrawReadout(left, y, width, digits, size, tint, opacity, true, alignment);
            return;
        }
        BattleUI.BeginGroup(new Rect(left, y, width + 1, 46));
        try
        {
            float q = t * (2 - t),
                blur = 4 * q * (1 - q);
            void Row(string label, float pos, float a)
            {
                if (a <= .01f)
                {
                    return;
                }
                if (blur > .12f && a >= .45f)
                {
                    DrawReadout(
                        0,
                        pos - 2.4f,
                        width,
                        label,
                        size,
                        tint,
                        a * .15f * blur,
                        true,
                        alignment,
                        false
                    );
                    DrawReadout(
                        0,
                        pos + 2.4f,
                        width,
                        label,
                        size,
                        tint,
                        a * .15f * blur,
                        true,
                        alignment,
                        false
                    );
                }
                DrawReadout(
                    0,
                    pos,
                    width,
                    label,
                    size,
                    tint,
                    a * (1 - .25f * blur),
                    true,
                    alignment
                );
            }
            Row(gl ? "×1" : HudRules.CountText(priorRounds, true), 32 * q, (1 - q) * opacity);
            Row(digits, -32 * (1 - q), q * opacity);
        }
        finally
        {
            BattleUI.EndGroup();
        }
    }

    static void DrawAmmoCounter(float right, float baseY, int value, int cap, bool demo)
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
            DrawAmmoDigits(right - dx, baseY - 51, value, tint, normal, demo);
            if (demo || chamberBonus || bonusDisplay.Held(Time.unscaledTime))
            {
                DrawReadout(
                    right - 60 + dx,
                    baseY - 54,
                    30,
                    "+1",
                    15,
                    Tint(Shade.Fire, 0x90ffed),
                    normal
                );
            }
            DrawReadout(
                right - 57 + dx,
                baseY - 34,
                12,
                "/",
                21,
                Tint(Shade.Rounds, White),
                normal,
                false
            );
            DrawReadout(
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
            var matrix = BattleUI.matrix;
            var old = BattleUI.color;
            var center = new Vector2(right - 94 - dx, baseY - 29);
            try
            {
                BattleUI.RotateAroundPivot(24, center);
                BattleUI.color = new Color(0, 0, 0, 0.76f * a);
                BattleUI.DrawTexture(new Rect(center.x - 12, center.y - 18, 26, 39), ShellMask());
                BattleUI.color = new Color(
                    (c >> 16) / 255f,
                    (c >> 8 & 255) / 255f,
                    (c & 255) / 255f,
                    a
                );
                BattleUI.DrawTexture(new Rect(center.x - 13, center.y - 19, 26, 39), ShellMask());
            }
            finally
            {
                BattleUI.matrix = matrix;
                BattleUI.color = old;
            }
            DrawAmmoDigits(right + dx, baseY - 49, glLoaded ? 1 : 0, c, a, demo, true);
        }
        float fill = Mathf.Lerp(ratio, glLoaded ? 1 : 0, mix);
        if (fill > 0)
        {
            DrawRectangle(
                right - 139,
                baseY - 1,
                139 * fill,
                2.5f,
                mix > .5f || ratio > .33f ? Tint(Shade.Rail, 0x91ffe7) : tint
            );
        }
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

    static void ReadZeroingDistance(Player player, Weapon item)
    {
        try
        {
            var animation = player.ProceduralWeaponAnimation;
            var scope = animation?.CurrentScope;
            var sight = scope?.Mod ?? animation?.CurrentAimingMod;
            int slot = sight?.SelectedScopeIndex ?? -1;
            var ptr = sight?.HudId() ?? IntPtr.Zero;
            bool valid = slot >= 0 && slot < sight.ScopesCount;
            bool same = activeGun == item.HudId() && zoomSight == ptr && slot == zoomSlot;
            if (!same)
            {
                eventZoom = false;
                zoomSight = ptr;
                zoomSlot = slot;
            }
            if (zeroWeapon != item.HudId() || zeroSight != ptr || zeroSlot != slot)
            {
                reportedRange = 0;
            }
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
                        {
                            selected = ranges[index];
                        }
                    }
                }
                catch (Exception e)
                {
                    WarnMotion(e);
                }
            }
            bool iron = scope?.IsOptic != true;
            int baseline = iron && meters <= 0 && selected <= 0 ? item.Template.IronSightRange : 0;
            SetZero(
                ptr,
                item.HudId(),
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
            if (zeroWeapon != item.HudId())
            {
                SetZero(IntPtr.Zero, item.HudId(), -1, 0);
            }
            if (!zeroWarn)
            {
                Debug.LogWarning("[Resonance HUD] optic read " + e.Message);
            }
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
        {
            return false;
        }
        var current = Singleton<GameWorld>.Instance;
        if (
            !current
            || (
                current.TryCast<HideoutGameWorld>() != null
                && !(Plugin.rangeTest.Value && inRange && rangeActive)
            )
        )
        {
            return false;
        }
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
            {
                return true;
            }
            int meters = HudRules.ParseDistance(label);
            if (
                meters > 0
                && !inGL
                && activeGun != IntPtr.Zero
                && owner.HandsController?.Item?.HudId() == activeGun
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
            {
                return false;
            }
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
            if (!screen || LegacyRead<EFT.UI.AnimatedTextPanel >(screen, "_opticCratePanel") != __instance)
            {
                return true;
            } // Only this panel belongs to magnification. Tactical interaction text shares Show().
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
}
