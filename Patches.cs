using System;
using System.Reflection;
using EFT;
using EFT.UI;
using EFT.InventoryLogic;
using EFT.Ballistics;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
namespace ResonanceHUD;
static partial class Hud {
 static readonly System.Collections.Generic.List<ModulePatch> activeHooks=new();
 static void Install<T>() where T:ModulePatch,new(){
  try{var hook=new T();hook.Enable();activeHooks.Add(hook);}
  catch(Exception e){Debug.LogWarning("[Resonance HUD] "+typeof(T).Name+" "+e.Message);}
 }
 static void Uninstall(){
  foreach(var hook in activeHooks)try{hook.Disable();}catch(Exception e){Plugin.Warn(e);}
  activeHooks.Clear();patched=false;
 }
 static void Patch(){
  patched=true;
  Install<Trigger>();Install<Zero>();Install<FirePanel>();Install<Message>();Install<Optic>();Install<ArmorHook>();Install<KillHook>();
  var fika=Type.GetType("Fika.Core.Main.Players.FikaPlayer, Fika.Core",false);
  Install<BaseShot>();Install<BaseDamage>();
  if(fika!=null){Install<FikaShot>();Install<FikaDamage>();Install<ObservedShot>();Install<ObservedDamage>();}
 }
 sealed class Trigger:ModulePatch {
  protected override MethodBase GetTargetMethod()=>AccessTools.DeclaredMethod(typeof(Player.FirearmController),"SetTriggerPressed",new[]{typeof(bool)});
  [PatchPrefix] static void Prefix(Player.FirearmController __instance,bool __0){
   if(!Plugin.MainThread)return;
   try{TriggerEdge(__instance,__0);}catch(Exception e){Plugin.Warn(e);}
  }
 }
 sealed class Zero:ModulePatch {
  protected override MethodBase GetTargetMethod()=>AccessTools.DeclaredMethod(typeof(GamePlayerOwner),"OnShowAmmoCountZeroingPanel",new[]{typeof(string)});
  // Suppress the native notification only when our HUD replaces it. Fail open.
  [PatchPrefix] static bool Prefix(GamePlayerOwner __instance){
   if(!Plugin.MainThread)return true;
   try{return AllowZeroMessage(__instance);}catch(Exception e){Plugin.Warn(e);return true;}
  }
 }
 sealed class FirePanel:ModulePatch {
  protected override MethodBase GetTargetMethod()=>AccessTools.DeclaredMethod(typeof(AmmoCountPanel),"ShowFireMode",new[]{typeof(Weapon.EFireMode)});
  // Suppress the native notification only when our HUD replaces it. Fail open.
  [PatchPrefix] static bool Prefix(){
   if(!Plugin.MainThread)return true;
   try{return AllowAmmoPanel();}catch(Exception e){Plugin.Warn(e);return true;}
  }
 }
 sealed class Message:ModulePatch {
  protected override MethodBase GetTargetMethod()=>AccessTools.DeclaredMethod(typeof(AmmoCountPanel),"Show",new[]{typeof(string),typeof(string)});
  // Suppress the native notification only when our HUD replaces it. Fail open.
  [PatchPrefix] static bool Prefix(string __0){
   if(!Plugin.MainThread)return true;
   try{return AllowAmmoMessage(__0);}catch(Exception e){Plugin.Warn(e);return true;}
  }
 }
 sealed class Optic:ModulePatch {
  protected override MethodBase GetTargetMethod()=>AccessTools.DeclaredMethod(typeof(AnimatedTextPanel),"Show",new[]{typeof(string)});
  // Suppress the native notification only when our HUD replaces it. Fail open.
  [PatchPrefix] static bool Prefix(AnimatedTextPanel __instance,string __0){
   if(!Plugin.MainThread)return true;
   try{return AllowOpticNumber(__instance,__0);}catch(Exception e){Plugin.Warn(e);return true;}
  }
 }
 sealed class ArmorHook:ModulePatch {
  protected override MethodBase GetTargetMethod()=>AccessTools.DeclaredMethod(typeof(ArmorComponent),"ApplyDamage");
  [PatchPrefix] static void Prefix(ArmorComponent __instance,out bool __state){
   __state=default;if(!Plugin.MainThread)return;
   try{ArmorBefore(__instance,out __state);}catch(Exception e){Plugin.Warn(e);}
  }
  [PatchPostfix] static void Postfix(ArmorComponent __instance,ref DamageInfo __0,bool __state){
   if(!Plugin.MainThread)return;
   try{ArmorAfter(__instance,ref __0,__state);}catch(Exception e){Plugin.Warn(e);}
  }
 }
 sealed class KillHook:ModulePatch {
  protected override MethodBase GetTargetMethod()=>AccessTools.DeclaredMethod(typeof(BaseStatisticsManager),"OnEnemyKill");
  [PatchPrefix] static void Prefix(BaseStatisticsManager __instance,DamageInfo __0,out KillSample __state){
   __state=default;if(!Plugin.MainThread)return;
   try{BeforeKill(__instance,__0,out __state);}catch(Exception e){Plugin.Warn(e);}
  }
  [PatchPostfix] static void Postfix(BaseStatisticsManager __instance,KillSample __state){
   if(!Plugin.MainThread)return;
   try{AfterKill(__instance,__state);}catch(Exception e){Plugin.Warn(e);}
  }
 }
 sealed class BaseShot:ModulePatch {
  protected override MethodBase GetTargetMethod()=>AccessTools.DeclaredMethod(typeof(Player),"ApplyShot",new[]{typeof(DamageInfo),typeof(EBodyPart),typeof(EBodyPartColliderType),typeof(EArmorPlateCollider),typeof(ShotId)});
  [PatchPostfix] static void Postfix(Player __instance,DamageInfo __0,EBodyPart __1,PlayerHitInfo __result){
   if(!Plugin.MainThread)return;
   try{Shot(__instance,__0,__1,__result);}catch(Exception e){Plugin.Warn(e);}
  }
 }
 sealed class BaseDamage:ModulePatch {
  protected override MethodBase GetTargetMethod()=>AccessTools.DeclaredMethod(typeof(Player),"ApplyDamageInfo",new[]{typeof(DamageInfo),typeof(EBodyPart),typeof(EBodyPartColliderType),typeof(float)});
  [PatchPostfix] static void Postfix(Player __instance,DamageInfo __0,EBodyPart __1){
   if(!Plugin.MainThread)return;
   try{Damage(__instance,__0,__1);}catch(Exception e){Plugin.Warn(e);}
  }
 }
 sealed class FikaShot:ModulePatch {
  protected override MethodBase GetTargetMethod()=>AccessTools.DeclaredMethod(Type.GetType("Fika.Core.Main.Players.FikaPlayer, Fika.Core",true),"ApplyShot",new[]{typeof(DamageInfo),typeof(EBodyPart),typeof(EBodyPartColliderType),typeof(EArmorPlateCollider),typeof(ShotId)});
  [PatchPostfix] static void Postfix(Player __instance,DamageInfo __0,EBodyPart __1,PlayerHitInfo __result){
   if(!Plugin.MainThread)return;
   try{Shot(__instance,__0,__1,__result);}catch(Exception e){Plugin.Warn(e);}
  }
 }
 sealed class FikaDamage:ModulePatch {
  protected override MethodBase GetTargetMethod()=>AccessTools.DeclaredMethod(Type.GetType("Fika.Core.Main.Players.FikaPlayer, Fika.Core",true),"ApplyDamageInfo",new[]{typeof(DamageInfo),typeof(EBodyPart),typeof(EBodyPartColliderType),typeof(float)});
  [PatchPostfix] static void Postfix(Player __instance,DamageInfo __0,EBodyPart __1){
   if(!Plugin.MainThread)return;
   try{Damage(__instance,__0,__1);}catch(Exception e){Plugin.Warn(e);}
  }
 }
 sealed class ObservedShot:ModulePatch {
  protected override MethodBase GetTargetMethod()=>AccessTools.DeclaredMethod(Type.GetType("Fika.Core.Main.Players.ObservedPlayer, Fika.Core",true),"ApplyShot",new[]{typeof(DamageInfo),typeof(EBodyPart),typeof(EBodyPartColliderType),typeof(EArmorPlateCollider),typeof(ShotId)});
  [PatchPostfix] static void Postfix(Player __instance,DamageInfo __0,EBodyPart __1,PlayerHitInfo __result){
   if(!Plugin.MainThread)return;
   try{Shot(__instance,__0,__1,__result);}catch(Exception e){Plugin.Warn(e);}
  }
 }
 sealed class ObservedDamage:ModulePatch {
  protected override MethodBase GetTargetMethod()=>AccessTools.DeclaredMethod(Type.GetType("Fika.Core.Main.Players.ObservedPlayer, Fika.Core",true),"ApplyDamageInfo",new[]{typeof(DamageInfo),typeof(EBodyPart),typeof(EBodyPartColliderType),typeof(float)});
  [PatchPostfix] static void Postfix(Player __instance,DamageInfo __0,EBodyPart __1){
   if(!Plugin.MainThread)return;
   try{Damage(__instance,__0,__1);}catch(Exception e){Plugin.Warn(e);}
  }
 }
}
