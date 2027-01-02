$ErrorActionPreference='Stop'
function Extract([string]$file,[string]$sig) {
$s=Get-Content $file -Raw
$a=$s.IndexOf($sig)
if($a -lt 0){throw $sig}
$b=$s.IndexOf('{',$a);$depth=1
while($depth){$b++;if($s[$b] -eq '{'){$depth++};if($s[$b] -eq '}'){$depth--}}
$s.Substring($a,$b+1-$a)
}
$combat=(Extract HudPlugin.10.Rendering.cs 'static void DrawCombat()') -replace '(?s),\s*x = Plugin.left.Value,.*?bottom.Value;', ';' -replace '(?s)            if \(cam\).*?            if \(VitalsEnabled', '            if (VitalsEnabled'
$s=@"
using System;
public class Hud {
 public static class Plugin{
 public static bool NeedsGui=false;
 public static void Settings(){}
 public static void LegacyInfo(string s){}
 public static void Warn(Exception e){throw e;}
 public static void LegacyError(string s,Exception e){throw e;}
 public static Flag mode=new Flag(),left=new Flag(),bottom=new Flag(),aim=new Flag(),weapon=new Flag(),grenades=new Flag(),outlines=new Flag();
 }
 public class Flag {public bool Value=false;}
 public class HudMode {public static bool Vanilla=true;}
 static bool inRange=false,WarmPending=false,legacyFrameLogged=false,drawFailed=false;
 static bool HasVisuals=>local!=null && VitalsEnabled;
 static string local="id";
 static void WarmKillAssets(){}
 static class BattleUI { public static float color=1, SceneOpacity=1;public static bool Active=>false; public static object matrix; }
 static class EventType{public static int Repaint=1;}
 static class Event {public static class current {public static int type=1;}}
 static class Cursor {public static bool visible=false;public static int lockState=0;}
 static class CursorLockMode {public static int Locked=1;}
 $((Get-Content HudPlugin.09.Lifecycle.cs|Where-Object {$_ -match 'internal static bool MenuCursor'}))
 class P {public static implicit operator bool(P p)=>p!=null;public P gameObject=>this;public P HealthController=>this;public bool IsAlive=true,activeInHierarchy=true;}
 static P me=new P();
 static class Screen {public static int width=1920,height=1080;}
 static class Matrix4x4 {public static object TRS(object a,object b,object c)=>null;}
 static class Quaternion {public static object identity=>null;}
 class Vector3 {public static object zero=>null;public Vector3(float x,float y,int z){}}
 class Vector2 {public Vector2(float x,float y){}}
 static bool VitalsEnabled=true;
 static float Scale=1,rangeAlpha=1;
 static bool View()=>false;
 static void PlaceExtras(float w,float h,bool demo){}
 static int calls;
 static void DrawStatusAndWeaponPanels(float w,float h,bool demo){calls++;}
 static void DrawTacticalPanels(float w,float h,bool demo,Vector2 anchor){calls++;}
 $(Extract HudPlugin.cs 'public void OnGUI()')
 $(Extract HudPlugin.10.Rendering.cs 'public static void DrawHudRepaint()')
$combat
 public static System.Collections.Generic.List<string> results=new System.Collections.Generic.List<string>(); static void Check(string name,int expected){calls=0;new Hud().OnGUI();if(calls!=expected)throw new Exception(name);results.Add(name+" panel calls="+calls);}
 public static void Run(){
 Check("raid",2);Cursor.visible=true;Check("cursor-unlocked",0);Cursor.lockState=1;Check("cursor-locked",2);me.IsAlive=false;Check("dead",0);me.IsAlive=true;me.activeInHierarchy=false;Check("inactive",0);me.activeInHierarchy=true;Plugin.mode.Value=true;Check("vanilla",0);Plugin.mode.Value=false;local=null;Check("missing-profile",0);local="id";Event.current.type=0;Check("layout event",0);Event.current.type=1;Check("repaint",2);
 }
}
"@
Add-Type -TypeDefinition $s -IgnoreWarnings -WarningAction SilentlyContinue
[Hud]::Run()


[Hud]::results
