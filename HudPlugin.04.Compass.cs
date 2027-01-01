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

// Build the compass masks once. Positions use logical HUD units until the final transform.
static partial class Hud
{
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
    static readonly Texture2D[] dialMasks = new Texture2D[16];

    static Texture2D DialMask(int slot, int kind, float width, float height)
    {
        bool feather = softEdges.Value && (kind == 0 || kind == 4 || kind == 2 && width >= 540);
        if (feather)
            slot =
                kind == 0 ? 12
                : kind == 4 ? 13
                : 14;
        if (dialMasks[slot])
        {
            return dialMasks[slot];
        }
        int w =
            kind == 4 ? 540
            : kind == 2 && feather ? 540
            : kind == 0 ? 2160
            : kind == 1 ? 64
            : kind == 2 ? 16
            : 24;
        int h =
            kind == 4 ? 1
            : kind == 0 ? 96
            : kind == 1 ? 48
            : (int)(height + 4) * 4;
        var pixels = new Color32[w * h];
        for (int j = 0; j < h; j++)
        {
            float y =
                (j + .5f) * .25f
                - (
                    kind == 0 ? 3
                    : kind == 1 ? 2
                    : h * .125f
                );
            for (int i = 0; i < w; i++)
            {
                float x = (i + .5f - w * .5f) * .25f;
                pixels[(h - j - 1) * w + i] = new Color32(
                    255,
                    255,
                    255,
                    (byte)(
                        (kind == 4 ? 255 : HudRules.DialCoverage(kind, x, y, width, height))
                        * (feather ? HudRules.CompassEdge(kind == 0 ? x : x * 4) : 1)
                    )
                );
            }
        }
        return dialMasks[slot] = UploadIcon(w, h, pixels);
    }

    static void DialPaint(Rect rect, Texture2D mask, int rgb, float alpha, float crop = 1)
    {
        rect.y = CompassY(rect.y, rect.height);
        BattleUI.color = new Color(
            (rgb >> 16 & 255) / 255f,
            (rgb >> 8 & 255) / 255f,
            (rgb & 255) / 255f,
            alpha
        );
        BattleUI.DrawTextureWithTexCoords(
            rect,
            mask,
            new Rect((1 - crop) * .5f, inverted ? 1 : 0, crop, inverted ? -1 : 1)
        );
    }

    static void DialBar(float x, float y, float w, float h, int rgb, float opacity)
    {
        bool horizontal = w > h;
        int slot =
            horizontal ? (h == 1 ? 2 : 3)
            : h == 18 ? 4
            : h == 14 ? 5
            : h == 12 ? 6
            : h == 9 ? 7
            : h == 4 ? 8
            : h == 6 ? 9
            : 10;
        var rect = horizontal ? new Rect(x, y - 2, w, h + 4) : new Rect(x - 3, y - 2, 6, h + 4);
        DialPaint(rect, DialMask(slot, horizontal ? 2 : 3, w, h), rgb, opacity);
    }

    static float DialOffset(float delta) =>
        Mathf.Clamp(delta * (compassDesign.Value == 4 ? 6.6f : 4.5f), -270, 270);

    static void DrawCompass(float cx, float h, bool demo)
    {
        int design = compassDesign.Value;
        if (design == 4)
            slotIndex = 156;
        bool retroDial = design == 4,
            arc = design == 1 || retroDial,
            amber = design == 2,
            thin = design == 3;
        float baseline =
                h
                - (
                    arc ? 53
                    : amber ? 52
                    : 48
                ),
            t = Time.unscaledTime;
        const float span = 270;
        int accent = Tint(
            Shade.Compass,
            amber ? 0xffcd76
                : retroDial && !Plugin.StandardColors ? 0xffab20
                : 0x91ffe7
        );
        int scaleColor = Tint(Shade.Scale, retroDial && !Plugin.StandardColors ? accent : White);
        if (amber)
        {
            DialPaint(
                new Rect(cx - span, baseline - 3, span * 2, 41),
                DialMask(15, 4, 540, 41),
                0x020a10,
                .7f
            );
            DialBar(cx - span, baseline - 3, span * 2, 1, accent, .75f);
            DialBar(cx - span, baseline + 37, span * 2, 1, scaleColor, .3f);
            DrawRectangle(cx - 45, CompassY(baseline - 3, 41), 90, 41, 0x091821, .95f);
            DialBar(cx - 45, baseline - 3, 90, 2, accent, 1);
        }
        else if (arc)
        {
            DialPaint(
                new Rect(
                    cx - span,
                    baseline - (retroDial ? 5.25f : 3),
                    span * 2,
                    retroDial ? 42 : 24
                ),
                DialMask(0, 0, 0, 0),
                accent,
                retroDial ? 1 : .68f,
                span / 270f
            );
        }
        else if (thin)
        {
            DialBar(cx - span, baseline, span * 2, 1, scaleColor, .52f);
        }
        else
        {
            for (int side = -1; side <= 1; side += 2)
            {
                DialBar(cx + side * 44, baseline + 3, 1, 18, accent, .6f);
            }
        }
        float headingY = arc || thin ? baseline - 48 : baseline - 3;
        // Divide every 15 degree sector evenly without rounding intermediate ticks.
        int divisions = retroDial ? 8 : 3;
        int origin = bearing / 15 * 15;
        for (int tick = -4 * divisions; tick <= 5 * divisions; tick++)
        {
            float angle = origin + tick * 15f / divisions;
            int i = Mathf.RoundToInt(angle);
            float dx = (angle - bearing) * (retroDial ? 6.6f : 4.5f),
                dist = Math.Abs(dx);
            if (Math.Abs(angle - bearing) > 60)
                continue;
            if (dist > 270 || !retroDial && dist < 43)
            {
                continue;
            }
            float alpha = softEdges.Value ? HudRules.CompassEdge(dx) : 1f;
            if (alpha <= 0)
            {
                continue;
            }
            float lineY = baseline + (arc ? HudRules.DialBend(dx) * (retroDial ? 1.75f : 1) : 0);
            bool major = tick % divisions == 0;
            float len =
                retroDial ? (major ? 18 : 6)
                : thin ? (major ? 6 : 3)
                : i % 45 == 0 ? 12
                : major ? 9
                : 4;
            DialBar(
                cx + dx,
                lineY,
                thin ? 1 : 1.5f,
                len,
                i % 45 == 0 ? Tint(Shade.Scale, accent) : scaleColor,
                alpha
            );
            if (i % 15 != 0 || !retroDial && dist < 56)
            {
                continue;
            }
            float hit = demo ? 0 : HitDigit(i - bearing, t);
            if (thin && i % 45 != 0 && hit <= 0 && !numericScale.Value)
            {
                continue;
            }
            int index = HudRules.Bearing(i) / 15;
            var name = hit > 0 || numericScale.Value ? degreeNames[index] : scales[index];
            alpha = Math.Max(alpha, hit);
            float y = CompassY(
                lineY
                    + (
                        retroDial ? 30
                        : thin ? 7
                        : 12
                    ),
                retroDial ? 25 : 21
            );
            if (retroDial)
            {
                DrawReadout(
                    cx + dx - 23,
                    y,
                    46,
                    name,
                    19,
                    scaleColor,
                    alpha,
                    true,
                    TextAnchor.MiddleCenter
                );
                if (hit > 0)
                    DrawReadout(
                        cx + dx - 23,
                        y,
                        46,
                        name,
                        19,
                        0xff493f,
                        hit,
                        true,
                        TextAnchor.MiddleCenter
                    );
                continue;
            }
            float x = cx + dx - 4 * name.Length - 3;
            DrawLabel(x + 1, y + 1, 42, name, 13, 0x141618, alpha);
            DrawLabel(x, y, 42, name, 13, Tint(Shade.Scale, White), alpha);
            if (hit > 0)
            {
                DrawLabel(x, y, 42, name, 13, 0xff493f, hit);
            }
        }
        if (headingStyle == null)
        {
            headingStyle = new GUIStyle(BattleUI.Template)
            {
                fontSize = 28,
                fontStyle = Plugin.FaceStyle(6, true),
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(0, 0, 0, 0),
                wordWrap = false,
            };
            if (Typeface(6))
            {
                headingStyle.font = Typeface(6);
            }
            headingStyle.normal.textColor = Color.white;
        }
        headingStyle.fontSize = retroDial ? 31 : 28;
        if (retroDial)
            headingY = baseline - 70;
        string value = HudRules.Heading(bearing);
        if (retroDial)
            Halo(cx, CompassY(headingY, 39) + 19.5f, 73, 27, Tint(Shade.Compass, accent), .42f);
        if (!retroDial || !Plugin.UseDialFace(6))
        {
            BattleUI.color = new Color(.015f, .045f, .06f, .9f);
            BattleUI.Label(
                new Rect(cx - 49, CompassY(headingY, 39) + 1, 100, 39),
                value,
                headingStyle
            );
        }
        BattleUI.color = Color.Lerp(
            Ink(
                Shade.Compass,
                retroDial ? Plugin.RgbColor(Plugin.StandardColors ? 0xb5c5ca : accent)
                    : amber ? new Color(1, .804f, .463f)
                    : arc || thin ? Color.white
                    : new Color(.57f, 1, .91f, 1)
            ),
            new Color(1, .286f, .247f, 1),
            demo ? 0 : HitDigit(0, t)
        );
        if (
            !retroDial
            || !DialText(
                new Rect(cx - 60, CompassY(headingY, 39), 120, 39),
                value,
                36,
                TextAnchor.MiddleCenter,
                6
            )
        )
            BattleUI.Label(new Rect(cx - 50, CompassY(headingY, 39), 100, 39), value, headingStyle);
        if (!amber)
        {
            DialPaint(
                retroDial
                    ? new Rect(cx - 15, baseline - 32, 30, 32)
                    : new Rect(cx - 8, baseline - 12, 16, 12),
                DialMask(1, 1, 0, 0),
                accent,
                1
            );
        }
        if (!retroDial && (arc || thin))
        {
            DialBar(cx, baseline - 1, 2, 14, accent, 1);
        }
    }
}
