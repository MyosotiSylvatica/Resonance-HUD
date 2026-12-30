// Read health and effects from the local game state. Fika is optional and resolved at runtime.
using System;
using System.Collections.Generic;
using EFT;
using EFT.Ballistics;
using EFT.UI.DragAndDrop;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ResonanceHUD;

using static ResonanceHUD.Plugin;

static partial class Hud
{
    // The native item view owns the sprite and atlas. Never release either.

    // Only the small alpha masks belong to the HUD. At most one new icon per frame.
    static readonly Dictionary<
        (int sprite, int texture, Rect rect, bool faded),
        (Texture2D mask, Texture2D edge, Rect crop, int used)
    > whiteIcons = new();
    static int bakedFrame = -1;
    static bool loggedSilhouette,
        loggedMagazine;
    static float blankRetry;

    static void ReleaseMasks()
    {
        discardIcon = true;
        blankRetry = 0;
        foreach (var value in whiteIcons.Values)
        {
            if (value.mask)
            {
                Object.Destroy(value.mask);
            }
            if (value.edge)
            {
                Object.Destroy(value.edge);
            }
        }
        whiteIcons.Clear();
    }

    static bool Mask(
        Sprite sprite,
        ref Texture2D source,
        ref Rect rect,
        bool mag,
        bool faded,
        out Texture2D edge
    )
    {
        edge = null;
        var key = (sprite.GetInstanceID(), source.GetInstanceID(), rect, faded);
        if (whiteIcons.TryGetValue(key, out var cached) && cached.mask)
        {
            edge = cached.edge;
            whiteIcons[key] = (cached.mask, edge, cached.crop, Time.frameCount);
            source = cached.mask;
            rect = cached.crop;
            return true;
        }
        if (readingIcon || now < blankRetry || bakedFrame == Time.frameCount)
        {
            return false;
        }
        bakedFrame = Time.frameCount;
        RenderTexture temp = null;
        CommandBuffer buffer = null;
        var saved = RenderTexture.active;
        try
        {
            float scale = Math.Min(1f, 560f / Math.Max(rect.width, rect.height));
            int w = Math.Max(1, Mathf.RoundToInt(rect.width * scale)),
                h = Math.Max(1, Mathf.RoundToInt(rect.height * scale));
            temp = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            // EFT strips Graphics.Blit4_Injected. Use the command buffer path for atlas UVs.
            buffer = new CommandBuffer();
            buffer.Blit(
                source,
                new RenderTargetIdentifier(temp),
                new Vector2(rect.width / source.width, rect.height / source.height),
                new Vector2(rect.x / source.width, rect.y / source.height)
            );
            Graphics.ExecuteCommandBuffer(buffer);
            if (!useLegacyRead)
            {
                try
                {
                    if (!SystemInfo.supportsAsyncGPUReadback)
                    {
                        useLegacyRead = true;
                    }
                    else
                    {
                        iconRequest = AsyncGPUReadback.Request(temp, 0, TextureFormat.RGBA32, null);
                    }
                }
                catch (Exception e)
                {
                    LegacyRead(e);
                }
            }
            readMagazine = mag;
            readKey = key;
            readTarget = temp;
            readWidth = w;
            readHeight = h;
            discardIcon = false;
            readingIcon = true;
            temp = null;
        }
        catch (Exception e)
        {
            IconError(e);
            blankRetry = now + 2;
        }
        finally
        {
            RenderTexture.active = saved;
            buffer?.Release();
            if (temp)
            {
                RenderTexture.ReleaseTemporary(temp);
            }
        }
        return false;
    }

    static AsyncGPUReadbackRequest iconRequest;
    static RenderTexture readTarget;
    static (int sprite, int texture, Rect rect, bool faded) readKey;
    static int readWidth,
        readHeight;
    static byte[] readBytes = Array.Empty<byte>(),
        readAlpha = Array.Empty<byte>();
    static bool readingIcon,
        discardIcon,
        readMagazine;
    static bool useLegacyRead;

    static void LegacyRead(Exception ex)
    {
        useLegacyRead = true;
        Debug.LogWarning("[Resonance HUD] using deferred icon readback: " + ex.Message);
    }

    // Only on a cache miss, in the Update following submission, never inside OnBattleUI.
    static void ReadLegacyIcon()
    {
        var saved = RenderTexture.active;
        Texture2D copy = null;
        try
        {
            RenderTexture.active = readTarget;
            copy = new Texture2D(readWidth, readHeight, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, readWidth, readHeight), 0, 0, false);
            Color32[] pixels = copy.GetPixels32();
            if (readAlpha.Length < pixels.Length)
            {
                readAlpha = new byte[pixels.Length];
            }
            for (int i = 0; i < pixels.Length; i++)
            {
                readAlpha[i] = pixels[i].a;
            }
        }
        finally
        {
            RenderTexture.active = saved;
            if (copy)
            {
                Object.Destroy(copy);
            }
        }
    }

    static bool ReadAsyncIcon()
    {
        if (!iconRequest.done)
        {
            return false;
        }
        if (discardIcon)
        {
            return true;
        }
        if (iconRequest.hasError)
        {
            throw new InvalidOperationException("GPU readback failed");
        }
        int count = checked(readWidth * readHeight * 4);
        if (iconRequest.layerDataSize != count)
        {
            throw new InvalidOperationException("unexpected icon format");
        }
        var data = iconRequest.GetDataRaw(0);
        if (data == IntPtr.Zero)
        {
            throw new InvalidOperationException("empty readback");
        }
        if (readBytes.Length < count)
        {
            readBytes = new byte[count];
            readAlpha = new byte[count / 4];
        }
        System.Runtime.InteropServices.Marshal.Copy(data, readBytes, 0, count);
        for (int i = 0; i < count / 4; i++)
        {
            readAlpha[i] = readBytes[i * 4 + 3];
        }
        return true;
    }

    static void FinishIcon()
    {
        if (!readingIcon)
        {
            return;
        }
        bool complete = true;
        try
        {
            if (!useLegacyRead)
            {
                try
                {
                    if (!ReadAsyncIcon())
                    {
                        complete = false;
                        return;
                    }
                }
                catch (Exception e)
                {
                    LegacyRead(e);
                }
            }
            if (discardIcon)
            {
                return;
            }
            if (useLegacyRead)
            {
                ReadLegacyIcon();
            }
            BakeMask(readAlpha, readWidth, readHeight);
        }
        catch (Exception e)
        {
            IconError(e);
            blankRetry = Time.unscaledTime + 2;
        }
        finally
        {
            if (complete)
            {
                readingIcon = false;
                if (readTarget)
                {
                    RenderTexture.ReleaseTemporary(readTarget);
                }
                readTarget = null;
            }
        }
    }

    static Texture2D UploadIcon(int w, int h, Color32[] pixels)
    {
        var result = new Texture2D(w, h, TextureFormat.RGBA32, true);
        try
        {
            result.wrapMode = TextureWrapMode.Clamp;
            result.filterMode = FilterMode.Trilinear;
            result.SetPixels32(pixels);
            result.Apply(true, true);
            return result;
        }
        catch
        {
            Object.Destroy(result);
            throw;
        }
    }

    static void BakeMask(byte[] alpha, int w, int h)
    {
        var key = readKey;
        Texture2D mask = null,
            edge = null;
        try
        {
            if (
                !HudRules.InkBounds(
                    alpha,
                    w,
                    h,
                    out int x,
                    out int y,
                    out int width,
                    out int height
                )
            )
            {
                blankRetry = now + 1;
                return;
            }
            var pixels = new Color32[w * h];
            HudRules.SmoothMask(
                alpha,
                w,
                h,
                System.Runtime.InteropServices.MemoryMarshal.AsBytes(pixels.AsSpan())
            );
            if (key.faded)
            {
                HudRules.FadeReserve(
                    System.Runtime.InteropServices.MemoryMarshal.AsBytes(pixels.AsSpan()),
                    w,
                    x,
                    width
                );
            }
            mask = UploadIcon(w, h, pixels);
            if (readMagazine)
            {
                int radius = Math.Max(1, (int)(Math.Max(width, height) * .05f + .5f));
                HudRules.OutlineMask(
                    alpha,
                    w,
                    h,
                    radius,
                    System.Runtime.InteropServices.MemoryMarshal.AsBytes(pixels.AsSpan())
                );
                if (key.faded)
                {
                    HudRules.FadeReserve(
                        System.Runtime.InteropServices.MemoryMarshal.AsBytes(pixels.AsSpan()),
                        w,
                        x,
                        width
                    );
                }
                edge = UploadIcon(w, h, pixels);
            }
            if (whiteIcons.Count >= 24 && !whiteIcons.ContainsKey(key))
            {
                var victim = key;
                int oldest = int.MaxValue;
                foreach (var pair in whiteIcons)
                {
                    if (pair.Value.used < oldest)
                    {
                        oldest = pair.Value.used;
                        victim = pair.Key;
                    }
                }
                if (whiteIcons.Remove(victim, out var evicted))
                {
                    if (evicted.mask)
                    {
                        Object.Destroy(evicted.mask);
                    }
                    if (evicted.edge)
                    {
                        Object.Destroy(evicted.edge);
                    }
                }
            }
            whiteIcons[key] = (mask, edge, new Rect(x, y, width, height), Time.frameCount);
            mask = edge = null;
            if (readMagazine ? !loggedMagazine : !loggedSilhouette)
            {
                if (readMagazine)
                {
                    loggedMagazine = true;
                }
                else
                {
                    loggedSilhouette = true;
                }
                Debug.Log(
                    "[Resonance HUD] "
                        + (readMagazine ? "magazine outline" : "white silhouette")
                        + " ready via "
                        + (useLegacyRead ? "deferred" : "async")
                        + " readback"
                );
            }
        }
        finally
        {
            if (mask)
            {
                Object.Destroy(mask);
            }
            if (edge)
            {
                Object.Destroy(edge);
            }
        }
    }

    sealed class NativePicture
    {
        ItemIcon handle;
        float retry,
            nextCheck;
        Texture2D ready,
            outline;
        bool readyFade;
        Rect uv;
        float aspect;

        public bool Draw(
            EFT.InventoryLogic.Item item,
            Rect slot,
            float alpha,
            bool fade = false,
            Shade part = Shade.Mag,
            float fill = -1,
            bool cartridge = false
        )
        {
            if (item == null || alpha <= 0 || now < retry)
            {
                return false;
            }
            var saved = BattleUI.color;
            try
            {
                // Only retain our immutable mask. Recheck the native atlas when icons settle or change.
                var src = ready;
                bool white = src;
                if (!white || readyFade != fade || now >= nextCheck)
                {
                    handle ??= ItemViewFactory.LoadItemIcon(item);
                    var sprite = handle?.Sprite;
                    if (!sprite)
                    {
                        return false;
                    }
                    src = sprite.texture;
                    if (!src)
                    {
                        return false;
                    }
                    var r = sprite.textureRect;
                    if (r.width <= 0 || r.height <= 0)
                    {
                        return false;
                    }
                    white = Mask(
                        sprite,
                        ref src,
                        ref r,
                        part is Shade.Mag or Shade.HitAmmo,
                        fade,
                        out outline
                    );
                    readyFade = fade;
                    ready = white ? src : null;
                    nextCheck = now + .5f;
                    aspect = r.width / r.height;
                    float sw = src.width,
                        sh = src.height;
                    uv = new Rect(r.x / sw, r.y / sh, r.width / sw, r.height / sh);
                }
                if ((cartridge || fade) && !white)
                {
                    return false;
                }
                float pad =
                    cartridge ? 0
                    : slot.width > 60 ? 4f
                    : 2f;
                float h = Math.Min((slot.width - pad * 2) / aspect, slot.height - pad * 2);
                float w = aspect * h;
                Rect dest = new Rect(
                    slot.x + (slot.width - w) / 2,
                    slot.y + (slot.height - h) / 2,
                    w,
                    h
                );
                bool gauge = white && fill >= 0 && outline;
                Color ammo = default;
                if (gauge)
                {
                    int rgb = AmmoTint(fill, Shade.Mag);
                    fill = HudRules.MagazineFill(fill, Plugin.hollowMag.Value);
                    ammo = new Color(
                        (rgb >> 16 & 255) / 255f,
                        (rgb >> 8 & 255) / 255f,
                        (rgb & 255) / 255f,
                        1
                    );
                }
                // One continuous quad per layer avoids subpixel seams between narrow strips.
                float a = alpha;
                var d = dest;
                var v = uv;
                if (gauge)
                {
                    ammo.a = a;
                    BattleUI.color = ammo;
                    if (fill < 1)
                    {
                        BattleUI.DrawTextureWithTexCoords(d, outline, v);
                    }
                    if (fill > 0)
                    {
                        d.y += h * (1 - fill);
                        d.height = h * fill;
                        v.height *= fill;
                        BattleUI.DrawTextureWithTexCoords(d, src, v);
                    }
                    return true;
                }
                if (white && part == Shade.Gun)
                {
                    // Reuse the cached alpha mask, keeping the silhouette itself at native HUD size.
                    float r = w < 100 ? 1.05f : .85f;
                    BattleUI.color = new Color(0, 0, 0, .82f * a);
                    BattleUI.DrawTextureWithTexCoords(
                        new Rect(d.x - r, d.y, d.width, d.height),
                        src,
                        v
                    );
                    BattleUI.DrawTextureWithTexCoords(
                        new Rect(d.x + r, d.y, d.width, d.height),
                        src,
                        v
                    );
                    BattleUI.DrawTextureWithTexCoords(
                        new Rect(d.x, d.y - r, d.width, d.height),
                        src,
                        v
                    );
                    BattleUI.DrawTextureWithTexCoords(
                        new Rect(d.x, d.y + r, d.width, d.height),
                        src,
                        v
                    );
                }
                else if (white)
                {
                    BattleUI.color = new Color(0, 0, 0, .60f * a);
                    BattleUI.DrawTextureWithTexCoords(
                        new Rect(d.x + .7f, d.y + 1, d.width, d.height),
                        src,
                        v
                    );
                }
                BattleUI.color = Ink(
                    part,
                    white ? new Color(1, .995f, .965f, .97f * a) : new Color(1.65f, 1.65f, 1.65f, a)
                );
                BattleUI.DrawTextureWithTexCoords(d, src, v);
                return true;
            }
            catch (Exception e)
            {
                handle = null;
                ready = null;
                retry = now + 5;
                IconError(e);
                return false;
            }
            finally
            {
                BattleUI.color = saved;
            }
        }
    }

    static NativePicture gunView;
    static EFT.InventoryLogic.Weapon gunItem;
    static IntPtr iconWeapon;
    static int iconHash;
    static string iconMag;
    static float checkIcon;
    static bool iconWarn;

    static void ResetIcon()
    {
        ReleaseMasks();
        gunView = null;
        gunItem = null;
        iconWeapon = IntPtr.Zero;
        checkIcon = 0;
    }

    static void RequestIcon(EFT.InventoryLogic.Weapon item)
    {
        if (iconWeapon == item.Pointer && iconMag == inserted && now < checkIcon)
        {
            return;
        }
        int hash = 0;
        try
        {
            hash = item.GetModsHashSumWithoutMag();
        }
        catch (Exception e)
        {
            IconError(e);
        }
        checkIcon = now + .7f;
        if (iconWeapon == item.Pointer && hash == iconHash && iconMag == inserted)
        {
            return;
        }
        iconMag = inserted;
        iconWeapon = item.Pointer;
        iconHash = hash;
        gunItem = item;
        gunView = new NativePicture();
    }

    static void IconError(Exception e)
    {
        if (!iconWarn)
        {
            Debug.LogWarning("[Resonance HUD] native icon " + e.Message);
        }
        iconWarn = true;
    }

    static bool ShowGun(float x, float y) =>
        gunView?.Draw(gunItem, new Rect(x, y - 68, 190, 68), 1, false, Shade.Gun) == true;

    sealed class Friend
    {
        public string nick,
            range,
            health;
        public readonly BarField number = new();
        public int life,
            limit,
            meters = -1,
            status,
            slot;
        public float effectsAt,
            healthAt,
            validEffectsUntil,
            validHealthUntil;
        public int badgeFrame = -1;
        public int pipFrame = -1;
        public Vector2 pipPoint;
        public Vector3 headOffset;
        bool far;

        public bool Far()
        {
            far = HudRules.Distant(far, Relative().sqrMagnitude);
            return far;
        }

        public Player actor;
        int offsetFrame = -1;
        Vector3 relative;

        public Vector3 Relative()
        {
            int frame = Time.frameCount;
            if (frame != offsetFrame)
            {
                relative = actor.Position - me.Position;
                offsetFrame = frame;
            }
            return relative;
        }

        public readonly List<(SkinnedMeshRenderer mesh, int group, int lod)> parts = new();
        readonly Dictionary<int, (int group, int lod)> slots = new();
        public readonly Dictionary<int, int> selected = new();

        public void RefreshParts()
        {
            parts.Clear();
            slots.Clear();
            int key = 0;
            // A skin's LODs represent alternative poses of the same garment/body part.
            void Skin(
                Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Diz.Skinning.AbstractSkin> levels
            )
            {
                if (levels == null || levels.Length < 2)
                {
                    return;
                }
                ++key;
                for (int i = 0; i < levels.Length; i++)
                {
                    var mesh = levels[i]?.SkinnedMeshRenderer;
                    if (mesh)
                    {
                        slots.TryAdd(mesh.GetInstanceID(), (key, i));
                    }
                }
            }
            foreach (var skin in actor.GetComponentsInChildren<EFT.Visual.LoddedSkin>(true))
            {
                if (skin)
                {
                    Skin(skin._lods);
                }
            }
            foreach (var dress in actor.GetComponentsInChildren<EFT.Visual.SkinDress>(true))
            {
                if (dress)
                {
                    Skin(dress._lods);
                }
            } // Unity groups may have many distinct pieces in the same level.
            foreach (var group in actor.GetComponentsInChildren<LODGroup>(true))
            {
                if (!group || group.lodCount < 2)
                {
                    continue;
                }
                var levels = group.GetLODs();
                ++key;
                for (int i = 0; i < levels.Length; i++)
                {
                    var renderers = levels[i].renderers;
                    if (renderers != null)
                    {
                        foreach (var r in renderers)
                        {
                            if (r)
                            {
                                slots.TryAdd(r.GetInstanceID(), (key, i));
                            }
                        }
                    }
                }
            }
            foreach (var mesh in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!mesh || !mesh.sharedMesh)
                {
                    continue;
                }
                if (slots.TryGetValue(mesh.GetInstanceID(), out var slot))
                {
                    parts.Add((mesh, slot.group, slot.lod));
                }
                else
                {
                    parts.Add((mesh, ++key, 0));
                }
            }
        }

        public float refresh;
        public bool present;
        public float fireUntil,
            hurtUntil,
            exitAt = -1,
            missingAt = -1;
        public int? net;
    }

    static readonly List<(SkinnedMeshRenderer mesh, int group, int priority)> candidates = new();
    static readonly List<Friend> friends = new();
    static readonly List<(SkinnedMeshRenderer mesh, int subs)> visibleParts = new();
    static RenderTexture silhouette;
    static Material border,
        cutout;
    static CommandBuffer commands;
    static int outlinedFrame = -1;
    static float retryOutline;
    static bool aimWarning;

    static Camera View()
    {
        var cam = EFT.CameraControl.CameraManager.Instance?.Camera;
        return cam && cam.isActiveAndEnabled ? cam : Camera.main;
    }

    static bool IsMate(Player p) =>
        p
        && me
        && p != me
        && !p.IsYourPlayer
        && p.HealthController?.IsAlive == true
        && HudRules.Squad(me.GroupId, p.GroupId, p.IsAI, false);

    static Texture2D mateArrow;

    static Texture2D ArrowMask()
    {
        if (mateArrow)
        {
            return mateArrow;
        }
        const int n = 96;
        var pixels = new Color[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float u = Math.Abs(x - 47.5f),
                    v = 95 - y;
                if (u <= v * .43f && v <= 65 + u * .57f)
                {
                    pixels[y * n + x] = Color.white;
                }
            }
        }
        mateArrow = new Texture2D(n, n, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
        };
        mateArrow.SetPixels(pixels);
        mateArrow.Apply(true, true);
        return mateArrow;
    }

    static bool liveMates;
    static int readCursor;
    static float nextExitCheck;

    static void SampleNextTeammate()
    {
        if (
            !liveMates
            || friends.Count == 0
            || !me
            || !(Plugin.team.Value || Plugin.compass.Value && Plugin.markers.Value)
        )
        {
            return;
        }
        for (int i = 0; i < friends.Count; i++)
        {
            if (readCursor >= friends.Count)
            {
                readCursor = 0;
            }
            var f = friends[readCursor++];
            if (!f.present || now < f.healthAt || !f.actor)
            {
                continue;
            }
            f.healthAt = now + .2f;
            int before = f.life;
            ReadTeammateHealth(f);
            if (f.limit > 0 && before > f.life && Plugin.compass.Value && Plugin.markers.Value)
            {
                f.hurtUntil = now + 1;
            }
            break;
        }
    }

    static void ReadTeammateHealth(Friend f)
    {
        var p = f.actor;
        try
        {
            f.nick ??= p.Profile?.Nickname;
            var hp = p.HealthController.GetBodyPartHealth(EBodyPart.Common, false);
            int cap = Mathf.RoundToInt(hp.Maximum),
                value = Mathf.CeilToInt(hp.Current);
            if (cap > 0 && value >= 0)
            {
                if (f.life != value || f.limit != cap)
                {
                    f.health = value + " / " + cap;
                }
                f.life = value;
                f.limit = cap;
                f.validHealthUntil = now + .6f;
            }
            else if (now >= f.validHealthUntil)
            {
                f.limit = 0;
            }
        }
        catch
        {
            if (now >= f.validHealthUntil)
            {
                f.limit = 0;
            }
        }
        if (!Plugin.team.Value || now < f.effectsAt)
        {
            return;
        }
        f.effectsAt = now + .5f;
        int flags = 0;
        try
        {
            foreach (var effect in p.HealthController.GetAllActiveEffects(EBodyPart.Common))
            {
                int index = HudRules.StatusIndex(effect?.Type?.Name);
                if (index >= 0)
                {
                    flags |= 1 << index;
                }
            }
            f.status = flags;
            f.validEffectsUntil = now + 1;
        }
        catch
        {
            if (now >= f.validEffectsUntil)
            {
                f.status = 0;
            }
        }
    }

    static string EffectName(int i) =>
        i switch
        {
            0 => Plugin.Localize("Heavy bleed", "大出血", "Сил. кров."),
            1 => Plugin.Localize("Bleeding", "出血", "Кровот."),
            2 => Plugin.Localize("Toxic", "中毒", "Яд"),
            3 => Plugin.Localize("Fracture", "骨折", "Перелом"),
            4 => Plugin.Localize("Dehydrated", "脱水", "Жажда"),
            5 => Plugin.Localize("Exhausted", "力竭", "Усталость"),
            6 => Plugin.Localize("Pain", "疼痛", "Боль"),
            7 => Plugin.Localize("Tremor", "震颤", "Тремор"),
            8 => Plugin.Localize("Concussed", "脑震荡", "Контузия"),
            9 => Plugin.Localize("Painkiller", "镇痛", "Обезбол."),
            10 => Plugin.Localize("Regen", "恢复", "Реген."),
            _ => Plugin.Localize("Stim", "针剂", "Стим."),
        };

    static void DrawSquadList(float x, float yaw, float opacity, bool demo = false)
    {
        int row = 0;
        float top = 0;
        foreach (var f in demo ? demoFriends : friends)
        {
            if (row >= 4)
            {
                break;
            }
            if (!demo && f.exitAt >= 0)
            {
                float age = now - f.exitAt;
                ExitCard(f, x, top, age);
                top += HudRules.ExitGap(age);
                row++;
                continue;
            }
            if (!demo && (!f.present || !f.actor))
            {
                top += 62;
                row++;
                continue;
            }
            var delta = demo ? SampleDirection(row, yaw) : f.Relative();
            int meters = Mathf.RoundToInt(delta.magnitude);
            if (meters != f.meters)
            {
                f.meters = meters;
                f.range = meters + " m";
            }
            float y = top,
                join = y + 34;
            row++;
            top += 62;
            float ratio = HudRules.Ratio(f.life, f.limit);
            int tint =
                f.limit <= 0 ? 0xb7c4c7
                : ratio < .4f ? 0xff8270
                : ratio < .65f ? 0xffc660
                : Tint(Shade.Squad, 0x91f5d5);
            DrawRectangle(x + 25, y, 215, 29, 0x071013, Math.Max(.48f, opacity));
            DrawRectangle(x + 29, join - 5, 211, 5, 0x68787b, .75f);
            if (ratio > 0)
            {
                DrawRectangle(x + 29, join - 5, 211 * ratio, 5, tint);
            }
            BattleUI.color = new Color(
                (tint >> 16) / 255f,
                (tint >> 8 & 255) / 255f,
                (tint & 255) / 255f
            );
            BattleUI.DrawTexture(new Rect(x, y, 40, 34), SlantedTab());
            DrawRectangle(x + 240, join - 5, 1.5f, 5, White, .8f);
            BarLabel(x + 6, y + 17, 32, f.number, 18, new Color(.04f, .1f, .12f));
            DrawReadout(x + 45, y + 3, 118, f.nick ?? "—", 16);
            DrawReadout(
                x + 188,
                y + 4,
                47,
                f.range,
                14,
                Tint(Shade.Squad, 0xb5fff0),
                1,
                true,
                TextAnchor.MiddleRight
            );
            var center = new Vector2(x + 176, y + 15);
            if (delta.x * delta.x + delta.z * delta.z > .01f)
            {
                float angle = HudRules.Offset(yaw, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg);
                var saved = BattleUI.matrix;
                try
                {
                    BattleUI.matrix =
                        saved
                        * Matrix4x4.TRS(
                            new Vector3(center.x, center.y, 0),
                            Quaternion.Euler(0, 0, angle),
                            Vector3.one
                        )
                        * Matrix4x4.Translate(new Vector3(-12, -12, 0));
                    BattleUI.color = new Color(0, 0, 0, .8f);
                    BattleUI.DrawTexture(new Rect(1, 1, 22, 22), ArrowMask());
                    BattleUI.color = Ink(Shade.Squad, new Color(.57f, .99f, .88f));
                    BattleUI.DrawTexture(new Rect(3, 3, 18, 18), ArrowMask());
                }
                finally
                {
                    BattleUI.matrix = saved;
                }
            }
            else
            {
                DrawRectangle(center.x - 2, center.y - 2, 4, 4, Tint(Shade.Squad, 0x91f5d5));
            }
            DrawRectangle(x + 30, join, 66, 18, 0x071217, .74f);
            DrawReadout(
                x + 31,
                join - 1,
                64,
                f.limit > 0 ? f.health : "—",
                12,
                White,
                1,
                true,
                TextAnchor.MiddleCenter
            );
            int shown = 0,
                extra = 0;
            for (int i = 0; i < 12; i++)
            {
                if ((f.status & (1 << i)) == 0)
                {
                    continue;
                }
                if (shown >= 2)
                {
                    extra++;
                    continue;
                }
                float sx = x + 99 + shown++ * 62;
                int color =
                    i < 3 ? 0xff7972
                    : i < 9 ? 0xffc660
                    : i == 11 ? 0xa2dfff
                    : 0x88fbd1;
                DrawRectangle(sx, join, 60, 18, 0x071217, .8f);
                bool sign = i <= 1 || i == 3 || i >= 9;
                if (i <= 1 || i >= 9)
                {
                    BattleUI.color = new Color(
                        (color >> 16) / 255f,
                        (color >> 8 & 255) / 255f,
                        (color & 255) / 255f
                    );
                    BattleUI.DrawTexture(new Rect(sx + 2, join + 3, 12, 12), Icon(i <= 1 ? 2 : 0));
                }
                else if (i == 3)
                {
                    var prior = BattleUI.matrix;
                    try
                    {
                        BattleUI.matrix =
                            prior
                            * Matrix4x4.TRS(
                                new Vector3(sx + 8, join + 9, 0),
                                Quaternion.Euler(0, 0, -40),
                                Vector3.one
                            );
                        DrawRectangle(-2, -6, 3, 5, color);
                        DrawRectangle(0, 0, 3, 6, color);
                    }
                    finally
                    {
                        BattleUI.matrix = prior;
                    }
                }
                DrawReadout(
                    sx + (sign ? 14 : 1),
                    join - 1,
                    sign ? 45 : 58,
                    EffectName(i),
                    12,
                    color,
                    1,
                    true,
                    TextAnchor.MiddleCenter
                );
            }
            if (extra > 0)
            {
                DrawReadout(x + 224, join - 1, 24, "+" + extra, 11);
            }
        }
        BattleUI.color = Color.white;
    }

    static void UpdateSquadRoster()
    {
        bool poll = now >= nextExitCheck;
        if (poll)
        {
            nextExitCheck = now + .5f;
        }
        var extracted = cachedExits ?? (poll ? Extracted() : null);
        bool anyPresent = false;
        foreach (var teammate in friends)
        {
            teammate.present = false;
        }
        if (
            Plugin.team.Value
            || Plugin.compass.Value && Plugin.markers.Value
            || Plugin.outlines.Value
        )
        {
            var list = world.AllAlivePlayersList;
            int count = list.Count;
            string group = me.GroupId;
            for (int i = 0; i < count; i++)
            {
                var p = list[i];
                if (
                    !p
                    || p == me
                    || p.IsAI
                    || p.IsYourPlayer
                    || !HudRules.Squad(group, p.GroupId, false, false)
                    || p.HealthController?.IsAlive != true
                )
                {
                    continue;
                }
                Friend f = null;
                foreach (var cached in friends)
                {
                    if (cached.actor == p)
                    {
                        f = cached;
                        break;
                    }
                }
                if (f == null)
                {
                    int? net = NetId(p);
                    if (net is int known && extracted?.Contains(known) == true)
                    {
                        continue;
                    }
                    f = new Friend { actor = p, net = net };
                    friends.Add(f);
                }
                if (f.exitAt >= 0)
                {
                    continue;
                }
                f.missingAt = -1;
                if (f.present)
                {
                    continue;
                }
                f.present = true;
            }
        }
        for (int i = friends.Count - 1; i >= 0; i--)
        {
            var f = friends[i];
            if (f.net == null && f.actor && networkId != null)
            {
                f.net = NetId(f.actor);
            }
            if (
                f.exitAt < 0
                && (poll || !f.present)
                && f.net is int id
                && extracted?.Contains(id) == true
            )
            {
                f.present = false;
                f.exitAt = now;
            }
            if (f.exitAt >= 0)
            {
                if (now - f.exitAt >= 2.07f)
                {
                    friends.RemoveAt(i);
                }
                continue;
            }
            if (f.present)
            {
                anyPresent = true;
                continue;
            }
            if (f.missingAt < 0)
            {
                f.missingAt = now;
            }
            if (now - f.missingAt < .45f && f.net != null)
            {
                continue;
            }
            NoteLoss(f);
            friends.RemoveAt(i);
        }
        if (Plugin.team.Value || Plugin.compass.Value && Plugin.markers.Value)
        {
            foreach (var teammate in friends)
            {
                if (!teammate.present)
                {
                    continue;
                }
                if (teammate.slot == 0)
                {
                    int slot = 1;
                    while (friends.Exists(other => other.slot == slot))
                    {
                        slot++;
                    }
                    if (teammate.slot != slot || teammate.number.content == null)
                    {
                        teammate.number.Update(slot.ToString("00"));
                    }
                    teammate.slot = slot;
                }
            }
        }
        liveMates = anyPresent;
        if (!Plugin.outlines.Value || !anyPresent)
        {
            if (outlineCallback != null || commands != null)
            {
                FreeOutline();
            }
        }
        else if (now >= retryOutline && outlineCallback == null)
        {
            Camera.CameraCallback cb = (Action<Camera>)RenderFriends;
            Camera.onPostRender += cb;
            outlineCallback = cb;
        }
    }

    static readonly List<(float x, int count, int alert)> pinPositions = new(4);
    static readonly Texture2D[] pinMasks = new Texture2D[40];

    static Texture2D PinMask(int count, int side, bool shadow, bool hollow)
    {
        int slot =
            (count == 1 ? 0 : 2 + (count - 2) * 3 + side) * 2
            + (shadow ? 1 : 0)
            + (hollow ? 20 : 0);
        if (pinMasks[slot])
        {
            return pinMasks[slot];
        }
        const int n = 144,
            height = 48;
        var pixels = new Color[n * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float d = HudRules.PinDistance((x + .5f) / 3 - 24, (y + .5f) / 3 - 8, count, side);
                if (hollow && Math.Abs(x + .5f - 72) < 18)
                {
                    d = Math.Abs(d + .7f) - .7f;
                }
                pixels[y * n + x] = new Color(
                    1,
                    1,
                    1,
                    Mathf.Clamp01(.5f + ((shadow ? .85f : 0) - d) * 2)
                );
            }
        }
        var mask = new Texture2D(n, height, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
        };
        mask.SetPixels(pixels);
        mask.Apply(true, true);
        return pinMasks[slot] = mask;
    }

    internal static void DrawPin(
        float x,
        float y,
        int count,
        int tint,
        int side = 0,
        float opacity = 1,
        bool hollow = false
    )
    {
        var rect = new Rect(x - 24, y - 8, 48, 16);
        var prior = BattleUI.color;
        BattleUI.color = new Color(.02f, .06f, .08f, .78f * opacity);
        BattleUI.DrawTexture(rect, PinMask(count, side, true, hollow));
        BattleUI.color = new Color(
            (tint >> 16) / 255f,
            (tint >> 8 & 255) / 255f,
            (tint & 255) / 255f,
            opacity
        );
        BattleUI.DrawTexture(rect, PinMask(count, side, false, hollow));
        BattleUI.color = prior;
    }

    static Vector3 SampleDirection(int row, float yaw)
    {
        float angle =
            (
                yaw
                + (
                    row == 0 ? -38
                    : row == 1 ? 22
                    : 123
                )
            ) * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle))
            * (
                row == 0 ? 7
                : row == 1 ? 23
                : 40
            );
    }

    static void DrawSquadPins(float cx, float h, bool demo = false)
    {
        pinPositions.Clear();
        float leftEdge = 0,
            rightEdge = 0;
        int sampleRow = 0;
        foreach (var f in demo ? demoFriends : friends)
        {
            var p = f.actor;
            if (!demo && (!p || !f.present))
            {
                continue;
            }
            var d = demo ? SampleDirection(sampleRow++, bearing) : f.Relative();
            if (d.sqrMagnitude < .01f)
            {
                continue;
            }
            float delta = HudRules.Offset(bearing, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
            float x = Mathf.Clamp(delta, -60, 60) * 4.5f;
            if (delta <= -60)
            {
                leftEdge = Math.Max(leftEdge, HudRules.SideFade(delta));
            }
            if (delta >= 60)
            {
                rightEdge = Math.Max(rightEdge, HudRules.SideFade(delta));
            }
            if (Math.Abs(delta) >= 180)
            {
                continue;
            }
            HudRules.AddPin(
                pinPositions,
                x,
                HudRules.FriendAlert(
                    now < f.hurtUntil,
                    f.limit > 0 && f.life < f.limit * .4f,
                    now < f.fireUntil
                )
            );
        }
        HudRules.MergePins(pinPositions);
        int tint = Tint(Shade.Pin, 0x78ffe4);
        foreach (var pin in pinPositions)
        {
            float alpha = 1f;
            if (pin.alert == 1)
            {
                alpha = .78f + .22f * Mathf.Sin(now * 15);
            }
            if (pin.alert >= 2)
            {
                alpha = 1;
            }
            float edgeOpacity =
                pin.x <= -270 ? leftEdge
                : pin.x >= 270 ? rightEdge
                : 1;
            alpha *=
                edgeOpacity
                * (Plugin.softEdges.Value ? .55f + .45f * HudRules.CompassEdge(pin.x) : 1f);
            float pinY = CompassY(
                Plugin.compassDesign.Value switch
                {
                    1 => Math.Abs(pin.x) < 48 ? h - 29 : h - 71 + HudRules.DialBend(pin.x),
                    3 => Math.Abs(pin.x) < 48 ? h - 26 : h - 65,
                    _ => h - 68,
                }
            );
            if (pin.alert == 3)
            {
                float q = now * 1.7f % 1;
                var saved = BattleUI.color;
                BattleUI.color = new Color(1, .34f, .26f, (1 - q) * edgeOpacity);
                var size = 15 + q * 21;
                BattleUI.DrawTexture(
                    new Rect(cx + pin.x - size / 2, pinY - size / 2, size, size),
                    PulseRing()
                );
                BattleUI.color = saved;
            }
            DrawPin(
                cx + pin.x,
                pinY,
                pin.count,
                pin.alert >= 2 ? 0xff6254
                    : pin.alert == 1 ? 0xffbc55
                    : tint,
                HudRules.PinSide(pin.x),
                alpha,
                pin.alert == 2
            );
        }
    }

    static float sprintVisibility = 1;
    static float lastSprintTime = -1;

    static Vector2 reticlePosition;
    static IntPtr reticleController,
        reticleShotController;
    static float reticleShotAt = -1,
        lastProjectionAt = -1;
    static float projectionWidth,
        projectionHeight;

    static Vector2 FollowMuzzle(
        IntPtr controller,
        Vector2 target,
        float time,
        float width,
        float height
    )
    {
        float elapsed = time - lastProjectionAt;
        bool continuous =
            controller == reticleController
            && controller == reticleShotController
            && projectionWidth == width
            && projectionHeight == height;
        if (!continuous)
        {
            reticlePosition = target;
        }
        else
        {
            float weight = HudRules.ReticleFollowWeight(time - reticleShotAt, elapsed);
            reticlePosition += (target - reticlePosition) * weight;
        }
        reticleController = controller;
        projectionWidth = width;
        projectionHeight = height;
        lastProjectionAt = time;
        return reticlePosition;
    }

    static void ResetReticleState()
    {
        sprintVisibility = 1;
        lastSprintTime = -1;
        reticleShotAt = lastProjectionAt = -1;
        reticleController = reticleShotController = IntPtr.Zero;
        aimWarning = false;
    }

    // Read the live muzzle only during Repaint. The player camera can still move
    // after LateUpdate, particularly while the weapon is recoiling.
    static void DrawMuzzleReticle(Camera camera, float width, float height, ref Vector2 anchor)
    {
        try
        {
            var firearm = me.HandsController?.TryCast<Player.FirearmController>();
            if (firearm == null)
            {
                reticleController = IntPtr.Zero;
                return;
            }

            float currentTime = Time.unscaledTime;
            float elapsed = lastSprintTime < 0 ? 0 : currentTime - lastSprintTime;
            lastSprintTime = currentTime;
            sprintVisibility = HudRules.SprintVisibility(
                sprintVisibility,
                me.MovementContext?.IsSprintEnabled == true,
                elapsed
            );
            if (firearm.IsAiming || firearm.IsInLauncherMode() || sprintVisibility <= 0)
            {
                reticleController = IntPtr.Zero;
                return;
            }

            var muzzle = firearm.CurrentFireport;
            if (muzzle == null)
            {
                reticleController = IntPtr.Zero;
                return;
            }

            var origin = muzzle.position;
            var direction = firearm.WeaponDirection.normalized;

            if (
                !(
                    direction.sqrMagnitude > .9f
                    && Vector3.Dot(direction, camera.transform.forward) > 0
                )
            )
            {
                reticleController = IntPtr.Zero;
                return;
            }

            // This read-only query estimates parallax using the scenery. It never
            // follows a projectile, tracks an actor or changes the firearm's shot.
            const float maximumDistance = 500f;
            bool obstructed = Physics.Raycast(
                origin,
                direction,
                out RaycastHit obstruction,
                maximumDistance,
                LayersMaskController.HighPolyWithTerrainMask.value,
                QueryTriggerInteraction.Ignore
            );
            var aimPoint = obstructed ? obstruction.point : origin + direction * maximumDistance;

            // Camera.rect can be smaller than the display when rendering at reduced
            // resolution. Normalized viewport coordinates already account for this.
            var viewport = camera.WorldToViewportPoint(aimPoint);
            if (
                !HudRules.ProjectReticle(
                    viewport.x,
                    viewport.y,
                    viewport.z,
                    width,
                    height,
                    out float x,
                    out float y
                )
            )
            {
                reticleController = IntPtr.Zero;
                return;
            }

            anchor = FollowMuzzle(firearm.Pointer, new Vector2(x, y), currentTime, width, height);
            float opacity =
                Plugin.hits.Value && Plugin.clearSight.Value && Plugin.dimReticle.Value
                    ? HudRules.AimOpacity(
                        currentTime - pulseAt,
                        pulseKind,
                        Plugin.hitX.Value,
                        Plugin.hitY.Value
                    )
                    : 1;
            var layoutOffset = placed[9].center - new Vector2(width / 2, height / 2);
            DrawReticleAt(
                anchor + layoutOffset,
                placed[9].width / 42,
                opacity * sprintVisibility * sprintVisibility * (3 - 2 * sprintVisibility)
            );
        }
        catch (Exception exception)
        {
            if (!aimWarning)
            {
                Debug.LogWarning("[Resonance HUD] muzzle " + exception);
            }
            aimWarning = true;
        }
    }

    internal static void DrawReticleShape(float x, float y, Reticle style, float opacity = 1)
    {
        void Box(float bx, float by, float w, float h, int c, float a = 1) =>
            Hud.DrawRectangle(bx, by, w, h, c, a * opacity);
        if (style == Reticle.Original || style == Reticle.Black)
        {
            for (int j = -3; j <= 3; j++)
            {
                int r =
                    Math.Abs(j) == 3 ? 1
                    : Math.Abs(j) == 2 ? 2
                    : 3;
                Box(
                    x - r - .5f,
                    y + j - .5f,
                    2 * r + 1,
                    1,
                    style == Reticle.Black ? Tint(Shade.Aim, 0x080d10) : 0x080d10,
                    style == Reticle.Black ? 1 : .88f
                );
            }
            if (style == Reticle.Original)
            {
                Box(x - 1.5f, y - 1.5f, 3, 3, Tint(Shade.Aim, 0xfaffed));
            }
            return;
        }
        if (style == Reticle.Cross || style == Reticle.Open)
        {
            float gap = style == Reticle.Open ? 4 : 0;
            for (int i = 0; i < 2; i++)
            {
                float r = i == 0 ? 1.75f : .85f;
                int col = i == 0 ? 0x102028 : Tint(Shade.Aim, 0xffffff);
                float len = 11 - gap - i;
                Box(x - gap - len, y - r, len, 2 * r, col);
                Box(x + gap, y - r, len, 2 * r, col);
                Box(x - r, y - gap - len, 2 * r, len, col);
                Box(x - r, y + gap, 2 * r, len, col);
            }
            return;
        }
        if (style == Reticle.Ring)
        {
            for (int j = -8; j <= 8; j++)
            {
                float outer = Mathf.Sqrt(72 - j * j);
                float inner = Mathf.Sqrt(Mathf.Max(0, 42 - j * j));
                Box(x - outer, y + j - .5f, outer - inner, 1, Tint(Shade.Aim, 0xffdc74));
                Box(x + inner, y + j - .5f, outer - inner, 1, Tint(Shade.Aim, 0xffdc74));
            }
            Box(x - 1, y - 1, 2, 2, White);
            return;
        }
        // Bright on dark surfaces, saturated cyan on snow and bright skies.
        Box(x - 2.5f, y - 1.5f, 5, 3, Tint(Shade.Aim, 0x21f6ed));
        Box(x - 1.5f, y - 2.5f, 3, 5, Tint(Shade.Aim, 0x21f6ed));
        Box(x - 1, y - 1, 2, 2, 0xffffff);
        Box(x - 13, y - 1, 7, 2, Tint(Shade.Aim, 0x00bacc), .94f);
        Box(x + 6, y - 1, 7, 2, Tint(Shade.Aim, 0x00bacc), .94f);
        Box(x - 10, y - .5f, 4, 1, Tint(Shade.Aim, 0xc5ffff));
        Box(x + 6, y - .5f, 4, 1, Tint(Shade.Aim, 0xc5ffff));
    }

    static Camera.CameraCallback outlineCallback;
    static int outlineCamera;
    static Rect outlineRect;

    static void FreeOutline()
    {
        if (outlineCallback != null)
        {
            Camera.onPostRender -= outlineCallback;
            outlineCallback = null;
        }
        ReleaseMask();
    }

    static void ReleaseMask()
    {
        candidates.Clear();
        visibleParts.Clear();
        if (commands != null)
        {
            commands.Release();
            commands = null;
        }
        if (silhouette)
        {
            silhouette.Release();
            Object.Destroy(silhouette);
            silhouette = null;
        }
        if (border)
        {
            Object.Destroy(border);
        }
        if (cutout)
        {
            Object.Destroy(cutout);
        }
        border = cutout = null;
        outlinedFrame = -1;
    }

    static Material MaskMaterial(Shader shader, Color color)
    {
        var mat = new Material(shader);
        mat.SetInt("_SrcBlend", (int)BlendMode.One);
        mat.SetInt("_DstBlend", 0);
        mat.SetInt("_Cull", 0);
        mat.SetInt("_ZWrite", 0);
        mat.SetInt("_ZTest", (int)CompareFunction.Always);
        mat.SetColor("_Color", color);
        return mat;
    }

    // Sample the camera and skinned renderers together, before GUI repaint.
    static void RenderFriends(Camera cam)
    {
        try
        {
            if (
                !cam
                || !me
                || friends.Count == 0
                || now < retryOutline
                || !Plugin.outlines.Value
                || Cursor.visible
                || cam != View()
                || Plugin.mode.Value == HudMode.Vanilla
            )
            {
                return;
            }
            if (IsAimingDownSights())
            {
                outlinedFrame = -1;
                return;
            }
            int frame = Time.frameCount,
                id = cam.GetInstanceID();
            int width = Math.Max(1, Screen.width),
                height = Math.Max(1, Screen.height);
            if (
                silhouette
                && HudRules.FreshOutline(
                    outlinedFrame,
                    frame,
                    outlineCamera,
                    id,
                    silhouette.width,
                    silhouette.height,
                    width,
                    height
                )
            )
            {
                return;
            }
            if (silhouette && (silhouette.width != width || silhouette.height != height))
            {
                ReleaseMask();
            }
            var viewport = cam.rect;
            if (viewport.width <= 0 || viewport.height <= 0)
            {
                return;
            }
            outlinedFrame = -1;
            {
                visibleParts.Clear();
                bool refreshed = false;
                foreach (var teammate in friends)
                {
                    var p = teammate.actor;
                    if (
                        !teammate.present
                        || !p
                        || teammate.Far()
                        || !IsMate(p)
                        || !p.gameObject.activeInHierarchy
                    )
                    {
                        continue;
                    }
                    var pos = cam.WorldToViewportPoint(p.Position + Vector3.up);
                    if (pos.z <= 0 || pos.x < -.3f || pos.x > 1.3f || pos.y < -.5f || pos.y > 1.5f)
                    {
                        continue;
                    }
                    if (!refreshed && now >= teammate.refresh)
                    {
                        refreshed = true;
                        teammate.refresh = now + 2;
                        teammate.RefreshParts();
                    }
                    teammate.selected.Clear();
                    candidates.Clear();
                    foreach (var part in teammate.parts)
                    {
                        var mesh = part.mesh;
                        if (
                            !mesh
                            || !mesh.enabled
                            || !mesh.gameObject.activeInHierarchy
                            || mesh.forceRenderingOff
                            || mesh.shadowCastingMode == ShadowCastingMode.ShadowsOnly
                        )
                        {
                            continue;
                        }
                        int priority = HudRules.SkinPriority(part.lod, mesh.isVisible);
                        if (
                            !teammate.selected.TryGetValue(part.group, out int prior)
                            || priority < prior
                        )
                        {
                            teammate.selected[part.group] = priority;
                        }
                        candidates.Add((mesh, part.group, priority));
                    }
                    foreach (var part in candidates)
                    {
                        if (teammate.selected[part.group] != part.priority)
                        {
                            continue;
                        }
                        var shared = part.mesh.sharedMesh;
                        if (shared)
                        {
                            visibleParts.Add((part.mesh, shared.subMeshCount));
                        }
                    }
                }
                if (visibleParts.Count == 0)
                {
                    return;
                }
                if (!silhouette)
                {
                    var shader = Shader.Find("Hidden/Internal-Colored");
                    if (!shader || !shader.isSupported)
                    {
                        throw new InvalidOperationException("outline shader unavailable");
                    }
                    border = MaskMaterial(shader, Color.white);
                    cutout = MaskMaterial(shader, Color.clear);
                    commands = new CommandBuffer();
                    silhouette = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
                    silhouette.wrapMode = TextureWrapMode.Clamp;
                    silhouette.filterMode = FilterMode.Point;
                    if (!silhouette.Create())
                    {
                        throw new InvalidOperationException("outline texture unavailable");
                    }
                }
                commands.Clear();
                commands.SetRenderTarget(new RenderTargetIdentifier(silhouette));
                commands.ClearRenderTarget(false, true, Color.clear);
                commands.SetViewport(new Rect(0, 0, width, height));
                var view = cam.worldToCameraMatrix;
                var proj = cam.projectionMatrix;
                float step = height >= 1800 ? 4f : 2f;
                for (int pass = 0; pass < 5; pass++)
                {
                    var shift = Matrix4x4.identity;
                    shift.m03 =
                        (
                            pass == 0 ? -step
                            : pass == 1 ? step
                            : 0
                        ) / width;
                    shift.m13 =
                        (
                            pass == 2 ? -step
                            : pass == 3 ? step
                            : 0
                        ) / height;
                    commands.SetViewProjectionMatrices(view, shift * proj);
                    foreach (var part in visibleParts)
                    {
                        for (int sub = 0; sub < part.subs; sub++)
                        {
                            commands.DrawRenderer(part.mesh, pass == 4 ? cutout : border, sub, 0);
                        }
                    }
                }
                commands.SetViewProjectionMatrices(view, proj);
                var priorTarget = RenderTexture.active;
                try
                {
                    Graphics.ExecuteCommandBuffer(commands);
                }
                finally
                {
                    if (RenderTexture.active != priorTarget)
                    {
                        RenderTexture.active = priorTarget;
                    }
                }
                var r = HudRules.Output(
                    viewport.x,
                    viewport.y,
                    viewport.width,
                    viewport.height,
                    width,
                    height,
                    true
                );
                outlineRect = new Rect(r.x, r.y, r.width, r.height);
                outlineCamera = id;
                outlinedFrame = frame;
            }
        }
        catch (Exception e)
        {
            retryOutline = now + 10;
            FreeOutline();
            Debug.LogWarning("[Resonance HUD] teammate outline " + e.Message);
        }
    }

    static bool IsAimingDownSights() => me.ProceduralWeaponAnimation?.IsAiming == true;

    static bool badgeWarning;
    static int lensFrame = -1;
    static IntPtr lensIdentity,
        cameraIdentity;
    static float previousFov,
        lensX,
        lensY,
        lensSize;
    static int priorLensZoom;
    static float lastAimPitch,
        walkingUntil;
    static Texture2D badgeMask;

    static Texture2D BadgeMask()
    {
        if (badgeMask)
        {
            return badgeMask;
        }
        var pixels = new Color[64 * 32];
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                if (Math.Abs(x - 31.5f) <= y + .5f)
                {
                    pixels[y * 64 + x] = Color.white;
                }
            }
        }
        badgeMask = new Texture2D(64, 32, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
        };
        badgeMask.SetPixels(pixels);
        badgeMask.Apply(true, true);
        return badgeMask;
    }

    static void TeamBadges(Camera cam, bool ads)
    {
        var saved = BattleUI.color;
        try
        {
            float width = Screen.width / Scale,
                height = Screen.height / Scale;
            Camera optic = null;
            bool sameScope = false;
            bool steadyWalk = false;
            float cx = 0,
                cy = 0,
                r = 0;
            var scope = ads ? me.ProceduralWeaponAnimation?.CurrentScope : null;
            if (scope?.IsOptic == true || scope?.UsesOpticCamera == true)
            {
                var manager = EFT.CameraControl.CameraManager.Instance?.OpticCameraManager;
                if (manager == null)
                {
                    return;
                }
                optic = manager.Camera;
                var lens = manager.CurrentOpticSight?.LensRenderer;
                if (
                    !optic
                    || !lens
                    || !lens.gameObject.activeInHierarchy
                    || optic.Pointer == cam.Pointer
                )
                {
                    return;
                } // Estimate the projected lens radius from its three local half axes.
                var bounds = lens.localBounds;
                var tr = lens.transform;
                Vector3 center = tr.TransformPoint(bounds.center);
                var v = cam.WorldToViewportPoint(center);
                if (v.z <= 0)
                {
                    return;
                }
                cx = v.x * width;
                cy = (1 - v.y) * height;
                var ext = bounds.extents;
                for (int i = 0; i < 3; i++)
                {
                    var axis =
                        i == 0 ? Vector3.right * ext.x
                        : i == 1 ? Vector3.up * ext.y
                        : Vector3.forward * ext.z;
                    var end = cam.WorldToViewportPoint(tr.TransformPoint(bounds.center + axis));
                    if (end.z <= 0)
                    {
                        return;
                    }
                    var dx = (end.x - v.x) * width;
                    var dy = (end.y - v.y) * height;
                    r = Math.Max(r, Mathf.Sqrt(dx * dx + dy * dy));
                }
                if (!(r > 18 && r < height * .8f))
                    return;

                // Filter small lens jitter only. Never smooth world-space camera turns.
                int tick = Time.frameCount;
                float fov = optic.fieldOfView;
                bool continuous =
                    lensFrame == tick - 1
                    && lensIdentity == lens.Pointer
                    && priorLensZoom == zoom10
                    && cameraIdentity == optic.Pointer
                    && Math.Abs(previousFov - fov) < .25f
                    && Math.Abs(r - lensSize) < r * .06f;
                float blendLens = HudRules.LensBlend(
                    cx - lensX,
                    cy - lensY,
                    Time.unscaledDeltaTime,
                    continuous
                );
                // Combine lens and optic motion from the same frame before filtering.
                sameScope = continuous;
                var velocity = me.Velocity;
                float pitch = me.Rotation.y;
                if (!continuous)
                    walkingUntil = -1;
                if (velocity.x * velocity.x + velocity.z * velocity.z > .01f)
                    walkingUntil = Time.unscaledTime + .12f;
                steadyWalk =
                    continuous
                    && Time.unscaledTime < walkingUntil
                    && Mathf.Abs(Mathf.DeltaAngle(lastAimPitch, pitch)) < .025f;
                lastAimPitch = pitch;
                lensX = cx;
                lensY = cy;
                lensSize = r = Mathf.Lerp(lensSize, r, blendLens);
                lensFrame = tick;
                lensIdentity = lens.Pointer;
                cameraIdentity = optic.Pointer;
                previousFov = fov;
                priorLensZoom = zoom10;
            }
            var tint = Ink(Shade.Outline, new Color(.35f, 1, .86f, .94f));
            foreach (var teammate in friends)
            {
                var p = teammate.actor;
                if (
                    !teammate.present
                    || !p
                    || (!ads && !teammate.Far())
                    || !p.gameObject.activeInHierarchy
                    || p.HealthController?.IsAlive != true
                )
                {
                    continue;
                }
                var head = p.PlayerBones?.Head;
                if (head == null)
                {
                    continue;
                }
                var pos = head.position;
                if (ads)
                {
                    // Smooth the animation offset only. Root motion and camera rotation stay live.
                    var root = p.Position;
                    var offset = pos - root;
                    int frame = Time.frameCount;
                    float blend = HudRules.BadgeBlend(
                        (offset - teammate.headOffset).sqrMagnitude,
                        Time.unscaledDeltaTime,
                        teammate.badgeFrame == frame - 1
                    );
                    if (teammate.badgeFrame != frame)
                        teammate.headOffset = Vector3.Lerp(teammate.headOffset, offset, blend);
                    teammate.badgeFrame = frame;
                    pos = root + teammate.headOffset;
                }
                // Position the tip just above the projected head. A fixed world
                // offset becomes excessive at high magnification.
                if (!ads)
                    pos += Vector3.up * .19f;
                float x = 0,
                    y = 0,
                    alpha = 0;
                if (optic)
                {
                    var inside = optic.WorldToViewportPoint(pos);
                    if (
                        HudRules.BadgePoint(
                            inside.x,
                            inside.y,
                            inside.z,
                            width,
                            height,
                            cx,
                            cy,
                            r,
                            out x,
                            out y
                        )
                    )
                    {
                        y -= 11;
                        alpha = HudRules.LensAlpha(x - cx, y - cy, r, true);
                        if (alpha <= 0)
                            continue;
                        int tick = Time.frameCount;
                        if (teammate.pipFrame != tick)
                        {
                            var point = new Vector2(x, y);
                            float weight = HudRules.PipBlend(
                                (point - teammate.pipPoint).sqrMagnitude,
                                Time.unscaledDeltaTime,
                                sameScope && teammate.pipFrame == tick - 1
                            );
                            var filtered = Vector2.Lerp(teammate.pipPoint, point, weight);
                            // A lateral pan must not cancel vertical step damping.
                            if (steadyWalk && teammate.pipFrame == tick - 1)
                                filtered.y = HudRules.WalkBadgeY(
                                    teammate.pipPoint.y,
                                    point.y,
                                    Time.unscaledDeltaTime
                                );
                            teammate.pipPoint = filtered;
                            teammate.pipFrame = tick;
                        }
                        x = teammate.pipPoint.x;
                        y = teammate.pipPoint.y;
                        alpha = Math.Min(alpha, HudRules.LensAlpha(x - cx, y - cy, r, true));
                        if (alpha <= 0)
                            continue;
                    }
                }
                if (alpha <= 0)
                {
                    var outside = cam.WorldToViewportPoint(pos);
                    if (
                        !HudRules.BadgePoint(
                            outside.x,
                            outside.y,
                            outside.z,
                            width,
                            height,
                            0,
                            0,
                            0,
                            out x,
                            out y
                        )
                    )
                        continue;
                    if (ads)
                        y -= 11;
                    alpha = optic ? HudRules.LensAlpha(x - cx, y - cy, r, false) : 1;
                }
                if (alpha <= 0 || y < 9)
                    continue;
                BattleUI.color = new Color(.01f, .04f, .06f, .9f * alpha);
                var mask = BadgeMask();
                BattleUI.DrawTexture(new Rect(x - 8, y - 9, 16, 9), mask);
                BattleUI.color = new Color(tint.r, tint.g, tint.b, tint.a * alpha);
                BattleUI.DrawTexture(new Rect(x - 5, y - 8, 10, 6), mask);
            }
        }
        catch (Exception e)
        {
            if (!badgeWarning)
            {
                Debug.LogWarning("[Resonance HUD] ADS badge " + e.Message);
            }
            badgeWarning = true;
        }
        finally
        {
            BattleUI.color = saved;
        }
    }

    static void DrawSquadIndicators(Camera cam)
    {
        if (!liveMates || friends.Count == 0)
        {
            return;
        }
        if (IsAimingDownSights())
        {
            if (!BattleUI.Active)
            {
                TeamBadges(cam, true);
            }
            return;
        }
        foreach (var teammate in friends)
        {
            if (teammate.present && teammate.actor && teammate.Far())
            {
                TeamBadges(cam, false);
                break;
            }
        }
        if (!BattleUI.Active)
        {
            PaintCurrentOutline(cam);
        }
    }

    // The current camera mask only exists after onPostRender. Never queue it on the earlier Canvas pass.
    static void PaintCurrentOutline(Camera cam)
    {
        if (
            !cam
            || !silhouette
            || !HudRules.FreshOutline(
                outlinedFrame,
                Time.frameCount,
                outlineCamera,
                cam.GetInstanceID(),
                silhouette.width,
                silhouette.height,
                Screen.width,
                Screen.height
            )
        )
        {
            return;
        }
        var prior = BattleUI.matrix;
        var color = BattleUI.color;
        try
        {
            BattleUI.color = Ink(Shade.Outline, new Color(.35f, 1, .86f, .84f));
            BattleUI.matrix = Matrix4x4.identity;
            BattleUI.DrawTextureWithTexCoords(outlineRect, silhouette, new Rect(0, 0, 1, 1));
        }
        finally
        {
            BattleUI.matrix = prior;
            BattleUI.color = color;
        }
    }
}

public static partial class HudRules
{
    // Match the original ten-band falloff continuously across the visible silhouette.
    public static void FadeReserve(Span<byte> rgba, int stride, int left, int width)
    {
        for (int x = 0; x < stride; x++)
        {
            float opacity = Math.Clamp(1.545f - 1.9f * (x - left + .5f) / width, 0f, 1f);
            if (opacity >= 1)
            {
                continue;
            }
            for (int i = 4 * x + 3; i < rgba.Length; i += 4 * stride)
            {
                rgba[i] = (byte)(rgba[i] * opacity + .5f);
            }
        }
    }

    public static float SprintVisibility(float value, bool sprint, float dt) =>
        Math.Clamp(value + Math.Max(0, dt) * (sprint ? -1f / .24f : 1f / .16f), 0, 1);

    public static float LensBlend(float dx, float dy, float dt, bool continuous)
    {
        if (!continuous || dx * dx + dy * dy > 144)
            return 1;
        return 1 - MathF.Exp(-32 * Math.Max(0, dt));
    }

    public static float WalkBadgeY(float previous, float current, float dt)
    {
        float delta = previous - current;
        float release = EaseTurn(Math.Clamp((Math.Abs(delta) - 14) / 12, 0, 1));
        return current
            + Math.Clamp(delta * MathF.Exp(-5 * Math.Max(0, dt)), -10, 10) * (1 - release);
    }

    public static float PipBlend(float distanceSq, float dt, bool continuous)
    {
        if (!continuous || distanceSq >= 18 * 18)
            return 1;
        float follow = EaseTurn(Math.Clamp((MathF.Sqrt(distanceSq) - 4) / 14, 0, 1));
        return 1 - (1 - follow) * MathF.Exp(-26 * Math.Max(0, dt));
    }

    public static float LensAlpha(float dx, float dy, float radius, bool inside)
    {
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        float margin = inside ? radius - distance - 12 : distance - radius - 15;
        return EaseTurn(margin / Math.Clamp(radius * .08f, 6, 18));
    }

    public static float BadgeBlend(float deltaSq, float dt, bool continuous)
    {
        if (!continuous || deltaSq > .09f)
        {
            return 1;
        }
        float rate = 8 + 42 * Math.Clamp((deltaSq - .0025f) / .02f, 0, 1);
        return 1 - MathF.Exp(-rate * Math.Max(0, dt));
    }

    public static bool BadgePoint(
        float u,
        float v,
        float z,
        float w,
        float h,
        float cx,
        float cy,
        float radius,
        out float x,
        out float y
    )
    {
        x = u * w;
        y = (1 - v) * h;
        if (!(z > 0 && u >= 0 && u <= 1 && v >= 0 && v <= 1))
        {
            return false;
        }
        if (radius > 0)
        {
            float dx = (2 * u - 1) * radius,
                dy = (1 - 2 * v) * radius;
            if (radius <= 12 || dx * dx + dy * dy > (radius - 12) * (radius - 12))
            {
                return false;
            }
            x = cx + dx;
            y = cy + dy;
        }
        return x >= 8 && x <= w - 8 && y >= 9 && y <= h - 1;
    }

    // The middle +/- 3 degrees keep the symmetric marker.
    public static int PinSide(float offset) =>
        offset < -13.5f ? -1
        : offset > 13.5f ? 1
        : 0;

    public static float PinDistance(float x, float y, int count, int side = 0)
    {
        float u = Math.Abs(x),
            v = Math.Abs(y);
        float a = Math.Max(0, (u + v) * .707107f - 2.25f),
            b = Math.Max(0, Math.Abs(u - v) * .707107f - 2.25f);
        float d = MathF.Sqrt(a * a + b * b) - 1.65f;
        if (side * x < 0)
        {
            return d;
        }
        for (int i = 0; i < count - 1; i++)
        {
            float dx = u - (11.6f + 5 * i);
            float t = Math.Clamp((v - dx) * .5f, 0, 3.6f);
            d = Math.Min(d, MathF.Sqrt((dx + t) * (dx + t) + (v - t) * (v - t)) - .9f);
        }
        return d;
    }

    static float PinExtent((float x, int count, int alert) p, int side) =>
        p.count == 1 || PinSide(p.x) * side < 0 ? 5 : 12.5f + 5 * (p.count - 2);

    public static void AddPin(List<(float x, int count, int alert)> pins, float x, int alert = 0)
    {
        int at = 0;
        while (at < pins.Count && pins[at].x < x)
        {
            at++;
        }
        pins.Insert(at, (x, 1, alert));
    }

    public static void MergePins(List<(float x, int count, int alert)> pins)
    {
        // Merge closest collisions first. Recheck after the footprint grows.
        while (pins.Count > 1)
        {
            int best = -1;
            float gap = float.MaxValue;
            for (int i = 1; i < pins.Count; i++)
            {
                var a = pins[i - 1];
                var b = pins[i];
                float dx = b.x - a.x;
                if (dx < gap && dx < PinExtent(a, 1) + PinExtent(b, -1) + 2)
                {
                    gap = dx;
                    best = i;
                }
            }
            if (best < 0)
            {
                return;
            }
            var l = pins[best - 1];
            var r = pins[best];
            int n = l.count + r.count;
            pins[best - 1] = (
                (l.x * l.count + r.x * r.count) / n,
                Math.Min(n, 4),
                Math.Max(l.alert, r.alert)
            );
            pins.RemoveAt(best);
        }
    }
}

public static partial class HudRules
{
    public static bool WarnDigit(float dir, float offset) =>
        Math.Abs(Math.Clamp(dir, -60, 60) - offset) <= 15;

    public static float AlertBearing(float dx, float dz)
    {
        if (!float.IsFinite(dx) || !float.IsFinite(dz) || !(dx * dx + dz * dz > .0001f))
        {
            return float.NaN;
        }
        return Bearing((int)MathF.Round(MathF.Atan2(-dx, -dz) * 12 / MathF.PI) * 15);
    }

    // Coordinates are in HUD units. A transparent border keeps mip filters away from the shape.
    public static byte DialCoverage(int kind, float x, float y, float width, float height)
    {
        float d = kind switch
        {
            0 => Math.Abs(y - DialBend(x)) - .57f,
            1 => Math.Max(-y, (Math.Abs(x) + y * .82f - 5.7f) * .774f),
            2 => Math.Abs(y) - height * .5f,
            _ => Math.Max(Math.Abs(x) - width * .5f, Math.Abs(y) - height * .5f),
        };
        return (byte)(255 * Math.Clamp(.5f - d / .65f, 0, 1) + .5f);
    }

    public static float DialBend(float dx) => dx * dx * (18f / 72900f);

    public static float CompassEdge(float offset) =>
        1f - .84f * EaseTurn((Math.Abs(offset) - 145f) / 125f);

    public static int FriendAlert(bool hurt, bool critical, bool firing) =>
        hurt ? 3
        : critical ? 2
        : firing ? 1
        : 0;
}

static partial class Hud
{
    static readonly (float until, float dir)[] incoming = new (float, float)[3];
    static readonly (float until, Vector3 pos)[] lost = new (float, Vector3)[4];
    static int incomingAt,
        lostAt;

    static void ClearEvents()
    {
        Array.Clear(incoming, 0, incoming.Length);
        Array.Clear(lost, 0, lost.Length);
        liveMates = false;
        readCursor = 0;
        nextExitCheck = 0;
        cachedExits = null;
        humanPlayers = null;

        incomingAt = lostAt = 0;
    }

    static void TrackEvent(Player p, bool fire)
    {
        if (!Plugin.compass.Value || !Plugin.markers.Value)
        {
            return;
        }
        foreach (var teammate in friends)
        {
            if (teammate.present && teammate.actor == p)
            {
                float t = Time.unscaledTime;
                if (fire)
                {
                    teammate.fireUntil = t + .8f;
                }
                else
                {
                    teammate.hurtUntil = t + 1;
                }

                return;
            }
        }
    }

    static void Incoming(Player p, DamageInfo info)
    {
        if (
            !me
            || !p
            || info == null
            || !Plugin.compass.Value
            || info.DamageType != EDamageType.Bullet
            || !(info.Damage > 0 || info.DidArmorDamage > 0)
        )
        {
            return;
        }
        if (p != me)
        {
            TrackEvent(p, false);
            return;
        }
        var d = info.Direction;
        float angle = HudRules.AlertBearing(d.x, d.z);
        if (float.IsNaN(angle))
        {
            return;
        }
        float t = Time.unscaledTime;
        foreach (var a in incoming)
        {
            if (a.until > t + 1.39f && a.dir == angle)
            {
                return;
            }
        }
        incoming[incomingAt++ % 3] = (t + 1.45f, angle);
    }

    static void NoteLoss(Friend f)
    {
        try
        {
            if (
                !Plugin.markers.Value
                || !Plugin.compass.Value
                || !f.actor
                || f.actor.HealthController?.IsAlive != false
            )
            {
                return;
            }
            var pos = f.actor.Position;
            lost[lostAt++ % 4] = (now + 1.6f, pos);
        }
        catch (Exception e)
        {
            Plugin.Warn(e);
        }
    }

    static bool inverted;

    static float CompassY(float y, float height = 0) => inverted ? 110 - y - height : y;

    static float HitDigit(float offset, float t)
    {
        float strength = 0;
        foreach (var a in incoming)
        {
            if (a.until <= t)
            {
                continue;
            }
            float dir = HudRules.Offset(bearing, a.dir);
            if (HudRules.WarnDigit(dir, offset))
            {
                strength = Math.Max(strength, Mathf.SmoothStep(0, 1, (a.until - t) / .48f));
            }
        }
        return strength;
    }

    static void DrawEvents(float cx, float h)
    {
        float t = Time.unscaledTime;
        var prior = BattleUI.color;
        if (Plugin.markers.Value)
        {
            foreach (var entry in lost)
            {
                if (entry.until <= t)
                {
                    continue;
                }
                var dir = entry.pos - me.Position;
                float x =
                    cx
                    + Mathf.Clamp(
                        HudRules.Offset(bearing, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg),
                        -60,
                        60
                    ) * 4.5f;
                var matrix = BattleUI.matrix;
                try
                {
                    BattleUI.matrix =
                        matrix
                        * Matrix4x4.TRS(
                            new Vector3(
                                x,
                                CompassY(
                                    (Plugin.compassDesign.Value is 1 or 3) && Math.Abs(x - cx) < 48
                                        ? h - 11
                                        : h - 84
                                ),
                                0
                            ),
                            Quaternion.Euler(0, 0, 45),
                            Vector3.one
                        );
                    float opacity = Math.Min(1, (entry.until - t) * 2);
                    DrawRectangle(-6, -1, 12, 2, 0xb6c0c3, opacity);
                    DrawRectangle(-1, -6, 2, 12, 0xb6c0c3, opacity);
                }
                finally
                {
                    BattleUI.matrix = matrix;
                }
            }
        }
        BattleUI.color = prior;
    }
}

static partial class Hud
{
    static System.Collections.Generic.ICollection<int> cachedExits;
    static System.Collections.IList humanPlayers;
    static System.Reflection.PropertyInfo humans;
    static readonly object[] coopArgs = new object[1];
    static System.Reflection.MethodInfo findCoop;
    static System.Reflection.FieldInfo networkId;
    static System.Reflection.PropertyInfo exits;
    static bool checkedCoop;

    static System.Collections.Generic.ICollection<int> Extracted()
    {
        if (cachedExits != null)
        {
            return cachedExits;
        }
        if (!checkedCoop)
        {
            checkedCoop = true;
            var handler = Type.GetType("Fika.Core.Main.Components.CoopHandler, Fika.Core", false);
            if (handler == null)
            {
                return null;
            }
            findCoop = handler.GetMethod("TryGetCoopHandler");
            humans = handler.GetProperty("HumanPlayers");
            exits = handler.GetProperty("ExtractedPlayers");
            networkId = Type.GetType("Fika.Core.Main.Players.FikaPlayer, Fika.Core", false)
                ?.GetField(
                    "NetId",
                    System.Reflection.BindingFlags.Instance
                        | System.Reflection.BindingFlags.Public
                        | System.Reflection.BindingFlags.NonPublic
                );
        }
        if (findCoop == null || networkId == null || exits == null)
        {
            return null;
        }
        try
        {
            if (findCoop.Invoke(null, coopArgs) is true && coopArgs[0] != null)
            {
                humanPlayers = humans?.GetValue(coopArgs[0]) as System.Collections.IList;
                return cachedExits =
                    exits.GetValue(coopArgs[0]) as System.Collections.Generic.ICollection<int>;
            }
        }
        catch (Exception e)
        {
            findCoop = null;
            Plugin.Warn(e);
        }
        finally
        {
            coopArgs[0] = null;
        }
        return null;
    }

    static int? NetId(Player p)
    {
        try
        {
            if (networkId?.DeclaringType?.IsInstanceOfType(p) == true)
            {
                return (int?)networkId.GetValue(p);
            }
            if (humanPlayers != null)
            {
                for (int i = 0; i < humanPlayers.Count; i++)
                {
                    if (humanPlayers[i] is Player q && q && q.Pointer == p.Pointer)
                    {
                        return (int?)networkId.GetValue(q);
                    }
                }
            }
            return null;
        }
        catch (Exception e)
        {
            networkId = null;
            Plugin.Warn(e);
            return null;
        }
    }

    static void ExitCard(Friend f, float x, float y, float age)
    {
        var old = BattleUI.matrix;
        try
        {
            float center = y + 26;
            float k = HudRules.ExitScale(age);
            if (k > .015f)
            {
                BattleUI.matrix =
                    old
                    * Matrix4x4.TRS(
                        new Vector3(0, center * (1 - k), 0),
                        Quaternion.identity,
                        new Vector3(1, k, 1)
                    );
                DrawRectangle(x + 25, y, 215, 29, 0x071013, .85f);
                DrawRectangle(x + 29, y + 29, 211, 5, 0x91f5d5);
                BattleUI.color = new Color(.57f, 1, .84f);
                BattleUI.DrawTexture(new Rect(x, y, 40, 34), SlantedTab());
                BarLabel(x + 6, y + 17, 32, f.number, 18, new Color(.04f, .1f, .12f));
                DrawReadout(x + 45, y + 3, 118, f.nick ?? "—", 16);
                DrawReadout(
                    x + 164,
                    y + 4,
                    72,
                    Plugin.Localize("EXFIL", "已撤离", "Вышел"),
                    13,
                    0x91f5d5,
                    1,
                    true,
                    TextAnchor.MiddleRight
                );
                DrawRectangle(x + 30, y + 34, 66, 18, 0x071217, .74f);
                DrawReadout(
                    x + 31,
                    y + 33,
                    64,
                    f.limit > 0 ? f.health : "—",
                    12,
                    White,
                    1,
                    true,
                    TextAnchor.MiddleCenter
                );
                if (age < .54f)
                {
                    DrawRectangle(x + age * 440, y, 2, 34, White, .85f);
                }
            }
            BattleUI.matrix = old;
            if (age > 1.15f)
            {
                float alpha =
                    Mathf.SmoothStep(0, 1, (age - 1.15f) / .19f)
                    * Mathf.SmoothStep(1, 0, (age - 1.69f) / .17f);
                float w = Mathf.SmoothStep(240, 3, (age - 1.4f) / .28f);
                DrawRectangle(x + 120 - w / 2, center - 3, w, 6, 0x70ffe1, alpha * .28f);
                DrawRectangle(x + 120 - w / 2, center - 1, w, 2, 0xd5fff9, alpha);
                DrawRectangle(x + 118, center - 2, 4, 4, White, alpha);
            }
        }
        finally
        {
            BattleUI.matrix = old;
        }
    }
}

public static partial class HudRules
{
    public static float ExitScale(float age) =>
        1 - EaseTurn(Math.Clamp((age - 1.13f) / .24f, 0, 1));

    public static float ExitGap(float age) =>
        62 * (1 - EaseTurn(Math.Clamp((age - 1.73f) / .34f, 0, 1)));
}

static partial class Hud
{
    static Texture2D pulseCircle;

    static Texture2D PulseRing()
    {
        if (pulseCircle)
        {
            return pulseCircle;
        }
        var pixels = new Color[64 * 64];
        for (int x = 0; x < 64; x++)
        {
            for (int y = 0; y < 64; y++)
            {
                float a = x - 31.5f,
                    b = y - 31.5f;
                pixels[y * 64 + x] = new Color(
                    1,
                    1,
                    1,
                    Mathf.Clamp01(2 - Math.Abs(Mathf.Sqrt(a * a + b * b) - 29))
                );
            }
        }
        pulseCircle = new Texture2D(64, 64, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
        };
        pulseCircle.SetPixels(pixels);
        pulseCircle.Apply(true, true);
        return pulseCircle;
    }
}

public static partial class HudRules
{
    public static bool Distant(bool far, float squared) => squared > (far ? 95 * 95 : 100 * 100);
}
