using System;
using UnityEngine;
using BepInEx.Configuration;

namespace ResonanceHUD;

public sealed partial class Plugin
{
    static bool editingEdges;
    internal static ConfigEntry<bool> edgeEnabled;
    internal static ConfigEntry<int> gunEdge, grenadeEdge, edgeColor, edgeOpacity;
    const int SoftBlack = 0x080b10;

    void BindSilhouetteEdges()
    {
        const string section = "13 Silhouette";
        ConfigEntry<int> Number(string key,int start,int max) =>
            Config.Bind(section,key,start,new ConfigDescription(key,new AcceptableValueRange<int>(0,max),
                new ConfigurationManagerAttributes { Browsable=false }));
        edgeEnabled=Config.Bind(section,"Enabled",true,new ConfigDescription("Weapon and grenade outline",null,
            new ConfigurationManagerAttributes { Browsable=false }));
        gunEdge=Number("Weapon width tenths at 1440p",30,40);
        grenadeEdge=Number("Grenade width tenths at 1440p",30,40);
        edgeOpacity=Number("Opacity",78,100);
        edgeColor=Number("RGB",SoftBlack,0xffffff);
    }

    static string OutlineTitle => Localize("Silhouette outlines","剪影描边","Контуры силуэтов");
    static void EdgeSettings()
    {
        if(DrawButton(new Rect(65,376,418,40),Localize("‹ Weapon components","‹ 返回武器栏组件","‹ Элементы оружия"),false,16))
            editingEdges=false;
        if(UiSwitch(422,OutlineTitle,edgeEnabled.Value)) edgeEnabled.Value=!edgeEnabled.Value;
        int Slider(int row,string label,int value,int max,string unit="")
        {
            float y=479+row*47;
            DrawText(65,y,205,38,label+"  "+(max==40?(value/10f).ToString("0.0"):value.ToString())+unit,16,Paper);
            return Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(274,y+11,204,24),value,0,max));
        }
        void Adjust(int row,string label,ConfigEntry<int> setting,int max,string unit)
        {
            int next=Slider(row,label,setting.Value,max,unit);
            if(next!=setting.Value)setting.Value=next;
        }
        Adjust(0,Localize("Weapon","武器","Оружие"),gunEdge,40," px");
        Adjust(1,Localize("Grenade","手雷","Граната"),grenadeEdge,40," px");
        Adjust(2,Localize("Opacity","不透明度","Плотность"),edgeOpacity,100,"%");
        int rgb=edgeColor.Value;
        FillUi(66,630,46,27,RgbColor(rgb));
        DrawText(122,623,108,40,"#"+rgb.ToString("X6"),16,Paper);
        if(DrawButton(new Rect(238,622,116,39),Localize("Soft black","柔黑","Чёрный"),rgb==SoftBlack,15))rgb=SoftBlack;
        if(DrawButton(new Rect(362,622,116,39),Localize("White","白色","Белый"),rgb==0xffffff,15))rgb=0xffffff;
        int next=(Slider(4,"R",rgb>>16,255)<<16)|(Slider(5,"G",(rgb>>8)&255,255)<<8)|Slider(6,"B",rgb&255,255);
        if(next!=edgeColor.Value)edgeColor.Value=next;
        if(DrawButton(new Rect(65,818,418,42),Localize("Restore outline defaults","恢复默认描边","Сбросить контур"),false,16))
        {
            edgeEnabled.Value=true;
            gunEdge.Value=grenadeEdge.Value=30;
            edgeOpacity.Value=78;
            edgeColor.Value=SoftBlack;
        }
        DrawText(65,877,418,42,Localize("1440p reference · Hold F8 to test","按 1440p 标定 · 按住 F8 试用","1440p · Удерживайте F8"),16,Ice);
    }
}

static partial class Hud
{
    static void DrawSilhouetteEdge(Rect rect,Texture texture,Rect uv,Shade part,float opacity)
    {
        if(!Plugin.edgeEnabled.Value || Plugin.edgeOpacity.Value==0 || opacity<=0)return;
        int width=part==Shade.Gun?Plugin.gunEdge.Value:Plugin.grenadeEdge.Value;
        if(width==0)return;
        // Width is in tenths of a 1440p pixel. The HUD matrix uses 810 reference units.
        float r=width*(810f/14400f);
        float alpha=1-Mathf.Pow(1-Plugin.edgeOpacity.Value*.01f*Mathf.Clamp01(opacity),.25f);
        BattleUI.color=Plugin.RgbColor(Plugin.edgeColor.Value,alpha);
        float d=r*.70710678f;
        void Stamp(float x,float y)
        {
            BattleUI.DrawTextureWithTexCoords(new Rect(rect.x+x,rect.y+y,rect.width,rect.height),texture,uv);
        }
        Stamp(r,0); Stamp(d,d); Stamp(0,r); Stamp(-d,d);
        Stamp(-r,0); Stamp(-d,-d); Stamp(0,-r); Stamp(d,-d);
    }
}
