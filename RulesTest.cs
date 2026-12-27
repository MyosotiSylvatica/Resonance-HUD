using static ResonanceHUD.HudRules;
class Test {
 static void Main(){
 if(Output(0,0,2f/3,2f/3,2560,1440,true)!=(0f,0f,2560f,1440f)||Output(.25f,.25f,.5f,.5f,2560,1440,true)!=(640f,360f,1280f,720f))throw new System.Exception("scaled viewport");
 for(int i=0;i<16;i++)if(FreshOutline(12,12+(i&1),8,8+(i&2),2560,1440,2560+(i&4),1440+(i&8))!=(i==0))throw new System.Exception("outline frame");
 System.Console.WriteLine("16 outline frame, camera and viewport gates passed");
 for(int i=0;i<32;i++)if(SuppressZero((i&1)!=0,(i&2)!=0,(i&4)!=0,(i&8)!=0,(i&16)!=0)!=(i==30))throw new System.Exception("zeroing gate");
 foreach(var str in new[]{"25","100 m"," 50米 ","200 м"})if(!DistanceLabel(str))throw new System.Exception("distance");
 foreach(var str in new[]{null,"","4x","1.5×","AUTO","25/30","0"})if(DistanceLabel(str))throw new System.Exception("optic zoom");
 System.Console.WriteLine("Native zeroing gate and distance labels passed");
 if(ZeroDirection(25,100,true)!=1||ZeroDirection(100,25,true)!=-1||ZeroDirection(25,25,true)!=0||ZeroDirection(25,100,false)!=0||ZeroDirection(0,25,true)!=0||ZeroDirection(25,0,true)!=0)throw new System.Exception("zero direction");
 float lastSlide=0;
 for(int ms=0;ms<=240;ms++){
  float slide=ZeroSlide(ms*.001f);
  if(slide<lastSlide||slide>1||ms>=210&&slide!=1)throw new System.Exception("slide");
  lastSlide=slide;
 }
 if(Caliber("Caliber556x45NATO")!="5.56×45"||Caliber("Caliber9x19PARA")!="9×19"||Caliber("Caliber762x54R")!="7.62×54R"||Caliber(null)!=""||Caliber("unknown")!="")throw new System.Exception("caliber");
 System.Console.WriteLine("Zeroing directions, sight switch, timing and caliber passed");
 for(int deg=-720;deg<=720;deg++)if(Bearing(deg)<0||Bearing(deg)>=360||(Bearing(deg)-deg)%360!=0)throw new System.Exception("heading");
 foreach(float w in new[]{1440f,1890f,2880f})
 foreach(float h in new[]{810f,900f,1080f})
 foreach(bool compass in new[]{false,true})
 for(int pct=50;pct<=200;pct++){
  float z=pct*.01f;
  foreach(int dx in new[]{-560,0,560}){
   float xx=KillX(w,dx,z);
   if(xx<137.25f*z||xx>w-137.25f*z)throw new System.Exception("kill x");
  }
  foreach(int dy in new[]{-440,0,220}){
   float yy=KillY(h,dy,z,compass);
   if(yy<40*z||yy+30*z>h-(compass?112:10))throw new System.Exception("kill y");
  }
 }
 System.Console.WriteLine("Compass wrap and 50-200% kill layout passed");
 if(!Skull(0,-12)||Skull(7,0)||Skull(-7,0)||Skull(0,5)||!Skull(0,12)||Skull(2,12)||Skull(14,-14))throw new System.Exception("skull alpha");
 if(Chain(2,2.019f)!=3||Chain(3,2.02f)!=1||Chain(0,12)!=1||Open(-1)!=0||Open(1)!=1)throw new System.Exception("kill timing");
 for(int i=0;i<=2020;i++){
  float t=i*.001f;
  float x=Open((t-.03f)/.23f)*Open((KillLife-t)/.24f),y=Open((t-.09f)/.21f)*Open((1.94f-t)/.24f);
  if(x<0||x>1||y<0||y>1||y>x+.001f)throw new System.Exception("fold bounds");
 }
 System.Console.WriteLine("Skull, chain and 2021 animation samples passed");
 for(int i=0;i<=3600;i++){
  float t=i/1000f;int step=PreviewStep(9,t);
  if(step!=(i<790?0:i<1580?1:2)||PreviewKind(9,step)!=(step==1?7:6))throw new System.Exception("triple");
  foreach(int sample in new[]{0,1,3,8,5,6,7})if(PreviewStep(sample,t)!=0||PreviewKind(sample,0)!=sample)throw new System.Exception("single");
 }
 System.Console.WriteLine("8 preview routes, 3601 timing samples passed");
 var alpha=new byte[80];alpha[23]=255;alpha[56]=128;alpha[0]=8;
 if(!InkBounds(alpha,10,8,out var left,out var bottom,out var width,out var height)||left!=2||bottom!=1||width!=6||height!=6)throw new System.Exception("trim");
 if(InkBounds(new byte[4],2,2,out _,out _,out _,out _))throw new System.Exception("empty");
 if(!InkBounds(new byte[]{255,0,0,255},2,2,out left,out bottom,out width,out height)||left!=0||bottom!=0||width!=2||height!=2)throw new System.Exception("edges");
 if(PanelWidth-4-OverflowWidth-3*MagStep<ReserveStart)throw new System.Exception("mag layout");
 System.Console.WriteLine("Alpha crop and layout passed");
 const string key="60194943740c5d77f6705eea ShortName",raw="patron_556x45_mk_318_mod_0";
 if(ItemLabel(key,"SOST",raw,"—")!="SOST"||ItemLabel(key,key,raw,"—")!="—"||ItemLabel(key,null,"M4A1","—")!="M4A1")throw new System.Exception("ammo labels");
 System.Console.WriteLine("3 item labels passed");
 for(int mask=0;mask<32;mask++){
  bool Bit(int b)=>(mask&(1<<b))!=0;
  int expected=Bit(4)?5:0;
  if(Bit(2))expected=Bit(3)?2:1;
  if(Bit(1))expected=4;
  if(Bit(0))expected=3;
  if(HitKind(Bit(0),Bit(1),Bit(2),Bit(3),Bit(4))!=expected)throw new System.Exception("armor/head priority");
 }
 if(MarkerLife(0,true)!=.36f||MarkerLife(0,false)!=.28f||MarkerLife(7,true)!=.48f)throw new System.Exception("marker time");
 System.Console.WriteLine("32 hit classifications and marker timing passed");
 int[] sounds={0,0,0,2,0,1,3,3};
 for(int i=0;i<sounds.Length;i++)if(Cue(i)!=sounds[i])throw new System.Exception("cue");
 System.Console.WriteLine("8 audio routes passed");
 foreach(float scale in new[]{1f,1.5f,2560f/1440f,2f}){
  float w=2560/scale,h=1440/scale;
  if(!Project(0,0,1,w,h,out float x,out float y)||System.Math.Abs(x*scale-1280)>.01f||System.Math.Abs(y*scale-720)>.01f)throw new System.Exception("screen center");
  if(!Project(-1,1,2,w,h,out x,out y)||System.Math.Abs(x*scale-640)>.01f||System.Math.Abs(y*scale-360)>.01f)throw new System.Exception("screen quarter");
  if(Project(0,0,-1,w,h,out x,out y)||Project(3,0,1,w,h,out x,out y))throw new System.Exception("clip");
 }
 System.Console.WriteLine("Projection passed");
 for(int i=0;i<32;i++)
 if(ShowShot("A",(i&1)==0?"A":"B",(i&2)==0,(i&4)!=0,(i&8)==0,(i&16)==0)!=(i==0))throw new System.Exception("shot");
 if(!Squad("a","a",false,false)||Squad("0","0",false,false)||Squad("a","b",false,false)||Squad("a","a",true,false)||Squad("a","a",false,true))throw new System.Exception("group");
 if(Ratio(3,0)!=0||Ratio(1,2)!=.5f||Ratio(3,2)!=1||Ratio(-1,2)!=0)throw new System.Exception("ratio");
 if(Offset(359,1)!=2||Offset(1,359)!=-2||Offset(0,-90)!=-90||Offset(270,0)!=90||Offset(0,180)!=-180)throw new System.Exception("compass wrap");
 for(int heading=0;heading<360;heading++)for(int target=-180;target<=180;target++){
  float d=Offset(heading,target);
  if(d< -180||d>=180||(heading+d-target)%360!=0)throw new System.Exception("bearing");
 }
 if(Squad(null,null,false,false)||Squad("","",false,false)||Squad(" "," ",false,false))throw new System.Exception("empty group");
 System.Console.WriteLine("Shot, group, ratio and 129960 heading pairs passed");
 }}

