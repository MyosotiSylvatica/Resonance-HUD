using System;
using BepInEx.Configuration;
using UnityEngine;
namespace ResonanceHUD;

public sealed partial class Plugin
{
    static Action<bool> displayManager;
    internal static bool tryingLayout;
    static bool waitRelease;
    internal static void TrialTick()
    {
        if(!expanded || displayManager==null || sectionTab!=1) return;
        bool held=BepInEx.UnityInput.Current.GetKey(KeyCode.F8);
        if(!held) waitRelease=false;
        if(tryingLayout){
            if(!held || managerVisible() || !Application.isFocused){
                tryingLayout=false;
                waitRelease=held;
                displayManager(true);
            }
        } else if(held && !waitRelease && Application.isFocused && managerVisible()
            && dropdown==0 && drag<0 && !movingTools && !sliding && !partDrag){
            CommitTint();
            displayManager(false);
            tryingLayout=!managerVisible();
        }
    }

    internal sealed class WeaponPiece
    {
        internal ConfigEntry<int> x,y,size,opacity,rgb;
        internal Rect box;
        internal int X=>partDrag && this==pieces[partIndex]?dragX:x.Value;
        internal int Y=>partDrag && this==pieces[partIndex]?dragY:y.Value;
        internal Rect Bounds(){
            var parent=Hud.placed[3];
            float unit=parent.width/(HudRules.PanelWidth+3);
            float scale=size.Value*.01f;
            var rect=new Rect(box.center.x+X-box.width*scale/2,box.center.y+Y-box.height*scale/2,box.width*scale,box.height*scale);
            if(unit<=0 || Hud.canvasW<=0 || (X==0 && Y==0 && size.Value==100))return rect;
            float left=EdgeInset(Hud.canvasW,Hud.canvasH),right=EdgeInset(Hud.canvasW,Hud.canvasH,true);
            rect.x=(HudRules.SafeClamp(parent.x+rect.x*unit,Hud.canvasW,rect.width*unit,left,right)-parent.x)/unit;
            rect.y=(Mathf.Clamp(parent.y+rect.y*unit,0,Mathf.Max(0,Hud.canvasH-rect.height*unit))-parent.y)/unit;
            return rect;
        }
    }
    internal static readonly WeaponPiece[] pieces=new WeaponPiece[8];
    internal static int pieceInk=-1;
    static int partIndex, dragX,dragY;
    static Vector2 grabPart;
    static bool partEditor,partDrag;
    static ConfigEntry<int> rightInset;
    void BindPieces()
    {
        ConfigEntry<int> Field(string name,int value,int min,int max){
            var entry=Config.Bind("12 Weapon layout",name,value,new ConfigDescription(name,new AcceptableValueRange<int>(min,max),new ConfigurationManagerAttributes{Browsable=false}));
            visualEntries.Add(entry);
            return entry;
        }
        void Add(int n,string key, Rect box){
            pieces[n]=new WeaponPiece{box=box,x=Field(key+" X",0,-6000,6000),y=Field(key+" Y",0,-3000,3000),
                size=Field(key+" Scale",100,25,300),opacity=Field(key+" Alpha",100,0,100),rgb=Field(key+" RGB",-1,-1,0xffffff)};
        }
        Add(0,"Art",new Rect(0,2,190,68));
        Add(1,"Title",new Rect(0,81,156,29));
        Add(2,"Ammo",new Rect(0,111,156,26));
        Add(3,"Mode",new Rect(193,1,71,22));
        Add(4,"Zero",new Rect(264,1,80,22));
        Add(5,"Count",new Rect(198,23,146,52));
        Add(6,"Reserve",new Rect(HudRules.ReserveStart,78,HudRules.PanelWidth-HudRules.ReserveStart,69));
        Add(7,"Rule",new Rect(0,73,344,7));
        rightInset=Field("Right inset",-1,-1,100);
        visualEntries.Add(autoWide);
        visualEntries.Add(wideInset);
    }
    static void SafeMode(int leftPct,int rightPct){
        autoWide.Value=false;
        wideInset.Value=leftPct;
        rightInset.Value=rightPct;
    }
    static int SafePercent(float w,float h,bool rightSide) => autoWide.Value?HudRules.AutoInset(w,h):
        rightSide && rightInset.Value>=0?rightInset.Value:wideInset.Value;
    internal static float SafeX(int id,float width,float height,float itemWidth,int anchor,float fallback)
    {
        float x=HudRules.DecodeAxis(anchor,width-itemWidth,fallback);
        if(id>8 || id==6 || (anchor>=0 && (autoWide.Value || rightInset.Value<0))) return x;
        return HudRules.SafeClamp(x,width,itemWidth,EdgeInset(width,height),EdgeInset(width,height,true));
    }
    static ConfigEntry<bool> PartFlag(int n)=> n switch{
        0=>gunArt,1=>gunTitle,2=>gunAmmo,3=>gunMode,4=>gunZero,5=>gunCount,6=>gunReserve,_=>gunRule};
    static string PieceName(int n)=>n switch{
        0=>Localize("Silhouette","武器剪影","Силуэт"),1=>Localize("Name","武器名称","Название"),
        2=>Localize("Caliber / ammo","口径与弹种","Патрон"),3=>Localize("Fire mode","射击模式","Режим"),
        4=>Localize("Zeroing","归零距离","Пристрелка"),5=>Localize("Rounds","弹量与膛内弹","Патроны"),
        6=>Localize("Reserves","备弹与装填","Запас"),_=>Localize("Divider","分隔线","Линия")};
    static void PieceTools()
    {
        if(DrawButton(new Rect(65,378,418,39),Localize("‹ Components","‹ 返回组件开关","‹ Компоненты"),false,16)) partEditor=false;
        for(int i=0;i<8;i++)
            if(DrawButton(new Rect(65+i%2*212,425+i/2*44,206,39),PieceName(i),i==partIndex,15))partIndex=i;
        var p=pieces[partIndex];
        DrawText(65,604,418,32,"X  "+p.X+"     Y  "+p.Y+"     "+Localize("Drag in preview","预览内拖动 · 自动保存","Перетащите"),16,Ice);
        void Adjust(int n,string name,ConfigEntry<int> item,int step,int min,int max){
            int y=640+n*44;
            DrawText(65,y,248,38,name+"   "+item.Value+"%",16,Paper);
            if(DrawButton(new Rect(326,y,72,37),"−")){if(n==0)ManualScreen();item.Value=Math.Max(min,item.Value-step);}
            if(DrawButton(new Rect(410,y,72,37),"+")){if(n==0)ManualScreen();item.Value=Math.Min(max,item.Value+step);}
        }
        Adjust(0,Localize("Scale","尺寸","Размер"),p.size,5,25,300);
        Adjust(1,Localize("Opacity","不透明度","Видимость"),p.opacity,5,0,100);
        int v=p.rgb.Value<0?0xffffff:p.rgb.Value, next=0;
        for(int j=0;j<3;j++){
            int shift=16-j*8,k=(v>>shift)&255;
            DrawText(65,730+j*34,95,30,"RGB"[j]+"  "+k,15,Paper);
            next|=Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(162,739+j*34,318,20),k,0,255))<<shift;
        }
        if(next!=v)p.rgb.Value=next;
        if(DrawButton(new Rect(65,839,206,37),Localize("Theme color","跟随配色","Цвет темы"),p.rgb.Value<0,15))p.rgb.Value=-1;
        if(DrawButton(new Rect(278,839,205,37),Localize("Reset part","复位此组件","Сброс"),false,15)){
            p.x.Value=p.y.Value=0;p.size.Value=p.opacity.Value=100;p.rgb.Value=-1;
        }
        var flag=PartFlag(partIndex);
        if(UiSwitch(878,PieceName(partIndex),flag.Value))flag.Value=!flag.Value;
    }
    static bool PieceInput(Rect stage,float k)
    {
        if(!partEditor || editorTab!=3 || !InPreview(3) || dropdown!=0) {partDrag=false;return false;}
        var group=Hud.placed[3];
        float unit=k*draftSize[3]*.01f;
        var start=stage.position+group.position*k;
        var mouse=(pointer-start)/unit;
        var e=Event.current;
        var p=pieces[partIndex];
        if(Painting && PartFlag(partIndex).Value){
            var b=p.Bounds();
            Edge(new Rect(start+b.position*unit,b.size*unit),Gold,2);
        }
        if(!GUI.enabled || movingTools || drag>=0 || (fullscreen && new Rect(toolsPos.x,toolsPos.y,470,folded?72:906).Contains(pointer) && !partDrag))return false;
        if(partDrag){
            if(e.type==EventType.MouseDrag || e.type==EventType.MouseUp){
                var pos=mouse-grabPart;
                var rect=p.Bounds();
                float x=Mathf.Clamp(pos.x,(stage.x-start.x)/unit+rect.width/2,(stage.xMax-start.x)/unit-rect.width/2);
                float y=Mathf.Clamp(pos.y,(stage.y-start.y)/unit+rect.height/2,(stage.yMax-start.y)/unit-rect.height/2);
                dragX=Mathf.RoundToInt(x-p.box.center.x);dragY=Mathf.RoundToInt(y-p.box.center.y);
                if(e.type==EventType.MouseUp){
                    var actual=p.Bounds().center-p.box.center;
                    dragX=Mathf.RoundToInt(actual.x);dragY=Mathf.RoundToInt(actual.y);
                    partDrag=false;
                    if(dragX!=p.x.Value || dragY!=p.y.Value){ManualScreen();p.x.Value=dragX;p.y.Value=dragY;}
                }
                e.Use();
            }
            if(e.type==EventType.Ignore)partDrag=false;
            return true;
        }
        if(e.type==EventType.KeyDown && PartFlag(partIndex).Value){
            int dx=e.keyCode==KeyCode.LeftArrow?-1:e.keyCode==KeyCode.RightArrow?1:0;
            int dy=e.keyCode==KeyCode.UpArrow?-1:e.keyCode==KeyCode.DownArrow?1:0;
            if(dx!=0||dy!=0){
                ManualScreen();
                var pos=p.Bounds().center-p.box.center;
                p.x.Value=Mathf.RoundToInt(pos.x)+dx;
                p.y.Value=Mathf.RoundToInt(pos.y)+dy;
                e.Use();return true;
            }
        }
        if(!stage.Contains(pointer) || !(e.type==EventType.MouseDown && e.button==0 || e.type==EventType.ScrollWheel))return false;
        for(int n=-1;n<8;n++){
            int i=n<0?partIndex:n;
            if(!PartFlag(i).Value || !pieces[i].Bounds().Contains(mouse))continue;
            partIndex=i;p=pieces[i];
            if(e.type==EventType.ScrollWheel){ManualScreen();p.size.Value=Math.Clamp(p.size.Value+(e.delta.y<0?5:-5),25,300);}
            else{grabPart=mouse-p.Bounds().center;dragX=p.x.Value;dragY=p.y.Value;partDrag=true;}
            e.Use();return true;
        }
        return false;
    }
}

static partial class Hud
{
    internal static float canvasW,canvasH;
    readonly struct PieceScope : IDisposable
    {
        readonly Matrix4x4 matrix;
        readonly Color color;
        readonly float opacity;
        readonly int ink;
        public PieceScope(int index){
            matrix=BattleUI.matrix;color=BattleUI.color;opacity=BattleUI.PanelOpacity;ink=Plugin.pieceInk;
            var p=Plugin.pieces[index];
            Plugin.pieceInk=p.rgb.Value;
            BattleUI.PanelOpacity=opacity*p.opacity.Value*.01f;
            BattleUI.color=color;
            float s=p.size.Value*.01f;
            if(p.X!=0||p.Y!=0||s!=1)
            {
                var rect=p.Bounds();
                BattleUI.matrix=matrix*Matrix4x4.TRS(new Vector3(rect.x-p.box.x*s,rect.y-p.box.y*s,0),Quaternion.identity,new Vector3(s,s,1));
            }
        }
        public void Dispose(){
            Plugin.pieceInk=ink;BattleUI.matrix=matrix;BattleUI.PanelOpacity=opacity;BattleUI.color=color;
        }
    }
}
