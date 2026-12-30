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
        soundPrefs = new ConfigEntry<string>[5];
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

    static void FilterMediaList()
    {
        matches.Clear();
        listPage = 0;
        foreach (string file in soundMode ? audio : fonts)
        {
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
        for (int i = 0; i < 5; i++)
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

    internal static string SoundPath(int id)
    {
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
                    font = Font.CreateDynamicFontFromOSFont(key, 24);
                }
                if (!font || !font.HasCharacter('0'))
                {
                    throw new IOException("Missing numerals");
                }
                font.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                font.RequestCharactersInTexture(
                    "0123456789+−/×.° ABCDEFGHIJKLMNOPQRSTUVWXYZ",
                    24,
                    FontStyle.Bold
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
    }

    static string SoundName(int id) =>
        id switch
        {
            0 => Localize("Hit", "命中", "Попадание"),
            1 => Localize("Head hit", "头部命中", "Голова"),
            2 => Localize("Armor break", "击破护甲", "Пробитие"),
            3 => Localize("Kill", "击杀", "Убийство"),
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
        for (int j = 0; j < (soundMode ? 5 : textIds.Length); j++)
        {
            if (
                Button(
                    24 + (soundMode ? 149 : 106) * (j % (soundMode ? 5 : 7)),
                    151 + j / (soundMode ? 5 : 7) * 36,
                    soundMode ? 141 : 103,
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
        int pages = (items.Count + 11) / 12;
        for (int j = 0; j < 12 && listPage * 12 + j < items.Count; j++)
        {
            var item = items[listPage * 12 + j];
            if (
                Button(
                    24 + (j % 3) * 248,
                    230 + j / 3 * 36,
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
            GUI.Label(
                new Rect(276, 378, 479, 34),
                "M4A1   53 / 60   +1   300°   生命   Урон",
                example
            );
        }
        DetailLabel(
            new Rect(24, 419, 448, 31),
            soundMode
                ? "ResonanceHUD/Sounds/   ·   OGG Vorbis / WAV   ≤ 5s"
                : "ResonanceHUD/Fonts/   ·   TTF / OTF    " + notice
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
