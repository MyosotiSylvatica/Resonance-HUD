using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using Comfort.Common;
using EFT;
using EFT.Ballistics;
using EFT.Counters;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

namespace ResonanceHUD;

using static ResonanceHUD.Plugin;

// Pure calculations shared with the offline tests. No Unity objects are retained here.
public static partial class HudRules
{
    public struct JamAlert
    {
        public bool active;
        public float start;
        bool held;

        public void Sample(bool malfunction, float time)
        {
            if (malfunction && !active)
            {
                start = time;
            }
            active = malfunction;
        }

        public void Trigger(bool pressed, float time)
        {
            if (pressed && !held && active)
            {
                start = time;
            }
            held = pressed;
        }
    }

    public static (float scale, float rise, float tilt) JamPose(float t)
    {
        if (t < 0 || t >= .28f)
        {
            return (1, 0, 0);
        }
        float p = (t - .065f) / .05f,
            q = (t - .19f) / .045f;
        return (
            1 + .185f * MathF.Exp(-p * p) - .03f * MathF.Exp(-q * q),
            t < .18f
                ? 3.3f * MathF.Sin(MathF.PI * t / .18f)
                : -.42f * MathF.Sin(MathF.PI * (t - .18f) / .1f),
            2.6f * MathF.Sin(42 * t) * MathF.Exp(-9 * t)
        );
    }

    public static (float scale, float alpha) JamRing(float t)
    {
        float u = t / .25f;
        return u > 0 && u < 1 ? (1.08f + .65f * u * (2 - u), .80f * (1 - u)) : (1, 0);
    }

    // One glyph mask for the solid label and its two expanding hollow echoes.
    public const int JamW = 208,
        JamH = 84;

    public static byte[] JamGlyph()
    {
        var data = new byte[JamW * JamH];
        for (int y = 0; y < 72; y++)
        {
            for (int x = 0; x < 196; x++)
            {
                float j = (x - 26f) / 26f,
                    k = (y - 24f) / 24f;
                float a = Math.Abs(x - 90f),
                    v = 35 - y * .36f;
                float m = Math.Abs(x - 161f);
                bool ink =
                    (x >= 36 && x < 52 && y >= 24)
                    || (x < 52 && y <= 24 && j * j + k * k <= 1 && j * j + k * k >= .15f)
                    || (x >= 55 && x <= 125 && a < v && (a >= v - 16 || y >= 14 && y <= 27))
                    || (
                        x >= 127 && x <= 195 && (m >= 20 || m <= 7 + .27f * y && m >= .27f * y - 7)
                    );
                if (ink)
                {
                    data[(y + 6) * JamW + x + 6] = 255;
                }
            }
        }
        return data;
    }

    public static int LoadTier(bool burden, bool disabled, float kg, float lo, float hi, float cap)
    {
        if (disabled || !burden || !float.IsFinite(kg))
        {
            return 0;
        }
        if (cap > 0 && kg >= cap)
        {
            return 3;
        }
        if (!float.IsFinite(lo) || !float.IsFinite(hi) || hi <= lo || kg <= lo)
        {
            return 1;
        }
        return kg < (lo + hi) * .5f ? 2 : 3;
    }

    public static int ZoomStep(int from, int to, bool smooth, bool same) =>
        !same || smooth || from <= 0 || to <= 0 || Math.Abs(to - from) <= 1
            ? 0
            : Math.Sign(to - from);

    public static bool BurstRead(float now, float shot, float sampled, float nextFull) =>
        now - shot < .16f && now - sampled >= 1f / 30 && nextFull - now > .016f;

    public static bool RollAmmo(int before, int after, bool same, bool launcher) =>
        same && !launcher && after >= 0 && before > after;

    // The weapon fields, icon and spare strip already retain their last sample.
    // Only bridge empty hands briefly while EFT swaps hands controllers.
    public struct HandFade
    {
        float from,
            start,
            duration;
        bool hidden;

        public float Alpha(float time)
        {
            if (duration <= 0)
                return 1;
            float t = EaseTurn((time - start) / duration);
            return from + ((hidden ? 0 : 1) - from) * t;
        }

        public float Sample(float time, bool stowed, bool idle)
        {
            bool target = stowed || idle;
            if (target != hidden)
            {
                from = Alpha(time);
                start = time;
                duration = target ? (stowed ? .22f : .35f) : .09f;
                hidden = target;
            }
            return Alpha(time);
        }
    }

    public struct GrenadeCarry
    {
        string label;
        float seen;

        public void Remember(string name, float time)
        {
            label = name;
            seen = time;
        }

        public string WhileSwitching(bool grenade, bool empty, float time)
        {
            if (label == null)
            {
                return "";
            }
            if (grenade)
            {
                seen = time;
                return label;
            }
            if (empty && time >= seen && time - seen <= .45f)
            {
                return label;
            }
            this = default;
            return "";
        }
    }

    // The gameplay camera may render into the lower-left part of a full-size
    // target before upscaling. The outline mask already spans the whole projection.
    public static (float x, float y, float width, float height) Output(
        float x,
        float y,
        float w,
        float h,
        int width,
        int height,
        bool gameplay
    )
    {
        if (width <= 0 || height <= 0 || !(w > 0 && h > 0))
        {
            return default;
        }
        float tolerance = 1.5f / System.Math.Min(width, height);
        if (
            gameplay
            && System.Math.Abs(x) * width < .5f
            && System.Math.Abs(y) * height < .5f
            && w < 1
            && h < 1
            && System.Math.Abs(w - h) <= tolerance
        )
        {
            return (0, 0, width, height);
        }
        return (x * width, (1f - (y + h)) * height, w * width, h * height);
    }

    public static int SkinPriority(int lod, bool visible) => visible ? lod : lod + 65536;

    public static bool FreshOutline(
        int frame,
        int current,
        int camera,
        int active,
        int w,
        int h,
        int screenW,
        int screenH
    ) => frame >= 0 && frame == current && camera == active && w == screenW && h == screenH;

    public static bool InkBounds(
        byte[] alpha,
        int w,
        int h,
        out int x,
        out int y,
        out int width,
        out int height
    )
    {
        x = w;
        y = h;
        width = height = 0;
        if (w <= 0 || h <= 0 || alpha.Length < (long)w * h)
        {
            return false;
        }
        int maxX = -1,
            maxY = -1;
        for (int i = 0; i < w * h; i++)
        {
            if (alpha[i] < 24)
            {
                continue;
            }
            int px = i % w,
                py = i / w;
            x = Math.Min(x, px);
            y = Math.Min(y, py);
            maxX = Math.Max(maxX, px);
            maxY = Math.Max(maxY, py);
        }
        if (maxX < 0)
        {
            return false;
        }
        x = Math.Max(0, x - 1);
        y = Math.Max(0, y - 1);
        width = Math.Min(w, maxX + 2) - x;
        height = Math.Min(h, maxY + 2) - y;
        return true;
    }

    // Visual continuity only. Never use this grace period to infer a loaded chamber.
    public struct BonusDisplay
    {
        float until;
        int remaining;

        public bool Held(float time) => time < until;

        public void Sample(bool live, bool automatic, int count, float time)
        {
            if (!automatic)
            {
                this = default;
                return;
            }
            if (live)
            {
                until = 0;
                remaining = count;
            }
            else if (!Held(time))
            {
                remaining = 0;
            }
        }

        public void Shot(bool live, float time)
        {
            if (remaining <= 0 || (!live && !Held(time)))
            {
                this = default;
                return;
            }
            remaining--;
            until = time + .22f;
        }
    }

    public struct ChamberCycle
    {
        IntPtr spent;
        bool awaiting,
            fed,
            ejected,
            shown,
            emptyAfterEject;
        public bool Pending => awaiting;

        // Inventory may reserve the next cartridge before the bolt moves.
        public int VisibleCount(int previous, int actual, bool loading)
        {
            if ((awaiting || loading && !shown) && previous > 0 && actual == previous - 1)
            {
                return previous;
            }
            return actual;
        }

        public void Fire(IntPtr round)
        {
            spent = round;
            awaiting = true;
            shown = fed = ejected = emptyAfterEject = false;
        }

        public void FeedRound()
        {
            fed = true;
        }

        public void Eject()
        {
            if (awaiting)
            {
                ejected = true;
            }
        }

        public void BeginReload()
        {
            fed = false;
        }

        public bool Read(IntPtr live, bool reload, bool manual)
        {
            if (live == IntPtr.Zero)
            {
                if (ejected)
                {
                    emptyAfterEject = true;
                }
                if (shown)
                {
                    fed = false;
                }
                shown = false;
                return false;
            }
            if (awaiting && (live == spent || manual && !fed && !emptyAfterEject))
            {
                return false;
            }
            if (!shown && reload && !fed)
            {
                return false;
            }
            shown = true;
            awaiting = fed = ejected = false;
            spent = IntPtr.Zero;
            return true;
        }
    }

    public static bool ChamberBonus(bool separate, int chambers, int loaded, bool liveRound) =>
        separate && chambers == 1 && loaded == 1 && liveRound;

    public struct MountedIndicator
    {
        IntPtr weapon,
            belt;
        float until;
        int previous;

        public bool Sample(
            IntPtr gun,
            IntPtr mag,
            int displayed,
            int count,
            int chambers,
            bool live,
            float time
        )
        {
            if (
                gun == IntPtr.Zero
                || mag == IntPtr.Zero
                || chambers != 1
                || count < 0
                || displayed != count
            )
            {
                this = default;
                return false;
            }
            if (live)
            {
                until = time + .22f;
            }
            else if (
                weapon != gun
                || belt != mag
                || count == 0
                || count > previous
                || time >= until
            )
            {
                this = default;
                return false;
            }
            weapon = gun;
            belt = mag;
            previous = count;
            return true;
        }
    }

    public static (int count, int capacity) MountedAmmo(
        int native,
        int magazine,
        int limit,
        int magazineLimit
    )
    {
        int max = magazineLimit > 0 ? magazineLimit : limit;
        int n = native >= 0 ? native : magazine;
        return (n, max >= n && max > 0 ? max : 0);
    }

    public static (float x, float y) PreviewKill(
        float w,
        float h,
        int dx,
        int dy,
        float size,
        bool compass
    )
    {
        // Map the live anchor into the preview, reserving room for the skull and folding edges.
        float x = KillX(w, dx, size),
            y = KillY(h, dy, size, compass);
        float pad = 140 * size * .54f;
        return (
            206 + Math.Clamp((x - w * .5f) * 344 / w, pad - 172, 172 - pad),
            Math.Clamp(155 + y * 190 / h, 155 + 46 * size * .54f, 345 - 36 * size * .54f)
        );
    }

    public static float GrenadeSlide(float age)
    {
        float t = Math.Clamp(age / .48f, 0, 1);
        return t * t * (3 - 2 * t);
    }

    // The zeroing column spans the last 80 weapon units. Keep its center fixed.
    public static (
        float grenadeX,
        float grenadeY,
        float opticX,
        float opticY,
        bool divider
    ) OpticDock(
        float x,
        float y,
        float screen,
        float weapon,
        float grenade,
        bool leftAligned,
        bool manual,
        bool visible,
        float optic = 0,
        float safeLeft = 0
    )
    {
        float height = 148 * weapon,
            split = x + (PanelWidth - 80) * weapon;
        // On automatic anchors reserve the actual zoom width, including independent zoom scaling.
        if (optic > 0)
        {
            split = Math.Max(safeLeft, Math.Min(split, x + PanelWidth * weapon - 76 * optic));
            if (visible && !manual) split = Math.Max(split, safeLeft + 139 * grenade);
        }
        float gx = split - 139 * grenade;
        if (leftAligned)
        {
            gx = Math.Min(x, gx);
        }
        bool paired = !manual && gx >= -.001f;
        if (!paired)
        {
            gx = x;
        }
        float half = Math.Max(11 * Math.Max(weapon,optic), paired ? 16 * grenade : 0);
        float center = y - 4 * weapon - half;
        if (center < half)
        {
            center = y + height + 4 * weapon + half;
        }
        float gy = GrenadeY(y, height, screen, grenade, false);
        if (paired)
        {
            gy = center - 16 * grenade;
        } // At the far left, put an oversized grenade on the opposite side vertically.
        if (
            !manual
            && visible
            && !paired
            && Math.Abs(gy + 16 * grenade - center) < 16 * grenade + 11 * weapon
            && x + 139 * grenade > split
        )
        {
            gy = center < y ? y + height : y - 36 * grenade;
            if (gy < 0 || gy + 32 * grenade > screen)
            {
                gy = GrenadeY(y, height, screen, grenade, false);
                gx = x + PanelWidth * weapon + 4;
            }
        }
        return (gx, gy, split, center, paired && visible);
    }

    public static float GrenadeY(float top, float height, float screen, float scale, bool below)
    {
        float above = top - 36 * scale,
            under = top + height;
        return Math.Clamp(
            (below && under + 32 * scale <= screen) || above < 0 ? under : above,
            0,
            screen - 32 * scale
        );
    }

    public static bool EmptyAmmo(int count, bool live, bool sourceKnown) =>
        sourceKnown && count == 0 && !live;

    public static int MagOrder(
        bool quick,
        bool other,
        int native,
        int n,
        int otherN,
        int cap,
        int otherCap
    )
    {
        if (quick != other)
        {
            return quick ? -1 : 1;
        }
        if (native != 0)
        {
            return native;
        }
        return n != otherN ? otherN.CompareTo(n) : otherCap.CompareTo(cap);
    }

    public readonly struct ReserveRow
    {
        public readonly int height,
            icon,
            bar,
            text,
            font;

        public ReserveRow(bool compact)
        {
            height = compact ? 41 : 65;
            icon = compact ? 22 : 36;
            bar = compact ? 22 : 38;
            text = compact ? 24 : 40;
            font = compact ? 11 : 15;
        }
    }

    public static bool MagazineSource(string root) => root is "TacticalVest" or "Pockets";

    public static float MagX(float edge, int count, int index, float ease, bool old) =>
        edge - MagStep * (count - index + (old ? ease : ease - 1));

    // Keep the label clear of the 190-unit weapon area and 8 units from the right edge.
    public static float ModeWidth(float right) => right - 190 - 4 - 8;

    public const int MagStep = 40,
        OverflowWidth = 56,
        PanelWidth = 344,
        ReserveStart = 162;

    // Cache lookup keys only. Localized text may change during a session.
    [System.ThreadStatic] static System.Collections.Generic.Dictionary<string,string> shortKeys;
    [System.ThreadStatic] static System.Collections.Generic.Dictionary<string,string> caliberLabels;
    public static string ShortKey(string id)
    {
        id ??= "";
        var map = shortKeys ??= new(StringComparer.Ordinal);
        if (map.TryGetValue(id, out var key)) return key;
        if (map.Count >= 256) map.Clear();
        return map[id] = id + " ShortName";
    }

    public static string Caliber(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        var map = caliberLabels ??= new(StringComparer.Ordinal);
        if (map.TryGetValue(raw, out var label)) return label;
        if (map.Count >= 128) map.Clear();
        return map[raw] = FormatCaliber(raw);
    }

    static string FormatCaliber(string raw)
    {
        string key = (raw ?? "").Replace("Caliber", "");
        return key switch
        {
            "556x45NATO" => "5.56×45",
            "545x39" => "5.45×39",
            "762x54R" => "7.62×54R",
            "762x35" => ".300 BLK",
            "1143x23ACP" => ".45 ACP",
            "9x19PARA" => "9×19",
            "9x18PM" or "9x18PMM" or "9mm_PM" => "9×18",
            "762x25TT" => "7.62×25",
            "9x33R" => ".357 MAG",
            "127x33" => ".50 AE",
            "366TKM" => ".366 TKM",
            "68x51" => "6.8×51",
            "58x42" => "5.8×42",
            "93x64" => "9.3×64",
            "86x70" => "8.6×70",
            "57x28" => "5.7×28",
            "46x30" => "4.6×30",
            "784x49" => "7.84×49",
            "40mmRU" => "40 mm",
            "12g" => "12 GA",
            "20g" => "20 GA",
            _ when key.StartsWith("762x") => "7.62×" + key.Substring(4),
            _ when key.StartsWith("127x") => "12.7×" + key.Substring(4),
            _ when key.Contains("x") && key.Length <= 10 && char.IsDigit(key[0]) => key.Replace(
                'x',
                '×'
            ),
            _ => "",
        };
    }

    public static bool SuppressZero(
        bool vanilla,
        bool weapon,
        bool hide,
        bool local,
        bool active
    ) => !vanilla && weapon && hide && local && active;

    public static bool ZoomLabel(string text, out float zoom)
    {
        zoom = 0;
        if (string.IsNullOrWhiteSpace(text) || text.Length > 128)
        {
            return false;
        }
        Span<char> digits = stackalloc char[16];
        int count = 0;
        bool tag = false,
            unit = false;
        foreach (char c in text)
        {
            if (c == '<')
            {
                tag = true;
                continue;
            }
            if (tag)
            {
                if (c == '>')
                {
                    tag = false;
                }
                continue;
            }
            if (char.IsWhiteSpace(c))
            {
                continue;
            }
            if (c is 'x' or 'X' or '×' or 'х' or 'Х' or 'ｘ' or 'Ｘ')
            {
                if (unit)
                {
                    return false;
                }
                unit = true;
                if (count > 0)
                {
                    digits[count++] = 'x';
                }
            }
            else
            {
                if (count >= 14 || count > 0 && digits[count - 1] == 'x')
                {
                    return false;
                }
                digits[count++] = c == ',' ? '.' : c;
            }
        }
        if (count > 0 && digits[count - 1] == 'x')
        {
            count--;
        }
        return !tag
            && unit
            && float.TryParse(
                digits[..count],
                System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture,
                out zoom
            )
            && zoom >= .1f
            && zoom <= 100;
    }

    public static bool UseOpticSample(bool notified, bool same, float previous, float sample) =>
        !notified || !same || Math.Abs(previous - sample) > .001f;

    // Adjustable sights store camera FOV in ScopeZoomValue. Calibrate reciprocal
    // FOV against both optical stops because the template endpoints are rounded.
    public static float OpticValue(
        float preset,
        float fov,
        float minimum,
        float maximum,
        float firstFov,
        float secondFov
    )
    {
        float low = Math.Min(minimum, maximum),
            high = Math.Max(minimum, maximum);
        float wide = Math.Max(firstFov, secondFov),
            narrow = Math.Min(firstFov, secondFov);
        if (
            low >= .1f
            && high <= 100
            && high > low
            && narrow > 0
            && wide > narrow
            && float.IsFinite(wide)
            && fov > 0
            && float.IsFinite(fov)
            && fov >= narrow * .98f
            && fov <= wide * 1.02f
        )
        {
            if (fov >= wide)
            {
                return low;
            }
            if (fov <= narrow)
            {
                return high;
            }
            float t = (wide - fov) / (wide - narrow) * (narrow / fov);
            return low + (high - low) * t;
        }
        return preset >= .1f && preset <= 100 && (preset > 1 || high > 1) ? preset : 0;
    }

    public static int ZeroRange(int live, int selected, int reported, int baseline, bool iron)
    {
        if (live is > 0 and <= 9999)
        {
            return live;
        }
        if (selected is > 0 and <= 9999)
        {
            return selected;
        }
        if (reported is > 0 and <= 9999)
        {
            return reported;
        }
        return iron && baseline is > 0 and <= 9999 ? baseline : 0;
    }

    public static bool DistanceLabel(string value) => ParseDistance(value) > 0;

    public static int ParseDistance(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return 0;
        }
        var raw = value.Trim().TrimEnd('m', 'M', 'м', '米').Trim();
        return int.TryParse(raw, out int meters) && meters > 0 && meters <= 9999 ? meters : 0;
    }

    public static int ZeroDirection(int previous, int current, bool sameSight) =>
        sameSight && previous > 0 && current > 0 ? Math.Sign(current - previous) : 0;

    public static float ZeroSlide(float age) => Open(age / .21f);

    public static string ItemLabel(string key, string localized, string raw, string fallback)
    {
        bool Valid(string v) =>
            !string.IsNullOrWhiteSpace(v)
            && v != key
            && !v.Contains("_")
            && !v.EndsWith(" ShortName", StringComparison.Ordinal);
        return Valid(localized) ? localized
            : Valid(raw) ? raw
            : fallback;
    }

    public static int HitKind(
        bool broken,
        bool deflected,
        bool armored,
        bool penetrated,
        bool head
    ) =>
        broken ? 3
        : deflected ? 4
        : armored ? (penetrated ? 2 : 1)
        : head ? 5
        : 0;

    public static float MarkerLife(int kind, bool alternative) =>
        kind >= 6 ? .30f
        : alternative ? .36f
        : .28f;

    public static float MarkerDuration(int kind, bool alt, bool clear, bool burst) =>
        !clear || kind >= 6 ? MarkerLife(kind, alt)
        : kind == 3 || kind == 5 ? .20f
        : burst ? .105f
        : .155f;

    public static bool BurstHit(int last, int kind, float delta) =>
        last < 6 && kind < 6 && delta >= 0 && delta < .19f;

    public static float AimOpacity(float age, int kind, int dx, int dy) =>
        age < 0 || age >= .20f || kind >= 6 || dx * dx + dy * dy > 32 * 32
            ? 1f
            : .60f + .40f * Math.Clamp((age - .10f) / .10f, 0, 1);

    // Preserve a central opening even when the user shrinks the marker.
    public static float ClearRadius(float size, float progress, bool alt) =>
        Math.Max(15f, 18f * size) + (alt ? 5f * size * progress : 0);

    public static float StrokeGap(float original, int offset) => Math.Max(3f, original + offset);

    public static int VisualGroup(int k) =>
        k switch
        {
            1 or 2 or 4 => 1,
            3 => 2,
            5 => 3,
            6 => 4,
            7 => 5,
            8 => 6,
            _ => 0,
        };

    // Inner edge, independent of fill level. The input uses Unity's bottom-up texture order.
    public static void OutlineMask(byte[] alpha, int w, int h, int r, Span<byte> rgba)
    {
        if (w <= 0 || h <= 0 || alpha.Length < (long)w * h || rgba.Length != 4L * w * h || r < 1)
        {
            throw new ArgumentException("outline dimensions");
        }
        int diag = Math.Max(1, (int)(r * .707f + .5f));
        rgba.Fill(255);
        for (int y = 0, i = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++, i++)
            {
                int a = alpha[i];
                if (a > 0 && x >= r && y >= r && x < w - r && y < h - r)
                {
                    int inner = Math.Min(
                        Math.Min(alpha[i - r], alpha[i + r]),
                        Math.Min(alpha[i - w * r], alpha[i + w * r])
                    );
                    inner = Math.Min(
                        inner,
                        Math.Min(
                            Math.Min(alpha[i - diag * w - diag], alpha[i - diag * w + diag]),
                            Math.Min(alpha[i + diag * w - diag], alpha[i + diag * w + diag])
                        )
                    );
                    a = Math.Max(0, a - inner);
                }
                rgba[i * 4 + 3] = (byte)a;
            }
        }
    }

    public static float MagazineFill(float ratio, bool hollow) => hollow ? ratio : 1f;

    public static int AmmoTier(float ratio) =>
        ratio == 0 ? 2
        : ratio > 0 && ratio <= .33f ? 1
        : 0;

    public static void SmoothMask(byte[] alpha, int w, int h, Span<byte> rgba)
    {
        int count = checked(w * h);
        if (w <= 0 || h <= 0 || alpha.Length < count || rgba.Length != checked(4 * count))
        {
            throw new ArgumentException("mask dimensions");
        }
        rgba.Fill(255);
        for (int i = 0; i < count; i++)
        {
            rgba[i * 4 + 3] = alpha[i];
        }
        for (int row = 1; row < h - 1; row++)
        {
            for (int i = row * w + 1; i < (row + 1) * w - 1; i++)
            {
                int sides = alpha[i - 1] + alpha[i + 1] + alpha[i - w] + alpha[i + w];
                int corners =
                    alpha[i - w - 1] + alpha[i - w + 1] + alpha[i + w - 1] + alpha[i + w + 1];
                rgba[i * 4 + 3] = (byte)((alpha[i] * 12 + sides * 2 + corners + 12) / 24);
            }
        }
    }

    public static float StrokeMotion(int motion, float p) =>
        motion == 1 ? 6 * (1 - p)
        : motion == 2 ? 6 * p
        : 0;

    public static float StrokeLife(int kind, bool alt, bool clear, bool burst, int percent) =>
        MarkerDuration(kind, alt, clear, burst) * (kind >= 6 ? 1f : percent * .01f);

    public static float KillX(float w, int dx, float size) =>
        Math.Clamp(w * .5f + dx, 140 * size, w - 140 * size);

    public static float KillY(float h, int dy, float size, bool compass) =>
        Math.Clamp(h * (718f / 1080) + dy, 46 * size, h - (compass ? 112 : 10) - 36 * size);

    // One atlas for status numbers, independent of Unity's IMGUI text cache.
    public static class Numerals
    {
        public const string Symbols = "0123456789./kg- ";
        public const int Cell = 40,
            Height = 56,
            Width = Cell * 16;

        // Polyline strokes in half-cell units. Negative x starts a new stroke.
        static readonly int[][] strokes =
        {
            new[]
            {
                7,
                0,
                3,
                0,
                1,
                1,
                0,
                3,
                0,
                12,
                1,
                14,
                3,
                15,
                7,
                15,
                9,
                14,
                10,
                12,
                10,
                3,
                9,
                1,
                7,
                0,
            },
            new[] { 1, 4, 6, 0, 6, 15 },
            new[] { 0, 3, 1, 1, 3, 0, 7, 0, 9, 1, 10, 3, 10, 5, 9, 7, 0, 15, 10, 15 },
            new[]
            {
                0,
                1,
                2,
                0,
                7,
                0,
                9,
                1,
                10,
                3,
                10,
                5,
                9,
                6,
                7,
                7,
                4,
                7,
                -1,
                0,
                7,
                7,
                9,
                8,
                10,
                10,
                10,
                12,
                9,
                14,
                7,
                15,
                2,
                15,
                0,
                14,
            },
            new[] { 6, 0, 0, 10, 0, 11, 11, 11, -1, 0, 8, 6, 8, 15 },
            new[]
            {
                10,
                0,
                1,
                0,
                0,
                7,
                3,
                6,
                7,
                6,
                9,
                7,
                10,
                9,
                10,
                12,
                9,
                14,
                7,
                15,
                2,
                15,
                0,
                14,
            },
            new[]
            {
                8,
                0,
                5,
                0,
                2,
                2,
                0,
                6,
                0,
                12,
                1,
                14,
                3,
                15,
                7,
                15,
                9,
                14,
                10,
                12,
                10,
                9,
                9,
                7,
                7,
                6,
                4,
                6,
                0,
                8,
            },
            new[] { 0, 0, 10, 0, 4, 15 },
            new[]
            {
                3,
                7,
                1,
                6,
                0,
                4,
                0,
                3,
                1,
                1,
                3,
                0,
                7,
                0,
                9,
                1,
                10,
                3,
                10,
                4,
                9,
                6,
                7,
                7,
                3,
                7,
                1,
                8,
                0,
                10,
                0,
                12,
                1,
                14,
                3,
                15,
                7,
                15,
                9,
                14,
                10,
                12,
                10,
                10,
                9,
                8,
                7,
                7,
            },
            new[]
            {
                2,
                15,
                5,
                15,
                8,
                13,
                10,
                9,
                10,
                3,
                9,
                1,
                7,
                0,
                3,
                0,
                1,
                1,
                0,
                3,
                0,
                6,
                1,
                8,
                3,
                9,
                6,
                9,
                10,
                7,
            },
            new[] { 0, 14, 0, 15 },
            new[] { 7, -1, 0, 16 },
            new[] { 0, 0, 0, 15, -1, 0, 9, 5, 0, 12, -1, 0, 4, 9, 9, 15 },
            new[]
            {
                9,
                5,
                9,
                17,
                8,
                19,
                6,
                20,
                1,
                20,
                -1,
                0,
                9,
                7,
                6,
                5,
                3,
                5,
                1,
                6,
                0,
                8,
                0,
                12,
                1,
                14,
                3,
                15,
                6,
                15,
                9,
                13,
            },
            new[] { 0, 8, 8, 8 },
        };

        public static float Step(char c) =>
            c switch
            {
                '.' => .25f,
                ' ' => .23f,
                '/' => .49f,
                _ => .61f,
            };

        public static byte[] Bake()
        {
            var alpha = new byte[Width * Height * 2];
            for (int row = 0; row < 2; row++)
            {
                for (int i = 0; i < strokes.Length; i++)
                {
                    var s = strokes[i];
                    float radius = row == 0 ? 1.85f : 3.4f;
                    for (int j = 2; j < s.Length; j += 2)
                    {
                        if (s[j - 2] < 0 || s[j] < 0)
                        {
                            continue;
                        }
                        int x0 = 7 + s[j - 2] * 2,
                            y0 = 7 + s[j - 1] * 2,
                            dx = s[j] * 2 + 7 - x0,
                            dy = s[j + 1] * 2 + 7 - y0;
                        for (int y = y0 + Math.Min(0, dy) - 4; y <= y0 + Math.Max(0, dy) + 4; y++)
                        {
                            for (
                                int x = x0 + Math.Min(0, dx) - 4;
                                x <= x0 + Math.Max(0, dx) + 4;
                                x++
                            )
                            {
                                float t = Math.Clamp(
                                    ((x - x0) * dx + (y - y0) * dy) / (float)(dx * dx + dy * dy),
                                    0,
                                    1
                                );
                                float u = x - x0 - t * dx,
                                    v = y - y0 - t * dy;
                                int k = (Height - 1 - y + row * Height) * Width + i * Cell + x;
                                alpha[k] = Math.Max(
                                    alpha[k],
                                    (byte)(
                                        255
                                        * Math.Clamp(radius + .5f - MathF.Sqrt(u * u + v * v), 0, 1)
                                    )
                                );
                            }
                        }
                    }
                }
            }
            return alpha;
        }
    }

    public static int Bearing(int degrees) => ((degrees % 360) + 360) % 360;

    static readonly string[] degreesText = new string[360],
        counts = new string[512],
        padded = new string[10];

    public static string Heading(int value)
    {
        int i = Bearing(value);
        return degreesText[i] ??= i.ToString("000") + "°";
    }

    public static string CountText(int value, bool pad = false)
    {
        if ((uint)value >= counts.Length)
        {
            return value.ToString();
        }
        if (pad && value < 10)
        {
            return padded[value] ??= value.ToString("00");
        }
        return counts[value] ??= value.ToString();
    }

    public const float ChainWindow = 2.02f;
    public const int DefaultBannerTenths = 12;
    public const int MinBannerTenths = 5, MaxBannerTenths = 30;
    public const float BannerFade = .20f;

    public static int Chain(int prior, float gap) => gap >= 0 && gap < ChainWindow ? prior + 1 : 1;

    public static (float x, float y, float alpha) BannerFrame(float age, float lifetime)
    {
        float enter = Open(age / .105f);
        return (
            (.84f + .16f * enter) * Open((lifetime - age) / BannerFade),
            (.8f + .2f * enter) * Open((lifetime - age) / BannerFade),
            (.78f + .22f * enter) * Math.Clamp((lifetime - age) / BannerFade, 0, 1)
        );
    }

    public static float Open(float v)
    {
        float t = 1 - Math.Clamp(v, 0f, 1f);
        return 1 - t * t * t;
    }

    public static bool Skull(float x, float y)
    {
        x = Math.Abs(x);
        if (y < -15 || y > 14)
        {
            return false;
        }
        if (y < -6)
        {
            float t = MathF.Sqrt((y + 15) / 9);
            if (x > 26 * t - 12 * t * t)
            {
                return false;
            }
        }
        else if (y > 7)
        {
            if (x > 7 - (y - 7) / 7 || y >= 10 && x > 1 && x < 3)
            {
                return false;
            }
        }
        else if (y > 6)
        {
            if (x > 11 - 4 * (y - 6))
            {
                return false;
            }
        }
        else if (x > 14 - Math.Max(0, y - 1) * .6f)
        {
            return false;
        }
        if (y >= 2 && y <= 7 && x < .4f * (y - 2))
        {
            return false;
        }
        if (
            y >= -4
            && y <= 3
            && x >= (y < -1 ? 3 + (-1 - y) * 8 / 3 : 3 + (y + 1) / 4)
            && x <= 11 - Math.Max(0, y - 1)
        )
        {
            return false;
        }
        return true;
    }

    public const float PreviewGap = .79f;
    public const float BurstGap = .095f;

    public static int PreviewKind(int sample, int step) =>
        sample == 10 ? 0
        : sample == 9 ? (step == 1 ? 7 : 6)
        : sample;

    public static int PreviewStep(int sample, float elapsed) =>
        sample == 10 ? Math.Clamp((int)(elapsed / BurstGap), 0, 7)
        : sample == 9 ? Math.Clamp((int)(elapsed / PreviewGap), 0, 2)
        : 0;

    public static int Cue(int kind) =>
        kind >= 6 ? 3
        : kind == 3 ? 2
        : kind == 5 ? 1
        : 0;

    // Exponential tracking during recoil only. Ease back to direct projection after recovery.
    public static float ReticleFollowWeight(float age, float elapsed)
    {
        if (!(age >= 0 && age < .27f && elapsed >= 0 && elapsed < .1f))
        {
            return 1;
        }
        float timeConstant = .026f + .02f * EaseTurn(age / .08f);
        return 1 - MathF.Exp(-elapsed / timeConstant) * (1 - EaseTurn((age - .16f) / .11f));
    }

    public static string FactionLabel(bool isPmc, string key, string label)
    {
        if (string.IsNullOrWhiteSpace(label) || key == label || label.Contains('/'))
        {
            return isPmc ? "PMC" : "Scav";
        }
        return label;
    }

    public static bool ProjectReticle(
        float viewportX,
        float viewportY,
        float depth,
        float width,
        float height,
        out float x,
        out float y
    )
    {
        x = y = 0;
        if (
            !(
                depth > 0
                && float.IsFinite(depth)
                && viewportX > 0
                && viewportX < 1
                && viewportY > 0
                && viewportY < 1
            )
        )
        {
            return false;
        }
        x = viewportX * width;
        y = (1 - viewportY) * height;
        return true;
    }

    public static bool VisibleRate(int id, int value, int cap, float rate) =>
        float.IsFinite(rate)
        && Math.Abs(rate) >= .005f
        && (rate < 0 ? value > 0 : id == 0 || value < cap);

    public static float HintLift(float x,float w,float top,float bottom,float left,float right,float y0,float y1) =>
        x+w<=left || x>=right || top>=y1 || bottom<=y0-12 ? 0 : Math.Min(top, bottom-y0+20);

    public static float AvoidVital(float x,float width,float top,float bottom,float left,float right,float y0,float y1,float screen)
    {
        if(bottom<=y0 || top>=y1 || x+width<=left || x>=right || right+10+width>screen)return x;
        return right+10;
    }

    public static int LimbInk(float ratio) =>
        ratio<=0?0x000000:ratio<=.20f?0xff4740:ratio<=.55f?0xff9036:ratio<1?0xffdf82:0xe1e8ed;

    // A gap between fractional damage ticks does not imply a new impact.
    public static bool StartLimbFlash(float loss,float age) =>
        age>=.64f && loss>=1f;

    public static float LimbFlash(float elapsed)
    {
        if(elapsed<0 || elapsed>=.64f)return 0;
        return (float)Math.Max(0,1-Math.Abs(elapsed% .32f-.105f)/.105f);
    }
    public static float CarePulse(float elapsed) =>
        .55f-.35f*(float)Math.Cos(2*Math.PI*elapsed/1.5);

    public static bool DestroyedLimb(bool destroyed,float current,float max) =>
        destroyed || (max>0 && current<=0);

    // Each native body sprite is a single limb. Fill between its two bright contour edges.
    public static void SolidLimb(byte[] alpha,int w,int h)
    {
        int peak=0;
        for(int p=0;p<w*h;p++)peak=Math.Max(peak,(int)alpha[p]);
        int threshold=Math.Max(8,peak*2/5);
        for(int y=0;y<h;y++){
            int lo=y*w,hi=lo+w-1;
            while(lo<=hi && alpha[lo]<threshold)alpha[lo++]=0;
            while(hi>=lo && alpha[hi]<threshold)alpha[hi--]=0;
            for(int k=lo;k<=hi;k++)alpha[k]=255;
        }
    }
    public static string CompactRate(float rate) =>
        rate.ToString(Math.Abs(rate)>=100?"+0;-0":Math.Abs(rate)>=10?"+0.0;-0.0":"+0.00;-0.00",
            System.Globalization.CultureInfo.InvariantCulture);

    public static float PoseMark(float height,bool prone) =>
        prone?1f:(1f-Math.Max(0f,Math.Min(1f,height)))*6f/7f;
    public static float StaminaCell(float fraction,int index) =>
        Math.Max(0f,Math.Min(1f,fraction*16-index));

    public static int EffectColumns(float width) => Math.Max(1, Math.Min(5,(int)((width+5)/25)));
    public static int StatusIndex(string name) =>
        name switch
        {
            "HeavyBleeding" => 0,
            "LightBleeding" or "Bleeding" => 1,
            "Intoxication" or "LethalIntoxication" => 2,
            "Fracture" => 3,
            "Dehydration" => 4,
            "Exhaustion" => 5,
            "Pain" or "MusclePain" or "SevereMusclePain" or "MildMusclePain" => 6,
            "Tremor" => 7,
            "Contusion" => 8,
            "PainKiller" or "PerkPainKillerEffect" => 9,
            "Regeneration"
            or "FullHealthRegenerationEffect"
            or "PerkHealthRegenerationEffect"
            or "ScavRegeneration" => 10,
            "Stimulator" => 11,
            _ => -1,
        };

    public static float Offset(float heading, float target) =>
        ((target - heading) % 360 + 540) % 360 - 180;

    public static int FeedbackMask(
        bool hits,
        bool audio,
        bool compass,
        bool markers,
        bool health,
        bool damage
    )
    {
        bool events = hits || audio;
        return (events ? 1 : 0)
            | (events || compass || health || damage ? 2 : 0)
            | (compass && markers ? 4 : 0);
    }

    public static float RangeFade(float alpha, bool usingRange, float delta) =>
        Math.Clamp(alpha + Math.Max(0, delta) * (usingRange ? 1f / .16f : -1f / .24f), 0f, 1f);

    // Ignore fragment indices: one round can hit several body colliders.
    public static bool NewImpact(
        System.Collections.Generic.HashSet<string> rounds,
        string ammoId,
        int frame,
        int fireIndex
    )
    {
        if (rounds.Count >= 1024)
            rounds.Clear();
        return rounds.Add(string.IsNullOrEmpty(ammoId) ? "#" + frame + "/" + fireIndex : ammoId);
    }

    public static bool ShowShot(
        string local,
        string shooter,
        bool ai,
        bool self,
        bool bullet,
        bool result,
        bool observedAi = false
    ) =>
        !string.IsNullOrEmpty(local)
        && local == shooter
        && (ai || observedAi)
        && !self
        && bullet
        && result;

    public static bool Squad(string mine, string other, bool ai, bool self) =>
        !ai && !self && !string.IsNullOrWhiteSpace(mine) && mine != "0" && mine == other;

    public const int DefaultScale = 85;

    public static (float x, float y, float scale) SquadLayout(float left, float height) =>
        (Math.Max(0, left - 8.75f), Math.Max(193.5f, height * 344 / 1440), .85f);

    public static float PreviewTrackX(float origin, float height, int line, int lines) =>
        origin + .3f * height * (1 - (line + .5f) / lines);

    public static (float top, float row, float gap) VitalLayout(
        float top,
        float bottom,
        float screen,
        float margin,
        float offset
    )
    {
        if (
            !(top > screen * .45f && bottom <= screen && bottom - top >= 117 && bottom - top <= 198)
        )
        {
            top = screen - 184;
            bottom = screen - 30;
        }
        float height = bottom - top,
            gap = height * .036f;
        return (
            Math.Clamp(top + (18 - margin) + offset, 0, screen - height),
            (height - gap * 3) / 4,
            gap
        );
    }

    // One independent timeline per bar. Reading twice in one frame is idempotent.
    public struct VitalMotion
    {
        int maximum;
        float last,
            start,
            from,
            target,
            duration,
            trail,
            hitAt;

        static float Ease(float t)
        {
            t = Math.Clamp(t, 0, 1);
            return t * t * (3 - 2 * t);
        }

        float Level(float time) =>
            duration <= 0 ? target : from + (target - from) * Ease((time - start) / duration);

        float Damage(float time, float level) =>
            Math.Max(0, trail - level) * (1 - Ease((time - hitAt - .14f) / .46f));

        public (float fill, float glow, float loss) Sample(
            int value,
            int limit,
            bool health,
            float time
        )
        {
            float next = Ratio(value, limit);
            if (maximum != limit || limit <= 0 || time < last || time - last > 1f)
            {
                maximum = limit;
                last = start = time;
                target = from = next;
                trail = duration = 0;
                return (next, 0, 0);
            }
            last = time;
            float level = Level(time);
            if (next != target)
            {
                bool down = next < target;
                if (health && down)
                {
                    trail = Math.Max(level + Damage(time, level), target);
                    hitAt = time;
                    level = next;
                    duration = 0;
                }
                else
                {
                    // Do not continue moving up if a recovery is interrupted by consumption.
                    if (down)
                    {
                        level = Math.Max(level, next);
                    }
                    duration = down ? .32f : .7f;
                }
                start = time;
                from = level;
                target = next;
            }
            float glow =
                target > from ? (level - from) * (1 - Ease((time - start - .4f) / .3f)) : 0;
            return (level, glow, health ? Damage(time, level) : 0);
        }
    }

    // Only automatic edge anchors move. Manual positions use the full screen.
    public const float DialFactor = 378f * 1440f / (1672f * 540f);
    public static float DisplayScale(float w,float h) => Math.Min(w/1440f,h/810f);
    public static float FitScale(float w,float h,float boxW,float boxH) => Math.Min(boxW/w,boxH/h);
    public static float KeepInside(float start,float size,float span) =>
        Math.Clamp(start,-span/2,span/2-size);

    public static float ClearBottomPanel(float x, float y, float w, float h,
        float px, float py, float pw, float ph, float padding)
    {
        if (x+w <= px || px+pw <= x || y+h+padding <= py || py+ph <= y)
            return y;
        return Math.Max(0, py-h-padding);
    }

    public static float SafeClamp(float x,float width,float size,float left,float right) =>
        Math.Clamp(x,left,Math.Max(left,width-size-right));

    public static int AutoInset(float width, float height)
    {
        if (height <= 0 || width <= height * (16f / 9f))
            return 0;
        // Ease from 50% at 3440:1440 to 25% at 5120:1440.
        float blend = Math.Clamp((width / height * 1440f - 3440) / 1680f, 0, 1);
        return (int)Math.Round(50 - 25 * blend);
    }

    public static float WideInset(float width, float height, int percent) =>
        Math.Max(0, width - height * (16f / 9f)) * .5f * (Math.Clamp(percent, 0, 100) / 100f);

    public static int EncodeAxis(float pos, float available) =>
        available <= 0 ? 0 : (int)Math.Round(Math.Clamp(pos / available, 0, 1) * 10000);

    public static float DecodeAxis(int anchor, float available, float fallback) =>
        Math.Max(0, anchor < 0 ? Math.Min(available, fallback) : available * (anchor / 10000f));

    public static int WeightCuts(
        float[] result,
        float max,
        float baseStart,
        float sprintStart,
        float sprintEnd,
        float walkStart,
        float walkEnd,
        float slowStart,
        float slowEnd
    )
    {
        if (!float.IsFinite(max) || max <= 0)
        {
            return 0;
        }
        int n = 0;
        void Add(float kg)
        {
            if (!float.IsFinite(kg) || kg <= 0 || kg >= max)
            {
                return;
            }
            int j = n;
            while (j > 0 && result[j - 1] > kg)
            {
                result[j] = result[j - 1];
                j--;
            }
            result[j] = kg;
            n++;
        }
        Add(baseStart);
        Add(sprintStart);
        Add(sprintEnd);
        Add(walkStart);
        Add(walkEnd);
        Add(slowStart);
        Add(slowEnd);
        int count = 0;
        for (int i = 0; i < n; i++)
        {
            float v = result[i] / max;
            if (v >= .018f && v <= .982f && (count == 0 || v - result[count - 1] >= .018f))
            {
                result[count++] = v;
            }
        }
        return count;
    }

    public static float Ratio(int current, int max) =>
        max <= 0 ? 0 : Math.Clamp((float)current / max, 0, 1);
}
