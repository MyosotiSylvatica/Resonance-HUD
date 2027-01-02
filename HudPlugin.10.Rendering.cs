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
        style.fontStyle = Plugin.FaceStyle(textGroup, Plugin.Retro && textGroup <= 4);
        if (style.font != Typeface(textGroup))
        {
            style.font = Typeface(textGroup);
        }
        if (
            !DialText(new Rect(x, y, width, size + 8), text, size, TextAnchor.MiddleLeft, textGroup)
        )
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
    static bool grenadeWarning;

    static void ReadGrenades(Player p)
    {
        if (!Plugin.GrenadesEnabled)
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
            return;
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
        priorGrenade = key == null || old?.key == key ? old : null;
        if (old != null && key == old.key)
        {
            priorGrenade = new GrenadeView { key = old.key, amount = old.amount };
            old.item = first;
            old.amount = amount;
            grenadeStart = Time.unscaledTime;
            return;
        }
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
        float age = Time.unscaledTime - grenadeStart;
        float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / .18f));
        if (age >= .28f)
            priorGrenade = a = null;
        var view = b ?? a;
        if (view == null)
            return;
        float alpha = b != null ? 1 : Mathf.Clamp01((.28f - age) / .10f);
        view.icon.Draw(view.item, new Rect(0, 0, 28, 32), alpha, false, Shade.Grenade);
        DrawReadout(32, 5, 56, view.label, 16, grenadeInk, alpha);
        DrawReadout(91, 5.5f, 14, "×", 15, Tint(Shade.Grenade, 0x90ffed), alpha);
        int count = b?.amount ?? 0;
        bool down = a != null && count < a.amount;
        int numberInk = down && age < .20f ? 0xff5545 : grenadeInk;
        BattleUI.BeginGroup(new Rect(107, 2.5f, 32, 28));
        try
        {
            float pitch = down ? 28 : -28;
            bool roll = a != null && t < 1 && a.amount != count;
            if (roll)
                DrawReadout(0, pitch * t, 32, HudRules.CountText(a.amount), 21, numberInk, alpha);
            DrawReadout(
                0,
                roll ? pitch * (t - 1) : 0,
                32,
                HudRules.CountText(count),
                21,
                numberInk,
                alpha
            );
        }
        finally
        {
            BattleUI.EndGroup();
        }
    }

    enum Special { None, Melee, Flare, Pistol, Launcher }
    static Special special;
    static string specialKey,loadedSignal;
    static (int,string) SignalLabel(string key) => key switch {
        "6217726288ed9f0845317459" or "62389aaba63f32501b1b444f" => (0x5ee99e,Localize("GREEN","绿色","ЗЕЛЁНЫЙ")),
        "62178be9d0050232da3485d9" or "62389bc9423ed1685422dc57" => (0xffffff,Localize("WHITE","白色","БЕЛЫЙ")),
        "624c0b3340357b5f566e8766" or "66d9f1abb16d9aacf5068468" or "62389be94d5d474bf712e709" => (0xffdc45,Localize("YELLOW","黄色","ЖЁЛТЫЙ")),
        "66d98233302686954b0c6f81" => (0x51acff,Localize("BLUE","蓝色","СИНИЙ")),
        "675ea3d6312c0a5c4e04e317" => (-1,Localize("NEW YEAR","新年","НОВЫЙ ГОД")),
        "62178c4d4ecf221597654e3d" or "62389ba9a63f32501b1b4451" => (0xff5343,Localize("RED","红色","КРАСНЫЙ")),
        "635267f063651329f75a4ee8" => (0xb5ff24,Localize("ACID GREEN","荧光绿","САЛАТОВЫЙ")),
        _ => (-1,"")
    };
    static void SpecialPanel(string title,int count)
    {
        bool knife=special==Special.Melee,pistol=special==Special.Pistol,flare=special==Special.Flare;
        float left=knife?148:flare?70:0;
        var (rgb,label)=SignalLabel(pistol?loadedSignal:specialKey);
        string once=Localize("SINGLE USE","一次性","ОДНОРАЗОВЫЙ");
        if(gunArt.Value)using(new PieceScope(0)){
            float w=flare?158:190;
            if(gunView?.Draw(gunItem,new Rect(left,2,w,68),1,false,Shade.Gun)==true)
                Halo(left+w/2,36,w*.8f,43,Tint(Shade.Gun,White),.27f);
        }
        if(gunTitle.Value)using(new PieceScope(1))
            DrawReadout(left,81,knife?196:flare?145:185,flare && label!=""?"RSP-30":title,
                knife?17:22,Tint(Shade.Gun,White),1,true,knife?TextAnchor.MiddleRight:TextAnchor.MiddleLeft,true,true);
        if(gunRule.Value && (gunArt.Value || gunTitle.Value || !knife && (gunAmmo.Value || gunCount.Value || pistol && gunReserve.Value)))
            using(new PieceScope(7)){
                int color=pieceInk>=0?pieceInk:White;
                DrawRectangle(left,76,344-left,1,color,.74f);
                DrawRectangle(252,75,92,2,pieceInk>=0?pieceInk:Tint(Shade.Gun,White));
            }
        if(knife)return;
        if(gunCount.Value)using(new PieceScope(5)){
            if(pistol){
                DrawReadout(198,21,92,count>0?"1":"0",42,AmmoTint(count>0?1:0,Shade.Rounds),1,true,TextAnchor.MiddleRight);
                DrawReadout(294,40,50,"/ 1",22,Tint(Shade.Rounds,White),1,true,TextAnchor.MiddleRight);
            }
            else DrawReadout(flare?232:198,34,flare?112:146,flare?once:
                count>0?Localize("READY","待发","ГОТОВ"):Localize("EMPTY","空","ПУСТО"),
                flare?17:23,Tint(Shade.Rounds,White),1,true,TextAnchor.MiddleRight,true,true);
        }
        if(gunAmmo.Value)using(new PieceScope(2)){
            int ink=Tint(Shade.Ammo,White);
            if(pistol){
                DrawReadout(0,108,64,"26×75",16,ink);
                if(rgb>=0)DrawRectangle(68,114,10,10,rgb);
                DrawReadout(84,108,122,label.Length>0?label:ammo,15,ink,1,true,TextAnchor.MiddleLeft,true,true);
            }else{
                if(flare && rgb>=0)DrawRectangle(222,89,12,12,rgb);
                DrawReadout(238,81,106,flare?label:once,17,ink,1,true,TextAnchor.MiddleRight,true,true);
            }
        }
        if(pistol && gunReserve.Value)using(new PieceScope(6)){
            int total=0;
            if(OneStock)total=stockCount;
            else foreach(var stack in shells)total+=stack.n;
            for(int j=0;j<Math.Min(3,total);j++){
                DrawRectangle(242+j*13,90,9,21,Tint(Shade.Mag,White));
                DrawRectangle(241+j*13,112,11,3,Tint(Shade.Mag,White));
            }
            DrawReadout(282,90,62,"× "+HudRules.CountText(total),19,Tint(Shade.Mag,White),1,true,TextAnchor.MiddleRight);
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
        if(!demo && !inGL && special!=Special.None){SpecialPanel(gun,rounds);return;}
        const float u = 0,
            right = HudRules.PanelWidth,
            baseY = 76;
        using (new PieceScope(0))
        if (Plugin.gunArt.Value && ShowGun(u, baseY - 6))
            Halo(u + 95, baseY - 40, 155, 43, Tint(Shade.Gun, White), .27f);
        using (new PieceScope(1))
        if (Plugin.gunTitle.Value)
            DrawReadout(u, baseY + 5, 156, gun, 23, Tint(Shade.Gun, White));
        using (new PieceScope(2))
        if (Plugin.gunAmmo.Value)
        {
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
        }
        bool zeroVisible = Plugin.gunZero.Value && (demo || zeroMeters > 0);
        pieces[3].box = new Rect(zeroVisible ? 184 : 264,1,80,22);
        if (demo)
        {
            bool zero = zeroVisible;
            using (new PieceScope(3))
            if (Plugin.gunMode.Value)
            {
                DrawReadout(right - (zero ? 157 : 77), baseY - 75, 69, "AUTO", 16,
                    Tint(Shade.Fire, 0x90ffed), 1, true, TextAnchor.MiddleRight);
                if (zero)
                    DrawRectangle(right - 80, baseY - 72, 1, 16, White, .78f);
            }
            using (new PieceScope(4))
            if (zero){
                BattleUI.color=Ink(Shade.Zero,Color.white);
                BattleUI.DrawTexture(new Rect(right-72,3,18,18),SightGlyph());
                DrawReadout(right - 51, baseY - 75, 53, "50 m", 15, Tint(Shade.Zero, White), 1, false);
            }
        }
        else
            DrawWeaponStatusLine(right, baseY - 75);
        using (new PieceScope(7))
        if (Plugin.gunRule.Value)
        {
            bool left = Plugin.gunArt.Value || Plugin.gunTitle.Value || Plugin.gunAmmo.Value;
            bool tail = Plugin.gunCount.Value || Plugin.gunReserve.Value ||
                Plugin.gunMode.Value || Plugin.gunZero.Value;
            if (left || tail)
                DrawRectangle(left ? u : right - 146, baseY,
                    left ? (tail ? HudRules.PanelWidth : 186) : 146, 1, pieceInk>=0?pieceInk:White, .74f);
        }
        using (new PieceScope(5))
        {
        slotIndex = 12;
        if (!demo && !inGL && feed == Feed.Signal)
        {
            if (Plugin.gunCount.Value)
                DrawReadout(192, 26, 149, "SINGLE USE", 21, Tint(Shade.Rounds,White), 1, true, TextAnchor.MiddleRight);
            return;
        }
        if (Plugin.gunCount.Value)
            DrawAmmoCounter(right, baseY, rounds, capacity, demo);
        }
        if (!Plugin.gunReserve.Value)
            return;
        using var reserves=new PieceScope(6);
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
            x = ((demo || tryingLayout) ? Plugin.marginLeft : Plugin.left.Value),
            y = H - ((demo || tryingLayout) ? Plugin.marginBottom : Plugin.bottom.Value);
        var style = Plugin.vitalStyle.Value;
        float step = style == VitalStyle.Compact ? 46 : 58;
        if (CustomStance || HudHost.Registered || Plugin.statusRow.Value)
            UpdateAnchor(H, k, demo);
        canvasW=W;canvasH=H;
        float inset = Plugin.EdgeInset(W, H);
        float l = x + inset + (Plugin.RetroStrip ? 145 : 165),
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
        float Factor(int i) => ((demo || tryingLayout) ? Plugin.draftSize[i] : Plugin.places[i].Size.Value) * .01f;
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
                ((demo || tryingLayout) ? Plugin.marginBottom : Plugin.bottom.Value),
                ((demo || tryingLayout) ? Plugin.adjustY : Plugin.vitalY.Value)
            );
            l = Mathf.Clamp(l + ((demo || tryingLayout) ? Plugin.adjustX : Plugin.vitalX.Value), 0, W - BarWidth);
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
                ((demo || tryingLayout) ? Plugin.marginBottom : Plugin.bottom.Value),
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
            l = Mathf.Clamp(l + ((demo || tryingLayout) ? Plugin.adjustX : Plugin.vitalX.Value), 0, W - width);
            float extent = Space(0, step) + Space(1, step) + Space(2, step) + Space(4, 42);
            baseline = y - 12;
            t = Mathf.Clamp(
                baseline - extent + ((demo || tryingLayout) ? Plugin.adjustY : Plugin.vitalY.Value),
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
        if (Plugin.RetroStrip)
        {
            // Share the native stance clearance and the single user offset calculated above.
            float cursorX = l;
            float baseY =
                H
                - ((demo || tryingLayout) ? Plugin.marginBottom : Plugin.bottom.Value)
                - 10
                + ((demo || tryingLayout) ? Plugin.adjustY : Plugin.vitalY.Value);
            for (int j = 0; j <= 4; j++)
            {
                if (j == 3)
                    continue;
                float span = j == 4 ? 140 : 104;
                defaults[j] = new Rect(
                    cursorX,
                    Mathf.Clamp(baseY - 50 * Factor(j), 0, H - 50 * Factor(j)),
                    span,
                    50
                );
                cursorX += Space(j, span);
            }
        }
        else if (Plugin.Retro)
        {
            for (int j = 0; j <= 4; j++)
            {
                if (j == 3)
                    continue;
                var row = defaults[j];
                defaults[j] = new Rect(row.x, row.y, 152, 50);
            }
        }
        // The last visible magazine digits end at 140. Keep the extra editor padding below them.
        defaults[3] = new Rect(
            W - Plugin.EdgeInset(W,H,true) - 41 - HudRules.PanelWidth * Factor(3),
            baseline - 140 * Factor(3),
            HudRules.PanelWidth + 3,
            148
        );
        for (int i = 0; i < 6; i++)
        {
            if (i == 5)
            {
                var dock = placed[3];
                bool manual = demo || tryingLayout
                    ? Plugin.draftX[i] >= 0 || Plugin.draftY[i] >= 0
                    : Plugin.places[i].X.Value >= 0 || Plugin.places[i].Y.Value >= 0;
                bool hasGrenade =
                    demo ? Plugin.AllInPreview || Plugin.GrenadesEnabled
                    : Plugin.GrenadesEnabled
                        && (
                            currentGrenade != null
                            || priorGrenade != null && Time.unscaledTime - grenadeStart < .28f
                        );

                bool freeZoom = demo || tryingLayout
                    ? draftX[8] >= 0 || draftY[8] >= 0
                    : places[8].X.Value >= 0 || places[8].Y.Value >= 0;
                bool dockZoom = !freeZoom && (demo && AllInPreview || weapon.Value && gunZoom.Value);
                var row = HudRules.OpticDock(
                    dock.x,
                    dock.y,
                    H,
                    Factor(3),
                    Factor(i),
                    ((demo || tryingLayout) ? Plugin.dockLeft : Plugin.grenadeLeft.Value),
                    manual,
                    hasGrenade,
                    dockZoom ? Factor(8) : 0, inset
                );
                defaults[i] = new Rect(row.grenadeX, row.grenadeY, 139, 32);
                opticDivider = row.divider && dockZoom;
                defaults[8] = new Rect(row.opticX, row.opticY - 11 * Factor(8), 76, 22);
            }
            if (!Visible(i) && !demo)
            {
                continue;
            }
            var basis = defaults[i];
            var cfg = Plugin.places[i];
            int size = (demo || tryingLayout) ? Plugin.draftSize[i] : cfg.Size.Value;
            int ax = (demo || tryingLayout) ? Plugin.draftX[i] : cfg.X.Value,
                ay = (demo || tryingLayout) ? Plugin.draftY[i] : cfg.Y.Value;
            float factor = size * .01f,
                w = basis.width * factor,
                h = basis.height * factor;
            float px = Plugin.SafeX(i,W,H,w,ax,basis.x),
                py = HudRules.DecodeAxis(ay, H - h, basis.y);
            placed[i] = new Rect(px, py, w, h);
            if (HudHost.Registered && i <= 4 && i != 3)
            {
                float safe = Mathf.Max(0, py - 10 - (Plugin.RetroStrip ? 10 * factor : 0));
                if (demo)
                    previewAnchor.y = Mathf.Min(previewAnchor.y, safe);
                else
                    liveAnchor.y = Mathf.Min(liveAnchor.y, safe);
            }
            if (
                demo
                && !Plugin.AllInPreview
                && (!Visible(i) || i == 3 && !Plugin.weapon.Value || i == 5 && !Plugin.GrenadesEnabled)
            )
            {
                continue;
            }
            if (
                !BattleUI.Active && Event.current.type != EventType.Repaint
                || !demo
                    && (
                        i == 3 && (!Plugin.weapon.Value || gun == "")
                        || i == 5 && !Plugin.GrenadesEnabled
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
                    else if (demo && special==Special.None && feed == Feed.Magazine && !inGL)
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
                    if (Plugin.Retro)
                        RetroReadout(i, value, rate, statusTone: Tint((Shade)i, tint), preview: demo, maximum: limit);
                    else if (style == VitalStyle.Standard)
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
        if(!demo && (BattleUI.Active || Event.current.type==EventType.Repaint))
            PositionQuickCommand(W,H,k);
        // Resolve only the automatic compass. The same geometry feeds both editor modes.
        if ((demo || tryingLayout) ? draftX[6] < 0 && draftY[6] < 0
            : places[6].X.Value < 0 && places[6].Y.Value < 0)
        {
            var dial = placed[6];
            float unit = dial.width / 600;
            float tail = compassDesign.Value == 4 ? 36*unit : 0;
            for (int j = 0; j <= 4; j++)
            {
                if (!Visible(j) || j == 3 && !(weapon.Value || demo && AllInPreview)) continue;
                var panel = placed[j];
                if (panel.y < H*.5f) continue;
                float extra = Plugin.RetroStrip && j != 3 ? panel.height*.24f : 0;
                dial.y = HudRules.ClearBottomPanel(dial.x+30*unit,dial.y,540*unit,dial.height,
                    panel.x,panel.y-extra,panel.width,panel.height+extra,tail+6);
            }
            placed[6] = dial;
        }
        if (Plugin.Retro && (BattleUI.Active || Event.current.type == EventType.Repaint))
        {
            for (int i = 0; i <= 4; i++)
            {
                if (i == 3 || !Visible(i))
                    continue;
                var r = placed[i];
                float nearest = 28;
                for (int j = 0; j <= 4; j++)
                {
                    if (j == i || j == 3 || !Visible(j))
                        continue;
                    var other = placed[j];
                    float gap = other.x - r.xMax;
                    if (
                        gap >= -3
                        && gap < nearest
                        && Math.Abs(other.center.y - r.center.y)
                            < Math.Min(r.height, other.height) * .24f
                    )
                        nearest = gap;
                }
                if (nearest < 28)
                {
                    Halo(r.xMax + nearest * .5f - 3, r.center.y + 5, 2, 38, Plugin.RetroColor, .17f);
                    DrawRectangle(
                        r.xMax + nearest * .5f - 3,
                        r.center.y - 14,
                        1.2f,
                        38,
                        Plugin.RetroColor,
                        .93f
                    );
                }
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
            if (VitalsEnabled || Plugin.weapon.Value || Plugin.GrenadesEnabled || CustomStance || Plugin.statusRow.Value || HudHost.Registered)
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
