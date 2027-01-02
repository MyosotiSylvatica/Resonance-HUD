// Validate the version, count and bounds of all values before replacing the active layout draft.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ResonanceHUD;

public static partial class HudRules
{
    public static bool ValidLayout(int[] v)
    {
        if (v == null || v.Length is not (50 or 56 or 65))
        {
            return false;
        }
        for (int i = 0; i < 14; i++)
        {
            bool offset = i == 10 || i == 11;
            for (int j = 0; j < 2; j++)
            {
                if (v[i * 3 + j] < (offset ? -4096 : -1) || v[i * 3 + j] > (offset ? 4096 : 10000))
                {
                    return false;
                }
            }
            if (v[i * 3 + 2] < 50 || v[i * 3 + 2] > 200)
            {
                return false;
            }
        }
        if (v.Length == 65)
            for (int a = 62; a < 65; a++)
                if (v[a] is < 0 or > 100)
                    return false;
        for (int p = 50; p < Math.Min(v.Length, 62); p += 3)
            if (v[p] is < -1 or > 10000 || v[p + 1] is < -1 or > 10000 || v[p + 2] is < 50 or > 200)
                return false;
        return v[42] is 0 or 1
            && v[43] is 0 or 1
            && v[44] is >= 0 and <= 300
            && v[45] is >= 0 and <= 160
            && v[46] is >= -185 and <= 1200
            && v[47] is >= -580 and <= 100
            && v[48] is 0 or 1
            && v[49] is 0 or 1;
    }

    public static int[] ReadLayout(string input)
    {
        if (
            input == null
            || input.Length > 512
            || !input.StartsWith("RHUD1|", StringComparison.Ordinal)
        )
        {
            return null;
        }
        var parts = input.Substring(6).Trim().Split(',');
        if (parts.Length is not (50 or 56 or 65))
        {
            return null;
        }
        var result = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (
                !int.TryParse(
                    parts[i],
                    NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture,
                    out result[i]
                )
            )
            {
                return null;
            }
        }
        return ValidLayout(result) ? result : null;
    }

    // Read only the numeric layout. A clipboard import must never apply theme settings.
    public static int[] ReadSharedLayout(string text)
    {
        if (string.IsNullOrEmpty(text) || text.Length > 516) return null;
        string code = text.Trim();
        if (code.IndexOf('\n') >= 0 || code.IndexOf('\r') >= 0 || code.IndexOf('\0') >= 0)
            return null;
        return ReadLayout(code);
    }

    public static string WriteLayout(int[] v) =>
        ValidLayout(v)
            ? "RHUD1|" + string.Join(",", v.Select(x => x.ToString(CultureInfo.InvariantCulture)))
            : throw new InvalidDataException();
}

public sealed partial class Plugin
{
    static readonly List<(string name, int[] values, string path, string theme)> layouts = new();
    static string LayoutFolder => Path.Combine(mediaRoot, "Layouts");
    static int presetIndex = -1,
        dropdown,
        firstRow;
    static string newName = "",
        hint = "";
    static float hintEnd;
    static int[] savedLayout,
        previousLayout;
    internal static int marginLeft,
        marginBottom,
        adjustX,
        adjustY;
    internal static bool dockLeft,
        guide;
    static BepInEx.Configuration.ConfigEntry<bool> guideConfig;
    static BepInEx.Configuration.ConfigFile settingsFile;

    static void ShowSettingsNotice(string text)
    {
        hint = text;
        hintEnd = UnityEngine.Time.realtimeSinceStartup + 3;
    }

    static int[] CaptureLayoutDraft()
    {
        var v = new int[65];
        Array.Copy(draftDamageAlpha, 0, v, 62, 3);
        for (int i = 0; i < 14; i++)
        {
            v[i * 3] = draftX[i];
            v[i * 3 + 1] = draftY[i];
            v[i * 3 + 2] = draftSize[i];
        }
        for (int i = 14; i < places.Length; i++)
        {
            int p = i * 3 + 8;
            v[p] = draftX[i];
            v[p + 1] = draftY[i];
            v[p + 2] = draftSize[i];
        }
        v[42] = draftSnap ? 1 : 0;
        v[43] = draftFlip ? 1 : 0;
        v[44] = marginLeft;
        v[45] = marginBottom;
        v[46] = adjustX;
        v[47] = adjustY;
        v[48] = dockLeft ? 1 : 0;
        v[49] = guide ? 1 : 0;
        return v;
    }

    static void RestoreLayoutDraft(int[] v)
    {
        if (!HudRules.ValidLayout(v))
        {
            return;
        }
        for (int i = 0; i < 14; i++)
        {
            draftX[i] = v[i * 3];
            draftY[i] = v[i * 3 + 1];
            draftSize[i] = v[i * 3 + 2];
        }
        for (int i = 14; i < places.Length; i++)
        {
            int p = i * 3 + 8;
            if (p >= v.Length)
            {
                ResetPlace(i);
                continue;
            }
            draftX[i] = v[p];
            draftY[i] = v[p + 1];
            draftSize[i] = v[p + 2];
        }
        if (v.Length == 65)
            Array.Copy(v, 62, draftDamageAlpha, 0, 3);
        else
            Array.Fill(draftDamageAlpha, 100);
        draftSnap = v[42] != 0;
        draftFlip = v[43] != 0;
        marginLeft = v[44];
        marginBottom = v[45];
        adjustX = v[46];
        adjustY = v[47];
        dockLeft = v[48] != 0;
        guide = v[49] != 0;
        drag = -1;
        dropdown = 0;
        presetIndex = -1;
    }

    static void LoadLayoutDraft()
    {
        for (int i = 0; i < places.Length; i++)
        {
            draftX[i] = places[i].X.Value;
            draftY[i] = places[i].Y.Value;
            draftSize[i] = places[i].Size.Value;
        }
        for (int j = 0; j < 3; j++)
            draftDamageAlpha[j] = damageAlpha[j].Value;
        draftSnap = snapLayout.Value;
        draftFlip = flipCompass.Value;
        guide = guideConfig.Value;
        marginLeft = left.Value;
        marginBottom = bottom.Value;
        adjustX = vitalX.Value;
        adjustY = vitalY.Value;
        dockLeft = grenadeLeft.Value;
        savedLayout = CaptureLayoutDraft();
        previousLayout = null;
        presetIndex = -1;
        drag = -1;
        dropdown = 0;
    }

    static void SaveDraft()
    {
        bool auto = settingsFile.SaveOnConfigSet;
        try
        {
            settingsFile.SaveOnConfigSet = false;
            for (int i = 0; i < places.Length; i++)
            {
                places[i].X.Value = draftX[i];
                places[i].Y.Value = draftY[i];
                places[i].Size.Value = draftSize[i];
            }
            for (int j = 0; j < 3; j++)
                damageAlpha[j].Value = draftDamageAlpha[j];
            snapLayout.Value = draftSnap;
            flipCompass.Value = draftFlip;
            guideConfig.Value = guide;
            left.Value = marginLeft;
            bottom.Value = marginBottom;
            vitalX.Value = adjustX;
            vitalY.Value = adjustY;
            grenadeLeft.Value = dockLeft;
            lastProfile.Value =
                presetIndex >= 3 && presetIndex < layouts.Count + 3
                    ? layouts[presetIndex - 3].name
                    : "";
            settingsFile.Save();
            savedLayout = CaptureLayoutDraft();
            previousLayout = null;
            ShowSettingsNotice(Localize("Layout saved", "布局已保存", "Сохранено"));
        }
        finally
        {
            settingsFile.SaveOnConfigSet = auto;
        }
    }

    static void CaptureUndoState()
    {
        previousLayout = CaptureLayoutDraft();
        presetIndex = -1;
    }

    static void Undo()
    {
        RestoreLayoutDraft(previousLayout ?? savedLayout);
        previousLayout = null;
        ShowSettingsNotice(Localize("Restored", "已撤销布局更改", "Отменено"));
    }

    static void ApplyLayoutPreset(int n)
    {
        CaptureUndoState();
        if (n < 0)
        {
            RestoreLayoutDraft(savedLayout);
        }
        else if (n >= 3)
        {
            var selectedFile = layouts[n - 3];
            if (selectedFile.theme.Length > 0)
            {
                editorStyle = true;
                try
                {
                    switch (selectedFile.theme)
                    {
                        case "standard":
                            ChooseTheme(0);
                            break;
                        case "amber-row":
                            ChooseTheme(1, 0);
                            break;
                        case "amber-column":
                            ChooseTheme(1, 0, vertical: true);
                            break;
                        case "neon-red":
                        case "neon-green":
                        case "neon-blue":
                            ChooseTheme(1, selectedFile.theme == "neon-red" ? 1 :
                                selectedFile.theme == "neon-green" ? 2 : 3);
                            break;
                        case "retro-standard":
                            ChooseTheme(1, StandardHue);
                            break;
                        case "orange":
                            ChooseTheme(1, 4);
                            break;
                        default:
                            ChooseTheme(2, -1, selectedFile.theme);
                            break;
                    }
                    if (
                        selectedFile.theme
                        is "standard"
                            or "amber-row"
                            or "amber-column"
                            or "retro-standard"
                            or "neon-red" or "neon-green" or "neon-blue"
                            or "orange"
                    )
                        foreach (var icon in iconModes)
                            icon.Value = selectedFile.theme == "orange" ? 1 : 0;
                }
                finally
                {
                    editorStyle = false;
                }
            }
            RestoreLayoutDraft(selectedFile.values);
        }
        else
        {
            for (int i = 0; i < places.Length; i++)
            {
                ResetPlace(i);
                if (n == 2)
                {
                    draftSize[i] = draftSize[i] * 4 / 5;
                }
            }
            marginLeft = 20;
            marginBottom = 18;
            adjustX = adjustY = 0;
            dockLeft = false;
            draftSnap = guide = true;
            draftFlip = n == 1;
            if (n == 1)
            {
                draftY[6] = 0;
            }
        }
        dropdown = 0;
        presetIndex = n;
        ShowSettingsNotice(
            Localize(
                "Preview applied · Save to keep",
                "已应用到预览，保存布局后生效",
                "Просмотр · Сохраните изменения"
            )
        );
    }

    static string PresetName(int n) =>
        n switch
        {
            -1 => Localize("Current layout", "当前布局", "Текущая"),
            0 => Localize("Default", "默认布局", "По умолчанию"),
            1 => Localize("Top compass", "顶部罗盘", "Компас сверху"),
            2 => Localize("Compact", "紧凑布局", "Компактная"),
            _ => n >= 3 && n < layouts.Count + 3
                ? layouts[n - 3].theme switch
                {
                    "standard" => Localize("Standard", "标准版", "Стандарт"),
                    "amber-row" => Localize(
                        "Retro · Row",
                        "复古 · 横排",
                        "Ретро · ряд"
                    ),
                    "amber-column" => Localize(
                        "Retro · Column",
                        "复古 · 竖排",
                        "Ретро · столбец"
                    ),
                    "retro-standard" => Localize(
                        "Retro · Standard",
                        "复古 · 标准配色",
                        "Ретро · Стандарт"
                    ),
                    "neon-red" => Localize("Retro · Neon red", "复古 · 荧光红", "Ретро · Красный"),
                    "neon-green" => Localize("Retro · Neon green", "复古 · 荧光绿", "Ретро · Зелёный"),
                    "neon-blue" => Localize("Retro · Neon blue", "复古 · 荧光蓝", "Ретро · Синий"),
                    "orange" => Localize("Orange glass", "经典橙 · 半透明", "Оранжевый"),
                    _ => layouts[n - 3].name,
                }
                : "",
        };

    static void SeedLayouts()
    {
        int[] defaults = new int[65];
        for (int i = 0; i < 18; i++)
        {
            int p = 3 * i + (i >= 14 ? 8 : 0);
            defaults[p] = defaults[p + 1] = i is 10 or 11 ? 0 : -1;
            defaults[p + 2] = HudRules.LayoutScale(i);
        }
        defaults[42] = defaults[49] = 1;
        defaults[44] = 20;
        defaults[45] = 18;
        defaults[62] = defaults[63] = defaults[64] = 100;
        void Add(string name, string theme, int[] layout)
        {
            var path = Path.Combine(LayoutFolder, name + ".rhud");
            if (File.Exists(path))
                return;
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            using var writer = new StreamWriter(stream);
            writer.Write(HudRules.WriteLayout(layout) + "\n" + theme);
        }
        Add("01 Standard", "standard", defaults);
        Add("02 Amber Horizontal", "amber-row", defaults);
        Add("03 Amber Vertical", "amber-column", defaults);
        Add("04 Orange Glass", "orange", defaults);
        Add("05 Retro Standard", "retro-standard", defaults);
        Add("06 Neon Red", "neon-red", defaults);
        Add("07 Neon Green", "neon-green", defaults);
        Add("08 Neon Blue", "neon-blue", defaults);
        for (int i = 0; i < templates.Length; i++)
        {
            if (templates[i].Value.Length == 0)
                continue;
            string name = "Legacy " + (i + 1);
            if (
                File.Exists(Path.Combine(LayoutFolder, name + ".rhud"))
                || Directory.EnumerateFiles(LayoutFolder, name + ".rhud.*.bak").Any()
            )
                continue;
            var prior = Snapshot();
            bool auto = settingsFile.SaveOnConfigSet;
            try
            {
                switchingTheme = true;
                settingsFile.SaveOnConfigSet = false;
                RestoreTheme(templates[i].Value);
                LoadLayoutDraft();
                Add(name, templates[i].Value, CaptureLayoutDraft());
            }
            finally
            {
                RestoreTheme(prior);
                LoadLayoutDraft();
                switchingTheme = false;
                settingsFile.SaveOnConfigSet = auto;
                apply = true;
            }
        }
    }

    static void ReloadLayouts()
    {
        layouts.Clear();
        presetIndex = -1;
        try
        {
            Directory.CreateDirectory(LayoutFolder);
            SeedLayouts();
            foreach (
                var file in Directory
                    .EnumerateFiles(LayoutFolder, "*.rhud")
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            )
            {
                try
                {
                    var info = new FileInfo(file);
                    if (
                        info.Length > 131072
                        || (info.Attributes & FileAttributes.ReparsePoint) != 0
                    )
                    {
                        continue;
                    }
                    var lines = File.ReadAllLines(file);
                    if (lines.Length is < 1 or > 2)
                        continue;
                    string theme = lines.Length == 2 ? lines[1] : "";
                    var v = HudRules.ReadLayout(lines[0]);
                    if (v != null)
                    {
                        layouts.Add((Path.GetFileNameWithoutExtension(file), v, file, theme));
                    }
                }
                catch (IOException) { }
            }
            var current = CaptureLayoutDraft();
            var match = layouts.FindIndex(a =>
                a.name == lastProfile.Value && a.values.SequenceEqual(current)
            );
            if (match >= 0)
                presetIndex = match + 3;
        }
        catch (Exception e)
        {
            Warn(e);
            ShowSettingsNotice(
                Localize("Cannot read Layouts", "无法读取预设目录", "Ошибка чтения")
            );
        }
    }

    static void ShareDraft(bool import)
    {
        try
        {
            if (!import)
            {
                string code = HudRules.WriteLayout(CaptureLayoutDraft());
                UnityEngine.GUIUtility.systemCopyBuffer = code;
                ShowSettingsNotice(Localize("Layout code copied", "已复制布局码", "Код скопирован"));
                return;
            }
            var values = HudRules.ReadSharedLayout(UnityEngine.GUIUtility.systemCopyBuffer);
            if (values == null)
            {
                ShowSettingsNotice(Localize("Invalid layout code", "布局码无效，当前布局未变", "Неверный код"));
                return;
            }
            CaptureUndoState();
            RestoreLayoutDraft(values);
            ShowSettingsNotice(Localize("Preview · Save or undo", "已导入预览，可保存或撤销", "Просмотр · Сохранить или отменить"));
        }
        catch (Exception)
        {
            ShowSettingsNotice(Localize("Cannot share layout", "操作失败，请检查剪贴板和布局", "Ошибка обмена"));
        }
    }

    static void SaveNamed()
    {
        var name = newName.Trim();
        if (
            name.Length == 0
            || name.Length > 28
            || name.EndsWith(".")
            || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || Enumerable
                .Range(-1, 4 + layouts.Count)
                .Any(i => string.Equals(PresetName(i), name, StringComparison.OrdinalIgnoreCase))
        )
        {
            ShowSettingsNotice(
                Localize(
                    "Choose a unique file name",
                    "请填写有效且不重复的预设名",
                    "Укажите уникальное имя"
                )
            );
            return;
        }
        try
        {
            Directory.CreateDirectory(LayoutFolder);
            CommitTint();
            var text = HudRules.WriteLayout(CaptureLayoutDraft()) + "\n" + Snapshot();
            using (
                var stream = new FileStream(
                    Path.Combine(LayoutFolder, name + ".rhud"),
                    FileMode.CreateNew,
                    FileAccess.Write
                )
            )
            using (var output = new StreamWriter(stream))
                output.Write(text);
            ReloadLayouts();
            int found = layouts.FindIndex(v => v.name == name);
            if (found < 0)
                throw new IOException("Cannot read saved preset");
            presetIndex = found + 3;
            if (CaptureLayoutDraft().SequenceEqual(savedLayout))
                lastProfile.Value = name;
            dropdown = 0;
            ShowSettingsNotice(
                Localize(
                    "Preset saved in Layouts",
                    "预设已另存至 Layouts 文件夹",
                    "Профиль сохранён"
                )
            );
        }
        catch (Exception e)
        {
            Warn(e);
            ShowSettingsNotice(
                Localize("Unable to save", "保存失败，请检查名称和权限", "Ошибка записи")
            );
        }
    }

    static bool CanRemovePreset =>
        presetIndex >= 3
        && presetIndex < layouts.Count + 3
        && layouts[presetIndex - 3].theme
            is not ("standard" or "amber-row" or "amber-column" or "retro-standard" or "orange"
                or "neon-red" or "neon-green" or "neon-blue");

    static void RemoveNamed()
    {
        if (!CanRemovePreset)
        {
            return;
        }
        try
        {
            var f = layouts[presetIndex - 3].path;
            File.Move(f, f + "." + Guid.NewGuid().ToString("N") + ".bak");
            ReloadLayouts();
            dropdown = 0;
        }
        catch (Exception e)
        {
            Warn(e);
            ShowSettingsNotice(Localize("Unable to remove", "移除失败", "Ошибка удаления"));
        }
    }
}
