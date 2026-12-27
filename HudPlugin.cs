using System;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using Comfort.Common;
using EFT;
using EFT.UI;
using EFT.Counters;
using EFT.Ballistics;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]
namespace ResonanceHUD;
public enum Reticle { Original, Black, Cross, Open, Ring, Cyan }
public enum HitStyle { Classic, Alternative }
public enum VitalStyle { Standard, Compact, Icons }
public sealed class ConfigurationManagerAttributes {
 public Action<ConfigEntryBase> CustomDrawer;
 public bool? Browsable,HideDefaultButton,HideSettingName;
}
public enum HudMode { Full, Compact, Vanilla }
[BepInPlugin("resonance.standalone.hud","Echo-ResonanceHUD","1.0.0")]
public sealed partial class Plugin:BasePlugin {
 internal static ConfigEntry<Reticle> reticle;
 internal static ConfigEntry<HitStyle> hitStyle;
 internal static ConfigEntry<HudMode> mode;
 internal static ConfigEntry<bool> hitAudio,hideNativeAmmo,hits,armor,weapon,team,compass,aim,markers,outlines;
 internal static ConfigEntry<int> hitSize,hitX,hitY,killSize,killX,killY;
 internal static ConfigEntry<int> volume,alpha,left,bottom,vitalX,vitalY;
 internal static ConfigEntry<VitalStyle> vitalStyle;
 internal static ConfigEntry<bool> fullVitals;
 static bool expanded;
 public override void Load(){
  ConfigEntry<int> Position(string name,int min,int max)=>Config.Bind("01 HUD",name,0,new ConfigDescription(name,new AcceptableValueRange<int>(min,max),new ConfigurationManagerAttributes{Browsable=false}));
  ConfigEntry<int> Size(string name)=>Config.Bind("01 HUD",name,100,new ConfigDescription(name,new AcceptableValueRange<int>(50,200),new ConfigurationManagerAttributes{Browsable=false}));
  hitSize=Size("Hit scale");hitX=Position("Hit X",-160,160);hitY=Position("Hit Y",-160,160);
  killSize=Size("Kill scale");killX=Position("Kill X",-560,560);killY=Position("Kill Y",-440,220);
  vitalX=Position("Vitals X",-185,1200);
  vitalY=Position("Vitals Y",-580,100);
  fullVitals=Config.Bind("01 HUD","Always fill vital icons",false,new ConfigDescription("固定填满图标，数值仍实时更新 / Always fill icons, keep live values",null,new ConfigurationManagerAttributes{Browsable=false}));
  language=Config.Bind("01 HUD","Language",0,new ConfigDescription("EN / 中文 / RU",new AcceptableValueRange<int>(0,2),new ConfigurationManagerAttributes{Browsable=false}));
  vitalStyle=Config.Bind("01 HUD","Vitals style",VitalStyle.Standard,new ConfigDescription("Open HUD settings / 打开设置 / Настройки HUD",null,new ConfigurationManagerAttributes{CustomDrawer=DrawStyles,HideDefaultButton=true,HideSettingName=true}));
  mode=Config.Bind("01 HUD","Mode",HudMode.Full,new ConfigDescription("Full 自动避让原版姿态栏 / Compact 精简 / Vanilla 原版",null,new ConfigurationManagerAttributes{Browsable=false}));
  alpha=Config.Bind("01 HUD","Opacity",40,new ConfigDescription("背景不透明度 %",new AcceptableValueRange<int>(0,100),new ConfigurationManagerAttributes{Browsable=false}));
  left=Config.Bind("01 HUD","Left",20,new ConfigDescription("左边距",new AcceptableValueRange<int>(0,300),new ConfigurationManagerAttributes{Browsable=false}));
  bottom=Config.Bind("01 HUD","Bottom",18,new ConfigDescription("底部边距",new AcceptableValueRange<int>(0,160),new ConfigurationManagerAttributes{Browsable=false}));
  hitStyle=Config.Bind("02 Modules","Hit marker style",HitStyle.Classic,new ConfigDescription("命中反馈样式 / Hit marker style",null,new ConfigurationManagerAttributes{Browsable=false}));
  hitAudio=Config.Bind("02 Modules","Hit sounds",true,new ConfigDescription("命中音效 / Hit sounds",null,new ConfigurationManagerAttributes{Browsable=false}));
  volume=Config.Bind("02 Modules","Hit volume",36,new ConfigDescription("音效音量 / Hit volume",new AcceptableValueRange<int>(0,100),new ConfigurationManagerAttributes{Browsable=false}));
  hits=Config.Bind("02 Modules","Hit marker",true,new ConfigDescription("本地玩家射中 AI / Local hits on AI",null,new ConfigurationManagerAttributes{Browsable=false}));
  armor=Config.Bind("02 Modules","Armor icons",true,new ConfigDescription("护甲命中和双方破甲图标 / Armor indicators",null,new ConfigurationManagerAttributes{Browsable=false}));
  team=Config.Bind("02 Modules","Squad list",false,new ConfigDescription("Top-left squad list / 左上角队友列表 / Список отряда",null,new ConfigurationManagerAttributes{Browsable=false}));
  hideNativeAmmo=Config.Bind("02 Modules","Hide native ammo panel",true,new ConfigDescription("启用武器 HUD 时隐藏原版归零、射击模式和查弹提示 / Hide native zeroing, mode and ammo",null,new ConfigurationManagerAttributes{Browsable=false}));
  weapon=Config.Bind("02 Modules","Weapon",true,new ConfigDescription("武器 / Weapon",null,new ConfigurationManagerAttributes{Browsable=false}));
  compass=Config.Bind("02 Modules","Compass",true,new ConfigDescription("指南针 / Compass",null,new ConfigurationManagerAttributes{Browsable=false}));
  reticle=Config.Bind("03 Tactical","Reticle",Reticle.Original,new ConfigDescription("准星样式 / Reticle",null,new ConfigurationManagerAttributes{Browsable=false}));
  aim=Config.Bind("03 Tactical","Muzzle dot",true,new ConfigDescription("枪口指向准星，开镜隐藏 / Muzzle ray while hip firing",null,new ConfigurationManagerAttributes{Browsable=false}));
  markers=Config.Bind("03 Tactical","Compass teammates",true,new ConfigDescription("罗盘显示队友方向与距离 / Squad bearings",null,new ConfigurationManagerAttributes{Browsable=false}));
  outlines=Config.Bind("03 Tactical","Team outlines",true,new ConfigDescription("透视同组玩家轮廓 / Friendly silhouettes through walls",null,new ConfigurationManagerAttributes{Browsable=false}));
  AddComponent<Overlay>();
 }
}
public sealed class Overlay(IntPtr ptr):MonoBehaviour(ptr){
 public void Update(){Hud.Tick();Feedback.Tick(this);}
 public void OnGUI(){Hud.Draw();Plugin.Settings();}
 public void OnDestroy()=>Hud.Stop();
}
public static class HudRules{
 // The gameplay camera may render into the lower-left part of a full-size
 // target before upscaling. The outline mask already spans the whole projection.
 public static (float x,float y,float width,float height) Output(
  float x,float y,float w,float h,int width,int height,bool gameplay){
  if(width<=0||height<=0||!(w>0&&h>0))return default;
  float tolerance=1.5f/System.Math.Min(width,height);
  if(gameplay&&System.Math.Abs(x)*width<.5f&&System.Math.Abs(y)*height<.5f&&
     w<1&&h<1&&System.Math.Abs(w-h)<=tolerance)
   return (0,0,width,height);
  return (x*width,(1f-(y+h))*height,w*width,h*height);
 }

 public static bool FreshOutline(int frame,int current,int camera,int active,int w,int h,int screenW,int screenH)
  =>frame>=0&&frame==current&&camera==active&&w==screenW&&h==screenH;
 public static bool InkBounds(byte[] alpha,int w,int h,out int x,out int y,out int width,out int height){
  x=w;y=h;width=height=0;
  int maxX=-1,maxY=-1;
  for(int i=0;i<alpha.Length;i++){
   if(alpha[i]<24)continue;
   int px=i%w,py=i/w;
   x=Math.Min(x,px);y=Math.Min(y,py);
   maxX=Math.Max(maxX,px);maxY=Math.Max(maxY,py);
  }
  if(maxX<0)return false;
  x=Math.Max(0,x-1);y=Math.Max(0,y-1);
  width=Math.Min(w,maxX+2)-x;height=Math.Min(h,maxY+2)-y;
  return true;
 }
 public const int MagStep=40,OverflowWidth=56,PanelWidth=344,ReserveStart=162;
 public static string Caliber(string raw){
  string key=(raw??"").Replace("Caliber","");
  return key switch{
   "556x45NATO"=>"5.56×45","545x39"=>"5.45×39","762x54R"=>"7.62×54R","762x35"=>".300 BLK",
   "1143x23ACP"=>".45 ACP","9x19PARA"=>"9×19","9x18PM" or "9x18PMM" or "9mm_PM"=>"9×18",
   "762x25TT"=>"7.62×25","9x33R"=>".357 MAG","127x33"=>".50 AE","366TKM"=>".366 TKM",
   "68x51"=>"6.8×51","58x42"=>"5.8×42","93x64"=>"9.3×64","86x70"=>"8.6×70","57x28"=>"5.7×28","46x30"=>"4.6×30",
   "784x49"=>"7.84×49","40mmRU"=>"40 mm","12g"=>"12 GA","20g"=>"20 GA",
   _ when key.StartsWith("762x")=>"7.62×"+key.Substring(4),
   _ when key.StartsWith("127x")=>"12.7×"+key.Substring(4),
   _ when key.Contains("x")&&key.Length<=10&&char.IsDigit(key[0])=>key.Replace('x','×'),
   _=>""
  };
 }
 public static bool SuppressZero(bool vanilla,bool weapon,bool hide,bool local,bool active)=>
  !vanilla&&weapon&&hide&&local&&active;
 public static bool DistanceLabel(string value){
  if(string.IsNullOrWhiteSpace(value))return false;
  var raw=value.Trim().TrimEnd('m','M','м','米').Trim();
  return int.TryParse(raw,out int meters)&&meters>0&&meters<=9999;
 }
 public static int ZeroDirection(int previous,int current,bool sameSight)=>
  sameSight&&previous>0&&current>0?Math.Sign(current-previous):0;
 public static float ZeroSlide(float age)=>Open(age/.21f);
 public static string ItemLabel(string key,string localized,string raw,string fallback){
  bool Valid(string v)=>!string.IsNullOrWhiteSpace(v)&&v!=key&&!v.Contains("_")&&!v.EndsWith(" ShortName",StringComparison.Ordinal);
  return Valid(localized)?localized:Valid(raw)?raw:fallback;
 }
 public static int HitKind(bool broken,bool deflected,bool armored,bool penetrated,bool head)=>
  broken?3:deflected?4:armored?(penetrated?2:1):head?5:0;
 public static float MarkerLife(int kind,bool alternative)=>kind>=6?.48f:alternative?.36f:.28f;
 public static float KillX(float w,int dx,float size)=>Math.Clamp(w*.5f+dx,140*size,w-140*size);
 public static float KillY(float h,int dy,float size,bool compass)=>Math.Clamp(h*(718f/1080)+dy,46*size,h-(compass?112:10)-36*size);
 public static int Bearing(int degrees)=>((degrees%360)+360)%360;
 public const float KillLife=2.02f;
 public static int Chain(int prior,float gap)=>gap>=0&&gap<KillLife?prior+1:1;
 public static float Open(float v){float t=1-Math.Clamp(v,0f,1f);return 1-t*t*t;}
 public static bool Skull(float x,float y){
  x=Math.Abs(x);
  if(y< -15||y>14)return false;
  if(y< -6){float t=MathF.Sqrt((y+15)/9);if(x>26*t-12*t*t)return false;}
  else if(y>7){if(x>7-(y-7)/7||y>=10&&x>1&&x<3)return false;}
  else if(y>6){if(x>11-4*(y-6))return false;}
  else if(x>14-Math.Max(0,y-1)*.6f)return false;
  if(y>=2&&y<=7&&x<.4f*(y-2))return false;
  if(y>=-4&&y<=3&&x>=(y< -1?3+(-1-y)*8/3:3+(y+1)/4)&&x<=11-Math.Max(0,y-1))return false;
  return true;
 }
 public const float PreviewGap=.79f;
 public static int PreviewKind(int sample,int step)=>sample==9?(step==1?7:6):sample;
 public static int PreviewStep(int sample,float elapsed)=>sample==9?Math.Clamp((int)(elapsed/PreviewGap),0,2):0;
 public static int Cue(int kind)=>kind>=6?3:kind==3?2:kind==5?1:0;
 public static bool Project(float cx,float cy,float cw,float width,float height,out float x,out float y){
  x=y=0;
  if(!(cw>0&&Math.Abs(cx)<cw&&Math.Abs(cy)<cw))return false;
  x=(1+cx/cw)*.5f*width;y=(1-cy/cw)*.5f*height;
  return true;
 }
 public static float Offset(float heading,float target)=>((target-heading)%360+540)%360-180;
 public static bool ShowShot(string local,string shooter,bool ai,bool self,bool bullet,bool result)=>
  !string.IsNullOrEmpty(local)&&local==shooter&&ai&&!self&&bullet&&result;
 public static bool Squad(string mine,string other,bool ai,bool self)=>
  !ai&&!self&&!string.IsNullOrWhiteSpace(mine)&&mine!="0"&&mine==other;
 public static float Ratio(int current,int max)=>max<=0?0:Math.Clamp((float)current/max,0,1);
}
static partial class Hud{
 static readonly Harmony patches=new("resonance.standalone.hud.shots");
 static bool patched,broken,drawFailed;
 static GameWorld world;
 static Player me;
 static string local;
 static float next,scan,now;
 static bool hitWarning;
 static int hitsLogged;
 static bool reportMarker;
 static RectTransform stance;
 static int hp,max,food,water,rounds,capacity,bearing;
 static string gun="",ammo="",fire="";
 static readonly string[] mates=new string[4];static int count;
 static readonly GUIStyle[] styles=new GUIStyle[32];
 const int White=0xeeeadd,Khaki=0xc4b89b,Olive=0xb3bc94;
 static int maxFood,maxWater;
 static float hpRate,foodRate,waterRate;
 static readonly (int value,int size,string digits,float width)[] vitalWidths=new (int,int,string,float)[3];
 static readonly GUIStyle[] numbers=new GUIStyle[32];
 static Font digitFont;
 static bool fontChecked;
 static GUIStyle NumberStyle(int size){
  if(!fontChecked){
   fontChecked=true;
   try{digitFont=Font.CreateDynamicFontFromOSFont("Segoe UI",28);}
   catch(Exception e){Debug.LogWarning("[Resonance HUD] font "+e.Message);}
  }
  var style=new GUIStyle(GUI.skin.label){fontSize=size,alignment=TextAnchor.MiddleLeft,wordWrap=false,clipping=TextClipping.Clip,padding=new RectOffset(0,0,0,0),fontStyle=size>=21?FontStyle.Bold:FontStyle.Normal};
  if(digitFont)style.font=digitFont;
  return style;
 }
 internal static void Preview(){float step=Plugin.vitalStyle.Value==VitalStyle.Compact?46:58;Vital(0,45,190,394,440,1.2f,0xbde45e);Vital(1,45,190+step,72,100,-3.75f,0xffd47c);Vital(2,45,190+2*step,34,100,-3.16f,0x65d7ff);GUI.color=Color.white;}
 static Sprite nativeUp,nativeDown;
 static float nextArrowLookup;
 static bool arrowError;
 static bool NativeArrow(float x,float y,float size,bool up){
  try{
   if((!nativeUp||!nativeDown)&&Time.unscaledTime>=nextArrowLookup){
    nextArrowLookup=Time.unscaledTime+10;
    foreach(var panel in Resources.FindObjectsOfTypeAll<EFT.UI.Health.BuffableHealthParameterPanel>()){
     if(!panel||!panel._upBuffArrow||!panel._downBuffArrow)continue;
     var a=panel._upBuffArrow.sprite;var b=panel._downBuffArrow.sprite;
     if(!a||!b)continue;
     nativeUp=a;nativeDown=b;
     Debug.Log("[Resonance HUD] native arrows "+a.name+" / "+b.name);break;
    }
   }
   var sprite=up?nativeUp:nativeDown;
   if(!sprite||!sprite.texture)return false;
   var tex=sprite.texture;
   var src=sprite.textureRect;
   if(src.width<=0||src.height<=0)return false;
   float scale=size/Math.Max(src.width,src.height);
   float w=src.width*scale,h=src.height*scale;
   var uv=new Rect(src.x/tex.width,src.y/tex.height,src.width/tex.width,src.height/tex.height);
   if(!up&&nativeUp==nativeDown){uv.y+=uv.height;uv.height=-uv.height;}
   GUI.DrawTextureWithTexCoords(new Rect(x+(size-w)/2,y+(size-h)/2,w,h),tex,uv);
   return true;
  }catch(Exception e){
   nativeUp=nativeDown=null;nextArrowLookup=Time.unscaledTime+15;
   if(!arrowError)Debug.LogWarning("[Resonance HUD] fallback arrows "+e.Message);
   arrowError=true;return false;
  }
 }
 static void Vital(int icon,float x,float y,int value,int limit,float rate,int color){
  var style=Plugin.vitalStyle.Value;
  bool compact=style==VitalStyle.Compact;
  float size=compact?25:32;
  Gauge(icon,x+8,y+(compact?12:14),size,size,Plugin.fullVitals.Value?1f:HudRules.Ratio(value,limit),color);
  if(style==VitalStyle.Icons)return;
  float left=x+(compact?39:48);
  int font=compact?21:27;
  ref var cached=ref vitalWidths[icon];
  bool changed=cached.size!=font||cached.value!=value;
  string digits=changed?value.ToString():cached.digits;
  void Readout(float px,float py,float width,string str,int size,int tint){
   var face=numbers[size]??=NumberStyle(size);
   face.normal.textColor=new Color(0.025f,.06f,.09f,.9f);
   GUI.color=Color.white;
   GUI.Label(new Rect(px+1,py+1,width,size+8),str,face);
   face.normal.textColor=new Color((tint>>16)/255f,(tint>>8&255)/255f,(tint&255)/255f,1);
   GUI.Label(new Rect(px,py,width,size+8),str,face);
  }
  Readout(left,y+(compact?10:12),88,digits,font,color);
  if(changed)cached=(value,font,digits,numbers[font].CalcSize(new GUIContent(digits)).x);
  float right=left+cached.width+3;
  Readout(right,y+(compact?18:24),76,"/"+limit,compact?14:17,0xd5dfe1);
  if(!(Mathf.Abs(rate)>=.005f)||float.IsInfinity(rate))return;
  int tone=rate>0?0x81f6bd:0xff8c7d;
  float arrow=compact?12:15;
  GUI.color=new Color((tone>>16)/255f,(tone>>8&255)/255f,(tone&255)/255f,1);
  if(!NativeArrow(right,y+2,arrow,rate>0))GUI.DrawTexture(new Rect(right,y+2,arrow,arrow),Icon(rate>0?5:6));
  Readout(right+arrow+1,y-2,compact?72:86,Math.Abs(rate).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture),compact?13:16,tone);
 }
 static float nextInventory;
 static IntPtr lastWeapon;
 static bool inventoryWarned;
 static readonly System.Collections.Generic.List<(string id,int n,int cap,Magazine item,NativePicture pic)> reserves=new(),found=new(),previous=new();
 static float motionStart=-10;
 static string inserted;
 static void TrackInventory(){
  if(reserves.Count==found.Count){
   bool same=true;
   for(int i=0;i<reserves.Count;i++){
    int j=0;while(j<found.Count&&found[j].id!=reserves[i].id)j++;
    if(j==found.Count){same=false;break;}
    reserves[i]=found[j];
   }
   if(same)return;
  }
  previous.Clear();previous.AddRange(reserves);
  reserves.Clear();
  foreach(var old in previous){
   for(int j=0;j<found.Count;j++)if(found[j].id==old.id){
    reserves.Add(found[j]);found.RemoveAt(j);break;
   }
  }
  reserves.AddRange(found);
  if(previous.Count>0)motionStart=now;
 }

 static string DisplayName(Item item,string fallback){
  if(item==null)return fallback;
  string key=item.StringTemplateId+" ShortName";
  return HudRules.ItemLabel(key,key.Localized(),item.ShortName,fallback);
 }
 static void ReadInventory(Player p,Weapon weapon,Magazine mag){
  string active=mag?.Id.ToString();
  if(lastWeapon==weapon.Pointer && inserted==active && now<nextInventory)return;
  if(lastWeapon!=weapon.Pointer){reserves.Clear();motionStart=-10;}
  inserted=active;lastWeapon=weapon.Pointer;nextInventory=now+.4f;found.Clear();
  try{
   var slot=weapon.GetMagazineSlot();
   var equipment=p.Inventory?.Equipment;
   if(slot==null||equipment==null){reserves.Clear();previous.Clear();return;}
   foreach(var root in equipment.Slots){
    if(root.ID is not ("TacticalVest" or "Pockets" or "Backpack"))continue;
    var grids=root.ContainedItem?.TryCast<CompoundItem>()?.Grids;
    if(grids==null)continue;
    foreach(var grid in grids){
     foreach(var candidate in grid.Items){
      var spare=candidate.TryCast<Magazine>();
      if(spare==null||!slot.CheckCompatibility(spare))continue;
      string id=spare.Id.ToString();
      if(id==active)continue;
      NativePicture pic=null;
      foreach(var old in reserves)if(old.id==id){pic=old.pic;break;}
      found.Add((id,spare.Count,spare.MaxCount,spare,pic??new NativePicture()));
     }
    }
   }
   TrackInventory();
  }catch(Exception ex){previous.Clear();reserves.Clear();if(!inventoryWarned)Debug.LogWarning("[Resonance HUD] inventory "+ex);inventoryWarned=true;}
 }
 static readonly Texture2D[] icons=new Texture2D[7];
 static readonly Texture2D[] strokes=new Texture2D[3];
 static bool Inside(int id,float a,float b)=>id switch{
  0=>Math.Max(Math.Abs(a),Math.Abs(b))<.82f && Math.Min(Math.Abs(a),Math.Abs(b))<.26f,
  1=>b>0?(a>b*.55f-.74f&&a<.52f*b+.16f&&b<.84f):(a>b*.48f-.16f&&a<.74f+b*.6f&&b>-.84f),
  2=>b<-.03f?a*a+(b+.25f)*(b+.25f)<.34f:Math.Abs(a)<.54f*(.88f-b)/.91f&&b<.88f,
  _=>Math.Abs(a-.28f*(1-b)*(1-b)+.35f)<.45f
 };
 static Texture2D Icon(int id){
  if(icons[id])return icons[id];
  const int n=128;
  var tex=new Texture2D(n,n,TextureFormat.RGBA32,true);
  var rim=id<3?new Texture2D(n,n,TextureFormat.RGBA32,true):null;
  var ink=new Color[n*n];var bounds=rim?new Color[n*n]:null;
  var circle=new Vector2[20];
  for(int i=0;i<circle.Length;i++)circle[i]=new Vector2(Mathf.Cos(i*Mathf.PI/10),Mathf.Sin(i*Mathf.PI/10));
  for(int y=0;y<n;y++)for(int x=0;x<n;x++){
   float a=(x-63.5f)/61,b=(y-63.5f)/61;
   int index=y*n+x;
   if(id>=5){
    float up=id==5?b:-b;
    bool arrow=up<.88f&&up>-.85f&&(up>0?Math.Abs(a)<.88f-up:Math.Abs(a)<.21f);
    ink[index]=new Color(1,1,1,arrow?1:0);continue;
   }
   bool on=Inside(id,a,b);
   float across=a-.28f*(1-b)*(1-b)+.35f;
   float opacity=id==4?Mathf.SmoothStep(1,0,Mathf.InverseLerp(-.28f,0,across)):1;
   ink[index]=new Color(1,1,1,on?opacity:0);
   if(!rim)continue;
   bool inner=on,outer=on;
   if(!on)foreach(var d in circle){
    if(Inside(id,a+d.x*.06f,b+d.y*.06f)){inner=true;break;}
    if(Inside(id,a+d.x*.125f,b+d.y*.125f))outer=true;
   }
   bounds[index]=inner?new Color(.94f,.98f,1,.94f):new Color(.02f,.06f,.09f,outer?.98f:0);
  }
  if(rim){rim.filterMode=FilterMode.Trilinear;rim.SetPixels(bounds);rim.Apply(true,true);strokes[id]=rim;}
  tex.filterMode=FilterMode.Trilinear;tex.SetPixels(ink);tex.Apply(true,true);icons[id]=tex;return tex;
 }
 static void Gauge(int id,float x,float y,float w,float h,float pct,int color,float alpha=1){
  var icon=Icon(id);var rect=new Rect(x,y,w,h);
  if(id<3){GUI.color=Color.white;GUI.DrawTexture(rect,strokes[id]);}
  GUI.color=new Color(.06f,.1f,.12f,.88f*alpha);GUI.DrawTexture(rect,icon);
  GUI.color=new Color(1,1,1,(id<3?.16f:.45f)*alpha);GUI.DrawTexture(rect,icon);
  if(pct<=0)return;
  GUI.color=new Color((color>>16)/255f,(color>>8&255)/255f,(color&255)/255f,alpha);
  GUI.DrawTextureWithTexCoords(new Rect(x,y+h*(1-pct),w,h*pct),icon,new Rect(0,0,1,pct));
 }
 static GUIStyle weaponFace;
 static GUIContent measureText;
 static Texture2D zeroIcon;
 static void Readout(float x,float y,float width,string text,int size,int color=White,float alpha=1,bool bold=true,TextAnchor align=TextAnchor.MiddleLeft){
  if(string.IsNullOrEmpty(text)||alpha<=0)return;
  weaponFace??=new GUIStyle(GUI.skin.label){wordWrap=false,clipping=TextClipping.Clip,padding=new RectOffset(0,0,0,0)};
  var style=weaponFace;
  style.normal.textColor=Color.white;style.alignment=align;style.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
  style.fontSize=size;
  if(text.Length*size*.76f>width){
   measureText??=new GUIContent("");measureText.text=text;
   float measured=style.CalcSize(measureText).x;
   if(measured>width)style.fontSize=Math.Max(11,(int)(size*width/measured));
  }
  GUI.color=new Color(.012f,.025f,.04f,.88f*alpha);
  GUI.Label(new Rect(x+1,y+1.25f,width,size+6),text,style);
  GUI.color=new Color((color>>16)/255f,(color>>8&255)/255f,(color&255)/255f,alpha);
  GUI.Label(new Rect(x,y,width,size+6),text,style);
 }
 static Texture2D SightGlyph(){
  if(zeroIcon)return zeroIcon;
  const int n=96;
  var pixels=new Color[n*n];
  for(int i=0;i<pixels.Length;i++){
   float x=Math.Abs(i%n+.5f-48),y=Math.Abs(i/n+.5f-48);
   float r=Mathf.Sqrt(x*x+y*y),a=Math.Max(x,y),b=Math.Min(x,y);
   float along=Math.Max(0,Math.Max(24-a,a-44));
   float d=Math.Min(Math.Abs(r-34)-2.6f,Math.Min(r-5,Mathf.Sqrt(along*along+b*b)-2.7f));
   pixels[i]=new Color(1,1,1,Mathf.Clamp01(.5f-d));
  }
  zeroIcon=new Texture2D(n,n,TextureFormat.RGBA32,true);
  zeroIcon.filterMode=FilterMode.Trilinear;zeroIcon.SetPixels(pixels);zeroIcon.Apply(true,true);
  return zeroIcon;
 }
 static void FireLine(float right,float y){
  if(zeroMeters<=0){Readout(right-112,y,112,fire,16,0x90ffed,1,true,TextAnchor.MiddleRight);return;}
  float split=right-80;
  Readout(split-69,y,61,fire,16,0x90ffed,1,true,TextAnchor.MiddleRight);
  Box(split,y+3,1,16,White,.78f);
  var glyph=SightGlyph();
  GUI.color=new Color(0,0,0,.85f);GUI.DrawTexture(new Rect(split+9,y+3,18,18),glyph);
  GUI.color=Color.white;GUI.DrawTexture(new Rect(split+8,y+2,18,18),glyph);
  float t=zeroDir==0?1:HudRules.ZeroSlide(Time.unscaledTime-zeroAt);
  GUI.BeginGroup(new Rect(split+29,y,53,22));
  try{
   if(t<1)Readout(0,-zeroDir*22*t,53,oldMeters+" m",15,White,1-t,false);
   Readout(0,zeroDir*22*(1-t),53,zeroMeters+" m",15,t<1?0x90ffed:White,t,false);
  }finally{GUI.EndGroup();}
 }
 static void WeaponText(float x,float y,float width,string str,int size,int color=White){
  Label(x+1,y+1,width,str,size,0x04090c);
  Label(x,y,width,str,size,color);
 }
 static readonly string[] directions={"N","NE","E","SE","S","SW","W","NW"};
 static readonly string[] scales=Enumerable.Range(0,24).Select(i=>i%3==0?directions[i/3]:(i*15).ToString()).ToArray();
 static GUIStyle headingStyle;
 static void Compass(float cx,float h){
  float baseline=h-48;
  for(int i=bearing/5*5-60;i<=bearing+60;i+=5){
   float dx=(i-bearing)*4.5f,dist=Math.Abs(dx);
   if(dist>270||dist<43)continue;
   float alpha=1-dist/300;
   Box(cx+dx-1,baseline,1.5f,i%15==0?10:5,White,alpha);
   if(i%15!=0||dist<56)continue;
   var name=scales[HudRules.Bearing(i)/15];
   float x=cx+dx-4*name.Length-3;
   Label(x+1,baseline+13,42,name,13,0x141618,alpha);
   Label(x,baseline+12,42,name,13,White,alpha);
  }
  headingStyle??=new GUIStyle(GUI.skin.label){fontSize=28,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,padding=new RectOffset(0,0,0,0),wordWrap=false};
  headingStyle.normal.textColor=Color.white;
  string value=HudRules.Bearing(bearing).ToString("000")+"°";
  GUI.color=new Color(.015f,.045f,.06f,.9f);
  GUI.Label(new Rect(cx-49,baseline-2,100,39),value,headingStyle);
  GUI.color=new Color(.57f,1,.91f,1);
  GUI.Label(new Rect(cx-50,baseline-3,100,39),value,headingStyle);
  for(int j=0;j<6;j++)Box(cx-5+j,baseline-8+j,11-2*j,1,0x91ffe7);
 }
 static void DrawReserves(float right,float top){
  int visible=Math.Min(3,reserves.Count);
  float edge=right-(reserves.Count>3?HudRules.OverflowWidth:0);
  float u=Mathf.Clamp01((Time.unscaledTime-motionStart)/.55f);
  float ease=u*u*(3-2*u);
  bool overflow=reserves.Count>3;
  bool entering=overflow&&previous.Count>3;
  if(entering)for(int j=0;j<3;j++)if(previous[j].id==reserves[2].id)entering=false;
  float stretch=1+.14f*Mathf.Sin(Mathf.PI*u);
  if(overflow){
   GUI.color=new Color(1,1,1,entering?Mathf.SmoothStep(0,1,(ease-.60f)/.4f):1);
   var more=reserves[3];more.pic.Draw(more.item,new Rect(edge+(entering?10*(1-ease):0),top,34,36),GUI.color.a,true);
   WeaponText(edge+24,top+9,36,"+"+(reserves.Count-visible),12,0xe1e9ef);
  }
  void DrawOne(float x,float y,Magazine item,NativePicture pic,int n,int cap,float alpha,bool moving){
   if(alpha<=0||y<0)return;
   float ratio=HudRules.Ratio(n,cap);
   int col=n==0?0xff6359:ratio<.4f?0xffcb75:White;
   float width=moving?34*stretch:34;
   pic.Draw(item,new Rect(x+20-width/2,y,width,36),alpha);
   Box(x+7,y+38,26,1,White,.28f*alpha);
   if(n>0)Box(x+7,y+38,26*ratio,1,col,alpha);
   Readout(x,y+40,40,n.ToString(),15,col,alpha,true,TextAnchor.MiddleCenter);
  }
  int oldCount=Math.Min(3,previous.Count);
  float oldEdge=right-(previous.Count>3?HudRules.OverflowWidth:0);
  for(int i=0;i<visible;i++){
   var m=reserves[i];int from=-1;
   for(int j=0;j<oldCount;j++)if(previous[j].id==m.id){from=j;break;}
   float end=edge-HudRules.MagStep*(visible-i);
   float start=from<0?end+HudRules.MagStep:oldEdge-HudRules.MagStep*(oldCount-from);
   float at=Mathf.Lerp(start,end,ease);
   float opacity=from<0?Mathf.SmoothStep(0,1,ease*1.55f):1;
   if(from<0&&entering&&i==2){
    GUI.color=new Color(1,1,1,1-opacity);
    m.pic.Draw(m.item,new Rect(at,top,34,36),1-opacity,true);
   }
   DrawOne(at,top,m.item,m.pic,m.n,m.cap,opacity,from<0||from!=i);
  }
  if(u<1)for(int j=0;j<oldCount;j++){
   var m=previous[j];bool kept=false;
   for(int i=0;i<visible;i++)if(reserves[i].id==m.id)kept=true;
   if(!kept)DrawOne(oldEdge-HudRules.MagStep*(oldCount-j)-HudRules.MagStep*ease,top,m.item,m.pic,m.n,m.cap,1-Mathf.SmoothStep(0,1,(ease-.10f)/.9f),true);
  }
 }
 static float killTime=-10;
 static string killTitle="",killDetail="";
 static int chain;
 static bool killHead;
 static bool killWarning;
 static double KillPoints(Player player){
  var c=player.Profile.EftStats.SessionCounters;
  double parts=c.Get(PredefinedCounters.ExpKillBase)+c.Get(PredefinedCounters.ExpKillBodyPartBonus)+c.Get(PredefinedCounters.ExpKillStreakBonus);
  return parts;
 }
 sealed class KillSample{
  internal int victims;
  internal string weapon;
  internal double points=double.NaN,total=double.NaN;
 }
 static void KillError(Exception e){
  if(!killWarning)Debug.LogWarning("[Resonance HUD] kill feedback "+e);
  killWarning=true;
 }
 static void BeforeKill(BaseStatisticsManager __instance,DamageInfo __0,out KillSample __state){
  __state=null;
  try{
   if(!me||__instance.Player!=me||!me.IsYourPlayer||(!Plugin.hits.Value&&!Feedback.Enabled))return;
   var stats=me.Profile.EftStats;
   __state=new KillSample{victims=stats.Victims.Count};
   __state.weapon=DisplayName(__0?.Weapon,"");
   __state.points=KillPoints(me);
   __state.total=stats.SessionCounters.Get(PredefinedCounters.ExpKill);
  }catch(Exception e){KillError(e);}
 }
 static void AfterKill(BaseStatisticsManager __instance,KillSample __state){
  if(__state==null)return;
  try{
   if(!me||__instance.Player!=me)return;
   var stats=me.Profile.EftStats;
   if(stats.Victims.Count!=__state.victims+1)return;
   var victim=stats.Victims[__state.victims];
   if(victim==null)return;
   killHead=victim.BodyPart==EBodyPart.Head;
   killTitle=victim.Side==EPlayerSide.Savage?(victim.Role.ToString()=="assault"?"Scav":victim.Role.ToString()):victim.Side.ToString().ToUpperInvariant();
   string weapon=__state.weapon;
   if(string.IsNullOrWhiteSpace(weapon)&&!string.IsNullOrWhiteSpace(victim.Weapon)&&victim.Weapon.Length<22&&!victim.Weapon.Contains("_"))weapon=victim.Weapon;
   killDetail=(string.IsNullOrWhiteSpace(weapon)?"":weapon+"   /   ")+Mathf.RoundToInt(victim.Distance)+" m";
   float time=Time.unscaledTime;
   chain=HudRules.Chain(chain,time-killTime);killTime=time;
   Pulse(killHead?7:6);
   double delta=stats.SessionCounters.Get(PredefinedCounters.ExpKill)-__state.total;
   if(!(delta>0))delta=KillPoints(me)-__state.points;
   if(delta>=.5&&delta<int.MaxValue)killDetail+="   /   +"+Math.Round(delta)+" XP";
   if(chain>1)killDetail+="     × "+chain;
  }catch(Exception e){KillError(e);}
 }
 static Texture2D skull,killShade;
 static Font killFont;
 static GUIStyle caption;
 static void PrepareKill(){
  if(!skull){
   const int n=128;
   var pixels=new Color[n*n];
   for(int j=0;j<n;j++)for(int i=0;i<n;i++)
    pixels[j*n+i]=new Color(1,1,1,HudRules.Skull((i+.5f)/4-16,16-(j+.5f)/4)?1:0);
   skull=new Texture2D(n,n,TextureFormat.RGBA32,true);
   skull.SetPixels(pixels);skull.filterMode=FilterMode.Trilinear;skull.Apply(true,true);
  }
  if(!killShade){
   var ramp=new Color[128];
   for(int i=0;i<128;i++)ramp[i]=new Color(.024f,.063f,.102f,.392f*Mathf.Clamp01(Math.Min(i,127-i)/40.64f));
   killShade=new Texture2D(128,1,TextureFormat.RGBA32,false);
   killShade.SetPixels(ramp);killShade.Apply(false,true);
  }
  if(caption==null){
   caption=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,wordWrap=false,clipping=TextClipping.Clip,padding=new RectOffset(0,0,0,0)};
   caption.normal.textColor=Color.white;
   try{killFont=Font.CreateDynamicFontFromOSFont("Microsoft YaHei",22);if(killFont)caption.font=killFont;}catch(Exception e){KillError(e);}
  }
 }
 static void DrawKill(float cx,float cy,float age,bool killHead,string killTitle,string killDetail,float sizeFactor,bool preview=false){
  if(age<0||age>=HudRules.KillLife)return;
  PrepareKill();
  float Open(float t)=>HudRules.Open(t);
  float x=Open((age-.03f)/.23f)*Open((2.02f-age)/.24f);
  float y=Open((age-.09f)/.21f)*Open((1.94f-age)/.24f);
  float alpha=Open(age/.075f)*Mathf.Clamp01((2.02f-age)/.17f);
  int tint=killHead?0xffcb72:0xecfaff;
  var matrix=GUI.matrix;var color=GUI.color;
  try{
   // The original confirmation canvas was 1920 x 1080, HUD units are 1440 x 810.
   GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(cx,cy,0),Quaternion.identity,new Vector3(.75f*sizeFactor,.75f*sizeFactor,1));
   GUI.color=new Color(1,1,1,alpha);
   if(x*y>0)GUI.DrawTexture(new Rect(-183*x,-38*y,366*x,76*y),killShade);
   for(int dx=-1;dx<=1;dx+=2)for(int dy=-1;dy<=1;dy+=2){
    float px=dx*(18+145*x),py=dy*(3+29*y);
    Box(px-(dx>0?19:1),py-(dy<0?1.6f:0),20,1.6f,tint,alpha);
    if(y>0)Box(px-(dx<0?1.6f:0),py-(dy>0?8*y:0),1.6f,8*y,tint,alpha);
   }
   float size=32*(.55f+.45f*Open(age/.085f)+.26f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(age/.225f)))*(.6f+.4f*y);
   var ink=killHead?new Color(1,.796f,.447f,alpha):new Color(.925f,.98f,1,alpha);
   GUI.color=new Color(0,0,0,.8f*alpha);
   GUI.DrawTexture(new Rect(-size/2-1,-31*y-size/2,size+2,size+2),skull);
   GUI.color=ink;GUI.DrawTexture(new Rect(-size/2,-31*y-size/2,size,size),skull);
   if(y<=0||x<=0)return;
   GUI.BeginGroup(new Rect(-145*x,-17*y,290*x,49*y));
   try{
    void Text(string value,float left,float top,float width,int font,TextAnchor align,Color fg){
     caption.alignment=align;caption.fontSize=font;
     var r=new Rect(145*x+left,17*y+top,width,font+4);
     GUI.color=new Color(.027f,.063f,.098f,.83f*alpha*y);
     for(int i=-1;i<=1;i+=2){
      GUI.Label(new Rect(r.x+i,r.y,r.width,r.height),value,caption);
      GUI.Label(new Rect(r.x,r.y+i,r.width,r.height),value,caption);
     }
     fg.a=alpha*y;GUI.color=fg;GUI.Label(r,value,caption);
    }
    float gap=12+36*(1-x);
    Text(preview?Plugin.L(killHead?"HEADSHOT":"KILL",killHead?"爆头击杀":"确认击杀",killHead?"ХЕДШОТ":"УБИЙСТВО"):killFont&&Plugin.language.Value==1?(killHead?"爆头击杀":"确认击杀"):(killHead?"HEADSHOT":"KILL"),-130-gap,-15,130,21,TextAnchor.MiddleRight,ink);
    Text(killTitle,gap,-15,132,killTitle.Length>10?14:22,TextAnchor.MiddleLeft,Color.white);
    Box(145*x-1,17*y-10,2,17,0xffffff,.63f*alpha*y);
    Text(killDetail,-145,13,290,killDetail.Length>34?13:15,TextAnchor.MiddleCenter,Color.white);
   }finally{GUI.EndGroup();}
  }finally{GUI.matrix=matrix;GUI.color=color;}
 }

 static IntPtr zeroWeapon,zeroSight;
 static int zeroSlot,zeroMeters,oldMeters,zeroDir;
 static float zeroAt;
 static string caliber="";
 static bool zeroWarn;
 static void ReadZero(Player player,Weapon item){
  try{
   var sight=player.ProceduralWeaponAnimation?.CurrentScope?.Mod;
   int slot=sight?.SelectedScopeIndex??-1;
   int meters=sight!=null&&slot>=0&&slot<sight.ScopesCount?sight.GetCurrentOpticCalibrationDistance():0;
   if(meters<0||meters>9999)meters=0;
   var ptr=sight?.Pointer??IntPtr.Zero;
   bool same=zeroWeapon==item.Pointer&&zeroSight==ptr&&slot==zeroSlot;
   if(same&&meters==zeroMeters)return;
   zeroDir=HudRules.ZeroDirection(zeroMeters,meters,same);
   oldMeters=zeroMeters;zeroMeters=meters;zeroAt=Time.unscaledTime;
   zeroWeapon=item.Pointer;zeroSight=ptr;zeroSlot=slot;
  }catch(Exception e){
   zeroMeters=zeroDir=0;
   if(!zeroWarn)Debug.LogWarning("[Resonance HUD] zeroing "+e.Message);
   zeroWarn=true;
  }
 }
 // Equip events may precede the first inventory sample. Only gate the local UI,
 // never the player's calibration event or its other subscribers.
 static bool SuppressNativeZero(Player owner=null){
  if(Plugin.mode.Value==HudMode.Vanilla||!Plugin.weapon.Value||!Plugin.hideNativeAmmo.Value)return false;
  var current=Singleton<GameWorld>.Instance;
  if(!current||current.TryCast<HideoutGameWorld>()!=null)return false;
  var player=current.MainPlayer;
  return HudRules.SuppressZero(Plugin.mode.Value==HudMode.Vanilla,Plugin.weapon.Value,Plugin.hideNativeAmmo.Value,
   player&&player.IsYourPlayer&&(owner==null||owner==player),player&&player.HealthController?.IsAlive==true);
 }
 static bool AllowZeroMessage(GamePlayerOwner __instance){
  try{
   var owner=__instance.Player;
   return !owner||!SuppressNativeZero(owner);
  }catch{return true;}
 }
 static bool AllowAmmoMessage(string __0){
  try{
   if(HudRules.DistanceLabel(__0)&&SuppressNativeZero())return false;
  }catch{return true;}
  return AllowAmmoPanel();
 }
 static bool AllowOpticNumber(AnimatedTextPanel __instance,string __0){
  try{
   if(!HudRules.DistanceLabel(__0)||!SuppressNativeZero())return true;
   var screen=__instance.GetComponentInParent<EftBattleUIScreen>();
   return !screen||screen._opticCratePanel!=__instance;
  }catch{return true;}
 }
 static bool AllowAmmoPanel()=>!me||!world||Plugin.mode.Value==HudMode.Vanilla||!Plugin.weapon.Value||!Plugin.hideNativeAmmo.Value||string.IsNullOrEmpty(gun);
 static void Patch(){
  try{
   patches.Patch(AccessTools.Method(typeof(GamePlayerOwner),"OnShowAmmoCountZeroingPanel",new[]{typeof(string)}),prefix:new HarmonyMethod(typeof(Hud),nameof(AllowZeroMessage)));
   Debug.Log("[Resonance HUD] native zeroing UI hook ready");
  }catch(Exception e){Debug.LogWarning("[Resonance HUD] native zeroing hook "+e.Message);}
  foreach(string method in new[]{"ShowFireMode","Show"}){
   try{patches.Patch(AccessTools.Method(typeof(AmmoCountPanel),method),prefix:new HarmonyMethod(typeof(Hud),method=="Show"?nameof(AllowAmmoMessage):nameof(AllowAmmoPanel)));}
   catch(Exception e){Debug.LogWarning("[Resonance HUD] "+method+" "+e.Message);}
  }
  try{patches.Patch(AccessTools.Method(typeof(AnimatedTextPanel),"Show",new[]{typeof(string)}),prefix:new HarmonyMethod(typeof(Hud),nameof(AllowOpticNumber)));}
  catch(Exception e){Debug.LogWarning("[Resonance HUD] optic readout "+e.Message);}
  patched=true;HookArmor();
  try{patches.Patch(AccessTools.Method(typeof(BaseStatisticsManager),"OnEnemyKill"),prefix:new HarmonyMethod(typeof(Hud),nameof(BeforeKill)),postfix:new HarmonyMethod(typeof(Hud),nameof(AfterKill)));}
  catch(Exception e){KillError(e);}
  var fika=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x=>x.GetName().Name=="Fika.Core");
  foreach(var type in new[]{typeof(Player),fika?.GetType("Fika.Core.Main.Players.FikaPlayer"),fika?.GetType("Fika.Core.Main.Players.ObservedPlayer")}){
   if(type==null)continue;
   foreach(var m in type.GetMethods(BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly)){
    bool shot=m.Name=="ApplyShot"&&m.ReturnType==typeof(PlayerHitInfo);
    if(!shot&&m.Name!="ApplyDamageInfo")continue;
    var args=m.GetParameters();
    if(args.Length<2||args[0].ParameterType!=typeof(DamageInfo)||args[1].ParameterType!=typeof(EBodyPart))continue;
    try{
     patches.Patch(m,postfix:new HarmonyMethod(typeof(Hud),shot?nameof(Shot):nameof(Damage)));
     Debug.Log("[Resonance HUD] hit source "+type.Name+"."+m.Name);
    }catch(Exception e){Debug.LogWarning("[Resonance HUD] "+m.Name+" "+e.Message);}
   }
  }
 }
 static int pulseKind;
 static float pulseAt=-10;
 static void Pulse(int kind){
  float time=Time.unscaledTime;
  if(time==pulseAt&&(pulseKind==kind||pulseKind>=6&&kind<6||pulseKind==3&&kind<6))return;
  if(hitsLogged<4)reportMarker=true;
  Feedback.Queue(HudRules.Cue(kind));
  pulseAt=time;pulseKind=kind;
 }
 static void Marker(Vector2 anchor,int k,float age,float sizeFactor,bool preview=false){
  bool alt=Plugin.hitStyle.Value==HitStyle.Alternative,kill=k>=6,head=k==5||k==7;
  float p=age/HudRules.MarkerLife(k,alt);
  if(p<0||p>=1)return;
  float alpha=Mathf.Min(1,(1-p)*2.5f);
  float inner=alt?10+10*Mathf.Exp(-age/.044f)+(kill?p*12:0):8;
  int col=k switch{1=>0x81ceff,2=>0xbcecff,3=>ShieldAmber,4=>0xffe498,5=>0xffcf68,6=>0xff6355,7=>0xff945c,_=>0xffffff};
  var matrix=GUI.matrix;
  // Compose rotation in HUD units before applying the resolution scale.
  var offset=new Vector3(anchor.x,anchor.y,0);
  void Rotate(float angle){
   GUI.matrix=matrix*Matrix4x4.TRS(offset,Quaternion.Euler(0,0,angle),new Vector3(sizeFactor,sizeFactor,1));
  }
  try{
   float length=alt?14:10,thick=alt?3:2.4f;
   for(int i=0;i<4;i++){
    Rotate(45+90*i);
    float start=inner+(alt&&k==4&&i%2==1?5:0);
    Box(start-1,-thick/2-1,length+2,thick+2,0,alpha*.72f);
    Box(start,-thick/2,length,thick,col,alpha);
    if(alt&&(head||k==2))Box(start+length+3,-1,5,2,k==2?0x58d9ff:0xffdc83,alpha);
   }
   if(alt&&(kill||k==3))for(int i=0;i<10;i++){
    Rotate(15+i*36+(i%3)*7);
    float r=19+(9+i*17%24)*(1-(1-p)*(1-p)*(1-p));
    Box(r,-.8f,5,1.6f,col,alpha);
   }
   if(!preview&&reportMarker){
    reportMarker=false;hitsLogged++;
    Debug.Log("[Resonance HUD] marker "+k+" "+Plugin.hitStyle.Value+" screen px="+anchor*Scale);
   }
  }finally{GUI.matrix=matrix;}
 }
 // Preview uses the same painters, without modifying combat timers, counters or diagnostics.
 internal static void PreviewFeedback(int sample,float elapsed,ref int played,int edit){
  float hs=Plugin.hitSize.Value*.01f,ks=Plugin.killSize.Value*.01f;
  bool still=edit!=0&&(sample<0||elapsed>=(sample==9?2*HudRules.PreviewGap:0)+(sample>=6?HudRules.KillLife:.8f));
  if(still){sample=edit==1?0:6;elapsed=edit==1?.11f:.5f;}
  var center=new Vector2(206,edit==1?250:205);
  if(Plugin.aim.Value&&!(still&&edit==2))ReticleAt(center.x,center.y,Plugin.reticle.Value);
  if(sample<0||elapsed<0)return;
  int step=HudRules.PreviewStep(sample,elapsed);
  int kind=HudRules.PreviewKind(sample,step);
  float age=elapsed-step*HudRules.PreviewGap;
  if(age>=HudRules.KillLife)return;
  if(!still&&played!=step){
   played=step;
   Feedback.Queue(kind==8?4:HudRules.Cue(kind));
  }
  // The adjustment pane magnifies the selected element within its available space.
  float zoom=edit==1?.86f:.65f;
  var at=center+new Vector2(Plugin.hitX.Value*(edit==1?.50f:.36f),Plugin.hitY.Value*(edit==1?.22f:.13f));
  if(kind!=8)Marker(at,kind,age,hs*zoom,true);
  if(kind==8||((kind==1||kind==3)&&Plugin.armor.Value))
   PaintShields(at.x,at.y,center.x,center.y,kind==8?10:age,kind==3,kind==8?age:10,hs*zoom);
  if(kind==6||kind==7){
   string detail=kind==7?"MPX   /   86 m   /   +120 XP":"MPX   /   86 m   /   +80 XP";
   if(step>0)detail+="     × "+(step+1);
   float scale=ks*.54f;
   float w=Screen.width/Scale,h=Screen.height/Scale;
   float dx=(HudRules.KillX(w,Plugin.killX.Value,ks)-w/2)/560f;
   float dy=(HudRules.KillY(h,Plugin.killY.Value,ks,Plugin.compass.Value)-h*(718f/1080));
   float py=edit==2?265+dy*(dy<0?.14f:.21f):300+dy*(dy<0?.18f:.06f);
   DrawKill(206+dx*(178-138*scale),py,age,kind==7,step==0?"Scav":step==1?"BEAR":"USEC",detail,scale,true);
  }
 }
 static void Shot(Player __instance,DamageInfo __0,EBodyPart __1,PlayerHitInfo __result){
  if(__result!=null)Capture(__instance,__0,__1,__result);
 }
 static void Damage(Player __instance,DamageInfo __0,EBodyPart __1)=>Capture(__instance,__0,__1,null);
 static void Capture(Player target,DamageInfo d,EBodyPart part,PlayerHitInfo result){
  try{
   if(local==null||(!Plugin.hits.Value&&!Feedback.Enabled)||d==null||!target)return;
   if(!HudRules.ShowShot(local,d.Player?.iPlayer?.ProfileId,target.IsAI,target.IsYourPlayer,d.DamageType==EDamageType.Bullet,result!=null||d.Damage>0||d.DidArmorDamage>0))return;
   bool deflected=d.DeflectedBy?.HasValue==true;
   bool armored=result?.HitArmorID?.HasValue==true||d.DidArmorDamage>0||d.BlockedBy?.HasValue==true||deflected;
   bool brokenNow=cracked&&armorTime==Time.unscaledTime;
   Pulse(HudRules.HitKind(brokenNow,deflected,armored,result?.Penetrated??d.Penetrated,part==EBodyPart.Head));
   if(Plugin.armor.Value&&armored)MarkArmor(false);
  }catch(Exception e){if(!hitWarning)Debug.LogWarning("[Resonance HUD] hit capture "+e);hitWarning=true;}
 }
 static void Clear(){zeroWeapon=IntPtr.Zero;zeroMeters=zeroDir=0;Feedback.Cancel();projectionLogged=false;pulseAt=armorTime=selfTime=-10;cracked=false;ResetIcon();friends.Clear();FreeOutline();retryOutline=0;killTime=-10;chain=0;motionStart=-10;previous.Clear();reserves.Clear();found.Clear();lastWeapon=IntPtr.Zero;stance=null;world=null;me=null;local=null;hitsLogged=0;reportMarker=hitWarning=false;scan=0;count=0;gun="";}
 public static void Stop(){Clear();Feedback.Stop();if(zeroIcon)UnityEngine.Object.Destroy(zeroIcon);if(skull)UnityEngine.Object.Destroy(skull);if(killShade)UnityEngine.Object.Destroy(killShade);if(killFont)UnityEngine.Object.Destroy(killFont);caption=null;if(digitFont)UnityEngine.Object.Destroy(digitFont);foreach(var tex in shields)if(tex)UnityEngine.Object.Destroy(tex);foreach(var tex in icons)if(tex)UnityEngine.Object.Destroy(tex);foreach(var tex in strokes)if(tex)UnityEngine.Object.Destroy(tex);if(patched)patches.UnpatchSelf();}
 static float Scale=>Math.Min(Screen.width/1440f,Screen.height/810f);
 public static void Tick(){
  now=Time.unscaledTime;
  if(now<next)return;next=now+.1f;
  try{
   if(!patched)Patch();
   var w=Singleton<GameWorld>.Instance;
   var p=w?w.MainPlayer:null;
   if(!p||w.TryCast<HideoutGameWorld>()!=null||Plugin.mode.Value==HudMode.Vanilla||p.HealthController==null||!p.HealthController.IsAlive){if(world||local!=null)Clear();return;}
   if(world!=w||me!=p){Clear();world=w;}
   me=p;local=p.ProfileId;
   var h=p.HealthController;var v=h.GetBodyPartHealth(EBodyPart.Common,false);
   var energy=h.Energy;var hydration=h.Hydration;
   maxFood=Mathf.RoundToInt(energy.Maximum);maxWater=Mathf.RoundToInt(hydration.Maximum);
   hp=Mathf.CeilToInt(v.Current);max=Mathf.RoundToInt(v.Maximum);
   food=Mathf.CeilToInt(energy.Current);water=Mathf.CeilToInt(hydration.Current);
   hpRate=h.HealthRate;foodRate=h.EnergyRate;waterRate=h.HydrationRate;
   bearing=(int)p.transform.eulerAngles.y;
   if(Plugin.mode.Value==HudMode.Full){
    if(now>=scan){
     scan=now+1;
     if(!stance){
      var panel=UnityEngine.Object.FindObjectOfType<BattleStancePanel>();
      if(panel&&panel._player==p)stance=panel.GetComponent<RectTransform>();
     }
    }
   }else{stance=null;}
   gun="";
   if(Plugin.weapon.Value&&p.HandsController?.Item?.TryCast<Weapon>() is {} item){
    var mag=item.GetCurrentMagazine();ReadInventory(p,item,mag);RequestIcon(item);
    bool detachable=item.GetMagazineSlot()!=null;
    rounds=mag?.Count??(detachable?0:item.ChamberAmmoCount);
    capacity=mag?.MaxCount??(detachable?0:(item.Chambers?.Length??0));
    gun=DisplayName(item,"—");
    var nextRound=(item.HasChambers?item.FirstLoadedChamberSlot?.ContainedItem:null)??mag?.Cartridges?.Last;
    ammo=DisplayName(nextRound,"—");
    caliber=HudRules.Caliber(item.AmmoCaliber);
    fire=item.SelectedFireMode.ToString().ToUpperInvariant() switch{"FULLAUTO"=>"AUTO","SINGLE"=>"SEMI","BURST"=>"BURST","DOUBLEACTION"=>"DA","DOUBLETFIRE"=>"2×",var other=>other};
    ReadZero(p,item);
   }else{zeroWeapon=IntPtr.Zero;zeroMeters=zeroDir=0;}
   UpdateFriends();
  }catch(Exception e){friends.Clear();count=0;FreeOutline();if(!broken)Debug.LogWarning("[Resonance HUD] "+e);broken=true;next=now+1;}
 }
 static void Box(float x,float y,float w,float h,int c,float a=1){
  GUI.color=new Color((c>>16)/255f,(c>>8&255)/255f,(c&255)/255f,a);
  GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
 }
 static void Label(float x,float y,float width,string text,int size=14,int color=White,float alpha=1){
  var style=styles[size]??=new GUIStyle(GUI.skin.label){fontSize=size,alignment=TextAnchor.MiddleLeft,wordWrap=false,clipping=TextClipping.Clip};
  style.normal.textColor=Color.white;GUI.color=new Color((color>>16)/255f,(color>>8&255)/255f,(color&255)/255f,alpha);
  GUI.Label(new Rect(x,y,width,size+8),text,style);
 }
 public static void Draw(){
  if(!me||!me.gameObject.activeInHierarchy||me.HealthController?.IsAlive!=true||Screen.width<1||Screen.height<1||Event.current.type!=EventType.Repaint||Cursor.visible||Plugin.mode.Value==HudMode.Vanilla)return;
  var old=GUI.matrix;var c=GUI.color;
  try{
   float k=Scale,W=Screen.width/k,H=Screen.height/k,x=Plugin.left.Value,y=H-Plugin.bottom.Value;
   GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,new Vector3(k,k,1));
   var anchor=new Vector2(W/2,H/2);
   var cam=View();
   if(cam){
    bearing=Mathf.RoundToInt(cam.transform.eulerAngles.y)%360;
    if(Plugin.outlines.Value)Outline(cam);
    if(Plugin.aim.Value)Aim(cam,W,H,ref anchor);
   }
   float opacity=Plugin.alpha.Value*.01f;
   var style=Plugin.vitalStyle.Value;
   float step=style==VitalStyle.Compact?46:58;
   float l=x+165,t=y-20-step*3;
   // Keep the readout clear of the native stance and stamina panels.
   if(stance && stance.gameObject.activeInHierarchy){
    var bounds=stance.rect;
    float edge=stance.TransformPoint(new Vector3(bounds.xMax,bounds.center.y,0)).x/k;
    if(edge>0 && edge<W*.35f)l=Mathf.Max(l,edge+12);
   }
   l=Mathf.Clamp(l+Plugin.vitalX.Value,0,W-(style==VitalStyle.Icons?48:style==VitalStyle.Compact?186:224));
   t=Mathf.Clamp(t+Plugin.vitalY.Value,4,H-step*3);
   Vital(0,l,t,hp,max,hpRate,0xbde45e);
   Vital(1,l,t+step,food,maxFood,foodRate,0xffd47c);
   Vital(2,l,t+2*step,water,maxWater,waterRate,0x65d7ff);
   if(Plugin.weapon.Value&&gun!=""){
    float right=W-41,u=right-HudRules.PanelWidth,top=y-42;
    
    float baseY=top-55;
    ShowGun(u,baseY-6);
    Readout(u,baseY+5,156,gun,23);
    float ammoX=0;
    if(caliber.Length>0&&!ammo.Contains(caliber)){
     ammoX=caliber.Length<=5?58:caliber.Length<=7?75:85;
     Readout(u,baseY+35,ammoX-5,caliber,16);
    }
    Readout(u+ammoX,baseY+35,156-ammoX,ammo,17,0xb5fff3);
    FireLine(right,baseY-75);
    var ratio=HudRules.Ratio(rounds,capacity);
    int tint=rounds==0?0xff6552:ratio<=.33f?0xffd27b:White;
    Readout(right-139,baseY-51,77,rounds.ToString("00"),40,tint,1,true,TextAnchor.MiddleRight);
    Readout(right-57,baseY-34,12,"/",21,White,1,false);
    Readout(right-42,baseY-35,44,capacity>0?capacity.ToString():"—",22);
    Box(u,baseY,HudRules.PanelWidth,1,White,.74f);
    if(ratio>0)Box(right-139,baseY-1,139*ratio,2.5f,tint==White?0x91ffe7:tint);
    const int reserveWidth=HudRules.PanelWidth-HudRules.ReserveStart;
    GUI.BeginGroup(new Rect(u+HudRules.ReserveStart,baseY+6,reserveWidth,65));
    try{DrawReserves(reserveWidth-4,0);}finally{GUI.EndGroup();}
   }
   if(Plugin.team.Value)for(int i=0;i<count;i++){Box(x,72+i*32,220,30,0x10110e,opacity);Label(x+8,75+i*32,205,mates[i]);}
   if(Plugin.compass.Value){Compass(W/2,H);if(Plugin.markers.Value)Pins(W/2,H);}
   if(Plugin.hits.Value){
    float hs=Plugin.hitSize.Value*.01f,ks=Plugin.killSize.Value*.01f;
    anchor+=new Vector2(Plugin.hitX.Value,Plugin.hitY.Value);
    if(Plugin.armor.Value)DrawShields(anchor.x,anchor.y,W/2,H/2,hs);
    DrawKill(HudRules.KillX(W,Plugin.killX.Value,ks),HudRules.KillY(H,Plugin.killY.Value,ks,Plugin.compass.Value),Time.unscaledTime-killTime,killHead,killTitle,killDetail,ks);
    Marker(anchor,pulseKind,Time.unscaledTime-pulseAt,hs);
   }
  }catch(Exception e){if(!drawFailed)Debug.LogWarning("[Resonance HUD] draw "+e);drawFailed=true;}finally{GUI.color=c;GUI.matrix=old;}
 }
}





