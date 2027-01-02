using System;
using System.Collections.Generic;
using EFT;
using EFT.UI;
using UnityEngine;
using UnityEngine.UI;
using static ResonanceHUD.Plugin;
namespace ResonanceHUD;
static partial class Hud
{
    static StaticIcons effectsSource;
    static float lookupAt, sampleAt;
    static bool effectWarning;
    static readonly List<Sprite> playerIcons = new();
    static readonly List<(CanvasRenderer view, Color color)> poseViews = new();
    static RectTransform tintedPanel;
    static void RestorePose()
    {
        foreach(var item in poseViews)
            if(item.view) { var original=item.color; original.a=item.view.GetColor().a; item.view.SetColor(original); }
        poseViews.Clear();
        tintedPanel=null;
    }
    static void ClearPoseEffects()
    {
        RestoreStance();
        RestorePose();
        playerIcons.Clear();
        effectsSource=null;
        sampleAt=lookupAt=0;
        effectWarning=false;
    }
    static void SamplePoseEffects(Player p)
    {
        try
        {
            SampleStance(p);
            bool style=!replacePose.Value && Plugin.poseTheme.Value && Plugin.mode.Value==HudMode.Full && stance;
            if(tintedPanel!=stance || !style)
                if(poseViews.Count>0 || tintedPanel) RestorePose();
            if(style)
            {
                if(!tintedPanel)
                {
                    tintedPanel=stance;
                    foreach(var img in stance.GetComponentsInChildren<Image>(true))
                    {
                        var view=img.canvasRenderer;
                        if(view) poseViews.Add((view,view.GetColor()));
                    }
                }
                int rgb=Tint(Shade.Ammo,0x82efed);
                var color=new Color((rgb>>16&255)/255f,(rgb>>8&255)/255f,(rgb&255)/255f);
                foreach(var item in poseViews)
                    if(item.view) { color.a=item.view.GetColor().a; item.view.SetColor(color); }
            }
            if(!Plugin.statusRow.Value) {playerIcons.Clear();return;}
            if(now<sampleAt)return;
            sampleAt=now+.25f;
            playerIcons.Clear();
            if(!effectsSource && now>=lookupAt)
            {
                lookupAt=now+5;
                foreach(var source in Resources.FindObjectsOfTypeAll<StaticIcons>())
                    if(source && source.EffectIcons?.EffectIcons?.Count>0){ effectsSource=source; break; }
            }
            if(!effectsSource)return;
            var map=effectsSource.EffectIcons.EffectIcons;
            foreach(var effect in p.HealthController.GetAllActiveEffects(EBodyPart.Common))
            {
                var type=effect?.Type;
                if(type==null)continue;
                if(!map.TryGetValue(type,out var sprite) || !sprite)
                {
                    var set=effectsSource.EffectIcons;
                    sprite=HudRules.StatusIndex(type.Name) switch {
                        0=>set.HeavyBleeding,1=>set.LightBleeding,2=>set.Intoxication,
                        3=>set.Fracture,4=>set.Dehydration,5=>set.Exhaustion,
                        6=>set.Pain,7=>set.Tremor,8=>set.Contusion,9=>set.Painkiller,_=>null
                    };
                    if(!sprite)continue;
                }
                bool duplicate=false;
                foreach(var entry in playerIcons) if(entry==sprite){duplicate=true;break;}
                if(duplicate)continue;
                playerIcons.Add(sprite);
            }
        }
        catch(Exception e){WarnEffects(e);}
    }
    static void WarnEffects(Exception e)
    {
        if(!effectWarning)Debug.LogWarning("[Resonance HUD] stance effects: "+e.Message);
        effectWarning=true;
    }
    static Vector2 DrawEffectStack(Vector2 anchor,bool demo)
    {
        if(!Plugin.statusRow.Value || (!demo && !poseReady))return anchor;
        var saved=BattleUI.color;
        try
        {
            int cols=CustomStance?5:HudRules.EffectColumns(feetBar && stance && stance.gameObject.activeInHierarchy
                ? feetBar.TransformPoint(new Vector3(feetBar.rect.xMax,0,0)).x/Scale-anchor.x :126);
            int count=playerIcons.Count;
            bool mock=demo && count==0;
            if(mock)count=3;
            for(int i=0;i<count;i++)
            {
                float x=anchor.x+i%cols*25,y=anchor.y-20-i/cols*25;
                if(y<0)break;
                int ink=mock?(i==0?0xff7972:i==1?0xffc660:0x88fbd1):White;
                Texture tex;
                Rect dest=new Rect(x+2,y+2,16,16);
                Rect uv=new Rect(0,0,1,1);
                if(mock)tex=Icon(i==0?2:i==1?1:0);
                else
                {
                    var s=playerIcons[i];
                    if(!s || !s.texture)continue;
                    tex=s.texture;
                    var r=s.textureRect;
                    // Restore trimmed sprite margins in the original canvas (Unity Y is bottom-up).
                    var canvas=s.rect;
                    var offset=s.textureRectOffset;
                    float fit=17f/Mathf.Max(1f,Mathf.Max(canvas.width,canvas.height));
                    dest=new Rect(x+10+(offset.x-canvas.width*.5f)*fit,
                        y+10+(canvas.height*.5f-offset.y-r.height)*fit,r.width*fit,r.height*fit);
                    uv=new Rect(r.x/tex.width,r.y/tex.height,r.width/tex.width,r.height/tex.height);
                }
                DrawRectangle(x,y,20,20,0x071217,.76f);
                if(mock)DrawRectangle(x,y+19,20,1,ink,.9f);
                BattleUI.color=new Color((ink>>16&255)/255f,(ink>>8&255)/255f,(ink&255)/255f);
                BattleUI.DrawTextureWithTexCoords(dest,tex,uv);
            }
            anchor.y=Mathf.Max(0,anchor.y-25*((count+cols-1)/cols));
        }
        catch(Exception e){WarnEffects(e);}
        finally{BattleUI.color=saved;}
        return anchor;
    }
}
