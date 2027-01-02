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

// Clear raid-specific references on world changes. Release shared textures on shutdown.
static partial class Hud
{
    static bool legacyFrameLogged;
    static string legacyStatus;
    static float nextLegacyReport;
    internal static bool MenuCursor => Cursor.visible && Cursor.lockState != CursorLockMode.Locked;
    static void ReportStatus(string status)
    {
        if (legacyStatus == status || Time.realtimeSinceStartup < nextLegacyReport) return;
        legacyStatus = status;
        nextLegacyReport = Time.realtimeSinceStartup + 2;
        Plugin.LegacyInfo("HUD state: " + status);
    }
    static void ResetRaidState()
    {
        legacyFrameLogged = false;
        broken = drawFailed = false;
        ClearTarget();
        Array.Clear(ammoHistory, 0, ammoHistory.Length);
        previewRound.Set(null);
        bool leavingRange = inRange;
        inRange = rangeActive = false;
        rangeAlpha = 1;
        loggedObservedHit = false;
        hitTiming.Flush("hit", true);
        killTiming.Flush("kill", true);
        if (local != null && !leavingRange)
        {
            Feedback.RaidEnded();
        }
        ClearEvents();
        candidates.Clear();
        visibleParts.Clear();
        pinPositions.Clear();
        quickIds.Clear();
        inserted = null;
        emptySince = -1;
        nextInventory = 0;
        zeroSight = IntPtr.Zero;
        zoomLabel = priorZoom = "";
        demoFriends.Clear();
        Array.Clear(styles, 0, styles.Length);
        headingStyle = caption = null;
        faces.Clear();
        Array.Clear(slots, 0, slots.Length);
        slotIndex = 0;
        mountedIndicator = default;
        ResetWeaponAnimation();
        carry = default;
        currentGrenade = priorGrenade = null;
        weightMax = 0;
        weightPanel = null;
        nativeUp = nativeDown = null;
        nextPalette = 0;
        Array.Clear(liveMotion, 0, liveMotion.Length);
        zeroWeapon = IntPtr.Zero;
        zeroMeters = zeroDir = 0;
        handFade = default;
        stowed = lastAds = grenadeHeld = false;
        lastHands = IntPtr.Zero;
        emptyHandsSince = -1;
        WakeWeapon();
        Feedback.ClearPendingSounds();
        ResetReticleState();
        pulseAt = armorTime = selfTime = -10;
        cracked = false;
        ResetIcon();
        friends.Clear();
        liveMates = false;
        FreeOutline();
        retryOutline = 0;
        killTime = -10;
        chain = 0;
        motionStart = -10;
        previous.Clear();
        reserves.Clear();
        found.Clear();
        lastWeapon = IntPtr.Zero;
        stance = stanceHead = feetBar = handsBar = null;
        world = null;
        me = null;
        local = null;
        hitWarning = false;
        scan = 0;
        gun = "";
    }

    public static void ReleaseResources()
    {
        foreach (var tex in dialMasks)
        {
            if (tex)
            {
                UnityEngine.Object.Destroy(tex);
            }
        }
        foreach (var cartridge in cartridges)
        {
            if (cartridge)
            {
                UnityEngine.Object.Destroy(cartridge);
            }
        }
        foreach (var disc in discs)
        {
            if (disc)
            {
                UnityEngine.Object.Destroy(disc);
            }
        }
        ReleaseBodyTextures();
        Uninstall();
        ResetRaidState();
        if (jamSolid)
        {
            UnityEngine.Object.Destroy(jamSolid);
        }
        if (jamEdge)
        {
            UnityEngine.Object.Destroy(jamEdge);
        }
        Feedback.ReleaseAudio();
        Plugin.ClearFonts();
        foreach (var tex in pinMasks)
        {
            if (tex)
            {
                UnityEngine.Object.Destroy(tex);
            }
        }
        if (pulseCircle)
        {
            UnityEngine.Object.Destroy(pulseCircle);
        }
        if (badgeMask)
        {
            UnityEngine.Object.Destroy(badgeMask);
        }
        if (mateArrow)
        {
            UnityEngine.Object.Destroy(mateArrow);
        }
        foreach (var tex in satin)
        {
            if (tex)
            {
                UnityEngine.Object.Destroy(tex);
            }
        }
        if (barAtlas)
        {
            UnityEngine.Object.Destroy(barAtlas);
        }
        if (kettlebell)
        {
            UnityEngine.Object.Destroy(kettlebell);
        }
        if (tabMask)
        {
            UnityEngine.Object.Destroy(tabMask);
        }
        if (shellMask)
        {
            UnityEngine.Object.Destroy(shellMask);
        }
        if (shellOutline)
        {
            UnityEngine.Object.Destroy(shellOutline);
        }
        if (zeroIcon)
        {
            UnityEngine.Object.Destroy(zeroIcon);
        }
        if (skull)
        {
            UnityEngine.Object.Destroy(skull);
        }
        if (killShade)
        {
            UnityEngine.Object.Destroy(killShade);
        }
        if (killFont)
        {
            UnityEngine.Object.Destroy(killFont);
        }
        caption = null;
        foreach (var tex in shields)
        {
            if (tex)
            {
                UnityEngine.Object.Destroy(tex);
            }
        }
        foreach (var tex in icons)
        {
            if (tex)
            {
                UnityEngine.Object.Destroy(tex);
            }
        }
        foreach (var tex in strokes)
        {
            if (tex)
            {
                UnityEngine.Object.Destroy(tex);
            }
        }
    }

    static float Scale => Math.Min(Screen.width / 1440f, Screen.height / 810f);

    static void ReadPlayerVitals(Player player)
    {
        var healthController = player.HealthController;
        if (Plugin.showHealth.Value)
        {
            var bodyHealth = healthController.GetBodyPartHealth(EBodyPart.Common, false);
            hp = Mathf.CeilToInt(bodyHealth.Current);
            max = Mathf.RoundToInt(bodyHealth.Maximum);
            hpRate = healthController.HealthRate;
        }
        if (Plugin.showEnergy.Value)
        {
            var energy = healthController.Energy;
            maxFood = Mathf.RoundToInt(energy.Maximum);
            food = Mathf.CeilToInt(energy.Current);
            foodRate = healthController.EnergyRate;
        }
        if (Plugin.showWater.Value)
        {
            var hydration = healthController.Hydration;
            maxWater = Mathf.RoundToInt(hydration.Maximum);
            water = Mathf.CeilToInt(hydration.Current);
            waterRate = healthController.HydrationRate;
        }
        if (VitalsEnabled)
            BindNativePanels(player);
        if (Plugin.showWeight.Value)
            ReadWeight(player);
        try
        {
            if (Plugin.grenades.Value && (!stowed || !Plugin.stowFade.Value))
                ReadGrenades(player);
        }
        catch (Exception ex)
        {
            currentGrenade = priorGrenade = null;
            if (!grenadeWarning)
            {
                Debug.LogWarning("[Resonance HUD] grenade hands: " + ex.Message);
            }
            grenadeWarning = true;
        }
        if (Plugin.compass.Value || Plugin.team.Value)
            bearing = (int)player.Transform.eulerAngles.y;
        if (Plugin.mode.Value != HudMode.Full)
        {
            stance = stanceHead = feetBar = handsBar = null;
        }
    }

    static HudRules.HandFade handFade;
    static bool stowed,
        lastAds,
        grenadeHeld;
    static float lastUse,
        emptyHandsSince = -1;
    static IntPtr lastHands;

    static void WakeWeapon() => lastUse = Time.unscaledTime;

    static float HandOpacity
    {
        get
        {
            float t = Time.unscaledTime;
            return handFade.Sample(
                t,
                stowed && Plugin.stowFade.Value,
                Plugin.idleFade.Value && !grenadeHeld && t - lastUse >= 5
            );
        }
    }

    static void ReadEquippedItem(Player player)
    {
        var mount =
            Plugin.weapon.Value && player.MovementContext?.IsStationaryWeaponInHands == true
                ? player.MovementContext.StationaryWeapon
                : null;
        var hands = player.HandsController;
        var held = hands?.Item;
        bool holdingGrenade =
            hands?.TryCast<Player.BaseGrenadeHandsController>() != null
            || held?.TryCast<ThrowWeap>() != null;
        var heldWeapon = Plugin.weapon.Value && !holdingGrenade ? held?.TryCast<Weapon>() : null;
        var stationary =
            mount?.Item?.TryCast<Weapon>()
            ?? (heldWeapon?.IsStationaryWeapon == true ? heldWeapon : null);
        bool ads = IsAimingDownSights();
        var handId = hands?.HudId() ?? IntPtr.Zero;
        bool occupied =
            !mount
            && stationary == null
            && !holdingGrenade
            && heldWeapon == null
            && (Plugin.weapon.Value || held?.TryCast<Weapon>() == null);
        if (!occupied)
            emptyHandsSince = -1;
        else if (emptyHandsSince < 0)
            emptyHandsSince = now;
        bool away =
            occupied
            && (
                stowed
                || held != null
                || now - emptyHandsSince > .45f
                || hands?.TryCast<Player.MedsController>() != null
            );
        if (
            ads != lastAds
            || lastHands != handId
            || stowed != away
            || grenadeHeld != holdingGrenade
        )
            WakeWeapon();
        lastAds = ads;
        lastHands = handId;
        grenadeHeld = holdingGrenade;
        stowed = away;
        if (Plugin.stowFade.Value && occupied)
        {
            // Preserve the last complete snapshot through the empty-hands handoff.
            liveMagazine = null;
            gunController = IntPtr.Zero;
            return;
        }
        gun = "";
        if (!mount && stationary == null)
        {
            mountedIndicator = default;
            mountedKey = IntPtr.Zero;
        }
        if (mount || stationary != null)
        {
            carry = default;
            ReadMountedWeapon(stationary, mount);
        }
        else if (heldWeapon is { } item)
        {
            carry = default;
            var magazine = item.GetCurrentMagazine();
            Feed mode = DetectFeed(item, magazine);
            if (mode is Feed.Magazine or Feed.Hybrid)
            {
                RefreshReserveMagazines(player, item, magazine);
            }
            else if (lastWeapon != item.HudId() || mode != feed)
            {
                inserted = null;
                reserves.Clear();
                previous.Clear();
                lastWeapon = IntPtr.Zero;
                motionStart = -10;
            }
            RequestIcon(item);
            bool detachable = item.GetMagazineSlot() != null;
            int sampled = SampleGun(
                player,
                item,
                magazine,
                magazine?.Count ?? (detachable ? 0 : item.ChamberAmmoCount),
                out bool sameMag,
                out bool loading
            );
            if (mode != feed || feedMag != (magazine?.HudId() ?? IntPtr.Zero))
            {
                ForgetLauncher();
            }
            if (!sameMag || mode != feed || inGL || !hasChamber)
            {
                bonusDisplay = default;
            }
            classified = true;
            feed = mode;
            feedMag = magazine?.HudId() ?? IntPtr.Zero;
            capacity = magazine?.MaxCount ?? (detachable ? 0 : (item.Chambers?.Length ?? 0));
            gun = DisplayName(item, "—");
            caliber = HudRules.Caliber(item.AmmoCaliber);

            if (
                loading
                || magSwap
                || looseAction
                || !sameMag && magazine != null && mode == Feed.Magazine
            )
                WakeWeapon();
            if (mode == Feed.Signal)
            {
                SampleAmmoCount(0, false);
                capacity = 0;
                liveMagazine = null;
                emptyAmmo = chamberBonus = false;
                ammo = "—";
            }
            else if (mode is Feed.Barrel or Feed.Cylinder or Feed.Disposable)
            {
                chamberBonus = false;
                ammo = "—";
                try
                {
                    ReadLauncher(
                        player,
                        item,
                        magazine,
                        sampled,
                        loading,
                        mode == Feed.Cylinder
                            ? magazine.TryCast<CylinderMagazine>().Camoras.Length
                            : item.Chambers.Length
                    );
                }
                catch (Exception e)
                {
                    ForgetLauncher();
                    SampleAmmoCount(sampled, false);
                    emptyAmmo = rounds == 0;
                    WarnMotion(e);
                }
            }
            else
            {
                int previousCount = rounds;
                int priorLoaded = previousCount + (chamberBonus ? 1 : 0);
                bool topUp =
                    sameMag && CellRow && !inGL && (loading || looseAction && now < actionGrace);
                TrackStock(topUp, priorLoaded);
                if (
                    !reserveProgress.Active
                    && (mode != Feed.Magazine || looseAction || HudRules.ShotShell(caliber))
                    && now >= nextShells
                )
                {
                    ScanShells(player, item);
                    TrackStock(topUp, priorLoaded);
                }
                var chambers = item.Chambers;
                hasChamber = chambers?.Length == 1;
                var chamber = (
                    hasChamber ? chambers[0]
                    : item.HasChambers ? item.FirstLoadedChamberSlot
                    : null
                )?.ContainedItem?.TryCast<Ammo>();
                bool live = chamber != null && !chamber.IsUsed;
                bool eligible = hasChamber && (detachable || magazine != null) && live;
                chamberBonus = ConfirmChamber(
                    eligible && !chamberBonus ? hands?.TryCast<Player.FirearmController>() : null,
                    eligible ? chamber : null,
                    item.BoltAction || CellRow
                );
                bonusDisplay.Sample(
                    chamberBonus,
                    hasChamber
                        && magazine != null
                        && !item.BoltAction
                        && !CellRow
                        && !loading
                        && !magSwap
                        && !looseAction
                        && !jam.active
                        && !inGL,
                    sampled,
                    now
                );
                if (sameMag && hasChamber && !magSwap && !inGL && (CellRow || item.BoltAction))
                {
                    sampled = cycle.VisibleCount(rounds, sampled, loading);
                }
                SampleAmmoCount(sampled, sameMag);
                if (reserveProgress.Active)
                {
                    int added = reserveProgress.Advance(
                        rounds + (chamberBonus ? 1 : 0),
                        reserveEvents
                    );
                    if (added > 0)
                    {
                        // A staged insert may precede the physical magazine update.
                        var tip =
                            magazine != null && magazine.Count > previousCount
                                ? magazine.Cartridges?.Last?.TryCast<Ammo>()
                                : null;
                        ConsumeStock(added, tip?.StringTemplateId);
                    }
                }
                if (hasChamber)
                {
                    live = chamberBonus;
                }
                var nextRound = live ? chamber : magazine?.Cartridges?.Last;
                emptyAmmo = HudRules.EmptyAmmo(
                    rounds,
                    live,
                    magazine != null || !detachable && item.HasChambers
                );
                ammo = DisplayName(nextRound, "—");
                if (Plugin.PreviewingAmmo && nextRound != null)
                    previewRound.Set(nextRound.TryCast<Ammo>());
            }
            fire = item.SelectedFireMode switch
            {
                Weapon.EFireMode.fullauto => "AUTO",
                Weapon.EFireMode.single or Weapon.EFireMode.semiauto => "SEMI",
                Weapon.EFireMode.burst => "BURST",
                Weapon.EFireMode.doubleaction => "DA",
                Weapon.EFireMode.doublet => "2×",
                var other => other.ToString().ToUpperInvariant(),
            };

            carry.Remember(gun, now);
        }
        else
        {
            gunController = IntPtr.Zero;
            jam = default;
            gun = carry.WhileSwitching(holdingGrenade, held == null, now);
            liveMagazine = null;
            if (gun == "")
            {
                ResetWeaponAnimation();
                zeroWeapon = IntPtr.Zero;
                zeroMeters = zeroDir = 0;
            }
        }
    }

    static bool inRange,
        rangeActive;
    static float rangeAlpha = 1;
    static bool VitalsEnabled =>
        Plugin.showHealth.Value
        || Plugin.showEnergy.Value
        || Plugin.showWater.Value
        || Plugin.showWeight.Value;
    internal static bool HasVisuals =>
        HasPlayer
        && (
            VitalsEnabled
            || Plugin.weapon.Value
            || Plugin.grenades.Value
            || Plugin.compass.Value
            || Plugin.aim.Value
            || Plugin.hits.Value
            || Plugin.team.Value
            || Plugin.outlines.Value
            || (Plugin.damageNumbers.Value && DamageVisible)
            || (Plugin.targetVitals.Value && TargetVisible)
        );
    static bool SquadEnabled =>
        Plugin.team.Value || Plugin.outlines.Value || Plugin.compass.Value && Plugin.markers.Value;

    // Mono checks field accessibility when compiling the entire caller, even for disabled branches.
    static readonly System.Collections.Generic.Dictionary<(Type, string), FieldInfo> legacyFields = new();
    static T LegacyRead<T>(object owner, string name)
    {
        if (owner == null) return default;
        var key = (owner.GetType(), name);
        if (!legacyFields.TryGetValue(key, out var field))
        {
            for (Type t = key.Item1; t != null && field == null; t = t.BaseType)
                field = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic |
                    BindingFlags.Instance | BindingFlags.DeclaredOnly);
            legacyFields[key] = field;
            if (field == null)
                UnityEngine.Debug.LogWarning("[Resonance HUD] Missing field " + key);
        }
        if (field == null) return default;
        try { return field.GetValue(owner) is T value ? value : default; }
        catch (Exception e)
        {
            legacyFields[key] = null;
            Plugin.Warn(e);
            return default;
        }
    }

    public static void UpdateHudState()
    {
        if (inRange)
        {
            if (
                !Plugin.rangeTest.Value
                || !me
                || !world
                || world != Singleton<GameWorld>.Instance
                || MenuCursor && !rangeActive
            )
            {
                ResetRaidState();
                next = 0;
            }
            else
            {
                rangeAlpha = HudRules.RangeFade(rangeAlpha, rangeActive, Time.unscaledDeltaTime);
                if (!rangeActive && rangeAlpha <= 0)
                {
                    ResetRaidState();
                    next = 0;
                }
            }
        }
        else if (local != null && (!world || !me || world != Singleton<GameWorld>.Instance))
        {
            ResetRaidState();
            next = 0;
        }
        if (local != null && !ReferenceEquals(lastTarget, null))
            TickTarget();
        hitTiming.Flush("hit");
        killTiming.Flush("kill");
        if (readingIcon)
        {
            FinishIcon();
        }
        now = Time.unscaledTime;
        if (now < next)
        {
            if (local != null && (!inRange || rangeActive))
            {
                RefreshWeaponState();
                if (!inRange && SquadEnabled)
                    SampleNextTeammate();
            }
            return;
        }
        next = now + .1f;
        try
        {
            if (!patched)
            {
                InstallHooks();
            }
            SyncFeedbackHooks();
            var activeWorld = Singleton<GameWorld>.Instance;
            var player = activeWorld ? activeWorld.MainPlayer : null;
            var hideoutPlayer = player ? player.TryCast<HideoutPlayer>() : null;
            bool hideout =
                hideoutPlayer != null
                || activeWorld && activeWorld.TryCast<HideoutGameWorld>() != null;
            bool shooting = Plugin.rangeTest.Value && LegacyRead<System.Boolean >(hideoutPlayer, "_isInShootingRange") == true;
            if (
                !player
                || hideout
                    && !shooting
                    && !(
                        inRange
                        && me == player
                        && world == activeWorld
                        && rangeAlpha > 0
                        && Plugin.rangeTest.Value
                    )
                || Plugin.mode.Value == HudMode.Vanilla
                || player.HealthController == null
                || !player.HealthController.IsAlive
            )
            {
                ReportStatus(!activeWorld ? "waiting for GameWorld" : !player ? "waiting for MainPlayer"
                    : hideout && !shooting ? (!Plugin.rangeTest.Value ? "hideout range disabled" : "outside shooting range")
                    : Plugin.mode.Value == HudMode.Vanilla ? "Vanilla mode"
                    : "health unavailable or dead");
                if (world || local != null)
                {
                    ResetRaidState();
                }
                return;
            }
            if (hideout && !shooting)
            {
                rangeActive = false;
                return;
            }
            if (world != activeWorld || me != player || inRange != hideout)
            {
                ResetRaidState();
                world = activeWorld;
                inRange = hideout;
                Plugin.LegacyInfo("Entered " + (hideout ? "shooting range" : "raid") + " | active hooks=" + activeHooks.Count);
                rangeAlpha = hideout ? 0 : 1;
                if (!hideout)
                    Feedback.RaidStarted();
            }
            rangeActive = shooting;
            me = player;
            local = player.ProfileId;
            ReportStatus(local == null ? "missing profile ID" : !HasVisuals ? "no enabled panels"
                : !player.gameObject.activeInHierarchy ? "player inactive"
                : MenuCursor ? "cursor open" : rangeAlpha <= 0 ? "range faded"
                : BattleUI.Live ? "drawing Canvas" : "drawing IMGUI");
            if (VitalsEnabled || Plugin.grenades.Value || Plugin.team.Value || Plugin.compass.Value)
                ReadPlayerVitals(player);
            if (Plugin.weapon.Value || Plugin.grenades.Value)
                ReadEquippedItem(player);
            else
            {
                gunController = IntPtr.Zero;
                liveMagazine = null;
                gun = "";
            }
            if (targetVitals.Value && !inRange)
                WarmBodyMask();
            if (!inRange && SquadEnabled)
            {
                UpdateSquadRoster();
                SampleNextTeammate();
            }
            else if (friends.Count > 0)
            {
                friends.Clear();
                FreeOutline();
                liveMates = false;
            }
        }
        catch (Exception e)
        {
            friends.Clear();
            FreeOutline();
            if (!broken)
            {
                Plugin.LegacyError("player state", e);
            }
            broken = true;
            next = now + 1;
        }
    }

    static HudRules.MountedIndicator mountedIndicator;
    static IntPtr mountedKey,
        mountedBelt;
    static bool mountWarning;

    static void ReadMountedWeapon(Weapon item, EFT.Interactive.StationaryWeapon mount)
    {
        var key = item?.HudId() ?? mount?.HudId() ?? IntPtr.Zero;
        bool continuing = key != IntPtr.Zero && key == mountedKey;
        if (!continuing)
        {
            ResetWeaponAnimation();
            mountedKey = key;
            mountedBelt = IntPtr.Zero;
        }
        // Count only the mounted belt and its own chamber.
        lastWeapon = IntPtr.Zero;
        inserted = null;
        motionStart = -10;
        previous.Clear();
        reserves.Clear();
        zeroWeapon = IntPtr.Zero;
        zeroMeters = zeroDir = 0;
        bonusDisplay = default;
        chamberBonus = false;
        fire = Plugin.Localize("MOUNTED", "固定武器", "СТАНКОВОЕ");
        gun = DisplayName(item, fire);
        ammo = "—";
        caliber = "";
        emptyAmmo = false;
        if (item == null || iconWeapon != item.HudId())
        {
            gunItem = null;
            gunView = null;
            iconWeapon = IntPtr.Zero;
        }
        int observed = -1;
        capacity = 0;
        void Warn(Exception e)
        {
            if (!mountWarning)
            {
                Debug.LogWarning("[Resonance HUD] mounted weapon " + e.Message);
            }
            mountWarning = true;
        }
        // ObserverMagazineAmmoCount is replicated spectator state, not the local belt.
        if (mount)
        {
            try
            {
                observed = mount.GetMagazineCount();
            }
            catch (Exception e)
            {
                Warn(e);
            }
        }
        if (item == null)
        {
            SampleAmmoCount(observed, continuing);
            mountedIndicator = default;
            return;
        }
        try
        {
            var mag = item.GetCurrentMagazine();
            int limit = mag?.MaxCount ?? 0;
            int beltCount = mag?.Count ?? -1;
            (observed, capacity) = HudRules.MountedAmmo(observed, beltCount, 0, limit);
            if (observed < 0)
            {
                observed = item.GetCurrentMagazineCount();
            }
            if (capacity == 0)
            {
                capacity = HudRules
                    .MountedAmmo(observed, -1, item.GetMaxMagazineCount(), 0)
                    .capacity;
            }
            var belt = mag?.HudId() ?? IntPtr.Zero;
            SampleAmmoCount(observed, continuing && belt == mountedBelt);
            mountedBelt = belt;
            RequestIcon(item);
            caliber = HudRules.Caliber(item.AmmoCaliber);
            var chambers = item.Chambers;
            int slots = chambers?.Length ?? 0;
            var round = slots == 1 ? chambers[0]?.ContainedItem?.TryCast<Ammo>() : null;
            bool live = round != null && !round.IsUsed && item.ChamberAmmoCount == 1;
            emptyAmmo = HudRules.EmptyAmmo(rounds, live, capacity > 0);
            ammo = DisplayName(live ? round : mag?.Cartridges?.Last, "—");
            chamberBonus = mountedIndicator.Sample(
                item.HudId(),
                mag?.HudId() ?? IntPtr.Zero,
                rounds,
                beltCount,
                slots,
                live,
                now
            );
        }
        catch (Exception e)
        {
            if (capacity == 0)
                SampleAmmoCount(observed, false);
            mountedIndicator = default;
            Warn(e);
        }
    }
}
