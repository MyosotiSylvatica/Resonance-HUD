using System;
using BepInEx.Configuration;
using UnityEngine;
namespace ResonanceHUD;

public sealed partial class Plugin
{
    static int editorTab;
    static void ManualScreen()
    {
        if(!autoWide.Value) return;
        wideInset.Value = HudRules.AutoInset(Screen.width, Screen.height);
        rightInset.Value=wideInset.Value;
        autoWide.Value = false;
    }
    static void EditorTabs()
    {
        void Tab(int n,string title)
        {
            if(!DrawButton(new Rect(65+n%5*85,214+n/5*44,79,38), title,editorTab==n,14)) return;
            editorTab=n;
            partEditor=partDrag=false;
            editingEdges=false;
            editingFont=n==4;
            GUI.FocusControl("");
            if(editingFont){fontQuery="";FilterLayoutFonts();}
        }
        Tab(0,Localize("Position","位置","Позиция"));
        Tab(1,Localize("Style","风格","Стиль"));
        Tab(2,Localize("Icons","图标","Значки"));
        Tab(3,Localize("Weapon","武器","Оружие"));
        Tab(4,Localize("Fonts","字体","Шрифт"));
        Tab(5,Localize("Compass","罗盘","Компас"));
        Tab(6,Localize("Panels","显示","Панели"));
        Tab(7,Localize("Screen","屏幕","Экран"));
        Tab(8,Localize("Colors","配色","Цвета"));
        Tab(9,Localize("More","更多","Ещё"));
    }
    static bool EditorPanel()
    {
        if(editorTab==0 || editorTab==4) return false;
        bool Cell(int col,int row,string title,bool on=false,int count=2)
        {
            float w=426f/count;
            return DrawButton(new Rect(65+col*w,420+row*51,w-8,42),title,on,15);
        }
        void Flag(int col,int row,ConfigEntry<bool> flag,string title)
        {
            if(Cell(col,row,title+(flag.Value?"  ✓":""),flag.Value)) flag.Value=!flag.Value;
        }
        void Heading(string title,int row=0) => DrawText(65,375+51*row,418,39,title,17,Ice,Left,true);
        void Number(int row,string label,ConfigEntry<int> item,int low,int high,int step)
        {
            float y=420+51*row;
            DrawText(65,y,275,42,label+"   "+item.Value,17,Paper);
            if(DrawButton(new Rect(352,y,60,42),"−")) item.Value=Math.Max(low,item.Value-step);
            if(DrawButton(new Rect(423,y,60,42),"+")) item.Value=Math.Min(high,item.Value+step);
        }
        switch(editorTab)
        {
            case 1:
                Heading(Localize("Base style","基础风格","Основа"));
                bool standard=Cell(0,0,Localize("Standard","标准版","Стандарт"),!Retro);
                if(standard || Cell(1,0,Localize("Retro","复古风格","Ретро"),Retro))
                {
                    if(standard==Retro){
                        editorStyle=true;
                        try{ChooseTheme(standard?0:1,0,vertical:retroVertical.Value);}
                        finally{editorStyle=false;}
                        presetIndex=-1;
                    }
                }
                if(!Retro){
                    Heading(Localize("Select Retro for colors and glow","选择复古风格后可调整排列、配色与荧光","Цвет и свечение доступны в ретро"),2);
                    break;
                }
                Heading(Localize("Retro · Status layout","复古 · 状态栏排列","Ретро · Положение"),2);
                if(Cell(0,2,Localize("Row","横排","В ряд"),RetroStrip)) retroVertical.Value=false;
                if(Cell(1,2,Localize("Column","竖排","Столбец"),retroVertical.Value)) retroVertical.Value=true;
                Heading(Localize("Palette","复古配色","Палитра"),4);
                for(int n=0;n<retroColors.Length;n++){
                    if(Cell(n%3,4+n/3,Hue(n),retroHue.Value==n,3)) Recolor(n);
                    FillUi(65+n%3*142,665+n/3*51,134,3,C(n==StandardHue?0xeaeadd:retroColors[n]));
                }
                if(UiSwitch(726,Localize("Glow","荧光","Свечение"),glowEnabled.Value)) glowEnabled.Value=!glowEnabled.Value;
                if(glowEnabled.Value){
                    Number(7,Localize("Intensity %","强度 %","Яркость %"),glowStrength,0,100,5);
                    Number(8,Localize("Radius","扩散半径","Радиус"),glowRadius,1,20,1);
                }
                if(Cell(0,9,Localize("Test loss","预览损失","Урон"))) Hud.TestVital(false);
                if(Cell(1,9,Localize("Test recovery","预览恢复","Лечение"))) Hud.TestVital(true);
                break;
            case 2:
                Flag(0,8,statusRow,Localize("Active effects","姿态上方状态","Эффекты"));
                Flag(1,8,poseTheme,Localize("Tint stance","姿态跟随配色","Цвет стойки"));
                Heading(Localize("Status icons","状态图标 · 可逐项混搭","Значки статуса"));
                for(int j=0;j<4;j++){
                    Heading(PartName(j==3?4:j),1+j*2);
                    for(int m=0;m<3;m++){
                        string name=m==0?Localize("Solid","实心","Сплошной"):m==1?Localize("Translucent","半透明","Прозрачный"):Localize("Outline","描边","Контур");
                        if(Cell(m,1+j*2,name,iconModes[j].Value==m,3)) iconModes[j].Value=m;
                    }
                }
                
                if(Cell(0,9,Localize("Bolt I","闪电一","Молния I"),!sharpBolt.Value)) sharpBolt.Value=false;
                if(Cell(1,9,Localize("Bolt II","闪电二","Молния II"),sharpBolt.Value)) sharpBolt.Value=true;
                break;
            case 3:
                if(editingEdges){EdgeSettings();return true;}
                if(partEditor){PieceTools();return true;}
                if(DrawButton(new Rect(65,828,418,42),OutlineTitle+"  ›",false,16))editingEdges=true;
                Flag(0,6,gunZoom,PartName(8));
                if(Cell(1,6,Localize("Edit parts ›","单独排版与配色 ›","Элементы ›")))partEditor=true;
                Heading(Localize("Weapon components","武器栏组件","Элементы оружия"));
                Flag(0, 0, weapon, Localize("Weapon panel", "武器栏总开关", "Панель оружия"));
                Flag(1, 0, hideNativeAmmo, Localize("Hide native weapon hints", "隐藏原版武器提示", "Скрыть подсказки игры"));
                Flag(0, 1, gunArt, Localize("Weapon silhouette", "武器剪影", "Силуэт оружия"));
                Flag(1, 1, gunTitle, Localize("Weapon name", "武器名称", "Название оружия"));
                Flag(0, 2, gunAmmo, Localize("Caliber and ammo", "口径与弹种", "Калибр и патрон"));
                Flag(1, 2, gunCount, Localize("Rounds and chamber", "弹量与膛内弹", "Патроны и патронник"));
                Flag(0, 3, gunMode, Localize("Fire mode", "射击模式", "Режим огня"));
                Flag(1, 3, gunZero, Localize("Zeroing", "归零距离", "Пристрелка"));
                Flag(0, 4, gunReserve, Localize("Reserves and shells", "备弹与装填示意", "Запас и заряжание"));
                Flag(1, 4, hollowMag, Localize("Magazine fill", "空心弹匣余量", "Заполнение магазинов"));
                Flag(0, 5, gunRule, Localize("Divider", "分隔线", "Разделитель"));
                Flag(1, 5, grenades, Localize("Grenade and count", "手雷与数量", "Граната и количество"));
                if(Cell(0,7,Localize("Ammo only","仅弹量","Боезапас"))) SetWeaponParts(false);
                if(Cell(1,7,Localize("Show all","显示全部","Все"))) SetWeaponParts(true);
                Heading(Localize("Hold F8 to test · release to edit","按住 F8 试用 · 松开返回编辑","Удерживайте F8 для игры"),9);
                break;
            case 5:
                Heading(Localize("Compass style","罗盘样式","Стиль компаса"));
                for(int n=0;n<5;n++)
                    if(Cell(0,n,n switch{0=>"A   "+Localize("Scale","分段","Шкала"),1=>"B   "+Localize("Arc","弧形","Дуга"),2=>"C   "+Hue(0),3=>"D   "+Localize("Thin","极简","Мини"),_=>"E   "+Localize("Retro","复古","Ретро")},compassDesign.Value==n,1)) compassDesign.Value=n;
                Flag(0,6,compass,PartName(6));
                Flag(1,6,markers,Localize("Team markers","队友标记","Метки"));
                if(UiSwitch(789,Localize("Flip compass","上下翻转","Перевернуть"),draftFlip)) draftFlip=!draftFlip;
                break;
            case 6:
                Heading(Localize("In-game visibility","游戏内显示 · 可在预览上方切换全部","Видимость в игре"));
                Flag(0,0,showHealth,PartName(0));
                Flag(1,0,showEnergy,PartName(1));
                Flag(0,1,showWater,PartName(2));
                Flag(1,1,showWeight,PartName(4));
                Flag(0,2,weapon,Localize("Weapon and optics", "武器与倍率", "Оружие и оптика"));
                Flag(1,2,grenades,PartName(5));
                Flag(0,3,stowFade,Localize("Fade when stowed", "收枪时渐隐", "Скрывать без оружия"));
                Flag(1,3,compass,PartName(6));
                Flag(0,4,markers,Localize("Compass teammates", "罗盘队友", "Отряд на компасе"));
                Flag(1,4,team,PartName(7));
                Flag(0,5,outlines,Localize("Team outlines / ADS", "队友轮廓与开镜角标", "Контуры и метки"));
                Flag(1,5,aim,PartName(9));
                Flag(0,6,hits,Localize("Hit and kill", "命中与击杀", "Попадания и убийства"));
                Flag(1,6,overlayTest,Localize("Overlay rendering", "Overlay 渲染", "Рендеринг Overlay"));
                Flag(0,7,rangeTest,Localize("Hideout range HUD", "藏身处靶场测试 HUD", "HUD в тире"));
                if(Cell(0,8,Localize("Native game UI", "游戏原生 UI", "Интерфейс игры")+" ›",false,1))editorTab=10;
                break;
            case 10:
                Heading(Localize("Native game UI · independent","游戏原生 UI · 独立保存","Интерфейс игры"));
                void Choice(int row,ConfigEntry<bool> option,string title,bool inverse=false)
                {
                    bool useMod=option.Value!=inverse;
                    if(Cell(0,row,title+" · "+Localize("Native","原生","Игра"),!useMod))option.Value=inverse;
                    if(Cell(1,row,title+" · HUD",useMod))option.Value=!inverse;
                }
                Choice(0,moveBody,Localize("Health","健康人形","Здоровье"));
                Choice(1,replacePose,Localize("Stance","姿态刻度","Стойка"));
                Choice(2,statusRow,Localize("Effects","异常状态","Эффекты"));
                Choice(3,hideNativeAmmo,Localize("Weapon hints","武器提示","Оружие"));
                Choice(4,moveCommand,Localize("Prompt position","喊话位置","Подсказка"));
                Heading(Localize("Stamina & speed","耐力与移动速度","Выносливость"),6);
                for(int j=0;j<3;j++)
                    if(Cell(j,6,j==0?Localize("Native","原生","Игра"):j==1?Localize("Thin","细双线","Линии"):Localize("Retro","复古分段","Сегменты"),stanceLayout.Value==j,3))
                        stanceLayout.Value=j;
                Flag(0,7,poseTheme,Localize("Tint stance","原生姿态染色","Цвет стойки"));
                if(Cell(0,9,Localize("‹ Panels","‹ 返回显示","‹ Панели")))editorTab=6;
                if(Cell(1,9,Localize("Restore native UI","恢复原生 UI","Вернуть UI игры"))){
                    stanceLayout.Value=0;
                    moveBody.Value=replacePose.Value=statusRow.Value=hideNativeAmmo.Value=moveCommand.Value=poseTheme.Value=false;
                }
                break;
            case 8:
                for(int g=0;g<5;g++){
                    string title=g switch{
                        0=>Localize("Vitals","状态","Статус"),1=>Localize("Weapon","武器","Оружие"),
                        2=>Localize("Tactical","战术","Тактика"),3=>Localize("Hits","命中","Удар"),_=>Localize("Damage","伤害","Урон")};
                    if(DrawButton(new Rect(65+85*g,380,79,35),title,chosen/8==g,13)){
                        CommitTint(); chosen=g*8;
                    }
                }
                for(int j=0;j<8;j++){
                    int index=chosen/8*8+j;
                    var sw=swatches[index];
                    if(Cell(j%2,j/2,Localize(sw.en,sw.zh,sw.ru),index==chosen)){
                        CommitTint();chosen=index;
                    }
                    FillUi(68+j%2*213,425+j/2*51,5,32,C(Tint((Shade)index,sw.rgb)));
                }
                int v=pending>=0?pending:Tint((Shade)chosen,swatches[chosen].rgb),next=0;
                FillUi(65,635,185,32,C(v));
                DrawText(273,635,200,32,"#"+v.ToString("X6"),18,Paper);
                for(int j=0;j<3;j++){
                    int shift=16-j*8,k=v>>shift&255;
                    DrawText(65,684+j*42,94,32,"RGB"[j]+"   "+k,16,Paper);
                    next|=Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(160,690+j*42,320,22),k,0,255))<<shift;
                }
                if(next!=v) pending=next;
                if(GUIUtility.hotControl==0) CommitTint();
                if(Cell(0,8,Localize("Reset color","恢复当前默认色","Сброс цвета"),false,1)) overrides[chosen].Value=-1;
                break;
            case 9:
                Heading(Localize("Appearance","外观细节","Оформление"));
                if(Cell(0,0,Localize("Themes & templates", "主题与模板", "Темы и шаблоны")+" ›")) NavigateToSection(100+11);
                if(Cell(1,0,Localize("Compass styles · A – E", "罗盘样式 · A – E", "Стиль компаса · A – E")+" ›")) NavigateToSection(100+9);
                if(Cell(0,1,Localize("Squad markers", "队友标记", "Метки отряда")+" ›")) NavigateToSection(100+10);
                if(Cell(1,1,Localize("Vitals", "状态栏样式", "Состояние")+" ›")) NavigateToSection(100+0);
                if(Cell(0,2,Localize("Weapon and magazines", "武器与弹匣", "Оружие и магазины")+" ›")) NavigateToSection(100+2);
                if(Cell(1,2,Localize("Grenades and zoom", "手雷与倍率", "Гранаты и кратность")+" ›")) NavigateToSection(100+5);
                if(Cell(0,3,Localize("Reticle", "准星样式", "Прицел")+" ›")) NavigateToSection(100+4);
                if(Cell(1,3,Localize("Colors", "界面配色", "Цвета")+" ›")) NavigateToSection(100+6);
                if(Cell(0,4,Localize("Fonts", "区块字体", "Шрифты")+" ›")) NavigateToSection(100+8);
                if(Cell(1,4,Localize("Mode and margins", "模式与边距", "Режим и отступы")+" ›")) NavigateToSection(100+3);
                Heading(Localize("Combat feedback","战斗反馈","Боевая индикация"),6);
                if(Cell(0,6,Section(2)+" ›")) NavigateToSection(2);
                if(Cell(1,6,Section(3)+" ›")) NavigateToSection(3);
                Heading(Localize("Share positions & scale","分享布局位置与缩放","Обмен расположением"),8);
                if(Cell(0,8,Localize("Copy layout code","复制布局码","Копировать код"))) ShareDraft(false);
                if(Cell(1,8,Localize("Paste & preview","粘贴并预览","Вставить код"))) ShareDraft(true);
                Heading(Localize("Full preset · Layouts/*.rhud","含外观的完整预设 · Layouts/*.rhud","С оформлением · Layouts/*.rhud"),10);
                break;
            case 7:
                Heading(Screen.width+" × "+Screen.height);
                if(Cell(0,0,Localize("Auto","自动识别","Авто"),autoWide.Value)) autoWide.Value=true;
                if(Cell(1,0,Localize("Manual","手动调整","Вручную"),!autoWide.Value)) ManualScreen();
                int l=SafePercent(Screen.width,Screen.height,false),r=SafePercent(Screen.width,Screen.height,true);
                if(Cell(0,1,Localize("Screen edges","贴屏幕两侧","К краям"),!autoWide.Value&&l==0&&r==0)) SafeMode(0,0);
                if(Cell(1,1,Localize("Center 16:9","居中 16:9","Центр 16:9"),!autoWide.Value&&l==100&&r==100)) SafeMode(100,100);
                if(Cell(0,2,Localize("Custom margins","自定义左右边距","Свои отступы"),!autoWide.Value && rightInset.Value>=0,1)) SafeMode(l,r);
                if(!autoWide.Value && rightInset.Value>=0){
                    Number(3,Localize("Left %","左侧内收 %","Слева %"),wideInset,0,100,5);
                    Number(4,Localize("Right %","右侧内收 %","Справа %"),rightInset,0,100,5);
                }else Heading(Localize("Inset","两侧内收","Отступ")+"   "+l+"%",4);
                Heading(Localize("100% = centered 16:9","100% 为居中 16:9 · 仅超宽屏生效","100% = центр 16:9"),5);
                DrawText(65,685,418,37,Mathf.RoundToInt(EdgeInset(Screen.width,Screen.height))+" px   |   "+Mathf.RoundToInt(EdgeInset(Screen.width,Screen.height,true))+" px",16,Gold);
                if(Cell(0,6,Localize("Center snap","中线吸附","Привязка")+(draftSnap?" ✓":""),draftSnap)) draftSnap=!draftSnap;
                if(Cell(1,6,Localize("Guides","显示参考线","Направляющие")+(guide?" ✓":""),guide)) guide=!guide;
                Flag(0,7,limbHitEnabled,Localize("Damage flash","受伤闪红","Вспышка урона"));
                Flag(1,7,limbCareEnabled,Localize("Healing glow","治疗呼吸光","Сияние лечения"));
                DrawText(65,832,418,36,Localize("Stance & stamina · Full HUD","姿态与耐力 · 完整 HUD","Стойка и выносливость"),16,Ice,Left,true);
                for(int j=0;j<3;j++)
                    if(Cell(j,9,j==0?Localize("Native","游戏原版","Игра"):j==1?Localize("Thin","细双线","Линии"):Localize("Retro","复古分段","Сегменты"),stanceLayout.Value==j && replacePose.Value==(j!=0) && moveBody.Value==(j!=0),3))
                    {
                        stanceLayout.Value=j;
                        replacePose.Value=moveBody.Value=j!=0;
                        if(j==0)poseTheme.Value=false;
                    }
                break;
        }
        DrawText(65,930,418,29,Localize("Style saves automatically · Save layout to apply","外观自动保存 · 位置调整请点保存布局","Стиль сохраняется сразу"),14,Muted);
        return true;
    }
}

static partial class Hud
{
    struct Sample { public int value, direction; public float last, change; public bool ready; }
    static readonly Sample[] vitalSamples=new Sample[6];
    static int testSign;
    static float testTime;
    internal static void TestVital(bool gain)
    {
        testSign=gain?1:-1;
        testTime=Time.unscaledTime;
    }
    static void PulseVital(int id,int value,int maximum,bool demo,ref int ink,ref int icon)
    {
        ref Sample s=ref vitalSamples[id+(demo?3:0)];
        float now=Time.unscaledTime;
        if(!s.ready || now-s.last>1) s.direction=0;
        else if(value!=s.value){
            s.direction=value>s.value?1:-1;
            s.change=now;
        }
        s.ready=true; s.value=value; s.last=now;
        bool testing=demo && testSign!=0 && now-testTime<2;
        int dir=testing?testSign:s.direction;
        float age=now-(testing?testTime:s.change);
        bool low=maximum>0 && value<=maximum*.2f;
        bool red=dir<0 || low;
        float t=dir==0?0:Mathf.Clamp01(age/(dir<0?.055f:.1f))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.23f,dir<0?.82f:2f,age)));
        if(low) t=Mathf.Max(t,.52f+.14f*Mathf.Sin(now*5));
        if(t<=0)return;
        int target=red?0xff3828:0xfff6cd;
        ink=BlendPulse(ink,target,t);
        icon=BlendPulse(icon,target,t);
        Halo(40,28,76,32,target,.85f*t);
    }
    static int BlendPulse(int from,int to,float t)
    {
        var c=Color.Lerp(Plugin.RgbColor(from),Plugin.RgbColor(to),t);
        return (Mathf.RoundToInt(c.r*255)<<16)|(Mathf.RoundToInt(c.g*255)<<8)|Mathf.RoundToInt(c.b*255);
    }
}