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
  arranging=false;sample=-1;expanded=true;
 }
 internal static void Settings(){
  if(!expanded){CommitTint();return;}
  if(!(managerVisible?.Invoke()??Cursor.visible)){CommitTint();expanded=false;return;}
  var c=GUI.color;
  try{
   GUI.color=Color.white;
   if(arranging){
    editor??=(Action<int>)EditLayout;
    GUI.ModalWindow(5172305,new Rect(0,0,Screen.width,Screen.height),editor,"",GUIStyle.none);
    return;
   }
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
   GUIUtility.ScaleAroundPivot(new Vector2(Math.Min(1,(Screen.width-12)/786f),Math.Min(1,(Screen.height-12)/502f)),Vector2.zero);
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
    var r=new Rect(22+106*i,62,101,40);
    if(GUI.Button(r,title)&&page!=i){sample=-1;page=i;}
    if(page==i)Fill(r.x,99,r.width,3,teal);
   }
   Tab(0,L("Vitals","状态","Состояние"));Tab(1,L("Hits","命中","Попадания"));Tab(2,L("Tactical","战术","Тактика"));Tab(3,L("Layout","布局","Интерфейс"));Tab(4,L("Reticle","准星","Прицел"));
   Tab(5,L("Grenades","手雷","Гранаты"));
   Tab(6,L("Colors","配色","Цвета"));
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
     if(GUI.Button(new Rect(328+i*110,127,104,42),(vitalStyle.Value==v?"✓ ":"")+label))vitalStyle.Value=v;
    }
    Style(0,VitalStyle.Standard,L("Bars","梯形条","Полосы"));Style(3,VitalStyle.Classic,L("Classic","经典","Классика"));Style(1,VitalStyle.Compact,L("Compact","紧凑","Компактно"));Style(2,VitalStyle.Icons,L("Icons","图标","Значки"));
    if(GUI.Button(new Rect(328,182,434,38),fullVitals.Value?L("Always full","固定填满","Всегда заполнены"):L("Dynamic","跟随状态","По значению")))fullVitals.Value=!fullVitals.Value;
    if(places[0].X.Value>=0||places[1].X.Value>=0||places[2].X.Value>=0){
     GUI.Label(new Rect(330,244,426,110),L("Custom positions active. Use Edit HUD layout to move individual items, or reset positions for group offsets.","已使用自定义位置。可在编辑布局中分别移动，或点位置复位后统一调整偏移。","Свои позиции. Перемещайте элементы в редакторе или сбросьте позиции для общего смещения."));
    }else{
    Slider(238,334,vitalX,L("Horizontal offset","水平偏移","Смещение X"),-185,1200);Slider(302,334,vitalY,L("Vertical offset","垂直偏移","Смещение Y"),-580,100);
    }
    if(GUI.Button(new Rect(328,376,434,40),L("Reset position","位置复位","Сбросить позицию"))){vitalX.Value=0;vitalY.Value=0;for(int i=0;i<3;i++){places[i].X.Value=-1;places[i].Y.Value=-1;}}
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
    Toggle(0,weapon,L("Weapon","武器","Оружие"));Toggle(1,hideNativeAmmo,L("Hide native zoom, zeroing, ammo and mode","隐藏原版倍率、归零、查弹和射击模式","Скрыть подсказки кратности, пристрелки, патронов и режима огня"));
    Toggle(2,aim,L("Muzzle reticle","枪口准星","Прицел по стволу"));Toggle(3,team,L("Top-left squad list","左上角队友列表","Список отряда слева вверху"));Toggle(4,compass,L("Compass","罗盘","Компас"));
    Toggle(5,markers,L("Compass teammates","罗盘队友","Отряд на компасе"));Toggle(6,outlines,L("Team outlines","队友轮廓","Контуры союзников"));
   }else if(page==6){PalettePanel(Fill,teal);
   }else if(page==5){
    Toggle(0,grenades,L("Grenade silhouette and count","手雷剪影和数量","Силуэт и количество гранат"));
    bool custom=places[5].X.Value>=0||places[5].Y.Value>=0;
    void AlignGrenade(bool leftSide,string label){
     float x=leftSide?24:396;
     if(GUI.Button(new Rect(x,180,366,42),label)){
      grenadeLeft.Value=leftSide;
      if(custom)places[5].X.Value=places[5].Y.Value=-1;
     }
     if(!custom&&grenadeLeft.Value==leftSide)Fill(x,219,366,3,teal);
    }
    AlignGrenade(true,L("Align left","左对齐","По левому краю"));
    AlignGrenade(false,L("Align right","右对齐","По правому краю"));
    Slider(248,30,grenadeSize,L("Grenade scale","手雷缩放","Масштаб гранат"),50,200);
    GUI.Label(new Rect(30,330,724,72),L("Choosing alignment resets manual placement. Drag and resize in the layout editor.","选择对齐方式会恢复自动停靠。手雷仍可在布局编辑器中单独拖动和缩放。","Выравнивание сбрасывает ручное положение. Масштаб и позиция доступны в редакторе."));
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
   if((page==0||page==3||page==5)&&GUI.Button(new Rect(24,417,738,35),L("Edit HUD layout · drag and resize","编辑 HUD 布局 · 拖动与缩放","Редактор HUD · позиция и масштаб")))BeginLayout();
   if(page!=2)GUI.Label(new Rect(24,454,730,30),L("Changes are saved automatically","修改自动保存","Настройки сохраняются автоматически"));
  }catch(Exception e){expanded=false;Debug.LogWarning("[Resonance HUD] panel "+e.Message);}
  finally{GUI.matrix=saved;GUI.color=color;}
 }

 internal sealed class Place { internal ConfigEntry<int> X,Y,Size; }
 internal static readonly Place[] places=new Place[6];
 internal static readonly int[] draftX=new int[places.Length],draftY=new int[places.Length],draftSize=new int[places.Length];
 static bool arranging,lowerTools,resizing;
 static int selected,drag=-1;
 static Vector2 origin;
 static Rect initial;
 static GUI.WindowFunction editor;
 static void BeginLayout(){
  for(int i=0;i<places.Length;i++){
   draftX[i]=places[i].X.Value;draftY[i]=places[i].Y.Value;draftSize[i]=places[i].Size.Value;
  }
  selected=page==5?5:0;drag=-1;lowerTools=false;arranging=true;
 }
 static void StoreLayout(){
  for(int i=0;i<places.Length;i++){
   places[i].X.Value=draftX[i];places[i].Y.Value=draftY[i];places[i].Size.Value=draftSize[i];
  }
  arranging=false;drag=-1;
 }
 static void EditLayout(int id){
  var matrix=GUI.matrix;var color=GUI.color;
  try{
   var e=Event.current;
   float k=Math.Min(Screen.width/1440f,Screen.height/810f),W=Screen.width/k,H=Screen.height/k;
   var mouse=e.mousePosition/k;
   GUI.matrix=Matrix4x4.Scale(new Vector3(k,k,1));
   void Paint(Rect r,Color ink){
    if(e.type!=EventType.Repaint)return;
    GUI.color=ink;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;
   }
   Paint(new Rect(0,0,W,H),new Color(.025f,.055f,.065f,.85f));
   Hud.Widgets(W,H,true);
   float tx=(W-876)/2,ty=lowerTools?H-116:12;
   var tools=new Rect(tx,ty,876,104);
   var accent=new Color(.44f,.94f,.8f);
   for(int i=0;i<places.Length;i++){
    var r=Hud.placed[i];
    var line=i==selected?accent:new Color(.78f,.85f,.92f,.44f);
    Paint(new Rect(r.x,r.y,r.width,1),line);Paint(new Rect(r.x,r.yMax-1,r.width,1),line);
    Paint(new Rect(r.x,r.y,1,r.height),line);Paint(new Rect(r.xMax-1,r.y,1,r.height),line);
    Paint(new Rect(r.xMax-10,r.yMax-10,10,10),line);
   }
   void Move(int i,float x,float y,int size){
    draftSize[i]=Math.Clamp(size,50,200);
    var basis=Hud.defaults[i];
    float scale=draftSize[i]*.01f;
    draftX[i]=HudRules.EncodeAxis(x,W-basis.width*scale);
    draftY[i]=HudRules.EncodeAxis(y,H-basis.height*scale);
   }
   void Zoom(int i,int delta){
    var r=Hud.placed[i];var b=Hud.defaults[i];
    int size=Math.Clamp(draftSize[i]+delta,50,200);
    Move(i,r.center.x-b.width*size*.005f,r.center.y-b.height*size*.005f,size);
   }
   if(e.type==EventType.KeyDown&&e.keyCode==KeyCode.Escape){arranging=false;drag=-1;e.Use();return;}
   if(drag>=0&&(e.type==EventType.MouseDrag||e.type==EventType.MouseUp)){
    var d=mouse-origin;
    if(resizing){
     var b=Hud.defaults[drag];
     float ratio=((initial.width+d.x)*b.width+(initial.height+d.y)*b.height)/(b.width*b.width+b.height*b.height);
     Move(drag,initial.x,initial.y,Mathf.RoundToInt(ratio*100));
    }else Move(drag,initial.x+d.x,initial.y+d.y,draftSize[drag]);
    if(e.type==EventType.MouseUp)drag=-1;
    e.Use();return;
   }
   if(!tools.Contains(mouse)&&(e.type==EventType.ScrollWheel||e.type==EventType.MouseDown&&e.button==0)){
    int i=Hud.placed[selected].Contains(mouse)?selected:-1;
    for(int j=places.Length-1;j>=0&&i<0;j--)if(Hud.placed[j].Contains(mouse))i=j;
    if(i>=0){
     selected=i;
     if(e.type==EventType.ScrollWheel)Zoom(i,e.delta.y<0?5:-5);
     else{
      drag=i;initial=Hud.placed[i];origin=mouse;
      resizing=initial.xMax-mouse.x<=16&&initial.yMax-mouse.y<=16;
     }
     e.Use();return;
    }
   }
   Paint(tools,new Color(.045f,.09f,.11f,.98f));
   string Name(int i)=>i switch{0=>L("Health","生命值","Здоровье"),1=>L("Energy","能量","Энергия"),2=>L("Water","水分","Вода"),3=>L("Weapon","武器组","Оружие"),5=>L("Grenade","手雷","Граната"),_=>L("Weight","负重","Вес")};
   bool Button(float x,float y,float width,string label)=>GUI.Button(new Rect(tx+x,ty+y,width,34),label);
   for(int i=0;i<places.Length;i++){
    if(Button(10+70*i,8,67,Name(i)))selected=i;
    if(i==selected)Paint(new Rect(tx+10+i*70,ty+39,67,3),accent);
   }
   if(Button(438,8,36,"−"))Zoom(selected,-5);
   GUI.Label(new Rect(tx+483,ty+14,65,26),draftSize[selected]+"%");
   if(Button(542,8,36,"+"))Zoom(selected,5);
   if(Button(588,8,124,L("Reset item","复位当前","Сбросить"))){draftX[selected]=draftY[selected]=-1;draftSize[selected]=HudRules.DefaultScale;}
   if(Button(719,8,146,L("Move toolbar","移动工具栏","Сдвинуть меню")))lowerTools=!lowerTools;
   GUI.Label(new Rect(tx+13,ty+54,474,44),L("Drag to move · Wheel / corner to resize · Arrows to nudge","拖动移动 · 滚轮或拖动右下角缩放 · 选中后可用方向键微调","Перетаскивание · Масштаб колёсиком или за угол"));
   if(Button(490,56,130,L("Reset all","全部复位","Сбросить всё")))for(int i=0;i<places.Length;i++){draftX[i]=draftY[i]=-1;draftSize[i]=HudRules.DefaultScale;}
   if(Button(626,56,115,L("Cancel","取消","Отмена")))arranging=false;
   if(Button(747,56,118,L("Save","保存","Сохранить")))StoreLayout();
   if(e.type==EventType.KeyDown){
    int dx=e.keyCode==KeyCode.LeftArrow?-1:e.keyCode==KeyCode.RightArrow?1:0;
    int dy=e.keyCode==KeyCode.UpArrow?-1:e.keyCode==KeyCode.DownArrow?1:0;
    if(dx!=0||dy!=0){var r=Hud.placed[selected];Move(selected,r.x+dx,r.y+dy,draftSize[selected]);e.Use();}
   }
  }catch(Exception ex){arranging=false;Debug.LogWarning("[Resonance HUD] layout "+ex.Message);}
  finally{GUI.matrix=matrix;GUI.color=color;}
 }
}

// -1 preserves the original dynamic colors, including game-provided warnings.
internal enum Shade { Health, Energy, Water, Weight, Heavy, Critical, Gain, Loss, Gun, Ammo, Rounds, Fire, Zero, Mag, Low, Empty, Compass, Scale, Pin, Squad, Outline, Aim, Grenade, Rail, Hit, Armor, Break, Self, Head, Kill, Banner, HeadKill }
public sealed partial class Plugin {
 static readonly (int rgb,string en,string zh,string ru)[] swatches={
  (0xbde45e,"Health","生命","Здоровье"),
  (0xffc454,"Energy","能量","Энергия"),
  (0x65d7ff,"Hydration","水分","Вода"),
  (0xe4e6dd,"Weight","负重","Вес"),
  (0xf6c44f,"Overweight","超重","Перегруз"),
  (0xf36c56,"Severe","超重警告","Перегруз!"),
  (0x81f6bd,"Gain","增益","Рост"),
  (0xff8c7d,"Loss","减益","Потеря"),
  (0xfffef6,"Weapon","武器剪影与名称","Оружие"),
  (0xb5fff3,"Ammo","弹种","Патрон"),
  (0xeeeadd,"Rounds","余弹与容量","Патроны"),
  (0x90ffed,"Mode","射击模式与膛内弹","Режим"),
  (0xeeeadd,"Zeroing","归零","Пристрелка"),
  (0xeeeadd,"Magazines","弹匣","Магазины"),
  (0xffd27b,"Low ammo","低弹量","Мало патронов"),
  (0xff6552,"Empty","空弹","Пусто"),
  (0x91ffe7,"Bearing","方位角","Азимут"),
  (0xeeeadd,"Ticks","罗盘刻度","Шкала"),
  (0x78ffe4,"Squad pin","罗盘队友标","Метка союзника"),
  (0x91f5d5,"Squad","队友栏","Отряд"),
  (0x59ffdb,"Outline","队友轮廓","Контур"),
  (0xffffff,"Reticle","准星","Прицел"),
  (0xfffef6,"Grenade","手雷","Граната"),
  (0x91ffe7,"Ammo bar","弹量条","Шкала патронов"),
  (0xffffff,"Hit","命中","Попадание"),
  (0x70d6ff,"Armor","护甲","Броня"),
  (0xffbf54,"Armor break","破甲","Пробитие"),
  (0xff6059,"Own armor","自身破甲","Своя броня"),
  (0xffcf68,"Head hit","爆头命中","В голову"),
  (0xff6355,"Kill marker","击杀标记","Убийство"),
  (0xecfaff,"Kill banner","击杀提示","Уведомление"),
  (0xffcb72,"Headshot","爆头击杀","Хедшот"),
 };
 static readonly ConfigEntry<int>[] overrides=new ConfigEntry<int>[swatches.Length];
 static int chosen,pending=-1;
 static void CommitTint(){if(pending>=0){overrides[chosen].Value=pending;pending=-1;}}
 void BindPalette(){
  for(int i=0;i<overrides.Length;i++){
   var key=((Shade)i).ToString();
   overrides[i]=Config.Bind("05 Colors",key,-1,new ConfigDescription(key,new AcceptableValueRange<int>(-1,0xffffff),new ConfigurationManagerAttributes{Browsable=false}));
  }
 }
 internal static int Tint(Shade key,int original){
  int v=overrides[(int)key]?.Value??-1;
  return v<0?original:v;
 }
 internal static Color Ink(Shade key,Color original){
  int v=Tint(key,-1);
  return v<0?original:RgbColor(v,original.a);
 }
 static Color RgbColor(int v,float a=1)=>new Color((v>>16)/255f,(v>>8&255)/255f,(v&255)/255f,a);
 static readonly int[] preset={0xffffff,0xeeeadd,0xbde45e,0x81f6bd,0x78ffe4,0x65d7ff,0x659aff,0xbb96ff,0xff98ce,0xff6552,0xff9953,0xffd27b,0xb6c4c9,0x10171d};
 static void PalettePanel(Action<float,float,float,float,Color> fill,Color teal){
  if(GUIUtility.hotControl==0)CommitTint();
  string Title(int i){var s=swatches[i];return L(s.en,s.zh,s.ru);}
  void Group(int i,string name){
   float x=22+i*186;
   if(GUI.Button(new Rect(x,114,182,34),name)&&chosen/8!=i)chosen=i*8;
   if(chosen/8==i)fill(x,145,182,3,teal);
  }
  Group(0,L("Vitals","状态","Состояние"));Group(1,L("Weapon","武器","Оружие"));
  Group(2,L("Tactical","战术","Тактика"));Group(3,L("Hits","命中","Попадания"));
  for(int j=0;j<8;j++){
   int i=chosen/8*8+j,y=157+j*37;
   if(GUI.Button(new Rect(22,y,257,34),Title(i)))chosen=i;
   fill(34,y+10,14,14,RgbColor(Tint((Shade)i,swatches[i].rgb)));
   if(i==chosen)fill(22,y,3,34,teal);
  }
  var cfg=overrides[chosen];int v=pending>=0?pending:Tint((Shade)chosen,swatches[chosen].rgb),next=0;
  fill(300,158,462,44,new Color(.09f,.15f,.17f));
  fill(311,167,46,26,RgbColor(v));
  GUI.Label(new Rect(368,168,380,28),Title(chosen)+"    #"+v.ToString("X6")+(cfg.Value<0&&pending<0?L("    Default","    默认","    По умолчанию"):""));
  for(int j=0;j<3;j++){
   int y=218+j*37,shift=16-8*j,k=v>>shift&255;
   GUI.Label(new Rect(304,y-5,70,26),"RGB"[j]+"   "+k);
   next|=Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(380,y,376,20),k,0,255))<<shift;
  }
  for(int i=0;i<preset.Length;i++){
   int x=301+i%7*66,y=322+i/7*39;
   if(GUI.Button(new Rect(x,y,61,35),""))next=preset[i];
   fill(x+5,y+5,51,25,RgbColor(preset[i]));
  }
  if(next!=v)pending=next;
  if(GUIUtility.hotControl==0)CommitTint();
  if(chosen==(int)Shade.Pin&&Event.current.type==EventType.Repaint){
   Hud.DrawPin(701,180,-1,next);Hud.DrawPin(712,180,0,next);Hud.DrawPin(739,180,0,next);Hud.DrawPin(750,180,1,next);
  }
  if(GUI.Button(new Rect(301,410,224,40),L("Reset selected","当前项恢复默认","Сбросить цвет")))cfg.Value=-1;
  if(GUI.Button(new Rect(533,410,229,40),L("Reset all colors","全部配色恢复默认","Сбросить все цвета")))
   foreach(var entry in overrides)if(entry.Value>=0)entry.Value=-1;
 }
}
