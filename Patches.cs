// Install optional Fika hooks only when its player type exists. Keep Unity access on the main thread.
using System;
using System.Reflection;
using EFT;
using EFT.Ballistics;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;

using UnityEngine;

namespace ResonanceHUD;

static partial class Hud
{
    // One owner per hook, so changing feedback options cannot remove another mod's patch.
    abstract class LegacyHook
    {
        protected abstract MethodBase GetTargetMethod();
        Harmony owner;
        MethodBase target;

        public void Enable()
        {
            var type = GetType();
            target = GetTargetMethod() ?? throw new MissingMethodException(type.Name);
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;
            var before = type.GetMethod("Prefix", flags);
            var after = type.GetMethod("Postfix", flags);
            if (before == null && after == null) throw new MissingMethodException(type.Name, "Prefix/Postfix");
            owner = new Harmony("resonance.standalone.hud.legacy." + type.Name);
            try
            {
                owner.Patch(target, before == null ? null : new HarmonyMethod(before),
                    after == null ? null : new HarmonyMethod(after));
            }
            catch
            {
                try { Disable(); } catch (Exception cleanup) { Plugin.Warn(cleanup); }
                throw;
            }
        }

        public void Disable()
        {
            if (owner == null) return;
            owner.Unpatch(target, HarmonyPatchType.All, owner.Id);
            owner = null;
        }
    }

    static readonly System.Collections.Generic.List<LegacyHook> activeHooks = new();

    static void Install<T>()
        where T : LegacyHook, new()
    {
        try
        {
            var hook = new T();
            hook.Enable();
            activeHooks.Add(hook);
        }
        catch (Exception e)
        {
            Plugin.LegacyError("hook " + typeof(T).Name, e);
        }
    }

    static void Uninstall()
    {
        foreach (var hook in activeHooks)
        {
            try
            {
                hook.Disable();
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
        activeHooks.Clear();
        feedbackMask = -1;
        patched = false;
    }

    static bool hasFika;
    static int feedbackMask = -1;

    static void SetHook<T>(bool needed)
        where T : LegacyHook, new()
    {
        for (int i = 0; i < activeHooks.Count; i++)
        {
            if (activeHooks[i] is not T)
                continue;
            if (!needed)
            {
                try
                {
                    activeHooks[i].Disable();
                    activeHooks.RemoveAt(i);
                }
                catch (Exception e)
                {
                    Plugin.Warn(e);
                }
            }
            return;
        }
        if (needed)
            Install<T>();
    }

    // Keep shared patches while any consumer is enabled. Never patch on a shot callback.
    static void SyncFeedbackHooks()
    {
        int mask = HudRules.FeedbackMask(
            Plugin.hits.Value,
            Feedback.Enabled,
            Plugin.compass.Value,
            Plugin.markers.Value,
            Plugin.targetVitals.Value,
            Plugin.damageNumbers.Value
        );
        if (mask == feedbackMask)
            return;
        feedbackMask = mask;
        bool events = (mask & 1) != 0,
            shots = (mask & 2) != 0,
            pins = (mask & 4) != 0;
        SetHook<KillHook>(events);
        SetHook<ArmorHook>(events);
        SetHook<BaseShot>(shots);
        SetHook<BaseDamage>(shots);
        SetHook<TeamFire>(pins);
        if (!hasFika)
            return;
        SetHook<RemoteFire>(pins);
        SetHook<FikaShot>(shots);
        SetHook<FikaDamage>(shots);
        SetHook<ObservedShot>(shots);
        if (clientShotMethod != null)
            SetHook<ObservedClientShot>(shots);
        SetHook<ObservedDamage>(shots);
        SetHook<ObservedDeathPart>(events);
    }

    static Type managerType;

    sealed class ManagerDraw : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(managerType, "OnGUI", Type.EmptyTypes);

        [HarmonyPrefix]
        static bool Prefix() => !Plugin.LiveEditor;
    }

    static void InstallHooks()
    {
        patched = true;
        foreach (var info in BepInEx.Bootstrap.Chainloader.PluginInfos.Values)
        {
            var type = info.Instance?.GetType();
            if (type?.FullName != "ConfigurationManager.ConfigurationManager")
            {
                continue;
            }
            managerType = type;
            Install<ManagerDraw>();
            break;
        }
        Install<LooseStart>();
        Install<MagazineStart>();
        Install<QuickMagazineStart>();
        Install<MagFeed>();
        Install<ChamberFeed>();
        Install<ChamberShot>();
        Install<ChamberEject>();
        Install<Trigger>();
        Install<Zero>();
        Install<FirePanel>();
        Install<Message>();
        Install<Optic>();

        var fika = Type.GetType("Fika.Core.Main.Players.FikaPlayer, Fika.Core", false);
        hasFika = fika != null;
        clientShotMethod = null;
        if (fika != null)
        {
            var observed = Type.GetType("Fika.Core.Main.Players.ObservedPlayer, Fika.Core", false);
            if (observed != null)
                clientShotMethod = AccessTools.DeclaredMethod(
                    observed,
                    "ApplyClientShot",
                    new[]
                    {
                        typeof(DamageInfo),
                        typeof(EBodyPart),
                        typeof(EBodyPartColliderType),
                        typeof(EArmorPlateCollider),
                        typeof(ShotId),
                    }
                );
            observedAiField = fika.GetField(
                "IsObservedAI",
                BindingFlags.Instance | BindingFlags.Public
            );
            if (observedAiField?.FieldType != typeof(bool))
            {
                observedAiField = null;
                Debug.LogWarning("[Resonance HUD] Fika observed AI flag unavailable");
            }
        }
    }

    static void ReloadAction(Player.FirearmController fc, bool loose)
    {
        if (!Plugin.MainThread)
        {
            return;
        }
        try
        {
            if (
                fc.HudId() != gunController
                || inGL
                || feed is not (Feed.Hybrid or Feed.Fixed or Feed.Magazine)
            )
            {
                return;
            }
            bonusDisplay = default;
            WakeWeapon();
            cycle.BeginReload();
            looseAction = loose;
            magSwap = !loose;
            actionGrace = Time.unscaledTime + .25f;
            inserts = default;
            reserveEvents = 0;
            if (loose)
            {
                inserts.Begin(rounds);
                nextShells = 0;
            }
        }
        catch (Exception e)
        {
            Plugin.Warn(e);
        }
    }

    sealed class LooseStart : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                typeof(Player.FirearmController),
                "ReloadWithAmmo",
                new[] { typeof(AmmoPack), typeof(Comfort.Common.Callback) }
            );

        [HarmonyPrefix]
        static void Prefix(Player.FirearmController __instance) => ReloadAction(__instance, true);
    }

    sealed class MagazineStart : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                typeof(Player.FirearmController),
                "ReloadMag",
                new[] { typeof(Magazine), typeof(ItemAddress), typeof(Comfort.Common.Callback) }
            );

        [HarmonyPrefix]
        static void Prefix(Player.FirearmController __instance) => ReloadAction(__instance, false);
    }

    sealed class QuickMagazineStart : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                typeof(Player.FirearmController),
                "QuickReloadMag",
                new[] { typeof(Magazine), typeof(Comfort.Common.Callback) }
            );

        [HarmonyPrefix]
        static void Prefix(Player.FirearmController __instance) => ReloadAction(__instance, false);
    }

    sealed class MagFeed : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                typeof(Player.FirearmController),
                "IEventsConsumerOnAddAmmoInMag",
                Type.EmptyTypes
            );

        [HarmonyPostfix]
        static void Postfix(Player.FirearmController __instance)
        {
            if (!Plugin.MainThread)
            {
                return;
            }
            try
            {
                if (__instance.HudId() != gunController || inGL)
                {
                    return;
                }
                if (
                    !magSwap
                    && (feed == Feed.Fixed || looseAction)
                    && __instance.IsInReloadOperation()
                )
                {
                    inserts.Insert(rounds);
                    reserveEvents++;
                    next = 0;
                }
                if (feed != Feed.Magazine)
                {
                    next = 0;
                }
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }

    sealed class ChamberShot : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(Player.FirearmController), "InitiateShot");

        [HarmonyPrefix]
        static void Prefix(Player.FirearmController __instance, Ammo __1)
        {
            if (!Plugin.MainThread)
            {
                return;
            }
            try
            {
                if (
                    Plugin.damageNumbers.Value
                    && __1 != null
                    && (
                        __instance.HudId() == gunController
                        || me && me.HandsController?.HudId() == __instance.HudId()
                    )
                )
                    RememberAmmo(__1);
                if (__instance.HudId() == gunController && !inGL && Plugin.aim.Value)
                {
                    reticleShotAt = Time.unscaledTime;
                    reticleShotController = __instance.HudId();
                }
                if (
                    __instance.HudId() != gunController
                    || inGL
                    || !hasChamber
                    || __1 == null
                    || feed is not (Feed.Fixed or Feed.Magazine or Feed.Hybrid)
                )
                {
                    return;
                }
                bonusDisplay.Shot(chamberBonus, Time.unscaledTime);
                cycle.Fire(__1.HudId());
                chamberBonus = false;
                if (CellRow)
                {
                    Flash(1);
                    flashAt = Time.unscaledTime;
                }
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }

    sealed class ChamberEject : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                typeof(Player.FirearmController),
                "IEventsConsumerOnShellEject",
                Type.EmptyTypes
            );

        [HarmonyPostfix]
        static void Postfix(Player.FirearmController __instance)
        {
            if (!Plugin.MainThread)
            {
                return;
            }
            try
            {
                if (__instance.HudId() == gunController && !inGL)
                {
                    cycle.Eject();
                }
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }

    sealed class ChamberFeed : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                typeof(Player.FirearmController),
                "IEventsConsumerOnAddAmmoInChamber",
                Type.EmptyTypes
            );

        [HarmonyPostfix]
        static void Postfix(Player.FirearmController __instance)
        {
            if (!Plugin.MainThread)
            {
                return;
            }
            try
            {
                if (__instance.HudId() != gunController || inGL)
                {
                    return;
                }
                cycle.FeedRound();
                inserts = default;
                if (feed != Feed.Magazine)
                {
                    next = 0;
                }
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }

    sealed class Trigger : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                typeof(Player.FirearmController),
                "SetTriggerPressed",
                new[] { typeof(bool) }
            );

        [HarmonyPrefix]
        static void Prefix(Player.FirearmController __instance, bool __0)
        {
            if (!Plugin.MainThread)
            {
                return;
            }
            try
            {
                TriggerEdge(__instance, __0);
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }

    sealed class Zero : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                typeof(GamePlayerOwner),
                "OnShowAmmoCountZeroingPanel",
                new[] { typeof(string) }
            );

        // Suppress the native notification only when our HUD replaces it. Fail open.
        [HarmonyPrefix]
        static bool Prefix(GamePlayerOwner __instance, string __0)
        {
            if (!Plugin.MainThread)
            {
                return true;
            }
            try
            {
                return AllowZeroMessage(__instance, __0);
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
                return true;
            }
        }
    }

    sealed class FirePanel : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                typeof(AmmoCountPanel),
                "ShowFireMode",
                new[] { typeof(Weapon.EFireMode) }
            );

        // Suppress the native notification only when our HUD replaces it. Fail open.
        [HarmonyPrefix]
        static bool Prefix()
        {
            if (!Plugin.MainThread)
            {
                return true;
            }
            try
            {
                return AllowAmmoPanel();
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
                return true;
            }
        }
    }

    sealed class Message : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                typeof(AmmoCountPanel),
                "Show",
                new[] { typeof(string), typeof(string) }
            );

        // Suppress the native notification only when our HUD replaces it. Fail open.
        [HarmonyPrefix]
        static bool Prefix(string __0)
        {
            if (!Plugin.MainThread)
            {
                return true;
            }
            try
            {
                return AllowAmmoMessage(__0);
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
                return true;
            }
        }
    }

    sealed class Optic : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(AnimatedTextPanel), "Show", new[] { typeof(string) });

        // Suppress the native notification only when our HUD replaces it. Fail open.
        [HarmonyPrefix]
        static bool Prefix(AnimatedTextPanel __instance, string __0)
        {
            if (!Plugin.MainThread)
            {
                return true;
            }
            try
            {
                return AllowOpticNumber(__instance, __0);
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
                return true;
            }
        }
    }

    sealed class ArmorHook : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(ArmorComponent), "ApplyDamage");

        [HarmonyPrefix]
        static void Prefix(ArmorComponent __instance, out bool __state)
        {
            __state = default;
            if (!Plugin.MainThread)
            {
                return;
            }
            try
            {
                ArmorBefore(__instance, out __state);
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }

        [HarmonyPostfix]
        static void Postfix(ArmorComponent __instance, ref DamageInfo __0, bool __state)
        {
            if (!Plugin.MainThread)
            {
                return;
            }
            try
            {
                ArmorAfter(__instance, ref __0, __state);
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }

    sealed class KillHook : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(BaseStatisticsManager), "OnEnemyKill");

        [HarmonyPrefix]
        static void Prefix(
            BaseStatisticsManager __instance,
            DamageInfo __0,
            EBodyPart __2,
            string __6,
            out KillSample __state
        )
        {
            __state = default;
            if (!Plugin.MainThread)
            {
                return;
            }
            try
            {
                BeforeKill(__instance, __0, out __state);
                if (__state != null)
                {
                    __state.part = __2;
                    __state.profile = __6;
                }
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }

        [HarmonyPostfix]
        static void Postfix(BaseStatisticsManager __instance, KillSample __state)
        {
            if (!Plugin.MainThread)
            {
                return;
            }
            try
            {
                AfterKill(__instance, __state);
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }

    sealed class RemoteFire : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                Type.GetType(
                    "Fika.Core.Main.ObservedClasses.HandsControllers.ObservedFirearmController, Fika.Core",
                    true
                ),
                "HandleShotInfoPacket"
            );

        [HarmonyPostfix]
        static void Postfix(Player.FirearmController __instance)
        {
            if (!Plugin.MainThread || friends.Count == 0)
            {
                return;
            }
            try
            {
                if (!Plugin.compass.Value || !Plugin.markers.Value)
                {
                    return;
                }
                foreach (var teammate in friends)
                {
                    if (
                        teammate.present
                        && teammate.actor
                        && teammate.actor.HandsController?.HudId() == __instance.HudId()
                    )
                    {
                        TrackEvent(teammate.actor, true);
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }

    sealed class TeamFire : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(Player), "OnMakingShot");

        [HarmonyPostfix]
        static void Postfix(Player __instance)
        {
            if (!Plugin.MainThread || friends.Count == 0)
            {
                return;
            }
            try
            {
                TrackEvent(__instance, true);
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }

    sealed class BaseShot : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                typeof(Player),
                "ApplyShot",
                new[]
                {
                    typeof(DamageInfo),
                    typeof(EBodyPart),
                    typeof(EBodyPartColliderType),
                    typeof(EArmorPlateCollider),
                    typeof(ShotId),
                }
            );

        [HarmonyPostfix]
        static void Postfix(
            Player __instance,
            DamageInfo __0,
            EBodyPart __1,
            PlayerHitInfo __result,
            ShotId __4
        )
        {
            if (!Plugin.MainThread)
            {
                return;
            }
            try
            {
                RecordShot(__instance, __0, __1, __result, __4);
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }

    sealed class BaseDamage : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                typeof(Player),
                "ApplyDamageInfo",
                new[]
                {
                    typeof(DamageInfo),
                    typeof(EBodyPart),
                    typeof(EBodyPartColliderType),
                    typeof(float),
                }
            );

        [HarmonyPostfix]
        static void Postfix(Player __instance, DamageInfo __0, EBodyPart __1)
        {
            if (!Plugin.MainThread)
            {
                return;
            }
            try
            {
                RecordDamage(__instance, __0, __1);
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }

    sealed class FikaShot : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                Type.GetType("Fika.Core.Main.Players.FikaPlayer, Fika.Core", true),
                "ApplyShot",
                new[]
                {
                    typeof(DamageInfo),
                    typeof(EBodyPart),
                    typeof(EBodyPartColliderType),
                    typeof(EArmorPlateCollider),
                    typeof(ShotId),
                }
            );

        [HarmonyPostfix]
        static void Postfix(
            Player __instance,
            DamageInfo __0,
            EBodyPart __1,
            PlayerHitInfo __result,
            ShotId __4
        )
        {
            if (!Plugin.MainThread)
            {
                return;
            }
            try
            {
                RecordShot(__instance, __0, __1, __result, __4);
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }

    sealed class FikaDamage : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                Type.GetType("Fika.Core.Main.Players.FikaPlayer, Fika.Core", true),
                "ApplyDamageInfo",
                new[]
                {
                    typeof(DamageInfo),
                    typeof(EBodyPart),
                    typeof(EBodyPartColliderType),
                    typeof(float),
                }
            );

        [HarmonyPostfix]
        static void Postfix(Player __instance, DamageInfo __0, EBodyPart __1)
        {
            if (!Plugin.MainThread)
            {
                return;
            }
            try
            {
                RecordDamage(__instance, __0, __1);
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }

    // Fika supplies the fatal body part separately from the local shot callbacks.
    sealed class ObservedDeathPart : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                Type.GetType("Fika.Core.Main.Players.ObservedPlayer, Fika.Core", true),
                "SetAggressorData"
            );

        [HarmonyPostfix]
        static void Postfix(Player __instance, EBodyPart __1)
        {
            if (!Plugin.MainThread)
                return;
            try
            {
                if (__instance.LastAggressor?.IsYourPlayer == true)
                    syncedDeath = (__instance.ProfileId, __1, Time.unscaledTime);
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }

    static MethodInfo clientShotMethod;

    // Fika dispatches client shots directly, bypassing both ApplyShot overrides.
    sealed class ObservedClientShot : LegacyHook
    {
        static bool logged;

        protected override MethodBase GetTargetMethod() => clientShotMethod;

        [HarmonyPostfix]
        static void Postfix(
            Player __instance,
            DamageInfo __0,
            EBodyPart __1,
            PlayerHitInfo __result,
            ShotId __4
        )
        {
            if (!Plugin.MainThread || __result == null)
                return;
            try
            {
                RecordShot(__instance, __0, __1, __result, __4);
                if (!logged)
                {
                    logged = true;
                    bool mine = local != null && __0.Player?.iPlayer?.ProfileId == local;
                    bool bot = __instance.IsAI || IsObservedBot(__instance);
                    Debug.Log($"[Resonance HUD] ApplyClientShot local={mine} bot={bot}");
                }
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }

    sealed class ObservedShot : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                Type.GetType("Fika.Core.Main.Players.ObservedPlayer, Fika.Core", true),
                "ApplyShot",
                new[]
                {
                    typeof(DamageInfo),
                    typeof(EBodyPart),
                    typeof(EBodyPartColliderType),
                    typeof(EArmorPlateCollider),
                    typeof(ShotId),
                }
            );

        [HarmonyPostfix]
        static void Postfix(
            Player __instance,
            DamageInfo __0,
            EBodyPart __1,
            PlayerHitInfo __result,
            ShotId __4
        )
        {
            if (!Plugin.MainThread)
            {
                return;
            }
            try
            {
                RecordShot(__instance, __0, __1, __result, __4);
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }

    sealed class ObservedDamage : LegacyHook
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(
                Type.GetType("Fika.Core.Main.Players.ObservedPlayer, Fika.Core", true),
                "ApplyDamageInfo",
                new[]
                {
                    typeof(DamageInfo),
                    typeof(EBodyPart),
                    typeof(EBodyPartColliderType),
                    typeof(float),
                }
            );

        [HarmonyPostfix]
        static void Postfix(Player __instance, DamageInfo __0, EBodyPart __1)
        {
            if (!Plugin.MainThread)
            {
                return;
            }
            try
            {
                RecordDamage(__instance, __0, __1);
            }
            catch (Exception e)
            {
                Plugin.Warn(e);
            }
        }
    }
}
