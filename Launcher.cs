using System;
using System.Collections.Generic;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using UnityEngine;
using static ResonanceHUD.Plugin;
namespace ResonanceHUD;
public static partial class HudRules {
 public static int StepN(int old,int current,int n)=>(current-old+n+n/2)%n-n/2;
 public static bool IsHull(string c)=>c is "12 GA" or "20 GA" or "23×75" or "26×75";
 public static int Step6(int old,int current)=>StepN(old,current,6);
 public static int VisibleCells(int capacity)=>capacity>20?0:Math.Max(0,capacity);
 public static int Loaded6(int mask){
  int n=0;for(int i=0;i<6;i++)n+=(mask>>i)&1;return n;
 }
 public static int TubeState(int live,int used,int index)=>((live>>index)&1)!=0?1:((used>>index)&1)!=0?2:0;

}
static partial class Hud {
 enum Feed { Magazine,Fixed,Hybrid,Barrel,Cylinder,Disposable,Signal }
 static Feed feed;
 static bool classified;
 static readonly string[] summaries=new string[2];
 static IntPtr feedMag;
 static string leftBarrel,rightBarrel;
 static Feed DetectFeed(Weapon w,Magazine m){
  if(activeGun==w.Pointer&&feedMag==(m?.Pointer??IntPtr.Zero)&&classified)return feed;
  try{
   if(m?.TryCast<CylinderMagazine>()!=null)return Feed.Cylinder;
   if(w.Template.ReloadMode==Weapon.EReloadMode.OnlyBarrel){
    if(w.TryCast<RocketLauncher>()!=null)return Feed.Disposable;
    return w.Chambers?.Length>0?Feed.Barrel:Feed.Signal;
   }
   if(m==null)return Feed.Magazine;
   if(m.ReloadMagType==Weapon.EReloadMode.InternalMagazine)return Feed.Fixed;
   if(w.Template.ReloadMode==Weapon.EReloadMode.InternalMagazine||w.SupportsInternalReload||w.ReloadMode==Weapon.EReloadMode.ExternalMagazineWithInternalReloadSupport)return Feed.Hybrid;
  }catch(Exception e){WarnMotion(e);}
  return Feed.Magazine;
 }
 static int tubes,liveBits,usedBits,camora=-1;
 static float startTurn,targetTurn,turnedAt,nextShells;
 static IntPtr drum;
 static readonly List<(string key,string label,int n)> shells=new();
 static readonly HashSet<string> shellIds=new();
 static readonly Texture2D[] discs=new Texture2D[3];
 static string moreShells;
 static void ForgetLauncher(){
  classified=false;feed=Feed.Magazine;feedMag=IntPtr.Zero;leftBarrel=rightBarrel=null;
  tubes=liveBits=usedBits=0;camora=-1;drum=IntPtr.Zero;nextShells=0;
  shells.Clear();shellIds.Clear();moreShells=null;
 }
 static float Turn()=>Mathf.Lerp(startTurn,targetTurn,HudRules.EaseTurn((Time.unscaledTime-turnedAt)/.17f));
 static void ScanShells(Player p,Weapon item){
  nextShells=now+.4f;shells.Clear();shellIds.Clear();moreShells=null;
  try{
   var choices=AmmoSelector.FindAmmoForWeapon(p.InventoryController,item);
   void Include(Ammo a){
    if(a==null||a.IsUsed||!shellIds.Add(a.Id.ToString()))return;
    string key=a.StringTemplateId;
    int i=0;while(i<shells.Count&&shells[i].key!=key)i++;
    int n=Math.Max(1,a.StackObjectsCount);
    if(i==shells.Count)shells.Add((key,i<2?DisplayName(a,"—"):"",n));
    else shells[i]=(key,shells[i].label,shells[i].n+n);
   }
   if(choices!=null)foreach(var option in choices)Include(option?.TryCast<Ammo>());
   if(shells.Count==0&&p.Inventory?.Equipment is {} gear){
    var box=item.GetCurrentMagazine()?.Cartridges;
    var chambers=item.Chambers;
    foreach(var root in gear.Slots){
     if(root.ID is not ("TacticalVest" or "Pockets"))continue;
     var grids=root.ContainedItem?.TryCast<CompoundItem>()?.Grids;
     if(grids==null)continue;
     foreach(var grid in grids)foreach(var obj in grid.Items){
      var a=obj?.TryCast<Ammo>();
      if(a!=null&&(box?.CheckCompatibility(a)==true||(chambers?.Length>0&&chambers[0].CheckCompatibility(a))))Include(a);
     }
    }
   }
   for(int j=0;j<Math.Min(2,shells.Count);j++){
    var b=shells[j];var name=b.label;
    if(name.Length>6)name=name.Substring(0,5)+"…";
    summaries[j]=name+" "+ShellCount(b.n);
   }
   if(shells.Count>2)moreShells="+"+HudRules.CountText(shells.Count-2);
  }catch(Exception e){shells.Clear();WarnMotion(e);}
 }
 static void ReadLauncher(Player p,Weapon item,Magazine mag,int count){
  int live=0,spent=0,index=0;
  Ammo current=null;
  var cylinder=mag?.TryCast<CylinderMagazine>();
  var ptr=mag?.Pointer??item.Pointer;
  if(count<1||count>6){ForgetLauncher();return;}
  if(cylinder!=null){
   index=cylinder.CurrentCamoraIndex;
   if((uint)index>=count){ForgetLauncher();return;}
  }
  var cases=item.ShellsInChambers;
  var slots=cylinder?.Camoras??item.Chambers;
  for(int i=0;i<count;i++){
   var shell=slots[i]?.ContainedItem?.TryCast<Ammo>();
   if(shell==null&&cylinder!=null)shell=cylinder.GetAmmoByCamoraIndex(i);
   bool used=shell?.IsUsed??(cases!=null&&i<cases.Length&&cases[i]!=null);
   if(used)spent|=1<<i;
   else if(shell!=null){live|=1<<i;if(i==index)current=shell;}
   if(count==2&&cylinder==null){
    var label=used?"SPENT":DisplayName(shell,"EMPTY");
    if(i==0)leftBarrel="L   "+label;else rightBarrel="R   "+label;
   }
  }
  if(liveBits!=live)nextShells=0;
  if(drum!=ptr||camora<0){
   startTurn=targetTurn=index;nextShells=0;drum=ptr;
  }else if(index!=camora){
   startTurn=Turn();targetTurn+=HudRules.StepN(camora,index,count);turnedAt=now;
  }
  camora=index;tubes=count;liveBits=live;usedBits=spent;
  capacity=count;rounds=HudRules.Loaded6(live);liveMagazine=null;chamberBonus=false;
  emptyAmmo=rounds==0;ammo=DisplayName(current,emptyAmmo?"EMPTY":"—");
  if(feed!=Feed.Disposable&&now>=nextShells)ScanShells(p,item);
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
 static readonly Texture2D[] cartridges=new Texture2D[4];
 static Texture2D Cartridge(bool rifle,bool hollow){
  int k=(rifle?2:0)+(hollow?1:0);
  if(cartridges[k])return cartridges[k];
  const int w=48,h=112;
  var data=new Color32[w*h];
  static float Radius(int y,bool pointed)=>y<2||y>109?0:y<9?23:y<12?0:!pointed?19:y<64?17:y<73?17-(y-64):y<88?8:(110-y)*.36f;
  for(int y=0;y<h;y++)for(int x=0;x<w;x++){
   float d=Math.Abs(x-23.5f),r=Radius(y,rifle);
   bool solid=d<r&&(!hollow||d+4>=r||d>=Radius(y-4,rifle)||d>=Radius(y+4,rifle));
   data[y*w+x]=new Color32(255,255,255,solid?(byte)255:(byte)0);
  }
  return cartridges[k]=UploadIcon(w,h,data);
 }
 static int BarrelTint(int i)=>HudRules.TubeState(liveBits,usedBits,i) switch{1=>Tint(Shade.Ammo,0xb5fff3),2=>Tint(Shade.Empty,0xff6552),_=>0xa5afb5};
 static void DrawLauncher(){
  var saved=GUI.color;
  try{
   bool grenade=caliber.StartsWith("40",StringComparison.Ordinal);
   bool pointed=!HudRules.IsHull(caliber);
   Texture2D Shape(bool hollow){
    if(!grenade)return Cartridge(pointed,hollow);
    ShellMask();return hollow?shellOutline:shellMask;
   }
   if(feed==Feed.Disposable)return;
   bool line=feed==Feed.Fixed||feed==Feed.Hybrid&&reserves.Count==0;
   if(line){
    int n=HudRules.VisibleCells(capacity);
    if(n==0&&capacity>0){
     Box(164,94,180,6,White,.22f);
     Box(164,94,180*HudRules.Ratio(rounds,capacity),6,Tint(Shade.Mag,White),1);
    }
    float step=Math.Min(22,180f/Math.Max(1,n)),width=Math.Min(step-1,12);
    for(int i=0;i<n;i++){
     GUI.color=i<rounds?Ink(Shade.Mag,Color.white):new Color(.58f,.64f,.69f,.86f);
     GUI.DrawTexture(new Rect(344-step*(n-i-.5f)-width/2,84,width,25),Shape(i>=rounds));
    }
   }else if(feed==Feed.Hybrid){
    var matrix=GUI.matrix;
    GUI.BeginGroup(new Rect(HudRules.ReserveStart,81,344-HudRules.ReserveStart,42));
    try{
     GUIUtility.ScaleAroundPivot(new Vector2(.72f,.68f),Vector2.zero);
     DrawReserves((340-HudRules.ReserveStart)/.72f,0);
    }finally{GUI.matrix=matrix;GUI.EndGroup();}
   }else if(feed==Feed.Barrel){
    for(int i=0;i<tubes;i++){
     int state=HudRules.TubeState(liveBits,usedBits,i);
     GUI.color=state==1?Ink(Shade.Rounds,Color.white):state==2?Ink(Shade.Empty,new Color(1,.38f,.32f)):new Color(.57f,.64f,.68f);
     GUI.DrawTexture(new Rect(tubes==1?197:190+i*18,26,tubes==1?21:15,35),Shape(state!=1));
    }
   }else{
    float turn=Turn();
    for(int i=0;i<tubes;i++){
     int state=HudRules.TubeState(liveBits,usedBits,i);
     float a=(i-turn)*2*Mathf.PI/tubes;
     GUI.color=state==1?Ink(Shade.Rounds,Color.white):state==2?Ink(Shade.Empty,new Color(1,.38f,.32f)):new Color(.57f,.64f,.68f);
     GUI.DrawTexture(new Rect(202+Mathf.Sin(a)*16,39-Mathf.Cos(a)*16,11,11),Disc(state));
    }
    GUI.color=Ink(Shade.Rail,new Color(.45f,1,.89f));GUI.DrawTexture(new Rect(200,21,15,15),Disc(0));
   }
   bool compact=line||feed==Feed.Hybrid;
   for(int i=0;i<Math.Min(2,shells.Count);i++){
    var b=shells[i];float x=164+i*74;
    if(compact){
     Readout(x,line?114:122,72,summaries[i],13,Tint(Shade.Mag,White),1,true,TextAnchor.MiddleCenter);
    }else{
     GUI.color=Ink(Shade.Mag,Color.white);GUI.DrawTexture(new Rect(x,97,15,24),Shape(false));
     Readout(x+17,85,54,b.label,13,Tint(Shade.Mag,White));
     Readout(x+17,107,54,ShellCount(b.n),14,Tint(Shade.Mag,White));
    }
   }
   if(moreShells!=null)Readout(312,compact?(line?114:122):95,32,moreShells,14,Tint(Shade.Mag,White));
  }finally{GUI.color=saved;}
 }
}
