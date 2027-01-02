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

// Limit spare magazines to the reload candidates accessible from the current equipment.
static partial class Hud
{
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
                {
                    break;
                }
                found[j] = b;
                j--;
            }
            found[j] = m;
        }
        bool changed = reserves.Count != found.Count;
        for (int i = 0; !changed && i < found.Count; i++)
        {
            changed = reserves[i].id != found[i].id;
        }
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
        {
            return fallback;
        }
        string key = HudRules.ShortKey(item.StringTemplateId);
        return HudRules.ItemLabel(key, key.Localized(), item.ShortName, fallback);
    }

    static void RefreshReserveMagazines(Player p, Weapon weapon, Magazine mag)
    {
        string active = mag?.Id.ToString();
        if (lastWeapon == weapon.Pointer && inserted == active && now < nextInventory)
        {
            return;
        }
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
            {
                emptySince = now;
            }
            if (now - emptySince < 2.5f)
            {
                return;
            }
        }
        else
        {
            emptySince = -1;
        }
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
                {
                    return;
                }
                string id = spare.Id.ToString();
                if (id == active)
                {
                    return;
                }
                if (quick)
                {
                    quickIds.Add(id);
                    return;
                }
                foreach (var seen in found)
                {
                    if (seen.id == id)
                    {
                        return;
                    }
                }
                NativePicture pic = null;
                foreach (var old in reserves)
                {
                    if (old.id == id)
                    {
                        pic = old.pic;
                        break;
                    }
                }
                found.Add((id, spare.Count, spare.MaxCount, spare, pic ?? new NativePicture()));
            }
            if (!selectorFailed && p.InventoryController != null)
            {
                try
                {
                    var choices = AmmoSelector.FindAmmoForWeapon(p.InventoryController, weapon);
                    if (choices != null)
                    {
                        foreach (var choice in choices)
                        {
                            AddSpare(choice, true);
                        }
                    }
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
                {
                    continue;
                }
                var grids = root.ContainedItem?.TryCast<CompoundItem>()?.Grids;
                if (grids == null)
                {
                    continue;
                }
                foreach (var grid in grids)
                {
                    foreach (var candidate in grid.Items)
                    {
                        AddSpare(candidate, false);
                    }
                }
            }
            if (selectorFailed || quickIds.Count == 0)
            {
                foreach (var m in found)
                {
                    quickIds.Add(m.id);
                }
            }
            TrackInventory(reload);
            inserted = active;
        }
        catch (Exception ex)
        {
            previous.Clear();
            reserves.Clear();
            if (!inventoryWarned)
            {
                Debug.LogWarning("[Resonance HUD] inventory " + ex);
            }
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
                : Math.Abs(a) < .54f * (.88f - b) / .91f && b < .88f,
            _ => Math.Abs(a - .28f * (1 - b) * (1 - b) + .35f) < .45f,
        };

    static Texture2D Icon(int id)
    {
        if (icons[id])
        {
            return id == 1 && Plugin.sharpBolt.Value ? BoltTwo()
                : id < 3 ? PickIcon(id, icons[id])
                : icons[id];
        }
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
        var rim = id < 3 ? new Texture2D(n, n, TextureFormat.RGBA32, true) : null;
        var ink = new Color[n * n];
        var bounds = rim ? new Color[n * n] : null;
        var circle = new Vector2[20];
        for (int i = 0; i < circle.Length; i++)
        {
            circle[i] = new Vector2(Mathf.Cos(i * Mathf.PI / 10), Mathf.Sin(i * Mathf.PI / 10));
        }
        for (int y = 0; y < n; y++)
        {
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
                {
                    continue;
                }
                bool inner = on,
                    outer = on;
                if (!on)
                {
                    foreach (var d in circle)
                    {
                        if (Inside(id, a + d.x * .06f, b + d.y * .06f))
                        {
                            inner = true;
                            break;
                        }
                        if (Inside(id, a + d.x * .125f, b + d.y * .125f))
                        {
                            outer = true;
                        }
                    }
                }
                bounds[index] = inner
                    ? new Color(.94f, .98f, 1, .94f)
                    : new Color(.02f, .06f, .09f, outer ? .98f : 0);
            }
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
        if (id < 3)
            BuildVariants(id, ink, n);
        return id == 1 && Plugin.sharpBolt.Value ? BoltTwo()
            : id < 3 ? PickIcon(id, tex)
            : tex;
    }

    static void DrawGauge(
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
            BattleUI.color = Color.white;
            BattleUI.DrawTexture(rect, strokes[id]);
        }
        BattleUI.color = new Color(.06f, .1f, .12f, .88f * alpha);
        BattleUI.DrawTexture(rect, icon);
        BattleUI.color = new Color(1, 1, 1, (id < 3 ? .16f : .45f) * alpha);
        BattleUI.DrawTexture(rect, icon);
        if (pct <= 0)
        {
            return;
        }
        BattleUI.color = new Color(
            (color >> 16) / 255f,
            (color >> 8 & 255) / 255f,
            (color & 255) / 255f,
            alpha
        );
        BattleUI.DrawTextureWithTexCoords(
            new Rect(x, y + h * (1 - pct), w, h * pct),
            icon,
            new Rect(0, 0, 1, pct)
        );
    }

    static readonly System.Collections.Generic.Dictionary<
        (int size, bool bold, TextAnchor align, int group),
        GUIStyle
    > faces = new();

    static GUIStyle ReadoutStyle(int size, bool bold, TextAnchor align)
    {
        var key = (size, bold, align, Typeface(textGroup) != null ? textGroup : -1);
        if (faces.TryGetValue(key, out var style))
        {
            return style;
        }
        style = new GUIStyle(BattleUI.Template)
        {
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0),
            alignment = align,
            fontSize = size,
            fontStyle = Plugin.FaceStyle(textGroup, bold),
        };
        style.normal.textColor = Color.white;
        if (key.Item4 >= 0)
        {
            style.font = Typeface(textGroup);
        }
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

    static readonly ReadoutSlot[] slots = new ReadoutSlot[176];
    static int slotIndex;
    static Texture2D zeroIcon;

    static void DrawReadout(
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
        {
            return;
        }
        if (Plugin.UseDialFace(textGroup))
        {
            BattleUI.color = Plugin.RgbColor(color, alpha);
            if (DialText(new Rect(x, y, width, size + 6), text, size, align, textGroup))
                return;
        }
        var style = ReadoutStyle(size, bold, align);
        var slot = slots[slotIndex++ % slots.Length] ??= new ReadoutSlot();
        if (slot.text != text || slot.original != style || slot.width != width)
        {
            if (slot.content == null)
            {
                slot.content = new GUIContent(text);
            }
            else if (slot.text != text)
            {
                slot.content.text = text;
            }
            slot.fitted = style;
            if (measure || Typeface(textGroup) != null || text.Length * size * .76f > width)
            {
                float measured = style.CalcSize(slot.content).x;
                if (measured > width)
                {
                    slot.fitted = ReadoutStyle(
                        Math.Max(11, (int)(size * width / measured)),
                        bold,
                        align
                    );
                }
            }
            slot.original = style;
            slot.text = text;
            slot.width = width;
        }
        if (shadow)
        {
            BattleUI.color = new Color(.012f, .025f, .04f, .88f * alpha);
            BattleUI.Label(new Rect(x + 1, y + 1.25f, width, size + 6), slot.content, slot.fitted);
        }
        BattleUI.color = new Color(
            (color >> 16) / 255f,
            (color >> 8 & 255) / 255f,
            (color & 255) / 255f,
            alpha
        );
        BattleUI.Label(new Rect(x, y, width, size + 6), slot.content, slot.fitted);
    }

    static Texture2D SightGlyph()
    {
        if (zeroIcon)
        {
            return zeroIcon;
        }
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
            pixels[i].a = Math.Clamp(.5f - d, 0f, 1f);
        }
        zeroIcon = new Texture2D(n, n, TextureFormat.RGBA32, true);
        zeroIcon.filterMode = FilterMode.Trilinear;
        zeroIcon.SetPixels(pixels);
        zeroIcon.Apply(true, true);
        return zeroIcon;
    }

    static void DrawWeaponStatusLine(float right, float y)
    {
        if (!Plugin.gunZero.Value || zeroMeters <= 0)
        {
            if (Plugin.gunMode.Value)
                using (new PieceScope(3)) DrawFireMode(right, y);
            return;
        }
        float split = right - 80;
        if (Plugin.gunMode.Value)
        {
            using var modePiece=new PieceScope(3);
            DrawFireMode(split, y);
            DrawRectangle(split, y + 3, 1, 16, White, .78f);
        }
        using var zeroPiece=new PieceScope(4);
        var glyph = SightGlyph();
        BattleUI.color = new Color(0, 0, 0, .85f);
        BattleUI.DrawTexture(new Rect(split + 9, y + 3, 18, 18), glyph);
        BattleUI.color = Ink(Shade.Zero, Color.white);
        BattleUI.DrawTexture(new Rect(split + 8, y + 2, 18, 18), glyph);
        float t = zeroDir == 0 ? 1 : HudRules.ZeroSlide(Time.unscaledTime - zeroAt);
        BattleUI.BeginGroup(new Rect(split + 29, y, 53, 22));
        try
        {
            if (t < 1)
            {
                DrawReadout(
                    0,
                    -zeroDir * 22 * t,
                    53,
                    oldZeroText,
                    15,
                    Tint(Shade.Zero, White),
                    1 - t,
                    false
                );
            }
            DrawReadout(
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
            BattleUI.EndGroup();
        }
    }

    static void WeaponText(float x, float y, float width, string str, int size, int color = White)
    {
        DrawLabel(x + 1, y + 1, width, str, size, 0x04090c);
        DrawLabel(x, y, width, str, size, color);
    }
}
