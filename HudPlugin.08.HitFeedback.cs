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

namespace ResonanceHUD;

using static ResonanceHUD.Plugin;

// Merge callbacks for the same frame while retaining the highest priority feedback.
static partial class Hud
{
    static int pulseKind;
    static FieldInfo observedAiField;
    static bool loggedObservedHit;

    // Remote bots on a Fika client can have IsAI == false, just like human teammates.
    static bool IsObservedBot(object target) =>
        observedAiField != null
        && observedAiField.DeclaringType.IsInstanceOfType(target)
        && observedAiField.GetValue(target) is true;

    static float pulseAt = -10;
    static bool burstHit;

    static void TriggerHitFeedback(int kind)
    {
        float time = Time.unscaledTime;
        if (
            time == pulseAt
            && (pulseKind == kind || pulseKind >= 6 && kind < 6 || pulseKind == 3 && kind < 6)
        )
        {
            return;
        }
        Feedback.QueueSound(Plugin.SoundCue(kind));
        if (time != pulseAt)
        {
            burstHit = HudRules.BurstHit(pulseKind, kind, time - pulseAt);
        }
        pulseAt = time;
        pulseKind = kind;
    }

    static void DrawHitMarker(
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
        {
            return; // Skip inactive pulses before reading per-style settings.
        }
        int shape=Kit(kill?2:0);
        if(shape==(kill?4:3)) return;
        bool custom=shape<(kill?4:3);
        var line = Plugin.stroke;
        float p = age / HudRules.StrokeLife(k, alt, clear, burst, line.duration.Value);
        if (p < 0 || p >= 1)
        {
            return;
        }
        float alpha = Mathf.Min(1, (1 - p) * 2.5f);
        float inner =
            clear ? HudRules.ClearRadius(sizeFactor, p, alt) / sizeFactor
            : alt ? 10 + 10 * Mathf.Exp(-age / .044f) + (kill ? p * 12 : 0)
            : 8;
        if (clear)
        {
            alpha *=
                (
                    k == 3 || head ? .91f
                    : burst ? .59f
                    : .80f
                ) * (1 - p);
        }
        if (!kill)
        {
            alpha *= line.opacity.Value * .01f;
            int direction = line.motion.Value;
            if (direction != 0)
            {
                inner =
                    (
                        clear ? Math.Max(15f / sizeFactor, 18f)
                        : alt ? 10
                        : 8
                    ) + HudRules.StrokeMotion(direction, p);
            }
            inner = HudRules.StrokeGap(inner, line.gap.Value);
        }
        alpha *= Plugin.strength[HudRules.VisualGroup(k)].Value * .01f;
        if (alpha <= 0)
        {
            return;
        }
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
        var matrix = BattleUI.matrix;
        // Compose rotation in HUD units before applying the resolution scale.
        var origin = preview ? WindowOrigin(matrix) : Vector3.zero;
        var offset = origin + new Vector3(anchor.x, anchor.y, 0);
        const float pivot = 64;
        var localFrame = Matrix4x4.Translate(-origin - new Vector3(pivot, pivot, 0));
        void Rotate(float angle)
        {
            BattleUI.matrix =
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
            float rim = kill ? 1 : (clear ? .5f : 1) * line.rim.Value * .01f;
            float shadow = alpha * (clear ? .44f : .72f) * (kill ? 1 : line.rimAlpha.Value * .01f);
            for (int i = 0; i < 4; i++)
            {
                Rotate(45 + 90 * i + (!kill && shape==1 ? 16*(1-p):0));
                if(custom){
                    float d=inner, l=length;
                    if(kill && shape==0){
                        DrawRectangle(pivot+d,pivot-2.6f,l,1.8f,col,alpha);
                        DrawRectangle(pivot+d,pivot+.8f,l,1.8f,col,alpha);
                        continue;
                    }
                    if(shape==(kill?3:2)){
                        for(int j=0;j<6;j++){
                            float t=thick*(.25f+j*.19f);
                            DrawRectangle(pivot+d+j*l/4,pivot-t/2,l/4+.15f,t,col,alpha);
                        }
                        continue;
                    }
                    if(kill){
                        d+=shape==1?12*p:12*(1-p);
                        col=Tint(Shade.Kill,0xff5146);
                    }else if(shape==0)l*=.68f;
                    if(rim>0) DrawRectangle(pivot+d-rim,pivot-thick/2-rim,l+2*rim,thick+2*rim,0,shadow);
                    DrawRectangle(pivot+d,pivot-thick/2,l,thick,col,alpha);
                    continue;
                }
                float start = inner + (alt && k == 4 && i % 2 == 1 ? 5 : 0);
                if (rim > 0 && shadow > 0)
                {
                    DrawRectangle(
                        pivot + start - rim,
                        pivot - thick / 2 - rim,
                        length + 2 * rim,
                        thick + 2 * rim,
                        0,
                        shadow
                    );
                }
                DrawRectangle(pivot + start, pivot - thick / 2, length, thick, col, alpha);
                if (!clear && alt && (head || k == 2))
                {
                    DrawRectangle(
                        pivot + start + length + 3,
                        pivot - 1,
                        5,
                        2,
                        Tint(k == 2 ? Shade.Armor : Shade.Head, k == 2 ? 0x58d9ff : 0xffdc83),
                        alpha
                    );
                }
            }
            if (!custom && !clear && alt && (kill || k == 3 && line.motion.Value == 0))
            {
                for (int i = 0; i < 10; i++)
                {
                    Rotate(15 + i * 36 + (i % 3) * 7);
                    float r =
                        (kill ? 19 : HudRules.StrokeGap(19, line.gap.Value))
                        + (9 + i * 17 % 24) * (1 - (1 - p) * (1 - p) * (1 - p));
                    DrawRectangle(pivot + r, pivot - .8f, 5, 1.6f, col, alpha);
                }
            }
        }
        finally
        {
            BattleUI.matrix = matrix;
        }
    }

    // Preview uses the same painters, without modifying combat timers, counters or diagnostics.
    internal static void PreviewFeedback(int sample, float elapsed, ref int played, int edit)
    {
        bool kitPreview=edit>=7;
        bool category = edit == 5,
            strokes = edit >= 3 && !kitPreview;
        if(kitPreview) edit=2;
        if (strokes)
        {
            edit = 1;
        }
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
                    ? (Plugin.clearSight.Value ? .025f : .11f) * Plugin.stroke.duration.Value * .01f
                    : .5f;
        }
        if (category && still)
        {
            sample = Plugin.categorySample;
            if (sample >= 6)
            {
                elapsed = .075f;
            }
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
            DrawReticleShape(center.x, center.y, Plugin.reticle.Value, opacity);
        }
        if (sample < 0 || elapsed < 0)
        {
            return;
        }
        int step = HudRules.PreviewStep(sample, elapsed);
        int kind = HudRules.PreviewKind(sample, step);
        float age = elapsed - step * (sample == 10 ? HudRules.BurstGap : HudRules.PreviewGap);
        if (age >= HudRules.KillLife)
        {
            return;
        }
        if (!still && played != step)
        {
            played = step;
            Feedback.Preview(kind == 8 ? 4 : Plugin.SoundCue(kind));
        }
        // The adjustment pane magnifies the selected element within its available space.
        float zoom = edit == 1 ? .86f : .65f;
        // Keep the stroke sample centered even if a player moved the marker to the edge.
        var at = strokes
            ? center
            : center
                + new Vector2(
                    Mathf.Clamp(Plugin.hitX.Value * (edit == 1 ? .50f : .36f), -106, 106),
                    Mathf.Clamp(Plugin.hitY.Value * (edit == 1 ? .22f : .13f), -58, 58)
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
            {
                zoom *= Mathf.Min(1, (102 - Mathf.Abs(at.y - center.y)) / extent);
            }
        }
        if(kitPreview && Kit(5)!=0 && kind!=8){
            int side=Kit(6);
            GUI.Label(new Rect(center.x+(side==0?-8:side==1?50:-80),center.y-(side==0?50:10),70,25),Kit(5)==2?"128":"42");
        }
        if (kind != 8)
        {
            DrawHitMarker(at, kind, age, hs * zoom, true, sample == 10 && step > 0);
        }
        if (kind == 8 || ((kind == 1 || kind == 3) && Plugin.armor.Value))
        {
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
        }
        if (kind == 6 || kind == 7)
        {
            string detail =
                kind == 7 ? "MPX   /   86 m   /   +120 XP" : "MPX   /   86 m   /   +80 XP";
            if (step > 0)
            {
                detail += "     × " + (step + 1);
            }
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
                    : step == 1 ? "PMC"
                    : "Boss",
                detail,
                scale,
                true
            );
        }
    }

    static void RecordShot(
        Player __instance,
        DamageInfo __0,
        EBodyPart __1,
        PlayerHitInfo __result,
        ShotId shotId
    )
    {
        if (__result != null)
        {
            CaptureHitFeedback(__instance, __0, __1, __result, shotId);
        }
    }

    static void RecordDamage(Player __instance, DamageInfo __0, EBodyPart __1) =>
        CaptureHitFeedback(__instance, __0, __1, null);

    static void CaptureHitFeedback(
        Player target,
        DamageInfo d,
        EBodyPart part,
        PlayerHitInfo result,
        ShotId shotId = null
    )
    {
        try
        {
            if (local == null || inRange)
                return;
            if (HudHost.CombatEnabled && target == me && d?.DamageType == EDamageType.Bullet
                && d.Player?.iPlayer?.ProfileId is string attacker && attacker.Length > 0 && attacker != local)
                LastBullet = Time.unscaledTime;
            if (Plugin.compass.Value)
                Incoming(target, d);
            if (
                (
                    !Plugin.hits.Value
                    && !Feedback.Enabled
                    && !Plugin.damageNumbers.Value
                    && !Plugin.targetVitals.Value
                )
                || d == null
                || !target
            )
            {
                return;
            }
            long stamp = System.Diagnostics.Stopwatch.GetTimestamp();
            string shooter = d.Player?.iPlayer?.ProfileId;
            if (d.DamageType != EDamageType.Bullet || shooter != local)
                return;
            bool ai = target.IsAI;
            bool observedAi = !ai && IsObservedBot(target);
            if (
                !HudRules.ShowShot(
                    local,
                    shooter,
                    ai,
                    target.IsYourPlayer,
                    d.DamageType == EDamageType.Bullet,
                    result != null || d.Damage > 0 || d.DidArmorDamage > 0,
                    observedAi
                )
            )
            {
                return;
            }
            if (Plugin.damageNumbers.Value || Plugin.targetVitals.Value)
                RecordTarget(target, d, part, result != null, shotId);
            if (!Plugin.hits.Value && !Feedback.Enabled)
                return;
            if (observedAi && !loggedObservedHit)
            {
                loggedObservedHit = true;
                Debug.Log("[Resonance HUD] Fika remote AI hit accepted");
            }
            bool deflected = d.DeflectedBy?.HasValue == true;
            bool armored =
                result?.HitArmorID?.HasValue == true
                || d.DidArmorDamage > 0
                || d.BlockedBy?.HasValue == true
                || deflected;
            bool brokenNow = cracked && armorTime == Time.unscaledTime;
            if (Plugin.hits.Value)
            {
                hitTiming.Start(stamp);
            }
            TriggerHitFeedback(
                HudRules.HitKind(
                    brokenNow,
                    deflected,
                    armored,
                    result?.Penetrated ?? d.Penetrated,
                    part == EBodyPart.Head
                )
            );
            if (Plugin.armor.Value && armored)
            {
                MarkArmor(false);
            }
        }
        catch (Exception e)
        {
            if (!hitWarning)
            {
                Debug.LogWarning("[Resonance HUD] hit capture " + e);
            }
            hitWarning = true;
        }
    }
}
