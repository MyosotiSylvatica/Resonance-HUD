using System;
using System.Collections.Generic;
using EFT;
using EFT.Ballistics;
using EFT.InventoryLogic;
using EFT.UI;
using UnityEngine;
using static ResonanceHUD.Plugin;

namespace ResonanceHUD;

static partial class Hud
{
    const float TargetLife = 1.65f;
    static Player lastTarget;
    static float hitAt = -10,
        seriesAt = -10,
        healthAt;
    static int lastPart;
    static readonly HashSet<string> damageEvents = new();
    static readonly AmmoPicture impactPicture = new(),
        secondPicture = new(),
        previewRound = new();
    static readonly Ammo[] ammoHistory = new Ammo[12];
    static int ammoCursor;

    static void RememberAmmo(Ammo round)
    {
        ammoHistory[ammoCursor] = round;
        ammoCursor = (ammoCursor + 1) % ammoHistory.Length;
    }

    static void SelectImpactPicture(string template, AmmoPicture icon)
    {
        for (int j = 0; j < ammoHistory.Length; j++)
        {
            var sample = ammoHistory[
                (ammoCursor + ammoHistory.Length - 1 - j) % ammoHistory.Length
            ];
            if (sample != null && sample.StringTemplateId == template)
            {
                icon.Set(sample);
                return;
            }
        }
        icon.Set(null);
    }

    static readonly Dictionary<string, (string name, int count)> impactRounds = new();
    static string secondTitle = "";
    static string damageTitle = "",
        oldTitle = "",
        bodyText = "",
        armorText = "",
        oldBody = "",
        oldArmor = "";
    static float bodySum,
        armorSum;
    static bool healthReady,
        wasSum,
        targetWarning;
    static readonly EBodyPart[] targetParts =
    {
        EBodyPart.Head,
        EBodyPart.Chest,
        EBodyPart.Stomach,
        EBodyPart.RightArm,
        EBodyPart.LeftArm,
        EBodyPart.RightLeg,
        EBodyPart.LeftLeg,
        EBodyPart.Common,
    };
    static readonly float[] ratios = new float[8];
    static readonly string[] targetLabels = new string[8];
    static readonly int[] lastHealth = new int[8],
        lastLimit = new int[8];
    static bool DamageVisible => bodyText.Length > 0 && Time.unscaledTime - hitAt < TargetLife;
    static bool TargetVisible => healthReady && Time.unscaledTime - hitAt < TargetLife;

    static void ClearTarget()
    {
        lastTarget = null;
        healthReady = false;
        hitAt = seriesAt = -10;
        damageEvents.Clear();
        impactPicture.Set(null);
        secondPicture.Set(null);
        impactRounds.Clear();
        bodySum = armorSum = 0;
        damageTitle = bodyText = armorText = oldBody = oldArmor = oldTitle = "";
    }

    static void TickTarget()
    {
        if (ReferenceEquals(lastTarget, null))
            return;
        float time = Time.unscaledTime;
        if (
            !damageNumbers.Value && !targetVitals.Value
            || time - hitAt >= TargetLife
            || !lastTarget
        )
        {
            ClearTarget();
            return;
        }
        if (wasSum != sumDamage.Value)
        {
            ClearTarget();
            return;
        }
        if (!targetVitals.Value)
            healthReady = false;
        else if (time >= healthAt)
            ReadTargetHealth(time);
        if (!damageNumbers.Value && bodyText.Length > 0)
        {
            bodyText = armorText = damageTitle = "";
            impactRounds.Clear();
            bodySum = armorSum = 0;
        }
    }

    // Only sample the last confirmed AI for the short lifetime of the indicator.
    // Remote health can arrive later than the hit. Never reconstruct it from local damage.
    static void ReadTargetHealth(float time)
    {
        healthAt = time + .1f;
        try
        {
            var hc = lastTarget.HealthController;
            if (hc == null)
            {
                healthReady = false;
                return;
            }
            for (int i = 0; i < targetParts.Length; i++)
            {
                var h = hc.GetBodyPartHealth(targetParts[i], false);
                if (!float.IsFinite(h.Current) || !float.IsFinite(h.Maximum) || h.Maximum <= 0)
                {
                    healthReady = false;
                    return;
                }
                int limit = Mathf.CeilToInt(h.Maximum);
                int value = Mathf.Clamp(Mathf.CeilToInt(h.Current), 0, limit);
                ratios[i] = (float)value / limit;
                if (!healthReady || value != lastHealth[i] || limit != lastLimit[i])
                {
                    lastHealth[i] = value;
                    lastLimit[i] = limit;
                    targetLabels[i] = i == 7 ? $"{value} / {limit}" : value.ToString();
                }
            }
            healthReady = true;
        }
        catch (Exception e)
        {
            healthReady = false;
            ReportTargetError(e);
        }
    }

    static void ReportTargetError(Exception e)
    {
        if (targetWarning)
            return;
        targetWarning = true;
        Debug.LogWarning("[Resonance HUD] Target read: " + e.Message);
    }

    static void RecordTarget(Player target, DamageInfo d, EBodyPart part, bool shot, ShotId shotId)
    {
        try
        {
            float time = Time.unscaledTime;
            if (!shot && !targetVitals.Value)
                return;
            bool sum = sumDamage.Value;
            if (target != lastTarget || time - hitAt >= TargetLife || wasSum != sum)
            {
                ClearTarget();
                lastTarget = target;
                seriesAt = time;
                wasSum = sum;
            }
            // ApplyDamageInfo also runs within ApplyShot. Only a successful shot owns the counters.
            if (
                shot
                && damageNumbers.Value
                && !HudRules.NewImpact(damageEvents, LegacyRead<System.String >(shotId, "_ammoId"), Time.frameCount, d.FireIndex)
            )
                return;

            hitAt = time;
            lastPart = Array.IndexOf(targetParts, part);
            if (targetVitals.Value && !healthReady)
                healthAt = 0;
            if (!damageNumbers.Value || !shot)
                return;
            float body = d.DidBodyDamage,
                shield = d.DidArmorDamage;
            if (!float.IsFinite(body) || !float.IsFinite(shield))
                return;
            if (!sum)
            {
                bodySum = armorSum = 0;
                impactRounds.Clear();
            }
            bodySum += Math.Max(0, body);
            armorSum += Math.Max(0, shield);
            string id = d.SourceId;

            string name = "—";
            if (!string.IsNullOrWhiteSpace(id))
            {
                string key = id + " ShortName";
                name = HudRules.ItemLabel(key, key.Localized(), null, "—");
            }
            oldBody = bodyText;
            oldArmor = armorText;
            oldTitle = damageTitle;
            bodyText = Mathf.RoundToInt(bodySum).ToString();
            armorText = armorSum > 0 ? Mathf.RoundToInt(armorSum).ToString() : "";

            secondTitle = "";
            AmmoPicture picture = impactPicture;
            if (sum)
            {
                id ??= "";
                impactRounds.TryGetValue(id, out var previous);
                impactRounds[id] = (name, previous.count + 1);
                int n = 0;
                picture = null;
                foreach (var entry in impactRounds)
                {
                    string label = entry.Value.name + " ×" + entry.Value.count;
                    if (entry.Key == id)
                        picture = n == 0 ? impactPicture : secondPicture;
                    if (n++ == 0)
                        damageTitle = label;
                    else
                    {
                        secondTitle = label + (impactRounds.Count > 2 ? " + …" : "");
                        break;
                    }
                }
            }
            else
                damageTitle = name;
            if (picture != null)
                SelectImpactPicture(id, picture);
        }
        catch (Exception e)
        {
            ReportTargetError(e);
        }
    }

    static float TargetAlpha(float time) =>
        Mathf.Clamp01((time - seriesAt) / .085f)
        * Mathf.Clamp01((hitAt + TargetLife - time) / .36f);

    static void DrawDamageNumbers(bool demo, int panel)
    {
        bool sum = sumDamage.Value;
        float time = Time.unscaledTime,
            age = time - hitAt;
        float opacity =
            (demo ? 1 : TargetAlpha(time))
            * (demo ? draftDamageAlpha[panel] : damageAlpha[panel].Value)
            * .01f;
        bool old = !demo && !sum && oldBody.Length > 0 && age < .035f;
        if (!demo && !sum && oldBody.Length > 0)
            opacity *= old ? 1 - age / .035f : Mathf.Clamp01((age - .035f) / .05f);
        string title =
            demo ? (sum ? "PP ×5" : "7N40")
            : old ? oldTitle
            : damageTitle;
        string life =
            demo ? (sum ? "328" : "42")
            : old ? oldBody
            : bodyText;
        string plate =
            demo ? (sum ? "90" : "6")
            : old ? oldArmor
            : armorText;
        if (panel == 0)
        {
            int tint = Tint(Shade.HitAmmo, White);
            string other = demo ? "7N40 ×5" : secondTitle;
            bool pair = sum && other.Length > 0;
            void Label(AmmoPicture pic, string text, float x, float width)
            {
                float labelWidth = Math.Min(width - 24, Math.Max(28, text.Length * 9.2f));
                float left = x + (width - labelWidth - 24) / 2;
                bool drawn = pic.Paint(new Rect(left, 0, 22, 22), Shade.HitAmmo, opacity);
                DrawReadout(
                    drawn ? left + 24 : x,
                    0,
                    drawn ? labelWidth : width,
                    text,
                    16,
                    tint,
                    opacity,
                    true,
                    TextAnchor.MiddleCenter,
                    true,
                    true
                );
            }
            Label(demo ? previewRound : impactPicture, title, 0, pair ? 98 : 210);
            if (pair)
            {
                DrawReadout(98, 0, 14, "+", 14, tint, opacity, true, TextAnchor.MiddleCenter);
                Label(demo ? previewRound : secondPicture, other, 112, 98);
            }
            return;
        }
        void Number(string current, string prior, int y, int size, int color, int x)
        {
            if (current.Length == 0)
                return;
            if (demo || !sum || age >= .155f || prior.Length == 0 || current == prior)
            {
                DrawReadout(
                    x,
                    y,
                    180,
                    current,
                    size,
                    color,
                    opacity,
                    true,
                    TextAnchor.MiddleCenter
                );
                return;
            }
            float progress = HudRules.EaseTurn(age / .155f);
            int height = size + 6;
            BattleUI.BeginGroup(new Rect(x, y, 180, height));
            try
            {
                DrawReadout(
                    0,
                    -height * progress,
                    180,
                    prior,
                    size,
                    color,
                    opacity,
                    true,
                    TextAnchor.MiddleCenter
                );
                DrawReadout(
                    0,
                    height * (1 - progress),
                    180,
                    current,
                    size,
                    color,
                    opacity,
                    true,
                    TextAnchor.MiddleCenter
                );
            }
            finally
            {
                BattleUI.EndGroup();
            }
        }
        if (panel == 1)
        {
            Number(life, oldBody, 0, 40, Tint(Shade.FleshValue, White), 15);
            return;
        }
        if (plate.Length > 0)
        {
            int gold = Tint(Shade.PlateValue, 0xffcb58);
            float left = 102 - plate.Length * 6;
            DrawRectangle(left - 10, 8, 12, 8, gold, opacity);
            DrawRectangle(left - 8, 16, 8, 3, gold, opacity);
            DrawRectangle(left - 6, 19, 4, 2, gold, opacity);
            Number(plate, oldArmor, 0, 21, gold, 24);
        }
    }

    // Coordinates in the 214 x 176 layout. Right and left are the target's own sides.
    static readonly int[][] shapes =
    {
        new[] { 98, 9, 101, 3, 113, 3, 116, 9, 114, 21, 107, 26, 100, 21 },
        new[] { 90, 32, 101, 27, 113, 27, 124, 32, 121, 54, 107, 57, 93, 54 },
        new[] { 93, 57, 107, 60, 121, 57, 123, 75, 107, 80, 91, 75 },
        new[] { 87, 33, 80, 38, 73, 60, 69, 86, 74, 92, 79, 85, 89, 52 },
        new[] { 91, 78, 105, 83, 101, 117, 96, 146, 85, 151, 83, 147, 88, 139, 87, 102 },
    };
    static readonly Texture2D[] masks = new Texture2D[10];
    static int warmBodyIndex;

    static void WarmBodyMask()
    {
        if (warmBodyIndex < masks.Length)
        {
            BodyMask(warmBodyIndex / 2, (warmBodyIndex & 1) != 0);
            warmBodyIndex++;
        }
    }

    static void ReleaseBodyTextures()
    {
        warmBodyIndex = 0;
        for (int i = 0; i < masks.Length; i++)
        {
            if (masks[i])
                UnityEngine.Object.Destroy(masks[i]);
            masks[i] = null;
        }
    }

    static Texture2D BodyMask(int part, bool border)
    {
        int index = part * 2 + (border ? 1 : 0);
        if (masks[index])
            return masks[index];
        int[] points = shapes[part];
        const int w = 124,
            h = 308;
        var pixels = new Color[w * h];
        for (int i = 0; i < pixels.Length; i++)
        {
            float x = 66 + (i % w + .5f) * .5f,
                y = (h - i / w - .5f) * .5f;
            bool inside = false;
            float distance = 100;
            for (int a = 0, b = points.Length - 2; a < points.Length; b = a, a += 2)
            {
                float ax = points[a],
                    ay = points[a + 1],
                    dx = points[b] - ax,
                    dy = points[b + 1] - ay;
                if ((ay > y) != (points[b + 1] > y) && x < ax + dx * (y - ay) / dy)
                    inside = !inside;
                float u = Math.Clamp(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy), 0, 1);
                float ex = ax + u * dx - x,
                    ey = ay + u * dy - y;
                distance = Math.Min(distance, ex * ex + ey * ey);
            }
            pixels[i] = new Color(
                1,
                1,
                1,
                border ? Math.Clamp(2.1f - 2 * MathF.Sqrt(distance), 0, 1)
                    : inside ? 1
                    : 0
            );
        }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
        tex.filterMode = FilterMode.Trilinear;
        tex.SetPixels(pixels);
        tex.Apply(true, true);
        return masks[index] = tex;
    }

    static readonly string[] exampleHealth =
    {
        "35",
        "41",
        "24",
        "48",
        "0",
        "52",
        "36",
        "236 / 440",
    };
    static readonly float[] exampleRatio = { 1, .48f, .34f, .8f, 0, .8f, .55f };
    static readonly int[] limbY = { 10, 31, 70, 53, 53, 116, 116 };
    static readonly int[] limbEdge = { 98, 91, 123, 76, 138, 87, 127 };

    static readonly Texture2D[] nativeTextures = new Texture2D[7];
    static readonly Rect[] nativeRects = new Rect[7];
    static readonly Rect[] nativeUvs = new Rect[7];
    static CharacterHealthPanel nativePanel;
    static float retryPanelAt;
    static bool panelWarning;

    // Borrow only the sprite atlas and geometry. Never bind the player's UI to the target.
    static bool NativeBodyReady(float now)
    {
        if (nativePanel && nativeTextures[0])
            return true;
        if (now < retryPanelAt)
            return false;
        retryPanelAt = now + 2;
        nativePanel = null;
        try
        {
            var ui = CommonUI.Instantiated ? CommonUI.Instance : null;
            var battle = ui ? ui.EftBattleUIScreen : null;
            var panel = battle ? LegacyRead<EFT.UI.CharacterHealthPanel >(battle, "_characterHealthPanel") : null;
            if (!panel)
                return false;
            var root = panel.transform;
            float left = float.MaxValue,
                bottom = float.MaxValue;
            float right = float.MinValue,
                top = float.MinValue;
            for (int i = 0; i < 7; i++)
            {
                var part = i switch
                {
                    0 => LegacyRead<EFT.UI.BodyPartImage >(panel, "_headImage"),
                    1 => LegacyRead<EFT.UI.BodyPartImage >(panel, "_chestImage"),
                    2 => LegacyRead<EFT.UI.BodyPartImage >(panel, "_stomachImage"),
                    3 => LegacyRead<EFT.UI.BodyPartImage >(panel, "_rightHandImage"),
                    4 => LegacyRead<EFT.UI.BodyPartImage >(panel, "_leftHandImage"),
                    5 => LegacyRead<EFT.UI.BodyPartImage >(panel, "_rightLegImage"),
                    _ => LegacyRead<EFT.UI.BodyPartImage >(panel, "_leftLegImage"),
                };
                var image = part ? LegacyRead<UnityEngine.UI.Image >(part, "_bodyPartImage") : null;
                var sprite = image ? image.sprite : null;
                if (!sprite || !sprite.texture)
                    return false;
                var tex = sprite.texture;
                var src = sprite.textureRect;
                var rt = image.rectTransform;
                var r = rt.rect;
                var a = root.InverseTransformPoint(
                    rt.TransformPoint(new Vector3(r.xMin, r.yMin, 0))
                );
                var b = root.InverseTransformPoint(
                    rt.TransformPoint(new Vector3(r.xMax, r.yMax, 0))
                );
                if (a.x == b.x || a.y == b.y || src.width <= 0 || src.height <= 0)
                    return false;
                nativeTextures[i] = tex;
                nativeUvs[i] = new Rect(
                    (a.x < b.x ? src.xMin : src.xMax) / tex.width,
                    (a.y < b.y ? src.yMin : src.yMax) / tex.height,
                    (a.x < b.x ? src.width : -src.width) / tex.width,
                    (a.y < b.y ? src.height : -src.height) / tex.height
                );
                var box = new Rect(
                    Math.Min(a.x, b.x),
                    Math.Min(a.y, b.y),
                    Math.Abs(b.x - a.x),
                    Math.Abs(b.y - a.y)
                );
                nativeRects[i] = box;
                left = Math.Min(left, box.xMin);
                right = Math.Max(right, box.xMax);
                bottom = Math.Min(bottom, box.yMin);
                top = Math.Max(top, box.yMax);
            }
            float scale = Math.Min(74 / (right - left), 154 / (top - bottom));
            for (int i = 0; i < 7; i++)
            {
                var r = nativeRects[i];
                nativeRects[i] = new Rect(
                    107 + (r.xMin - (left + right) / 2) * scale,
                    77 + ((top + bottom) / 2 - r.yMax) * scale,
                    r.width * scale,
                    r.height * scale
                );
            }
            nativePanel = panel;
            Debug.Log("[Resonance HUD] Native target body sprites ready");
            return true;
        }
        catch (Exception e)
        {
            if (!panelWarning)
                Debug.LogWarning("[Resonance HUD] Native body fallback: " + e.Message);
            panelWarning = true;
            return false;
        }
    }

    static void DrawTargetHealth(bool demo)
    {
        float time = Time.unscaledTime;
        float alpha = demo ? 1 : TargetAlpha(time);
        bool native = NativeBodyReady(time);
        for (int i = 0; i < 7; i++)
        {
            float ratio = demo ? exampleRatio[i] : ratios[i];
            bool flipped = i == 4 || i == 6;
            int part =
                i < 4 ? i
                : i == 4 ? 3
                : 4;
            int rgb =
                ratio > .7f ? 0xacf495
                : ratio > .4f ? 0xf7d074
                : ratio > .2f ? 0xff985b
                : 0xff6159;
            rgb = Tint(
                ratio == 0 ? Shade.BlackPart
                    : ratio > .7f ? Shade.HealthyPart
                    : ratio > .4f ? Shade.WoundedPart
                    : ratio > .2f ? Shade.HurtPart
                    : Shade.CriticalPart,
                rgb
            );
            Color ink = new Color(
                (rgb >> 16) / 255f,
                ((rgb >> 8) & 255) / 255f,
                (rgb & 255) / 255f,
                alpha
            );
            var rect = new Rect(flipped ? 86 : 66, 0, 62, 154);
            var uv = flipped ? new Rect(1, 0, -1, 1) : new Rect(0, 0, 1, 1);
            float pulse = !demo && i == lastPart ? Mathf.Clamp01(1 - (time - hitAt) / .23f) : 0;
            BattleUI.color =
                ratio == 0
                    ? new Color(pulse, .08f, .07f, alpha)
                    : new Color(ink.r, ink.g, ink.b, alpha * (.14f + .55f * pulse));
            if (native)
            {
                var box = nativeRects[i];
                if (ratio == 0)
                {
                    BattleUI.color = ink;
                    var outline = box;
                    outline.xMin -= 1;
                    outline.yMin -= 1;
                    outline.xMax += 1;
                    outline.yMax += 1;
                    BattleUI.DrawTextureWithTexCoords(outline, nativeTextures[i], nativeUvs[i]);
                    BattleUI.color = new Color(pulse, .05f, .05f, alpha);
                }
                else
                    BattleUI.color = Color.Lerp(ink, new Color(1, 1, 1, alpha), pulse * .55f);
                BattleUI.DrawTextureWithTexCoords(box, nativeTextures[i], nativeUvs[i]);
            }
            else
            {
                BattleUI.DrawTextureWithTexCoords(rect, BodyMask(part, false), uv);
                BattleUI.color = ink;
                BattleUI.DrawTextureWithTexCoords(rect, BodyMask(part, true), uv);
            }
            if (ratio == 0)
            {
                float cx =
                    i < 3 ? 107
                    : i == 3 ? 80
                    : i == 4 ? 134
                    : i == 5 ? 94
                    : 120;
                float cy =
                    i == 1 ? 42
                    : i == 2 ? 68
                    : limbY[i];
                DrawReadout(
                    cx - 10,
                    cy - 10,
                    20,
                    "×",
                    14,
                    rgb,
                    alpha,
                    true,
                    TextAnchor.MiddleCenter
                );
            }
            string label = i switch
            {
                0 => Localize("Head", "头", "Гол."),
                1 => Localize("Chest", "胸", "Грудь"),
                2 => Localize("Stomach", "腹", "Живот"),
                3 => Localize("R. Arm", "右臂", "Пр. рука"),
                4 => Localize("L. Arm", "左臂", "Л. рука"),
                5 => Localize("R. Leg", "右腿", "Пр. нога"),
                _ => Localize("L. Leg", "左腿", "Л. нога"),
            };
            bool right = flipped || i == 2;
            float x = right ? 144 : 0,
                y = limbY[i];
            DrawRectangle(
                right ? limbEdge[i] : 71,
                y,
                Math.Abs((right ? 143 : 71) - limbEdge[i]),
                1,
                rgb,
                alpha * .8f
            );
            DrawReadout(x, y - 9, 42, label, 11, rgb, alpha, true, TextAnchor.MiddleRight);
            DrawReadout(
                x + 43,
                y - 9,
                27,
                demo ? exampleHealth[i] : targetLabels[i],
                11,
                ratio == 0 ? rgb : White,
                alpha,
                true,
                TextAnchor.MiddleCenter
            );
        }
        DrawReadout(
            27,
            151,
            160,
            demo ? exampleHealth[7] : targetLabels[7],
            15,
            White,
            alpha,
            true,
            TextAnchor.MiddleCenter
        );
    }
}
