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

    public static string WriteLayout(int[] v) =>
        ValidLayout(v)
            ? "RHUD1|" + string.Join(",", v.Select(x => x.ToString(CultureInfo.InvariantCulture)))
            : throw new InvalidDataException();
}

public sealed partial class Plugin
{
    static readonly List<(string name, int[] values, string path)> layouts = new();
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
            RestoreLayoutDraft(layouts[n - 3].values);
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
            _ => n >= 3 && n < layouts.Count + 3 ? layouts[n - 3].name : "",
        };

    static void ReloadLayouts()
    {
        layouts.Clear();
        presetIndex = -1;
        try
        {
            Directory.CreateDirectory(LayoutFolder);
            foreach (
                var file in Directory
                    .EnumerateFiles(LayoutFolder, "*.rhud")
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            )
            {
                try
                {
                    var info = new FileInfo(file);
                    if (info.Length > 1024 || (info.Attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        continue;
                    }
                    var v = HudRules.ReadLayout(File.ReadAllText(file));
                    if (v != null)
                    {
                        layouts.Add((Path.GetFileNameWithoutExtension(file), v, file));
                    }
                }
                catch (IOException) { }
            }
        }
        catch (Exception e)
        {
            Warn(e);
            ShowSettingsNotice(
                Localize("Cannot read Layouts", "无法读取预设目录", "Ошибка чтения")
            );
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
            var text = HudRules.WriteLayout(CaptureLayoutDraft());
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
            presetIndex = layouts.FindIndex(v => v.name == name) + 3;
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

    static void RemoveNamed()
    {
        if (presetIndex < 3 || presetIndex >= 3 + layouts.Count)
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
