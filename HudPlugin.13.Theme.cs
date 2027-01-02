using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;

namespace ResonanceHUD;

public sealed partial class Plugin
{
    static ConfigEntry<int> themeMode,
        retroHue;
    internal static ConfigEntry<bool> retroVertical;
    internal static bool RetroStrip => Retro && !retroVertical.Value;
    static ConfigEntry<string> scratch,
        lastProfile;
    static readonly ConfigEntry<string>[] templates = new ConfigEntry<string>[4];
    static readonly List<ConfigEntryBase> visualEntries = new();
    static readonly int[] retroColors =
    {
        0xffaf22,
        0xff4338,
        0x62ff78,
        0x42afff,
        0xff941e,
        0xeeeadd,
    };
    static bool switchingTheme;
    static ConfigEntry<bool> glowEnabled;
    static ConfigEntry<int> glowStrength, glowRadius;
    internal static float GlowPower =>
        Retro && glowEnabled?.Value == true ? Mathf.Clamp(glowStrength.Value, 0, 100) * .01f : 0;
    internal static float GlowSpread => Mathf.Clamp(glowRadius.Value, 1, 20);

    internal static bool UseDialFace(int id) =>
        Retro
        && angularDigits.Value
        && (uint)id < typePrefs.Length
        && typePrefs[id]?.Value == "Bahnschrift";

    internal static bool Retro =>
        retroHue != null && retroHue.Value >= 0 && retroHue.Value < retroColors.Length;
    internal static int RetroColor => Retro ? retroColors[retroHue.Value] : 0xffaf22;

    static bool IsVisual(ConfigDefinition d)
    {
        if (d.Section == "09 Media")
            return d.Key.StartsWith("Font ", StringComparison.Ordinal);
        if (d.Section is "04 Layout" or "05 Colors")
            return true;
        if (d.Section == "01 HUD")
            return d.Key is not ("Language" or "Mode");
        if (d.Section is not ("02 Modules" or "03 Tactical"))
            return false;
        foreach (
            string word in new[]
            {
                "audio",
                "volume",
                "sound",
                "overlay",
                "debug",
                "diagnostic",
                "hideout",
                "keybind",
                "logging",
                "probe",
            }
        )
            if (d.Key.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
                return false;
        return true;
    }

    void BindThemes()
    {
        ConfigDescription Hidden(string key) =>
            new ConfigDescription(
                key,
                null,
                new ConfigurationManagerAttributes { Browsable = false }
            );
        lastProfile = Config.Bind("10 Themes", "Current preset", "", Hidden("Current preset"));
        themeMode = Config.Bind("10 Themes", "Selection", 2, Hidden("Selection"));
        retroHue = Config.Bind("10 Themes", "Retro hue", -1, Hidden("Retro hue"));
        scratch = Config.Bind("10 Themes", "Last custom", "", Hidden("Last custom"));
        for (int i = 0; i < templates.Length; i++)
            templates[i] = Config.Bind(
                "10 Themes",
                "Template " + (i + 1),
                "",
                Hidden("Custom appearance")
            );
        foreach (var key in Config.Keys)
            if (IsVisual(key) && Config[key] != aim && Config[key] != hideNativeAmmo
                && Config[key] != statusRow && Config[key] != poseTheme)
                visualEntries.Add(Config[key]);
        retroVertical = Config.Bind(
            "10 Themes",
            "Vertical vitals",
            false,
            Hidden("Vertical vitals")
        );
        for (int i = 0; i < 4; i++)
        {
            iconModes[i] = Config.Bind("10 Themes", "Status icon " + i, 0, Hidden("Status icon"));
            visualEntries.Add(iconModes[i]);
        }
        sharpBolt = Config.Bind("10 Themes", "Pointed bolt", false, Hidden("Pointed bolt"));
        angularDigits = Config.Bind(
            "10 Themes",
            "Angular vital digits",
            false,
            Hidden("Angular vital digits")
        );
        visualEntries.Add(sharpBolt);
        visualEntries.Add(angularDigits);
        visualEntries.Add(retroVertical);
        visualEntries.Add(retroHue);
        glowEnabled = Config.Bind("10 Themes", "Glow", !StandardColors, Hidden("Glow"));
        glowStrength = Config.Bind("10 Themes", "Glow intensity", 45, Hidden("Glow intensity"));
        glowRadius = Config.Bind("10 Themes", "Glow spread", 9, Hidden("Glow spread"));
        visualEntries.Add(glowEnabled);
        visualEntries.Add(glowStrength);
        visualEntries.Add(glowRadius);
        BindPieces();
        Config.SettingChanged += VisualChanged;
    }

    static void VisualChanged(object sender, SettingChangedEventArgs e)
    {
        if (!switchingTheme && visualEntries.Contains(e.ChangedSetting))
        {
            if (themeMode.Value != 2)
                themeMode.Value = 2;
            if (!LayoutSetting(e.ChangedSetting))
            {
                lastProfile.Value = "";
                presetIndex = -1;
            }
        }
    }

    static string Snapshot()
    {
        var b = new StringBuilder();
        foreach (var entry in visualEntries)
            b.Append(entry.Definition.Section)
                .Append('|')
                .Append(entry.Definition.Key)
                .Append('|')
                .Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(entry.GetSerializedValue())))
                .Append(';');
        return b.ToString();
    }

    static void RestoreTheme(string raw)
    {
        var map = new Dictionary<string, string>();
        foreach (string row in raw.Split(';'))
        {
            if (row.Length == 0)
                continue;
            int i = row.LastIndexOf('|');
            if (i < 1)
                throw new FormatException();
            map[row.Substring(0, i)] = Encoding.UTF8.GetString(
                Convert.FromBase64String(row.Substring(i + 1))
            );
        }
        foreach (var item in visualEntries)
            if (map.TryGetValue(item.Definition.Section + "|" + item.Definition.Key, out var value))
                if (!editorStyle || !LayoutSetting(item))
                    item.SetSerializedValue(value);
    }

    static bool editorStyle;

    static bool LayoutSetting(ConfigEntryBase item)
    {
        if (
            item.Definition.Section == "04 Layout"
            || item == snapLayout
            || item == flipCompass
            || item == guideConfig
            || item == left
            || item == bottom
            || item == vitalX
            || item == vitalY
            || item == grenadeLeft
        )
            return true;
        foreach (var part in places)
            if (item == part.Size || item == part.X || item == part.Y)
                return true;
        foreach (var entry in damageAlpha)
            if (item == entry)
                return true;
        return false;
    }

    internal const int StandardHue = 5;
    internal static bool StandardColors => Retro && retroHue.Value == StandardHue;
    static readonly Shade[] paletteKeys = new[]
    {
        Shade.Health,
        Shade.Energy,
        Shade.Water,
        Shade.Weight,
        Shade.Gain,
        Shade.Gun,
        Shade.Ammo,
        Shade.Rounds,
        Shade.Fire,
        Shade.Zero,
        Shade.Mag,
        Shade.Compass,
        Shade.Scale,
        Shade.Pin,
        Shade.Grenade,
        Shade.Rail,
    };

    static void ApplyRetroPalette()
    {
        foreach (var key in paletteKeys)
            overrides[(int)key].Value = StandardColors ? -1 : RetroColor;
    }

        static string Hue(int i) =>
            i switch
            {
                0 => Localize("Amber", "琥珀", "Янтарь"),
                1 => Localize("Neon red", "荧光红", "Красный"),
                2 => Localize("Neon green", "荧光绿", "Зелёный"),
                3 => Localize("Neon blue", "荧光蓝", "Синий"),
                4 => Localize("Orange", "经典橙", "Оранж."),
                _ => Localize("Standard", "标准配色", "Стандарт"),
            };
        static void Recolor(int i)
        {
            if (i == retroHue.Value)
                return;
            CommitTint();
            bool save = settingsFile.SaveOnConfigSet;
            try
            {
                settingsFile.SaveOnConfigSet = false;
                if (StandardColors || i == StandardHue)
                    glowEnabled.Value = i != StandardHue;
                retroHue.Value = i;
                ApplyRetroPalette();
                settingsFile.Save();
            }
            finally
            {
                settingsFile.SaveOnConfigSet = save;
            }
            apply = true;
        }
    static void ChooseTheme(int mode, int hue = -1, string data = null, bool vertical = false)
    {
        CommitTint();
        if (mode == 2 && data == null && themeMode.Value == 2)
            return;
        bool auto = settingsFile.SaveOnConfigSet;
        string before = Snapshot();
        int previous = themeMode.Value;
        try
        {
            switchingTheme = true;
            settingsFile.SaveOnConfigSet = false;
            if (mode != 2 && previous == 2)
                scratch.Value = before;
            if (mode == 2)
            {
                string chosen = data ?? scratch.Value;
                if (chosen.Length > 0)
                    RestoreTheme(chosen);
            }
            else
            {
                foreach (var entry in visualEntries)
                    if (
                        entry.Definition.Section is not ("12 Weapon layout" or "11 Display") && !(editorStyle && LayoutSetting(entry))
                        && entry != gunZoom && entry != gunArt && entry != gunTitle && entry != gunAmmo
                        && entry != gunMode && entry != gunZero && entry != gunCount
                        && entry != statusRow && entry != poseTheme && entry != gunReserve && entry != gunRule
                        && Array.IndexOf<ConfigEntryBase>(iconModes, entry) < 0
                    )
                        entry.BoxedValue = entry.DefaultValue;
                if (mode == 1)
                {
                    retroHue.Value = hue;
                    glowEnabled.Value = hue != StandardHue;
                    sharpBolt.Value = true;
                    angularDigits.Value = false;
                    compassDesign.Value = 4;
                    foreach (int region in textIds)
                        typePrefs[region].Value = string.Empty;
                    retroVertical.Value = vertical;
                    ApplyRetroPalette();
                }
            }
            themeMode.Value = mode;
            settingsFile.Save();
            if (!editorStyle)
            {
                lastProfile.Value = "";
                LoadLayoutDraft();
            }
            apply = true;
            scan = true;
        }
        catch (Exception ex)
        {
            RestoreTheme(before);
            themeMode.Value = previous;
            Warn(ex);
        }
        finally
        {
            settingsFile.SaveOnConfigSet = auto;
            switchingTheme = false;
        }
    }

    static int themeTab;
    internal static ConfigEntry<bool> sharpBolt,
        angularDigits;
    internal static readonly ConfigEntry<int>[] iconModes = new ConfigEntry<int>[4];

    static void ThemePage()
    {
        bool Btn(float x, float y, float w, string title, bool on = false) =>
            DrawButton(new Rect(x, y, w, 36), title, on, 13);
        string L(string en, string zh, string ru) => Localize(en, zh, ru);
        if (!Retro && themeTab == 2)
            themeTab = 0;
        if (Btn(24, 110, Retro ? 174 : 235, L("Theme", "界面主题", "Тема"), themeTab == 0))
            themeTab = 0;
        if (Btn(Retro ? 210 : 271, 110, Retro ? 174 : 235, L("Status icons", "状态图标", "Значки"), themeTab == 1))
            themeTab = 1;
        if (Retro && Btn(396, 110, 174, L("Glow", "复古荧光", "Свечение"), themeTab == 2))
            themeTab = 2;
        if (Btn(Retro ? 582 : 518, 110, Retro ? 174 : 238, L("Presets ▾", "布局预设 ▾", "Профили"), false))
        {
            NavigateToSection(1);
            firstRow = 0;
            dropdown = 1;
            return;
        }
        if (themeTab == 2)
        {
            if (Btn(24, 175, 360, L("Glow on", "开启荧光", "Включить"), glowEnabled.Value))
                glowEnabled.Value = true;
            if (Btn(396, 175, 360, L("Glow off", "关闭荧光", "Выключить"), !glowEnabled.Value))
                glowEnabled.Value = false;
            DrawSettingSlider(236, 24, glowStrength, L("Intensity (%)", "荧光强度 (%)", "Яркость (%)"), 0, 100);
            DrawSettingSlider(320, 24, glowRadius, L("Spread", "扩散范围", "Радиус"), 1, 20);
            if (Btn(24, 420, 360, L("Reset glow", "恢复默认荧光", "Сбросить")))
            {
                glowEnabled.Value = !StandardColors;
                glowStrength.Value = 45;
                glowRadius.Value = 9;
            }
            if (Btn(396, 420, 360, L("Preview ›", "布局预览 ›", "Просмотр ›")))
                NavigateToSection(1);
            return;
        }
        if (themeTab == 1)
        {
            string[] rows =
            {
                L("All icons", "整套切换", "Все"),
                L("Health", "生命", "Здоровье"),
                L("Energy", "能量", "Энергия"),
                L("Water", "水分", "Вода"),
                L("Weight", "负重", "Вес"),
            };
            string[] names =
            {
                L("Solid", "实心", "Сплошные"),
                L("Translucent", "半透明", "Прозрачные"),
                L("Outline", "描边", "Контур"),
            };
            for (int r = 0; r < 5; r++)
            {
                float y = 172 + r * 54;
                DetailLabel(new Rect(24, y, 162, 36), rows[r]);
                for (int m = 0; m < 3; m++)
                {
                    bool on = true;
                    for (int j = 0; j < 4; j++)
                        if ((r == 0 || j == r - 1) && iconModes[j].Value != m)
                            on = false;
                    if (Btn(193 + m * 190, y, 182, names[m], on))
                        for (int j = 0; j < 4; j++)
                            if (r == 0 || j == r - 1)
                                iconModes[j].Value = m;
                }
            }
            DetailLabel(new Rect(24, 441, 162, 36), L("Energy shape", "能量造型", "Энергия"));
            if (
                Btn(
                    193,
                    441,
                    275,
                    L("Bolt 1 · Wide", "闪电一 · 宽版", "Молния 1"),
                    !sharpBolt.Value
                )
            )
                sharpBolt.Value = false;
            if (
                Btn(
                    480,
                    441,
                    275,
                    L("Bolt 2 · Pointed", "闪电二 · 尖尾", "Молния 2"),
                    sharpBolt.Value
                )
            )
                sharpBolt.Value = true;
            return;
        }
        if (Btn(24, 176, 226, L("Standard", "标准版", "Стандарт"), themeMode.Value == 0))
            ChooseTheme(0);
        if (Btn(262, 176, 242, L("Retro", "复古风格", "Янтарь"), themeMode.Value == 1))
            ChooseTheme(1, 0);
        if (Btn(516, 176, 240, L("Custom", "自定义", "Свой"), themeMode.Value == 2))
            ChooseTheme(2);
        if (!Retro)
        {
            DetailLabel(
                new Rect(24, 238, 732, 38),
                themeMode.Value == 0
                    ? L(
                        "Standard · Original panel colors",
                        "标准版 · 使用各面板的独立配色",
                        "Стандарт · Цвета панелей"
                    )
                    : L("Custom · Standard base", "自定义 · 基于标准版", "Свой · Стандарт")
            );
            DetailLabel(
                new Rect(24, 282, 732, 36),
                L(
                    "Use Colors and Fonts on the left to edit individual panels.",
                    "在左侧「界面配色」和「区块字体」中分别调整每个面板。",
                    "Цвета и шрифты доступны слева."
                )
            );
            if (Btn(24, 340, 360, L("Colors ›", "界面配色 ›", "Цвета ›")))
                page = 6;
            if (Btn(396, 340, 360, L("Fonts ›", "区块字体 ›", "Шрифты ›")))
                page = 8;
            return;
        }
        DrawSettingFill(24, 230, 732, 36, new Color(.18f, .15f, .10f));
        DrawSettingFill(24, 230, 3, 36, RgbColor(RetroColor));
        DetailLabel(
            new Rect(36, 230, 710, 36),
            themeMode.Value == 2
                ? L(
                    "Retro · Custom settings",
                    "复古风格专属 · 自定义设置",
                    "Янтарь · Свои параметры"
                )
                : L("Retro · Theme settings", "复古风格专属设置", "Янтарь · Настройки темы")
        );
        for (int i = 0; i < retroColors.Length; i++)
        {
            if (Btn(24 + i * 123, 275, 117, Hue(i), retroHue.Value == i))
                Recolor(i);
            DrawSettingFill(24 + i * 123, 312, 117, 3, RgbColor(retroColors[i]));
        }
        if (Btn(24, 330, 360, L("Horizontal", "横向排列", "В ряд"), RetroStrip))
            retroVertical.Value = false;
        if (Btn(396, 330, 360, L("Vertical", "纵向排列", "Столбец"), retroVertical.Value))
            retroVertical.Value = true;
        if (
            Btn(
                24,
                385,
                360,
                L("E  Retro dial", "E  复古弧盘", "E Ретро"),
                compassDesign.Value == 4
            )
        )
            compassDesign.Value = 4;
        if (Btn(396, 385, 360, L("Orange glass", "经典橙 · 半透明图标", "Оранжевый")))
        {
            Recolor(4);
            foreach (var icon in iconModes)
                icon.Value = 1;
        }
        if (
            Btn(
                24,
                440,
                360,
                L("Retro · Font", "复古 · 跟随区块字体", "Цифры · Шрифт"),
                !angularDigits.Value
            )
        )
            angularDigits.Value = false;
        if (
            Btn(
                396,
                440,
                360,
                L("Amber type", "琥珀复古字体", "Цифры · Узкие"),
                angularDigits.Value
            )
        )
            angularDigits.Value = true;
    }
}

static partial class Hud
{
    static readonly Texture2D[] variants = new Texture2D[10];
    static Texture2D glowStamp;

    // Reuse a soft two-lobe falloff in both IMGUI and the overlay canvas.
    static void Halo(float x, float y, float w, float h, int rgb, float gain)
    {
        float power = Plugin.GlowPower * gain;
        if (power <= 0 || (!BattleUI.Active && Event.current.type != EventType.Repaint))
            return;
        if (!glowStamp)
        {
            const int n = 64;
            var pixels = new Color[n * n];
            for (int i = 0; i < pixels.Length; i++)
            {
                float u = (i % n - 31.5f) / 31.5f, v = (i / n - 31.5f) / 31.5f;
                float d = u * u + v * v;
                float a = Mathf.Max(0, .65f * Mathf.Exp(-4 * d) + .35f * Mathf.Exp(-12 * d) - .012f);
                pixels[i] = new Color(1, 1, 1, a);
            }
            glowStamp = new Texture2D(n, n, TextureFormat.RGBA32, false);
            glowStamp.wrapMode = TextureWrapMode.Clamp;
            glowStamp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            glowStamp.SetPixels(pixels);
            glowStamp.Apply(false, true);
        }
        float dx = w * .85f + Plugin.GlowSpread, dy = h * .85f + Plugin.GlowSpread;
        var saved = BattleUI.color;
        BattleUI.color = Plugin.RgbColor(rgb, Mathf.Clamp01(power));
        BattleUI.DrawTexture(new Rect(x - dx, y - dy, dx * 2, dy * 2), glowStamp);
        BattleUI.color = saved;
    }

    static Texture2D PickIcon(int id, Texture2D original)
    {
        int m = Plugin.iconModes[id == 4 ? 1 : id]?.Value ?? 0;
        return m == 1 || m == 2 ? variants[id * 2 + m - 1] : original;
    }

    static void BuildVariants(int id, Color[] source, int n)
    {
        var pixels = new Color[source.Length];
        for (int mode = 0; mode < 2; mode++)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                float a = source[i].a;
                int x = i % n,
                    y = i / n,
                    k = n / 16;
                bool edge =
                    x < k
                    || y < k
                    || x >= n - k
                    || y >= n - k
                    || source[i - k].a < .5f
                    || source[i + k].a < .5f
                    || source[i - n * k].a < .5f
                    || source[i + n * k].a < .5f;
                pixels[i] = new Color(
                    1,
                    1,
                    1,
                    a * (mode == 0 ? (edge ? .86f : .62f) : (edge ? 1f : .08f))
                );
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
            tex.filterMode = FilterMode.Trilinear;
            tex.SetPixels(pixels);
            tex.Apply(true, true);
            variants[id * 2 + mode] = tex;
        }
    }

    static Texture2D pointedBolt,
        angularAtlas;

    static Texture2D BoltTwo()
    {
        if (!pointedBolt)
        {
            const int n = 128;
            var pixels = new Color[n * n];
            int[] x =  { 58, 105, 72, 103, 29, 53, 23 },
                y =  { 124, 124, 80, 80, 4, 56, 56 };
            for (int v = 0; v < n; v++)
            for (int u = 0; u < n; u++)
            {
                bool inside = false;
                for (int i = 0, j = x.Length - 1; i < x.Length; j = i++)
                    if (
                        (y[i] > v) != (y[j] > v)
                        && u < x[i] + (float)(x[j] - x[i]) * (v - y[i]) / (y[j] - y[i])
                    )
                        inside = !inside;
                pixels[v * n + u] = new Color(1, 1, 1, inside ? 1 : 0);
            }
            BuildVariants(4, pixels, n);
            pointedBolt = new Texture2D(n, n, TextureFormat.RGBA32, true);
            pointedBolt.filterMode = FilterMode.Trilinear;
            pointedBolt.SetPixels(pixels);
            pointedBolt.Apply(true, true);
        }
        return PickIcon(4, pointedBolt);
    }

    const string DialChars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ.-+/°×: m";
    const int Tile = 48,
        Rows = 6,
        Cols = 8,
        TileH = 72;

    const int FaceCount = 5;

    enum AmberFace
    {
        Equipment,
        Status,
        Bearing,
        Scale,
        Optics,
    }

    static readonly float[] advances = new float[FaceCount * DialChars.Length];

    static Texture2D MakeDialAtlas()
    {
        const int w = Cols * Tile;
        var pixels = new Color32[w * TileH * Rows * FaceCount];
        // Generated 28 x 48 coverage rows. Shared glyphs are copied from the equipment bank.
        void Glyph(AmberFace face, char key, int width, string rows = null)
        {
            int k = DialChars.IndexOf(key);
            advances[(int)face * DialChars.Length + k] = width * .001f;
            int start = k / Cols * TileH * w + k % Cols * Tile;
            int origin = start + (int)face * Rows * TileH * w;
            if (rows == null)
            {
                if (face != AmberFace.Equipment)
                    for (int y = 0; y < TileH; y++)
                        Array.Copy(pixels, start + y * w, pixels, origin + y * w, Tile);
                return;
            }
            var bits = new uint[48];
            for (int y = 0; y < 48; y++)
            for (int j = 0; j < 7; j++)
            {
                char ch = rows[y * 7 + j];
                bits[y] = bits[y] * 16 + (uint)(ch <= '9' ? ch - '0' : 10 + ch - 'a');
            }
            for (int y = 2; y < 70; y++)
            for (int x = 3; x < 45; x++)
            {
                int coverage = 0;
                for (int j = 0; j < 4; j++)
                {
                    uint row = bits[((69 - y) * 4 + j) * 48 / 272];
                    for (int i = 0; i < 4; i++)
                        coverage += (int)((row >> (((x - 3) * 4 + i) / 6)) & 1);
                }
                pixels[origin + y * w + x] = new Color32(
                    255,
                    255,
                    255,
                    (byte)(coverage * 255 / 16)
                );
            }
        }
        Glyph(
            AmberFace.Equipment,
            '0',
            714,
            "000000007fff801ffffe03fffff03fffff87fffffc7fe0ffcff801feff000feff0007efe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007fff000feff801fe7fe07fe7fffffe3fffffc1fffffc0fffff803ffff000fffc000000000000000"
        );
        Glyph(
            AmberFace.Equipment,
            '1',
            412,
            "00000003fe0000ffff000ffffc00fffff80fffffe0ffffff8ffffffcffffffeffffffffffffffffffffefff80fcfff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000ffe00003fc00001f8000000000000000000"
        );
        Glyph(
            AmberFace.Equipment,
            '2',
            588,
            "00000000fffff01fffffc3fffffe7ffffff7fe07ff7f800ff7f8003e7f000007e000007e000007e000007e000007e000007f000007f000007f800007f800007fc00003fe00003ff00001ffc0000ffe00007ff00001ff80000ffc00007fe00003ff00001ff80000ffc00007fe00003ff00000ff800007fc00003fe00001ff00001ff00000ff00000ff00001ff00007ff7ffffff7ffffff7ffffff7ffffff3fffffc00000000000000"
        );
        Glyph(
            AmberFace.Equipment,
            '3',
            583,
            "000000003fffe00fffff81fffffe3fffffe7fffffeffffffeffe003eff8000cff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff80000ffc00007fffe003ffff001ffff001ffff001ffff003ffff007fffe00fff0000ff80000fe00000fe00000fe00000fc00000fc00000fc00000fe00000fe00000fe0000efe0003eff0007effc00feffffffe7fffffe3fffffe1fffffe07ffffc01fffe000000000000000"
        );
        Glyph(
            AmberFace.Equipment,
            '4',
            688,
            "000000007e000007f800007f800007fc00007fc00007fe00007fe00007ff00007ff80007ff80007ffc0007ffc0007efe0007c7f0007c3f0007c3f8007c1f8007c1fc007c0fc007c07e007c07e007c03f007c03f007c01f807c00f807c00fc07c007c0fc007e0fc007f1fe00ffffffffffffffffffffffffffffffffffffffffffff1fe00000fc00000fc000007c000007c000007c000007c000007c000007c000007c000007c0000"
        );
        Glyph(
            AmberFace.Equipment,
            '5',
            594,
            "00000007fffffe7fffffe7fffffe7fffffe7fffffe7fffffe00001fe000007e000007e000007e000007e000007e000007e000007e000007e000007e000007e00000fe00001fe07ffffe0fffffe1fffffe3fffffe7fffffeffffffeff801fcff00030fe00000fe00000fe00000fe00000fe00000fe00000fe00000fe00000fe00000fe00000fe00000fe00000ff00000ff0001effc007f7ffffff3ffffff1fffffe0fffffe07ffff8"
        );
        Glyph(
            AmberFace.Equipment,
            '6',
            636,
            "00000000ffffc00ffffe00fffff00fffff80fffffe00003ff00000ff000007f000003f000003f000001f000001f000001f000001f000001f000001f000001f000001f000001f000001f07fffff0ffffff1ffffff3ffffff7fe001fffc001fff8001fff0001ffc0001ff80001ff80001ff80001ff80001ff80001ff80001ff80001ff80001ffc0003ffe0007fff0007fff000ffffc03ff7fffffe1fffff80fffff007fffe003fffc0"
        );
        Glyph(
            AmberFace.Equipment,
            '7',
            620,
            "0000000ffffffffffffffffffffffffffffffffffffe00000fe000007e000007f000007f000003f000003f800001f800001f800001fc00000fc00000fc00000fe000007e000007f000003f000003f000003f800001f800001f800001fc00000fc00000fe00000fe000007e000007f000003f000003f000003f800001f800001fc00001fc00000fc00000fe000007e000007e000007f000003f000003f800003f800001f800001fc0"
        );
        Glyph(
            AmberFace.Equipment,
            '8',
            667,
            "000000001fff8007ffff00fffff81fffffc1fffffc3fffffe7fc03fe7f801fe7f000fe7f000fe7f000fe7f000fe7f000fe7f000fe7f000fe7f001fe7f801fc3fc07fc1fffff80fffff00fffff007fffe007fffe00fffff03fffff83fffffc7fe07fe7f803feff001feff000fffe000fffe000fffe000fffe000fffe000fffe000fffe000ffff000ffff001ff7f803fe7fffffe3fffffc3fffff80fffff807fffe003fffc00000000"
        );
        Glyph(
            AmberFace.Equipment,
            '9',
            636,
            "000000003fffc007fffe00fffff01fffff87fffffeffc03ffff000fffe0007ffe0003ffc0003ff80001ff80001ff80001ff80001ff80003ff80007ff8000fff8001fff8003fff8007feffffffcffffff8ffffff0fffffe0f800000f800000f800000f800000f800000f800000f800000f800000f800000f800000f800000f800000f800000fc00000fe00000ff00000ff00000ffc00007fffff01fffff00fffff007ffff003ffff0"
        );
        Glyph(
            AmberFace.Equipment,
            'A',
            765,
            "001f800003fc00003fc00003fc00003fe00007fe00007fe00007fe00007ff0000fff0000fff0000fff0000fff0001fff8001fff8001fff8001fdf8001f9fc003f9fc003f9fc003f9fc003f0fc007f0fe007f0fe007f0fe007e07e00fe07f00fe07f00fffff00fffff01fffff01fffff81fffff81fffff81fffff83fffffc3fc01fc3f801fc3f800fc7f800fc7f000fe7f000fe7f000fe7f0007e7e0007e7e0003e3c000000000000"
        );
        Glyph(
            AmberFace.Equipment,
            'B',
            667,
            "0000000000000000ffff803ffffc07ffffe0ffffff1ffffff1ffffff3ffffff3ffffff3fe01ff3fc00ff3f800ff3f8007f3f0007f3f0007f7f8007f7f8007f3f800ff1fc00ff1ff01ff0ff83ff0ffffff0ffffff0ffffff1ffffff1ffffff3ffffff3ff01ff3fc00ff7f800ff7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f800ff7fc00ff3ff01ff3ffffff1ffffff1ffffff0ffffff07ffffe03ffffc003fff80000000"
        );
        Glyph(
            AmberFace.Equipment,
            'C',
            620,
            "ffffffcffffffcffffffeffffffffffffffffffffffffffff000007f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000007fffffffffffffffffffffffffffffffffffeffffffcffffff8"
        );
        Glyph(
            AmberFace.Equipment,
            'D',
            620,
            "03fffff07fffff0ffffff1ffffff7ffffffffffffffffffffffc003fff8003fff0003ffe0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffe0003fff0003fff8003fffc003ffffffff7ffffff7ffffff1ffffff0ffffff07fffff03fffff"
        );
        Glyph(
            AmberFace.Equipment,
            'E',
            620,
            "fffffffffffffffffffffffffffffffffffffffffffffffff000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f03fffff03fffff03fffff03fffff03fffff000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003ffffffffffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(
            AmberFace.Equipment,
            'F',
            620,
            "fffffffffffffffffffffffffffffffffffffffffffffffff000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f03fffff03fffff03fffff03fffff03fffff000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000001f"
        );
        Glyph(
            AmberFace.Equipment,
            'G',
            474,
            "1fffff83fffffc7fffffefffffffffffffffffffffffe07ffffc03ffff801ffff001ffff001fffe001ff7c001ff00001ff00001ff00001ff00001ff00001ff00001ff00001ff00001ff7fe01ff7ff81fffffc1fffffe1fffffc1fffffc1fffff01ffffc01ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffffc01ffffe03fffffffffffffffffffffff7fffffe3fffffe0fffffc03fffe00000000"
        );
        Glyph(
            AmberFace.Equipment,
            'H',
            620,
            "f80001ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003fffffffffffffffffffffffffffffffffffffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ff80001f"
        );
        Glyph(
            AmberFace.Equipment,
            'I',
            450,
            "fffffffffffffffffffffffffffffffffffffffffffffffff001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00fffffffffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(
            AmberFace.Equipment,
            'J',
            620,
            "ffffff0ffffff0ffffff0ffffff0ffffff0ffffff0ffffff0fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc0003efe0007fff000ffff001ffffc03ffffffffe7fffffe3fffffc1fffff00ffffe007fffc003fff80"
        );
        Glyph(
            AmberFace.Equipment,
            'K',
            647,
            "7f0003e7f8007f7fc00ff3fe00ff3fe00ff1ff00ff0ff80ff0ff80ff07fc0ff07fe0ff03fe0ff01ff0ff01ff8ff00ff8ff00ffcff007ffff003ffff003ffff001ffff001ffff001ffff001ffff001ffff003ffff003ffff007ffff007ffff00fffff00fffff01ffcff01ff8ff03ff0ff03ff0ff07fe0ff07fc0ff0ffc0ff0ff80ff1ff80ff1ff00ff3ff00ff3fe00ff7fc00ff7fc00ff7f800ff7f000ff7e0007f200003e0000000"
        );
        Glyph(
            AmberFace.Equipment,
            'L',
            620,
            "000001f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003ffffffffffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(
            AmberFace.Equipment,
            'M',
            790,
            "fc0003ffc0007ffe0007ffe0007fff000ffff000ffff801ffff801ffffc01ffffc03ffffe03ffffe07fffff0ffffff9ffffffdffffffdfffffffffffcfff3ffcfff3ffe7fe7ffc7fe3ffc3fc3ffc3fc3ffc1fc3ffc1f83ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003f"
        );
        Glyph(
            AmberFace.Equipment,
            'N',
            688,
            "3e0007e7f000ffff000ffff001ffff001ffff003ffff003ffff007ffff007ffff007ffff00fffff00fffff01fffff01fffff03fffff03fffff03fffff07fffff07fffff0ffffff8ffffff9ffffff9ffffffbffffffffeffffffcffffffc7fffff87fffff87fffff07fffff07ffffe07ffffe07ffffe07ffffc07ffffc07ffff807ffff807ffff007ffff007ffff007fffe007fffe007fffc007f7fc007f7f8007f7f0003e0000000"
        );
        Glyph(
            AmberFace.Equipment,
            'O',
            714,
            "07fff800ffffe01fffff03fffff83fffffc7fffffc7fffffcffffffeffe03feffc01feff801ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000feff801fe7fc03fe7ff1ffe7fffffe3fffffc1fffffc0fffff807ffff003fffe000fffc0"
        );
        Glyph(
            AmberFace.Equipment,
            'P',
            600,
            "0000000003fffc07ffffe1fffffe3ffffff3ffffff7ffffffffffffffffffffffe03ffff801ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff800ffff800ffffc00fffff01ff7ffe3ff7ffffff3ffffff3ffffff1ffffff07fffff03fffff00003ff00001ff00000ff000007f000007f000007f000007f000007f000007f000007f000007f000007f000007f000007f000007f000003e000003e000001c0000000"
        );
        Glyph(
            AmberFace.Equipment,
            'Q',
            620,
            "1fffffc3fffffc3fffffe7ffffff7ffffff7ffffff7ffffff7f0007f7e0003f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0f81f7c1f81f7c1f81f7c3f81f7c7f81f7cff81f7cff01f7dfe01f7ffe01f7ffc01f7ff801f7ff801f7ff001f7ff001f7fe003f7fc007f7ffffff7ffffff7ffffff7ffffff7fffffe7fffffc7fffff8"
        );
        Glyph(
            AmberFace.Equipment,
            'R',
            620,
            "1ffffff3ffffff7fffffffffffffffffffffffffffffffffffe0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003fff0003fff8003fffffffffffffff7ffffff3ffffff1ffffff00ff03f007e03f00fe03f01fe03f01fc03f03fc03f03f803f07f003f07f003f0ff003f0fe003f0fe003f1fc003f1fc003f3fc003f3f8003f7f0003f7e0003ffe0003ffc0003ffc0003ffc0003ff80001f"
        );
        Glyph(
            AmberFace.Equipment,
            'S',
            620,
            "0fffffc0fffffc0fffffe0ffffff0ffffff0ffffff0ffffff000007f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000007f00001ff0000fff00fffff07ffffe0fffffc0fffffc1ffff801ffff001ff00001f800001f000001f000001e000003e000003e000003e000003e000003e000003e000007c00000fe00000ff00000ffffffffffffffffffffffffffff7ffffff3ffffff1ffffff"
        );
        Glyph(
            AmberFace.Equipment,
            'T',
            643,
            "1fffffc7ffffffffffffffffffffffffffffffffff3fffffc007ff00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003f800001f800000f0000000000"
        );
        Glyph(
            AmberFace.Equipment,
            'U',
            643,
            "00000003c0003e7e0007ffe0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff000ff7f800ff7fc01fe7ff0ffe7fffffe3fffffe3fffffc0fffff007fffe003fff800000000"
        );
        Glyph(
            AmberFace.Equipment,
            'V',
            620,
            "fc0001ffc0003ffc0003ffc0003ffc0003f7c0003e3c0003c3c0003c3e0007c3e0007c3e0007c3e0007c1e000f81f000f81f000f81f000f81f000f81f000f80f000f00f801f00f801f00f801f00f801f00f801f007801e003c03e003e03e003e03e003e03e003e03c001e03c001e078001f0f8001f0f8001f0f8001f0f8001f0f8001f0f0001f9f0001f9f0001f9f0001fff0000fff0000fff0000fff0000fff0000fff00007fe00"
        );
        Glyph(
            AmberFace.Equipment,
            'W',
            790,
            "fc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc1f83ffc1fc3ffc3fc3ffc3fc3ffc7fe3ffe7fe7ffcfff3ffdfffbfffffffffffdffffffdffffff9ffffff0fffffe07ffffe03ffffe03ffffc01ffff801ffff000ffff000fffe0007ffe0007ffe0007ffc0007ffc0003f"
        );
        Glyph(
            AmberFace.Equipment,
            'X',
            620,
            "f80001ffc0003ffc0003ffc0003ffe0007f7f000fe7f000fe7f801fe3fc01fc1fc01fc1fe03fc0fe07f80ff0ff007f0fe007f8fe003fdfc001fdfc001fff8001fff8000fff00007ff00003fe00003fe00003fe00003fe00003fe00003fe00007ff0000fff0001fff8001fff8001fdfc003fdfc007f8fe007f0fe007f0ff00fe07f81fe03fc1fc01fc1fc01fc7f801fe7f000fe7f000fefe0007ffc0003ffc0003ffc0003ff80001f"
        );
        Glyph(
            AmberFace.Equipment,
            'Y',
            620,
            "f80001ffc0003ffc0003ffc0003ffe0007f7e000fe3f000fe3f801fe1fc01fc1fc01fc1fe03f80fe07f00fe07f007f0ff003f0fe003f0fc001f9fc001f9f8001fff0000fff0000fff0000fff00007fe00003fe00003fc00001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800"
        );
        Glyph(
            AmberFace.Equipment,
            'Z',
            620,
            "fffffffffffffffffffffffffffffffffffffffffffffffff7f000003f800001f800001fc00000fe00000ff000007f000007f000003f800001f800001fc00001fe00000fe00000ff000007f000007f800003f800001fc00001fe00000fe00000ff000007f000007f800003f800001fc00001fc00000fe00000fe00000ff000007f800003fc00001fc00001fc00000fefffffffffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(
            AmberFace.Equipment,
            '.',
            150,
            "000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000fffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(
            AmberFace.Equipment,
            '-',
            620,
            "00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000fffffffffffffffffffffffffffffffffff00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000"
        );
        Glyph(
            AmberFace.Equipment,
            '+',
            620,
            "00000000000000000000000000000000000000000000000000000000001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800fffffffffffffffffffffffffffffffffff001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f80000000000000000000000000000000000000"
        );
        Glyph(
            AmberFace.Equipment,
            '/',
            620,
            "7f000007f000003f000003f800001f800001fc00001fc00000fe00000fe000007e000007f000007f000003f800003f800001fc00001fc00000fc00000fe00000fe000007f000007f000003f000003f800001f800001fc00001fc00000fe00000fe000007e000007f000003f000003f800003f800001fc00001fc00000fc00000fe00000fe000007f000007f000003f000003f800001f800001fc00001fc00000fe00000fe000007e"
        );
        Glyph(
            AmberFace.Equipment,
            '°',
            380,
            "03fffc00ffffe01ffffe01fffff03fffff87fffffeffffffffff8ffffff03ffffe01ffffe01ffffe01ffffe01ffffe01ffffe03fffff07fffff87fffff8ffe3fffffc1fffff01ffffe00ffffe003fff800000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000"
        );
        Glyph(
            AmberFace.Equipment,
            '×',
            620,
            "000000000000000000000000000000000000000000000000000000000000000000000000000000000000fe0007fff000ffff801ffffc03ffffe07ff7ff0ffe3ff9ffc1fffff80fffff00fffff007fffe003fffc001fff8000fff0000fff0003fffc007fffe00fffff01fffff83ff9ffc7ff0ffe7fe07feffc03ffffc03ffff801ffff000fffe0007ffc0003f00000000000000000000000000000000000000000000000000000000"
        );
        Glyph(
            AmberFace.Equipment,
            ':',
            150,
            "000000000000000000000000000000000000000000000000000000000000000000000000000000000000fffffffffffffffffffffffffffffffffffffffffffffffff1fffff800000000000000000000000000000000000000000000000000000000000000000000000000000fffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff00000000000000000000000000000000000000000000000000000000"
        );
        Glyph(AmberFace.Equipment, ' ', 250);
        Glyph(
            AmberFace.Status,
            '0',
            419,
            "000000000000001ffffe03fffff8ffffffcffffffffffffffffc03ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff801ffffffffffffffffffffffe3fffffc0ffffe00000000"
        );
        Glyph(
            AmberFace.Status,
            '1',
            233,
            "000000007ff0001fffe001ffff001ffff001ffffc01ffffc01ffffe01fffff01fffff81fffff81fffff81ffffc01fffe001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff8001fff80003f80000000000"
        );
        Glyph(
            AmberFace.Status,
            '2',
            430,
            "000000007fffe00fffff81fffffc3fffffe7fffffe7fc01fe7f0007c7f000187e000007e000007e000007e000007f000007f000007f000007f800007f800003fc00003fe00001ff00001ff80000ffc00003fe00001ff00000ff800007fc00003fe00001ff80000ff800007fe00003ff00001ff800007fc00007fc00003fe00001fe00001fe00001fe00003fe1fffffe3fffffe3fffffe7fffffe3fffffe3fffff800000000000000"
        );
        Glyph(
            AmberFace.Status,
            '3',
            433,
            "00000000ffffe01fffff83fffffc3fffffc7fffffc7fc01fc7f800fc7f8007c7f8007c7f8007c7f8007c7f8007c7f8007c7f800007f800007f800003f800003fc00003ff00001ffc00007ff00003ffc0003ffc0003ff8000ffe0001ff80001fe00003fc00003f800003f800007f800007f800007f800007f8003c7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7fc00ff7ffffff3ffffff3fffffe0fffffc03ffff00000000"
        );
        Glyph(
            AmberFace.Status,
            '4',
            452,
            "0000000007800000fe00000fe00000ff000007f000007f800003f800003f800001fc00001fc00001fe00000fe00000ff00000ff000007f000087f8003f7f8007f7fc007f3fc007f1fe007f0fe007f0ff007f0ff007f07f007f07f807f03f807f03fc07f01fc07f01fe07f01fe1ffc3fe7fffffe7ffffff7ffffff3ffffff3fffffc0ff800007f000007f000007f000007f000007f000007f000007f000007f000003f000001c0000"
        );
        Glyph(
            AmberFace.Status,
            '5',
            430,
            "00000003fffffc7fffffc7fffffc7fffffc7fffffc7fffffc00001fc000007c000007c000007c000007c000007c000007c000007c000007c000007c000007c00000fc00001fc03ffffc0fffffc1fffffc3fffffc7fffffcffffffcffc00f8ff80020ff00000fe00000fe00000fe00000fe00000fe00000fe00000fe00000fe00000fe00000ff00000ff00000ff8000eff8003effffffe7fffffe3fffffe1fffffe0fffffc03ffff8"
        );
        Glyph(
            AmberFace.Status,
            '6',
            430,
            "00000000ffffc00ffffe00fffff00fffff80fffffc00007ff00001ff00001ff00000ff000007f000007f000007f000007f000007f000007f000007f000007f000007f000007f00000ff03fffff0ffffff0ffffff0ffffff1ff80ff3ff007f7fc007f7f8007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f800ff7fc01ff7fc01ff3ff07ff1fffffc0fffff807ffff003fffe003fffe0"
        );
        Glyph(
            AmberFace.Status,
            '7',
            430,
            "fffffffffffffffffffffffffffffffffffffffffffc00000fe000007e000007e000003f000003f000003f800001f800001f800001fc00000fc00000fc000007e000007e000007f000003f000003f000003f800001f800001f800001fc00000fc00000fe000007e000007e000007f000003f000003f000003f800001f800001fc00000fc00000fc00000fe000007e000007e000007f000003f000003f800001f800001f800001fc0"
        );
        Glyph(
            AmberFace.Status,
            '8',
            430,
            "000000001fff0007fffc00ffffe01fffff01fffff03fffff83fffff83f807f83e003f83e001f83e001f83e001f83e001f83e001f83e001f83f003f83f003f83fc0ff01fffff01ffffe00ffffe00ffffc00ffffc01ffffe03fffff03fffff87f80ffcff00ffcfe003fcfc003fcfc001fcfc001fcfc001fcfc001fefc001fefc001fefc001fefe003fcfe007fcffc0ffc7fffffc3fffff83fffff01ffffe00ffffc003fff000000000"
        );
        Glyph(
            AmberFace.Status,
            '9',
            430,
            "000000003fffc003fffe007ffff00fffff81fffffc3ff1fff7fc01ff7fc01ff7f800ff7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f001ff7f003ff7f807fc7fffff87fffff07fffff07ffffe07fc00007f000007f000007f000007f000007f000007f000007f000007f000007f000007f000007f000007f000007f000007f800007fc00007fc00003ff00001fffff00fffff007ffff003ffff003ffff0"
        );
        Glyph(
            AmberFace.Status,
            'A',
            460,
            "001f800003fc00003fc00003fc00003fc00007fe00007fe00007fe00007fe0000fff0000fff0000fff0000fff0001fff8001fff8001fff8001f9f8003f9f8003f9fc003f9fc003f0fc003f0fc007f0fe007f0fe007e0fe007e07e00fe07e00fe0ff00fffff00fffff00fffff01fffff01fffff81fffff83fffff83fffff83fe07fc3f801fc3f800fc7f000fc7f000fe7f000fe7f000fe7f0007e7e0007e7e0003c7c000000000000"
        );
        Glyph(
            AmberFace.Status,
            'B',
            430,
            "07fffff07fffff0ffffff1ffffff3ffffff7fffffffffffffffc00ffffc00ffff800ffff000ffff000ffff000ffff000ffff000ffff000ffff800ffffc00ffffe00fffff81ff3ffffff1ffffff1ffffff1ffffff3ffffff7ffc1ffffe00ffffc00ffff800ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff800ffffc00ffffc00fffffffff7ffffff3ffffff1ffffff0ffffff07fffff07fffff"
        );
        Glyph(
            AmberFace.Status,
            'C',
            430,
            "7fffff87fffffc7fffffe7ffffff7ffffff7ffffff3ffffff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff3ffffff7ffffff7ffffff7ffffff7fffffe7fffffc7fffff0"
        );
        Glyph(
            AmberFace.Status,
            'D',
            430,
            "07fffff07fffff0ffffff1ffffff3ffffff7fffffffffffffffc00ffffc00ffff800ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff800ffffc00ffffc00fffffffff7ffffff3ffffff1ffffff0ffffff07fffff07fffff"
        );
        Glyph(
            AmberFace.Status,
            'E',
            430,
            "7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff3ffffff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff03fffff07fffff07fffff07fffff07fffff00001ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff3ffffff7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff"
        );
        Glyph(
            AmberFace.Status,
            'F',
            430,
            "7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff3ffffff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff03fffff07fffff07fffff07fffff07fffff00001ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff"
        );
        Glyph(
            AmberFace.Status,
            'G',
            430,
            "1fffff83fffffcffffffefffffffffffffffffffffffe07ffffc03ffff801ffff000ffff000ffff000ff7e000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff3fe00fffff80fffffc0fffffc0fffffc0fffffc0fffff00ffffc00ffff800ffff000ffff000ffff000ffff000ffff000ffff000ffff001ffff801ffffc03ffffe07fffffffffffffffffffffff7fffffe3fffffe0fffff801fffe00000000"
        );
        Glyph(
            AmberFace.Status,
            'H',
            430,
            "ff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff801fffffffffffffffffffffffffffffffffffffffc01ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ff"
        );
        Glyph(
            AmberFace.Status,
            'I',
            340,
            "ffffffffffffffffffffffffffffffffffffffffffffffffe003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc00003fc007fffffeffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(
            AmberFace.Status,
            'J',
            430,
            "ffffff0ffffff0ffffff0ffffff0ffffff0ffffff0ffffff0ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff000ffff001ffff803ffffc03ffffc07ffffffffe7fffffc3fffffc1fffff80ffffe007fffe007fffc0"
        );
        Glyph(
            AmberFace.Status,
            'K',
            430,
            "3f0007e7fc00ff7fe00ff3fe00ff1ff00ff1ff00ff0ff80ff0ffc0ff07fe0ff03fe0ff03ff0ff01ff8ff00ff8ff00ffcff007feff007ffff003ffff001ffff001ffff001ffff000ffff000ffff001ffff001ffff003ffff007ffff007ffff00fffff00fffff00ffcff01ff8ff01ff0ff03ff0ff07fe0ff07fe0ff0ffc0ff0ff80ff1ff80ff1ff00ff3ff00ff3fe00ff7fc00ff7fc00ff7f800ff7f000ff3e0007e000003c0000000"
        );
        Glyph(
            AmberFace.Status,
            'L',
            430,
            "00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff3ffffff7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff"
        );
        Glyph(
            AmberFace.Status,
            'M',
            590,
            "ff801ffff801ffff801ffff801ffff801ffffc03ffffc07ffffc07ffffe0ffffff1ffffff1ffffff1ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffbf9ffffbf9ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ff"
        );
        Glyph(
            AmberFace.Status,
            'N',
            430,
            "1e0007e3f000ff7f000ff7f001ff7f003ff7f003ff7f003ff7f007ff7f007ff7f00fff7f00fff7f01fff7f01fff7f03fff7f03fff7f07fff7f07fff7f0ffff7f0ffff7f1ffff7f1ffff7f3ffff7f3ffff7fbffff7fffeff7fffc7f7fffc7f7fffc7f7fff87f7fff87f7fff07f7fff07f7ffe07f7ffe07f7ffc07f7ffc07f7ffc07f7ff807f7ff807f7ff007f7ff007f7fe007f7fe007f7fc007f7fc007f7fc007f3f0003e0000000"
        );
        Glyph(
            AmberFace.Status,
            'O',
            430,
            "03fff8007fffe00fffff00fffff81fffffc1fffffc3fffffc3ff07fe3fc01fe7fc01ff7f800ff7f800ff7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f8007f7f800ff7fc01ff3fc01ff3ff07ff3ffffff1fffffe0fffffc0fffff803ffff001fffe0007ff000000000"
        );
        Glyph(
            AmberFace.Status,
            'P',
            430,
            "0000000000000003ffffe0fffffe1ffffff3ffffff7ffffffffffffffffffffffc07ffff001ffff000ffff000fffe000fffe000fffe000fffe000fffe000ffff000ffff000ffff800ffffc01fffffc3ff7ffffff3ffffff1ffffff0ffffff07fffff01fffff00003ff00001ff00000ff000007f000007f000007f000007f000007f000007f000007f000007f000007f000007f000007f000007f000003f000003e000001c0000000"
        );
        Glyph(
            AmberFace.Status,
            'Q',
            430,
            "0fffff01fffffc7fffffeffffffffffffffffffffffffffffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff0f0ffff3fcffffbfcffffffcffffffcffffffcffffff8ffffff0ffffff0fffffe0fffffc0fffffc0fffff80fffff00fffff00ffffe01ffffffffffffffffffffffffffffffffffffeffffff8ffffff0"
        );
        Glyph(
            AmberFace.Status,
            'R',
            430,
            "0ffffff1ffffff7ffffffffffffffffffffffffffffffffffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff801fffffffffffffffffffffff3ffffff1ffffff01fffff00ff8ff01ff0ff01fe0ff01fe0ff03fc0ff0ff80ff0ff80ff0ff80ff0ff00ff1fe00ff1fe00ff1fe00ff3fe00ff3fc00ff7fc00ff7fc00ff7f800ffff000ffff000ffff000ffff000ffff000ff"
        );
        Glyph(
            AmberFace.Status,
            'S',
            430,
            "07ffff80fffffc0fffffe0ffffff0ffffff0ffffff07fffff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00001ff0000fff003ffff07ffffe0fffffc0fffff00ffff001ffc0001ff00001fe00001fe00001fe00001fe00001fe00001fc00001f800001f800001f800001f800003f800007f800007f800007fffffe7ffffff7ffffff7ffffff3ffffff1ffffff0ffffff"
        );
        Glyph(
            AmberFace.Status,
            'T',
            430,
            "3fffffcfffffffffffffffffffffffffffffffffff3fffffc00ffe00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007fc00007f800003f000003e000000c0000000000"
        );
        Glyph(
            AmberFace.Status,
            'U',
            430,
            "00000000c000183f0007e7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f0007f7f8007f7f800ff7fc01ff3fe03fe3fffffe1fffffe1fffffc0fffff80fffff003fffc001fff80"
        );
        Glyph(
            AmberFace.Status,
            'V',
            430,
            "7f801fe7f801fe7f801fe7f801fe7f801fe3f801fc3f801fc1f801f81f801f81f801f81f803f81fc03f81fc03f81fc03f81fc03f81fc03f80fc03f00fc03f00fc03f00fc03f00fc03f00ff0ff00ff9ff00ff9ff00ff9ff007f9fe003f9fc003f9fc003f9fc003f9fc003fffc003fffc003fffc003fffc003fffc001fff8001fff8000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff00"
        );
        Glyph(
            AmberFace.Status,
            'W',
            590,
            "ff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffffbf9ffffbf9ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff1ffffff1ffffff1fffffe0fffffc07ffffc07ffffc03ffff801ffff801ffff801ffff801ffff801ff"
        );
        Glyph(
            AmberFace.Status,
            'X',
            430,
            "ff000ffff000ffff000ffff000ffff801ff7fc03fc7fc07f87fc07f83fc07f81fe0ff01fe1ff01fe1ff01ff1ff00ffffe00ffffc007fffc001fff8001fff8001fff8001fff8000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0001fff8001fff8001fff8003fff800ffffc00ffffc01ffbfe01fe1ff01fe1ff01fe1ff03fc0ff87fc07f87fc07f87fc07f87f803fcff001ffff000ffff000ffff000ffff000ff"
        );
        Glyph(
            AmberFace.Status,
            'Y',
            430,
            "ff000ffff000ffff000ffff000ffff001ff7f803fc7fc07f87fc07f83fc07f83fe0ff01fe1ff01fe1ff01fe1ff00ffffe00ffffc00ffffc00ffffc003fff8001fff8001fff8001fff8000fff0000fff0000fff0000ffe00007fc00003f800003f800003f800003f800003f800003f800003f800003f800003f800003f800003f800003f800003f800003f800003f800003f800003f800003f800003f800003f800003f800003f800"
        );
        Glyph(
            AmberFace.Status,
            'Z',
            430,
            "ffffffffffffffffffffffffffffffffffffffffff7fffffe1fe00001fe00000ff00000ff00000ff00000ff000007f800007f800003fc00000ff00000ff00000ff00000ff000007f800007f800007f800007fc00003fe00001fe00001fe00001fe000007f800007f800007f800003f800001fc00001fe00001fe00000ff00000ff00000ff00000ff000007f800007f87fffffeffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(AmberFace.Status, '.', 150);
        Glyph(AmberFace.Status, '-', 430);
        Glyph(
            AmberFace.Status,
            '+',
            430,
            "00000000000000000000000000000000000000000000000000000000001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800003fc00fffffffffffffffffffffffffffffffffff003fe00001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f80000000000000000000000000000000000000"
        );
        Glyph(
            AmberFace.Status,
            '/',
            430,
            "7f000003f000003f800001f800001fc00000fc00000fc00000fe000007e000007f000007f000003f800003f800001f800001fc00000fc00000fc00000fe000007e000007f000003f000003f800003f800001f800001fc00000fc00000fe000007e000007e000007f000003f000003f800003f800001fc00001fc00000fc00000fe000007e000007f000007f000003f000003f800001f800001fc00001fc00000fc00000fe000007e"
        );
        Glyph(
            AmberFace.Status,
            '°',
            380,
            "03fff800ffffc01ffffe01ffffe03fffff87fffffcffffffffff8ffffff03ffffe01ffffe01ffffe01ffffe01ffffe01ffffe03fffff07fffff87fffffcffe3fffff81fffff01ffffe00ffffc003fff800000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000"
        );
        Glyph(
            AmberFace.Status,
            '×',
            430,
            "000000000000000000000000000000000000000000000000000000000000000000000000000000000000ff801ffffc03ffffe07ffffe07fffff8fff3fffffc1fffff80fffff00fffff003fffe001fffc000fff8000fff8000fff8000fff8001fffc003fffe00fffff00fffff01fffff83fffffc7ff9ffefff07ffffe07ffffe07ffffc01ffff801ffff800ff00000000000000000000000000000000000000000000000000000000"
        );
        Glyph(
            AmberFace.Status,
            ':',
            150,
            "000000000000000000000000000000000000000000000000000000000000000000000000000000000000ffffffffffffffffffffffffffffffffffffffffffffffffffffffff00000000000000000000000000000000000000000000000000000000000000000000000000000fffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff00000000000000000000000000000000000000000000000000000000"
        );
        Glyph(AmberFace.Status, ' ', 250);
        Glyph(
            AmberFace.Bearing,
            '0',
            620,
            "000000007fff801ffffe03fffff03fffff87fffffc7fe0ffcff801feff000feff000fefe0007ffe0007ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffe0007ffe0007f7f000fe7f801fe7fe07fe3fffffc3fffffc1fffff80fffff003fffe000fff800000000"
        );
        Glyph(
            AmberFace.Bearing,
            '1',
            390,
            "00000001ff0000ffff000ffffe00fffff80fffffe0ffffffcffffffefffffffffffffffffffffffff9fffff807efff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff0000fff00003fe00000f8000000000000000000"
        );
        Glyph(
            AmberFace.Bearing,
            '2',
            620,
            "00000000fffff01fffffc3fffffe7ffffff7fe0fff7f800ff7f0003e7f000087e000007e000007e000007e000007e000007f000007f000007f800007f800007fc00003fe00003ff00001ff80000ffc00003fe00001ff00000ffc00007fe00003ff00001ff80000ffc00007fe00001ff00000ff800007fc00003fe00001ff00001ff00000ff00000ff00001ff00007ff7ffffff7ffffff7ffffff7ffffff7fffffc00000000000000"
        );
        Glyph(
            AmberFace.Bearing,
            '3',
            583,
            "000000007fffe00fffffc1fffffe3ffffff7fffffeffffffeffe003eff8000cff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff80000ffc00007fffe003ffff001ffff001ffff001ffff003ffff007fffe00ffc0000ff00000fe00000fe00000fe00000fc00000fc00000fc00000fe00000fe00000fe0000efe0001eff0007eff800feffffffe7fffffe3fffffe1fffffe07ffffc01fffe000000000000000"
        );
        Glyph(
            AmberFace.Bearing,
            '4',
            690,
            "0000000000000007f800007fc00007fc00007fe00007fe00007ff00007ff00007ff80007ffc0007ffc0007ffe0007e7e0007e7f0007e3f0007e1f8007e1f8007e0fc007e0fc007e07e007e03e007e03f007e01f007e01f807e00f807e007c07e007e07e003e07e007f0ff007ffffffffffffffffffffffffffffffffffff7fffffe0ff000007e000007e000007e000007e000007e000007e000007e000007e000007e000007e0000"
        );
        Glyph(
            AmberFace.Bearing,
            '5',
            625,
            "1fffffc1fffffc3fffffc3fffffc1fffffc1fffffc00003fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00003fc01ffffc07ffffc1fffffc1fffffc3fffff87fffff07fc0fc07f801807f800007f00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff80000ff8001c7fc007e7fffffe7fffffe3fffffe1fffffe07ffffc03ffff8007fff000000000000000"
        );
        Glyph(
            AmberFace.Bearing,
            '6',
            620,
            "00000000ffffc00ffffe00fffff00fffff00fffffc00003ff00001ff00000ff000007f000003f000001f000001f000001f000001f000001f000001f000001f000001f000001f000001f07fffff0ffffff1ffffff3ffffff7fe003fffc001fff8001fff0001ffc0001ff80001ff80001ff80001ff80001ff80001ff80001ff80001ff80001ffc0003ffe0007fff000ffff801ffffc03ff7fffffe1fffff80fffff007fffe003fffc0"
        );
        Glyph(
            AmberFace.Bearing,
            '7',
            620,
            "00000000000000ffffffffffffffffffffffffffffffffffffe00000fe000007e000007f000007f000003f000003f800001f800001fc00001fc00000fc00000fe000007e000007e000007f000003f000003f800003f800001f800001fc00000fc00000fc00000fe000007e000007e000003f000003f000003f000001f800001f800001fc00000fc00000fc000007e000007e000007e000003f000003f000003f800001f800001f80"
        );
        Glyph(
            AmberFace.Bearing,
            '8',
            667,
            "000000001fff8003ffff00fffff80fffff81fffffc3fffffe3fe03fe7f801fe7f800fe7f800fe7f800fe7f000fe7f000fe7f000fe7f800fe7f801fe7f801fc3fe07fc1fffff80fffff007ffff007ffff007ffff01fffff83fffffc3ff0ffc7fc03feff801feff000fffe000fffe0007ffe0007ffe0007ffe0007ffe0007ffe0007ffe0007fff000ffff801fe7fc03fe7fffffe3fffffc1fffff80fffff807fffe003fffc00000000"
        );
        Glyph(
            AmberFace.Bearing,
            '9',
            620,
            "000000003fffc007fffe00fffff01fffff87fffffeffc03ffff801ffff000fffe0007ffc0003ff80001ff80001ff80001ff80001ff80003ff80007ff8000fff8001fff8003fff8007feffffffcffffff8ffffff0fffffe0fc00000f800000f800000f800000f800000f800000f800000f800000f800000f800000f800000f800000f800000fc00000fe00000ff00000ff80000ffc00007fffff01fffff00fffff007ffff003ffff0"
        );
        Glyph(
            AmberFace.Bearing,
            'A',
            720,
            "001f800003fc00003fc00007fc00007fc00007fe00007fe0000ffe0000ffe0000fff0000fff0001fff0001fff0001fff8001fff8003fff8003fbf8003f9f8003f9fc003f1fc007f1fc007f1fc007f0fc007e0fe00fe0fe00fe0fe00fe07e00fe0ff01fffff01fffff01fffff01fffff83fffff83fffff83fffff83fffffc3fc03fc7f801fc7f000fc7f000fc7f000feff000feff000fefe0007efe0007e7c0003c7c000000000000"
        );
        Glyph(
            AmberFace.Bearing,
            'B',
            620,
            "03fffff07fffff0ffffff1ffffff7ffffffffffffffffffffff8003fff0003ffe0003ffc0003ffc0003ffc0003ffc0003ffc0003ffe0003fff0003fff8003fffc003fffe003f7ffffff3ffffff3ffffff3ffffff7fffffffff003fffc003fff8003fff0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffe0003fff0003fff8003ffffffff7ffffff7ffffff1ffffff0ffffff07fffff03fffff"
        );
        Glyph(
            AmberFace.Bearing,
            'C',
            620,
            "ffffffcffffffcffffffefffffffffffffffffffff7ffffff000007f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000007f7fffffffffffffffffffffffffffffffffeffffffcffffff8"
        );
        Glyph(
            AmberFace.Bearing,
            'D',
            620,
            "03fffff07fffff0ffffff1ffffff7ffffffffffffffffffffff8003fff0003ffe0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffe0003fff0003fff8003ffffffff7ffffff7ffffff1ffffff0ffffff07fffff03fffff"
        );
        Glyph(
            AmberFace.Bearing,
            'E',
            620,
            "fffffffffffffffffffffffffffffffffffffffffffffffff000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f03fffff03fffff03fffff03fffff03fffff000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f7ffffffffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(AmberFace.Bearing, 'F', 620);
        Glyph(
            AmberFace.Bearing,
            'G',
            620,
            "1fffff83fffffc7fffffefffffffffffffffffffffffe07ffffc03ffff801ffff001ffff001ffff001ff7c001ff18001ff00001ff00001ff00001ff00001ff00001ff00001ff00001ff7fe01ff7ff81fffffc1fffffe1fffffe1fffffc1fffff81ffffc01ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffffc03ffffe03ffffffffffffffffffffffe7fffffe3fffffe1fffff803fffe00000000"
        );
        Glyph(
            AmberFace.Bearing,
            'H',
            620,
            "f80001ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003fffffffffffffffffffffffffffffffffffffe0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ff80001f"
        );
        Glyph(
            AmberFace.Bearing,
            'I',
            450,
            "fffffffffffffffffffffffffffffffffffffffffffffffff001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc007fffffeffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(
            AmberFace.Bearing,
            'J',
            620,
            "ffffff0ffffff0ffffff0ffffff0ffffff0ffffff0fffffe0fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc0003efc0007ffe000ffff001ffff803ffffffffeffffffe7fffffc1fffff00ffffe007fffc003fff80"
        );
        Glyph(
            AmberFace.Bearing,
            'K',
            620,
            "7e0007eff800ff7fc00ff7fe00ff3fe00ff3ff00ff1ff80ff0ffc0ff0ffc0ff07fe0ff03ff0ff03ff0ff01ff8ff00ffcff00ffcff007ffff003ffff003ffff001ffff001ffff001ffff001ffff001ffff003ffff003ffff007ffff007ffff00fffff00fffff01ffcff03ff8ff03ff0ff07fe0ff07fe0ff0ffc0ff0ffc0ff1ff80ff1ff00ff3ff00ff3fe00ff7fe00ff7fc00ffff800ffff800ffff000ff7e0007e000003c0000000"
        );
        Glyph(
            AmberFace.Bearing,
            'L',
            620,
            "000001f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f7ffffffffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(
            AmberFace.Bearing,
            'M',
            790,
            "fc0003ffc0003ffc0003ffe0007ffe0007fff000ffff000ffff801ffffc03ffffc07ffffe07ffffe07fffff0ffffff9ffffff9fffffffffffdfffbffdfffbffcfff3ffc7fe3ffc7fe3ffc3fc3ffc3fc3ffc1f83ffc1f83ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003f"
        );
        Glyph(
            AmberFace.Bearing,
            'N',
            688,
            "3e0007e7f000ffff000ffff001ffff001ffff003ffff003ffff007ffff007ffff007ffff00fffff00fffff01fffff01fffff03fffff03fffff03fffff07fffff07fffff0ffffff8ffffff9ffffff9ffffffbffffffffcffffffcffffffcffffff8ffffff8ffffff0ffffff0fffffe0fffffe0fffffc0fffffc0fffffc0fffff80fffff80fffff00fffff00ffffe00ffffe00ffffe00ffffc00ff7fc007f7f8007f7f0003e0000000"
        );
        Glyph(
            AmberFace.Bearing,
            'O',
            620,
            "03fff800ffffe01fffff03fffff83fffffc7fffffc7fffffe7fe07fe7fc01feff801feff800ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ff7f000ff7f000ff7f801ff7fc01ff3ff07fe3fffffe3fffffc1fffffc0fffff807ffff003fffe000fff800000000"
        );
        Glyph(
            AmberFace.Bearing,
            'P',
            620,
            "0000000000000003ffffe0fffffe1ffffff3ffffff7ffffffffffffffffffffffe07ffff801ffff000ffff000ffff000fffe000ffff000ffff000ffff000ffff800ffff800ffffc00fffff01ff7ffe7ff7ffffff3ffffff3ffffff1ffffff0ffffff03fffff00003ff00001ff00000ff00000ff00000ff000007f000007f000007f000007f000007f000007f000007f000007f000007f000007f000007e000003e000001c0000000"
        );
        Glyph(
            AmberFace.Bearing,
            'Q',
            620,
            "1fffffc3fffffc3fffffe7ffffff7ffffff7ffffff7ffffff7e0007f7c0003f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0f81f7c1f81f7c1f81f7c3f81f7c7f81f7cff81f7cff01f7dfe01f7ffe01f7ffc01f7ffc01f7ff801f7ff801f7ff001f7fe003f7fc007f7ffffff7ffffff7ffffff7ffffff7fffffe7fffffc7fffff8"
        );
        Glyph(
            AmberFace.Bearing,
            'R',
            620,
            "1ffffff3ffffff7fffffffffffffffffffffffffffffffffffe0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003fff0003fff8003fffffffffffffff7ffffff3ffffff1ffffff00ff03f00fe03f00fe03f01fe03f01fc03f03fc03f03f803f03f003f07f003f07f003f0fe003f0fe003f1fc003f1fc003f3f8003f3f8003f7f0003f7e0003ffe0003ffc0003ffc0003ffc0003ff80001f"
        );
        Glyph(
            AmberFace.Bearing,
            'S',
            620,
            "0fffffc0fffffc0fffffe0ffffff0ffffff0ffffff07fffff000007f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000007f00001ff0000fff00fffff07ffffe0fffffc0fffff81ffff801ff80001ff00001f800001f000001e000001e000003e000003e000003e000003e000003e000003e000007c00000fe00000fe00000ffffffefffffffffffffffffffff7ffffff3ffffff1ffffff"
        );
        Glyph(
            AmberFace.Bearing,
            'T',
            620,
            "1fffffc7ffffffffffffffffffffffffffffffffff3fffffc007ff00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00001fc00001f80000070000000000"
        );
        Glyph(
            AmberFace.Bearing,
            'U',
            620,
            "00000003c0003e7e0007f7f0007f7f0007f7f0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007f7f0007f7f800ff7f800ff7fc01fe3ff0ffe3fffffe3fffffe1fffffc0fffff007fffe003fff800000000"
        );
        Glyph(AmberFace.Bearing, 'V', 620);
        Glyph(
            AmberFace.Bearing,
            'W',
            790,
            "fc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc1f83ffc1f83ffc3fc3ffc3fc3ffc7fe3ffc7fe3ffcfff3ffdfffbffdfffbfffffffffff9ffffff9ffffff0fffffe07ffffe07ffffe07ffffc03ffff801ffff000ffff000fffe0007ffe0007ffc0003ffc0003ffc0003f"
        );
        Glyph(
            AmberFace.Bearing,
            'X',
            620,
            "f80003ffc0003ffc0003ffc0003ffe0007f7f000fe7f000fe3f801fc1fc01fc1fc01fc1fc03f80fe07f007f0fe007f0fe003f8fe003f9fc001fdfc001fff8001fff8000fff00007ff00003fe00003fe00003fe00003fe00003fe00003fe00007ff0000fff0001fff8001fff8001fdfc003f9fc003f8fe007f0fe007f0fe00fe07f01fc03f81fc01fc1fc01fc3f801fc7f000fe7f000fefe0007ffc0003ffc0003ffc0003ff80003f"
        );
        Glyph(
            AmberFace.Bearing,
            'Y',
            620,
            "f80001ffc0003ffc0003ffc0003ffe0007f7e000fe3f000fe3f801fe1fc01fc1fc01fc1fc03f80fe07f00fe07f007f0ff003f0fe003f0fc001f9fc001f9f8001fff0000fff0000fff0000fff00007fe00003fe00003fe00001fc00001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800"
        );
        Glyph(
            AmberFace.Bearing,
            'Z',
            620,
            "ffffffffffffffffffffffffffffffffffffffffff7fffffe3f800001f800001fc00001fc00000fe000007f000007f000003f800003f800001fc00001fc00001fe00000fe00000ff000007f000003f800003f800001fc00001fc00000fe00000ff000007f000007f800003f800001fc00001fc00000fe00000fe00000fe000007f000003f800001fc00001fc00000fe7fffffeffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(
            AmberFace.Bearing,
            '.',
            150,
            "0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000003ffffff7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff1ffffff"
        );
        Glyph(AmberFace.Bearing, '-', 620);
        Glyph(
            AmberFace.Bearing,
            '+',
            620,
            "00000000000000000000000000000000000000000000000000000000000f000001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800fffffffffffffffffffffffffffffffffff003fc00001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f80000000000000000000000000000000000000"
        );
        Glyph(AmberFace.Bearing, '/', 620);
        Glyph(
            AmberFace.Bearing,
            '°',
            380,
            "03fff800ffffc01ffffe01ffffe03fffff87fffffcffffffffff8ffffff03ffffe01ffffe01ffffe01ffffe01ffffe01ffffe03fffff07fffff87fffffcffe3fffff81fffff01ffffe00ffffc003fff800000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000"
        );
        Glyph(
            AmberFace.Bearing,
            '×',
            620,
            "000000000000000000000000000000000000000000000000000000000000000000000000000000000000fe0007fff000ffff801ffffc03ffffe07ff7ff0ffe3ff9ffc1fffff80fffff007fffe007fffe003fffc001fff8000fff0000fff0003fffc007fffe00fffff01fffff83ff9ffc7ff0ffe7fe07feffc03ffffc03ffff801ffff000fffe0007ffc0003f00000000000000000000000000000000000000000000000000000000"
        );
        Glyph(
            AmberFace.Bearing,
            ':',
            150,
            "0000000000000000000000000000000000000000000000000000000000000000000000000000000000001ffffff7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff1ffffff000000000000000000000000000000000000000000000000000000000000000000000000000003ffffff7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff1ffffff00000000000000000000000000000000000000000000000000000000"
        );
        Glyph(AmberFace.Bearing, ' ', 250);
        Glyph(
            AmberFace.Scale,
            '0',
            571,
            "00000001ffffe03fffff8ffffffeffffffefffffffffe03ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffffc03fffffffffffffffe7fffffe3fffffc0ffffe00000000"
        );
        Glyph(
            AmberFace.Scale,
            '1',
            357,
            "000000003fe0000fffe000ffff800ffffe00fffff80fffffc0fffffc0fffffe0fffffe1fffffc1fffff81fffc001fff8001fff0001fff0001fff0001fff0001fff0001fff0001fff0001fff0001fff0001fff0001fff0001fff0003fff0003fff0003fff0003fff0003fff0003fff0003fff0003fff0003fff0003fff0003fff0003fff0003fff0003fff0003fff0003fff0003fff0003fff0001ffe0000ffc00007f00000000000"
        );
        Glyph(
            AmberFace.Scale,
            '2',
            620,
            "0ffffe01fffffc3fffffe7fffffffffffffffc03ffff8007eff8001cff00000ff00000ff00000ff00000ff00000ff00000ff80000ff80000ffc0000ffc0000ffe00007ff00003ff80001ffc0000fff00007ff80003ffc0000ffe00007ff00003ff80001ffc0000ffe00007ff00001ff80000ffc00007fe00003ff00001ff00001ff00001ff00001ff00007ff7fffffffffffffffffffffffffffffffffe7fffff800000000000000"
        );
        Glyph(
            AmberFace.Scale,
            '3',
            615,
            "000000003fffe00fffff81fffffe3fffffe7ffffff7fffffeffffffeffc003eff8000cff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff80000ffc00007fffe003ffff001ffff001ffff001ffff003ffff007fffe00fff0000ff80000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff0000cff0001eff0003eff800ffffffffffffffff7ffffff3fffffe1fffffe07ffffc01fffe00000000"
        );
        Glyph(
            AmberFace.Scale,
            '4',
            643,
            "03f800003f800003fc00003fe00003fe00003ff00003ff00003ff80003ff80003ffc0003ffc0003ffe0003ffe0003e7f0003e3f0003e3f8003e1f8003e0fc003e0fc003e07e003e07e003e03f003e03f003e01f803e01f803e00fc03e00fc03e007e03e007e07f007f0ff80ffffffffffffffffffffffffffffffffffffffffffff0ff000007e000003e000003e000003e000003e000003e000003e000003e000003e000003e0000"
        );
        Glyph(
            AmberFace.Scale,
            '5',
            571,
            "3fffffe3fffffe7fffffe7fffffe7fffffe3fffffe00001fe00000fe000007e000007e000007e000007e000007e000007e000007e000007e000007e000007e00000fe00001fe03ffffe07ffffe1fffffe3fffffe7fffffe7fffffeffe00fcff80030ff80000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff80000ff8000e7fc003e7ffffff3ffffff3fffffe0fffffe07ffffc03ffff8"
        );
        Glyph(
            AmberFace.Scale,
            '6',
            620,
            "0ffff800ffffc00ffffe00fffff00fffffe0ffffff00003ff00001ff00000ff000007f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f07fffff0ffffff1ffffff3ffffff7fe003fffc003fff8003fff0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffe0007fff000ffff801ffffc03fffffffff7fffffe1fffff007fffe003fffc001fff80"
        );
        Glyph(
            AmberFace.Scale,
            '7',
            620,
            "fffffffffffffffffffffffffffffffffffffffffffe00000fe000007f000007f000003f800003f800003f800001fc00001fc00001fc00000fe00000fe00000fe000007f000007f000003f000003f800003f800001fc00001fc00001fc00000fe00000fe000007e000007f000007f000003f000003f800003f800001f800001fc00001fc00000fe00000fe00000fe000007f000007f000003f000003f800003f800001f800001fc0"
        );
        Glyph(
            AmberFace.Scale,
            '8',
            620,
            "01fff0007fffe00fffff01fffff83fffffc3fffffc7fffffe7fc03fe7f801fe7f801feff000feff000feff000feff000feff000feff001fe7f801fe7f803fe7fc07fc3fffff81fffff00fffff00fffff00fffff01fffff03fffff87fffffc7fc07feff803feff001fffe000fffe000fffc000fffc000fffc000fffc000fffc000fffe000ffff000ffff803feffffffe7fffffe7fffffc3fffff81fffff00ffffe003fff800000000"
        );
        Glyph(
            AmberFace.Scale,
            '9',
            620,
            "01fff8003fffc007fffe00fffff07fffffefffffffffc03ffff801ffff000fffe0007ffc0003ffc0003ffc0003ffc0003ffc0003ffc0007ffc000fffc000fffc001fffc003fffc007feffffffcffffff8ffffff0fffffe0fe00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fe00000ff00000ff80000ffc0000ffffff07fffff01fffff007ffff007ffff003ffff0"
        );
        Glyph(
            AmberFace.Scale,
            'A',
            720,
            "001f800003fc00003fc00007fc00007fc00007fe00007fe0000ffe0000ffe0000fff0000fff0001fff0001fff0001fff8001fff8003fff8003fbf8003f9f8003f9fc003f1fc007f1fc007f1fc007f0fc007e0fe00fe0fe00fe0fe00fe07e00fe0ff01fffff01fffff01fffff01fffff83fffff83fffff83fffff83fffffc3fc03fc7f801fc7f000fc7f000fc7f000feff000feff000fefe0007efe0007e7c0003c7c000000000000"
        );
        Glyph(
            AmberFace.Scale,
            'B',
            620,
            "03fffff07fffff0ffffff1ffffff7ffffffffffffffffffffff8003fff0003ffe0003ffc0003ffc0003ffc0003ffc0003ffc0003ffe0003fff0003fff8003fffc003fffe003f7ffffff3ffffff3ffffff3ffffff7fffffffff003fffc003fff8003fff0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffe0003fff0003fff8003ffffffff7ffffff7ffffff1ffffff0ffffff07fffff03fffff"
        );
        Glyph(
            AmberFace.Scale,
            'C',
            620,
            "ffffffcffffffcffffffefffffffffffffffffffff7ffffff000007f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000007f7fffffffffffffffffffffffffffffffffeffffffcffffff8"
        );
        Glyph(
            AmberFace.Scale,
            'D',
            620,
            "03fffff07fffff0ffffff1ffffff7ffffffffffffffffffffff8003fff0003ffe0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffe0003fff0003fff8003ffffffff7ffffff7ffffff1ffffff0ffffff07fffff03fffff"
        );
        Glyph(
            AmberFace.Scale,
            'E',
            620,
            "fffffffffffffffffffffffffffffffffffffffffffffffff000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f03fffff03fffff03fffff03fffff03fffff000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f7ffffffffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(AmberFace.Scale, 'F', 620);
        Glyph(
            AmberFace.Scale,
            'G',
            620,
            "1fffff83fffffc7fffffefffffffffffffffffffffffe07ffffc03ffff801ffff001ffff001ffff001ff7c001ff18001ff00001ff00001ff00001ff00001ff00001ff00001ff00001ff7fe01ff7ff81fffffc1fffffe1fffffe1fffffc1fffff81ffffc01ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffffc03ffffe03ffffffffffffffffffffffe7fffffe3fffffe1fffff803fffe00000000"
        );
        Glyph(
            AmberFace.Scale,
            'H',
            620,
            "f80001ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003fffffffffffffffffffffffffffffffffffffe0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ff80001f"
        );
        Glyph(
            AmberFace.Scale,
            'I',
            450,
            "fffffffffffffffffffffffffffffffffffffffffffffffff001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc007fffffeffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(
            AmberFace.Scale,
            'J',
            620,
            "ffffff0ffffff0ffffff0ffffff0ffffff0ffffff0fffffe0fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc0003efc0007ffe000ffff001ffff803ffffffffeffffffe7fffffc1fffff00ffffe007fffc003fff80"
        );
        Glyph(
            AmberFace.Scale,
            'K',
            620,
            "7e0007eff800ff7fc00ff7fe00ff3fe00ff3ff00ff1ff80ff0ffc0ff0ffc0ff07fe0ff03ff0ff03ff0ff01ff8ff00ffcff00ffcff007ffff003ffff003ffff001ffff001ffff001ffff001ffff001ffff003ffff003ffff007ffff007ffff00fffff00fffff01ffcff03ff8ff03ff0ff07fe0ff07fe0ff0ffc0ff0ffc0ff1ff80ff1ff00ff3ff00ff3fe00ff7fe00ff7fc00ffff800ffff800ffff000ff7e0007e000003c0000000"
        );
        Glyph(
            AmberFace.Scale,
            'L',
            620,
            "000001f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f7ffffffffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(
            AmberFace.Scale,
            'M',
            790,
            "fc0003ffc0003ffc0003ffe0007ffe0007fff000ffff000ffff801ffffc03ffffc07ffffe07ffffe07fffff0ffffff9ffffff9fffffffffffdfffbffdfffbffcfff3ffc7fe3ffc7fe3ffc3fc3ffc3fc3ffc1f83ffc1f83ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003f"
        );
        Glyph(
            AmberFace.Scale,
            'N',
            620,
            "3e0007eff000ffff001ffff001ffff003ffff003ffff007ffff007ffff00fffff00fffff01fffff01fffff01fffff03fffff03fffff07fffff07fffff0ffffff0ffffff1ffffff1ffffff1ffffff3ffffff7ffffff7feffffffcffffffc7fffff87fffff87fffff07fffff07ffffe07ffffe07ffffe07ffffc07ffffc07ffff807ffff807ffff007ffff007fffe007fffe007fffe007fffc007fffc007f7f8007f7f0003e0000000"
        );
        Glyph(
            AmberFace.Scale,
            'O',
            620,
            "03fff800ffffe01fffff03fffff83fffffc7fffffc7fffffe7fe07fe7fc01feff801feff800ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ff7f000ff7f000ff7f801ff7fc01ff3ff07fe3fffffe3fffffc1fffffc0fffff807ffff003fffe000fff800000000"
        );
        Glyph(
            AmberFace.Scale,
            'P',
            620,
            "0000000000000003ffffe0fffffe1ffffff3ffffff7ffffffffffffffffffffffe07ffff801ffff000ffff000ffff000fffe000ffff000ffff000ffff000ffff800ffff800ffffc00fffff01ff7ffe7ff7ffffff3ffffff3ffffff1ffffff0ffffff03fffff00003ff00001ff00000ff00000ff00000ff000007f000007f000007f000007f000007f000007f000007f000007f000007f000007f000007e000003e000001c0000000"
        );
        Glyph(
            AmberFace.Scale,
            'Q',
            620,
            "1fffffc3fffffc3fffffe7ffffff7ffffff7ffffff7ffffff7e0007f7c0003f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0f81f7c1f81f7c1f81f7c3f81f7c7f81f7cff81f7cff01f7dfe01f7ffe01f7ffc01f7ffc01f7ff801f7ff801f7ff001f7fe003f7fc007f7ffffff7ffffff7ffffff7ffffff7fffffe7fffffc7fffff8"
        );
        Glyph(
            AmberFace.Scale,
            'R',
            620,
            "1ffffff3ffffff7fffffffffffffffffffffffffffffffffffe0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003fff0003fff8003fffffffffffffff7ffffff3ffffff1ffffff00ff03f00fe03f00fe03f01fe03f01fc03f03fc03f03f803f03f003f07f003f07f003f0fe003f0fe003f1fc003f1fc003f3f8003f3f8003f7f0003f7e0003ffe0003ffc0003ffc0003ffc0003ff80001f"
        );
        Glyph(
            AmberFace.Scale,
            'S',
            620,
            "0fffffc0fffffc0fffffe0ffffff0ffffff0ffffff07fffff000007f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000007f00001ff0000fff00fffff07ffffe0fffffc0fffff81ffff801ff80001ff00001f800001f000001e000001e000003e000003e000003e000003e000003e000003e000007c00000fe00000fe00000ffffffefffffffffffffffffffff7ffffff3ffffff1ffffff"
        );
        Glyph(
            AmberFace.Scale,
            'T',
            620,
            "1fffffc7ffffffffffffffffffffffffffffffffff3fffffc007ff00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00001fc00001f80000070000000000"
        );
        Glyph(
            AmberFace.Scale,
            'U',
            620,
            "00000003c0003e7e0007f7f0007f7f0007f7f0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007f7f0007f7f800ff7f800ff7fc01fe3ff0ffe3fffffe3fffffe1fffffc0fffff007fffe003fff800000000"
        );
        Glyph(AmberFace.Scale, 'V', 620);
        Glyph(
            AmberFace.Scale,
            'W',
            790,
            "fc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc1f83ffc1f83ffc3fc3ffc3fc3ffc7fe3ffc7fe3ffcfff3ffdfffbffdfffbfffffffffff9ffffff9ffffff0fffffe07ffffe07ffffe07ffffc03ffff801ffff000ffff000fffe0007ffe0007ffc0003ffc0003ffc0003f"
        );
        Glyph(
            AmberFace.Scale,
            'X',
            620,
            "f80003ffc0003ffc0003ffc0003ffe0007f7f000fe7f000fe3f801fc1fc01fc1fc01fc1fc03f80fe07f007f0fe007f0fe003f8fe003f9fc001fdfc001fff8001fff8000fff00007ff00003fe00003fe00003fe00003fe00003fe00003fe00007ff0000fff0001fff8001fff8001fdfc003f9fc003f8fe007f0fe007f0fe00fe07f01fc03f81fc01fc1fc01fc3f801fc7f000fe7f000fefe0007ffc0003ffc0003ffc0003ff80003f"
        );
        Glyph(
            AmberFace.Scale,
            'Y',
            620,
            "f80001ffc0003ffc0003ffc0003ffe0007f7e000fe3f000fe3f801fe1fc01fc1fc01fc1fc03f80fe07f00fe07f007f0ff003f0fe003f0fc001f9fc001f9f8001fff0000fff0000fff0000fff00007fe00003fe00003fe00001fc00001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800"
        );
        Glyph(
            AmberFace.Scale,
            'Z',
            620,
            "ffffffffffffffffffffffffffffffffffffffffff7fffffe3f800001f800001fc00001fc00000fe000007f000007f000003f800003f800001fc00001fc00001fe00000fe00000ff000007f000003f800003f800001fc00001fc00000fe00000ff000007f000007f800003f800001fc00001fc00000fe00000fe00000fe000007f000003f800001fc00001fc00000fe7fffffeffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(
            AmberFace.Scale,
            '.',
            150,
            "0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000003ffffff7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff1ffffff"
        );
        Glyph(AmberFace.Scale, '-', 620);
        Glyph(
            AmberFace.Scale,
            '+',
            620,
            "00000000000000000000000000000000000000000000000000000000000f000001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800fffffffffffffffffffffffffffffffffff003fc00001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f80000000000000000000000000000000000000"
        );
        Glyph(AmberFace.Scale, '/', 620);
        Glyph(
            AmberFace.Scale,
            '°',
            380,
            "03fff800ffffc01ffffe01ffffe03fffff87fffffcffffffffff8ffffff03ffffe01ffffe01ffffe01ffffe01ffffe01ffffe03fffff07fffff87fffffcffe3fffff81fffff01ffffe00ffffc003fff800000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000"
        );
        Glyph(
            AmberFace.Scale,
            '×',
            620,
            "000000000000000000000000000000000000000000000000000000000000000000000000000000000000fe0007fff000ffff801ffffc03ffffe07ff7ff0ffe3ff9ffc1fffff80fffff007fffe007fffe003fffc001fff8000fff0000fff0003fffc007fffe00fffff01fffff83ff9ffc7ff0ffe7fe07feffc03ffffc03ffff801ffff000fffe0007ffc0003f00000000000000000000000000000000000000000000000000000000"
        );
        Glyph(
            AmberFace.Scale,
            ':',
            150,
            "0000000000000000000000000000000000000000000000000000000000000000000000000000000000001ffffff7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff1ffffff000000000000000000000000000000000000000000000000000000000000000000000000000003ffffff7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff1ffffff00000000000000000000000000000000000000000000000000000000"
        );
        Glyph(AmberFace.Scale, ' ', 250);
        Glyph(
            AmberFace.Optics,
            '0',
            643,
            "000000003fffc00fffff81fffffc3fffffc7fffffe7fffffe7fc03ff7f800ff7f800ffff8007fff8003fff8003fffc003fffe003ffff803ffff803ffffc03ffffc03ffffe03ffffe03fff9f03fff1f03fff0f83fff07c7fff07e7fff03f7fff03fffff01fffff00fffff00fffff007ffff007ffff003ffff001ffff001ffff001ffff001ff7f801ff7fc01ff7ffe3ff3fffffe3fffffe1fffffc0fffff807ffff003fffc00000000"
        );
        Glyph(
            AmberFace.Optics,
            '1',
            357,
            "00000003ff8000ffff800ffffe00fffff80fffffe0ffffff8ffffffcffffffeffffffcfff8ffcffe0030ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffe0000ffc00007fc00003f800003f000000000000"
        );
        Glyph(
            AmberFace.Optics,
            '2',
            620,
            "0ffffe01fffffc3fffffeffffffffffffffffc03ffff8007eff8003cff00000ff00000ff00000ff00000ff00000ff00000ff80000ff80000ffc0000ffc0000ffe00007ff00003ff80001ffc0000ffe00007ff00003ffc0001ffe00007ff00003ff80001ffc0000ffe00007ff00003ff80000ffc00007fe00003ff00003ff00001ff00001ff00001ff00007ffffffffffffffffffffffffffffffffffffe7fffffc00000000000000"
        );
        Glyph(
            AmberFace.Optics,
            '3',
            620,
            "000000003fffe00fffff81fffffe3fffffe7ffffff7fffffeffffffeffc003eff8000cff00000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff80000ffe00007fffe003ffff001ffff001ffff001ffff003ffff007fffe00fff0000ff80000ff00000ff00000ff00000ff00000ff00000ff00000ff00000ff0000cff0001eff8007eff800ffffffffffffffff7ffffff3fffffe1fffffe07ffffc01fffe00000000"
        );
        Glyph(
            AmberFace.Optics,
            '4',
            690,
            "07f800007fc00007fc00007fe00007fe00007ff00007ff00007ff80007ff80007ffc0007ffe0007ffe0007fff0007f7f0007e3f8007e1f8007e1fc007e0fc007e0fe007e07e007e07f007e03f007e03f807e01f807e00f807e00fc07e007c07e007e07f007e0ff007fffffffffffffffffffffffffffffffffffffffffff1ff800007f000007e000007e000007e000007e000007e000007e000007e000007e000007e000007e0000"
        );
        Glyph(
            AmberFace.Optics,
            '5',
            571,
            "00000001fffff07fffff87fffff87fffff87fffff83fffff80fffff80000ff800007f800003f800003f800001f800003f800003f800003f800007f80001ff807ffff81fffff83fffff87fffff8ffffff8ffffff8ffffff0fffffe0ffc0000ff80000ff00000fe00000fe00000fe00000fe00000fe00000ff00000ff00000ff00000ff80000ffc0000ffe003c7ff03fe7fffffe3fffffe1fffffe0fffffe03ffffc00ffff00000000"
        );
        Glyph(
            AmberFace.Optics,
            '6',
            620,
            "0ffffc00ffffe00ffffe00fffff00fffffe0ffffff00003ff00001ff00000ff000007f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f07fffff0ffffff1ffffff3ffffff7fe003fffc003fff8003fff0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffe0007fff000ffff801ffffc03fffffffff7fffffe1fffff807fffe007fffe003fff80"
        );
        Glyph(
            AmberFace.Optics,
            '7',
            620,
            "fffffffffffffffffffffffffffffffffffffffffffe00000fe000007f000007f000003f800003f800003f800001fc00001fc00001fc00000fe00000fe000007e000007f000007f000003f000003f800003f800001fc00001fc00001fc00000fe00000fe000007e000007f000007f000003f000003f800003f800001f800001fc00001fc00000fe00000fe00000fe000007f000007f000003f000003f800003f800001f800001fc0"
        );
        Glyph(
            AmberFace.Optics,
            '8',
            620,
            "01fff8007fffe01fffff81fffff83fffffc7fffffc7fffffeffc03feff801feff001feff000feff000feff000feff000feff000feff000feff001feff001feff803fc7fc0ffc3fffff81fffff00fffff00fffff00fffff01fffff83fffffc7fffffe7fe0ffeff803feff001ffff000ffff000fffe000fffe000fffe000fffe000fffe000ffff000ffff000ffff803fe7fffffe7fffffe3fffffc3fffff80fffff007fffe003fffc0"
        );
        Glyph(
            AmberFace.Optics,
            '9',
            620,
            "03fffc007fffe007fffe00fffff07fffffefffffffffc03ffff801ffff000fffe0007ffc0003ffc0003ffc0003ffc0003ffc0003ffc0007ffc000fffc001fffc001fffc003fffc007feffffffcffffff8ffffff0fffffe0fffffc0fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fe00000ff00000ff80000ffc0000ffffff07fffff01fffff007ffff007ffff003ffff0"
        );
        Glyph(
            AmberFace.Optics,
            'A',
            720,
            "001f800003fc00003fc00007fc00007fc00007fe00007fe0000ffe0000ffe0000fff0000fff0001fff0001fff0001fff8001fff8003fff8003fbf8003f9f8003f9fc003f1fc007f1fc007f1fc007f0fc007e0fe00fe0fe00fe0fe00fe07e00fe0ff01fffff01fffff01fffff01fffff83fffff83fffff83fffff83fffffc3fc03fc7f801fc7f000fc7f000fc7f000feff000feff000fefe0007efe0007e7c0003c7c000000000000"
        );
        Glyph(
            AmberFace.Optics,
            'B',
            620,
            "03fffff07fffff0ffffff1ffffff7ffffffffffffffffffffff8003fff0003ffe0003ffc0003ffc0003ffc0003ffc0003ffc0003ffe0003fff0003fff8003fffc003fffe003f7ffffff3ffffff3ffffff3ffffff7fffffffff003fffc003fff8003fff0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffe0003fff0003fff8003ffffffff7ffffff7ffffff1ffffff0ffffff07fffff03fffff"
        );
        Glyph(
            AmberFace.Optics,
            'C',
            620,
            "ffffffcffffffcffffffefffffffffffffffffffff7ffffff000007f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000007f7fffffffffffffffffffffffffffffffffeffffffcffffff8"
        );
        Glyph(
            AmberFace.Optics,
            'D',
            620,
            "03fffff07fffff0ffffff1ffffff7ffffffffffffffffffffff8003fff0003ffe0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffe0003fff0003fff8003ffffffff7ffffff7ffffff1ffffff0ffffff07fffff03fffff"
        );
        Glyph(
            AmberFace.Optics,
            'E',
            620,
            "fffffffffffffffffffffffffffffffffffffffffffffffff000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f03fffff03fffff03fffff03fffff03fffff000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f7ffffffffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(AmberFace.Optics, 'F', 620);
        Glyph(
            AmberFace.Optics,
            'G',
            620,
            "1fffff83fffffc7fffffefffffffffffffffffffffffe07ffffc03ffff801ffff001ffff001ffff001ff7c001ff18001ff00001ff00001ff00001ff00001ff00001ff00001ff00001ff7fe01ff7ff81fffffc1fffffe1fffffe1fffffc1fffff81ffffc01ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffff801ffffc03ffffe03ffffffffffffffffffffffe7fffffe3fffffe1fffff803fffe00000000"
        );
        Glyph(
            AmberFace.Optics,
            'H',
            620,
            "f80001ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003fffffffffffffffffffffffffffffffffffffe0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ff80001f"
        );
        Glyph(
            AmberFace.Optics,
            'I',
            450,
            "fffffffffffffffffffffffffffffffffffffffffffffffff001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc00001fc007fffffeffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(
            AmberFace.Optics,
            'J',
            620,
            "ffffff0ffffff0ffffff0ffffff0ffffff0ffffff0fffffe0fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc00000fc0003efc0007ffe000ffff001ffff803ffffffffeffffffe7fffffc1fffff00ffffe007fffc003fff80"
        );
        Glyph(
            AmberFace.Optics,
            'K',
            620,
            "7e0007eff800ff7fc00ff7fe00ff3fe00ff3ff00ff1ff80ff0ffc0ff0ffc0ff07fe0ff03ff0ff03ff0ff01ff8ff00ffcff00ffcff007ffff003ffff003ffff001ffff001ffff001ffff001ffff001ffff003ffff003ffff007ffff007ffff00fffff00fffff01ffcff03ff8ff03ff0ff07fe0ff07fe0ff0ffc0ff0ffc0ff1ff80ff1ff00ff3ff00ff3fe00ff7fe00ff7fc00ffff800ffff800ffff000ff7e0007e000003c0000000"
        );
        Glyph(
            AmberFace.Optics,
            'L',
            620,
            "000001f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f7ffffffffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(
            AmberFace.Optics,
            'M',
            790,
            "fc0003ffc0003ffc0003ffe0007ffe0007fff000ffff000ffff801ffffc03ffffc07ffffe07ffffe07fffff0ffffff9ffffff9fffffffffffdfffbffdfffbffcfff3ffc7fe3ffc7fe3ffc3fc3ffc3fc3ffc1f83ffc1f83ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003f"
        );
        Glyph(
            AmberFace.Optics,
            'N',
            620,
            "3e0007eff000ffff001ffff001ffff003ffff003ffff007ffff007ffff00fffff00fffff01fffff01fffff01fffff03fffff03fffff07fffff07fffff0ffffff0ffffff1ffffff1ffffff1ffffff3ffffff7ffffff7feffffffcffffffc7fffff87fffff87fffff07fffff07ffffe07ffffe07ffffe07ffffc07ffffc07ffff807ffff807ffff007ffff007fffe007fffe007fffe007fffc007fffc007f7f8007f7f0003e0000000"
        );
        Glyph(
            AmberFace.Optics,
            'O',
            620,
            "03fff800ffffe01fffff03fffff83fffffc7fffffc7fffffe7fe07fe7fc01feff801feff800ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ffff000ff7f000ff7f000ff7f801ff7fc01ff3ff07fe3fffffe3fffffc1fffffc0fffff807ffff003fffe000fff800000000"
        );
        Glyph(
            AmberFace.Optics,
            'P',
            620,
            "0000000000000003ffffe0fffffe1ffffff3ffffff7ffffffffffffffffffffffe07ffff801ffff000ffff000ffff000fffe000ffff000ffff000ffff000ffff800ffff800ffffc00fffff01ff7ffe7ff7ffffff3ffffff3ffffff1ffffff0ffffff03fffff00003ff00001ff00000ff00000ff00000ff000007f000007f000007f000007f000007f000007f000007f000007f000007f000007f000007e000003e000001c0000000"
        );
        Glyph(
            AmberFace.Optics,
            'Q',
            620,
            "1fffffc3fffffc3fffffe7ffffff7ffffff7ffffff7ffffff7e0007f7c0003f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0001f7c0f81f7c1f81f7c1f81f7c3f81f7c7f81f7cff81f7cff01f7dfe01f7ffe01f7ffc01f7ffc01f7ff801f7ff801f7ff001f7fe003f7fc007f7ffffff7ffffff7ffffff7ffffff7fffffe7fffffc7fffff8"
        );
        Glyph(
            AmberFace.Optics,
            'R',
            620,
            "1ffffff3ffffff7fffffffffffffffffffffffffffffffffffe0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003fff0003fff8003fffffffffffffff7ffffff3ffffff1ffffff00ff03f00fe03f00fe03f01fe03f01fc03f03fc03f03f803f03f003f07f003f07f003f0fe003f0fe003f1fc003f1fc003f3f8003f3f8003f7f0003f7e0003ffe0003ffc0003ffc0003ffc0003ff80001f"
        );
        Glyph(
            AmberFace.Optics,
            'S',
            620,
            "0fffffc0fffffc0fffffe0ffffff0ffffff0ffffff07fffff000007f000003f000003f000003f000003f000003f000003f000003f000003f000003f000003f000007f00001ff0000fff00fffff07ffffe0fffffc0fffff81ffff801ff80001ff00001f800001f000001e000001e000003e000003e000003e000003e000003e000003e000007c00000fe00000fe00000ffffffefffffffffffffffffffff7ffffff3ffffff1ffffff"
        );
        Glyph(
            AmberFace.Optics,
            'T',
            620,
            "1fffffc7ffffffffffffffffffffffffffffffffff3fffffc007ff00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00003fe00001fc00001f80000070000000000"
        );
        Glyph(
            AmberFace.Optics,
            'U',
            620,
            "00000003c0003e7e0007f7f0007f7f0007f7f0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007fff0007f7f0007f7f800ff7f800ff7fc01fe3ff0ffe3fffffe3fffffe1fffffc0fffff007fffe003fff800000000"
        );
        Glyph(AmberFace.Optics, 'V', 620);
        Glyph(
            AmberFace.Optics,
            'W',
            790,
            "fc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc0003ffc1f83ffc1f83ffc3fc3ffc3fc3ffc7fe3ffc7fe3ffcfff3ffdfffbffdfffbfffffffffff9ffffff9ffffff0fffffe07ffffe07ffffe07ffffc03ffff801ffff000ffff000fffe0007ffe0007ffc0003ffc0003ffc0003f"
        );
        Glyph(
            AmberFace.Optics,
            'X',
            620,
            "f80003ffc0003ffc0003ffc0003ffe0007f7f000fe7f000fe3f801fc1fc01fc1fc01fc1fc03f80fe07f007f0fe007f0fe003f8fe003f9fc001fdfc001fff8001fff8000fff00007ff00003fe00003fe00003fe00003fe00003fe00003fe00007ff0000fff0001fff8001fff8001fdfc003f9fc003f8fe007f0fe007f0fe00fe07f01fc03f81fc01fc1fc01fc3f801fc7f000fe7f000fefe0007ffc0003ffc0003ffc0003ff80003f"
        );
        Glyph(
            AmberFace.Optics,
            'Y',
            620,
            "f80001ffc0003ffc0003ffc0003ffe0007f7e000fe3f000fe3f801fe1fc01fc1fc01fc1fc03f80fe07f00fe07f007f0ff003f0fe003f0fc001f9fc001f9f8001fff0000fff0000fff0000fff00007fe00003fe00003fe00001fc00001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800"
        );
        Glyph(
            AmberFace.Optics,
            'Z',
            620,
            "ffffffffffffffffffffffffffffffffffffffffff7fffffe3f800001f800001fc00001fc00000fe000007f000007f000003f800003f800001fc00001fc00001fe00000fe00000ff000007f000003f800003f800001fc00001fc00000fe00000ff000007f000007f800003f800001fc00001fc00000fe00000fe00000fe000007f000003f800001fc00001fc00000fe7fffffeffffffffffffffffffffffffffffffffffffffffff"
        );
        Glyph(
            AmberFace.Optics,
            '.',
            214,
            "0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000003ffc000fffff01fffff83fffffc3fffffc3fffff83fffff81ffffe003fff000000000"
        );
        Glyph(AmberFace.Optics, '-', 620);
        Glyph(
            AmberFace.Optics,
            '+',
            620,
            "00000000000000000000000000000000000000000000000000000000000f000001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800fffffffffffffffffffffffffffffffffff003fc00001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f800001f80000000000000000000000000000000000000"
        );
        Glyph(AmberFace.Optics, '/', 620);
        Glyph(
            AmberFace.Optics,
            '°',
            380,
            "03fff800ffffc01ffffe01ffffe03fffff87fffffcffffffffff8ffffff03ffffe01ffffe01ffffe01ffffe01ffffe01ffffe03fffff07fffff87fffffcffe3fffff81fffff01ffffe00ffffc003fff800000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000"
        );
        Glyph(
            AmberFace.Optics,
            '×',
            500,
            "000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000007c000f0fe003fcff807fcffc0ffc7fe1ff83fffff81ffffe00ffffc007fffc003fff8003fff8001fff8003fff8007fffc00ffffe01fffff03fffff87fffffcffc0ffcff807fe7f001fe7e000fe300003800000000000000000000000000000000000000000000000000000000000000000000000000000"
        );
        Glyph(
            AmberFace.Optics,
            ':',
            150,
            "0000000000000000000000000000000000000000000000000000000000000000000000000000000000001ffffff7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff1ffffff000000000000000000000000000000000000000000000000000000000000000000000000000003ffffff7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff7ffffff1ffffff00000000000000000000000000000000000000000000000000000000"
        );
        Glyph(AmberFace.Optics, ' ', 250);
        Glyph(
            AmberFace.Optics,
            'm',
            714,
            "00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000381f0c0ff7ffe3fffffe7ffffff7ffffffffffffffffffffffffffffeffcfffc3f83ffc3f83ffc1f83ffc1f83ffc1f83ffc1f83ffc1f83ffc1f83ffc1f83ffc1f83ffc1f83ffc1f83ffc1f83ffc1f83ffc1f81ffc1f81ffc1f81ffc1f81ffc1f81ffc0f81ffc0f81ffc0f81ff80f81f780f81f780f81f600f006"
        );
        return UploadIcon(w, TileH * Rows * FaceCount, pixels);
    }

    static bool DialText(Rect box, string value, float height, TextAnchor align, int group)
    {
        if (!Plugin.UseDialFace(group) || string.IsNullOrEmpty(value))
            return false;
        if (!angularAtlas)
            angularAtlas = MakeDialAtlas();
        bool status = group is 0 or 1 or 2 or 4;
        bool optics = group == 8 || (group == 3 && value.EndsWith(" m", StringComparison.Ordinal));
        AmberFace face =
            optics ? AmberFace.Optics
            : group == 6 ? (height >= 28 ? AmberFace.Bearing : AmberFace.Scale)
            : status ? (height >= 30 || value == "KG" ? AmberFace.Status : AmberFace.Scale)
            : AmberFace.Equipment;
        float space =
            optics ? .14f
            : face == AmberFace.Status ? .06f
            : face == AmberFace.Bearing ? .12f
            : .1025f;
        float DialWidth(char key) =>
            advances[(int)face * DialChars.Length + DialChars.IndexOf(key)];
        float units = -space;
        foreach (char c in value)
        {
            char key = optics && c == 'm' ? c : char.ToUpperInvariant(c);
            if (DialChars.IndexOf(key) < 0)
                return false;
            units += DialWidth(key) + space;
        }
        float cap = face switch
        {
            AmberFace.Bearing => 36f,
            AmberFace.Scale when group == 6 => value == "N"
            || value == "S"
            || value == "E"
            || value == "W"
                ? 24f
                : 19.5f,
            AmberFace.Status => height * .93f,
            _ => height * .84f,
        };
        float h = Mathf.Min(cap, box.width / units);
        float x =
            box.x
            + (box.width - units * h)
                * (
                    align == TextAnchor.MiddleRight ? 1
                    : align == TextAnchor.MiddleCenter ? .5f
                    : 0
                );
        foreach (char c in value)
        {
            char key = optics && c == 'm' ? c : char.ToUpperInvariant(c);
            int k = DialChars.IndexOf(key);
            float width = DialWidth(key) * h;
            float size = h;
            float glyphWidth = width * 48 / 42;

            if (c != ' ')
                BattleUI.DrawTextureWithTexCoords(
                    new Rect(
                        x + (width - glyphWidth) * .5f,
                        box.center.y - h * .5f,
                        glyphWidth,
                        size
                    ),
                    angularAtlas,
                    new Rect(
                        k % Cols / (float)Cols,
                        (k / Cols + (int)face * Rows) / (float)(Rows * FaceCount),
                        1f / Cols,
                        1f / (Rows * FaceCount)
                    )
                );
            x += (DialWidth(key) + space) * h;
        }
        return true;
    }

    static void RetroReadout(
        int id,
        int value,
        float rate,
        float kg = 0,
        float cap = 0,
        int statusTone = White, bool preview = false, int maximum = 100
    )
    {
        int color = Plugin.StandardColors
            ? White
            : Plugin.Tint((Shade)(id == 4 ? 3 : id), Plugin.RetroColor);
        int symbol = Plugin.StandardColors ? statusTone : color;
        if(id<3) PulseVital(id,value,maximum,preview,ref color,ref symbol);
        var image = id == 4 ? PickIcon(3, kettlebell) : Icon(id);
        var ink = Plugin.RgbColor(symbol);
        string label = id == 4 ? kg.ToString("0.0") : value.ToString();
        Halo(15.5f, 29.5f, 27, 27, symbol, .65f);
        float span = Mathf.Min(66, label.Length * 17);
        Halo(32 + span * .5f, 28, span, 30, color, .48f);
        for (int pass = Plugin.GlowPower > 0 ? 0 : 1; pass < 2; pass++)
        {
            float grow = pass == 0 ? 1 : 0;
            ink.a = pass == 0 ? Plugin.GlowPower * .32f : 1;
            BattleUI.color = ink;
            BattleUI.DrawTexture(
                new Rect(2 - grow, 16 - grow, 27 + 2 * grow, 27 + 2 * grow),
                image
            );
            BattleUI.color = Plugin.RgbColor(color, ink.a);
            if (!DialText(new Rect(34, 11 + grow, 62, 36), label, 36, TextAnchor.MiddleLeft, id))
                DrawLabel(32, 9 + grow, 68, label, 30, color, ink.a);
        }
        if (id == 4)
        {
            DrawLabel(
                Plugin.RetroStrip ? 86 : 102,
                Plugin.RetroStrip ? -10 : 5,
                49,
                "/" + cap.ToString("0.0"),
                14,
                color
            );
            DrawLabel(Plugin.UseDialFace(id) ? 98 : 102, 21, 34, "KG", 18, color);
        }
        else if (Math.Abs(rate) > .01f)
            DrawLabel(
                Plugin.RetroStrip ? 34 : 94,
                Plugin.RetroStrip ? -10 : 17,
                56,
                HudRules.CompactRate(rate),
                12,
                Plugin.Tint(
                    rate > 0 ? Shade.Gain : Shade.Loss,
                    Plugin.StandardColors ? (rate > 0 ? 0x81f6bd : 0xff8c7d) : color
                )
            );
    }
}
