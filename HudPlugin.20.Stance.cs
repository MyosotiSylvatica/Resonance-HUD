using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using EFT;
using EFT.UI;
using UnityEngine;
using UnityEngine.UI;
using static ResonanceHUD.Plugin;
namespace ResonanceHUD;

public sealed partial class Plugin
{
    internal static ConfigEntry<int> stanceLayout;
    internal static ConfigEntry<bool> limbHitEnabled,limbCareEnabled,moveBody,replacePose,moveCommand;
}
static partial class Hud
{
    static bool CustomStance => Plugin.mode.Value==HudMode.Full && StanceFlags!=0;
    static int StanceFlags => (moveBody.Value?1:0)|(replacePose.Value?2:0)|(stanceLayout.Value>0?4:0)|(statusRow.Value?8:0);
    static int boundFlags;
    static BattleStancePanel poseSource;
    static CharacterHealthPanel healthSource;
    static readonly List<Graphic> hiddenPoseGraphics=new();
    static readonly float[] ownParts=new float[7];
    static bool sprintLocked;
    static float handLevel,legLevel,poseHeight,walkLevel;
    static Sprite noiseSprite;
    static bool poseReady,careWarning;
    static readonly float[] priorLimbHp=new float[7],limbFlashAt=new float[7];
    static int carePart=-1;
    static float careStart;
    static int CurrentCarePart(Player player)
    {
        try
        {
            var meds=player.HandsController?.TryCast<Player.MedsController>();
            if(meds==null || meds.FailedToApply)return -1;
            var op=meds.CurrentOperation;
            if(op==null || op._finished)return -1;
            var queue=op._bodyPartQueue;
            EBodyPart part;
            if(queue!=null && queue.Count>0)part=queue.Peek();
            else
            {
                var targets=meds._bodyParts;
                if(targets.Length!=1)return -1;
                part=targets[0];
            }
            return Array.IndexOf(targetParts,part,0,7);
        }
        catch(Exception e)
        {
            if(!careWarning)Debug.LogWarning("[Resonance HUD] treatment target: "+e.Message);
            careWarning=true;
            return -1;
        }
    }
    static Texture2D cellLight,armMark;

    static float nextHintBind;
    static RectTransform quickHint;
    static Vector2 quickOriginal,quickApplied;
    static bool shiftedHint,shiftedUp,hintWarning;
    static void RestoreQuickCommand()
    {
        if(shiftedHint && quickHint)
        {
            var pos=quickHint.anchoredPosition;
            if(shiftedUp){if(Mathf.Abs(pos.y-quickApplied.y)<.1f)pos.y=quickOriginal.y;}
            else if(Mathf.Abs(pos.x-quickApplied.x)<.1f)pos.x=quickOriginal.x;
            quickHint.anchoredPosition=pos;
        }
        shiftedHint=false;
    }
    static void PositionQuickCommand(float width,float height,float scale)
    {
        try
        {
            if(!moveCommand.Value || !Retro || !VitalsEnabled){RestoreQuickCommand();return;}
            if(!quickHint){
                if(now<nextHintBind)return;
                nextHintBind=now+1;
                var ui=CommonUI.Instantiated?CommonUI.Instance:null;
                var screen=ui?ui.EftBattleUIScreen:null;
                var gestures=screen?screen._gesturesPanel:null;
                var obj=gestures?gestures._quickCommandObject:null;
                if(obj)quickHint=obj.GetComponent<RectTransform>();
                if(!quickHint)return;
            }
            if(!quickHint.gameObject.activeInHierarchy)
            {
                RestoreQuickCommand();
                return;
            }
            if(shiftedHint && shiftedUp!=RetroStrip)RestoreQuickCommand();
            shiftedUp=RetroStrip;
            var pos=quickHint.anchoredPosition;
            if(!shiftedHint || Mathf.Abs(shiftedUp?pos.y-quickApplied.y:pos.x-quickApplied.x)>.1f)quickOriginal=pos;
            var rect=quickHint.rect;
            var a=quickHint.TransformPoint(new Vector3(rect.xMin,rect.yMin,0));
            var b=quickHint.TransformPoint(new Vector3(rect.xMax,rect.yMax,0));
            float unit=quickHint.parent.TransformVector(Vector3.right).x;
            if(unit<=0 || scale<=0 || b.x-a.x>width*scale*.5f){RestoreQuickCommand();return;}
            float left=(a.x-(shiftedUp?0:pos.x-quickOriginal.x)*unit)/scale;
            float span=Mathf.Max(84,(b.x-a.x)/scale);
            float top=height-b.y/scale,bottom=Mathf.Max(top+20,height-a.y/scale);
            if(shiftedUp){
                float uy=quickHint.parent.TransformVector(Vector3.up).y;
                if(uy<=0){RestoreQuickCommand();return;}
                float correction=(pos.y-quickOriginal.y)*uy/scale;
                top+=correction;bottom+=correction;
                float lift=0;
                for(int i=0;i<=4;i++){
                    if(i==3 || !(i switch{0=>showHealth.Value,1=>showEnergy.Value,2=>showWater.Value,_=>showWeight.Value}))continue;
                    var box=placed[i];
                    lift=Mathf.Max(lift,HudRules.HintLift(left,span,top,bottom,box.xMin,box.xMax,box.yMin,box.yMax));
                }
                if(lift<=0){RestoreQuickCommand();return;}
                float desiredY=quickOriginal.y+lift*scale/uy;
                if(Mathf.Abs(pos.y-desiredY)>.1f){pos.y=desiredY;quickHint.anchoredPosition=pos;}
                quickApplied=pos;shiftedHint=true;return;
            }
            float target=left;
            for(int i=0;i<=4;i++){
                if(i==3 || !(i switch{0=>showHealth.Value,1=>showEnergy.Value,2=>showWater.Value,_=>showWeight.Value}))continue;
                var box=placed[i];
                target=HudRules.AvoidVital(target,span,top,bottom,box.xMin,box.xMax,box.yMin,box.yMax,width);
            }
            if(target<=left){RestoreQuickCommand();return;}
            float desired=quickOriginal.x+(target-left)*scale/unit;
            if(Mathf.Abs(pos.x-desired)>.1f){
                pos.x=desired;
                quickHint.anchoredPosition=pos;
            }
            quickApplied=pos;
            shiftedHint=true;
        }
        catch(Exception e){
            RestoreQuickCommand();
            if(!hintWarning)Debug.LogWarning("[Resonance HUD] quick command: "+e.Message);
            hintWarning=true;
        }
    }
    static bool mutedOnce, mutedEffects;
    static void RestorePoseGraphics()
    {
        mutedOnce=false;
        foreach(var view in hiddenPoseGraphics) if(view)view.enabled=true;
        hiddenPoseGraphics.Clear();
    }
    static void RestoreStance()
    {
        RestoreQuickCommand();
        quickHint=null;
        RestorePoseGraphics();
        poseSource=null;
        healthSource=null;
        poseReady=false;
        carePart=-1;
        noiseSprite=null;
    }
    static void ReleaseStanceArt()
    {
        if(cellLight)UnityEngine.Object.Destroy(cellLight);
        if(armMark)UnityEngine.Object.Destroy(armMark);
        cellLight=armMark=null;
    }
    static void MuteGraphics(Component panel,bool stancePanel)
    {
        var voice=poseSource._voipPanel;
        var bipod=poseSource._bipodPanel;
        foreach(var view in panel.GetComponentsInChildren<Graphic>(true))
        {
            if(!view || !view.enabled)continue;
            if(stancePanel && ((voice && view.transform.IsChildOf(voice.transform)) ||
                (bipod && view.transform.IsChildOf(bipod.transform))))continue;
            if(stancePanel){
                bool stamina=stanceLayout.Value>0;
                if(!stamina && !replacePose.Value)continue;
                if(stamina!=replacePose.Value){
                    var t=view.transform;
                    var speed=poseSource._speedSlider;
                    var sound=poseSource._noiseLevel?.Image;
                    bool lower=(speed && t.IsChildOf(speed.transform)) || (sound && t==sound.transform)
                        || (feetBar && (t==feetBar || (feetBar.parent!=stance && t.IsChildOf(feetBar.parent))))
                        || (handsBar && (t==handsBar || (handsBar.parent!=stance && t.IsChildOf(handsBar.parent))));
                    if(lower!=stamina)continue;
                }
            }else{
                var effects=healthSource._effectsPanel;
                bool isEffect=effects && view.transform.IsChildOf(effects.transform);
                if(isEffect ? !mutedEffects : !moveBody.Value)continue;
            }
            hiddenPoseGraphics.Add(view);
            view.enabled=false;
        }
    }

    static void SampleStance(Player p)
    {
        if(!CustomStance || !stance || !CommonUI.Instantiated || (!Plugin.NeedsGui && Cursor.visible))
        {
            if(poseReady || hiddenPoseGraphics.Count>0)RestoreStance();
            return;
        }
        try
        {
            var screen=CommonUI.Instance.EftBattleUIScreen;
            var panel=screen?screen._battleStancePanel:null;
            if(!panel || panel._player!=p || !panel._handsFillImage || !panel._sprintFillImage ||
                !NativeBodyReady(now) || screen._characterHealthPanel!=nativePanel)
            {
                RestoreStance();
                return;
            }
            if(poseSource!=panel || healthSource!=nativePanel || boundFlags!=StanceFlags)
            {
                RestoreStance();
                boundFlags=StanceFlags;
                poseSource=panel;
                healthSource=nativePanel;
            }
            var hc=p.HealthController;
            int target=moveBody.Value && limbCareEnabled.Value?CurrentCarePart(p):-1;
            if(target!=carePart){carePart=target;careStart=now;}
            if(moveBody.Value)for(int i=0;i<7;i++)
            {
                var h=hc.GetBodyPartHealth(targetParts[i],false);
                float loss=priorLimbHp[i]-h.Current;
                if(!poseReady || !limbHitEnabled.Value)limbFlashAt[i]=-10;
                else if(HudRules.StartLimbFlash(loss,now-limbFlashAt[i]))limbFlashAt[i]=now;
                priorLimbHp[i]=h.Current;
                ownParts[i]=HudRules.DestroyedLimb(hc.IsBodyPartDestroyed(targetParts[i]),h.Current,h.Maximum)
                    ? 0f : Mathf.Max(.001f,Mathf.Clamp01(h.Current/Mathf.Max(1,h.Maximum)));
            }
            handLevel=panel._handsFillImage.fillAmount;
            var sprint=panel._sprintFillImage;
            legLevel=sprint.fillAmount;
            var physical=p.Physical;
            var exhausted=panel._exhaustedFillSprite;
            sprintLocked=(exhausted && (sprint.overrideSprite ?? sprint.sprite)==exhausted)
                || (physical!=null && !physical.Sprinting && (physical.Exhausted || !physical.CanSprint));
            poseHeight=HudRules.PoseMark(p.PoseLevel,p.IsInPronePose);
            walkLevel=panel._speedSlider?panel._speedSlider.normalizedValue:0;
            var noise=panel._noiseLevel?.Image;
            noiseSprite=noise?noise.sprite:null;
            poseReady=true;

        }
        catch(Exception e){RestoreStance();WarnEffects(e);}
    }
    static void StanceTexture(Texture tex,Rect rect,int rgb,float alpha=1)
    {
        BattleUI.color=RgbColor(rgb,alpha);
        BattleUI.DrawTexture(rect,tex);
    }
    static void BuildStanceArt()
    {
        if(cellLight && armMark)return;
        var pixels=new Color[32*96];
        for(int y=0;y<96;y++)
        for(int x=0;x<32;x++)
        {
            float dy=Mathf.Max(0,Mathf.Abs(y-47.5f)-16)/11;
            float dx=(x-15.5f)/16;
            pixels[y*32+x]=new Color(1,1,1,Mathf.Exp(-.5f*dy*dy-.45f*dx*dx));
        }
        cellLight=new Texture2D(32,96,TextureFormat.RGBA32,false);
        cellLight.wrapMode=TextureWrapMode.Clamp;
        cellLight.SetPixels(pixels);cellLight.Apply(false,true);
        pixels=new Color[64*64];
        for(int y=0;y<64;y++)
        for(int x=0;x<64;x++)
        {
            float u=x/64f,v=y/64f;
            bool muscle=(u-.66f)*(u-.66f)+(v-.36f)*(v-.36f)<.0625f;
            bool forearm=v>.14f && v<.81f && Mathf.Abs(u-.12f-.32f*v)<.115f;
            if(muscle || forearm || (u>.16f && u<.69f && v>.12f && v<.38f)
                || (u>.29f && u<.6f && v>.68f && v<.9f))pixels[y*64+x]=Color.white;
        }
        armMark=new Texture2D(64,64,TextureFormat.RGBA32,true);
        armMark.SetPixels(pixels);armMark.Apply(true,true);
    }
    static void PaintStamina(float x,float y,float fraction,int rgb,bool segmented)
    {
        const float width=108;
        if(!segmented){
            DrawRectangle(x,y,width,2.8f,0x303d43,.9f);
            if(fraction>0)DrawRectangle(x,y,width*fraction,2.8f,rgb);
            return;
        }
        float gain=Retro?GlowPower:.45f;
        for(int q=0;q<16;q++)
        {
            float left=x+q*6.75f+(q==0?0:.5625f);
            float w=6.75f-(q==0||q==15?.5625f:1.125f);
            float amount=HudRules.StaminaCell(fraction,q);
            if(amount<1)DrawRectangle(left,y,w,5,0x303d43,.92f);
            if(amount<=0)continue;
            float used=w*amount;
            if(gain>0)StanceTexture(cellLight,new Rect(left,y-5,used,15),rgb,gain*.83f);
            DrawRectangle(left,y,used,5,rgb);
            if(gain>0)StanceTexture(cellLight,new Rect(left,y,used,5),0xffffff,gain*.22f);
        }
    }
    static void DrawDestroyedPart(int i,Rect box)
    {
        var part=ownImages[i];
        var image=part ? part._bodyPartImage : null;
        var sprite=image ? image.overrideSprite : null;
        if(!sprite && image)sprite=image.sprite;
        if(!sprite || !sprite.texture){RestoreStance();return;}
        var tex=sprite.texture;
        var src=sprite.textureRect;
        var uv=nativeUvs[i];
        BattleUI.color=image.color;
        BattleUI.DrawTextureWithTexCoords(box,tex,new Rect(
            (uv.width<0?src.xMax:src.xMin)/tex.width,
            (uv.height<0?src.yMax:src.yMin)/tex.height,
            (uv.width<0?-src.width:src.width)/tex.width,
            (uv.height<0?-src.height:src.height)/tex.height));
    }
    static void DrawStanceReplacement(ref Vector2 anchor,float height,float scale,bool demo)
    {
        if(!demo && (!poseReady || !poseSource || !healthSource))return;
        var saved=BattleUI.color;
        try
        {
            BuildStanceArt();
            if(!demo && boundFlags!=StanceFlags){RestoreStance();return;}
            float x=22+EdgeInset(Screen.width/scale,height),y=height-185;
            float bodyTop=replacePose.Value?y:Mathf.Min(y,anchor.y)-130;
            int primary=Retro&&!StandardColors?RetroColor:0x66caff;
            int secondary=Retro&&!StandardColors?RetroColor:0x5ae5c2;
            int neutral=Retro&&!StandardColors?RetroColor:White;
            bool native=!moveBody.Value || NativeBodyReady(Time.unscaledTime);
            if(!native && !demo){RestoreStance();return;}
            if(moveBody.Value)for(int i=0;i<7;i++)
            {
                float ratio=demo?exampleRatio[i]:ownParts[i];
                float time=Time.unscaledTime;
                float flash=demo || !limbHitEnabled.Value?0:HudRules.LimbFlash(time-limbFlashAt[i]);
                float care=!demo && limbCareEnabled.Value && i==carePart?HudRules.CarePulse(time-careStart):0;
                var normal=RgbColor(HudRules.LimbInk(ratio),ratio>=1?.72f:1);
                var green=RgbColor(0x50ff91);
                var red=RgbColor(0xff1616);
                var tint=Color.Lerp(Color.Lerp(normal,green,care),red,flash);
                BattleUI.color=tint;
                if(native)
                {
                    Rect box=nativeRects[i];
                    if(!nativeTextures[i]){RestoreStance();return;}
                    var dest=new Rect(x+70+(box.x-107)*.8f,bodyTop+box.y*.8f,box.width*.8f,box.height*.8f);
                    if(ratio<=0 && !demo){DrawDestroyedPart(i,dest);if(!poseReady)return;continue;}
                    if(care>0 || flash>0)
                    {
                        var glow=Color.Lerp(green,red,flash>0?1:0);
                        glow.a=.46f*(flash>0?flash:care);
                        BattleUI.color=glow;
                        for(int d=0;d<4;d++){
                            var halo=dest;
                            halo.x+=d==0?-1.7f:d==1?1.7f:0;
                            halo.y+=d==2?-1.7f:d==3?1.7f:0;
                            BattleUI.DrawTextureWithTexCoords(halo,nativeTextures[i],nativeUvs[i]);
                        }
                        BattleUI.color=tint;
                    }
                    if(ratio<=0)BattleUI.color=Color.black;
                    BattleUI.DrawTextureWithTexCoords(dest,nativeTextures[i],nativeUvs[i]);
                }
                else
                {
                    bool flip=i==4 || i==6;
                    if(ratio<=0)BattleUI.color=Color.black;
                    BattleUI.DrawTextureWithTexCoords(new Rect(x+(flip?53:37),bodyTop,50,123),
                        BodyMask(i<4?i:i==4?3:4,false),new Rect(flip?1:0,0,flip?-1:1,1));
                }
            }
            if(replacePose.Value){
            DrawRectangle(x,y+10,1,108,neutral,.38f);
            for(int j=0;j<=7;j++)DrawRectangle(x-1,y+10+j*15.4f,j==0||j==6||j==7?5:3,1.6f,neutral,.85f);
            float marker=y+10+(demo?.85714f:poseHeight)*107.8f;
            for(int j=0;j<5;j++)DrawRectangle(x-8+j,marker-4+j*.8f,1.1f,8-j*1.6f,primary);
            }
            if(stanceLayout.Value>0){
            if(noiseSprite && noiseSprite.texture)
            {
                var tex=noiseSprite.texture;
                var r=noiseSprite.textureRect;
                BattleUI.color=RgbColor(neutral);
                BattleUI.DrawTextureWithTexCoords(new Rect(x-3,y+129,13,13),tex,new Rect(r.x/tex.width,r.y/tex.height,r.width/tex.width,r.height/tex.height));
            }
            else DrawRectangle(x,y+133,6,5,neutral);
            float start=x+17;
            for(int j=0;j<28;j++)
            {
                float h=j%7==0?6:3;
                DrawRectangle(start+j*3.94f,y+135-h/2,1.6f,h,neutral,j<28*(demo?.5f:walkLevel)?1:.28f);
            }
            StanceTexture(armMark,new Rect(x-3,y+144,13,13),primary);
            bool locked=!demo && sprintLocked;
            if(locked)secondary=0xff453b;
            StanceTexture(Icon(1),new Rect(x-2,y+158,11,11),secondary);
            if(locked){
                float cx=start+114,cy=y+(stanceLayout.Value==2?164.5f:163.4f);
                DrawRectangle(cx-5,cy-5,10,10,0x190606,.8f);
                for(int k=-3;k<=3;k++){
                    DrawRectangle(cx+k-1,cy+k-1,2,2,secondary);
                    DrawRectangle(cx+k-1,cy-k-1,2,2,secondary);
                }
            }
            PaintStamina(start,y+148,demo?.76f:handLevel,primary,stanceLayout.Value==2);
            PaintStamina(start,y+162,demo?.48f:legLevel,secondary,stanceLayout.Value==2);
            }
            if(replacePose.Value || moveBody.Value)
                anchor=new Vector2(x,(moveBody.Value?bodyTop:y)-9);
            bool showEffects=statusRow.Value && playerIcons.Count>0;
            if(!demo && (!mutedOnce || mutedEffects!=showEffects)){
                RestorePoseGraphics();
                mutedEffects=showEffects;
                if(replacePose.Value || stanceLayout.Value>0)MuteGraphics(poseSource,true);
                if(moveBody.Value || mutedEffects)MuteGraphics(healthSource,false);
                mutedOnce=true;
            }
        }
        catch(Exception e){RestoreStance();WarnEffects(e);}
        finally{BattleUI.color=saved;}
    }
}
