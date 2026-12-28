using System;
using System.Collections.Generic;
using EFT;
using EFT.UI.DragAndDrop;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace ResonanceHUD;
using static ResonanceHUD.Plugin;
static partial class Hud {

 // The native item view owns the sprite and atlas. Never release either.

 // Only the small alpha masks belong to the HUD. At most one new icon per frame.
 static readonly Dictionary<(int sprite,int texture,Rect rect), (Texture2D mask,Texture2D edge,Rect crop,int used)> whiteIcons=new();
 static int bakedFrame=-1;
 static bool loggedSilhouette,loggedMagazine;
 static float blankRetry;
 static void ReleaseMasks(){
  discardIcon=true;blankRetry=0;
  foreach(var value in whiteIcons.Values){if(value.mask)Object.Destroy(value.mask);if(value.edge)Object.Destroy(value.edge);}
  whiteIcons.Clear();
 }
 static bool Mask(Sprite sprite,ref Texture2D source,ref Rect rect,bool mag,out Texture2D edge){
  edge=null;
  var key=(sprite.GetInstanceID(),source.GetInstanceID(),rect);
  if(whiteIcons.TryGetValue(key,out var cached)&&cached.mask){
   edge=cached.edge;whiteIcons[key]=(cached.mask,edge,cached.crop,Time.frameCount);
   source=cached.mask;rect=cached.crop;return true;
  }
  if(readingIcon||now<blankRetry||bakedFrame==Time.frameCount)return false;
  bakedFrame=Time.frameCount;
  RenderTexture temp=null;
  CommandBuffer buffer=null;
  var saved=RenderTexture.active;
  try{
   float scale=Math.Min(1f,560f/Math.Max(rect.width,rect.height));
   int w=Math.Max(1,Mathf.RoundToInt(rect.width*scale)),h=Math.Max(1,Mathf.RoundToInt(rect.height*scale));
   temp=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);
   // EFT strips Graphics.Blit4_Injected. Use the command buffer path for atlas UVs.
   buffer=new CommandBuffer();
   buffer.Blit(source,new RenderTargetIdentifier(temp),new Vector2(rect.width/source.width,rect.height/source.height),
    new Vector2(rect.x/source.width,rect.y/source.height));
   Graphics.ExecuteCommandBuffer(buffer);
   if(!useLegacyRead){
    try{
     if(!SystemInfo.supportsAsyncGPUReadback)useLegacyRead=true;
     else iconRequest=AsyncGPUReadback.Request(temp,0,TextureFormat.RGBA32,null);
    }catch(Exception e){LegacyRead(e);}
   }
   readMagazine=mag;readKey=key;readTarget=temp;readWidth=w;readHeight=h;
   discardIcon=false;readingIcon=true;temp=null;
  }catch(Exception e){IconError(e);blankRetry=now+2;}
  finally{RenderTexture.active=saved;buffer?.Release();if(temp)RenderTexture.ReleaseTemporary(temp);}
  return false;
 }
 static AsyncGPUReadbackRequest iconRequest;
 static RenderTexture readTarget;
 static (int sprite,int texture,Rect rect) readKey;
 static int readWidth,readHeight;
 static byte[] readBytes=Array.Empty<byte>(),readAlpha=Array.Empty<byte>();
 static bool readingIcon,discardIcon,readMagazine;
 static bool useLegacyRead;
 static void LegacyRead(Exception ex){
  useLegacyRead=true;
  Debug.LogWarning("[Resonance HUD] using deferred icon readback: "+ex.Message);
 }
 // Only on a cache miss, in the Update following submission, never inside OnGUI.
 static void ReadLegacyIcon(){
  var saved=RenderTexture.active;
  Texture2D copy=null;
  try{
   RenderTexture.active=readTarget;
   copy=new Texture2D(readWidth,readHeight,TextureFormat.RGBA32,false);
   copy.ReadPixels(new Rect(0,0,readWidth,readHeight),0,0,false);
   Color32[] pixels=copy.GetPixels32();
   if(readAlpha.Length<pixels.Length)readAlpha=new byte[pixels.Length];
   for(int i=0;i<pixels.Length;i++)readAlpha[i]=pixels[i].a;
  }finally{RenderTexture.active=saved;if(copy)Object.Destroy(copy);}
 }
 static bool ReadAsyncIcon(){
   if(!iconRequest.done)return false;
   if(discardIcon)return true;
   if(iconRequest.hasError)throw new InvalidOperationException("GPU readback failed");
   int count=checked(readWidth*readHeight*4);
   if(iconRequest.layerDataSize!=count)throw new InvalidOperationException("unexpected icon format");
   var data=iconRequest.GetDataRaw(0);
   if(data==IntPtr.Zero)throw new InvalidOperationException("empty readback");
   if(readBytes.Length<count){readBytes=new byte[count];readAlpha=new byte[count/4];}
   System.Runtime.InteropServices.Marshal.Copy(data,readBytes,0,count);
   for(int i=0;i<count/4;i++)readAlpha[i]=readBytes[i*4+3];
   return true;
 }
 static void FinishIcon(){
  if(!readingIcon)return;
  bool complete=true;
  try{
   if(!useLegacyRead){
    try{if(!ReadAsyncIcon()){complete=false;return;}}
    catch(Exception e){LegacyRead(e);}
   }
   if(discardIcon)return;
   if(useLegacyRead)ReadLegacyIcon();
   BakeMask(readAlpha,readWidth,readHeight);
  }catch(Exception e){IconError(e);blankRetry=Time.unscaledTime+2;}
  finally{
   if(complete){
    readingIcon=false;
    if(readTarget)RenderTexture.ReleaseTemporary(readTarget);
    readTarget=null;
   }
  }
 }
 static Texture2D UploadIcon(int w,int h,Color32[] pixels){
  var result=new Texture2D(w,h,TextureFormat.RGBA32,true);
  try{
   result.wrapMode=TextureWrapMode.Clamp;result.filterMode=FilterMode.Trilinear;
   result.SetPixels32(pixels);result.Apply(true,true);return result;
  }catch{Object.Destroy(result);throw;}
 }
 static void BakeMask(byte[] alpha,int w,int h){
  var key=readKey;
  Texture2D mask=null,edge=null;
  try{
   if(!HudRules.InkBounds(alpha,w,h,out int x,out int y,out int width,out int height)){blankRetry=now+1;return;}
   var pixels=new Color32[w*h];
   HudRules.SmoothMask(alpha,w,h,System.Runtime.InteropServices.MemoryMarshal.AsBytes(pixels.AsSpan()));
   mask=UploadIcon(w,h,pixels);
   if(readMagazine){
    int radius=Math.Max(1,(int)(Math.Max(width,height)*.05f+.5f));
    HudRules.OutlineMask(alpha,w,h,radius,System.Runtime.InteropServices.MemoryMarshal.AsBytes(pixels.AsSpan()));
    edge=UploadIcon(w,h,pixels);
   }
   if(whiteIcons.Count>=24&&!whiteIcons.ContainsKey(key)){
    var victim=key;int oldest=int.MaxValue;
    foreach(var pair in whiteIcons)if(pair.Value.used<oldest){oldest=pair.Value.used;victim=pair.Key;}
    if(whiteIcons.Remove(victim,out var evicted)){if(evicted.mask)Object.Destroy(evicted.mask);if(evicted.edge)Object.Destroy(evicted.edge);}
   }
   whiteIcons[key]=(mask,edge,new Rect(x,y,width,height),Time.frameCount);mask=edge=null;
   if(readMagazine?!loggedMagazine:!loggedSilhouette){
    if(readMagazine)loggedMagazine=true;else loggedSilhouette=true;
    Debug.Log("[Resonance HUD] "+(readMagazine?"magazine outline":"white silhouette")+" ready via "+(useLegacyRead?"deferred":"async")+" readback");
   }
  }finally{
   if(mask)Object.Destroy(mask);if(edge)Object.Destroy(edge);
  }
 }
 sealed class NativePicture {
  ItemIcon handle;
  float retry,nextCheck;
  Texture2D ready,outline;
  Rect uv;
  float aspect;
  public bool Draw(EFT.InventoryLogic.Item item,Rect slot,float alpha,bool fade=false,Shade part=Shade.Mag,float fill=-1,bool cartridge=false){
   if(item==null||alpha<=0||now<retry)return false;
   var saved=GUI.color;
   try{
    // Only retain our immutable mask. Recheck the native atlas when icons settle or change.
    var src=ready;
    bool white=src;
    if(!white||now>=nextCheck){
     handle??=ItemViewFactory.LoadItemIcon(item);
     var sprite=handle?.Sprite;
     if(!sprite)return false;
     src=sprite.texture;if(!src)return false;
     var r=sprite.textureRect;
     if(r.width<=0||r.height<=0)return false;
     white=Mask(sprite,ref src,ref r,part==Shade.Mag,out outline);
     ready=white?src:null;nextCheck=now+.5f;
     aspect=r.width/r.height;
     float sw=src.width,sh=src.height;
     uv=new Rect(r.x/sw,r.y/sh,r.width/sw,r.height/sh);
    }
    if(cartridge&&!white)return false;
    float pad=cartridge?0:slot.width>60?4f:2f;
    float h=Math.Min((slot.width-pad*2)/aspect,slot.height-pad*2);
    float w=aspect*h;
    Rect dest=new Rect(slot.x+(slot.width-w)/2,slot.y+(slot.height-h)/2,w,h);
    bool gauge=white&&fill>=0&&outline;
    Color ammo=default;
    if(gauge){
     int rgb=AmmoTint(fill,Shade.Mag);
     fill=HudRules.MagazineFill(fill,Plugin.hollowMag.Value);
     ammo=new Color((rgb>>16&255)/255f,(rgb>>8&255)/255f,(rgb&255)/255f,1);
    }
    int slices=fade?10:1;
    for(int i=0;i<slices;i++){
     float a=alpha*(fade?Mathf.Clamp01(1.45f-i*.19f):1);
     if(a<=0)break;
     var d=new Rect(dest.x+i*w/slices,dest.y,w/slices,h);
     var v=new Rect(uv.x+i*uv.width/slices,uv.y,uv.width/slices,uv.height);
     if(gauge){
      ammo.a=a;GUI.color=ammo;
      if(fill<1)GUI.DrawTextureWithTexCoords(d,outline,v);
      if(fill>0){
       d.y+=h*(1-fill);d.height=h*fill;v.height*=fill;
       GUI.DrawTextureWithTexCoords(d,src,v);
      }
      continue;
     }
     if(white&&part==Shade.Gun){
      // Reuse the cached alpha mask, keeping the silhouette itself at native HUD size.
      float r=w<100?1.05f:.85f;
      GUI.color=new Color(0,0,0,.82f*a);
      GUI.DrawTextureWithTexCoords(new Rect(d.x-r,d.y,d.width,d.height),src,v);
      GUI.DrawTextureWithTexCoords(new Rect(d.x+r,d.y,d.width,d.height),src,v);
      GUI.DrawTextureWithTexCoords(new Rect(d.x,d.y-r,d.width,d.height),src,v);
      GUI.DrawTextureWithTexCoords(new Rect(d.x,d.y+r,d.width,d.height),src,v);
     }else if(white){
      GUI.color=new Color(0,0,0,.60f*a);
      GUI.DrawTextureWithTexCoords(new Rect(d.x+.7f,d.y+1,d.width,d.height),src,v);
     }
     GUI.color=Ink(part,white?new Color(1,.995f,.965f,.97f*a):new Color(1.65f,1.65f,1.65f,a));
     GUI.DrawTextureWithTexCoords(d,src,v);
    }
    return true;
   }catch(Exception e){handle=null;ready=null;retry=now+5;IconError(e);return false;}
   finally{GUI.color=saved;}
  }
 }
 static NativePicture gunView;
 static EFT.InventoryLogic.Weapon gunItem;
 static IntPtr iconWeapon;
 static int iconHash;
 static string iconMag;
 static float checkIcon;
 static bool iconWarn;
 static void ResetIcon(){
  ReleaseMasks();gunView=null;gunItem=null;iconWeapon=IntPtr.Zero;checkIcon=0;
 }
 static void RequestIcon(EFT.InventoryLogic.Weapon item){
  if(iconWeapon==item.Pointer&&iconMag==inserted&&now<checkIcon)return;
  int hash=0;
  try{hash=item.GetModsHashSumWithoutMag();}catch(Exception e){IconError(e);}
  checkIcon=now+.7f;
  if(iconWeapon==item.Pointer&&hash==iconHash&&iconMag==inserted)return;
  iconMag=inserted;
  iconWeapon=item.Pointer;iconHash=hash;gunItem=item;gunView=new NativePicture();
 }
 static void IconError(Exception e){if(!iconWarn)Debug.LogWarning("[Resonance HUD] native icon "+e.Message);iconWarn=true;}
 static bool ShowGun(float x,float y)=>gunView?.Draw(gunItem,new Rect(x,y-68,190,68),1,false,Shade.Gun)==true;

 sealed class Friend {
  public string nick,range,health;
  public readonly BarField number=new();
  public int life,limit,meters=-1,status,slot;
  public float effectsAt;
  public Player actor;
  public readonly List<(SkinnedMeshRenderer mesh,int group,int lod)> parts=new();
  readonly Dictionary<int,(int group,int lod)> slots=new();
  public readonly Dictionary<int,int> selected=new();
  public void RefreshParts(){
   parts.Clear();
   slots.Clear();
   int key=0;
   // A skin's LODs represent alternative poses of the same garment/body part.
   void Skin(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Diz.Skinning.AbstractSkin> levels){
    if(levels==null||levels.Length<2)return;
    ++key;
    for(int i=0;i<levels.Length;i++){
     var mesh=levels[i]?.SkinnedMeshRenderer;
     if(mesh)slots.TryAdd(mesh.GetInstanceID(),(key,i));
    }
   }
   foreach(var skin in actor.GetComponentsInChildren<EFT.Visual.LoddedSkin>(true))if(skin)Skin(skin._lods);
   foreach(var dress in actor.GetComponentsInChildren<EFT.Visual.SkinDress>(true))if(dress)Skin(dress._lods);
   // Unity groups may have many distinct pieces in the same level.
   foreach(var group in actor.GetComponentsInChildren<LODGroup>(true)){
    if(!group||group.lodCount<2)continue;
    var levels=group.GetLODs();++key;
    for(int i=0;i<levels.Length;i++){
     var renderers=levels[i].renderers;
     if(renderers!=null)foreach(var r in renderers)if(r)slots.TryAdd(r.GetInstanceID(),(key,i));
    }
   }
   foreach(var mesh in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
    if(!mesh||!mesh.sharedMesh)continue;
    if(slots.TryGetValue(mesh.GetInstanceID(),out var slot))parts.Add((mesh,slot.group,slot.lod));
    else parts.Add((mesh,++key,0));
   }
  }
  public float refresh;
  public bool present;
 }
 static readonly List<(SkinnedMeshRenderer mesh,int group,int priority)> candidates=new();
 static readonly List<Friend> friends=new();
 static readonly List<(SkinnedMeshRenderer mesh,int subs)> visibleParts=new();
 static RenderTexture silhouette;
 static Material border,cutout;
 static CommandBuffer commands;
 static int outlinedFrame=-1;
 static float retryOutline;
 static bool aimWarning;
 static Camera View(){
  var cam=EFT.CameraControl.CameraManager.Instance?.Camera;
  return cam&&cam.isActiveAndEnabled?cam:Camera.main;
 }
 static bool IsMate(Player p)=>p&&me&&p!=me&&!p.IsYourPlayer&&p.HealthController?.IsAlive==true&&HudRules.Squad(me.GroupId,p.GroupId,p.IsAI,false);
 static Texture2D mateArrow;
 static Texture2D ArrowMask(){
  if(mateArrow)return mateArrow;
  const int n=96;
  var pixels=new Color[n*n];
  for(int y=0;y<n;y++)for(int x=0;x<n;x++){
   float u=Math.Abs(x-47.5f),v=95-y;
   if(u<=v*.43f&&v<=65+u*.57f)pixels[y*n+x]=Color.white;
  }
  mateArrow=new Texture2D(n,n,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
  mateArrow.SetPixels(pixels);mateArrow.Apply(true,true);return mateArrow;
 }
 static void ReadMate(Friend f){
  var p=f.actor;
  try{
   f.nick??=p.Profile?.Nickname;
   var hp=p.HealthController.GetBodyPartHealth(EBodyPart.Common,false);
   int cap=Mathf.RoundToInt(hp.Maximum),value=Mathf.CeilToInt(hp.Current);
   if(cap>0&&value>=0){
    if(f.life!=value||f.limit!=cap)f.health=value+" / "+cap;
    f.life=value;f.limit=cap;
   }else f.limit=0;
  }catch{f.limit=0;}
  if(now<f.effectsAt)return;
  f.effectsAt=now+.35f;
  int flags=0;
  try{
   foreach(var effect in p.HealthController.GetAllActiveEffects(EBodyPart.Common)){
    int index=HudRules.StatusIndex(effect?.Type?.Name);
    if(index>=0)flags|=1<<index;
   }
   f.status=flags;
  }catch{f.status=0;}
 }
 static string EffectName(int i)=>i switch{
  0=>Plugin.L("Heavy bleed","大出血","Сил. кров."),
  1=>Plugin.L("Bleeding","出血","Кровот."),
  2=>Plugin.L("Toxic","中毒","Яд"),
  3=>Plugin.L("Fracture","骨折","Перелом"),
  4=>Plugin.L("Dehydrated","脱水","Жажда"),
  5=>Plugin.L("Exhausted","力竭","Усталость"),
  6=>Plugin.L("Pain","疼痛","Боль"),
  7=>Plugin.L("Tremor","震颤","Тремор"),
  8=>Plugin.L("Concussed","脑震荡","Контузия"),
  9=>Plugin.L("Painkiller","镇痛","Обезбол."),
  10=>Plugin.L("Regen","恢复","Реген."),
  _=>Plugin.L("Stim","针剂","Стим.")
 };
 static void SquadList(float x,float yaw,float opacity,bool demo=false){
  int row=0;
  foreach(var f in demo?demoFriends:friends){
   if(!demo&&(!f.present||!f.actor)||row>=4)continue;
   var delta=demo?SampleDirection(row,yaw):f.actor.Position-me.Position;
   int meters=Mathf.RoundToInt(delta.magnitude);
   if(meters!=f.meters){f.meters=meters;f.range=meters+" m";}
   float y=row++*62,join=y+34;
   float ratio=HudRules.Ratio(f.life,f.limit);
   int tint=f.limit<=0?0xb7c4c7:ratio<.4f?0xff8270:ratio<.65f?0xffc660:Tint(Shade.Squad,0x91f5d5);
   Box(x+25,y,215,29,0x071013,Math.Max(.48f,opacity));
   Box(x+29,join-5,211,5,0x68787b,.75f);
   if(ratio>0)Box(x+29,join-5,211*ratio,5,tint);
   GUI.color=new Color((tint>>16)/255f,(tint>>8&255)/255f,(tint&255)/255f);
   GUI.DrawTexture(new Rect(x,y,40,34),SlantedTab());
   Box(x+240,join-5,1.5f,5,White,.8f);
   BarLabel(x+6,y+17,32,f.number,18,new Color(.04f,.1f,.12f));
   Readout(x+45,y+3,118,f.nick??"—",16);
   Readout(x+188,y+4,47,f.range,14,Tint(Shade.Squad,0xb5fff0),1,true,TextAnchor.MiddleRight);
   var center=new Vector2(x+176,y+15);
   if(delta.x*delta.x+delta.z*delta.z>.01f){
    float angle=HudRules.Offset(yaw,Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg);
    var saved=GUI.matrix;
    try{
     GUI.matrix=saved*Matrix4x4.TRS(new Vector3(center.x,center.y,0),Quaternion.Euler(0,0,angle),Vector3.one)*Matrix4x4.Translate(new Vector3(-12,-12,0));
     GUI.color=new Color(0,0,0,.8f);GUI.DrawTexture(new Rect(1,1,22,22),ArrowMask());
     GUI.color=Ink(Shade.Squad,new Color(.57f,.99f,.88f));GUI.DrawTexture(new Rect(3,3,18,18),ArrowMask());
    }finally{GUI.matrix=saved;}
   }else Box(center.x-2,center.y-2,4,4,Tint(Shade.Squad,0x91f5d5));
   Box(x+30,join,66,18,0x071217,.74f);
   Readout(x+31,join-1,64,f.limit>0?f.health:"—",12,White,1,true,TextAnchor.MiddleCenter);
   int shown=0,extra=0;
   for(int i=0;i<12;i++){
    if((f.status&(1<<i))==0)continue;
    if(shown>=2){extra++;continue;}
    float sx=x+99+shown++*62;
    int color=i<3?0xff7972:i<9?0xffc660:i==11?0xa2dfff:0x88fbd1;
    Box(sx,join,60,18,0x071217,.8f);
    bool sign=i<=1||i==3||i>=9;
    if(i<=1||i>=9){
     GUI.color=new Color((color>>16)/255f,(color>>8&255)/255f,(color&255)/255f);
     GUI.DrawTexture(new Rect(sx+2,join+3,12,12),Icon(i<=1?2:0));
    }else if(i==3){
     var prior=GUI.matrix;
     try{
      GUI.matrix=prior*Matrix4x4.TRS(new Vector3(sx+8,join+9,0),Quaternion.Euler(0,0,-40),Vector3.one);
      Box(-2,-6,3,5,color);Box(0,0,3,6,color);
     }finally{GUI.matrix=prior;}
    }
    Readout(sx+(sign?14:1),join-1,sign?45:58,EffectName(i),12,color,1,true,TextAnchor.MiddleCenter);
   }
   if(extra>0)Readout(x+224,join-1,24,"+"+extra,11);
  }
  GUI.color=Color.white;
 }
 static void UpdateFriends(){

  foreach(var f in friends)f.present=false;
  if(Plugin.team.Value||Plugin.compass.Value&&Plugin.markers.Value||Plugin.outlines.Value){
   var list=world.AllAlivePlayersList;
   for(int i=0;i<list.Count;i++){
    var p=list[i];if(!IsMate(p))continue;
    Friend f=null;
    foreach(var cached in friends)if(cached.actor==p){f=cached;break;}
    if(f==null){f=new Friend{actor=p};friends.Add(f);}
    if(f.present)continue;
    f.present=true;

   }
  }
  for(int i=friends.Count-1;i>=0;i--)if(!friends[i].present)friends.RemoveAt(i);
  if(Plugin.team.Value)foreach(var f in friends){
   if(f.slot==0){
    int slot=1;
    while(friends.Exists(other=>other.slot==slot))slot++;
    if(f.slot!=slot||f.number.content==null)f.number.Update(slot.ToString("00"));
    f.slot=slot;
   }
   ReadMate(f);
  }
  if(!Plugin.outlines.Value||friends.Count==0){
   if(outlineCallback!=null||commands!=null)FreeOutline();
  }
  else if(now>=retryOutline&&outlineCallback==null){
   Camera.CameraCallback cb=(Action<Camera>)RenderFriends;
   Camera.onPostRender+=cb;
   outlineCallback=cb;
  }
 }
 static readonly List<Vector2> pinPositions=new();
 static readonly Texture2D[] pinMasks=new Texture2D[3];
 static Texture2D PinMask(int direction){
  int slot=direction+1;
  if(pinMasks[slot])return pinMasks[slot];
  const int n=96;
  var pixels=new Color[n*n];
  for(int y=0;y<n;y++)for(int x=0;x<n;x++){
   float u=(x+.5f)*12/n-6,v=Math.Abs((y+.5f)*12/n-6);
   float d;
   if(direction==0){
    // Rounded square rotated 45 degrees, measured in HUD units.
    float dx=Math.Max(0,Math.Abs(u+v)*.707107f-2.25f);
    float dy=Math.Max(0,Math.Abs(u-v)*.707107f-2.25f);
    d=Mathf.Sqrt(dx*dx+dy*dy)-1.65f;
   }else{
    float a=direction*u-1.7f,t=Mathf.Clamp((v-a)*.5f,0,3.2f);
    d=Mathf.Sqrt((a+t)*(a+t)+(v-t)*(v-t))-1.08f;
   }
   pixels[y*n+x]=new Color(1,1,1,Mathf.Clamp01(.5f-d*1.6f));
  }
  var mask=new Texture2D(n,n,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
  mask.SetPixels(pixels);mask.Apply(true,true);return pinMasks[slot]=mask;
 }
 internal static void DrawPin(float x,float y,int direction,int tint){
  var tex=PinMask(direction);
  var prior=GUI.color;
  GUI.color=new Color(.02f,.06f,.08f,.74f);
  GUI.DrawTexture(new Rect(x-7.25f,y-6.75f,14.5f,14.5f),tex);
  GUI.color=new Color((tint>>16)/255f,(tint>>8&255)/255f,(tint&255)/255f);
  GUI.DrawTexture(new Rect(x-6,y-6,12,12),tex);
  GUI.color=prior;
 }
 static readonly string[] pinMeters=new string[2048];
 static Vector3 SampleDirection(int row,float yaw){
  float angle=(yaw+(row==0?-38:row==1?22:123))*Mathf.Deg2Rad;
  return new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*(row==0?7:row==1?23:40);
 }
 static void Pins(float cx,float h,bool demo=false){
  pinPositions.Clear();
  int sampleRow=0;
  foreach(var f in demo?demoFriends:friends){
   var p=f.actor;if(!demo&&(!p||!f.present))continue;
   var d=demo?SampleDirection(sampleRow++,bearing):p.Position-me.Position;
   if(d.sqrMagnitude<.01f)continue;
   float delta=HudRules.Offset(bearing,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg);
   float x=cx+Mathf.Clamp(delta,-60,60)*4.5f;
   int tint=Tint(Shade.Pin,0x78ffe4);
   DrawPin(x,h-65,0,tint);
   if(Math.Abs(delta)>60)DrawPin(x+Math.Sign(delta)*10,h-65,Math.Sign(delta),tint);
   float y=h-91;
   for(int i=0;i<pinPositions.Count;i++){
    var mark=pinPositions[i];
    if(Math.Abs(mark.x-x)<42 && Math.Abs(mark.y-y)<16){y-=16;i=-1;}
   }
   pinPositions.Add(new Vector2(x,y));
   int m=Mathf.RoundToInt(d.magnitude);
   WeaponText(x-14,y,52,(uint)m<pinMeters.Length?(pinMeters[m]??=m+"m"):m+"m",12,tint);
  }
 }
 static bool projectionLogged;
 static void Aim(Camera cam,float w,float h,ref Vector2 anchor){
  try{
   var fc=me.HandsController?.TryCast<Player.FirearmController>();
   if(fc==null||fc.IsAiming||fc.IsInLauncherMode())return;
   // Track the rendered barrel even during recoil, never the previous projectile.
   var port=fc.CurrentFireport;if(port==null)return;
   var origin=port.position;
   var dir=fc.WeaponDirection.normalized;
   var axis=-port.up.normalized;
   if(Vector3.Dot(axis,dir)>.95f)dir=axis;
   if(dir.sqrMagnitude<.9f||Vector3.Dot(dir,cam.transform.forward)<=0)return;
   var point=origin+dir*500;
   if(Physics.Raycast(origin,dir,out RaycastHit hit,500,EFTHardSettings.Instance.GunshotMask.value,QueryTriggerInteraction.Ignore))point=hit.point;
   // Project straight into full-screen HUD coordinates, independent of internal render size.
   var clip=cam.projectionMatrix*(cam.worldToCameraMatrix*new Vector4(point.x,point.y,point.z,1));
   if(!HudRules.Project(clip.x,clip.y,clip.w,w,h,out float x,out float y))return;
   anchor=new Vector2(x,y);
   float opacity=Plugin.hits.Value&&Plugin.clearSight.Value&&Plugin.dimReticle.Value?
    HudRules.AimOpacity(Time.unscaledTime-pulseAt,pulseKind,Plugin.hitX.Value,Plugin.hitY.Value):1;
   DrawReticleAt(anchor+placed[9].center-new Vector2(w/2,h/2),placed[9].width/42,opacity);
   if(!projectionLogged){
    projectionLogged=true;
    Debug.Log("[Resonance HUD] view "+cam.name+" rect="+cam.rect+" screen="+Screen.width+"x"+Screen.height+" muzzle="+x/w+","+y/h);
   }
  }catch(Exception e){if(!aimWarning)Debug.LogWarning("[Resonance HUD] muzzle "+e);aimWarning=true;}
 }
 internal static void ReticleAt(float x,float y,Reticle style,float opacity=1){
   void Box(float bx,float by,float w,float h,int c,float a=1)=>Hud.Box(bx,by,w,h,c,a*opacity);
   if(style==Reticle.Original||style==Reticle.Black){
    for(int j=-3;j<=3;j++){
     int r=Math.Abs(j)==3?1:Math.Abs(j)==2?2:3;
     Box(x-r-.5f,y+j-.5f,2*r+1,1,style==Reticle.Black?Tint(Shade.Aim,0x080d10):0x080d10,style==Reticle.Black?1:.88f);
    }
    if(style==Reticle.Original)Box(x-1.5f,y-1.5f,3,3,Tint(Shade.Aim,0xfaffed));
    return;
   }
   if(style==Reticle.Cross||style==Reticle.Open){
    float gap=style==Reticle.Open?4:0;
    for(int i=0;i<2;i++){
     float r=i==0?1.75f:.85f;
     int col=i==0?0x102028:Tint(Shade.Aim,0xffffff);
     float len=11-gap-i;
     Box(x-gap-len,y-r,len,2*r,col);Box(x+gap,y-r,len,2*r,col);
     Box(x-r,y-gap-len,2*r,len,col);Box(x-r,y+gap,2*r,len,col);
    }
    return;
   }
   if(style==Reticle.Ring){
    for(int j=-8;j<=8;j++){
     float outer=Mathf.Sqrt(72-j*j);
     float inner=Mathf.Sqrt(Mathf.Max(0,42-j*j));
     Box(x-outer,y+j-.5f,outer-inner,1,Tint(Shade.Aim,0xffdc74));
     Box(x+inner,y+j-.5f,outer-inner,1,Tint(Shade.Aim,0xffdc74));
    }
    Box(x-1,y-1,2,2,White);return;
   }
   // Bright on dark surfaces, saturated cyan on snow and bright skies.
   Box(x-2.5f,y-1.5f,5,3,Tint(Shade.Aim,0x21f6ed));
   Box(x-1.5f,y-2.5f,3,5,Tint(Shade.Aim,0x21f6ed));
   Box(x-1,y-1,2,2,0xffffff);
   Box(x-13,y-1,7,2,Tint(Shade.Aim,0x00bacc),.94f);
   Box(x+6,y-1,7,2,Tint(Shade.Aim,0x00bacc),.94f);
   Box(x-10,y-.5f,4,1,Tint(Shade.Aim,0xc5ffff));
   Box(x+6,y-.5f,4,1,Tint(Shade.Aim,0xc5ffff));
 }
 static Camera.CameraCallback outlineCallback;
 static int outlineCamera;
 static Rect outlineRect;
 static void FreeOutline(){
  if(outlineCallback!=null){
   Camera.onPostRender-=outlineCallback;
   outlineCallback=null;
  }
  ReleaseMask();
 }
 static void ReleaseMask(){
  candidates.Clear();
  visibleParts.Clear();
  if(commands!=null){commands.Release();commands=null;}
  if(silhouette){silhouette.Release();Object.Destroy(silhouette);silhouette=null;}
  if(border)Object.Destroy(border);if(cutout)Object.Destroy(cutout);
  border=cutout=null;outlinedFrame=-1;
 }
 static Material MaskMaterial(Shader shader,Color color){
  var mat=new Material(shader);
  mat.SetInt("_SrcBlend",(int)BlendMode.One);mat.SetInt("_DstBlend",0);
  mat.SetInt("_Cull",0);mat.SetInt("_ZWrite",0);mat.SetInt("_ZTest",(int)CompareFunction.Always);
  mat.SetColor("_Color",color);return mat;
 }
 // Sample the camera and skinned renderers together, before GUI repaint.
 static void RenderFriends(Camera cam){
  try{
   if(!cam||!me||friends.Count==0||now<retryOutline||!Plugin.outlines.Value||
      Cursor.visible||cam!=View()||Plugin.mode.Value==HudMode.Vanilla)return;
   int frame=Time.frameCount,id=cam.GetInstanceID();
   int width=Math.Max(1,Screen.width),height=Math.Max(1,Screen.height);
   if(silhouette&&HudRules.FreshOutline(outlinedFrame,frame,outlineCamera,id,
      silhouette.width,silhouette.height,width,height))return;
   if(silhouette&&(silhouette.width!=width||silhouette.height!=height))ReleaseMask();
   var viewport=cam.rect;
   if(viewport.width<=0||viewport.height<=0)return;
   outlinedFrame=-1;
   {
    visibleParts.Clear();
    foreach(var f in friends){
     var p=f.actor;
     if(!f.present||!IsMate(p)||!p.gameObject.activeInHierarchy)continue;
     var pos=cam.WorldToViewportPoint(p.Position+Vector3.up);
     if(pos.z<=0||pos.x<-.3f||pos.x>1.3f||pos.y<-.5f||pos.y>1.5f)continue;
     if(now>=f.refresh){f.refresh=now+2;f.RefreshParts();}
     f.selected.Clear();
     candidates.Clear();
     foreach(var part in f.parts){
      var mesh=part.mesh;
      if(!mesh||!mesh.enabled||!mesh.gameObject.activeInHierarchy||mesh.forceRenderingOff||
         mesh.shadowCastingMode==ShadowCastingMode.ShadowsOnly)continue;
      int priority=HudRules.SkinPriority(part.lod,mesh.isVisible);
      if(!f.selected.TryGetValue(part.group,out int prior)||priority<prior)f.selected[part.group]=priority;
      candidates.Add((mesh,part.group,priority));
     }
     foreach(var part in candidates){
      if(f.selected[part.group]!=part.priority)continue;
      var shared=part.mesh.sharedMesh;
      if(shared)visibleParts.Add((part.mesh,shared.subMeshCount));
     }
    }
    if(visibleParts.Count==0)return;
    if(!silhouette){
     var shader=Shader.Find("Hidden/Internal-Colored");
     if(!shader||!shader.isSupported)throw new InvalidOperationException("outline shader unavailable");
     border=MaskMaterial(shader,Color.white);cutout=MaskMaterial(shader,Color.clear);
     commands=new CommandBuffer();
     silhouette=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32);
     silhouette.filterMode=FilterMode.Point;
     if(!silhouette.Create())throw new InvalidOperationException("outline texture unavailable");
    }
    commands.Clear();commands.SetRenderTarget(new RenderTargetIdentifier(silhouette));
    commands.ClearRenderTarget(false,true,Color.clear);commands.SetViewport(new Rect(0,0,width,height));
    var view=cam.worldToCameraMatrix;var proj=cam.projectionMatrix;
    float step=height>=1800?4f:2f;
    for(int pass=0;pass<5;pass++){
     var shift=Matrix4x4.identity;
     shift.m03=(pass==0?-step:pass==1?step:0)/width;
     shift.m13=(pass==2?-step:pass==3?step:0)/height;
     commands.SetViewProjectionMatrices(view,shift*proj);
     foreach(var part in visibleParts)for(int sub=0;sub<part.subs;sub++)
      commands.DrawRenderer(part.mesh,pass==4?cutout:border,sub,0);
    }
    Graphics.ExecuteCommandBuffer(commands);
    var r=HudRules.Output(viewport.x,viewport.y,viewport.width,viewport.height,width,height,true);
    outlineRect=new Rect(r.x,r.y,r.width,r.height);
    outlineCamera=id;
    outlinedFrame=frame;
   }
  }catch(Exception e){retryOutline=now+10;FreeOutline();Debug.LogWarning("[Resonance HUD] teammate outline "+e.Message);}
 }
 static void Outline(Camera cam){
  if(!silhouette||!HudRules.FreshOutline(outlinedFrame,Time.frameCount,outlineCamera,cam.GetInstanceID(),
    silhouette.width,silhouette.height,Screen.width,Screen.height))return;
  var prior=GUI.matrix;var color=GUI.color;
  try{
   GUI.color=Ink(Shade.Outline,new Color(.35f,1,.86f,.84f));
   GUI.matrix=Matrix4x4.identity;
   GUI.DrawTextureWithTexCoords(outlineRect,silhouette,new Rect(0,0,1,1));
  }finally{GUI.matrix=prior;GUI.color=color;}
 }
}
