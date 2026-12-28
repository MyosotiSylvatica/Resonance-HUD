using System;
using System.Collections.Generic;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using UnityEngine;
using static ResonanceHUD.Plugin;
namespace ResonanceHUD;
public static partial class HudRules {
 public static int Step6(int old,int current)=>(current-old+9)%6-3;
 public static int Loaded6(int mask){
  int n=0;for(int i=0;i<6;i++)n+=(mask>>i)&1;return n;
 }
 public static int TubeState(int live,int used,int index)=>((live>>index)&1)!=0?1:((used>>index)&1)!=0?2:0;
 public static int LauncherCapacity(string id)=>id switch{"5e81ebcd8e146c7080625e15"=>1,"6275303a9f372d6ea97f9ec7"=>6,_=>0};
}
static partial class Hud {
 static int tubes,liveBits,usedBits,camora=-1;
 static float startTurn,targetTurn,turnedAt,nextShells;
 static IntPtr drum;
 static readonly List<(string key,string label,int n)> shells=new();
 static readonly HashSet<string> shellIds=new();
 static readonly Texture2D[] discs=new Texture2D[3];
 static string moreShells;
 static void ForgetLauncher(){
  tubes=liveBits=usedBits=0;camora=-1;drum=IntPtr.Zero;nextShells=0;
  shells.Clear();shellIds.Clear();moreShells=null;
 }
 static float Turn()=>Mathf.Lerp(startTurn,targetTurn,HudRules.EaseTurn((Time.unscaledTime-turnedAt)/.17f));
 static void ScanShells(Player p,Weapon item){
  nextShells=now+.4f;shells.Clear();shellIds.Clear();moreShells=null;
  try{
   var choices=AmmoSelector.FindAmmoForWeapon(p.InventoryController,item);
   if(choices==null)return;
   foreach(var option in choices){
    var a=option?.TryCast<Ammo>();
    if(a==null||a.IsUsed||!shellIds.Add(a.Id.ToString()))continue;
    string key=a.StringTemplateId;
    int i=0;while(i<shells.Count&&shells[i].key!=key)i++;
    int n=Math.Max(1,a.StackObjectsCount);
    if(i==shells.Count)shells.Add((key,i<2?DisplayName(a,"40mm"):"",n));
    else shells[i]=(key,shells[i].label,shells[i].n+n);
   }
   if(shells.Count>2)moreShells="+"+HudRules.CountText(shells.Count-2);
  }catch(Exception e){shells.Clear();WarnMotion(e);}
 }
 static void ReadLauncher(Player p,Weapon item,Magazine mag,int count){
  int live=0,spent=0,index=0;
  Ammo current=null;
  var cylinder=mag?.TryCast<CylinderMagazine>();
  var ptr=mag?.Pointer??item.Pointer;
  if(count==6&&cylinder==null){
   // Some builds expose an ordinary magazine. Never invent physical chamber positions.
   ForgetLauncher();chamberBonus=false;capacity=6;return;
  }
  if(count==6){
   index=cylinder.CurrentCamoraIndex;
   if((uint)index>=6){ForgetLauncher();return;}
  }
  var cases=item.ShellsInChambers;
  var slots=cylinder?.Camoras;
  for(int i=0;i<count;i++){
   var shell=count==1?item.FirstLoadedChamberSlot?.ContainedItem?.TryCast<Ammo>():(slots!=null&&i<slots.Length?slots[i]?.ContainedItem?.TryCast<Ammo>():cylinder.GetAmmoByCamoraIndex(i));
   if(shell==null){if(cases!=null&&i<cases.Length&&cases[i]!=null)spent|=1<<i;continue;}
   if(shell.IsUsed)spent|=1<<i;
   else{live|=1<<i;if(i==index)current=shell;}
  }
  if(liveBits!=live)nextShells=0;
  if(drum!=ptr||camora<0){
   startTurn=targetTurn=index;nextShells=0;drum=ptr;
  }else if(index!=camora){
   startTurn=Turn();targetTurn+=HudRules.Step6(camora,index);turnedAt=now;
  }
  camora=index;tubes=count;liveBits=live;usedBits=spent;
  capacity=count;rounds=HudRules.Loaded6(live);liveMagazine=null;chamberBonus=false;
  emptyAmmo=rounds==0;caliber="40×46";ammo=DisplayName(current,emptyAmmo?"EMPTY":"—");
  if(now>=nextShells)ScanShells(p,item);
 }
 static Texture2D Disc(int state){
  if(discs[state])return discs[state];
  const int size=64;var data=new Color32[size*size];
  for(int y=0;y<size;y++)for(int x=0;x<size;x++){
   float u=x-31.5f,v=y-31.5f,d=Mathf.Sqrt(u*u+v*v);
   bool ink=state==1?d<30&&(d>11||d<5):d<30&&(d>24||state==2&&Math.Abs(u-v)<3&&d<19);
   data[y*size+x]=new Color32(255,255,255,ink?(byte)255:(byte)0);
  }
  return discs[state]=UploadIcon(size,size,data);
 }
 static readonly string[] countLabels=new string[256];
 static string ShellCount(int n)=>(uint)n<256?(countLabels[n]??="×"+HudRules.CountText(n)):"×"+HudRules.CountText(n);
 static void DrawLauncher(){
  var saved=GUI.color;
  try{
   ShellMask();
   if(tubes==1){
    GUI.color=Ink(emptyAmmo?Shade.Empty:Shade.Rounds,emptyAmmo?new Color(1,.38f,.32f):Color.white);
    GUI.DrawTexture(new Rect(196,26,23,35),emptyAmmo?shellOutline:shellMask);
   }else{
    float turn=Turn();
    for(int i=0;i<6;i++){
     int state=HudRules.TubeState(liveBits,usedBits,i);
     float a=(i-turn)*Mathf.PI/3;
     GUI.color=state==1?Ink(Shade.Rounds,Color.white):state==2?Ink(Shade.Empty,new Color(1,.38f,.32f)):new Color(.57f,.64f,.68f);
     GUI.DrawTexture(new Rect(202+Mathf.Sin(a)*16,39-Mathf.Cos(a)*16,11,11),Disc(state));
    }
    GUI.color=Ink(Shade.Rail,new Color(.45f,1,.89f));GUI.DrawTexture(new Rect(200,21,15,15),Disc(0));
   }
   for(int i=0;i<Math.Min(2,shells.Count);i++){
    var b=shells[i];float x=164+i*73;
    GUI.color=Ink(Shade.Mag,Color.white);GUI.DrawTexture(new Rect(x,97,15,24),shellMask);
    Readout(x+17,85,54,b.label,13,Tint(Shade.Mag,White));
    Readout(x+17,107,54,ShellCount(b.n),14,Tint(Shade.Mag,White));
   }
   if(moreShells!=null)Readout(310,95,34,moreShells,15,Tint(Shade.Mag,White));
  }finally{GUI.color=saved;}
 }
}
