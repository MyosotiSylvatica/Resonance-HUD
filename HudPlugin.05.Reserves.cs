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

// Keep the outgoing magazine visible while the new reserve order settles.
static partial class Hud
{
    static int AmmoTint(float fraction, Shade normal) =>
        HudRules.AmmoTier(fraction) switch
        {
            2 => Tint(Shade.Empty, 0xff6552),
            1 => Tint(Shade.Low, 0xffd27b),
            _ => Tint(normal, White),
        };

    static int overflowCount;
    static string overflowText;
    static string OverflowLabel(int count)
    {
        if (count != overflowCount || overflowText == null)
        {
            overflowCount = count;
            overflowText = "+" + HudRules.CountText(count);
        }
        return overflowText;
    }

    static void DrawReservePanel(bool compact)
    {
        var row = new HudRules.ReserveRow(compact);
        const int width = HudRules.PanelWidth - HudRules.ReserveStart;
        BattleUI.BeginGroup(new Rect(HudRules.ReserveStart, compact ? 81 : 82, width, row.height));
        try
        {
            DrawReserves(width - 4, 0, row);
        }
        finally
        {
            BattleUI.EndGroup();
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
            {
                return;
            }
            float ratio = HudRules.Ratio(n, cap);
            int col = AmmoTint(cap > 0 ? ratio : -1, Shade.Mag);
            float width = moving ? 34 * stretch : 34;
            bool ready = pic.Draw(
                item,
                new Rect(x + 20 - width / 2, y, width, row.icon),
                alpha,
                fill: cap > 0 ? ratio : -1
            );
            if (!ready)
            {
                // Keep the slot visible when a modded magazine has no usable atlas sprite.
                float left = x + 12, h = row.icon - 5;
                DrawRectangle(left, y+2, 16, 1, col, alpha);
                DrawRectangle(left, y+2+h, 16, 1, col, alpha);
                DrawRectangle(left, y+2, 1, h, col, alpha);
                DrawRectangle(left+15, y+2, 1, h, col, alpha);
                if (cap > 0 && n > 0)
                    DrawRectangle(left+2, y+1+h-(h-3)*ratio, 12, (h-3)*ratio, col, .75f*alpha);
            }
            DrawRectangle(x + 7, y + row.bar, 26, 1, White, .28f * alpha);
            if (n > 0)
            {
                DrawRectangle(x + 7, y + row.bar, 26 * ratio, 1, col, alpha);
            }
            DrawReadout(
                x,
                y + row.text,
                40,
                n < 0 ? "—" : HudRules.CountText(n),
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
        {
            for (int i = 0; i < oldCount; i++)
            {
                var old = previous[i];
                bool shared = aligned && i > 0 && old.id == reserves[i - 1].id;
                if (shared)
                {
                    continue;
                }
                float at = HudRules.MagX(oldEdge, oldCount, i, ease, true);
                DrawOne(at, top, old.item, old.pic, old.n, old.cap, 1 - blend, true);
            }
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
            bool illustrated = more.pic.Draw(
                more.item,
                new Rect(edge + HudRules.MagStep * (1 - ease), top, 34, row.icon),
                alpha,
                true,
                fill: more.cap > 0 ? HudRules.Ratio(more.n, more.cap) : -1
            );
            DrawReadout(
                edge + (illustrated ? 24 : 4),
                top + (row.icon - 18) / 2,
                illustrated ? 36 : 52,
                OverflowLabel(reserves.Count - visible),
                12,
                Tint(Shade.Mag, 0xe1e9ef),
                alpha
            );
        }
    }
}
