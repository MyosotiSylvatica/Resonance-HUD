// Map saved normalized positions into the current viewport and preserve the center offsets for feedback.
using System;
using System.Collections.Generic;
using UnityEngine;
using static ResonanceHUD.Plugin;

namespace ResonanceHUD;

public static partial class HudRules
{
    public static float SnapAxis(
        float delta,
        float start,
        float end,
        float limit,
        float scale,
        bool enabled,
        ref bool held
    )
    {
        float center = (limit - start - end) * .5f;
        held = enabled && Math.Abs(delta - center) * scale <= (held ? 18 : 10);
        return held ? center : delta;
    }

    public static int LayoutScale(int i) =>
        i is 14 or 16 or 17 ? 75
        : i < 6 || i == 7 || i == 8 ? 85
        : 100;

    public static float ShiftGroup(float delta, float start, float end, float limit) =>
        Math.Clamp(delta, Math.Min(0, -start), Math.Max(0, limit - end));

    public static float EaseTurn(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
}

static partial class Hud
{
    static readonly List<Friend> demoFriends = new();
    static bool opticDivider;

    // Reference arc spans 378 of 1672 pixels at default zoom.
    const float RetroCompassScale = HudRules.DialFactor;

    static void PlaceExtras(float W, float H, bool demo)
    {
        float cx = W / 2,
            cy = H / 2;
        var sq = HudRules.SquadLayout((demo || tryingLayout) ? Plugin.marginLeft : Plugin.left.Value, H);
        void Place(int i, float x, float y, float width, float height, bool centered = true)
        {
            var cfg = places[i];
            float k = ((demo || tryingLayout) ? draftSize[i] : cfg.Size.Value) * .01f;
            if (i == 6 && compassDesign.Value == 4)
                k *= RetroCompassScale;
            int dx = (demo || tryingLayout) ? draftX[i] : cfg.X.Value,
                dy = (demo || tryingLayout) ? draftY[i] : cfg.Y.Value;
            float w = width * k,
                h = height * k;
            if (centered)
            {
                x -= w / 2;
                y -= h / 2;
            }
            defaults[i] = new Rect(x, y, width, height);
            if (i == 10 || i == 11)
            {
                x = Mathf.Clamp(x + dx, 0, W - w);
                y = Mathf.Clamp(y + dy, 0, H - h);
            }
            else
            {
                x = SafeX(i,W,H,w,dx,x);
                y = HudRules.DecodeAxis(dy, H - h, y);
            }
            placed[i] = new Rect(x, y, w, h);
        }
        float cs = ((demo || tryingLayout) ? draftSize[6] : places[6].Size.Value) * .01f;
        if (compassDesign.Value == 4)
            cs *= RetroCompassScale;
        Place(6, cx, H - (compassDesign.Value == 4 ? 131 : 55) * cs, 600, 110);
        Place(7, sq.x + Plugin.EdgeInset(W, H), sq.y, 248, 244, false);
        int side = Kit(6);
        float ax = cx + (side==0 ? 0 : side==2 ? -157 : 157), ay = cy - (side==0 ? 104 : 0);
        Place(14, ax, ay, 210, 46);
        Place(16, ax, ay - 29, 210, 24);
        Place(17, ax, ay + 30, 210, 28);
        Place(15, cx - 161, cy, 214, 176);
        Place(9, cx, cy, 42, 42);
        Place(10, cx, cy, 90, 90);
        Place(11, cx, H * 718 / 1080, 280, 82);
        Place(12, cx, cy + 52, 34, 36);
        float f = placed[10].width / 90;
        Place(
            13,
            placed[10].center.x + (clearSight.Value ? Mathf.Max(34, 47 * f) : 40 * f),
            placed[10].center.y + (clearSight.Value ? 14 * f : 0),
            30,
            32
        );
    }

    static void DrawReticleAt(Vector2 point, float scale, float opacity)
    {
        var old = BattleUI.matrix;
        try
        {
            BattleUI.matrix =
                old
                * Matrix4x4.TRS(
                    new Vector3(point.x, point.y, 0),
                    Quaternion.identity,
                    new Vector3(scale, scale, 1)
                )
                * Matrix4x4.Translate(new Vector3(-32, -32, 0));
            DrawReticleShape(32, 32, reticle.Value, opacity);
        }
        finally
        {
            BattleUI.matrix = old;
        }
    }

    internal static void DrawTacticalPanels(float W, float H, bool demo, Vector2 anchor)
    {
        var b = defaults[8];
        float scale = ((demo || tryingLayout) ? draftSize[8] : places[8].Size.Value) * .01f;
        var z = placed[8] = new Rect(
            SafeX(8,W,H,b.width*scale,(demo || tryingLayout) ? draftX[8] : places[8].X.Value,b.x),
            HudRules.DecodeAxis((demo || tryingLayout) ? draftY[8] : places[8].Y.Value, H - b.height * scale, b.y),
            b.width * scale,
            b.height * scale
        );
        if (!BattleUI.Active && Event.current.type != EventType.Repaint)
        {
            return;
        }
        var old = BattleUI.matrix;
        var color = BattleUI.color;
        void Transform(int i)
        {
            textGroup = i;
            var r = placed[i];
            float k = r.width / defaults[i].width;
            BattleUI.matrix =
                old
                * Matrix4x4.TRS(
                    new Vector3(r.x, r.y, 0),
                    Quaternion.identity,
                    new Vector3(k, k, 1)
                );
        }
        try
        {
            if (
                demo
                    ? Plugin.AllInPreview || weapon.Value && gunZoom.Value
                    : weapon.Value && gunZoom.Value && gun != "" && zoom10 > 0 && !inGL
            )
            {
                textGroup = 8;
                slotIndex = 64;
                var opticColor = BattleUI.color;
                try
                {
                    BattleUI.PanelOpacity = demo ? 1 : HandOpacity;
                    BattleUI.color = opticColor;
                    if (BattleUI.PanelOpacity > 0)
                        DrawMagnification(z.x, z.center.y, scale, opticDivider, demo);
                }
                finally
                {
                    BattleUI.PanelOpacity = 1;
                    BattleUI.color = opticColor;
                }
            }
            if (demo ? Plugin.AllInPreview || team.Value : team.Value && friends.Count > 0)
            {
                if (demo && demoFriends.Count == 0)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        var friend = new Friend
                        {
                            nick =
                                i == 0 ? "LTSDBE"
                                : i == 1 ? "Maverick"
                                : "Northwind",
                            limit = 440,
                            life = i == 1 ? 166 : 420,
                            health = i == 1 ? "166 / 440" : "420 / 440",
                            status = i == 1 ? 3 : 0,
                        };
                        friend.number.Update("0" + (i + 1));
                        demoFriends.Add(friend);
                    }
                }
                Transform(7);
                slotIndex = 80;
                DrawSquadList(0, bearing, Plugin.alpha.Value * .01f, demo);
            }
            if (demo && Plugin.AllInPreview || compass.Value)
            {
                Transform(6);
                inverted = (demo || tryingLayout) ? draftFlip : flipCompass.Value;

                DrawCompass(300, 110, demo);
                if (!demo)
                {
                    DrawEvents(300, 110);
                }
                if (demo && Plugin.AllInPreview || markers.Value)
                {
                    DrawSquadPins(300, 110, demo);
                }
            }
            BattleUI.matrix = old;
            if (demo && (Plugin.AllInPreview || aim.Value))
            {
                DrawReticleAt(placed[9].center, placed[9].width / 42, 1);
            }
            if ((demo && Plugin.AllInPreview || damageNumbers.Value) && (demo || DamageVisible))
            {
                slotIndex = 128;
                for (int j = 0; j < 3; j++)
                {
                    if (((demo || tryingLayout) ? draftDamageAlpha[j] : damageAlpha[j].Value) == 0)
                        continue;
                    Transform(
                        j == 0 ? 16
                        : j == 1 ? 14
                        : 17
                    );
                    DrawDamageNumbers(demo, j);
                    BattleUI.matrix = old;
                }
            }
            if ((demo && Plugin.AllInPreview || targetVitals.Value) && (demo || TargetVisible))
            {
                Transform(15);
                slotIndex = 142;
                DrawTargetHealth(demo);
                BattleUI.matrix = old;
            }
            if (demo && Plugin.AllInPreview || hits.Value)
            {
                var kill = placed[11].center;
                float ks = placed[11].width / 280;
                DrawKill(
                    kill.x,
                    kill.y,
                    demo ? .25f : Time.unscaledTime - killTime,
                    demo || killHead,
                    demo ? "Scav" : killTitle,
                    demo ? "M32A1   /   86 m   /   +120 XP" : killDetail,
                    ks,
                    demo
                );
                if (!demo)
                {
                    killTiming.Draw(Time.unscaledTime - killTime, activeBannerSeconds);
                }
                // With Overlay enabled, only the muzzle-dependent elements wait for the camera.
                if (demo || !BattleUI.Active || !aim.Value)
                {
                    DrawAnchoredFeedback(W, H, demo, anchor);
                }
            }
        }
        finally
        {
            BattleUI.matrix = old;
            BattleUI.color = color;
        }
    }

    static void DrawAnchoredFeedback(float W, float H, bool demo, Vector2 anchor)
    {
        var offset = anchor - new Vector2(W / 2, H / 2);
        var at = placed[10].center + offset;
        float hitScale = placed[10].width / 90;
        if (demo && Plugin.AllInPreview || armor.Value)
        {
            var target = placed[13].center + offset;
            var own = placed[12].center;
            PaintShields(
                target.x,
                target.y,
                own.x,
                own.y,
                demo ? .08f : Time.unscaledTime - armorTime,
                demo || cracked,
                demo ? .1f : Time.unscaledTime - selfTime,
                placed[13].width / 30,
                true,
                placed[12].width / 34
            );
        }
        float age = demo ? .05f : Time.unscaledTime - pulseAt;
        DrawHitMarker(at, demo ? 0 : pulseKind, age, hitScale, demo);
        if (!demo)
        {
            if (hitTiming.Pending)
            {
                hitTiming.Draw(
                    age,
                    HudRules.StrokeLife(
                        pulseKind,
                        hitStyle.Value == HitStyle.Alternative,
                        clearSight.Value && pulseKind < 6,
                        burstHit,
                        Plugin.stroke.duration.Value
                    )
                );
            }
        }
    }
}
