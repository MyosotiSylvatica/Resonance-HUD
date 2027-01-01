// The overlay reuses mesh and label nodes by draw order. A failed frame falls back to IMGUI.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Text = UnityEngine.UI.Text;

namespace ResonanceHUD;

static partial class Hud
{
    static bool failedOverlay;
    static bool? reported;

    internal static void OverlayTick()
    {
        try
        {
            bool requested = Plugin.overlayTest.Value;
            if (!requested)
            {
                failedOverlay = false;
            }
            if (reported != requested)
            {
                reported = requested;
                Debug.Log(
                    "[Resonance HUD] Full AB "
                        + (requested ? "Overlay" : "IMGUI")
                        + " outline=Repaint frame="
                        + Time.frameCount
                );
            }
            if (
                !requested
                || failedOverlay
                || !BattleUI.Ready
                || !HasVisuals
                || !me
                || Cursor.visible
                || Plugin.mode.Value == HudMode.Vanilla
                || !me.gameObject.activeInHierarchy
                || me.HealthController?.IsAlive != true
                || Screen.width < 1
                || Screen.height < 1
            )
            {
                BattleUI.HideOverlay();
                return;
            }
            BattleUI.BeginOverlayFrame();
            BattleUI.SceneOpacity = rangeAlpha;
            try
            {
                DrawCombat();
            }
            finally
            {
                BattleUI.SceneOpacity = 1;
            }
            BattleUI.FinishOverlayFrame();
        }
        catch (Exception ex)
        {
            failedOverlay = true;
            BattleUI.ReleaseOverlay();
            Debug.LogWarning("[Resonance HUD] Full AB fallback IMGUI " + ex);
        }
    }
}

// Same HUD layout, two submitters. Keep IMGUI input, preview and settings outside the battle canvas.
static class BattleUI
{
    internal static bool Active,
        Live;
    static Matrix4x4 transform;
    static Color tint;
    static GUIStyle template;
    internal static bool Ready => template != null;
    internal static GUIStyle Template => Active ? template : GUI.skin.label;

    internal static void InitializeGuiTemplate()
    {
        if (template == null)
        {
            template = new GUIStyle(GUI.skin.label);
        }
    }

    internal static Matrix4x4 matrix
    {
        get => Active ? transform : GUI.matrix;
        set
        {
            if (Active)
            {
                transform = value;
            }
            else
            {
                GUI.matrix = value;
            }
        }
    }
    internal static float SceneOpacity = 1;
    internal static float PanelOpacity = 1f;
    static Color panelColor;
    internal static Color color
    {
        get =>
            PanelOpacity < 1 || SceneOpacity < 1 ? panelColor
            : Active ? tint
            : GUI.color;
        set
        {
            panelColor = value;
            value.a *= PanelOpacity * SceneOpacity;
            if (Active)
            {
                tint = value;
            }
            else
            {
                GUI.color = value;
            }
        }
    }

    internal static void RotateAroundPivot(float angle, Vector2 pivot)
    {
        if (!Active)
        {
            GUIUtility.RotateAroundPivot(angle, pivot);
            return;
        }
        var p = new Vector3(pivot.x, pivot.y, 0);
        transform =
            transform
            * Matrix4x4.TRS(p, Quaternion.Euler(0, 0, angle), Vector3.one)
            * Matrix4x4.Translate(-p);
    }

    static readonly Stack<(Matrix4x4, Rect)> groups = new();
    static Rect clip;

    static Rect Bounds(Rect r)
    {
        var a = transform.MultiplyPoint3x4(new Vector3(r.x, r.y, 0));
        var b = transform.MultiplyPoint3x4(new Vector3(r.xMax, r.yMax, 0));
        return Rect.MinMaxRect(
            Math.Min(a.x, b.x),
            Math.Min(a.y, b.y),
            Math.Max(a.x, b.x),
            Math.Max(a.y, b.y)
        );
    }

    internal static void BeginGroup(Rect r)
    {
        if (!Active)
        {
            GUI.BeginGroup(r);
            return;
        }
        groups.Push((transform, clip));
        var b = Bounds(r);
        clip = Rect.MinMaxRect(
            Math.Max(clip.x, b.x),
            Math.Max(clip.y, b.y),
            Math.Min(clip.xMax, b.xMax),
            Math.Min(clip.yMax, b.yMax)
        );
        transform = transform * Matrix4x4.Translate(new Vector3(r.x, r.y, 0));
    }

    internal static void EndGroup()
    {
        if (!Active)
        {
            GUI.EndGroup();
            return;
        }
        (transform, clip) = groups.Pop();
    }

    static GameObject root;
    static RectTransform parent;
    static Font fallback;
    static Material material;
    static VertexHelper vertices;
    static int height;
    static int order;
    static readonly List<Node> sequence = new();
    static bool sorting;

    sealed class Node
    {
        internal RectTransform rt;
        internal CanvasRenderer cr;
        internal Text label;
        internal Mesh mesh;
        internal Rect rect,
            uv,
            cut;
        internal Color ink;
        internal Matrix4x4 matrix;
        internal Texture texture;
        internal Font font;
        internal string value;
        internal int size;
        internal FontStyle style;
        internal TextAnchor align;
        internal bool valid,
            clipped;

        internal Node(bool text)
        {
            var go = new GameObject(text ? "HUD text" : "HUD quad");
            rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = Vector2.zero;
            cr = go.AddComponent<CanvasRenderer>();
            if (text)
            {
                label = go.AddComponent<Text>();
                label.raycastTarget = false;
                label.maskable = false;
                label.supportRichText = false;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;
            }
            else
            {
                mesh = new Mesh();
                mesh.MarkDynamic();
                rt.sizeDelta = new Vector2(Screen.width, height);
            }
        }

        internal void Cut(bool enabled, Rect area)
        {
            if (enabled)
            {
                if (!clipped || cut != area)
                {
                    cr.EnableRectClipping(
                        new Rect(
                            area.x - Screen.width * .5f,
                            height * .5f - area.yMax,
                            area.width,
                            area.height
                        )
                    );
                    cut = area;
                }
            }
            else if (clipped)
            {
                cr.DisableRectClipping();
            }
            clipped = enabled;
        }

        internal void Quad(Rect r, Texture tex, Rect coords, Color c, Matrix4x4 m)
        {
            if (!valid || !ReferenceEquals(texture, tex))
            {
                cr.materialCount = 1;
                cr.SetMaterial(material, 0);
                cr.SetTexture(tex);
                texture = tex;
            }
            if (valid && r == rect && uv == coords && c == ink && matrix == m)
            {
                return;
            }
            vertices.Clear();
            void Corner(float x, float y, float u, float v)
            {
                var p = m.MultiplyPoint3x4(new Vector3(x, y, 0));
                p.y = -p.y;
                vertices.AddVert(p, (Color32)c, new Vector2(u, v));
            }
            Corner(r.x, r.yMax, coords.x, coords.y);
            Corner(r.x, r.y, coords.x, coords.yMax);
            Corner(r.xMax, r.y, coords.xMax, coords.yMax);
            Corner(r.xMax, r.yMax, coords.xMax, coords.y);
            vertices.AddTriangle(0, 1, 2);
            vertices.AddTriangle(2, 3, 0);
            vertices.FillMesh(mesh);
            cr.SetMesh(mesh);
            valid = true;
            rect = r;
            uv = coords;
            ink = c;
            matrix = m;
        }
    }

    static readonly List<Node> images = new(),
        labels = new();
    static int ni,
        nt,
        visibleImages,
        visibleLabels;

    static Node AcquireRenderNode(bool text)
    {
        var list = text ? labels : images;
        int index = text ? nt++ : ni++;
        if (index == list.Count)
        {
            list.Add(new Node(text));
        }
        var node = list[index];
        if (index >= (text ? visibleLabels : visibleImages))
        {
            node.rt.gameObject.SetActive(true);
        } // Reuse stable sibling order without a native call per quad.
        int i = order;
        if (i == sequence.Count)
        {
            sequence.Add(node);
            sorting = true;
        }
        else if (sequence[i] != node)
        {
            sequence[i] = node;
            sorting = true;
        }
        if (sorting && node.rt.GetSiblingIndex() != order)
        {
            node.rt.SetSiblingIndex(order);
        }
        order++;
        node.Cut(groups.Count != 0, clip);
        return node;
    }

    // IMGUI clips negative local coordinates before applying the panel transform.
    // Rebase the draw call without changing its destination or the Overlay path.
    static Matrix4x4 RebaseLocal(ref Rect r)
    {
        var saved=GUI.matrix;
        GUI.matrix=saved*Matrix4x4.Translate(new Vector3(r.x-32,r.y-32,0));
        r.x=32;
        r.y=32;
        return saved;
    }

    internal static void DrawTexture(Rect r, Texture t)
    {
        if (!Active)
        {
            if(r.y>=0 && r.x>=0) GUI.DrawTexture(r, t);
            else
            {
                var saved=RebaseLocal(ref r);
                try { GUI.DrawTexture(r, t); }
                finally { GUI.matrix=saved; }
            }
            return;
        }
        DrawTextureWithTexCoords(r, t, new Rect(0, 0, 1, 1));
    }

    internal static void DrawTextureWithTexCoords(Rect r, Texture t, Rect uv)
    {
        if (!Active)
        {
            if(r.y>=0 && r.x>=0) GUI.DrawTextureWithTexCoords(r, t, uv);
            else
            {
                var saved=RebaseLocal(ref r);
                try { GUI.DrawTextureWithTexCoords(r, t, uv); }
                finally { GUI.matrix=saved; }
            }
            return;
        }
        if (
            tint.a <= 0
            || r.width == 0
            || r.height == 0
            || !t
            || clip.width <= 0
            || clip.height <= 0
        )
        {
            return;
        }
        AcquireRenderNode(false).Quad(r, t, uv, tint, transform);
    }

    // Split only labels that need a fallback. Reuse glyph checks and measured runs across frames.
    sealed class FontCoverage
    {
        internal readonly Dictionary<(bool, FontStyle), GUIStyle> parts = new();
        internal readonly Dictionary<char, bool> glyphs = new();
        internal readonly Dictionary<(string, int, FontStyle), TextRun[]> labels = new();
    }

    sealed class TextRun
    {
        internal string value;
        internal GUIStyle style;
        internal float width;
    }

    static readonly Dictionary<Font, FontCoverage> coverage = new();

    internal static void ResetFaceCache() => coverage.Clear();

    internal static void TrackFace(Font font) => coverage[font] = new FontCoverage();

    static bool RenderFallback(Rect box, string value, GUIStyle style)
    {
        if (coverage.Count == 0 || string.IsNullOrEmpty(value) || value.Length > 160)
            return false;
        var font = style.font;
        if (!font || !coverage.TryGetValue(font, out var cache))
            return false;
        bool Supports(char c)
        {
            if (char.IsWhiteSpace(c))
                return true;
            if (!cache.glyphs.TryGetValue(c, out bool exists))
            {
                exists = font.HasCharacter(c);
                if (cache.glyphs.Count < 1024)
                    cache.glyphs[c] = exists;
            }
            return exists;
        }
        var key = (value, style.fontSize, style.fontStyle);
        if (!cache.labels.TryGetValue(key, out var runs))
        {
            bool complete = true;
            foreach (char c in value)
                if (!Supports(c))
                {
                    complete = false;
                    break;
                }
            if (complete)
                runs = Array.Empty<TextRun>();
            else
            {
                var list = new List<TextRun>();
                int left = 0;
                while (left < value.Length)
                {
                    bool primary = Supports(value[left]);
                    int end = left + 1;
                    while (end < value.Length && Supports(value[end]) == primary)
                        end++;
                    var partKey = (primary, style.fontStyle);
                    if (!cache.parts.TryGetValue(partKey, out var part))
                    {
                        part = new GUIStyle(style)
                        {
                            alignment = TextAnchor.MiddleLeft,
                            padding = new RectOffset(0, 0, 0, 0),
                        };
                        if (!primary)
                            part.font = Template.font;
                        cache.parts[partKey] = part;
                    }
                    part.fontSize = style.fontSize;
                    string str = value.Substring(left, end - left);
                    list.Add(
                        new TextRun
                        {
                            value = str,
                            style = part,
                            width = part.CalcSize(new GUIContent(str)).x,
                        }
                    );
                    left = end;
                }
                runs = list.ToArray();
            }
            if (cache.labels.Count >= 256)
                cache.labels.Clear();
            cache.labels[key] = runs;
        }
        if (runs.Length == 0)
            return false;
        float total = 0;
        foreach (var run in runs)
            total += run.width;
        float fitting = Mathf.Min(1, box.width / Mathf.Max(1, total));
        float x = box.x + (box.width - total * fitting) * ((int)style.alignment % 3) * .5f;
        foreach (var run in runs)
        {
            run.style.fontSize = Math.Max(1, (int)(style.fontSize * fitting));
            LabelCore(
                new Rect(x, box.y, run.width * fitting + 1, box.height),
                run.value,
                run.style
            );
            x += run.width * fitting;
        }
        return true;
    }

    internal static void Label(Rect r, GUIContent content, GUIStyle style)
    {
        if (!Active)
        {
            if (RenderFallback(r, content.text, style)) return;
            if(r.y>=0 && r.x>=0) GUI.Label(r, content, style);
            else
            {
                var saved=RebaseLocal(ref r);
                try { GUI.Label(r, content, style); }
                finally { GUI.matrix=saved; }
            }
            return;
        }
        Label(r, content.text, style);
    }

    internal static void Label(Rect r, string value, GUIStyle style)
    {
        if (!RenderFallback(r, value, style))
            LabelCore(r, value, style);
    }

    static void LabelCore(Rect r, string value, GUIStyle style)
    {
        if (!Active)
        {
            if(r.y>=0 && r.x>=0) GUI.Label(r, value, style);
            else
            {
                var saved=RebaseLocal(ref r);
                try { GUI.Label(r, value, style); }
                finally { GUI.matrix=saved; }
            }
            return;
        }
        if (string.IsNullOrEmpty(value) || tint.a <= 0 || clip.width <= 0 || clip.height <= 0)
        {
            return;
        }
        var node = AcquireRenderNode(true);
        var text = node.label;
        float scale = Mathf.Sqrt(transform.m00 * transform.m00 + transform.m10 * transform.m10);
        float sy = Mathf.Sqrt(transform.m01 * transform.m01 + transform.m11 * transform.m11);
        var pos = transform.MultiplyPoint3x4(new Vector3(r.center.x, r.center.y, 0));
        var b = new Rect(pos.x, pos.y, r.width * scale, r.height * sy);
        if (!node.valid || node.rect != b || node.matrix != transform)
        {
            node.rt.pivot = new Vector2(.5f, .5f);
            node.rt.sizeDelta = b.size;
            node.rt.anchoredPosition = new Vector2(pos.x, -pos.y);
            node.rt.localRotation = Quaternion.Euler(
                0,
                0,
                -Mathf.Atan2(transform.m10, transform.m00) * Mathf.Rad2Deg
            );
            node.rect = b;
            node.matrix = transform;
        }
        var face = style.font;
        if (!face)
        {
            face = fallback;
        }
        if (!ReferenceEquals(node.font, face))
        {
            text.font = face;
            node.font = face;
        }
        int size = Math.Max(1, Mathf.RoundToInt(style.fontSize * scale));
        if (node.size != size)
        {
            text.fontSize = size;
            node.size = size;
        }
        var weight = style.fontStyle;
        if (!node.valid || node.style != weight)
        {
            text.fontStyle = weight;
            node.style = weight;
        }
        var align = style.alignment;
        if (!node.valid || node.align != align)
        {
            text.alignment = align;
            node.align = align;
        }
        if (!node.valid || node.ink != tint)
        {
            text.color = tint;
            node.ink = tint;
        }
        if (node.value != value)
        {
            text.text = value;
            node.value = value;
        }
        node.valid = true;
    }

    static int width;

    internal static void BeginOverlayFrame()
    {
        if (!root || width != Screen.width || height != Screen.height)
        {
            ReleaseOverlay();
            width = Screen.width;
            height = Screen.height;
            root = new GameObject("Resonance HUD / Full Overlay");
            parent = root.AddComponent<RectTransform>();
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            fallback = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 24);
            if (!fallback)
            {
                fallback = Font.CreateDynamicFontFromOSFont("Arial", 24);
            }
            if (!fallback)
            {
                throw new InvalidOperationException("No UI font");
            }
            material = Canvas.GetDefaultCanvasMaterial();
            vertices = new VertexHelper();
        }
        if (!Live)
        {
            root.SetActive(true);
        }
        sorting = false;
        order = 0;
        ni = nt = 0;
        groups.Clear();
        clip = new Rect(0, 0, width, height);
        transform = Matrix4x4.identity;
        panelColor = tint = Color.white;
        Active = true;
    }

    static void HideUnusedNodes(List<Node> list, int from, int end)
    {
        for (int i = from; i < end; i++)
        {
            var n = list[i];
            n.Cut(false, default);
            n.rt.gameObject.SetActive(false);
            n.valid = false;
        }
    }

    internal static void FinishOverlayFrame()
    {
        if (groups.Count != 0)
        {
            throw new InvalidOperationException("Unbalanced HUD clip");
        }
        if (sequence.Count > order)
        {
            sequence.RemoveRange(order, sequence.Count - order);
        }
        HideUnusedNodes(images, ni, visibleImages);
        HideUnusedNodes(labels, nt, visibleLabels);
        visibleImages = ni;
        visibleLabels = nt;
        Live = true;
        Active = false;
    }

    internal static void HideOverlay()
    {
        if (Live && root)
        {
            root.SetActive(false);
            foreach (var n in images)
            {
                n.valid = false;
                n.Cut(false, default);
            }
            foreach (var n in labels)
            {
                n.Cut(false, default);
            }
        }
        Live = false;
    }

    internal static void ReleaseOverlay()
    {
        Live = Active = false;
        if (root)
        {
            root.SetActive(false);
            Object.Destroy(root);
        }
        foreach (var n in images)
        {
            if (n.mesh)
            {
                Object.Destroy(n.mesh);
            }
        }
        if (fallback)
        {
            Object.Destroy(fallback);
        }
        vertices?.Dispose();
        vertices = null;
        images.Clear();
        labels.Clear();
        sequence.Clear();
        groups.Clear();
        visibleLabels = visibleImages = 0;
        root = null;
        parent = null;
        fallback = null;
        material = null;
    }
}
