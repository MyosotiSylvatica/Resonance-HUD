using System;
using System.Collections.Generic;
using EFT;
using EFT.UI.DragAndDrop;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace ResonanceHUD;
static partial class Hud {

 // The native item view owns the sprite and atlas. Never release either.

 // Only the small alpha masks belong to the HUD. At most one new icon per frame.
 static readonly Dictionary<(int sprite,int texture,Rect rect), (Texture2D mask,Rect crop)> whiteIcons=new();
 static int bakedFrame=-1;
 static bool bakeUnavailable;
 static float blankRetry;
 static void ReleaseMasks(){
  foreach(var value in whiteIcons.Values)if(value.mask)Object.Destroy(value.mask);
  whiteIcons.Clear();
 }
 static bool Mask(Sprite sprite,ref Texture2D source,ref Rect rect){
  var key=(sprite.GetInstanceID(),source.GetInstanceID(),rect);
  if(whiteIcons.TryGetValue(key,out var cached)&&cached.mask){
   source=cached.mask;rect=cached.crop;return true;
  }
  if(bakeUnavailable||now<blankRetry||bakedFrame==Time.frameCount)return false;
  bakedFrame=Time.frameCount;
  RenderTexture temp=null;
  Texture2D mask=null;
  CommandBuffer buffer=null;
  var saved=RenderTexture.active;
  try{
   float scale=Math.Min(1f,560f/Math.Max(rect.width,rect.height));
   int w=Math.Max(1,Mathf.RoundToInt(rect.width*scale)),h=Math.Max(1,Mathf.RoundToInt(rect.height*scale));
   temp=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);
   buffer=new CommandBuffer();
   buffer.Blit(source,new RenderTargetIdentifier(temp),
    new Vector2(rect.width/source.width,rect.height/source.height),
    new Vector2(rect.x/source.width,rect.y/source.height));
   Graphics.ExecuteCommandBuffer(buffer);
   RenderTexture.active=temp;
   mask=new Texture2D(w,h,TextureFormat.RGBA32,true);
   mask.ReadPixels(new Rect(0,0,w,h),0,0,false);
   Color32[] pixels=mask.GetPixels32();
   var alpha=new byte[pixels.Length];
   for(int i=0;i<pixels.Length;i++){
    alpha[i]=pixels[i].a;
    pixels[i]=new Color32(255,255,255,alpha[i]);
   }
   if(!HudRules.InkBounds(alpha,w,h,out int x,out int y,out int width,out int height)){blankRetry=now+1;return false;}
   // A small weighted edge filter keeps thin sights and softens stepped corners.
   for(int row=1;row<h-1;row++)for(int col=1;col<w-1;col++){
    int i=row*w+col;
    int sides=alpha[i-1]+alpha[i+1]+alpha[i-w]+alpha[i+w];
    int corners=alpha[i-w-1]+alpha[i-w+1]+alpha[i+w-1]+alpha[i+w+1];
    pixels[i].a=(byte)((alpha[i]*12+sides*2+corners+12)/24);
   }
   mask.SetPixels32(pixels);mask.filterMode=FilterMode.Trilinear;mask.Apply(true,true);
   if(whiteIcons.Count>=24)ReleaseMasks();
   rect=new Rect(x,y,width,height);
   whiteIcons[key]=(mask,rect);source=mask;mask=null;
   return true;
  }catch(Exception e){
   bakeUnavailable=true;
   Debug.LogWarning("[Resonance HUD] white icons unavailable, using native sprites: "+e.Message);
   return false;
  }finally{
   RenderTexture.active=saved;
   if(buffer!=null)buffer.Release();
   if(temp)RenderTexture.ReleaseTemporary(temp);
   if(mask)Object.Destroy(mask);
  }
 }
 sealed class NativePicture {
  ItemIcon handle;
  float retry;
  public bool Draw(EFT.InventoryLogic.Item item,Rect slot,float alpha,bool fade=false){
   if(item==null||alpha<=0||now<retry)return false;
   var saved=GUI.color;
   try{
    handle??=ItemViewFactory.LoadItemIcon(item);
    var sprite=handle?.Sprite;
    if(!sprite||!sprite.texture)return false;
    var src=sprite.texture;var r=sprite.textureRect;
    if(r.width<=0||r.height<=0)return false;
    bool white=Mask(sprite,ref src,ref r);
    float pad=slot.width>60?4f:2f;
    float k=Math.Min((slot.width-pad*2)/r.width,(slot.height-pad*2)/r.height);
    float w=r.width*k,h=r.height*k;
    Rect dest=new Rect(slot.x+(slot.width-w)/2,slot.y+(slot.height-h)/2,w,h);
    Rect uv=new Rect(r.x/src.width,r.y/src.height,r.width/src.width,r.height/src.height);
    int slices=fade?10:1;
    for(int i=0;i<slices;i++){
     float a=alpha*(fade?Mathf.Clamp01(1.45f-i*.19f):1);
     if(a<=0)break;
     var d=new Rect(dest.x+i*w/slices,dest.y,w/slices,h);
     var v=new Rect(uv.x+i*uv.width/slices,uv.y,uv.width/slices,uv.height);
     if(white){
      GUI.color=new Color(0,0,0,.60f*a);
      GUI.DrawTextureWithTexCoords(new Rect(d.x+.7f,d.y+1,d.width,d.height),src,v);
     }
     GUI.color=white?new Color(1,.995f,.965f,.97f*a):new Color(1.65f,1.65f,1.65f,a);
     GUI.DrawTextureWithTexCoords(d,src,v);
    }
    return true;
   }catch(Exception e){handle=null;retry=now+5;IconError(e);return false;}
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
  ReleaseMasks();bakeUnavailable=false;gunView=null;gunItem=null;iconWeapon=IntPtr.Zero;checkIcon=0;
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
 static bool ShowGun(float x,float y)=>gunView?.Draw(gunItem,new Rect(x,y-68,190,68),1)==true;

 sealed class Friend {
  public Player actor;
  public readonly List<(SkinnedMeshRenderer mesh,int subs)> parts=new();
  public float refresh;
  public bool present;
 }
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
 static void UpdateFriends(){
  count=0;
  foreach(var f in friends)f.present=false;
  if(Plugin.team.Value||Plugin.markers.Value||Plugin.outlines.Value){
   var list=world.AllAlivePlayersList;
   for(int i=0;i<list.Count;i++){
    var p=list[i];if(!IsMate(p))continue;
    Friend f=null;
    foreach(var cached in friends)if(cached.actor==p){f=cached;break;}
    if(f==null){f=new Friend{actor=p};friends.Add(f);}
    if(f.present)continue;
    f.present=true;
    if(Plugin.team.Value&&count<mates.Length)mates[count++]=p.Profile.Nickname+"     "+(int)Vector3.Distance(me.Position,p.Position)+" m";
   }
  }
  for(int i=friends.Count-1;i>=0;i--)if(!friends[i].present)friends.RemoveAt(i);
  if(!Plugin.outlines.Value||friends.Count==0)FreeOutline();
  else if(now>=retryOutline&&outlineCallback==null){
   Camera.CameraCallback cb=(Action<Camera>)RenderFriends;
   Camera.onPostRender+=cb;
   outlineCallback=cb;
  }
 }
 static readonly List<Vector2> pinPositions=new();
 static void Pins(float cx,float h){
  pinPositions.Clear();
  foreach(var f in friends){
   var p=f.actor;if(!p||!f.present)continue;
   var d=p.Position-me.Position;
   if(d.sqrMagnitude<.01f)continue;
   float delta=HudRules.Offset(bearing,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg);
   float x=cx+Mathf.Clamp(delta,-60,60)*4.5f;
   const int tint=0x78ffe4;
   for(int j=-4;j<=4;j++)Box(x-4+Math.Abs(j),h-65+j,9-2*Math.Abs(j),1,tint);
   if(Math.Abs(delta)>60)for(int j=-3;j<=3;j++)Box(x+Math.Sign(delta)*(11-Math.Abs(j)),h-65+j,2,1,tint);
   float y=h-91;
   for(int i=0;i<pinPositions.Count;i++){
    var mark=pinPositions[i];
    if(Math.Abs(mark.x-x)<42 && Math.Abs(mark.y-y)<16){y-=16;i=-1;}
   }
   pinPositions.Add(new Vector2(x,y));
   WeaponText(x-14,y,52,Mathf.RoundToInt(d.magnitude)+"m",12,tint);
  }
 }
 static bool projectionLogged;
 static void Aim(Camera cam,float w,float h,ref Vector2 anchor){
  try{
   var fc=me.HandsController?.TryCast<Player.FirearmController>();
   if(fc==null||fc.IsAiming||fc.IsInLauncherMode()||fc.CurrentFireport==null)return;
   // Track the rendered barrel even during recoil, never the previous projectile.
   var port=fc.CurrentFireport;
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
   ReticleAt(x,y,Plugin.reticle.Value);
   if(!projectionLogged){
    projectionLogged=true;
    Debug.Log("[Resonance HUD] view "+cam.name+" rect="+cam.rect+" screen="+Screen.width+"x"+Screen.height+" muzzle="+x/w+","+y/h);
   }
  }catch(Exception e){if(!aimWarning)Debug.LogWarning("[Resonance HUD] muzzle "+e);aimWarning=true;}
 }
 internal static void ReticleAt(float x,float y,Reticle style){
   if(style==Reticle.Original||style==Reticle.Black){
    for(int j=-3;j<=3;j++){
     int r=Math.Abs(j)==3?1:Math.Abs(j)==2?2:3;
     Box(x-r-.5f,y+j-.5f,2*r+1,1,0x080d10,style==Reticle.Black?1:.88f);
    }
    if(style==Reticle.Original)Box(x-1.5f,y-1.5f,3,3,0xfaffed);
    return;
   }
   if(style==Reticle.Cross||style==Reticle.Open){
    float gap=style==Reticle.Open?4:0;
    for(int i=0;i<2;i++){
     float r=i==0?1.75f:.85f;
     int col=i==0?0x102028:0xffffff;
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
     Box(x-outer,y+j-.5f,outer-inner,1,0xffdc74);
     Box(x+inner,y+j-.5f,outer-inner,1,0xffdc74);
    }
    Box(x-1,y-1,2,2,White);return;
   }
   // Bright on dark surfaces, saturated cyan on snow and bright skies.
   Box(x-2.5f,y-1.5f,5,3,0x21f6ed);
   Box(x-1.5f,y-2.5f,3,5,0x21f6ed);
   Box(x-1,y-1,2,2,0xffffff);
   Box(x-13,y-1,7,2,0x00bacc,.94f);
   Box(x+6,y-1,7,2,0x00bacc,.94f);
   Box(x-10,y-.5f,4,1,0xc5ffff);
   Box(x+6,y-.5f,4,1,0xc5ffff);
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
   int width=Math.Max(1,Screen.width),height=Math.Max(1,Screen.height);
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
     if(now>=f.refresh){
      f.refresh=now+2;f.parts.Clear();
      foreach(var mesh in p.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
       if(!mesh||!mesh.sharedMesh)continue;
       f.parts.Add((mesh,mesh.sharedMesh.subMeshCount));
      }
     }
     // Prefer renderers Unity actually drew. Keep an occluded teammate eligible
     // when the entire actor is hidden behind geometry.
     int start=visibleParts.Count;
     bool seen=false;
     foreach(var part in f.parts){
      var mesh=part.mesh;
      if(!mesh||!mesh.enabled||!mesh.gameObject.activeInHierarchy||mesh.forceRenderingOff)continue;
      bool visible=mesh.isVisible;
      if(visible&&!seen){visibleParts.RemoveRange(start,visibleParts.Count-start);seen=true;}
      if(seen&&!visible)continue;
      var shared=mesh.sharedMesh;
      if(shared)visibleParts.Add((mesh,shared.subMeshCount));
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
    outlineCamera=cam.GetInstanceID();
    outlinedFrame=Time.frameCount;
   }
  }catch(Exception e){retryOutline=now+10;FreeOutline();Debug.LogWarning("[Resonance HUD] teammate outline "+e.Message);}
 }
 static void Outline(Camera cam){
  if(!silhouette||!HudRules.FreshOutline(outlinedFrame,Time.frameCount,outlineCamera,cam.GetInstanceID(),
    silhouette.width,silhouette.height,Screen.width,Screen.height))return;
  var prior=GUI.matrix;var color=GUI.color;
  try{
   GUI.color=new Color(.35f,1,.86f,.84f);
   GUI.matrix=Matrix4x4.identity;
   GUI.DrawTextureWithTexCoords(outlineRect,silhouette,new Rect(0,0,1,1));
  }finally{GUI.matrix=prior;GUI.color=color;}
 }
}
