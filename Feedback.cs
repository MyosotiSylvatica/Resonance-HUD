using System;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
namespace ResonanceHUD;
static class Feedback {
 static readonly string[] files={"mwhitmarker","headmarker","breakarmorr","newkillmarker","breakarmorself"};
 static readonly AudioClip[] clips=new AudioClip[5];
 static UnityWebRequest request;
 static AudioSource source;
 static int appliedVolume=-1,next,loaded,pending=-1;
 static bool own,failed;
 static float last=-1;
 internal static bool Enabled=>Plugin.hitAudio.Value&&Plugin.volume.Value>0;
 internal static string Status=>failed?Plugin.L("Unavailable","不可用","Недоступно"):next<5?Plugin.L("Loading","加载中","Загрузка"):loaded==0?Plugin.L("Built-in","内置","Встроенные"):Plugin.L("Local OGG","本地 OGG","Свои OGG")+$" {loaded}/5";
 internal static void Queue(int kind){
  if(!Enabled)return;
  if(kind==4)own=true;
  else pending=Math.Max(pending,kind);
 }
 internal static void Cancel(){pending=-1;own=false;}
 internal static void Tick(Overlay owner){
  if(failed)return;
  try{
   if(!Enabled){Cancel();if(source&&source.isPlaying)source.Stop();return;}
   int volume=Plugin.volume.Value;
   if(next>=clips.Length&&!own&&pending<0&&volume==appliedVolume)return;
   if(!source){
    appliedVolume=-1;
    source=owner.gameObject.AddComponent<AudioSource>();
    source.playOnAwake=false;source.spatialBlend=0;source.loop=false;
   }
   if(volume!=appliedVolume){source.volume=volume*.01f;appliedVolume=volume;}
   if(next<5)Load();
   if(own)Play(4);
   if(pending>=0&&(pending>=2||Time.unscaledTime-last>.034f)){
    Play(pending);last=Time.unscaledTime;
   }
  }catch(Exception e){failed=true;Debug.LogWarning("[Resonance HUD] audio "+e.Message);}
  finally{Cancel();}
 }
 static void Load(){
  try{
   if(request==null){
    string path=Path.Combine(Path.GetDirectoryName(typeof(Feedback).Assembly.Location),"Sounds",files[next]+".ogg");
    if(!File.Exists(path)){next++;return;}
    request=UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri,AudioType.OGGVORBIS);
    request.timeout=5;request.SendWebRequest();return;
   }
   if(!request.isDone)return;
   if(string.IsNullOrEmpty(request.error)){
    var clip=DownloadHandlerAudioClip.GetContent(request);
    if(clip&&clip.length>0&&clip.length<=5){
     if(clips[next])UnityEngine.Object.Destroy(clips[next]);
     clips[next]=clip;loaded++;
    }else if(clip)UnityEngine.Object.Destroy(clip);
   }
  }catch(Exception e){Debug.LogWarning("[Resonance HUD] OGG "+e.Message);}
  request?.Dispose();request=null;next++;
 }
 static void Play(int id){
  if(!clips[id]){
   const int rate=24000;
   var data=new float[id==0?2200:id==1?3400:6300];
   double f=id switch{0=>1640,1=>2360,2=>920,3=>1280,_=>420};
   var rng=new System.Random(37+id);
   for(int n=0;n<data.Length;n++){
    double t=(double)n/rate,noise=rng.NextDouble()*2-1;
    double wave=Math.Sin(2*Math.PI*f*t*(1-.68*t))+.38*Math.Sin(2*Math.PI*f*1.61*t);
    double tick=noise*Math.Exp(-t*230);
    double hit=wave*Math.Exp(-t*(id==0?74:30));
    if(id==2||id==4)hit+=noise*(Math.Exp(-t*24)+.55*Math.Exp(-Math.Abs(t-.051)*75));
    if(id==3&&t>.047)hit+=Math.Sin(2*Math.PI*1920*(t-.047))*Math.Exp(-(t-.047)*26);
    data[n]=(float)(.34*(hit+tick)*Math.Min(1,n/8.0)*Math.Min(1,(data.Length-n)/120.0));
   }
   var clip=AudioClip.Create("HUD feedback "+id,data.Length,1,rate,false);
   if(!clip.SetData((Il2CppStructArray<float>)data,0)){UnityEngine.Object.Destroy(clip);return;}
   clips[id]=clip;
  }
  source.PlayOneShot(clips[id],1f);
 }
 internal static void Stop(){
  request?.Dispose();request=null;
  if(source)UnityEngine.Object.Destroy(source);
  foreach(var clip in clips)if(clip)UnityEngine.Object.Destroy(clip);
 }
}
