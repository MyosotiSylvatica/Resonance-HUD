using System;
using UnityEngine;

namespace ResonanceHUD;

public readonly struct HudFrame
{
    public readonly float Width, Height, Opacity, Scale;
    public readonly bool Preview, Editing, Retro;
    public readonly int Theme, Normal, Critical;
    public readonly Vector2 Anchor, Origin;
    public readonly Font Font;

    internal HudFrame(float w, float h, float alpha, bool preview, bool edit, Vector2 anchor, Vector3 layout)
    {
        Width = w;
        Height = h;
        Opacity = Mathf.Clamp01(alpha);
        Preview = preview;
        Editing = edit;
        Anchor = anchor;
        Origin = new Vector2(Mathf.Clamp(anchor.x + layout.x, 0, w), Mathf.Clamp(anchor.y + layout.y, 0, h));
        Scale = layout.z;
        Theme = Plugin.ExtensionTheme;
        Retro = Theme >= 0;
        Normal = Plugin.Tint(Shade.Gun, 0xeeeadd);
        Critical = Plugin.Tint(Shade.Critical, 0xff594b);
        Font = Plugin.Typeface(0);
    }
}

// Main thread only. The owner holds the lease until unload.
public static class HudHost
{
    public const int ApiVersion = 1;
    static Lease current;
    internal static bool CombatEnabled { get; private set; }
    public static void EnableCombat(IDisposable lease, bool enabled)
    {
        if (current == null || !ReferenceEquals(current, lease))
            throw new InvalidOperationException("Inactive extension");
        CombatEnabled = enabled;
    }

    public static int Raid => Hud.RaidSerial;
    public static bool InRange => Hud.ExtensionRange;
    public static float LastBullet => Hud.LastBullet;
    public static float LastArmorBreak => Hud.LastArmorBreak;
    internal static bool Registered => current != null;
    internal static string Title => current?.Title;

    public static IDisposable Register(int version, string title, Action<Rect> settings,
        Func<HudFrame, Rect> draw, Func<Vector3> layout, Action<Vector3> saveLayout,
        Action<bool> visibility)
    {
        if (version != ApiVersion)
            throw new NotSupportedException("Unsupported HUD host API version");
        if (current != null)
            throw new InvalidOperationException("HUD extension already registered");
        if (string.IsNullOrWhiteSpace(title) || settings == null || draw == null ||
            layout == null || saveLayout == null || visibility == null)
            throw new ArgumentException("Missing HUD extension metadata or callbacks");
        return current = new Lease
        {
            Title = title, Settings = settings, Draw = draw, Layout = layout,
            Save = saveLayout, Visibility = visibility
        };
    }

    sealed class Lease : IDisposable
    {
        internal string Title;
        internal Action<Rect> Settings;
        internal Func<HudFrame, Rect> Draw;
        internal Func<Vector3> Layout;
        internal Action<Vector3> Save;
        internal Action<bool> Visibility;
        internal bool Visible, Dragging;
        internal Rect Bounds;
        internal Vector2 Start;
        internal Vector3 Initial, Draft;

        public void Dispose()
        {
            if (current != this)
                return;
            CombatEnabled = false;
            current = null;
            if (Visible)
            {
                try { Visibility(false); }
                catch (Exception e) { Plugin.Warn(e); }
            }
        }
    }

    internal static void Shutdown() => current?.Dispose();

    internal static void SetVisible(bool show)
    {
        var owner = current;
        if (owner == null || owner.Visible == show)
            return;
        owner.Visible = show;
        try { owner.Visibility(show); }
        catch (Exception e) { owner.Dispose(); Plugin.Warn(e); }
    }

    internal static void Paint(float w, float h, float alpha, bool preview, bool edit,
        Vector2 anchor, Rect? settings = null)
    {
        var owner = current;
        if (owner == null || (!preview && !owner.Visible))
            return;
        var matrix = GUI.matrix;
        var color = GUI.color;
        var content = GUI.contentColor;
        var background = GUI.backgroundColor;
        bool enabled = GUI.enabled;
        try
        {
            GUI.color = Color.white;
            if (settings.HasValue)
            {
                owner.Settings(settings.Value);
                return;
            }
            if (!edit)
                owner.Dragging = false;
            Vector3 layout = owner.Dragging ? owner.Draft : owner.Layout();
            layout.z = Mathf.Clamp(layout.z, .5f, 2f);
            var bounds = owner.Draw(new HudFrame(w, h, alpha, preview, edit, anchor, layout));
            if (edit)
                owner.Bounds = bounds;
        }
        catch (Exception e) { owner.Dispose(); Plugin.Warn(e); }
        finally
        {
            GUI.matrix = matrix;
            GUI.color = color;
            GUI.enabled = enabled;
            GUI.contentColor = content;
            GUI.backgroundColor = background;
        }
    }

    internal static void Edit(Rect stage, Vector2 pointer, float k)
    {
        var owner = current;
        if (owner == null || !GUI.enabled || k <= 0)
            return;
        var e = Event.current;
        var p = (pointer - stage.position) / k;
        try
        {
            if (owner.Dragging && (e.type == EventType.MouseDrag || e.type == EventType.MouseUp))
            {
                var delta = p - owner.Start;
                owner.Draft = owner.Initial + new Vector3(delta.x, delta.y, 0);
                if (e.type == EventType.MouseUp)
                {
                    owner.Dragging = false;
                    owner.Save(owner.Draft);
                }
                e.Use();
            }
            else if (stage.Contains(pointer) && owner.Bounds.Contains(p))
            {
                if (e.type == EventType.MouseDown && e.button == 0)
                {
                    owner.Start = p;
                    owner.Initial = owner.Draft = owner.Layout();
                    owner.Dragging = true;
                    e.Use();
                }
                else if (e.type == EventType.ScrollWheel)
                {
                    var v = owner.Layout();
                    v.z = Mathf.Clamp(v.z - Mathf.Sign(e.delta.y) * .05f, .5f, 2f);
                    owner.Save(v);
                    e.Use();
                }
            }
        }
        catch (Exception ex) { owner.Dispose(); Plugin.Warn(ex); }
    }
}

public sealed partial class Plugin
{
    internal static int ExtensionTheme => Retro ? retroHue.Value : -1;
}

static partial class Hud
{
    internal static int RaidSerial;
    internal static bool ExtensionRange => inRange;
    internal static float LastBullet = -100, LastArmorBreak = -100;
    static RectTransform stanceTicks;
    static Vector2 liveAnchor, previewAnchor;

    internal static bool ExtensionVisible =>
        HasPlayer && me && !Cursor.visible && Plugin.mode.Value != HudMode.Vanilla
        && !Plugin.NeedsGui && me.gameObject.activeInHierarchy
        && me.HealthController?.IsAlive == true && rangeAlpha > 0;

    static void UpdateAnchor(float height, float scale, bool demo)
    {
        float x = 22, top = height - 184;
        if (stance && stance.gameObject.activeInHierarchy)
        {
            var ticks = stanceTicks ? stanceTicks : stance;
            var head = stanceHead ? stanceHead : stance;
            x = ticks.TransformPoint(new Vector3(ticks.rect.xMin, 0, 0)).x / scale;
            top = height - head.TransformPoint(new Vector3(0, head.rect.yMax, 0)).y / scale;
        }
        var anchor = new Vector2(Mathf.Clamp(x, 0, 1440), Mathf.Max(0, top - 10));
        if(CustomStance) DrawStanceReplacement(ref anchor,height,scale,demo);
        if (demo)
            previewAnchor = DrawEffectStack(anchor,demo);
        else
            liveAnchor = DrawEffectStack(anchor,demo);
    }

    internal static void PaintExtension()
    {
        if (!ExtensionVisible)
            return;
        var saved = GUI.matrix;
        try
        {
            float k = Scale;
            if (k <= 0)
                return;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(k, k, 1));
            HudHost.Paint(Screen.width / k, Screen.height / k, rangeAlpha, false, false, liveAnchor);
        }
        finally { GUI.matrix = saved; }
    }

    internal static void PreviewExtension(float w, float h, bool edit) =>
        HudHost.Paint(w, h, 1, true, edit, previewAnchor);
}
