using System;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using UnityEngine;
namespace ResonanceHUD;
public sealed partial class Plugin {
 internal static ConfigEntry<int> language;
 internal static string L(string en,string zh,string ru)=>language?.Value switch{1=>zh,2=>ru,_=>en};
 static Func<bool> managerVisible;
 static GUI.WindowFunction renderPanel;
 static int page,edit;
 static int sample=-1,played=-1;
 static float sampleAt;
 static void Replay(int kind){
  sample=kind;played=-1;sampleAt=Time.realtimeSinceStartup;
 }
 static void DrawStyles(ConfigEntryBase entry){
  if(!GUILayout.Button(L("Open HUD settings","打开 HUD 设置","Настройки HUD")))return;
  foreach(var info in IL2CPPChainloader.Instance.Plugins.Values){
   var instance=info.Instance;
   if(instance?.GetType().FullName!="ConfigurationManager.ConfigurationManager")continue;
   var getter=instance.GetType().GetProperty("DisplayingWindow")?.GetGetMethod();
   if(getter!=null)managerVisible=(Func<bool>)getter.CreateDelegate(typeof(Func<bool>),instance);
  }
  renderPanel??=(Action<int>)Panel;
  sample=-1;expanded=true;
 }
 internal static void Settings(){
  if(!expanded)return;
  if(!(managerVisible?.Invoke()??Cursor.visible)){expanded=false;return;}
  var c=GUI.color;
  try{
   GUI.color=Color.white;
   float w=Math.Min(786,Screen.width-12),h=Math.Min(502,Screen.height-12);
   GUI.ModalWindow(5172304,new Rect((Screen.width-w)/2,(Screen.height-h)/2,w,h),renderPanel,"",GUIStyle.none);
   if(Event.current.isMouse)BepInEx.UnityInput.Current.ResetInputAxes();
  }catch(Exception e){expanded=false;Debug.LogWarning("[Resonance HUD] settings "+e.Message);}
  finally{GUI.color=c;}
 }
 static void Panel(int id){
  var saved=GUI.matrix;
  var color=GUI.color;
  try{
   GUI.matrix=saved*Matrix4x4.Scale(new Vector3(Math.Min(1,(Screen.width-12)/786f),Math.Min(1,(Screen.height-12)/502f),1));
   void Fill(float x,float y,float w,float h,Color tint){
    GUI.color=tint;GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);GUI.color=Color.white;
   }
   var teal=new Color(.44f,.88f,.78f);
   Fill(0,0,786,502,new Color(.045f,.08f,.095f));Fill(0,0,786,3,teal);
   GUI.Label(new Rect(22,18,380,32),L("RESONANCE    /    HUD SETTINGS","RESONANCE    /    HUD 设置","RESONANCE    /    Настройки HUD"));
   for(int k=0;k<3;k++){
    int lx=401+k*73;
    if(GUI.Button(new Rect(lx,13,68,34),k==0?"EN":k==1?"中文":"RU"))language.Value=k;
    if(language.Value==k)Fill(lx,44,68,3,teal);
   }
   if(GUI.Button(new Rect(634,13,130,34),L("Done","完成","Готово")))expanded=false;
   void Tab(int i,string title){
    var r=new Rect(22+149*i,62,144,40);
    if(GUI.Button(r,title)&&page!=i){sample=-1;page=i;}
    if(page==i)Fill(r.x,99,144,3,teal);
   }
   Tab(0,L("Vitals","状态","Состояние"));Tab(1,L("Hits","命中","Попадания"));Tab(2,L("Tactical","战术","Тактика"));Tab(3,L("Layout","布局","Интерфейс"));Tab(4,L("Reticle","准星","Прицел"));
   void Toggle(int row,ConfigEntry<bool> v,string title){
    var r=new Rect(24,126+row*50,738,42);
    if(GUI.Button(r,title+(v.Value?L("   [ ON ]","   [ 开 ]","   [ Вкл ]"):L("   [ OFF ]","   [ 关 ]","   [ Выкл ]"))))v.Value=!v.Value;
    if(v.Value)Fill(r.x,r.y,4,42,teal);
   }
   void Slider(int y,int x,ConfigEntry<int> v,string name,int min,int max){
    GUI.Label(new Rect(x,y,420,26),name+"     "+v.Value);
    int n=Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(x,y+31,412,22),v.Value,min,max));
    if(n!=v.Value)v.Value=n;
   }
   if(page==0){
    Fill(22,126,278,290,new Color(.09f,.15f,.17f));
    GUI.Label(new Rect(44,145,230,30),L("PREVIEW","预览","Просмотр"));
    if(Event.current.type==EventType.Repaint)Hud.Preview();
    void Style(int i,VitalStyle v,string label){
     if(GUI.Button(new Rect(328+i*146,127,142,42),(vitalStyle.Value==v?"✓ ":"")+label))vitalStyle.Value=v;
    }
    Style(0,VitalStyle.Standard,L("Standard","标准","Стандарт"));Style(1,VitalStyle.Compact,L("Compact","紧凑","Компактно"));Style(2,VitalStyle.Icons,L("Icons","图标","Значки"));
    if(GUI.Button(new Rect(328,182,434,38),fullVitals.Value?L("Always full","固定填满","Всегда заполнены"):L("Dynamic","跟随状态","По значению")))fullVitals.Value=!fullVitals.Value;
    Slider(238,334,vitalX,L("Horizontal offset","水平偏移","Смещение X"),-185,1200);Slider(302,334,vitalY,L("Vertical offset","垂直偏移","Смещение Y"),-580,100);
    if(GUI.Button(new Rect(328,376,434,40),L("Reset position","位置复位","Сбросить позицию"))){vitalX.Value=0;vitalY.Value=0;}
   }else if(page==1){
    Fill(22,118,368,236,new Color(.085f,.145f,.17f));
    Fill(22,118,368,2,teal);
    GUI.Label(new Rect(36,126,345,26),L("PREVIEW · DEMO","反馈预览 · 示例数据","Просмотр · пример"));
    void Editor(int i,string label){
     float x=404+i*121;
     if(GUI.Button(new Rect(x,118,117,32),label)){edit=i;sample=-1;}
     if(edit==i)Fill(x,147,117,3,teal);
    }
    Editor(0,L("General","设置","Общие"));Editor(1,L("Hit","命中","Попадание"));Editor(2,L("Kill","击杀","Убийство"));
    if(edit==0){
     void Switch(int row,ConfigEntry<bool> v,string title){
      var r=new Rect(404,155+row*34,360,31);
      if(GUI.Button(r,title+(v.Value?L("   [ ON ]","   [ 开 ]","   [ Вкл ]"):L("   [ OFF ]","   [ 关 ]","   [ Выкл ]"))))v.Value=!v.Value;
      if(v.Value)Fill(r.x,r.y,4,r.height,teal);
     }
     Switch(0,hits,L("Hit marker","实战命中反馈","Отметка попадания"));
     Switch(1,armor,L("Armor icons","护甲提示","Значки брони"));
     Switch(2,hitAudio,L("Sounds","命中音效","Звуки"));
     void StyleButton(int x,HitStyle style,string title){
      if(GUI.Button(new Rect(x,258,177,32),title)){
       hitStyle.Value=style;Replay(sample<0||sample==8?0:sample);
      }
      if(hitStyle.Value==style)Fill(x,287,177,3,teal);
     }
     StyleButton(404,HitStyle.Classic,L("Classic","经典","Классика"));
     StyleButton(587,HitStyle.Alternative,L("Alternative","收缩","Альтернатива"));
     GUI.Label(new Rect(407,296,355,25),L("Volume","音量","Громкость")+"  "+volume.Value+"%     "+(Feedback.Enabled?Feedback.Status:L("Muted","静音","Без звука")));
     int vol=Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(408,327,350,21),volume.Value,0,100));
     if(vol!=volume.Value)volume.Value=vol;
    }else{
     bool hit=edit==1;
     var size=hit?hitSize:killSize;
     var dx=hit?hitX:killX;
     var dy=hit?hitY:killY;
     void Adjust(int y,string name,ConfigEntry<int> v,string suffix=""){
      var limits=(AcceptableValueRange<int>)v.Description.AcceptableValues;
      GUI.Label(new Rect(407,y,345,23),name+"     "+v.Value+suffix);
      int n=Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(410,y+26,348,19),v.Value,limits.MinValue,limits.MaxValue));
      if(n!=v.Value){v.Value=n;sample=-1;}
     }
     Adjust(154,L("Scale","大小","Масштаб"),size,"%");
     Adjust(205,L("X","水平偏移","Смещение X"),dx);
     Adjust(256,L("Y","垂直偏移","Смещение Y"),dy);
     if(GUI.Button(new Rect(404,311,360,39),hit?L("Reset hit","重置命中","Сбросить маркер"):L("Reset kill","重置击杀","Сбросить уведомление"))){
      size.Value=100;dx.Value=dy.Value=0;sample=-1;
     }
    }
    if(Event.current.type==EventType.Repaint){
     Hud.PreviewFeedback(sample,Time.realtimeSinceStartup-sampleAt,ref played,edit);
     GUI.color=Color.white;
    }
    void Sample(int i,int kind,string title){
     var r=new Rect(22+187*(i%4),365+43*(i/4),181,39);
     if(GUI.Button(r,title))Replay(kind);
     if(sample==kind)Fill(r.x,r.yMax-3,r.width,3,teal);
    }
    Sample(0,0,L("Hit","命中","Попадание"));Sample(1,1,L("Armor","护甲","Броня"));
    Sample(2,3,L("Break","破甲","Пробитие"));Sample(3,8,L("Self","自身破甲","Своя броня"));
    Sample(4,5,L("Head","爆头命中","В голову"));Sample(5,6,L("Kill","击杀","Убийство"));
    Sample(6,7,L("Headshot","爆头击杀","Хедшот"));Sample(7,9,L("Triple","三连杀","Тройное"));
   }else if(page==2){
    Toggle(0,weapon,L("Weapon","武器","Оружие"));Toggle(1,hideNativeAmmo,L("Hide native zeroing, ammo and mode","隐藏原版归零、查弹和射击模式","Скрыть штатные подсказки пристрелки, проверки патронов и режима огня"));
    Toggle(2,aim,L("Muzzle reticle","枪口准星","Прицел по стволу"));Toggle(3,team,L("Top-left squad list","左上角队友列表","Список отряда слева вверху"));Toggle(4,compass,L("Compass","罗盘","Компас"));
    Toggle(5,markers,L("Compass teammates","罗盘队友","Отряд на компасе"));Toggle(6,outlines,L("Team outlines","队友轮廓","Контуры союзников"));
   }else if(page==4){
    Toggle(0,aim,L("Muzzle reticle","枪口准星","Прицел по стволу"));
    void Option(Reticle v,string name){
     int index=(int)v;
     float x=24+248*(index%3),y=188+126*(index/3);
     if(GUI.Button(new Rect(x,y,240,116),""))reticle.Value=v;
     if(Event.current.type!=EventType.Repaint)return;
     Fill(x+6,y+6,114,68,new Color(.08f,.13f,.15f));
     Fill(x+120,y+6,114,68,new Color(.76f,.78f,.76f));
     Hud.ReticleAt(x+63,y+40,v);Hud.ReticleAt(x+177,y+40,v);
     GUI.color=Color.white;
     GUI.Label(new Rect(x+16,y+80,215,28),name);
     if(reticle.Value==v)Fill(x+4,y+111,232,3,teal);
    }
    Option(Reticle.Original,L("Original","描边小点","Точка с обводкой"));Option(Reticle.Black,L("Black","黑点","Чёрная точка"));Option(Reticle.Cross,L("Cross","经典十字","Крест"));
    Option(Reticle.Open,L("Open","开口十字","Разрыв"));Option(Reticle.Ring,L("Ring","圆环","Кольцо"));Option(Reticle.Cyan,L("Cyan","青色短线","Бирюзовые линии"));
   }else{
    if(GUI.Button(new Rect(24,126,738,44),L("Mode","模式","Режим")+ "    "+(mode.Value==HudMode.Full?L("Full","完整","Полный"):mode.Value==HudMode.Compact?L("Compact","精简","Компактный"):L("Vanilla","原版","Штатный"))))mode.Value=(HudMode)(((int)mode.Value+1)%3);
    Slider(192,30,alpha,L("Opacity","背景不透明度","Непрозрачность фона"),0,100);Slider(266,30,left,L("Left","左边距","Отступ слева"),0,300);Slider(340,30,bottom,L("Bottom","下边距","Отступ снизу"),0,160);
   }
   if(page!=2)GUI.Label(new Rect(24,454,730,30),L("Changes are saved automatically","修改自动保存","Настройки сохраняются автоматически"));
  }catch(Exception e){expanded=false;Debug.LogWarning("[Resonance HUD] panel "+e.Message);}
  finally{GUI.matrix=saved;GUI.color=color;}
 }
}
