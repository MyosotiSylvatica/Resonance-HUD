// Edit module settings in the configuration window. Preview actions do not inject combat events.
using System;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using UnityEngine;

namespace ResonanceHUD;

public sealed partial class Plugin
{
    internal static ConfigEntry<int> language;

    internal static string Localize(string en, string zh, string ru) =>
        language?.Value switch
        {
            1 => zh,
            2 => ru,
            _ => en,
        };

    static Func<bool> managerVisible;
    static GUI.WindowFunction renderPanel;
    static int page,
        edit;
    static int sample = -1,
        played = -1;
    internal static int categorySample;
    static readonly int[] categoryKinds = { 0, 1, 3, 5, 6, 7, 8 };
    static readonly Shade[] categoryColors =
    {
        Shade.Hit,
        Shade.Armor,
        Shade.Break,
        Shade.Head,
        Shade.Kill,
        Shade.HeadKill,
        Shade.Self,
    };
    static float sampleAt;

    static void Replay(int kind)
    {
        sample = kind;
        played = -1;
        sampleAt = Time.realtimeSinceStartup;
    }

    static void DrawStyles(ConfigEntryBase entry)
    {
        try
        {
            DrawConfigurationEntry(entry);
        }
        catch (Exception e)
        {
            expanded = false;
            Warn(e);
        }
    }

    static void DrawConfigurationEntry(ConfigEntryBase entry)
    {
        bool openHud = GUILayout.Button(Localize("Open HUD settings", "打开 HUD 设置", "Настройки HUD"));
        bool extension = HudHost.Registered && GUILayout.Button(HudHost.Title);
        if (!openHud && !extension)
        {
            return;
        }
        foreach (var info in IL2CPPChainloader.Instance.Plugins.Values)
        {
            var instance = info.Instance;
            if (instance?.GetType().FullName != "ConfigurationManager.ConfigurationManager")
            {
                continue;
            }
            var getter = instance.GetType().GetProperty("DisplayingWindow")?.GetGetMethod();
            if (getter != null)
            {
                displayManager = instance.GetType().GetProperty("DisplayingWindow")?.GetSetMethod(true)?.CreateDelegate(typeof(Action<bool>),instance) as Action<bool>;
                managerVisible = (Func<bool>)getter.CreateDelegate(typeof(Func<bool>), instance);
            }
        }

        renderPanel ??= (Action<int>)Studio;
        OpenStudio();
        dropdown = extension ? 6 : 0;
    }

    internal static void Settings()
    {
        if (tryingLayout) return;
        if (!expanded)
        {
            CommitTint();
            return;
        }
        if (!(managerVisible?.Invoke() ?? Cursor.visible))
        {
            CommitTint();
            expanded = false;
            drag = -1;
            return;
        }
        var c = GUI.color;
        try
        {
            GUI.color = Color.white;
            GUI.ModalWindow(
                5172304,
                new Rect(0, 0, Screen.width, Screen.height),
                renderPanel,
                "",
                GUIStyle.none
            );
            if (Event.current.isMouse)
            {
                BepInEx.UnityInput.Current.ResetInputAxes();
            }
        }
        catch (Exception e)
        {
            expanded = false;
            Warn(e);
        }
        finally
        {
            GUI.color = c;
        }
    }

    static void DrawSettingsPage()
    {
        if (page == 11)
        {
            ThemePage();
            return;
        }
        if (page == 8)
        {
            DrawMediaSettingsPage();
        }
        else if (page == 0)
        {
            DrawVitalsSettingsPage();
        }
        else if (page == 1)
        {
            DrawFeedbackSettingsPage();
        }
        else if (page == 2)
        {
            DrawWeaponSettingsPage();
        }
        else if (page == 9 || page == 10)
        {
            DrawNavigationSettingsPage();
        }
        else if (page == 6)
        {
            DrawColorsSettingsPage();
        }
        else if (page == 5)
        {
            DrawGrenadeSettingsPage();
        }
        else if (page == 4)
        {
            DrawReticleSettingsPage();
        }
        else
        {
            DrawGeneralSettingsPage();
        }
    }

    static void DrawSettingFill(float x, float y, float w, float h, Color tint) =>
        PaintUi(new Rect(x, y, w, h), tint);

    static void DrawSettingToggle(int row, ConfigEntry<bool> v, string title)
    {
        var r = new Rect(24, (page == 9 ? 168 : 126) + row * (page == 2 ? 44 : 50), 738, 42);
        if (
            DetailButton(
                r,
                title
                    + (
                        v.Value
                            ? Localize("   [ ON ]", "   [ 开 ]", "   [ Вкл ]")
                            : Localize("   [ OFF ]", "   [ 关 ]", "   [ Выкл ]")
                    )
            )
        )
        {
            v.Value = !v.Value;
        }
        if (v.Value)
        {
            DrawSettingFill(r.x, r.y, 4, 42, Ice);
        }
    }

    static void DrawSettingSlider(int y, int x, ConfigEntry<int> v, string name, int min, int max)
    {
        DetailLabel(new Rect(x, y, 420, 26), name + "     " + v.Value);
        int n = Mathf.RoundToInt(
            GUI.HorizontalSlider(new Rect(x, y + 31, 412, 22), v.Value, min, max)
        );
        if (n != v.Value)
        {
            v.Value = n;
        }
    }

    static void DrawMediaSettingsPage()
    {
        MediaPanel(Ice);
    }

    static void DrawVitalsSettingsPage()
    {
        DrawSettingFill(22, 126, 278, 290, new Color(.09f, .15f, .17f));
        DetailLabel(new Rect(44, 145, 230, 30), Localize("PREVIEW", "预览", "Просмотр"));
        if (Event.current.type == EventType.Repaint)
        {
            Hud.Preview();
        }
        void Style(int i, VitalStyle v, string label)
        {
            if (
                DetailButton(
                    new Rect(328 + i * 110, 127, 104, 42),
                    (vitalStyle.Value == v ? "✓ " : "") + label
                )
            )
            {
                vitalStyle.Value = v;
            }
        }
        Style(0, VitalStyle.Standard, Localize("Bars", "梯形条", "Полосы"));
        Style(3, VitalStyle.Classic, Localize("Classic", "经典", "Классика"));
        Style(1, VitalStyle.Compact, Localize("Compact", "紧凑", "Компактно"));
        Style(2, VitalStyle.Icons, Localize("Icons", "图标", "Значки"));
        if (
            DetailButton(
                new Rect(328, 182, 434, 38),
                fullVitals.Value
                    ? Localize("Always full", "固定填满", "Всегда заполнены")
                    : Localize("Dynamic", "跟随状态", "По значению")
            )
        )
        {
            fullVitals.Value = !fullVitals.Value;
        }
        if (places[0].X.Value >= 0 || places[1].X.Value >= 0 || places[2].X.Value >= 0)
        {
            DetailLabel(
                new Rect(330, 244, 426, 110),
                Localize(
                    "Custom positions active. Use Edit HUD layout to move individual items, or reset positions for group offsets.",
                    "已使用自定义位置。可在编辑布局中分别移动，或点位置复位后统一调整偏移。",
                    "Свои позиции. Перемещайте элементы в редакторе или сбросьте позиции для общего смещения."
                )
            );
        }
        else
        {
            DrawSettingSlider(
                238,
                334,
                vitalX,
                Localize("Horizontal offset", "水平偏移", "Смещение X"),
                -185,
                1200
            );
            DrawSettingSlider(
                302,
                334,
                vitalY,
                Localize("Vertical offset", "垂直偏移", "Смещение Y"),
                -580,
                100
            );
        }
        if (
            DetailButton(
                new Rect(328, 376, 434, 40),
                Localize("Reset position", "位置复位", "Сбросить позицию")
            )
        )
        {
            vitalX.Value = 0;
            vitalY.Value = 0;
            for (int i = 0; i < 3; i++)
            {
                places[i].X.Value = -1;
                places[i].Y.Value = -1;
            }
        }
    }

    static void DrawFeedbackSettingsPage()
    {
        DrawSettingFill(22, 118, 368, 236, new Color(.085f, .145f, .17f));
        DrawSettingFill(22, 118, 368, 2, Ice);
        if (
            DetailButton(
                new Rect(29, 123, 215, 28),
                edit >= 4 && edit < 7
                    ? Localize("‹ Back to basics", "‹ 返回基础设置", "‹ Назад")
                    : Localize("Effects & presets ›", "效果、分类与预设 ›", "Эффекты и профили ›")
            )
        )
        {
            edit = edit >= 4 && edit < 7 ? 0 : 4;
            sample = -1;
        }
        if (
            DetailButton(
                new Rect(253, 123, 130, 28),
                Localize("Burst × 8", "连射 × 8", "Очередь × 8")
            )
        )
        {
            Replay(10);
        }
        void Editor(int i, string label)
        {
            float x = i < 4 ? 404 + i * 73 : 404 + (i - 4) * 121;
            float w = i < 4 ? 69 : 117;
            if (DetailButton(new Rect(x, 118, w, 32), label))
            {
                edit = i;
                sample = -1;
            }
            if (edit == i)
            {
                DrawSettingFill(x, 147, w, 3, Ice);
            }
        }
        if (edit >= 4 && edit < 7)
        {
            Editor(4, Localize("Effects", "效果", "Эффекты"));
            Editor(5, Localize("Categories", "分类", "Категории"));
            Editor(6, Localize("Presets", "预设", "Профили"));
        }
        else
        {
            Editor(0, Localize("General", "设置", "Общие"));
            Editor(1, Localize("Hit", "命中", "Попадание"));
            Editor(3, Localize("Strokes", "线条", "Линии"));
            Editor(2, Localize("Kill", "击杀", "Убийство"));
            if (DetailButton(new Rect(696,118,69,32),Localize("Styles","击杀样式","Стили"))) { edit=7; Replay(6); }
            if (edit>=7) DrawSettingFill(696,147,69,3,Ice);
        }
        if (edit >= 7) FeedbackKitPage();
        else if (edit == 4)
        {
            void Edge(int x, ConfigEntry<int> v, string label, int max)
            {
                DetailLabel(new Rect(x, 159, 178, 25), label + " " + v.Value + "%");
                int next = Mathf.RoundToInt(
                    GUI.HorizontalSlider(new Rect(x + 3, 188, 165, 20), v.Value, 0, max)
                );
                if (v.Value != next)
                {
                    v.Value = next;
                    sample = -1;
                }
            }
            Edge(405, stroke.rim, Localize("Outline width", "描边粗细", "Толщина"), 200);
            Edge(
                588,
                stroke.rimAlpha,
                Localize("Outline opacity", "描边不透明度", "Видимость"),
                100
            );
            void Direction(int id, string label)
            {
                var r = new Rect(404 + 182 * (id % 2), 217 + 42 * (id / 2), 177, 38);
                if (DetailButton(r, label))
                {
                    stroke.motion.Value = id;
                    Replay(10);
                }
                if (stroke.motion.Value == id)
                {
                    DrawSettingFill(r.x, r.yMax - 3, r.width, 3, Ice);
                }
            }
            Direction(0, Localize("Style default", "跟随样式", "Как в стиле"));
            Direction(1, Localize("Inward", "向内收缩", "К центру"));
            Direction(2, Localize("Outward", "向外扩散", "От центра"));
            Direction(3, Localize("Static fade", "静态淡出", "Затухание"));
            if (
                DetailButton(
                    new Rect(404, 308, 359, 38),
                    Localize("Reset effects", "重置描边和动画", "Сброс эффектов")
                )
            )
            {
                stroke.rim.Value = stroke.rimAlpha.Value = 100;
                stroke.motion.Value = 0;
                sample = -1;
            }
        }
        else if (edit == 5)
        {
            for (int i = 0; i < categoryKinds.Length; i++)
            {
                var key = categoryColors[i];
                var sw = swatches[(int)key];
                int x = 404 + 182 * (i % 2),
                    y = 156 + 36 * (i / 2);
                if (DetailButton(new Rect(x, y, 177, 33), Localize(sw.en, sw.zh, sw.ru)))
                {
                    categorySample = categoryKinds[i];
                    Replay(categorySample);
                }
                DrawSettingFill(x + 6, y + 11, 10, 10, RgbColor(Tint(key, sw.rgb)));
                if (categorySample == categoryKinds[i])
                {
                    DrawSettingFill(x, y + 30, 177, 3, Ice);
                }
            }
            int group = HudRules.VisualGroup(categorySample);
            if (
                DetailButton(
                    new Rect(586, 264, 177, 33),
                    Localize("Edit color ›", "编辑颜色 ›", "Цвет ›")
                )
            )
            {
                CommitTint();
                chosen = (int)categoryColors[group];
                page = 6;
                sample = -1;
            }
            var v = strength[group];
            DetailLabel(
                new Rect(406, 300, 354, 24),
                Localize("Visual intensity", "视觉强度", "Яркость") + "  " + v.Value + "%"
            );
            int next = Mathf.RoundToInt(
                GUI.HorizontalSlider(new Rect(410, 328, 346, 18), v.Value, 0, 100)
            );
            if (next != v.Value)
            {
                v.Value = next;
                sample = -1;
            }
        }
        else if (edit == 6)
        {
            void Profile(int id, string label)
            {
                if (
                    DetailButton(
                        new Rect(404 + 182 * (id % 2), 158 + 46 * (id / 2), 177, 41),
                        label
                    )
                )
                {
                    if (!stroke.HasCustom)
                    {
                        stroke.SaveCustom();
                    }
                    stroke.Apply(id);
                    Replay(10);
                }
            }
            Profile(0, Localize("Minimal", "极简", "Минимум"));
            Profile(1, Localize("Tactical", "战术", "Тактика"));
            Profile(2, Localize("Competitive", "竞技", "Спорт"));
            Profile(3, Localize("Custom", "自定义", "Свой"));
            if (
                DetailButton(
                    new Rect(404, 252, 359, 36),
                    Localize(
                        "Save current as Custom",
                        "保存当前参数为自定义",
                        "Сохранить свой профиль"
                    )
                )
            )
            {
                stroke.SaveCustom();
            }
            DetailLabel(
                new Rect(404, 292, 360, 60),
                (
                    hitStyle.Value == HitStyle.Classic
                        ? Localize("Classic", "经典", "Классика")
                        : Localize("Alternative", "收缩", "Альтернатива")
                )
                    + Localize(
                        " · Strokes, effects and clutter only. Colors and sound stay unchanged.",
                        " · 仅修改线条、效果与减少遮挡，保留配色和音效。",
                        " · Линии, эффекты и помехи. Цвет и звук сохраняются."
                    )
            );
        }
        else if (edit == 0)
        {
            void Switch(int row, ConfigEntry<bool> v, string title)
            {
                var r = new Rect(404, 155 + row * 34, 360, 31);
                if (
                    DetailButton(
                        r,
                        title
                            + (
                                v.Value
                                    ? Localize("   [ ON ]", "   [ 开 ]", "   [ Вкл ]")
                                    : Localize("   [ OFF ]", "   [ 关 ]", "   [ Выкл ]")
                            )
                    )
                )
                {
                    v.Value = !v.Value;
                }
                if (v.Value)
                {
                    DrawSettingFill(r.x, r.y, 4, r.height, Ice);
                }
            }
            Switch(0, hits, Localize("Hit marker", "实战命中反馈", "Отметка попадания"));
            Switch(1, armor, Localize("Armor icons", "护甲提示", "Значки брони"));
            Switch(2, hitAudio, Localize("Sounds", "命中音效", "Звуки"));
            void StyleButton(int x, HitStyle style, string title)
            {
                if (DetailButton(new Rect(x, 258, 177, 32), title))
                {
                    hitStyle.Value = style;
                    Replay(sample < 0 || sample == 8 ? 0 : sample);
                }
                if (hitStyle.Value == style)
                {
                    DrawSettingFill(x, 287, 177, 3, Ice);
                }
            }
            StyleButton(404, HitStyle.Classic, Localize("Classic", "经典", "Классика"));
            StyleButton(587, HitStyle.Alternative, Localize("Alternative", "收缩", "Альтернатива"));
            DetailLabel(
                new Rect(407, 296, 355, 25),
                Localize("Volume", "音量", "Громкость")
                    + "  "
                    + volume.Value
                    + "%     "
                    + (Feedback.Enabled ? Feedback.Status : Localize("Muted", "静音", "Без звука"))
            );
            int vol = Mathf.RoundToInt(
                GUI.HorizontalSlider(new Rect(408, 327, 350, 21), volume.Value, 0, 400)
            );
            if (vol != volume.Value)
            {
                volume.Value = vol;
            }
        }
        else if (edit == 3)
        {
            var line = stroke;
            bool alt = hitStyle.Value == HitStyle.Alternative;
            void Tune(
                int column,
                int row,
                string label,
                ConfigEntry<int> entry,
                bool offset = false
            )
            {
                float x = 407 + column * 183,
                    y = 155 + row * 55;
                var range = (AcceptableValueRange<int>)entry.Description.AcceptableValues;
                int v = entry.Value;
                string value = offset ? (v > 0 ? "+" : "") + v : v + "%";
                DetailLabel(new Rect(x, y, 174, 23), label + "  " + value);
                int n = Mathf.RoundToInt(
                    GUI.HorizontalSlider(
                        new Rect(x + 3, y + 26, 166, 20),
                        v,
                        range.MinValue,
                        range.MaxValue
                    )
                );
                if (n != v)
                {
                    entry.Value = n;
                    sample = -1;
                }
            }
            Tune(0, 0, Localize("Opacity", "不透明度", "Непрозрачность"), line.opacity);
            Tune(1, 0, Localize("Gap offset", "中心间距增减", "Зазор ±"), line.gap, true);
            Tune(0, 1, Localize("Length", "线条长度", "Длина"), line.length);
            Tune(1, 1, Localize("Thickness", "线条粗细", "Толщина"), line.width);
            Tune(0, 2, Localize("Duration", "持续时间", "Длительность"), line.duration);
            if (
                DetailButton(
                    new Rect(590, 270, 173, 39),
                    Localize("Reset strokes", "重置线条", "Сброс линий")
                )
            )
            {
                line.Reset();
                sample = -1;
            }
            int Ms(bool burst) =>
                Mathf.RoundToInt(
                    1000 * HudRules.StrokeLife(0, alt, clearSight.Value, burst, line.duration.Value)
                );
            DetailLabel(
                new Rect(407, 317, 358, 30),
                (alt ? Localize("Alt", "收缩", "Альт.") : Localize("Classic", "经典", "Класс."))
                    + Localize("  ·  Hit / burst  ", "  ·  单发 / 连射  ", "  ·  Один / очередь  ")
                    + Ms(false)
                    + " / "
                    + Ms(true)
                    + " ms"
            );
        }
        else
        {
            bool hit = edit == 1;
            var size = hit ? hitSize : killSize;
            var dx = hit ? hitX : killX;
            var dy = hit ? hitY : killY;
            void Adjust(int y, string name, ConfigEntry<int> v, string suffix = "")
            {
                var limits = (AcceptableValueRange<int>)v.Description.AcceptableValues;
                DetailLabel(new Rect(407, y, 345, 23), name + "     " + v.Value + suffix);
                int n = Mathf.RoundToInt(
                    GUI.HorizontalSlider(
                        new Rect(410, y + 26, 348, 19),
                        v.Value,
                        limits.MinValue,
                        limits.MaxValue
                    )
                );
                if (n != v.Value)
                {
                    v.Value = n;
                    sample = -1;
                }
            }
            Adjust(154, Localize("Scale", "大小", "Масштаб"), size, "%");
            Adjust(205, Localize("X", "水平偏移", "Смещение X"), dx);
            Adjust(256, Localize("Y", "垂直偏移", "Смещение Y"), dy);
            if (
                hit
                && DetailButton(
                    new Rect(404, 311, 202, 39),
                    (clearSight.Value ? "✓ " : "")
                        + Localize("Reduce clutter", "减少遮挡", "Меньше помех")
                        + (
                            hitStyle.Value == HitStyle.Alternative
                                ? Localize(" · Alt", " · 收缩", " · Альт.")
                                : Localize(" · Classic", " · 经典", " · Класс.")
                        )
                )
            )
            {
                clearSight.Value = !clearSight.Value;
                Replay(10);
            }
            if (
                DetailButton(
                    new Rect(hit ? 611 : 404, 311, hit ? 153 : 360, 39),
                    hit
                        ? Localize("Reset hit", "重置命中", "Сбросить маркер")
                        : Localize("Reset kill", "重置击杀", "Сбросить уведомление")
                )
            )
            {
                size.Value = 100;
                dx.Value = dy.Value = 0;
                sample = -1;
            }
        }
        if (Event.current.type == EventType.Repaint)
        {
            Hud.PreviewFeedback(sample, Time.realtimeSinceStartup - sampleAt, ref played, edit);
            GUI.color = Color.white;
        }
        void Sample(int i, int kind, string title)
        {
            var r = new Rect(22 + 187 * (i % 4), 365 + 43 * (i / 4), 181, 39);
            if (DetailButton(r, title))
            {
                Replay(kind);
            }
            if (sample == kind)
            {
                DrawSettingFill(r.x, r.yMax - 3, r.width, 3, Ice);
            }
        }
        Sample(0, 0, Localize("Hit", "命中", "Попадание"));
        Sample(1, 1, Localize("Armor", "护甲", "Броня"));
        Sample(2, 3, Localize("Break", "破甲", "Пробитие"));
        Sample(3, 8, Localize("Self", "自身破甲", "Своя броня"));
        Sample(4, 5, Localize("Head", "爆头命中", "В голову"));
        Sample(5, 6, Localize("Kill", "击杀", "Убийство"));
        Sample(6, 7, Localize("Headshot", "爆头击杀", "Хедшот"));
        Sample(7, 9, Localize("Triple", "三连杀", "Тройное"));
    }

    internal static ConfigEntry<bool> gunZoom, gunArt, gunTitle, gunAmmo, gunMode, gunZero,
        gunCount, gunReserve, gunRule, statusRow, poseTheme;
    internal static ConfigEntry<int> wideInset;
    internal static ConfigEntry<bool> autoWide;

    internal static float EdgeInset(float w, float h,bool rightSide=false) =>
        HudRules.WideInset(w,h,SafePercent(w,h,rightSide));

    internal static bool GrenadesEnabled => weapon.Value && grenades.Value;

    static void DrawWeaponSettingsPage()
    {
        void Switch(int col, int row, ConfigEntry<bool> flag, string label)
        {
            var rect = new Rect(24 + col * 372, 108 + row * 43, 362, 38);
            if (DrawButton(rect, label + (flag.Value ? "   ✓" : "   –"), flag.Value, 13))
                flag.Value = !flag.Value;
        }
        Switch(0, 0, weapon, Localize("Weapon panel", "武器栏总开关", "Панель оружия"));
        Switch(1, 0, hideNativeAmmo, Localize("Hide native weapon hints", "隐藏原版武器提示", "Скрыть подсказки игры"));
        Switch(0, 1, gunArt, Localize("Weapon silhouette", "武器剪影", "Силуэт оружия"));
        Switch(1, 1, gunTitle, Localize("Weapon name", "武器名称", "Название оружия"));
        Switch(0, 2, gunAmmo, Localize("Caliber and ammo", "口径与弹种", "Калибр и патрон"));
        Switch(1, 2, gunCount, Localize("Rounds and chamber", "弹量与膛内弹", "Патроны и патронник"));
        Switch(0, 3, gunMode, Localize("Fire mode", "射击模式", "Режим огня"));
        Switch(1, 3, gunZero, Localize("Zeroing", "归零距离", "Пристрелка"));
        Switch(0, 4, gunReserve, Localize("Reserves and shells", "备弹与装填示意", "Запас и заряжание"));
        Switch(1, 4, hollowMag, Localize("Magazine fill", "空心弹匣余量", "Заполнение магазинов"));
        Switch(0, 5, gunRule, Localize("Divider", "分隔线", "Разделитель"));
        Switch(1, 5, grenades, Localize("Grenade and count", "手雷与数量", "Граната и количество"));
        if (DrawButton(new Rect(24, 367, 360, 38), Localize("Ammo only", "仅弹量", "Боезапас"), false, 13))
            SetWeaponParts(false);
        if (DrawButton(new Rect(396, 367, 362, 38), Localize("Show all", "显示全部", "Показать всё"), false, 13))
            SetWeaponParts(true);
        Switch(0,7,gunZoom,PartName(8));
        if (DrawButton(new Rect(396, 412, 362, 38), Localize("Preview layout ›", "查看布局预览 ›", "Просмотр ›")))
            NavigateToSection(1);
    }

    static void SetWeaponParts(bool all)
    {
        weapon.Value = gunCount.Value = true;
        gunArt.Value = gunTitle.Value = gunAmmo.Value = gunMode.Value =
            gunZero.Value = gunReserve.Value = gunRule.Value = gunZoom.Value = grenades.Value = all;
    }

    static void DrawNavigationSettingsPage()
    {
        bool nav = page == 9;
        void ColorLink(int x, Shade shade, string title)
        {
            if (DetailButton(new Rect(x, nav ? 368 : 330, 242, 40), title))
            {
                CommitTint();
                chosen = (int)shade;
                page = 6;
            }
        }
        if (nav)
        {
            void StyleChoice(int n, string title)
            {
                bool on = compassDesign.Value == n;
                var r = new Rect(24 + n * 148, 111, 143, 46);
                if (DrawButton(r, title, on, 13))
                {
                    compassDesign.Value = n;
                }
                if (on)
                {
                    DrawSettingFill(r.x, r.yMax - 3, r.width, 3, Ice);
                }
            }
            StyleChoice(4, Localize("E   Retro", "E   复古弧盘", "E   Ретро"));
            StyleChoice(0, Localize("A   Segmented", "A   分段刻度", "A   Секции"));
            StyleChoice(1, Localize("B   Arc", "B   弧形航向盘", "B   Дуга"));
            StyleChoice(2, Localize("C   Amber", "C   琥珀仪表", "C   Янтарь"));
            StyleChoice(3, Localize("D   Minimal", "D   极简细轨", "D   Минимализм"));
            DrawSettingToggle(
                0,
                compass,
                Localize("Show compass", "显示罗盘", "Показывать компас")
            );
            DrawSettingToggle(
                1,
                softEdges,
                Localize("Fade compass edges", "罗盘两侧常驻渐隐", "Затухание по краям компаса")
            );
            DrawSettingToggle(
                2,
                numericScale,
                Localize(
                    "Degrees only · off for cardinal labels",
                    "纯数字刻度 · 关闭后显示东南西北字母",
                    "Только градусы · выкл. для сторон света"
                )
            );
            DrawSettingToggle(
                3,
                flipCompass,
                Localize("Flip compass vertically", "上下翻转罗盘", "Перевернуть компас")
            );
            ColorLink(24, Shade.Compass, Localize("Heading color", "航向数字颜色", "Цвет курса"));
            ColorLink(272, Shade.Scale, Localize("Tick color", "刻度颜色", "Цвет шкалы"));
        }
        else
        {
            DrawSettingToggle(0, team, Localize("Squad list", "队友列表", "Список отряда"));
            DrawSettingToggle(
                1,
                outlines,
                Localize("Team outlines / ADS markers", "队友轮廓与开镜角标", "Контуры и метки")
            );
            ColorLink(24, Shade.Squad, Localize("Squad color", "队友栏颜色", "Цвет отряда"));
            ColorLink(272, Shade.Outline, Localize("Outline color", "轮廓颜色", "Цвет контуров"));
        }
        ColorLink(520, Shade.Pin, Localize("Marker color", "罗盘标记颜色", "Цвет меток"));
        DrawSettingToggle(
            5,
            markers,
            Localize("Squad markers on compass", "罗盘上的队友标记", "Отряд на компасе")
        );
        if (
            DetailButton(
                new Rect(24, nav ? 468 : 430, 738, 42),
                nav
                    ? Localize(
                        "Preview and position compass",
                        "预览并调整罗盘位置",
                        "Настроить позицию компаса"
                    )
                    : Localize("Position squad list", "调整队友栏位置", "Позиция отряда")
            )
        )
        {
            NavigateToSection(1);
            SelectElement(nav ? 6 : 7, false);
        }
    }

    static void DrawColorsSettingsPage()
    {
        PalettePanel(DrawSettingFill, Ice);
    }

    static void DrawGrenadeSettingsPage()
    {
        DrawSettingToggle(
            0,
            grenades,
            Localize("Grenade silhouette and count", "手雷剪影和数量", "Силуэт и количество гранат")
        );
        bool custom = places[5].X.Value >= 0 || places[5].Y.Value >= 0;
        void AlignGrenade(bool leftSide, string label)
        {
            float x = leftSide ? 24 : 396;
            if (DetailButton(new Rect(x, 180, 366, 42), label))
            {
                grenadeLeft.Value = leftSide;
                if (custom)
                {
                    places[5].X.Value = places[5].Y.Value = -1;
                }
            }
            if (!custom && grenadeLeft.Value == leftSide)
            {
                DrawSettingFill(x, 219, 366, 3, Ice);
            }
        }
        AlignGrenade(true, Localize("Align left", "左对齐", "По левому краю"));
        AlignGrenade(false, Localize("Align right", "右对齐", "По правому краю"));
        DrawSettingSlider(
            248,
            30,
            grenadeSize,
            Localize("Grenade scale", "手雷缩放", "Масштаб гранат"),
            50,
            200
        );
        DetailLabel(
            new Rect(30, 330, 724, 72),
            Localize(
                "Choosing alignment resets manual placement. Drag and resize in the layout editor.",
                "选择对齐方式会恢复自动停靠。手雷仍可在布局编辑器中单独拖动和缩放。",
                "Выравнивание сбрасывает ручное положение. Масштаб и позиция доступны в редакторе."
            )
        );
    }

    static void DrawReticleSettingsPage()
    {
        void ReticleSwitch(int x, ConfigEntry<bool> setting, string label)
        {
            if (
                DetailButton(
                    new Rect(x, 126, 366, 42),
                    label
                        + (
                            setting.Value
                                ? Localize("  [ ON ]", "  [ 开 ]", "  [ Вкл ]")
                                : Localize("  [ OFF ]", "  [ 关 ]", "  [ Выкл ]")
                        )
                )
            )
            {
                setting.Value = !setting.Value;
            }
            if (setting.Value)
            {
                DrawSettingFill(x, 126, 4, 42, Ice);
            }
        }
        ReticleSwitch(24, aim, Localize("Muzzle reticle", "枪口准星", "Прицел по стволу"));
        ReticleSwitch(
            396,
            dimReticle,
            Localize(
                "Dim this reticle in reduced clutter mode",
                "减少遮挡时淡化当前准星",
                "Приглушать прицел в режиме «Меньше помех»"
            )
        );
        void Option(Reticle v, string name)
        {
            int index = (int)v;
            float x = 24 + 248 * (index % 3),
                y = 188 + 126 * (index / 3);
            if (DetailButton(new Rect(x, y, 240, 116), ""))
            {
                reticle.Value = v;
            }
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            DrawSettingFill(x + 6, y + 6, 114, 68, new Color(.08f, .13f, .15f));
            DrawSettingFill(x + 120, y + 6, 114, 68, new Color(.76f, .78f, .76f));
            Hud.DrawReticleShape(x + 63, y + 40, v);
            Hud.DrawReticleShape(x + 177, y + 40, v);
            GUI.color = Color.white;
            DetailLabel(new Rect(x + 16, y + 80, 215, 28), name);
            if (reticle.Value == v)
            {
                DrawSettingFill(x + 4, y + 111, 232, 3, Ice);
            }
        }
        Option(Reticle.Original, Localize("Original", "描边小点", "Точка с обводкой"));
        Option(Reticle.Black, Localize("Black", "黑点", "Чёрная точка"));
        Option(Reticle.Cross, Localize("Cross", "经典十字", "Крест"));
        Option(Reticle.Open, Localize("Open", "开口十字", "Разрыв"));
        Option(Reticle.Ring, Localize("Ring", "圆环", "Кольцо"));
        Option(Reticle.Cyan, Localize("Cyan", "青色短线", "Бирюзовые линии"));
    }

    static void DrawGeneralSettingsPage()
    {
        if (
            DetailButton(
                new Rect(24, 126, 738, 44),
                Localize("Mode", "模式", "Режим")
                    + "    "
                    + (
                        mode.Value == HudMode.Full ? Localize("Full", "完整", "Полный")
                        : mode.Value == HudMode.Compact ? Localize("Compact", "精简", "Компактный")
                        : Localize("Vanilla", "原版", "Штатный")
                    )
            )
        )
        {
            mode.Value = (HudMode)(((int)mode.Value + 1) % 3);
        }
        DrawSettingSlider(
            192,
            30,
            alpha,
            Localize("Opacity", "背景不透明度", "Непрозрачность фона"),
            0,
            100
        );
        DrawSettingSlider(266, 30, left, Localize("Left", "左边距", "Отступ слева"), 0, 300);
        DrawSettingSlider(340, 30, bottom, Localize("Bottom", "下边距", "Отступ снизу"), 0, 160);
        int detected = HudRules.AutoInset(Screen.width, Screen.height);
        string title = Localize("Ultrawide inset", "超宽屏内收", "Отступ");
        if (autoWide.Value)
            DetailLabel(new Rect(30, 414, 420, 44),
                $"{title}   {Screen.width} × {Screen.height}   {detected}%");
        else
            DetailLabel(new Rect(30,414,420,44),title+"   "+wideInset.Value+"% / "+SafePercent(Screen.width,Screen.height,true)+"%");
        if (DrawButton(new Rect(460, 421, 140, 38), Localize("Auto", "自动识别", "Авто"), autoWide.Value, 13))
            autoWide.Value = true;
        if (DrawButton(new Rect(610, 421, 140, 38), Localize("Manual", "手动调整", "Вручную"), !autoWide.Value, 13))
        {
            ManualScreen();
            NavigateToSection(1); editorTab=7; editingFont=false;
        }
    }

    internal sealed class Place
    {
        internal ConfigEntry<int> X,
            Y,
            Size;
    }

    internal static readonly Place[] places = new Place[18];
    internal static readonly int[] draftX = new int[places.Length],
        draftY = new int[places.Length],
        draftSize = new int[places.Length];
    static bool resizing;
    internal static BepInEx.Configuration.ConfigEntry<bool> snapLayout,
        flipCompass;
    internal static bool draftSnap,
        draftFlip;
    static bool lockX,
        lockY;
    static int selected,
        drag = -1;
    static Vector2 origin;
    static Rect initial;
    static readonly Rect[] groupStart = new Rect[places.Length];
    static int selection;

    static string PartName(int i) =>
        i switch
        {
            0 => Localize("Health", "生命", "Здоровье"),
            1 => Localize("Energy", "能量", "Энергия"),
            2 => Localize("Water", "水分", "Вода"),
            3 => Localize("Weapon", "武器组", "Оружие"),
            4 => Localize("Weight", "负重", "Вес"),
            5 => Localize("Grenade", "手雷", "Граната"),
            6 => Localize("Compass", "罗盘", "Компас"),
            7 => Localize("Squad", "队友栏", "Отряд"),
            8 => Localize("Zoom", "倍率", "Кратность"),
            9 => Localize("Reticle", "准星", "Прицел"),
            10 => Localize("Hit", "命中", "Попадание"),
            11 => Localize("Kill", "击杀", "Убийство"),
            12 => Localize("Self armor", "自身护甲", "Своя броня"),
            14 => Localize("Body damage", "肉伤", "Урон"),
            16 => Localize("Hit ammo", "命中弹药", "Патрон"),
            17 => Localize("Armor damage", "甲伤", "Урон броне"),
            15 => Localize("Target health", "敌方部位血量", "Здоровье цели"),
            _ => Localize("Target armor", "目标护甲", "Броня цели"),
        };

    static bool IsSelected(int i) => (selection & (1 << i)) != 0;

    static void SelectElement(int i, bool add)
    {
        if (add)
        {
            selection ^= 1 << i;
            if (selection == 0)
            {
                selection = 1 << i;
            }
            if (!IsSelected(i))
            {
                for (int j = 0; j < places.Length; j++)
                {
                    if (IsSelected(j))
                    {
                        i = j;
                        break;
                    }
                }
            }
        }
        else
        {
            selection = 1 << i;
        }
        selected = i;
    }

    static void ResetPlace(int i)
    {
        draftX[i] = draftY[i] = i == 10 || i == 11 ? 0 : -1;
        draftSize[i] = HudRules.LayoutScale(i);
        if (i is 14 or 16 or 17)
            draftDamageAlpha[
                i == 16 ? 0
                : i == 14 ? 1
                : 2
            ] = 100;
    }

    static Rect EditorBasis(int i)
    {
        var b=Hud.defaults[i];
        if(i==6 && compassDesign.Value==4){
            b.width*=HudRules.DialFactor;
            b.height*=HudRules.DialFactor;
        }
        return b;
    }

    static void EditorInput(Rect stage, Vector2 point, float W, float H, float k, float screenScale)
    {
        var e = Event.current;
        var mouse = (point - stage.position) / k;
        void Move(int i, float x, float y, int size)
        {
            if(size != draftSize[i] || Math.Abs(x-Hud.placed[i].x)>.1f || Math.Abs(y-Hud.placed[i].y)>.1f) ManualScreen();
            draftSize[i] = Math.Clamp(size, 50, 200);
            var basis = EditorBasis(i);
            float scale = draftSize[i] * .01f;
            if (i == 10 || i == 11)
            {
                float w = basis.width * scale,
                    h = basis.height * scale;
                draftX[i] = Mathf.RoundToInt(Mathf.Clamp(x, 0, W - w) + w / 2 - W / 2);
                draftY[i] = Mathf.RoundToInt(
                    Mathf.Clamp(y, 0, H - h) + h / 2 - (i == 10 ? H / 2 : H * 718 / 1080)
                );
                return;
            }
            draftX[i] = HudRules.EncodeAxis(x, W - basis.width * scale);
            draftY[i] = HudRules.EncodeAxis(y, H - basis.height * scale);
        }
        void MoveGroup(float dx, float dy)
        {
            float x = W,
                y = H,
                right = 0,
                bottom = 0;
            for (int j = 0; j < places.Length; j++)
            {
                if (IsSelected(j))
                {
                    var r = groupStart[j];
                    x = Math.Min(x, r.x);
                    y = Math.Min(y, r.y);
                    right = Math.Max(right, r.xMax);
                    bottom = Math.Max(bottom, r.yMax);
                }
            }
            if (drag >= 0)
            {
                dx = HudRules.SnapAxis(dx, x, right, W, k, draftSnap && !e.alt, ref lockX);
                dy = HudRules.SnapAxis(dy, y, bottom, H, k, draftSnap && !e.alt, ref lockY);
            }
            dx = HudRules.ShiftGroup(dx, x, right, W);
            dy = HudRules.ShiftGroup(dy, y, bottom, H);
            for (int j = 0; j < places.Length; j++)
            {
                if (IsSelected(j))
                {
                    Move(j, groupStart[j].x + dx, groupStart[j].y + dy, draftSize[j]);
                }
            }
        }
        void Zoom(int i, int delta)
        {
            var r = Hud.placed[i];
            var b = EditorBasis(i);
            int size = Math.Clamp(draftSize[i] + delta, 50, 200);
            Move(
                i,
                r.center.x - b.width * size * .005f,
                r.center.y - b.height * size * .005f,
                size
            );
        }

        void ZoomAll(int amount)
        {
            for (int j = 0; j < places.Length; j++)
            {
                if (IsSelected(j))
                {
                    Zoom(j, amount);
                }
            }
        }
        if (fullscreen)
        {
            if (FullTools(W, H, ZoomAll, Move))
            {
                return;
            }
        }
        else
        {
            LayoutTools(W, H, ZoomAll, Move);
        }
        if (dropdown != 0 || sectionTab != 1)
        {
            return;
        }
        if (drag >= 0 && (e.type == EventType.MouseDrag || e.type == EventType.MouseUp))
        {
            var d = mouse - origin;
            if (resizing)
            {
                var b = EditorBasis(drag);
                float ratio =
                    ((initial.width + d.x) * b.width + (initial.height + d.y) * b.height)
                    / (b.width * b.width + b.height * b.height);
                Move(drag, initial.x, initial.y, Mathf.RoundToInt(ratio * 100));
            }
            else if (d.sqrMagnitude > 0 || e.type == EventType.MouseDrag)
            {
                MoveGroup(d.x, d.y);
            }
            if (e.type == EventType.MouseUp)
            {
                drag = -1;
            }
            e.Use();
            return;
        }
        if (
            stage.Contains(point)
            && (e.type == EventType.ScrollWheel || e.type == EventType.MouseDown && e.button == 0)
        )
        {
            int i = InPreview(selected) && EditorBounds(selected,Hud.placed[selected]).Contains(mouse) && !e.shift ? selected : -1;
            if (i < 0)
            {
                float best = float.MaxValue;
                for (int j = 0; j < places.Length; j++)
                {
                    var r = EditorBounds(j,Hud.placed[j]);
                    if (!InPreview(j) || !r.Contains(mouse))
                    {
                        continue;
                    }
                    float area = r.width * r.height;
                    if (area < best)
                    {
                        best = area;
                        i = j;
                    }
                }
            }
            if (i >= 0)
            {
                if (e.shift && e.type == EventType.MouseDown)
                {
                    SelectElement(i, true);
                    e.Use();
                    return;
                }
                if (!IsSelected(i))
                {
                    SelectElement(i, false);
                }
                else
                {
                    selected = i;
                }
                CaptureUndoState();
                if (e.type == EventType.ScrollWheel)
                {
                    ZoomAll(e.delta.y < 0 ? 5 : -5);
                }
                else
                {
                    Array.Copy(Hud.placed, groupStart, places.Length);
                    lockX = lockY = false;
                    drag = i;
                    initial = Hud.placed[i];
                    origin = mouse;
                    var handle=EditorBounds(i,initial);
                    resizing = handle.xMax - mouse.x <= 10/k && handle.yMax - mouse.y <= 10/k;
                }
                e.Use();
                return;
            }
        }

        if (e.type == EventType.KeyDown && GUI.GetNameOfFocusedControl() != "HudFontSearch")
        {
            int dx =
                e.keyCode == KeyCode.LeftArrow ? -1
                : e.keyCode == KeyCode.RightArrow ? 1
                : 0;
            int dy =
                e.keyCode == KeyCode.UpArrow ? -1
                : e.keyCode == KeyCode.DownArrow ? 1
                : 0;
            if (dx != 0 || dy != 0)
            {
                CaptureUndoState();
                Array.Copy(Hud.placed, groupStart, places.Length);
                MoveGroup(dx / screenScale, dy / screenScale);
                e.Use();
            }
        }
    }
}

// -1 preserves the original dynamic colors, including game-provided warnings.
internal enum Shade
{
    Health,
    Energy,
    Water,
    Weight,
    Heavy,
    Critical,
    Gain,
    Loss,
    Gun,
    Ammo,
    Rounds,
    Fire,
    Zero,
    Mag,
    Low,
    Empty,
    Compass,
    Scale,
    Pin,
    Squad,
    Outline,
    Aim,
    Grenade,
    Rail,
    Hit,
    Armor,
    Break,
    Self,
    Head,
    Kill,
    Banner,
    HeadKill,
    HitAmmo,
    FleshValue,
    PlateValue,
    HealthyPart,
    WoundedPart,
    HurtPart,
    CriticalPart,
    BlackPart,
}

public sealed partial class Plugin
{
    static readonly (int rgb, string en, string zh, string ru)[] swatches =
    {
        (0xbde45e, "Health", "生命", "Здоровье"),
        (0xffc454, "Energy", "能量", "Энергия"),
        (0x65d7ff, "Hydration", "水分", "Вода"),
        (0xe4e6dd, "Weight", "负重", "Вес"),
        (0xf6c44f, "Overweight", "超重", "Перегруз"),
        (0xf36c56, "Severe", "超重警告", "Перегруз!"),
        (0x81f6bd, "Gain", "增益", "Рост"),
        (0xff8c7d, "Loss", "减益", "Потеря"),
        (0xfffef6, "Weapon", "武器剪影与名称", "Оружие"),
        (0xb5fff3, "Ammo", "弹种", "Патрон"),
        (0xeeeadd, "Rounds", "余弹与容量", "Патроны"),
        (0x90ffed, "Mode", "射击模式与膛内弹", "Режим"),
        (0xeeeadd, "Zeroing", "归零", "Пристрелка"),
        (0xeeeadd, "Magazines", "弹匣", "Магазины"),
        (0xffd27b, "Low ammo", "低弹量", "Мало патронов"),
        (0xff6552, "Empty", "空弹", "Пусто"),
        (0x91ffe7, "Bearing", "方位角", "Азимут"),
        (0xeeeadd, "Ticks", "罗盘刻度", "Шкала"),
        (0x78ffe4, "Squad pin", "罗盘队友标", "Метка союзника"),
        (0x91f5d5, "Squad", "队友栏", "Отряд"),
        (0x59ffdb, "Outline", "队友轮廓", "Контур"),
        (0xffffff, "Reticle", "准星", "Прицел"),
        (0xfffef6, "Grenade", "手雷", "Граната"),
        (0x91ffe7, "Ammo bar", "弹量条", "Шкала патронов"),
        (0xffffff, "Hit", "命中", "Попадание"),
        (0x70d6ff, "Armor", "护甲", "Броня"),
        (0xffbf54, "Armor break", "破甲", "Пробитие"),
        (0xff6059, "Own armor", "自身破甲", "Своя броня"),
        (0xffcf68, "Head hit", "爆头命中", "В голову"),
        (0xff6355, "Kill marker", "击杀标记", "Убийство"),
        (0xecfaff, "Kill banner", "击杀提示", "Уведомление"),
        (0xffcb72, "Headshot", "爆头击杀", "Хедшот"),
        (0xeeeadd, "Hit ammo", "命中弹药", "Патрон"),
        (0xeeeadd, "Body damage", "肉伤数字", "Урон"),
        (0xffcb58, "Armor damage", "甲伤数字", "Урон броне"),
        (0xacf495, "Healthy", "敌方 · 健康", "Здоровье"),
        (0xf7d074, "Wounded", "敌方 · 轻伤", "Ранение"),
        (0xff985b, "Hurt", "敌方 · 重伤", "Травма"),
        (0xff6159, "Critical", "敌方 · 濒危", "Критично"),
        (0xff6159, "Destroyed", "敌方 · 打黑", "Уничтожено"),
    };
    static readonly ConfigEntry<int>[] overrides = new ConfigEntry<int>[swatches.Length];
    static int chosen,
        pending = -1;

    static void CommitTint()
    {
        if (pending >= 0)
        {
            overrides[chosen].Value = pending;
            pending = -1;
        }
    }

    void BindPalette()
    {
        for (int i = 0; i < overrides.Length; i++)
        {
            var key = ((Shade)i).ToString();
            overrides[i] = Config.Bind(
                "05 Colors",
                key,
                -1,
                new ConfigDescription(
                    key,
                    new AcceptableValueRange<int>(-1, 0xffffff),
                    new ConfigurationManagerAttributes { Browsable = false }
                )
            );
        }
    }

    internal static int Tint(Shade key, int original)
    {
        if(pieceInk>=0 && key is Shade.Gun or Shade.Ammo or Shade.Rounds or Shade.Fire or Shade.Zero or Shade.Mag) return pieceInk;
        int v = overrides[(int)key]?.Value ?? -1;
        return v < 0 ? original : v;
    }

    internal static Color Ink(Shade key, Color original)
    {
        int v = Tint(key, -1);
        return v < 0 ? original : RgbColor(v, original.a);
    }

    internal static Color RgbColor(int v, float a = 1) =>
        new Color((v >> 16) / 255f, (v >> 8 & 255) / 255f, (v & 255) / 255f, a);

    static readonly int[] preset =
    {
        0xffffff,
        0xeeeadd,
        0xbde45e,
        0x81f6bd,
        0x78ffe4,
        0x65d7ff,
        0x659aff,
        0xbb96ff,
        0xff98ce,
        0xff6552,
        0xff9953,
        0xffd27b,
        0xb6c4c9,
        0x10171d,
    };

    static void PalettePanel(Action<float, float, float, float, Color> fill, Color teal)
    {
        if (GUIUtility.hotControl == 0)
        {
            CommitTint();
        }
        string Title(int i)
        {
            var s = swatches[i];
            return Localize(s.en, s.zh, s.ru);
        }
        void Group(int i, string name)
        {
            float x = 22 + i * 149;
            if (DetailButton(new Rect(x, 114, 145, 34), name) && chosen / 8 != i)
            {
                chosen = i * 8;
            }
            if (chosen / 8 == i)
            {
                fill(x, 145, 145, 3, teal);
            }
        }
        Group(0, Localize("Vitals", "状态", "Состояние"));
        Group(1, Localize("Weapon", "武器", "Оружие"));
        Group(2, Localize("Tactical", "战术", "Тактика"));
        Group(3, Localize("Hits", "命中", "Попадания"));
        Group(4, Localize("Damage", "伤害反馈", "Урон"));
        for (int j = 0; j < 8; j++)
        {
            int i = chosen / 8 * 8 + j,
                y = 157 + j * 37;
            if (DetailButton(new Rect(22, y, 257, 34), Title(i)))
            {
                chosen = i;
            }
            fill(34, y + 10, 14, 14, RgbColor(Tint((Shade)i, swatches[i].rgb)));
            if (i == chosen)
            {
                fill(22, y, 3, 34, teal);
            }
        }
        var cfg = overrides[chosen];
        int v = pending >= 0 ? pending : Tint((Shade)chosen, swatches[chosen].rgb),
            next = 0;
        fill(300, 158, 462, 44, new Color(.09f, .15f, .17f));
        fill(311, 167, 46, 26, RgbColor(v));
        DetailLabel(
            new Rect(368, 168, 380, 28),
            Title(chosen)
                + "    #"
                + v.ToString("X6")
                + (
                    cfg.Value < 0 && pending < 0
                        ? Localize("    Default", "    默认", "    По умолчанию")
                        : ""
                )
        );
        for (int j = 0; j < 3; j++)
        {
            int y = 218 + j * 37,
                shift = 16 - 8 * j,
                k = v >> shift & 255;
            DetailLabel(new Rect(304, y - 5, 70, 26), "RGB"[j] + "   " + k);
            next |=
                Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(380, y, 376, 20), k, 0, 255))
                << shift;
        }
        for (int i = 0; i < preset.Length; i++)
        {
            int x = 301 + i % 7 * 66,
                y = 322 + i / 7 * 39;
            if (DetailButton(new Rect(x, y, 61, 35), ""))
            {
                next = preset[i];
            }
            fill(x + 5, y + 5, 51, 25, RgbColor(preset[i]));
        }
        if (next != v)
        {
            pending = next;
        }
        if (GUIUtility.hotControl == 0)
        {
            CommitTint();
        }
        if (chosen == (int)Shade.Pin && Event.current.type == EventType.Repaint)
        {
            Hud.DrawPin(710, 180, 1, next);
            Hud.DrawPin(739, 180, 4, next);
        }
        if (
            DetailButton(
                new Rect(301, 410, 224, 40),
                Localize("Reset selected", "当前项恢复默认", "Сбросить цвет")
            )
        )
        {
            cfg.Value = -1;
        }
        if (
            DetailButton(
                new Rect(533, 410, 229, 40),
                Localize("Reset all colors", "全部配色恢复默认", "Сбросить все цвета")
            )
        )
        {
            foreach (var entry in overrides)
            {
                if (entry.Value >= 0)
                {
                    entry.Value = -1;
                }
            }
        }
    }
}
