// Limit font and sound selection to local files in the plugin folders and installed system fonts.
using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;

namespace ResonanceHUD;

public sealed partial class Plugin
{
    static readonly int[] textIds = { 0, 1, 2, 4, 3, 5, 8, 6, 7, 11, 14, 15, 16, 17 };
    static readonly string[] regionKeys =
    {
        "Health",
        "Energy",
        "Hydration",
        "Weapon",
        "Weight",
        "Grenade",
        "Compass",
        "Squad",
        "Zoom",
        "",
        "",
        "Kill",
        "",
        "",
        "Damage numbers",
        "Target health",
        "Hit ammo",
        "Armor damage",
    };
    static readonly ConfigEntry<string>[] typePrefs = new ConfigEntry<string>[18],
        soundPrefs = new ConfigEntry<string>[Feedback.files.Length];
    static readonly List<string> fonts = new(),
        audio = new();
    static readonly string mediaRoot = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
    static readonly string typeDir = Path.Combine(mediaRoot, "Fonts"),
        soundDir = Path.Combine(mediaRoot, "Sounds");
    static readonly Font[] active = new Font[18];
    static bool scan,
        apply,
        libraryReady,
        soundMode;
    static int section,
        soundIndex,
        listPage;
    static string notice = "";
    static GUIStyle example;
    static string filter = "";
    static readonly List<string> matches = new();
    static readonly string[] applied = new string[18];

    const string DigitSet = "0123456789",
        UpperSet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ",
        LowerSet = "abcdefghijklmnopqrstuvwxyz";
    static readonly Dictionary<string, int> faceKinds = new(StringComparer.OrdinalIgnoreCase);
    static int fontKind = 3,
        probeIndex,
        probeFrame = -1;

    static readonly FontStyle[] selectedStyles = new FontStyle[18];

    internal static FontStyle FaceStyle(int id, bool bold) =>
        active[id] && selectedStyles[id] != FontStyle.Normal
            ? selectedStyles[id]
            : bold ? FontStyle.Bold : FontStyle.Normal;

    static string FamilyName(string key, out FontStyle style)
    {
        style = FontStyle.Normal;
        if (!key.StartsWith("file:", StringComparison.Ordinal))
        {
            foreach (string suffix in new[] { " Bold Italic", " Bold", " Italic", " Regular" })
            {
                if (!key.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    continue;
                style = suffix switch
                {
                    " Bold Italic" => FontStyle.BoldAndItalic,
                    " Bold" => FontStyle.Bold,
                    " Italic" => FontStyle.Italic,
                    _ => FontStyle.Normal,
                };
                return key.Substring(0, key.Length - suffix.Length);
            }
        }
        return key;
    }

    static Font LoadFace(string key)
    {
        Font font;
        if (key.StartsWith("file:", StringComparison.Ordinal))
        {
            string file = key.Substring(5);
            if (!HudRules.MediaName(file, true))
            {
                throw new IOException("Invalid font name");
            }
            string path = Path.Combine(typeDir, file);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException(file);
            }
            font = new Font(path);
        }
        else
        {
            font = Font.CreateDynamicFontFromOSFont(FamilyName(key, out _), 24);
        }

        return font;
    }

    static int InspectFace(Font font)
    {
        bool Covers(string chars)
        {
            foreach (char c in chars)
                if (!font.HasCharacter(c))
                    return false;
            return true;
        }
        return (Covers(DigitSet) ? 1 : 0) | (Covers(UpperSet) || Covers(LowerSet) ? 2 : 0);
    }

    static bool MatchesKind(string name) =>
        name.Length == 0
        || (
            faceKinds.TryGetValue(name, out int kind)
            && kind != 0
            && (fontKind == 0 || fontKind == kind)
        );

    static string FontKindName(int kind) =>
        kind switch
        {
            1 => Localize("Digits only", "仅数字", "Цифры"),
            2 => Localize("Letters only", "仅字母", "Буквы"),
            3 => Localize("Both", "数字+字母", "Оба"),
            _ => Localize("All", "全部", "Все"),
        };

    static void SelectKind(int kind)
    {
        fontKind = kind;
        FilterLayoutFonts();
        FilterMediaList();
    }

    static string ProbeStatus() =>
        probeIndex < fonts.Count
            ? Localize("Checking ", "检测中 ", "Проверка ")
                + Math.Max(0, probeIndex - 1)
                + " / "
                + (fonts.Count - 1)
            : notice;

    static void ProbeVisibleFonts()
    {
        if (
            probeIndex >= fonts.Count
            || Event.current.type != EventType.Repaint
            || probeFrame == Time.frameCount
        )
            return;
        probeFrame = Time.frameCount;
        float start = Time.realtimeSinceStartup;
        for (int j = 0; j < 3 && probeIndex < fonts.Count; j++)
        {
            string name = fonts[probeIndex++];
            Font temp = null;
            try
            {
                temp = LoadFace(name);
                faceKinds[name] = temp ? InspectFace(temp) : 0;
            }
            catch (Exception)
            {
                faceKinds[name] = 0;
            }
            finally
            {
                if (temp)
                    UnityEngine.Object.Destroy(temp);
            }
            if (Time.realtimeSinceStartup - start >= .0015f)
                break;
        }
        int a = fontPage,
            b = listPage;
        FilterLayoutFonts();
        FilterMediaList();
        fontPage = a;
        listPage = b;
    }

    static void FilterMediaList()
    {
        matches.Clear();
        listPage = 0;
        foreach (string file in soundMode ? audio : fonts)
        {
            if (!soundMode && !MatchesKind(file))
                continue;
            if (
                filter.Length == 0
                || file == ""
                || file == "-"
                || file.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
            )
            {
                matches.Add(file);
            }
        }
    }

    void BindMedia()
    {
        ConfigEntry<string> Bind(string key) =>
            Config.Bind(
                "09 Media",
                key,
                "",
                new ConfigDescription(
                    key,
                    null,
                    new ConfigurationManagerAttributes { Browsable = false }
                )
            );
        foreach (int id in textIds)
        {
            typePrefs[id] = Bind("Font " + regionKeys[id]);
            apply |= typePrefs[id].Value.Length > 0;
        }
        for (int i = 0; i < soundPrefs.Length; i++)
        {
            soundPrefs[i] = Bind("Sound " + Feedback.files[i]);
        }
        foreach (string dir in new[] { typeDir, soundDir })
        {
            try
            {
                Directory.CreateDirectory(dir);
            }
            catch (Exception ex)
            {
                Warn(ex);
            }
        }
    }

    internal static int SoundCue(int kind) =>
        kind == 7 && soundPrefs[5].Value != "" ? 5
        : (kind is 1 or 2 or 4) && soundPrefs[6].Value != "" ? 6
        : HudRules.Cue(kind);

    internal static string SoundPath(int id)
    {
        if (id >= 5 && soundPrefs[id].Value == "")
            id = id == 5 ? 3 : 0;
        string name = soundPrefs[id].Value;
        if (name == "-")
        {
            return null;
        }
        if (name == "")
        {
            name = Feedback.files[id] + ".ogg";
            if (!File.Exists(Path.Combine(soundDir, name)))
            {
                return Path.Combine(mediaRoot, "Defaults", Feedback.files[id] + ".wav");
            }
        }
        return HudRules.MediaName(name, false) ? Path.Combine(soundDir, name) : null;
    }

    static void ScanMediaDirectory(List<string> list, string dir, bool type)
    {
        try
        {
            foreach (var path in Directory.EnumerateFiles(dir))
            {
                var name = Path.GetFileName(path);
                if (HudRules.MediaName(name, type))
                {
                    list.Add(type ? "file:" + name : name);
                }
            }
            list.Sort(StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            Warn(ex);
        }
    }

    internal static Font Typeface(int id) => active[id];

    internal static void ClearFonts()
    {
        Hud.ResetText();
        example = null;
        foreach (var font in active)
        {
            if (font)
            {
                UnityEngine.Object.Destroy(font);
            }
        }
        BattleUI.ResetFaceCache();
        Array.Clear(active, 0, active.Length);
        Array.Clear(applied, 0, applied.Length);
    }

    internal static void MediaTick()
    {
        if (!apply && !scan)
        {
            return;
        }
        if (scan)
        {
            scan = false;
            fonts.Clear();
            ScanMediaDirectory(fonts, typeDir, true);
            var installed = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (string n in Font.GetOSInstalledFontNames())
                {
                    if (!string.IsNullOrWhiteSpace(n) && !n.StartsWith("@"))
                    {
                        installed.Add(n);
                    }
                }
            }
            catch (Exception ex)
            {
                Warn(ex);
            }
            if (installed.Count == 0)
            {
                foreach (
                    var root in new[]
                    {
                        Microsoft.Win32.Registry.LocalMachine,
                        Microsoft.Win32.Registry.CurrentUser,
                    }
                )
                {
                    try
                    {
                        using var key = root.OpenSubKey(
                            @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts"
                        );
                        if (key != null)
                        {
                            foreach (string name in key.GetValueNames())
                            {
                                string n = name.Split('(')[0].Trim();
                                if (n.Length > 0 && !n.StartsWith("@"))
                                {
                                    installed.Add(n);
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Warn(ex);
                    }
                }
            }
            fonts.AddRange(installed);
            fonts.Insert(0, "");
            faceKinds.Clear();
            probeIndex = 1;
            FilterLayoutFonts();
            if (!libraryReady)
            {
                ScanMediaDirectory(audio, soundDir, false);
                audio.Insert(0, "-");
                audio.Insert(0, "");
            }
            libraryReady = true;
            FilterMediaList();
            Array.Clear(applied, 0, applied.Length);
        }
        if (!apply)
        {
            return;
        }
        apply = false;
        BattleUI.ResetFaceCache();
        notice = "";
        Hud.ResetText();
        example = null;
        foreach (int id in textIds)
        {
            string key = typePrefs[id].Value;
            if (applied[id] == key && active[id])
            {
                continue;
            }
            if (active[id])
            {
                UnityEngine.Object.Destroy(active[id]);
            }
            active[id] = null;
            applied[id] = key;
            if (key.Length == 0)
            {
                continue;
            }
            Font font = null;
            try
            {
                font = LoadFace(key);
                if (!font || InspectFace(font) == 0)
                    throw new IOException("Missing complete digit or letter set");

                font.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                FamilyName(key, out selectedStyles[id]);
                font.RequestCharactersInTexture(
                    "0123456789+−/×.° ABCDEFGHIJKLMNOPQRSTUVWXYZ",
                    24,
                    selectedStyles[id]
                );
                active[id] = font;
            }
            catch (Exception ex)
            {
                if (font)
                {
                    UnityEngine.Object.Destroy(font);
                }
                notice =
                    PartName(id)
                    + " · "
                    + Localize("Font unavailable", "字体不可用", "Шрифт недоступен");
                Warn(ex);
            }
        }
        foreach (var f in active)
            if (f)
                BattleUI.TrackFace(f);
    }

    static string SoundName(int id) =>
        id switch
        {
            0 => Localize("Hit", "命中", "Попадание"),
            1 => Localize("Head hit", "头部命中", "Голова"),
            2 => Localize("Armor break", "击破护甲", "Пробитие"),
            3 => Localize("Kill", "击杀", "Убийство"),
            5 => Localize("HS kill", "爆头击杀", "Хедшот"),
            6 => Localize("Armor hit", "打中护甲", "Броня"),
            _ => Localize("Own armor", "自身护甲", "Своя броня"),
        };

    static string DisplayFile(string name) =>
        name == ""
            ? (
                soundMode
                    ? Localize("Auto", "自动", "Авто")
                    : Localize("Default", "默认", "Стандарт")
            )
        : name == "-" ? Localize("Built-in", "内置", "Встроенный")
        : name.StartsWith("file:") ? "[+] " + name.Substring(5)
        : name;

    static void MediaPanel(Color accent)
    {
        if (!libraryReady)
        {
            scan = true;
            return;
        }
        var original = GUI.backgroundColor;
        bool Button(float x, float y, float w, string title, bool on = false)
        {
            GUI.backgroundColor = on ? accent : original;
            bool result = DrawButton(new Rect(x, y, w, 32), title, on, 13);
            GUI.backgroundColor = original;
            return result;
        }
        if (Button(24, 111, 110, Localize("Fonts", "字体", "Шрифты"), !soundMode))
        {
            soundMode = false;
            filter = "";
            FilterMediaList();
        }
        if (Button(140, 111, 110, Localize("Sounds", "音效", "Звуки"), soundMode))
        {
            soundMode = true;
            filter = "";
            FilterMediaList();
        }
        if (Button(615, 111, 146, Localize("Reload files", "重新扫描", "Обновить")))
        {
            if (soundMode)
            {
                audio.Clear();
                ScanMediaDirectory(audio, soundDir, false);
                audio.Insert(0, "-");
                audio.Insert(0, "");
                FilterMediaList();
                Feedback.Reload();
            }
            else
            {
                scan = apply = true;
            }
        }
        int id = textIds[section];
        var pref = soundMode ? soundPrefs[soundIndex] : typePrefs[id];
        var items = matches;
        DetailLabel(
            new Rect(264, 114, 343, 28),
            Localize("Selected", "当前", "Выбрано") + "  " + DisplayFile(pref.Value)
        );
        for (int j = 0; j < (soundMode ? soundPrefs.Length : textIds.Length); j++)
        {
            if (
                Button(
                    24 + 106 * (j % 7),
                    151 + j / 7 * 36,
                    103,
                    soundMode ? SoundName(j) : PartName(textIds[j]),
                    j == (soundMode ? soundIndex : section)
                )
            )
            {
                if (soundMode)
                {
                    soundIndex = j;
                }
                else
                {
                    section = j;
                }
                listPage = 0;
                return;
            }
        }
        if (soundMode)
        {
            if (Button(24, 187, 141, Localize("Play", "试听", "Проверить")))
            {
                Feedback.Preview(soundIndex);
            }
            DetailLabel(
                new Rect(180, 190, 570, 28),
                Feedback.Enabled
                    ? Feedback.State(soundIndex) + "   ·   Sounds/   OGG, WAV   ≤ 5s"
                    : Localize(
                        "Enable hit audio and volume first",
                        "请开启命中音效并调高音量",
                        "Включите звук"
                    )
            );
        }
        if (!soundMode)
        {
            ProbeVisibleFonts();
            for (int k = 0; k < 4; k++)
                if (Button(24 + 186 * k, 226, 180, FontKindName(k), fontKind == k))
                    SelectKind(k);
        }
        int count = soundMode ? 12 : 9;
        int pages = Math.Max(1, (items.Count + count - 1) / count);
        listPage = Math.Min(listPage, pages - 1);
        for (int j = 0; j < count && listPage * count + j < items.Count; j++)
        {
            var item = items[listPage * count + j];
            if (
                Button(
                    24 + (j % 3) * 248,
                    (soundMode ? 230 : 262) + j / 3 * 36,
                    241,
                    DisplayFile(item),
                    item == pref.Value
                )
                && item != pref.Value
            )
            {
                pref.Value = item;
                if (soundMode)
                {
                    Feedback.Reload();
                }
                else
                {
                    apply = true;
                }
            }
        }
        if (Button(24, 379, 60, "<"))
        {
            listPage = (listPage + pages - 1) % pages;
        }
        DetailLabel(new Rect(104, 384, 95, 25), (listPage + 1) + " / " + pages);
        if (Button(195, 379, 60, ">"))
        {
            listPage = (listPage + 1) % pages;
        }
        if (!soundMode)
        {
            example ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                wordWrap = false,
                clipping = TextClipping.Clip,
            };
            example.font = active[id];
            example.fontStyle = FaceStyle(id, false);
            int sampleKind = faceKinds.TryGetValue(pref.Value, out int type) ? type : 3;
            GUI.Label(
                new Rect(276, 378, 479, 34),
                sampleKind == 1 ? DigitSet
                    : sampleKind == 2
                        ? (
                            active[id] && !active[id].HasCharacter('A')
                                ? "auto   ak   bp   hud"
                                : "AUTO   AK   BP   HUD"
                        )
                    : "M4A1   53 / 60   +1   300°",
                example
            );
        }
        DetailLabel(
            new Rect(24, 419, 448, 31),
            soundMode
                ? "ResonanceHUD/Sounds/   ·   OGG Vorbis / WAV   ≤ 5s"
                : "ResonanceHUD/Fonts/   ·   TTF / OTF    " + ProbeStatus()
        );
        DetailLabel(new Rect(475, 420, 70, 28), Localize("Search", "搜索", "Поиск"));
        string query = GUI.TextField(new Rect(546, 418, 214, 30), filter, 48);
        if (query != filter)
        {
            filter = query;
            FilterMediaList();
        }
    }
}

public static partial class HudRules
{
    public static bool MediaName(string name, bool type)
    {
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0)
        {
            return false;
        }
        var ext = Path.GetExtension(name).ToLowerInvariant();
        return type ? ext == ".ttf" || ext == ".otf" : ext == ".ogg" || ext == ".wav";
    }

    public static float SideFade(float distance) =>
        (1 - .69f * EaseTurn((Math.Abs(distance) - 60) / 24))
        * (1 - EaseTurn((Math.Abs(distance) - 164) / 16));
}

static partial class Hud
{
    static int textGroup;

    internal static void ResetText()
    {
        faces.Clear();
        Array.Clear(slots, 0, slots.Length);
        Array.Clear(styles, 0, styles.Length);
        headingStyle = null;
        if (caption != null)
        {
            caption.font = killFont;
        }
    }
}
