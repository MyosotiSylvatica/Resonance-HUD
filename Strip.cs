using UnityEngine;
namespace ResonanceHUD;
static class BattleUI {
  internal static bool Live=>false;
  internal static bool Active=>false;
  internal static GUIStyle Template=>GUI.skin.label;
  internal static Matrix4x4 matrix{get=>GUI.matrix;set=>GUI.matrix=value;}
  internal static float SceneOpacity=1,PanelOpacity=1;
  static Color panelColor;
  internal static Color color {
    get=>PanelOpacity<1||SceneOpacity<1?panelColor:GUI.color;
    set{panelColor=value;value.a*=PanelOpacity*SceneOpacity;GUI.color=value;}
  }
  internal static void RotateAroundPivot(float a,Vector2 p)=>GUIUtility.RotateAroundPivot(a,p);
  internal static void BeginGroup(Rect r)=>GUI.BeginGroup(r);
  internal static void EndGroup()=>GUI.EndGroup();
  internal static void DrawTexture(Rect r,Texture t)=>GUI.DrawTexture(r,t);
  internal static void DrawTextureWithTexCoords(Rect r,Texture t,Rect uv)=>GUI.DrawTextureWithTexCoords(r,t,uv);
  internal static void Label(Rect r,GUIContent c, GUIStyle s)=>GUI.Label(r,c,s);
  internal static void Label(Rect r,string c,GUIStyle s)=>GUI.Label(r,c,s);
}
