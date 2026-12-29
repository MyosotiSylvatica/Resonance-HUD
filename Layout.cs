// Resonance HUD | Copyright (c) 2026 Echo
// SPDX-License-Identifier: MIT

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

    public static int LayoutScale(int i) => i < 6 || i == 7 || i == 8 ? 85 : 100;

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

    static void PlaceExtras(float W, float H, bool demo)
    {
        float cx = W / 2,
            cy = H / 2;
        var sq = HudRules.SquadLayout(Plugin.left.Value, H);
        void Place(int i, float x, float y, float width, float height, bool centered = true)
        {
            var cfg = places[i];
            float k = (demo ? draftSize[i] : cfg.Size.Value) * .01f;
            int dx = demo ? draftX[i] : cfg.X.Value,
                dy = demo ? draftY[i] : cfg.Y.Value;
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
                x = HudRules.DecodeAxis(dx, W - w, x);
                y = HudRules.DecodeAxis(dy, H - h, y);
            }
            placed[i] = new Rect(x, y, w, h);
        }
        float cs = (demo ? draftSize[6] : places[6].Size.Value) * .01f;
        Place(6, cx, H - 55 * cs, 600, 110);
        Place(7, sq.x, sq.y, 248, 244, false);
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
        var old = GUI.matrix;
        try
        {
            GUI.matrix =
                old
                * Matrix4x4.TRS(
                    new Vector3(point.x, point.y, 0),
                    Quaternion.identity,
                    new Vector3(scale, scale, 1)
                )
                * Matrix4x4.Translate(new Vector3(-32, -32, 0));
            ReticleAt(32, 32, reticle.Value, opacity);
        }
        finally
        {
            GUI.matrix = old;
        }
    }

    internal static void ExtraWidgets(float W, float H, bool demo, Vector2 anchor)
    {
        var b = defaults[8];
        float scale = (demo ? draftSize[8] : places[8].Size.Value) * .01f;
        var z = placed[8] = new Rect(
            HudRules.DecodeAxis(demo ? draftX[8] : places[8].X.Value, W - b.width * scale, b.x),
            HudRules.DecodeAxis(demo ? draftY[8] : places[8].Y.Value, H - b.height * scale, b.y),
            b.width * scale,
            b.height * scale
        );
        if (Event.current.type != EventType.Repaint)
            return;
        var old = GUI.matrix;
        var color = GUI.color;
        void Transform(int i)
        {
            var r = placed[i];
            float k = r.width / defaults[i].width;
            GUI.matrix =
                old
                * Matrix4x4.TRS(
                    new Vector3(r.x, r.y, 0),
                    Quaternion.identity,
                    new Vector3(k, k, 1)
                );
        }
        try
        {
            if (demo || weapon.Value && gun != "" && zoom10 > 0 && !inGL)
            {
                slotIndex = 64;
                OpticRow(z.x, z.center.y, scale, opticDivider, demo);
            }
            if (demo || team.Value && friends.Count > 0)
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
                SquadList(0, bearing, Plugin.alpha.Value * .01f, demo);
            }
            if (demo || compass.Value)
            {
                Transform(6);
                inverted = demo ? draftFlip : flipCompass.Value;
                OpenCompass(demo);
                Compass(300, 110, demo);
                if (!demo)
                    DrawEvents(300, 110);
                if (demo || markers.Value)
                    Pins(300, 110, demo);
            }
            GUI.matrix = old;
            if (demo)
                DrawReticleAt(placed[9].center, placed[9].width / 42, 1);
            if (demo || hits.Value)
            {
                var offset = anchor - new Vector2(W / 2, H / 2);
                var at = placed[10].center + offset;
                var kill = placed[11].center;
                float hs = placed[10].width / 90,
                    ks = placed[11].width / 280;
                if (demo || armor.Value)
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
                DrawKill(
                    kill.x,
                    kill.y,
                    demo ? .55f : Time.unscaledTime - killTime,
                    demo || killHead,
                    demo ? "Scav" : killTitle,
                    demo ? "M32A1   /   86 m   /   +120 XP" : killDetail,
                    ks,
                    demo
                );
                Marker(
                    at,
                    demo ? 0 : pulseKind,
                    demo ? .05f : Time.unscaledTime - pulseAt,
                    hs,
                    demo
                );
            }
        }
        finally
        {
            GUI.matrix = old;
            GUI.color = color;
        }
    }
}
