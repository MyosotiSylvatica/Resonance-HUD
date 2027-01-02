// The window and fullscreen editor share a draft. Only Save applies the edited positions.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace ResonanceHUD;

public sealed partial class Plugin
{
    static Color C(int rgb, float a = 1) =>
        new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a);

    static readonly Color Ice = C(0x93d8fa),
        Paper = C(0xedf2f2),
        Muted = C(0xa8b9c0),
        Gold = C(0xf2cb83),
        Line = C(0x324044),
        Back = C(0x10171b),
        Pane = C(0x192226);
    static readonly Dictionary<string, Texture2D> assets = new();
    static readonly Dictionary<(int, TextAnchor, bool, bool), GUIStyle> fontsUi = new();
    static readonly string[] art = { "tab0", "tab1", "tab2", "tab3", "tab4" };
    static int sectionTab;
    static bool fullscreen,
        movingTools, showHidden,
        folded,
        modal;
    static Vector2 pointer;
    internal static bool LiveEditor => expanded && fullscreen && !tryingLayout;
    internal static bool AllInPreview => sectionTab == 1 && showHidden;
    static bool InPreview(int id) => AllInPreview || (id switch
    {
        0=>showHealth.Value,1=>showEnergy.Value,2=>showWater.Value,4=>showWeight.Value,
        3=>weapon.Value,8=>weapon.Value && gunZoom.Value,5=>GrenadesEnabled,6=>compass.Value,7=>team.Value,9=>aim.Value,
        10 or 11=>hits.Value,12 or 13=>hits.Value && armor.Value,
        14 or 16 or 17=>damageNumbers.Value && draftDamageAlpha[id==16?0:id==14?1:2]>0,
        15=>targetVitals.Value,_=>true
    });
    internal static bool PreviewingAmmo => expanded && sectionTab==1;

    static void OpenStudio()
    {
        editingEdges=partDrag=partEditor=false;
        movingTools = showHidden = sliding = false;
        LoadLayoutDraft();
        ReloadLayouts();
        sectionTab = 1;
        editingFont = false; editorTab = 0;
        SelectElement(6, false);
        fullscreen = false;
        hintEnd = 0;
        sample = -1;
        expanded = true;
    }

    static Texture2D GetStudioTexture(string key)
    {
        if (assets.TryGetValue(key, out var prior) && prior)
        {
            return prior;
        }
        if (assets.ContainsKey(key) && ReferenceEquals(prior, null))
        {
            return null;
        }
        try
        {
            using var source = typeof(Plugin).Assembly.GetManifestResourceStream(key + ".gz");
            using var gz = new GZipStream(source, CompressionMode.Decompress);
            using var input = new BinaryReader(gz);
            int w = input.ReadInt32(),
                h = input.ReadInt32();
            var data = input.ReadBytes(checked(w * h * 4));
            if (data.Length != w * h * 4)
            {
                throw new InvalidDataException();
            }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            try
            {
                t.LoadRawTextureData(data);
            }
            catch
            {
                t.SetPixels32(
                    System
                        .Runtime.InteropServices.MemoryMarshal.Cast<byte, Color32>(data.AsSpan())
                        .ToArray()
                );
            }
            t.Apply(false, true);
            assets[key] = t;
            return t;
        }
        catch (Exception ex)
        {
            assets[key] = null;
            Warn(ex);
            return null;
        }
    }

    static bool Painting => Event.current.type == EventType.Repaint;

    static void PaintUi(Rect r, Color ink, Texture t = null)
    {
        if (!Painting)
        {
            return;
        }
        var c = GUI.color;
        ink.a*=toolsOpacity;
        GUI.color = ink;
        GUI.DrawTexture(r, t ? t : Texture2D.whiteTexture);
        GUI.color = c;
    }

    static void FillUi(float x, float y, float w, float h, Color c) =>
        PaintUi(new Rect(x, y, w, h), c);

    static void Edge(Rect r, Color c, float w = 1)
    {
        FillUi(r.x, r.y, r.width, w, c);
        FillUi(r.x, r.yMax - w, r.width, w, c);
        FillUi(r.x, r.y, w, r.height, c);
        FillUi(r.xMax - w, r.y, w, r.height, c);
    }

    const TextAnchor Mid = TextAnchor.MiddleCenter,
        Right = TextAnchor.MiddleRight,
        Left = TextAnchor.MiddleLeft;

    static GUIStyle Face(int size, TextAnchor align, bool bold, bool wrap = false)
    {
        var key = (size, align, bold, wrap);
        if (fontsUi.TryGetValue(key, out var style))
        {
            return style;
        }
        style = new GUIStyle(GUI.skin.label)
        {
            fontSize = size,
            fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
            alignment = align,
            wordWrap = wrap,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0),
        };
        style.normal.textColor = Color.white;
        fontsUi.Add(key, style);
        return style;
    }

    static void TextUi(
        Rect r,
        string value,
        int size,
        Color ink,
        TextAnchor align = Left,
        bool bold = false,
        bool wrap = false
    )
    {
        if (!Painting || string.IsNullOrEmpty(value))
        {
            return;
        }
        var c = GUI.color;
        ink.a*=toolsOpacity;
        GUI.color = ink;
        GUI.Label(r, value, Face(size, align, bold, wrap));
        GUI.color = c;
    }

    static void DrawText(
        float x,
        float y,
        float w,
        float h,
        string s,
        int size,
        Color ink,
        TextAnchor align = Left,
        bool bold = false
    ) => TextUi(new Rect(x, y, w, h), s, size, ink, align, bold);

    static bool ButtonPressed(Rect r) => GUI.Button(r, "", GUIStyle.none);

    static bool DrawButton(
        Rect r,
        string value,
        bool active = false,
        int size = 18,
        bool primary = false
    )
    {
        bool over = (modal || dropdown == 0) && r.Contains(Event.current.mousePosition);
        PaintUi(
            r,
            primary ? Gold
                : over ? C(0x344a55)
                : active ? C(0x203b49)
                : C(0x253034)
        );
        Edge(
            r,
            over ? Ice
                : primary ? Gold
                : active ? C(0x4e829c)
                : C(0x435156)
        );
        TextUi(
            r,
            value,
            size,
            primary ? Back
                : active || over ? Ice
                : Paper,
            Mid,
            primary
        );
        return ButtonPressed(r);
    }

    static bool DetailButton(Rect r, string s) =>
        DrawButton(
            r,
            s,
            s.StartsWith("✓")
                || s.Contains("[ ON ]")
                || s.Contains("[ 开 ]")
                || s.Contains("[ Вкл ]"),
            13
        );

    static void DetailLabel(Rect r, string s) =>
        TextUi(r, s, 13, Paper, Left, false, r.height > 35);

    static string Section(int i) =>
        i switch
        {
            0 => Localize("Panels", "显示面板", "Панели"),
            1 => Localize("Layout", "布局编辑", "Раскладка"),
            2 => Localize("Feedback", "命中反馈", "Попадания"),
            3 => Localize("Audio", "音效", "Звук"),
            _ => Localize("Style", "外观", "Стиль"),
        };

    static void IconUi(int i, float x, float y, Color c)
    {
        if (Painting && GetStudioTexture(art[i]) is Texture2D tex)
        {
            PaintUi(new Rect(x, y, 25, 26), c, tex);
        }
    }

    static void NavigateToSection(int i)
    {
        if (sectionTab == 1 && i != 1 && !CaptureLayoutDraft().SequenceEqual(savedLayout))
        {
            pendingTab = i;
            dropdown = 5;
            return;
        }
        SwitchSection(i);
    }

    const int DamagePaletteSection = 40;
    static int pendingTab;

    static void SwitchSection(int i)
    {
        dropdown = 0;
        drag = -1;
        sliding = false;
        fullscreen = false;
        sample = -1;
        CommitTint();
        GUI.FocusControl("");
        if (i < 0)
        {
            expanded = false;
            return;
        }
        int detail = i>=100 && i<=111 ? i-100 : -1;
        if(detail>=0)i=4;
        bool openDamageColors = i == DamagePaletteSection;
        if (openDamageColors)
            i = 4;
        sectionTab = i;
        if (i == 1 || i == 0)
        {
            LoadLayoutDraft();
        }
        page = i switch
        {
            2 => 1,
            3 => 8,
            4 => openDamageColors ? 6 : 11,
            _ => 7,
        };
        if(detail>=0) page=detail;
        soundMode = i == 3;
        if (page == 8)
        {
            filter = "";
            FilterMediaList();
        }
    }

    static void Studio(int id)
    {
        var old = GUI.matrix;
        var color = GUI.color;
        bool enabled = GUI.enabled;
        try
        {
            float z = Math.Min(Screen.width / 1920f, Screen.height / 1080f);
            float dx = (Screen.width - 1920 * z) / 2,
                dy = (Screen.height - 1080 * z) / 2;
            var e = Event.current;
            pointer = (e.mousePosition - new Vector2(dx, dy)) / z;
            GUI.color = Color.white;
            if (!fullscreen)
            {
                FillUi(0, 0, Screen.width, Screen.height, Back);
            }
            GUI.matrix = Matrix4x4.TRS(
                new Vector3(dx, dy, 0),
                Quaternion.identity,
                new Vector3(z, z, 1)
            );
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Escape)
                {
                    if (dropdown != 0)
                    {
                        dropdown = 0;
                    }
                    else if (fullscreen)
                    {
                        fullscreen = false;
                        drag = -1;
                        sliding = false;
                    }
                    else
                    {
                        NavigateToSection(-1);
                    }
                    e.Use();
                    return;
                }
                if (dropdown == 0 && sectionTab == 1 && e.control && e.keyCode == KeyCode.S)
                {
                    SaveDraft();
                    e.Use();
                    return;
                }
            }
            if (dropdown == 6 && !HudHost.Registered)
                dropdown = 0;
            bool blocked = dropdown != 0;
            if (blocked)
            {
                GUI.enabled = false;
            }
            if (fullscreen)
            {
                DrawLayoutPreview();
            }
            else
            {
                FillUi(0, 0, 1920, 106, C(0x18262b));
                FillUi(40, 105, 1840, 1, Line);
                if (Painting)
                {
                    var brand = GetStudioTexture("brand");
                    if (brand)
                    {
                        PaintUi(new Rect(40, 24, 345, 58), Color.white, brand);
                    }
                    else
                    {
                        DrawText(40, 20, 365, 66, "RESONANCE HUD", 32, Ice, Left, true);
                    }
                }
                for (int i = 0; i < 5; i++)
                {
                    var r = new Rect(410 + 192 * i, 0, 188, 105);
                    bool on = i == sectionTab;
                    if (on || r.Contains(pointer))
                    {
                        PaintUi(r, on ? C(0x223d50) : C(0x24333a));
                    }
                    if (on)
                    {
                        FillUi(r.x, 101, r.width, 4, Ice);
                    }
                    IconUi(i, r.x + 20, 40, on ? Ice : Muted);
                    DrawText(
                        r.x + 49,
                        0,
                        129,
                        105,
                        Section(i),
                        language.Value == 1 ? 22 : 19,
                        on ? Ice : Paper,
                        Mid,
                        true
                    );
                    if (ButtonPressed(r) && i != sectionTab)
                    {
                        NavigateToSection(i);
                    }
                }
                if (sectionTab == 1)
                {
                    if (
                        DrawButton(
                            new Rect(1408, 27, 140, 52),
                            Localize("Reset layout", "重置全部布局", "Сбросить всё"),
                            true,
                            17
                        )
                    )
                    {
                        ApplyLayoutPreset(0);
                        fullscreen = false;
                    }
                    if (DrawButton(new Rect(1556, 27, 90, 52), Localize("Undo", "撤销", "Назад")))
                    {
                        Undo();
                    }
                    if (
                        DrawButton(
                            new Rect(1654, 27, 160, 52),
                            Localize("✓  Save", "✓  保存布局", "✓ Сохранить"),
                            false,
                            19,
                            true
                        )
                    )
                    {
                        SaveDraft();
                    }
                }
                else
                {
                    DrawText(
                        1440,
                        25,
                        360,
                        54,
                        Localize("Changes saved automatically", "设置自动保存", "Автосохранение"),
                        18,
                        Muted,
                        Right
                    );
                }
                if (DrawButton(new Rect(1828, 27, 52, 52), "×", false, 28))
                {
                    NavigateToSection(-1);
                }
                foreach (var x in new[] { 40, 534 })
                {
                    var r = new Rect(x, 132, x == 40 ? 470 : 1346, 832);
                    PaintUi(r, Pane);
                    Edge(r, Line);
                    FillUi(x, 206, r.width, 1, Line);
                }
                IconUi(sectionTab, 65, 156, Ice);
                DrawText(104, 132, 255, 74, Section(sectionTab), 25, Paper, Left, true);
                if (sectionTab <= 1)
                {
                    DrawLayoutPreview();
                }
                else
                {
                    DetailScreen();
                }
                GUI.color = Color.white;
                DrawShortcutBar();
                if (HudHost.Registered && DrawButton(new Rect(1280, 1012, 310, 42), HudHost.Title))
                    dropdown = 6;
            }
            GUI.enabled = enabled;
            if (blocked && dropdown != 0)
            {
                modal = true;
                if (dropdown == 6 && HudHost.Registered)
                {
                    FillUi(0, 0, 1920, 1080, C(0x010709, .78f));
                    PaintUi(new Rect(320, 120, 1280, 840), Pane);
                    DrawText(360, 130, 1040, 66, HudHost.Title, 24, Ice, Left, true);
                    if (DrawButton(new Rect(1510, 136, 58, 48), "×"))
                        dropdown = 0;
                    else
                        HudHost.Paint(0, 0, 1, true, false, default, new Rect(360, 210, 1200, 710));
                }
                else
                    DrawSettingsDialog();
                modal = false;
            }
            if (hintEnd > Time.realtimeSinceStartup)
            {
                FillUi(570, 117, 780, 59, C(0x183d4c));
                DrawText(580, 117, 760, 59, hint, 19, Ice, Mid, true);
            }
        }
        catch (Exception ex)
        {
            Warn(ex);
            drag = -1;
            dropdown = 0;
            expanded = false;
        }
        finally
        {
            GUI.enabled = enabled;
            GUI.matrix = old;
            GUI.color = color;
            modal = false;
        }
    }

    static void DrawShortcutBar()
    {
        FillUi(40, 989, 1840, 1, Line);
        float x = 40;
        void Key(string key, string label, int w, int span)
        {
            FillUi(x, 1013, w, 39, C(0x27363c));
            Edge(new Rect(x, 1013, w, 39), C(0x53636a));
            DrawText(x, 1013, w, 39, key, 16, Paper, Mid, true);
            DrawText(x + w + 10, 1010, span, 45, label, 17, Muted);
            x += w + span + 24;
        }
        if (sectionTab == 1)
        {
            Key(Localize("Drag", "左键拖动", "ЛКМ"), Localize("Move", "移动", "Двигать"), 96, 90);
            Key(Localize("Wheel", "滚轮", "Колесо"), Localize("Scale", "缩放", "Размер"), 90, 86);
            Key("Shift", Localize("Group", "多选", "Группа"), 72, 86);
            Key("Alt", Localize("Disable snap", "暂时取消吸附", "Без привязки"), 60, 156);
            Key("← ↑ ↓ →", Localize("Nudge", "微调", "Сдвиг"), 100, 88);
            Key("Ctrl + S", Localize("Save", "保存", "Сохранить"), 96, 112);
        }
        else
        {
            Key("Esc", Localize("Close settings", "关闭设置", "Закрыть"), 68, 240);
        }
        for (int i = 0; i < 3; i++)
        {
            if (
                DrawButton(
                    new Rect(1615 + i * 90, 1012, 83, 42),
                    i == 0 ? "EN"
                        : i == 1 ? "中文"
                        : "RU",
                    language.Value == i,
                    17
                )
            )
            {
                language.Value = i;
            }
        }
    }

    static Rect EditorBounds(int i,Rect r)
    {
        if(i==6 && compassDesign.Value==4){
            float unit=r.width/600;
            r.yMin-=unit*(draftFlip?36:16);
            r.yMax+=unit*(draftFlip?16:36);
        }
        if(RetroStrip && (i<3 || i==4)) r.yMin-=r.height*.24f;
        return r;
    }

    static void DrawLayoutPreview()
    {
        bool edit = sectionTab == 1;
        bool full = fullscreen;
        if (!full)
        {
            int count = 0;
            for (int i = 0; i < places.Length; i++)
            {
                if (IsSelected(i))
                {
                    count++;
                }
            }
            if (edit)
            {
                DrawText(
                    313,
                    132,
                    170,
                    74,
                    Localize("Selected ", "已选 ", "Выбрано ") + count,
                    18,
                    Muted,
                    Right
                );
            }
            DrawText(
                562,
                132,
                200,
                74,
                Localize("Preview", "效果预览", "Просмотр"),
                25,
                Paper,
                Left,
                true
            );
            DrawText(
                767,
                132,
                385,
                74,
                Localize("Hold F8 to play · Release to edit", "按住 F8 试用当前布局 · 松开返回", "Удерживайте F8 для игры"),
                18,
                Muted
            );
            if(edit && DrawButton(new Rect(1170,149,253,40),
                showHidden ? Localize("All panels","显示全部元素","Все элементы") : Localize("Enabled only","仅显示已开启项","Только активные"),showHidden,16))
            {
                showHidden=!showHidden;
                if(!showHidden && !InPreview(selected))
                    for(int n=0;n<places.Length;n++) if(InPreview(n)){SelectElement(n,false);break;}
            }
            DrawButton(
                new Rect(1438, 149, 146, 40),
                Localize("Window", "窗口布局", "В окне"),
                true,
                17
            );
            if (
                DrawButton(
                    new Rect(1594, 149, 154, 40),
                    Localize("Live fullscreen", "游戏内全屏布局", "На весь экран"),
                    false,
                    17
                )
            )
            {
                if (!edit)
                {
                    SwitchSection(1);
                }
                fullscreen = true;
                movingTools = false;
                folded = false;
                drag = -1;
                sliding = false;
                GUI.FocusControl("");
                return;
            }
            DrawText(1753, 150, 119, 40, Screen.width + " × " + Screen.height, 16, Muted, Mid);
        }
        float actual = HudRules.DisplayScale(Screen.width,Screen.height),
            W = Screen.width / actual,
            H = Screen.height / actual;
        float k = full ? actual / Mathf.Min(Screen.width/1920f,Screen.height/1080f) : HudRules.FitScale(W,H,1344,756);
        var stage = full
            ? new Rect(960 - W * k / 2, 540 - H * k / 2, W * k, H * k)
            : new Rect(1207 - W * k / 2, 585 - H * k / 2, W * k, H * k);
        if (!full)
        {
            FillUi(535, 207, 1344, 756, C(0x091014));
        }
        if (!full && Painting)
        {
            var tex = GetStudioTexture("range");
            if (tex)
            {
                float ratio = stage.width / stage.height / (16f / 9);
                float u = Math.Min(1, ratio),
                    v = Math.Min(1, 1 / ratio);
                GUI.DrawTextureWithTexCoords(stage, tex, new Rect((1 - u) / 2, (1 - v) / 2, u, v));
            }
        }
        var saved = GUI.matrix;
        var c = GUI.color;
        {
            if(edit && editorTab==7 && W>H*16f/9f){
                float a=EdgeInset(W,H)*k,b=EdgeInset(W,H,true)*k;
                FillUi(stage.x,stage.y,a,stage.height,C(0x081117,.46f));
                FillUi(stage.xMax-b,stage.y,b,stage.height,C(0x081117,.46f));
                FillUi(stage.x+a,stage.y,1,stage.height,Gold);
                FillUi(stage.xMax-b-1,stage.y,1,stage.height,Gold);
            }
            if (edit && guide)
            {
                var line = C(0x93d8fa, .39f);
                for (float x = stage.x; x < stage.xMax - 7; x += 14)
                {
                    FillUi(x, stage.center.y, 7, 1, lockY && drag >= 0 ? Ice : line);
                }
                for (float y = stage.y; y < stage.yMax - 7; y += 14)
                {
                    FillUi(stage.center.x, y, 1, 7, lockX && drag >= 0 ? Ice : line);
                }
            }
            try
            {
                GUI.matrix =
                    saved
                    * Matrix4x4.TRS(
                        new Vector3(stage.x, stage.y, 0),
                        Quaternion.identity,
                        new Vector3(k, k, 1)
                    );
                Hud.DrawStatusAndWeaponPanels(W, H, true);
                Hud.DrawTacticalPanels(W, H, true, new Vector2(W / 2, H / 2));
                if (HudHost.Registered && Painting)
                    Hud.PreviewExtension(W, H, edit);
            }
            finally
            {
                GUI.matrix = saved;
                GUI.color = c;
            }
            if (edit && Painting)
            {
                for (int i = 0; i < places.Length; i++)
                {
                    if(!InPreview(i)) continue;
                    var b = Hud.placed[i];
                    var r = new Rect(
                        stage.x + b.x * k,
                        stage.y + b.y * k,
                        b.width * k,
                        b.height * k
                    );
                    r=EditorBounds(i,r);
                    var color = IsSelected(i) ? Ice : C(0xbacfdb, .45f);
                    Edge(r, color, IsSelected(i) ? 2 : 1);
                    FillUi(r.xMax - 9, r.yMax-9, 9, 9, color);
                    if (i == selected && !(editorTab==3 && partEditor))
                    {
                        float y = r.y - stage.y > 30 ? r.y - 29 : r.yMax + 1;
                        float x = Math.Min(r.x, stage.xMax - 190);
                        FillUi(x, y, 190, 29, Ice);
                        DrawText(
                            x + 6,
                            y,
                            178,
                            29,
                            PartName(i) + "   " + draftSize[i] + "%",
                            16,
                            Back,
                            Mid,
                            true
                        );
                    }
                }
            }
        }
        if (edit)
        {
            if (GUI.enabled)
            {
                bool handled=PieceInput(stage,k);
                if (handled && !Painting) return;
                if (HudHost.Registered && !handled)
                    HudHost.Edit(stage, pointer, k);
                EditorInput(stage, pointer, W, H, k, actual);
            }
            else if (full)
            {
                FullTools(W, H, _ => { }, (i, x, y, s) => { });
            }
            else
            {
                LayoutTools(W, H, _ => { }, (i, x, y, s) => { });
            }
        }
        else
        {
            PanelTools();
        }
    }

    static bool UiSwitch(float y, string name, bool on)
    {
        DrawText(65, y, 307, 47, name, 18, Paper);
        var r = new Rect(384, y + 5, 99, 36);
        PaintUi(r, on ? C(0x203b49) : C(0x263136));
        Edge(r, on ? C(0x497a90) : Line);
        DrawText(
            386,
            y + 5,
            67,
            36,
            on ? Localize("On", "开启", "Вкл") : Localize("Off", "关闭", "Выкл"),
            16,
            on ? Ice : Muted,
            Mid
        );
        FillUi(459, y + 17, 12, 12, on ? Ice : Muted);
        FillUi(65, y + (sectionTab == 0 ? 41 : 47), 418, 1, Line);
        return ButtonPressed(r);
    }

    static Vector2 toolsPos=new Vector2(1410,63), grabOffset;
    static float toolsOpacity=1, fadeUntil;
    static bool FullTools(float W, float H, Action<int> zoom, Action<int, float, float, int> move)
    {
        var matrix = GUI.matrix;
        var original = pointer;
        float height=folded?72:906;
        var e=Event.current;
        var frame=new Rect(toolsPos.x,toolsPos.y,470,height);
        bool border=frame.Contains(original) &&
            !new Rect(frame.x+10,frame.y+10,450,height-20).Contains(original);
        bool grip=border || new Rect(frame.x+154,frame.y+10,102,52).Contains(original);
        if(GUI.enabled && drag<0 && !sliding && e.type==EventType.MouseDown && e.button==0 && grip)
        {
            movingTools=true;
            grabOffset=original-toolsPos;
            e.Use();
        }
        bool captured=movingTools;
        if(movingTools && (e.type==EventType.MouseDrag || e.type==EventType.MouseUp))
        {
            toolsPos=original-grabOffset;
            if(e.type==EventType.MouseUp) movingTools=false;
            e.Use();
        }
        if(movingTools && (e.type==EventType.Ignore || !GUI.enabled)) movingTools=false;
        toolsPos.x=960+HudRules.KeepInside(toolsPos.x-960,470,W*4/3);
        toolsPos.y=540+HudRules.KeepInside(toolsPos.y-540,height,H*4/3);
        var shift=toolsPos-new Vector2(40,63);
        pointer=original-shift;
        if(drag>=0 || sliding || partDrag) fadeUntil=Time.unscaledTime+.15f;
        toolsOpacity=movingTools?.55f:Mathf.Lerp(.10f,1,Mathf.Clamp01((Time.unscaledTime-fadeUntil)/.17f));
        try
        {
            GUI.matrix = matrix * Matrix4x4.TRS(new Vector3(shift.x,shift.y,0),Quaternion.identity,Vector3.one);
            var panel=new Rect(40,63,470,height);
            PaintUi(panel,Pane);
            Edge(panel,movingTools?Color.white:C(0xffffff,grip?.85f:.35f),movingTools?3:1);
            for(int j=0;j<3;j++) FillUi(218,91+j*8,54,2,grip || movingTools?Color.white:Muted);
            if (
                DrawButton(
                    new Rect(55, 77, 135, 45),
                    Localize("Window", "窗口布局", "В окно"),
                    false,
                    16
                )
            )
            {
                fullscreen = false;
                sliding = false;
                drag = -1;
                return true;
            }
            if (DrawButton(new Rect(300, 77, 62, 45), folded ? "+" : "−", true, 21))
            {
                folded = !folded;
                return true;
            }
            if (
                DrawButton(
                    new Rect(370, 77, 125, 45),
                    Localize("Save", "保存布局", "Сохранить"),
                    false,
                    17,
                    true
                )
            )
            {
                SaveDraft();
            }
            if (!folded)
            {
                if (
                    DrawButton(
                        new Rect(65, 147, 203, 46),
                        Localize("Reset layout", "重置全部布局", "Сбросить всё"),
                        true,
                        17
                    )
                )
                {
                    ApplyLayoutPreset(0);
                }
                if (
                    DrawButton(
                        new Rect(279, 147, 204, 46),
                        Localize("Undo", "撤销", "Отменить"),
                        false,
                        17
                    )
                )
                {
                    Undo();
                }
                LayoutTools(W, H, zoom, move);
            }
            return captured || drag < 0 && panel.Contains(pointer) && Event.current.type != EventType.KeyDown;
        }
        finally
        {
            GUI.matrix = matrix;
            toolsOpacity=1;
            pointer = original;
        }
    }

    static bool editingFont;
    static int fontPage;
    static string fontQuery = "";
    static readonly System.Collections.Generic.List<string> layoutFonts = new();

    static void FilterLayoutFonts()
    {
        layoutFonts.Clear();
        foreach (var name in fonts)
        {
            if (
                name.Length > 0
                && MatchesKind(name)
                && name.IndexOf(fontQuery, StringComparison.OrdinalIgnoreCase) >= 0
            )
                layoutFonts.Add(name);
        }
        fontPage = 0;
    }

    static void LayoutFontTools(int id)
    {
        if (!libraryReady)
        {
            scan = true;
            return;
        }
        var pref = typePrefs[id];
        string current = pref.Value;
        DrawText(
            65,
            435,
            418,
            36,
            Localize("Font · auto-save", "所选区块字体 · 自动保存", "Шрифт · автосохранение"),
            17,
            Gold,
            Left,
            true
        );
        DrawText(
            65,
            473,
            308,
            38,
            current.Length == 0 ? Localize("Default", "默认", "Стандарт") : DisplayFile(current),
            17,
            Ice
        );
        if (
            DrawButton(
                new Rect(376, 473, 107, 38),
                Localize("Default", "恢复默认", "Сброс"),
                false,
                16
            )
        )
        {
            pref.Value = "";
            apply = true;
        }
        DrawText(65, 523, 85, 38, Localize("Search", "搜索", "Поиск"), 16, Paper);
        GUI.SetNextControlName("HudFontSearch");
        string query = GUI.TextField(new Rect(149, 523, 271, 38), fontQuery, 48);
        if (DrawButton(new Rect(428, 523, 55, 38), "×"))
            query = "";
        if (query != fontQuery)
        {
            fontQuery = query;
            FilterLayoutFonts();
        }
        ProbeVisibleFonts();
        for (int k = 0; k < 4; k++)
            if (
                DrawButton(new Rect(65 + k * 106, 573, 101, 37), FontKindName(k), fontKind == k, 14)
            )
                SelectKind(k);
        const int rows = 5;
        int pages = Math.Max(1, (layoutFonts.Count + rows - 1) / rows);
        fontPage = Math.Min(fontPage, pages - 1);
        if (layoutFonts.Count == 0)
            DrawText(
                65,
                622,
                418,
                40,
                Localize("No fonts found", "没有匹配的字体", "Нет шрифтов"),
                17,
                Muted,
                Mid
            );
        for (int row = 0; row < rows && fontPage * rows + row < layoutFonts.Count; row++)
        {
            string name = layoutFonts[fontPage * rows + row];
            if (
                DrawButton(
                    new Rect(65, 616 + row * 43, 418, 39),
                    DisplayFile(name),
                    name == current,
                    17
                )
                && name != current
            )
            {
                pref.Value = name;
                apply = true;
            }
        }
        if (DrawButton(new Rect(65, 838, 68, 39), "‹"))
            fontPage = (fontPage + pages - 1) % pages;
        DrawText(134, 838, 150, 39, (fontPage + 1) + " / " + pages, 17, Paper, Mid);
        if (DrawButton(new Rect(285, 838, 68, 39), "›"))
            fontPage = (fontPage + 1) % pages;
        if (
            DrawButton(
                new Rect(362, 838, 121, 39),
                Localize("Rescan", "重新扫描", "Обновить"),
                false,
                16
            )
        )
            scan = apply = true;
        DrawText(65, 885, 418, 36, ProbeStatus(), 16, Gold);
    }

    static void LayoutTools(float W, float H, Action<int> zoom, Action<int, float, float, int> move)
    {
        int i = selected;
        EditorTabs();
        if (DrawButton(new Rect(65, 309, 226, 45), PresetName(presetIndex) + "    ▾", false, 17))
        {
            firstRow = 0;
            dropdown = 1;
        }
        if (
            DrawButton(
                new Rect(300, 309, 100, 45),
                Localize("Save as", "另存为", "Создать"),
                false,
                17
            )
        )
        {
            newName = "";
            dropdown = 3;
            GUI.FocusControl("");
        }
        bool old = GUI.enabled;
        GUI.enabled = old && CanRemovePreset;
        if (DrawButton(new Rect(409, 309, 75, 45), Localize("Delete", "删除", "Убрать"), false, 16))
        {
            dropdown = 4;
        }
        GUI.enabled = old;
        FillUi(65,365,418,1,Line);
        if(EditorPanel()) return;
        bool hasFont = Array.IndexOf(textIds, i) >= 0;
        if (
            DrawButton(new Rect(65, 380, hasFont ? 260 : 418, 48), PartName(i) + "     ▾", true, 19)
        )
        {
            dropdown = 2;
            firstRow = 0;
        }
        if (
            hasFont
            && DrawButton(
                new Rect(335, 380, 148, 48),
                editingFont
                    ? Localize("‹ Layout", "‹ 返回布局", "‹ Макет")
                    : Localize("Font", "区块字体", "Шрифт"),
                editingFont,
                17
            )
        )
        {
            editingFont = !editingFont; editorTab = editingFont ? 4 : 0;
            GUI.FocusControl("");
            if (editingFont)
            {
                fontQuery = "";
                FilterLayoutFonts();
            }
        }
        if(editingFont && !hasFont){DrawText(65,445,418,44,Localize("Select a text element","请选择带文字的元素","Выберите текст"),17,Muted);return;}
        if (editingFont && hasFont)
        {
            LayoutFontTools(i);
            return;
        }
        DrawText(65, 436, 155, 44, Localize("Center", "中心坐标", "Центр"), 18, Paper);
        var center = Hud.placed[i].center;
        DrawText(
            213,
            436,
            270,
            44,
            "X "
                + Mathf.RoundToInt(center.x * Screen.width / W)
                + "     Y "
                + Mathf.RoundToInt(center.y * Screen.height / H),
            19,
            Ice,
            Right
        );
        FillUi(65, 480, 418, 1, Line);
        DrawText(65, 482, 235, 45, Localize("Scale", "缩放", "Размер"), 18, Paper);
        DrawText(330, 482, 153, 45, draftSize[i] + "%", 20, Ice, Right);

        if (DrawButton(new Rect(65, 534, 54, 43), "−", false, 24))
        {
            CaptureUndoState();
            zoom(-5);
        }
        if (DrawButton(new Rect(429, 534, 54, 43), "+", false, 24))
        {
            CaptureUndoState();
            zoom(5);
        }
        float slider = 137 + (draftSize[i] - 50) * 274f / 150;
        FillUi(137, 553, 274, 6, Line);
        FillUi(137, 553, slider - 137, 6, Ice);
        FillUi(slider - 7, 548, 14, 16, Ice);
        var e = Event.current;
        if (
            GUI.enabled
            && drag < 0
            && e.type == EventType.MouseDown
            && new Rect(127, 531, 294, 49).Contains(pointer)
        )
        {
            sliding = true;
            CaptureUndoState();
        }
        if (
            sliding
            && GUI.enabled
            && (
                e.type == EventType.MouseDrag
                || e.type == EventType.MouseDown
                || e.type == EventType.MouseUp
            )
        )
        {
            int next = Math.Clamp(50 + Mathf.RoundToInt((pointer.x - 137) / 274 * 30) * 5, 50, 200);
            if (next != draftSize[i])
            {
                zoom(next - draftSize[i]);
            }
            if (e.type == EventType.MouseUp)
            {
                sliding = false;
            }
            e.Use();
        }
        DrawText(
            65,
            586,
            418,
            43,
            Localize("Alignment and guides", "对齐与辅助", "Выравнивание"),
            18,
            Ice,
            Left,
            true
        );
        if (UiSwitch(632, Localize("Center snap", "中线吸附", "Привязка к центру"), draftSnap))
        {
            CaptureUndoState();
            draftSnap = !draftSnap;
        }
        if (UiSwitch(680, Localize("Show guides", "显示参考线", "Направляющие"), guide))
        {
            CaptureUndoState();
            guide = !guide;
        }
        if (
            UiSwitch(728, Localize("Flip compass", "罗盘上下翻转", "Перевернуть компас"), draftFlip)
        )
        {
            CaptureUndoState();
            draftFlip = !draftFlip;
        }
        if (
            DrawButton(
                new Rect(65, 791, 204, 48),
                Localize("Center horizontally", "水平居中", "По центру"),
                false,
                17
            )
        )
        {
            CaptureUndoState();
            float lo = W,
                hi = 0;
            for (int j = 0; j < places.Length; j++)
            {
                if (IsSelected(j))
                {
                    lo = Math.Min(lo, Hud.placed[j].x);
                    hi = Math.Max(hi, Hud.placed[j].xMax);
                }
            }
            for (int j = 0; j < places.Length; j++)
            {
                if (IsSelected(j))
                {
                    move(j, Hud.placed[j].x + (W - hi - lo) / 2, Hud.placed[j].y, draftSize[j]);
                }
            }
        }
        if (
            DrawButton(
                new Rect(279, 791, 204, 48),
                Localize("Reset selected", "复位所选", "Сброс выбранного"),
                false,
                17
            )
        )
        {
            CaptureUndoState();
            for (int j = 0; j < places.Length; j++)
            {
                if (IsSelected(j))
                {
                    ResetPlace(j);
                }
            }
        }

        FillUi(65, 855, 418, 91, C(0x121b1e));
        FillUi(65, 855, 3, 91, Gold);
        if (i is 14 or 15 or 16 or 17)
        {
            int j =
                i == 16 ? 0
                : i == 14 ? 1
                : 2;
            if (i != 15)
            {
                var currentAlpha = draftDamageAlpha[j];
                DrawText(
                    80,
                    858,
                    260,
                    32,
                    Localize("Opacity", "不透明度", "Непрозрачность") + "  " + currentAlpha + "%",
                    17,
                    Paper
                );
                int opacity = Mathf.RoundToInt(
                    GUI.HorizontalSlider(new Rect(80, 906, 235, 24), currentAlpha, 0, 100)
                );
                if (currentAlpha != opacity)
                {
                    if (!editingOpacity)
                        CaptureUndoState();
                    editingOpacity = true;
                    draftDamageAlpha[j] = opacity;
                }
                if (GUIUtility.hotControl == 0)
                    editingOpacity = false;
            }
            else
                DrawText(
                    80,
                    865,
                    250,
                    62,
                    Localize("Health colors", "各部位受伤配色", "Цвета здоровья"),
                    17,
                    Paper
                );
            if (
                DrawButton(
                    new Rect(332, 875, 139, 47),
                    Localize("Colors", "调整配色", "Цвета"),
                    false,
                    17
                )
            )
            {
                CommitTint();
                chosen = (int)(i == 15 ? Shade.HealthyPart : Shade.HitAmmo + j);
                NavigateToSection(DamagePaletteSection);
            }
            return;
        }
        if (i == 6)
        {
            DrawText(
                80,
                857,
                395,
                31,
                Localize(
                    "Compass style · auto-save",
                    "罗盘样式 · 自动保存",
                    "Стиль компаса · автосохранение"
                ),
                17,
                Gold,
                Left,
                true
            );
            for (int n = 0; n < 5; n++)
            {
                var name = n switch
                {
                    4 => Localize("E Retro", "E 复古", "E Ретро"),
                    0 => Localize("A  Scale", "A 分段", "A Шкала"),
                    1 => Localize("B  Arc", "B 弧形", "B Дуга"),
                    2 => Localize("C  Amber", "C 琥珀", "C Янтарь"),
                    _ => Localize("D  Thin", "D 极简", "D Мини"),
                };
                if (
                    DrawButton(
                        new Rect(78 + n * 80, 894, 77, 41),
                        name,
                        compassDesign.Value == n,
                        16
                    )
                )
                {
                    compassDesign.Value = n;
                }
            }
            return;
        }
        DrawText(
            80,
            859,
            395,
            29,
            Localize("Adjust ", "如何调整", "Настройка · ") + PartName(i),
            17,
            Gold,
            Left,
            true
        );
        TextUi(
            new Rect(80, 889, 392, 52),
            Localize(
                "Drag to move, scroll to resize. Shift-click to group.",
                "拖动选框，滚轮缩放。按住 Shift 点击其他元素可一起移动。",
                "Колесо меняет размер. Shift выделяет группу."
            ),
            16,
            Muted,
            Left,
            false,
            true
        );
    }

    static bool sliding;
    static GUIStyle nameStyle;

    internal static readonly ConfigEntry<int>[] damageAlpha = new ConfigEntry<int>[3];
    static bool editingOpacity;
    internal static readonly int[] draftDamageAlpha = { 100, 100, 100 };
    static int firstPanelRow;

    static void PanelTools()
    {
        const int visibleRows = 15;
        const int rowHeight = 42;
        const int top = 207;
        int row = 0;
        void Switch(string label, ConfigEntry<bool> entry)
        {
            int slot = row++ - firstPanelRow;
            if (slot < 0 || slot >= visibleRows)
                return;
            if (UiSwitch(top + slot * rowHeight, label, entry.Value))
            {
                entry.Value = !entry.Value;
                fullscreen = false;
            }
        }
        Switch(PartName(0), showHealth);
        Switch(PartName(1), showEnergy);
        Switch(PartName(2), showWater);
        Switch(PartName(4), showWeight);
        Switch(Localize("Weapon and optics", "武器与倍率", "Оружие и оптика"), weapon);
        Switch(PartName(5), grenades);
        Switch(Localize("Fade when stowed", "收枪时渐隐", "Скрывать без оружия"), stowFade);
        Switch(
            Localize("Idle fade · 5 s", "武器栏空闲隐藏 · 5 秒", "Скрывать через 5 с"),
            idleFade
        );
        Switch(PartName(6), compass);
        Switch(Localize("Compass teammates", "罗盘队友", "Отряд на компасе"), markers);
        Switch(PartName(7), team);

        Switch(Localize("Team outlines / ADS", "队友轮廓与开镜角标", "Контуры и метки"), outlines);
        Switch(PartName(9), aim);
        Switch(Localize("Hit and kill", "命中与击杀", "Попадания и убийства"), hits);
        Switch(Localize("Overlay rendering", "Overlay 渲染", "Рендеринг Overlay"), overlayTest);
        Switch(Localize("Hideout range HUD", "藏身处靶场测试 HUD", "HUD в тире"), rangeTest);
        if (row > visibleRows)
        {
            const int height = visibleRows * rowHeight;
            int limit = row - visibleRows;
            var e = Event.current;
            var viewport = new Rect(40, top, 470, height);
            if (GUI.enabled && e.type == EventType.ScrollWheel && viewport.Contains(pointer))
            {
                if (e.delta.y != 0)
                    firstPanelRow = Mathf.Clamp(firstPanelRow + (e.delta.y > 0 ? 1 : -1), 0, limit);
                e.Use();
            }
            float thumb = height * (float)visibleRows / row;
            float offset = (height - thumb) * firstPanelRow / limit;
            FillUi(495, top, 4, height, Line);
            FillUi(495, top + offset, 4, thumb, Ice);
            if (ButtonPressed(new Rect(486, top, 22, height)))
                firstPanelRow = pointer.y < top + height / 2 ? 0 : limit;
        }
        void All(bool visible)
        {
            foreach (
                var cfg in new[]
                {
                    showHealth,
                    showEnergy,
                    showWater,
                    showWeight,
                    grenades,
                    compass,
                    team,
                    aim,
                    hits,
                    outlines,
                    markers,
                }
            )
            {
                cfg.Value = visible;
            }
            if (!visible)
                targetVitals.Value = damageNumbers.Value = false;
            weapon.Value = true;
            fullscreen = false;
        }
        if (
            DrawButton(
                new Rect(65, 857, 202, 46),
                Localize("Weapon only", "仅显示武器", "Только оружие")
            )
        )
        {
            All(false);
        }
        if (
            DrawButton(
                new Rect(279, 857, 204, 46),
                Localize("Show all", "显示全部", "Показать всё")
            )
        )
        {
            All(true);
        }
        DrawText(
            65,
            912,
            420,
            37,
            Localize(
                "Toggle hidden items in the layout editor.",
                "布局编辑中可切换显示全部元素。",
                "Скрытые элементы можно показать."
            ),
            16,
            Muted
        );
    }

    static void DetailScreen()
    {
        int row = 0;
        string heading = Section(sectionTab);
        void Page(int n, string title)
        {
            if (page == n)
            {
                heading = title;
            }
            if (DrawButton(new Rect(65, 222 + row++ * 63, 420, 54), title, page == n, 20))
            {
                CommitTint();
                heading = title;
                page = n;
                if(n==1 && edit>=7) edit=0;
                sample = -1;
                soundMode = sectionTab == 3;
                if (n == 8)
                {
                    filter = "";
                    FilterMediaList();
                }
            }
        }
        if (sectionTab == 2)
        {
            Page(1, Localize("Hit and kill feedback", "命中与击杀反馈", "Попадания и убийства"));
            Page(4, Localize("Reticle", "准星样式", "Прицел"));
            if (DrawButton(new Rect(65,347,420,40),Localize("Kill styles & mixing","击杀样式与混搭","Стили убийств"),page==1 && edit>=7,19))
            {
                page=1;
                edit=7;
                Replay(6);
            }
            if (UiSwitch(393, Localize("Damage numbers", "伤害数字", "Урон"), damageNumbers.Value))
                damageNumbers.Value = !damageNumbers.Value;
            if (
                UiSwitch(
                    448,
                    Localize("Accumulate per target", "按目标累计伤害", "Сумма по цели"),
                    sumDamage.Value
                )
            )
                sumDamage.Value = !sumDamage.Value;
            if (UiSwitch(503, PartName(15), targetVitals.Value))
                targetVitals.Value = !targetVitals.Value;
            TextUi(
                new Rect(65, 566, 418, 138),
                Localize(
                    "Off by default. Edit position, scale and fonts in Layout. Turn off accumulation for single hits.",
                    "默认关闭。关闭累计即为单发。布局编辑可单独调整命中弹药、肉伤、甲伤的位置、字体与不透明度。外观配色中可调整受伤颜色。",
                    "Настройте размер, шрифт и позицию в редакторе."
                ),
                17,
                Muted,
                Left,
                false,
                true
            );
            DrawText(65, 715, 410, 40,
                Localize("Kill banner duration", "击杀提示持续时间", "Время уведомления")
                + "    " + BannerSeconds.ToString("0.0") + Localize(" s", " 秒", " с"), 19, Paper);
            int duration = Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(65, 762, 410, 32),
                bannerTenths.Value, HudRules.MinBannerTenths, HudRules.MaxBannerTenths));
            if (duration != bannerTenths.Value)
                bannerTenths.Value = duration;
            if (DrawButton(new Rect(65, 806, 202, 42), Localize("Preview kill", "预览击杀", "Просмотр"), false, 18))
            {
                page = 1;
                Replay(6);
            }
            if (DrawButton(new Rect(279, 806, 204, 42), Localize("Reset duration", "恢复默认时长", "Сброс времени"), false, 18))
                bannerTenths.Value = HudRules.DefaultBannerTenths;
        }
        if (sectionTab == 3)
        {
            Page(8, Localize("Sound library", "音效库", "Звуки"));
            if (UiSwitch(318, Localize("Hit sounds", "命中音效", "Звук попадания"), hitAudio.Value))
            {
                hitAudio.Value = !hitAudio.Value;
            }
            if (
                UiSwitch(
                    500,
                    Localize("Legacy UI audio", "旧版游戏界面音频通道", "Звук интерфейса (старый)"),
                    gameAudio.Value
                )
            )
            {
                gameAudio.Value = !gameAudio.Value;
            }
            TextUi(
                new Rect(65, 558, 418, 90),
                Localize(
                    "Off uses a separate HUD source. Use Play to compare.",
                    "关闭后使用 HUD 独立音源。选择音效并点击试听，可对比两个通道。",
                    "Выкл. — отдельный источник HUD. Сравните при прослушивании."
                ),
                17,
                Muted,
                Left,
                false,
                true
            );
            DrawText(
                65,
                384,
                408,
                40,
                Localize("Volume", "音量", "Громкость") + "    " + volume.Value + "%",
                19,
                Paper
            );
            int v = Mathf.RoundToInt(
                GUI.HorizontalSlider(new Rect(65, 440, 410, 34), volume.Value, 0, 400)
            );
            if (v != volume.Value)
            {
                volume.Value = v;
            }
        }
        if (sectionTab == 4)
        {
            Page(11, Localize("Themes & templates", "主题与模板", "Темы и шаблоны"));
            Page(
                9,
                Localize("Compass styles · A – E", "罗盘样式 · A – E", "Стиль компаса · A – E")
            );
            Page(10, Localize("Squad markers", "队友标记", "Метки отряда"));
            Page(0, Localize("Vitals", "状态栏样式", "Состояние"));
            Page(2, Localize("Weapon and magazines", "武器与弹匣", "Оружие и магазины"));
            Page(5, Localize("Grenades and zoom", "手雷与倍率", "Гранаты и кратность"));
            Page(4, Localize("Reticle", "准星样式", "Прицел"));
            Page(6, Localize("Colors", "界面配色", "Цвета"));
            Page(8, Localize("Fonts", "区块字体", "Шрифты"));
            Page(3, Localize("Mode and margins", "模式与边距", "Режим и отступы"));
        }
        if (DrawButton(new Rect(65, 880, 418, 54), Section(1) + "  ›", true))
        {
            NavigateToSection(1);
        }
        DrawText(568, 132, 800, 74, heading, 25, Paper, Left, true);
        var matrix = GUI.matrix;
        try
        {
            GUI.matrix =
                matrix
                * Matrix4x4.TRS(
                    new Vector3(558, 104, 0),
                    Quaternion.identity,
                    new Vector3(1.65f, 1.65f, 1)
                );
            DrawSettingsPage();
        }
        finally
        {
            GUI.matrix = matrix;
        }
    }

    static void DrawSettingsDialog()
    {
        FillUi(0, 0, 1920, 1080, C(0x010709, .73f));
        bool menu = dropdown <= 2;
        bool names = dropdown == 1;
        float y = menu ? 162 : 390;
        var rect = new Rect(645, y, 630, menu ? 756 : 300);
        PaintUi(rect, Pane);
        Edge(rect, Line);
        FillUi(645, y, 630, 3, Ice);
        string caption = dropdown switch
        {
            1 => Localize("Layout presets", "布局预设", "Профили"),
            2 => Localize("Select element", "选择元素", "Элемент"),
            3 => Localize("Save preset as", "另存为布局预设", "Имя профиля"),
            4 => Localize("Remove preset?", "确认移除预设？", "Убрать профиль?"),
            _ => Localize("Save layout changes?", "保存布局更改？", "Сохранить изменения?"),
        };
        DrawText(678, y + 15, 512, 60, caption, 24, Ice, Left, true);
        if (DrawButton(new Rect(1206, y + 23, 43, 42), "×", false, 24))
        {
            dropdown = 0;
            return;
        }
        if (menu)
        {
            int total = names ? layouts.Count + 4 : places.Length;
            firstRow = Math.Clamp(firstRow, 0, Math.Max(0, total - 10));
            for (int j = 0; j < 10 && j + firstRow < total; j++)
            {
                int n = firstRow + j - (names ? 1 : 0);
                if (
                    DrawButton(
                        new Rect(678, y + 86 + j * 52, 563, 46),
                        names ? PresetName(n) : PartName(n),
                        names ? presetIndex == n : IsSelected(n),
                        19
                    )
                )
                {
                    if (names)
                    {
                        ApplyLayoutPreset(n);
                    }
                    else
                    {
                        if(!InPreview(n)) showHidden=true;
                        SelectElement(n, false);
                    }
                    dropdown = 0;
                    return;
                }
            }
            var e = Event.current;
            if (e.type == EventType.ScrollWheel)
            {
                firstRow += e.delta.y > 0 ? 1 : -1;
                e.Use();
            }
            if (DrawButton(new Rect(678, y + 612, 70, 44), "‹"))
            {
                firstRow -= 10;
            }
            if (DrawButton(new Rect(1170, y + 612, 70, 44), "›"))
            {
                firstRow += 10;
            }
            DrawText(
                760,
                y + 612,
                398,
                44,
                (firstRow + 1) + " – " + Math.Min(firstRow + 10, total) + "   /   " + total,
                17,
                Muted,
                Mid
            );
            if (names)
            {
                if (
                    DrawButton(
                        new Rect(678, y + 682, 150, 46),
                        Localize("Refresh", "刷新预设", "Обновить")
                    )
                )
                {
                    ReloadLayouts();
                    firstRow = 0;
                }
                if (DrawButton(new Rect(840, y + 682, 194, 46),
                    Localize("Copy layout code","复制布局码","Копировать код"),false,16))
                    ShareDraft(false);
                if (DrawButton(new Rect(1046, y + 682, 195, 46),
                    Localize("Paste & preview","粘贴并预览","Вставить код"),false,16))
                    ShareDraft(true);
            }
        }
        else if (dropdown == 3)
        {
            var style = nameStyle ??= new GUIStyle(GUI.skin.textField)
            {
                fontSize = 21,
                alignment = Left,
            };
            newName = GUI.TextField(new Rect(681, y + 94, 558, 57), newName, 28, style);
            DrawText(
                681,
                y + 157,
                554,
                38,
                Localize("Enter a new name", "输入预设名称，最多 28 个字符", "Введите имя профиля"),
                17,
                Muted
            );
            if (
                DrawButton(
                    new Rect(1010, y + 212, 226, 54),
                    Localize("Save preset", "保存预设", "Сохранить"),
                    false,
                    19,
                    true
                )
            )
            {
                SaveNamed();
            }
        }
        else if (dropdown == 4)
        {
            DrawText(681, y + 81, 554, 50, PresetName(presetIndex), 22, Paper);
            DrawText(
                681,
                y + 138,
                554,
                46,
                Localize(
                    "The current layout is kept.",
                    "保留当前布局，原文件将移为备份。",
                    "Текущая раскладка сохранится."
                ),
                17,
                Muted
            );
            if (DrawButton(new Rect(681, y + 212, 200, 54), Localize("Cancel", "取消", "Отмена")))
            {
                dropdown = 0;
            }
            if (
                DrawButton(
                    new Rect(1000, y + 212, 236, 54),
                    Localize("Remove", "确认移除", "Убрать")
                )
            )
            {
                RemoveNamed();
            }
        }
        else
        {
            DrawText(
                681,
                y + 95,
                562,
                62,
                Localize(
                    "This layout has unsaved changes.",
                    "当前布局还有尚未保存的更改。",
                    "Есть несохранённые изменения."
                ),
                20,
                Paper
            );
            if (
                DrawButton(
                    new Rect(681, y + 212, 176, 54),
                    Localize("Cancel", "继续编辑", "Отмена")
                )
            )
            {
                dropdown = 0;
            }
            if (
                DrawButton(
                    new Rect(870, y + 212, 172, 54),
                    Localize("Discard", "放弃更改", "Отменить")
                )
            )
            {
                LoadLayoutDraft();
                SwitchSection(pendingTab);
            }
            if (
                DrawButton(
                    new Rect(1056, y + 212, 177, 54),
                    Localize("Save", "保存布局", "Сохранить"),
                    false,
                    19,
                    true
                )
            )
            {
                SaveDraft();
                SwitchSection(pendingTab);
            }
        }
    }
}
