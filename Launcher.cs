// Track occupied chambers and spare rounds independently, including partially loaded cylinders.
using System;
using System.Collections.Generic;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using UnityEngine;
using static ResonanceHUD.Plugin;

namespace ResonanceHUD;

public static partial class HudRules
{
    public static float Profile(int y, bool rifle)
    {
        if (y < 2 || y > 109)
        {
            return 0;
        }
        if (y < 9)
        {
            return 23;
        }
        if (y < 14)
        {
            return 0;
        }
        if (!rifle)
        {
            return y < 29 ? 20
                : y < 36 ? 0
                : 20;
        }
        return y < 64 ? 17
            : y < 75 ? 17 - (y - 64) * .8f
            : y < 90 ? 8
            : (110 - y) * .4f;
    }

    public static bool SingleReserve(string caliber, bool barrel, bool cylinder) =>
        caliber.StartsWith("40", StringComparison.Ordinal) && (barrel || cylinder);

    public static int FiredCells(int before, int live, int spent, bool triggered) =>
        before & ~live & (triggered ? 63 : spent);

    public static int Cells(int n) => (1 << Math.Clamp(n, 0, 20)) - 1;

    public static bool UseCells(bool fixedMag, bool looseAction, bool swap) =>
        !swap && (fixedMag || looseAction);

    // Only charge new high-water marks. Feeding an existing round into the
    // chamber changes its location but does not consume a second spare.
    public struct ReserveProgress
    {
        public bool Active { get; private set; }
        int initial,
            confirmed;

        public void Begin(int loaded)
        {
            if (Active)
                return;
            Active = true;
            initial = loaded;
            confirmed = 0;
        }

        public int Advance(int loaded, int inserts)
        {
            int target = Math.Max(loaded - initial, inserts);
            int delta = Math.Max(0, target - confirmed);
            confirmed += delta;
            return delta;
        }
    }

    public struct LoadProgress
    {
        int baseCount,
            events;
        bool batchReserved;
        public bool Active { get; private set; }

        public void Begin(int count)
        {
            if (Active)
            {
                return;
            }
            Active = true;
            baseCount = count;
            events = 0;
        }

        public void Insert(int count)
        {
            Begin(count);
            events++;
        }

        public int Sample(int previous, int actual, int cap, bool loading)
        {
            if (!loading || cap < 1)
            {
                this = default;
                return actual;
            }
            Begin(previous);
            if (actual < baseCount)
            {
                baseCount = actual;
                batchReserved = false;
                events = 0;
            }
            int confirmed = Math.Min(cap, baseCount + events);
            // A single observed slot change can precede its animation callback.
            // Do not reveal a batch reservation before the individual insert events.
            if (actual > confirmed && (actual > previous + 1 || batchReserved))
            {
                batchReserved = true;
                return Math.Max(previous, confirmed);
            }
            return Math.Max(actual, confirmed);
        }
    }

    public readonly struct AmmoGrid
    {
        public readonly int columns;
        public readonly float step,
            first,
            divider,
            chamber,
            height;
        public bool Two => height < 20;

        public AmmoGrid(int n)
        {
            columns = n > 9 ? (n + 1) / 2 : n;
            height = n > 9 ? 16.8f : 25;
            step = Math.Min(22f, 144f / Math.Max(1, columns - 1));
            first = 338 - (columns - 1) * step;
            divider = first - height * 3 / 14 - 8.5f;
            chamber = divider - 8.5f - 25f * 3 / 14;
        }

        public float Center(int i, int n) =>
            first + step * (i < columns ? i : i - columns + (2 * columns - n) * .5f);

        public float Top(int i) => Two ? (i < columns ? 80 : 100) : 84;
    }

    public static float CartridgeWidth(float width, float height) =>
        Math.Min(width, height * 48f / 112f);

    public static int StepN(int old, int current, int n) => (current - old + n + n / 2) % n - n / 2;

    public static bool ShotShell(string c) => c is "12 GA" or "20 GA" or "23×75";

    public static bool ScanPocket(string slot) => MagazineSource(slot);

    public static bool IsHull(string c) => c is "12 GA" or "20 GA" or "23×75" or "26×75";

    public static int Step6(int old, int current) => StepN(old, current, 6);

    public static int VisibleCells(int capacity) => capacity > 20 ? 0 : Math.Max(0, capacity);

    public static int Loaded6(int mask)
    {
        int n = 0;
        for (int i = 0; i < 6; i++)
        {
            n += (mask >> i) & 1;
        }
        return n;
    }

    public static string PairAmmo(string left, string right)
    {
        if (left == null)
            return right ?? "EMPTY";
        return right == null || right == left ? left : left + " / " + right;
    }

    public static float PairCenter(int index) => 185 + index * 22;

    public static float PairNameWidth(float measured, float total, float count) =>
        Math.Min(measured, 100 - total - count);

    public static int TubeState(int live, int used, int index) =>
        ((live >> index) & 1) != 0 ? 1
        : ((used >> index) & 1) != 0 ? 2
        : 0;
}

static partial class Hud
{
    enum Feed
    {
        Magazine,
        Fixed,
        Hybrid,
        Barrel,
        Cylinder,
        Disposable,
        Signal,
    }

    static Feed feed;
    static bool classified;
    static bool looseAction,
        magSwap;
    static float actionGrace;
    static bool CellRow =>
        HudRules.UseCells(
            feed == Feed.Fixed,
            looseAction && feed is Feed.Hybrid or Feed.Magazine,
            magSwap
        );
    static bool SeparateChamber => CellRow && capacity > 0 && capacity <= 20 && hasChamber;
    static bool hasChamber;
    static HudRules.LoadProgress inserts;
    static readonly float[] fillStarted = new float[20];

    static void MarkFill(int added)
    {
        for (int j = 0; added != 0 && j < 20; j++, added >>= 1)
        {
            if ((added & 1) != 0)
            {
                fillStarted[j] = Time.unscaledTime;
            }
        }
    }

    static float Lift(int i) =>
        HudRules.EaseTurn(Mathf.Clamp01((Time.unscaledTime - fillStarted[i]) / .16f));

    static string stockTotal;
    static bool GrenadeStock =>
        HudRules.SingleReserve(caliber, feed == Feed.Barrel && tubes == 1, feed == Feed.Cylinder);
    static float pressedAt = -10,
        flashAt = -10;
    static int flashed;

    static void Flash(int bits)
    {
        if (bits == 0)
        {
            return;
        }
        flashed = bits;
        flashAt = now;
        pressedAt = -10;
    }

    static bool LowerCylinder => feed == Feed.Cylinder && !GrenadeStock;
    static bool OneStock =>
        LowerCylinder
        || GrenadeStock
        || feed is Feed.Fixed or Feed.Hybrid
        || looseAction
        || HudRules.ShotShell(caliber);
    static readonly List<Ammo> samples = new();
    static IntPtr feedMag;

    static Feed DetectFeed(Weapon w, Magazine m)
    {
        if (activeGun == w.Pointer && feedMag == (m?.Pointer ?? IntPtr.Zero) && classified)
        {
            return feed;
        }
        try
        {
            if (m?.TryCast<CylinderMagazine>() != null)
            {
                return Feed.Cylinder;
            }
            if (w.Template.ReloadMode == Weapon.EReloadMode.OnlyBarrel)
            {
                if (w.TryCast<RocketLauncher>() != null)
                {
                    return Feed.Disposable;
                }
                return w.Chambers?.Length > 0 ? Feed.Barrel : Feed.Signal;
            }
            if (m == null)
            {
                return Feed.Magazine;
            }
            if (m.ReloadMagType == Weapon.EReloadMode.InternalMagazine)
            {
                return Feed.Fixed;
            }
            if (
                w.Template.ReloadMode == Weapon.EReloadMode.InternalMagazine
                || w.SupportsInternalReload
                || w.ReloadMode == Weapon.EReloadMode.ExternalMagazineWithInternalReloadSupport
            )
            {
                return Feed.Hybrid;
            }
        }
        catch (Exception e)
        {
            WarnMotion(e);
        }
        return Feed.Magazine;
    }

    static int tubes,
        liveBits,
        usedBits,
        camora = -1;
    static float startTurn,
        targetTurn,
        turnedAt,
        nextShells;
    static IntPtr drum;
    static readonly List<(string key, string label, int n)> shells = new();
    static readonly Dictionary<string, Ammo> shellIds = new();
    static readonly Texture2D[] discs = new Texture2D[4];
    static string moreShells;

    // Keep only the visible inventory samples. NativePicture shares the async atlas mask cache.
    sealed class AmmoPicture
    {
        Ammo source;
        NativePicture picture;

        public void Set(Ammo a)
        {
            if (source?.Pointer == a?.Pointer)
            {
                return;
            }
            source = a;
            picture = a == null ? null : new NativePicture();
        }

        public bool Paint(Rect slot, Shade shade, float opacity = 1) =>
            picture != null && picture.Draw(source, slot, opacity, part: shade, cartridge: true);
    }

    static readonly AmmoPicture loadedPicture = new();
    static readonly AmmoPicture[] loosePictures = { new(), new() };

    static void ForgetLauncher()
    {
        reserveProgress = default;
        reserveEvents = stockCount = 0;
        flashed = 0;
        pressedAt = flashAt = -10;
        inserts = default;
        looseAction = magSwap = false;
        hasChamber = false;
        samples.Clear();
        stockTotal = null;
        Array.Fill(fillStarted, -10f);
        loadedPicture.Set(null);
        foreach (var pic in loosePictures)
        {
            pic.Set(null);
        }
        classified = false;
        feed = Feed.Magazine;
        feedMag = IntPtr.Zero;
        tubes = liveBits = usedBits = 0;
        camora = -1;
        drum = IntPtr.Zero;
        nextShells = 0;
        shells.Clear();
        shellIds.Clear();
        moreShells = null;
    }

    static float Turn() =>
        Mathf.Lerp(startTurn, targetTurn, HudRules.EaseTurn((Time.unscaledTime - turnedAt) / .17f));

    static HudRules.ReserveProgress reserveProgress;
    static int reserveEvents,
        stockCount;

    // Only modify the display snapshot. The next inventory scan replaces it.
    static void ConsumeStock(int amount, string key)
    {
        if (amount <= 0 || shells.Count == 0)
            return;
        if (OneStock)
        {
            stockCount = Math.Max(0, stockCount - amount);
            stockTotal = "+" + HudRules.CountText(stockCount);
        }
        for (int j = 0; j < shells.Count; j++)
        {
            var row = shells[j];
            if (key != null && row.key != key)
                continue;
            shells[j] = (row.key, row.label, Math.Max(0, row.n - amount));
            break;
        }
    }

    static void TrackStock(bool loading, int initial)
    {
        if (loading && shells.Count != 0)
        {
            reserveProgress.Begin(initial);
        }
        else if (!loading)
        {
            if (reserveProgress.Active)
                nextShells = 0;
            reserveProgress = default;
            reserveEvents = 0;
        }
    }

    static void ScanShells(Player p, Weapon item)
    {
        nextShells = now + .4f;
        shells.Clear();
        shellIds.Clear();
        moreShells = null;
        try
        {
            samples.Clear();
            stockTotal = null;
            var choices =
                feed == Feed.Magazine && !looseAction
                    ? null
                    : AmmoSelector.FindAmmoForWeapon(p.InventoryController, item);
            void Include(Ammo a)
            {
                if (a == null || !shellIds.Remove(a.Id.ToString(), out a))
                {
                    return;
                }
                string key = a.StringTemplateId;
                int i = 0;
                while (i < shells.Count && shells[i].key != key)
                {
                    i++;
                }
                int n = a.StackObjectsCount;
                if (n <= 0)
                {
                    return;
                }
                if (i == shells.Count)
                {
                    samples.Add(a);
                    shells.Add((key, i < 2 ? DisplayName(a, "—") : "", n));
                }
                else
                {
                    shells[i] = (key, shells[i].label, shells[i].n + n);
                }
            }
            if (p.Inventory?.Equipment is { } gear)
            {
                var stockMag = item.GetCurrentMagazine();
                var box = stockMag?.Cartridges;
                var drumCells = stockMag?.TryCast<CylinderMagazine>()?.Camoras;
                var chambers = item.Chambers;
                foreach (var root in gear.Slots)
                {
                    if (!HudRules.ScanPocket(root.ID))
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
                        foreach (var obj in grid.Items)
                        {
                            var a = obj?.TryCast<Ammo>();
                            if (
                                a != null
                                && !a.IsUsed
                                && a.StackObjectsCount > 0
                                && (
                                    (
                                        drumCells?.Length > 0
                                            ? drumCells[0].CheckCompatibility(a)
                                            : box?.CheckCompatibility(a) == true
                                    ) || (chambers?.Length > 0 && chambers[0].CheckCompatibility(a))
                                )
                            )
                            {
                                shellIds.TryAdd(a.Id.ToString(), a);
                            }
                        }
                    }
                }
            }
            // Honor reload priority only for stacks directly accessible in the rig or pockets.
            if (choices != null)
            {
                foreach (var option in choices)
                {
                    Include(option?.TryCast<Ammo>());
                }
            }
            bool fallback = shells.Count == 0;
            // Dictionary.Remove is supported during enumeration on .NET 6+.
            foreach (var a in shellIds.Values)
            {
                Include(a);
            }
            if (OneStock && shells.Count > 0)
            {
                int best = 0,
                    total = 0;
                for (int j = 0; j < shells.Count; j++)
                {
                    total += shells[j].n;
                    if (fallback && shells[j].n > shells[best].n)
                    {
                        best = j;
                    }
                }
                var b = shells[best];
                if (best != 0)
                {
                    shells[best] = shells[0];
                    shells[0] = (b.key, DisplayName(samples[best], "—"), b.n);
                }
                loosePictures[0].Set(samples[best]);
                stockCount = total;
                stockTotal = "+" + HudRules.CountText(total);
                return;
            }
            for (int j = 0; j < 2; j++)
            {
                loosePictures[j].Set(j < samples.Count ? samples[j] : null);
            }
            if (shells.Count > 2)
            {
                moreShells = "+" + HudRules.CountText(shells.Count - 2);
            }
        }
        catch (Exception e)
        {
            shells.Clear();
            WarnMotion(e);
        }
        finally
        {
            shellIds.Clear();
        }
    }

    static void ReadLauncher(
        Player p,
        Weapon item,
        Magazine mag,
        int fallbackCount,
        bool loading,
        int count
    )
    {
        int live = 0,
            spent = 0,
            index = 0;
        Ammo current = null;
        Ammo rightRound = null;
        bool pair = feed == Feed.Barrel && count == 2 && HudRules.ShotShell(caliber);
        var cylinder = mag?.TryCast<CylinderMagazine>();
        var ptr = mag?.Pointer ?? item.Pointer;
        bool sameDrum = drum == ptr && camora >= 0 && tubes == count;
        if (count < 1 || count > 6)
        {
            ForgetLauncher();
            SampleAmmoCount(fallbackCount, false);
            emptyAmmo = rounds == 0;
            return;
        }
        if (cylinder != null)
        {
            index = cylinder.CurrentCamoraIndex;
            if ((uint)index >= count)
            {
                ForgetLauncher();
                SampleAmmoCount(fallbackCount, false);
                emptyAmmo = rounds == 0;
                return;
            }
        }
        TrackStock(sameDrum && loading && feed != Feed.Disposable, rounds);
        var cases = item.ShellsInChambers;
        var slots = cylinder?.Camoras ?? item.Chambers;
        for (int i = 0; i < count; i++)
        {
            var shell = slots[i]?.ContainedItem?.TryCast<Ammo>();
            if (shell == null && cylinder != null)
            {
                shell = cylinder.GetAmmoByCamoraIndex(i);
            }
            bool used = shell?.IsUsed ?? (cases != null && i < cases.Length && cases[i] != null);
            if (used)
            {
                spent |= 1 << i;
            }
            else if (shell != null)
            {
                live |= 1 << i;
                if (reserveProgress.Active && (liveBits & (1 << i)) == 0)
                    ConsumeStock(1, shell.StringTemplateId);
                if (i == index)
                {
                    current = shell;
                }
                else if (pair && i == 1)
                {
                    rightRound = shell;
                }
            }
        }
        if (count == 1 && feed == Feed.Barrel)
        {
            loadedPicture.Set(current);
        }
        if (drum == ptr && camora >= 0)
        {
            MarkFill(live & ~liveBits);
            flashed &= ~live;
            Flash(HudRules.FiredCells(liveBits, live, spent, now - pressedAt < .5f));
        }
        if (liveBits != live)
        {
            nextShells = 0;
        }
        if (drum != ptr || camora < 0)
        {
            startTurn = targetTurn = index;
            nextShells = 0;
            drum = ptr;
        }
        else if (index != camora)
        {
            startTurn = Turn();
            targetTurn += HudRules.StepN(camora, index, count);
            turnedAt = now;
        }
        camora = index;
        tubes = count;
        liveBits = live;
        usedBits = spent;
        capacity = count;
        SampleAmmoCount(HudRules.Loaded6(live), sameDrum);
        liveMagazine = null;
        chamberBonus = false;
        emptyAmmo = rounds == 0 || GrenadeStock && current == null;
        ammo = pair
            ? HudRules.PairAmmo(
                current == null ? null : DisplayName(current, "—"),
                rightRound == null ? null : DisplayName(rightRound, "—")
            )
            : DisplayName(current, emptyAmmo ? "EMPTY" : "—");
        if (feed != Feed.Disposable && !reserveProgress.Active && now >= nextShells)
        {
            ScanShells(p, item);
        }
    }

    static Texture2D Disc(int state)
    {
        if (discs[state])
        {
            return discs[state];
        }
        const int size = 64;
        var data = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x - 31.5f,
                    v = y - 31.5f,
                    d = Mathf.Sqrt(u * u + v * v);
                bool ink =
                    state == 3 ? d > 26 && d < 30
                    : state == 1 ? d < 30 && (d > 11 || d < 5)
                    : d < 30 && (d > 24 || state == 2 && Math.Abs(u - v) < 3 && d < 19);
                data[y * size + x] = new Color32(255, 255, 255, ink ? (byte)255 : (byte)0);
            }
        }
        return discs[state] = UploadIcon(size, size, data);
    }

    static readonly string[] countLabels = new string[256];

    static string ShellCount(int n) =>
        (uint)n < 256
            ? (countLabels[n] ??= "×" + HudRules.CountText(n))
            : "×" + HudRules.CountText(n);

    static readonly Texture2D[] cartridges = new Texture2D[4];

    static Texture2D Cartridge(bool rifle, bool hollow)
    {
        int k = (rifle ? 2 : 0) + (hollow ? 1 : 0);
        if (cartridges[k])
        {
            return cartridges[k];
        }
        const int w = 48,
            h = 112;
        var data = new Color32[w * h];
        static float Radius(int y, bool pointed) => HudRules.Profile(y, pointed);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float d = Math.Abs(x - 23.5f),
                    r = Radius(y, rifle);
                bool solid =
                    d < r
                    && (
                        !hollow
                        || d + 4 >= r
                        || d >= Radius(y - 4, rifle)
                        || d >= Radius(y + 4, rifle)
                    );
                data[y * w + x] = new Color32(255, 255, 255, solid ? (byte)255 : (byte)0);
            }
        }
        return cartridges[k] = UploadIcon(w, h, data);
    }

    static int BarrelTint(int i) =>
        HudRules.TubeState(liveBits, usedBits, i) switch
        {
            1 => Tint(Shade.Ammo, 0xb5fff3),
            2 => Tint(Shade.Empty, 0xff6552),
            _ => 0xa5afb5,
        };

    static string lastReserveName,
        lastReserveCount,
        lastReserveTotal;
    static float reserveNameWidth,
        reserveCountWidth,
        reserveTotalWidth;
    static GUIContent reserveMeasure;

    static float MeasureStock(string value, int size)
    {
        reserveMeasure ??= new GUIContent();
        reserveMeasure.text = value;
        return Mathf.Ceil(
                ReadoutStyle(size, true, TextAnchor.MiddleRight).CalcSize(reserveMeasure).x
            ) + 1;
    }

    static void DrawLauncher()
    {
        var saved = BattleUI.color;
        try
        {
            bool grenade = caliber.StartsWith("40", StringComparison.Ordinal);
            bool pointed = !HudRules.IsHull(caliber);
            Texture2D Shape(bool hollow)
            {
                if (!grenade)
                {
                    return Cartridge(pointed, hollow);
                }
                ShellMask();
                return hollow ? shellOutline : shellMask;
            }
            bool nativeRound = feed == Feed.Barrel && !grenade;
            void DrawRound(Rect slot, bool hollow)
            {
                if (!grenade)
                {
                    float w = HudRules.CartridgeWidth(slot.width, slot.height),
                        h = w * 112f / 48f;
                    slot = new Rect(slot.center.x - w * .5f, slot.center.y - h * .5f, w, h);
                }
                BattleUI.DrawTexture(slot, Shape(hollow));
            }
            if (feed == Feed.Disposable)
            {
                return;
            }
            void Rising(Rect slot, bool hollow, int i)
            {
                float f = hollow ? 1 : Lift(i);
                if (f < 1)
                {
                    slot.y += (slot.height < 20 ? 2 : 5) * (1 - f);
                    var c = BattleUI.color;
                    c.a *= .35f + .65f * f;
                    BattleUI.color = c;
                }
                DrawRound(slot, hollow);
            }
            float wave = Mathf.Clamp01((Time.unscaledTime - flashAt) / .24f);
            float fade = 1 - wave;
            var hot = Ink(Shade.Empty, new Color(1, .33f, .26f));
            void Pulse(Rect slot)
            {
                BattleUI.color = new Color(
                    hot.r,
                    hot.g,
                    hot.b,
                    fade * (.81f + .19f * Mathf.Cos(12 * wave))
                );
                if (!CellRow || !chamberBonus)
                {
                    DrawRound(slot, false);
                }
                float x = slot.center.x,
                    y = slot.center.y;
                if (grenade)
                {
                    BattleUI.color = new Color(1, 1, 1, fade);
                    float k = 1 + .68f * wave;
                    DrawRound(
                        new Rect(
                            x - slot.width * k / 2,
                            y - slot.height * k / 2,
                            slot.width * k,
                            slot.height * k
                        ),
                        true
                    );
                }
                else
                {
                    float dx = slot.width * .55f + 10 * wave;
                    DrawRectangle(x - dx, y - 6, 1, 12, 0xff6252, fade);
                    DrawRectangle(x + dx, y - 6, 1, 12, 0xff6252, fade);
                }
            }
            bool pair = feed == Feed.Barrel && tubes == 2 && HudRules.ShotShell(caliber);
            bool line = CellRow;
            if (line)
            {
                int n = HudRules.VisibleCells(capacity);
                if (n == 0 && capacity > 0)
                {
                    DrawRectangle(164, 94, 180, 6, White, .22f);
                    DrawRectangle(
                        164,
                        94,
                        180 * HudRules.Ratio(rounds, capacity),
                        6,
                        Tint(Shade.Mag, White),
                        1
                    );
                }
                var grid = new HudRules.AmmoGrid(n);
                if (SeparateChamber)
                {
                    DrawRectangle(
                        grid.divider - .5f,
                        grid.Two ? 81 : 85,
                        1,
                        grid.Two ? 35 : 23,
                        White,
                        .5f
                    );
                    BattleUI.color = chamberBonus
                        ? Ink(Shade.Fire, new Color(.55f, 1, .92f))
                        : new Color(.58f, .64f, .69f);
                    var slot = new Rect(grid.chamber - 5.5f, grid.Two ? 85.9f : 84, 11, 25);
                    DrawRound(slot, !chamberBonus);
                    if (flashed != 0 && wave < 1)
                    {
                        Pulse(slot);
                    }
                }
                for (int i = 0; i < n; i++)
                {
                    BattleUI.color =
                        i < rounds
                            ? Ink(Shade.Mag, Color.white)
                            : new Color(.58f, .64f, .69f, .86f);
                    Rising(
                        new Rect(grid.Center(i, n) - 5.5f, grid.Top(i), 11, grid.height),
                        i >= rounds,
                        i
                    );
                }
            }
            else if (feed == Feed.Hybrid || feed == Feed.Magazine && reserves.Count > 0)
            {
                DrawReservePanel(OneStock && shells.Count > 0);
            }
            else if (feed == Feed.Barrel)
            {
                for (int i = 0; i < tubes; i++)
                {
                    int state = HudRules.TubeState(liveBits, usedBits, i);
                    BattleUI.color =
                        state == 1 ? Ink(Shade.Rounds, Color.white)
                        : state == 2 ? Ink(Shade.Empty, new Color(1, .38f, .32f))
                        : new Color(.57f, .64f, .68f);
                    if (
                        nativeRound
                        && tubes == 1
                        && state == 1
                        && loadedPicture.Paint(new Rect(190, 23, 35, 41), Shade.Rounds)
                    )
                    {
                        continue;
                    }
                    var cell = pair
                        ? new Rect(HudRules.PairCenter(i) - 6.5f, 87, 13, 30)
                        : new Rect(tubes == 1 ? 197 : 190 + i * 18, 26, tubes == 1 ? 21 : 15, 35);
                    bool fired = (flashed & (1 << i)) != 0;
                    if (grenade && state != 1)
                    {
                        BattleUI.color = new Color(.6f, .68f, .72f);
                    }
                    Rising(cell, state != 1, i);
                    if (fired && wave < 1)
                    {
                        Pulse(cell);
                    }
                    if (pair)
                    {
                        BattleUI.color = saved;
                        DrawReadout(
                            cell.center.x - 10,
                            120,
                            20,
                            i == 0 ? "L" : "R",
                            12,
                            state == 1 ? Tint(Shade.Rounds, White) : BarrelTint(i),
                            1,
                            true,
                            TextAnchor.MiddleCenter
                        );
                    }
                    if (grenade && state != 1 && (fired || state == 2))
                    {
                        float f = fired ? Mathf.Clamp01((wave - .44f) * 2) : 1;
                        if (f > 0)
                        {
                            var old = BattleUI.matrix;
                            try
                            {
                                BattleUI.RotateAroundPivot(-49, cell.center);
                                DrawRectangle(
                                    cell.center.x - 15,
                                    cell.center.y - 1,
                                    30 * f,
                                    2,
                                    0xff6050
                                );
                            }
                            finally
                            {
                                BattleUI.matrix = old;
                            }
                        }
                    }
                }
            }
            else if (feed == Feed.Cylinder)
            {
                bool lower = LowerCylinder;
                float turn = Turn(),
                    cx = lower ? 193 : 207.5f,
                    cy = lower ? 110 : 44.5f;
                float radius = lower ? 21 : 16,
                    size = lower ? 16 : 11,
                    ring = lower ? 21 : 16;
                // Trim each chord at the visible outer radius. All geometry shares the same turn.
                if (tubes >= 3)
                {
                    float half = Mathf.PI / tubes;
                    float chord = 2 * radius * Mathf.Sin(half);
                    var matrix = BattleUI.matrix;
                    try
                    {
                        for (int j = 0; j < tubes; j++)
                        {
                            float angle = (j - turn) * 2 * half;
                            float x = cx + Mathf.Sin(angle) * radius,
                                y = cy - Mathf.Cos(angle) * radius;
                            float from = (j == camora ? ring : size) * .46f,
                                to = ((j + 1) % tubes == camora ? ring : size) * .46f;
                            if (chord <= from + to)
                            {
                                continue;
                            }
                            BattleUI.matrix = matrix;
                            BattleUI.RotateAroundPivot(
                                (angle + half) * Mathf.Rad2Deg,
                                new Vector2(x, y)
                            );
                            DrawRectangle(
                                x + from,
                                y - .55f,
                                chord - from - to,
                                1.1f,
                                0xc2d4d9,
                                .72f
                            );
                        }
                    }
                    finally
                    {
                        BattleUI.matrix = matrix;
                    }
                }
                for (int i = 0; i < tubes; i++)
                {
                    int state = HudRules.TubeState(liveBits, usedBits, i);
                    float a = (i - turn) * 2 * Mathf.PI / tubes;
                    BattleUI.color =
                        state == 1 ? Ink(Shade.Rounds, Color.white)
                        : state == 2 ? Ink(Shade.Empty, new Color(1, .38f, .32f))
                        : new Color(.57f, .64f, .68f);
                    float px = cx + Mathf.Sin(a) * radius,
                        py = cy - Mathf.Cos(a) * radius;
                    if (wave < 1 && (flashed & (1 << i)) != 0)
                    {
                        float r = size / 2 + 1 + (lower ? 11 : 9) * wave;
                        BattleUI.color = new Color(hot.r, hot.g, hot.b, fade);
                        BattleUI.DrawTexture(new Rect(px - r, py - r, 2 * r, 2 * r), Disc(0));
                        BattleUI.color = hot;
                    }
                    BattleUI.DrawTexture(
                        new Rect(px - size / 2, py - size / 2, size, size),
                        Disc(state)
                    );
                    if (i == camora)
                    {
                        BattleUI.color = Ink(Shade.Rail, new Color(.45f, 1, .89f));
                        BattleUI.DrawTexture(
                            new Rect(px - ring / 2, py - ring / 2, ring, ring),
                            Disc(3)
                        );
                    }
                }

                if (lower)
                {
                    if (shells.Count == 0)
                    {
                        DrawReadout(
                            234,
                            100,
                            110,
                            "+0",
                            16,
                            0xff6552,
                            1,
                            true,
                            TextAnchor.MiddleRight
                        );
                        return;
                    }
                    var b = shells[0];
                    BattleUI.color = Ink(Shade.Mag, Color.white);
                    // While the native sprite is loading, keep the label instead of guessing a projectile shape.
                    loosePictures[0].Paint(new Rect(232, 93, 32, 34), Shade.Mag);
                    DrawReadout(268, 87, 76, b.label, 15, Tint(Shade.Mag, White));
                    DrawReadout(268, 109, 35, ShellCount(b.n), 14, Tint(Shade.Mag, White));
                    DrawRectangle(305, 112, 1, 15, White, .52f);
                    DrawReadout(
                        309,
                        108,
                        35,
                        stockTotal,
                        15,
                        Tint(Shade.Fire, 0x90ffed),
                        1,
                        true,
                        TextAnchor.MiddleRight
                    );
                    return;
                }
            }
            if (OneStock)
            {
                if (shells.Count == 0)
                {
                    if (GrenadeStock)
                    {
                        DrawReadout(
                            166,
                            100,
                            178,
                            "+0",
                            16,
                            0xff6552,
                            1,
                            true,
                            TextAnchor.MiddleRight
                        );
                    }
                    return;
                }
                var choice = shells[0];
                float y =
                    line ? (capacity > 9 && capacity <= 20 ? 120 : 114)
                    : reserves.Count > 0 && feed is Feed.Hybrid or Feed.Magazine ? 122
                    : 99;
                string amount = ShellCount(choice.n);
                if (
                    choice.label != lastReserveName
                    || amount != lastReserveCount
                    || stockTotal != lastReserveTotal
                )
                {
                    reserveTotalWidth = Mathf.Clamp(MeasureStock(stockTotal, 16), 18, 46);
                    reserveCountWidth = Mathf.Clamp(MeasureStock(amount, 13), 16, 43);
                    reserveNameWidth = Mathf.Clamp(
                        MeasureStock(choice.label, 13),
                        12,
                        138 - reserveTotalWidth - reserveCountWidth
                    );
                    lastReserveName = choice.label;
                    lastReserveCount = amount;
                    lastReserveTotal = stockTotal;
                }
                float split = 344 - reserveTotalWidth - 6,
                    qty = split - 5 - reserveCountWidth;
                float labelWidth = pair
                    ? HudRules.PairNameWidth(reserveNameWidth, reserveTotalWidth, reserveCountWidth)
                    : reserveNameWidth;
                float name = qty - 5 - labelWidth,
                    x = name - 23;
                BattleUI.color = Ink(Shade.Mag, Color.white);
                if (pair)
                {
                    BattleUI.color = saved;
                    DrawRectangle(222, 93, 1, 36, White, .52f);
                }
                else if (GrenadeStock)
                {
                    DrawRound(new Rect(x + 3, y - 1, 14, 21), false);
                }
                else
                {
                    loosePictures[0].Paint(new Rect(x, y - 1, 20, 20), Shade.Mag);
                }
                DrawReadout(
                    name,
                    y,
                    labelWidth,
                    choice.label,
                    13,
                    Tint(Shade.Mag, White),
                    1,
                    true,
                    TextAnchor.MiddleRight
                );
                DrawReadout(
                    qty,
                    y,
                    reserveCountWidth,
                    amount,
                    13,
                    Tint(Shade.Mag, White),
                    1,
                    true,
                    TextAnchor.MiddleRight
                );
                DrawRectangle(split, y + 2, 1, 15, White, .52f);
                DrawReadout(
                    split + 6,
                    y - 2,
                    reserveTotalWidth,
                    stockTotal,
                    16,
                    Tint(Shade.Fire, 0x90ffed),
                    1,
                    true,
                    TextAnchor.MiddleRight
                );
                return;
            }
            for (int i = 0; i < Math.Min(2, shells.Count); i++)
            {
                var b = shells[i];
                float x = 164 + i * 74;
                BattleUI.color = Ink(Shade.Mag, Color.white);
                if (nativeRound)
                {
                    loosePictures[i].Paint(new Rect(x, 95, 22, 29), Shade.Mag);
                }
                else
                {
                    DrawRound(new Rect(x, 97, 15, 24), false);
                }
                DrawReadout(
                    x + (nativeRound ? 24 : 17),
                    85,
                    nativeRound ? 48 : 54,
                    b.label,
                    13,
                    Tint(Shade.Mag, White)
                );
                DrawReadout(
                    x + (nativeRound ? 24 : 17),
                    107,
                    nativeRound ? 48 : 54,
                    ShellCount(b.n),
                    14,
                    Tint(Shade.Mag, White)
                );
            }
            if (moreShells != null)
            {
                DrawReadout(312, 95, 32, moreShells, 14, Tint(Shade.Mag, White));
            }
        }
        finally
        {
            BattleUI.color = saved;
        }
    }
}
