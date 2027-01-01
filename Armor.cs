// Detect a break by comparing durability before and after the damage callback.
using System;
using EFT;
using EFT.Ballistics;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace ResonanceHUD;

using static ResonanceHUD.Plugin;

static partial class Hud
{
    static float armorTime = -10,
        selfTime = -10;
    static bool cracked,
        armorWarning;
    const int ShieldBlue = 0x70d6ff,
        ShieldAmber = 0xffbf54,
        ShieldRed = 0xff6059;
    static readonly Texture2D[] shields = new Texture2D[6];

    static void ArmorBefore(ArmorComponent __instance, out bool __state)
    {
        __state = false;
        try
        {
            __state =
                local != null
                && (
                    HudHost.CombatEnabled || Feedback.Enabled
                    || Plugin.hits.Value
                        && (Plugin.armor.Value || Plugin.hitStyle.Value == HitStyle.Alternative)
                )
                && !__instance.IsDestroyed
                && __instance.Repairable?.Durability > 0;
        }
        catch (Exception e)
        {
            ArmorError(e);
        }
    }

    static void ArmorError(Exception e)
    {
        if (!armorWarning)
        {
            Debug.LogWarning("[Resonance HUD] armor " + e.Message);
        }
        armorWarning = true;
    }

    static void ArmorAfter(ArmorComponent __instance, ref DamageInfo __0, bool __state)
    {
        try
        {
            if (
                !__state
                || __0 == null
                || __0.DamageType != EDamageType.Bullet
                || !(__instance.IsDestroyed || __instance.Repairable?.Durability <= 0)
            )
            {
                return;
            }
            var target = __0.HittedBallisticCollider?.TryCast<BodyPartCollider>()?.Player;
            if (target == null)
            {
                return;
            }
            if (target.ProfileId == local)
            {
                if (HudHost.CombatEnabled && !inRange)
                    LastArmorBreak = Time.unscaledTime;
                Feedback.QueueSound(4);
                selfTime = Time.unscaledTime;
                return;
            }
            var shooter = __0.Player?.iPlayer;
            if (
                shooter != null
                && HudRules.ShowShot(
                    local,
                    shooter.ProfileId,
                    target.IsAI,
                    target.IsYourPlayer,
                    true,
                    true,
                    IsObservedBot(target)
                )
            )
            {
                MarkArmor(true);
                TriggerHitFeedback(3);
            }
        }
        catch (Exception e)
        {
            ArmorError(e);
        }
    }

    static void MarkArmor(bool destroyed)
    {
        float time = Time.unscaledTime;
        if (!destroyed && cracked && time - armorTime < .45f)
        {
            return;
        }
        cracked = destroyed;
        armorTime = time;
    }

    static Texture2D Shield(bool broken)
    {
        int style = Kit(1);
        int index = (style is 1 or 2 ? style*2 : 0) + (broken ? 1 : 0);
        if (shields[index])
        {
            return shields[index];
        }
        var tex = new Texture2D(96, 104, TextureFormat.RGBA32, false);
        for (int y = 0; y < 104; y++)
        {
            for (int x = 0; x < 96; x++)
            {
                float u = (x - 47.5f) / 44f,
                    v = (103 - y - 4) / 95f;
                float edge = Math.Abs(u);
                float cut =
                    v < .34f ? .24f - 1.4f * v
                    : v < .46f ? -.236f + 3.5f * (v - .34f)
                    : .184f - .68f * (v - .46f);
                bool gap = broken && Math.Abs(u - cut) < .105f;
                float margin = Mathf.Min(
                    v - .125f * edge,
                    Mathf.Min((1 - edge) * .46f, 1 - v - .2f * edge - .38f * edge * edge * edge)
                );
                if(style==1) margin=Mathf.Min(Mathf.Min(v,1-v),.46f*(1-edge));
                if(style==2) margin=Mathf.Min(Mathf.Min(v,1-v),.46f*(1-edge)-.8f*Mathf.Abs(v-.5f)+.16f);
                bool rim = margin < .086f || broken && Math.Abs(u - cut) < .17f;
                tex.SetPixel(
                    x,
                    y,
                    margin < 0 || gap
                        ? Color.clear
                        : new Color(
                            1,
                            1,
                            1,
                            rim ? 1f
                                : broken ? .72f
                                : .35f
                        )
                );
            }
        }
        tex.Apply(false, true);
        return shields[index] = tex;
    }

    static void DrawShields(float x, float y, float cxScreen, float cyScreen, float factor) =>
        PaintShields(
            x,
            y,
            cxScreen,
            cyScreen,
            Time.unscaledTime - armorTime,
            cracked,
            Time.unscaledTime - selfTime,
            factor
        );

    static void PaintShields(
        float x,
        float y,
        float cxScreen,
        float cyScreen,
        float enemyAge,
        bool splitArmor,
        float ownAge,
        float factor,
        bool placedShield = false,
        float ownScale = 1
    )
    {
        void Show(float age, float life, bool split, bool own, int color)
        {
            if (age < 0 || age >= life)
            {
                return;
            }
            float a = Mathf.Clamp01((life - age) / .2f);
            float size = (own ? 26 * ownScale : 20 * factor) * (1 + .18f * Mathf.Exp(-age * 14));
            float cx = own ? cxScreen : x + 40 * factor,
                cy = own ? cyScreen + 52 : y;
            if (!own && Plugin.clearSight.Value)
            {
                float duration = split ? .48f : .24f;
                if (age >= duration)
                {
                    return;
                }
                a = Mathf.Clamp01((duration - age) / .14f) * (split ? .92f : .72f);
                size = 16 * factor;
                cx = x + Mathf.Max(34, 47 * factor);
                cy = y + 14 * factor;
            }
            if (placedShield)
            {
                cx = own ? cxScreen : x;
                cy = own ? cyScreen : y;
            }
            a *=
                Plugin
                    .strength[
                        own ? 6
                        : split ? 2
                        : 1
                    ]
                    .Value * .01f;
            if (a <= 0)
            {
                return;
            }
            if(Kit(1)==3) return;
            var image = Shield(split);
            BattleUI.color = new Color(0, 0, 0, .84f * a);
            BattleUI.DrawTexture(
                new Rect(cx - size / 2 - 1, cy - size * .54f - 1, size + 2, size * 1.08f + 2),
                image
            );
            BattleUI.color = new Color(
                (color >> 16) / 255f,
                (color >> 8 & 255) / 255f,
                (color & 255) / 255f,
                a
            );
            BattleUI.DrawTexture(
                new Rect(cx - size / 2, cy - size * .54f, size, size * 1.08f),
                image
            );
        }
        Show(
            enemyAge,
            splitArmor ? .78f : .45f,
            splitArmor,
            false,
            Tint(splitArmor ? Shade.Break : Shade.Armor, splitArmor ? ShieldAmber : ShieldBlue)
        );
        Show(ownAge, 1.15f, true, true, Tint(Shade.Self, ShieldRed));
    }
}
