// Coalesce hit callbacks in Update. The UI audio path falls back to a dedicated local source.
using System;
using System.IO;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Networking;

namespace ResonanceHUD;

static class Feedback
{
    internal static readonly string[] files =
    {
        "mwhitmarker",
        "headmarker",
        "breakarmorr",
        "newkillmarker",
        "breakarmorself",
    };
    static readonly AudioClip[] clips = new AudioClip[5];
    static UnityWebRequest request;
    static AudioSource source;
    static int appliedVolume = -1,
        next,
        loaded,
        pending = -1;
    static bool own,
        failed,
        reload;
    static int warm,
        played,
        queued,
        kills,
        native;
    static bool routeWarning;
    static float recoverAfter;
    static readonly float[] waiting = new float[5];

    internal static void RaidEnded()
    {
        ClearPendingSounds();
        audition = -1;
        reload = true;
        failed = false;
        recoverAfter = 0;
        Debug.Log(
            $"[Resonance HUD] audio session queued={queued} submitted={played} kill={kills} ui={native} local={loaded}"
        );
        queued = played = kills = native = 0;
        routeWarning = false;
    }

    static readonly bool[] local = new bool[5];
    static int audition = -1;

    internal static void Preview(int id)
    {
        if (Enabled)
        {
            audition = id;
        }
    }

    internal static string State(int id) =>
        failed || reload || next <= id ? Status
        : local[id] ? Plugin.Localize("Local file", "本地文件", "Файл")
        : Plugin.Localize("Built-in", "内置", "Встроенный");

    static float retryAt,
        warnAt;
    internal static bool Enabled => Plugin.hitAudio.Value && Plugin.volume.Value > 0;
    internal static string Status =>
        failed ? Plugin.Localize("Unavailable", "不可用", "Недоступно")
        : next < 5 ? Plugin.Localize("Loading", "加载中", "Загрузка")
        : loaded == 0 ? Plugin.Localize("Built-in", "内置", "Встроенные")
        : Plugin.Localize("Local audio", "本地音效", "Свои звуки") + $" {loaded}/5";

    internal static void QueueSound(int kind)
    {
        if (!Enabled)
        {
            return;
        }
        queued++;
        if (kind == 4)
        {
            own = true;
        }
        else
        {
            pending = Math.Max(pending, kind);
        }
    }

    internal static void ClearPendingSounds()
    {
        pending = -1;
        own = false;
    }

    internal static void UpdateAudio(Overlay owner)
    {
        int deferred = -1;
        bool deferSelf = false;
        if (failed && Time.unscaledTime < retryAt)
        {
            ClearPendingSounds();
            return;
        }
        try
        {
            if (reload)
            {
                reload = false;
                ResetFiles();
            }
            if (!Enabled)
            {
                audition = -1;
                if (source && source.isPlaying)
                {
                    source.Stop();
                }
                return;
            }
            int volume = Plugin.volume.Value;
            if (
                !failed
                && next >= clips.Length
                && warm == clips.Length
                && !own
                && pending < 0
                && audition < 0
                && volume == appliedVolume
            )
            {
                return;
            }
            if (!source)
            {
                appliedVolume = -1;
                source = owner.gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0;
                source.loop = false;
                source.priority = 32;
                source.ignoreListenerPause = true;
            }
            if (!source.enabled)
            {
                source.enabled = true;
            }
            if (source.mute)
            {
                source.mute = false;
            }
            if (volume != appliedVolume || Math.Abs(source.volume - volume * .01f) > .001f)
            {
                source.volume = volume * .01f;
                appliedVolume = volume;
            }
            if (next < 5)
            {
                LoadNextSound();
            }
            else if (warm < clips.Length && !own && pending < 0 && audition < 0)
            {
                EnsureClip(warm);
                warm++;
            }
            // Merge duplicate damage callbacks within this update only. Do not suppress
            // the next update's hit when callbacks arrive less than 34 ms apart.
            if (audition >= 0 && next > audition)
            {
                if (TryPlaySound(audition))
                {
                    audition = -1;
                }
            }
            if (pending >= 0 && !TryPlaySound(pending))
            {
                deferred = pending;
            }
            if (own && !TryPlaySound(4))
            {
                deferSelf = true;
            }
            failed = false;
        }
        catch (Exception e)
        {
            retryAt = Time.unscaledTime + (failed ? .25f : 0);
            failed = true;
            if (Time.unscaledTime >= warnAt)
            {
                warnAt = Time.unscaledTime + 10;
                Debug.LogWarning("[Resonance HUD] audio retry: " + e.Message);
            }
            if (source)
            {
                UnityEngine.Object.Destroy(source);
            }
            if (Time.unscaledTime >= recoverAfter)
            {
                reload = true;
                recoverAfter = Time.unscaledTime + 10;
            }
            source = null;
            appliedVolume = -1;
        }
        finally
        {
            pending = deferred;
            own = deferSelf;
        }
    }

    internal static void Reload()
    {
        reload = true;
        audition = -1;
    }

    static void ResetFiles()
    {
        Array.Clear(waiting, 0, waiting.Length);
        Array.Clear(local, 0, local.Length);
        if (request != null)
        {
            request.Abort();
            request.Dispose();
            request = null;
        }
        if (source)
        {
            source.Stop();
            UnityEngine.Object.Destroy(source);
        }
        source = null;
        appliedVolume = -1;
        next = loaded = warm = 0;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i])
            {
                UnityEngine.Object.Destroy(clips[i]);
            }
            clips[i] = null;
        }
    }

    static void LoadNextSound()
    {
        try
        {
            if (request == null)
            {
                string path = Plugin.SoundPath(next);
                if (!File.Exists(path) || new FileInfo(path).Length > 4194304)
                {
                    next++;
                    return;
                }
                request = UnityWebRequestMultimedia.GetAudioClip(
                    new Uri(path).AbsoluteUri,
                    path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
                        ? AudioType.WAV
                        : AudioType.OGGVORBIS
                );
                request.timeout = 5;
                request.SendWebRequest();
                return;
            }
            if (!request.isDone)
            {
                return;
            }
            if (string.IsNullOrEmpty(request.error))
            {
                var clip = DownloadHandlerAudioClip.GetContent(request);
                if (
                    clip
                    && clip.loadState != AudioDataLoadState.Failed
                    && clip.length > 0
                    && clip.length <= 5
                )
                {
                    if (clips[next])
                    {
                        UnityEngine.Object.Destroy(clips[next]);
                    }
                    clip.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                    clips[next] = clip;
                    local[next] = true;
                    loaded++;
                }
                else if (clip)
                {
                    UnityEngine.Object.Destroy(clip);
                }
            }
            if (!local[next])
            {
                Debug.LogWarning(
                    "[Resonance HUD] audio fallback " + files[next] + " " + request.error
                );
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Resonance HUD] audio file " + e.Message);
        }
        request?.Dispose();
        request = null;
        next++;
    }

    static void EnsureClip(int id)
    {
        var current = clips[id];
        if (current && current.loadState == AudioDataLoadState.Unloaded)
        {
            current.LoadAudioData();
        }
        bool timedOut = false;
        if (current && current.loadState == AudioDataLoadState.Loading)
        {
            if (waiting[id] == 0)
            {
                waiting[id] = Time.unscaledTime + .15f;
            }
            timedOut = Time.unscaledTime >= waiting[id];
        }
        else
        {
            waiting[id] = 0;
        }
        if (
            current
            && (
                timedOut
                || current.loadState == AudioDataLoadState.Failed
                || current.loadState == AudioDataLoadState.Unloaded
            )
        )
        {
            UnityEngine.Object.Destroy(current);
            clips[id] = null;
        }
        if (!clips[id])
        {
            waiting[id] = 0;
            if (local[id])
            {
                local[id] = false;
                loaded--;
                if (Time.unscaledTime >= recoverAfter)
                {
                    recoverAfter = Time.unscaledTime + 10;
                    reload = true;
                }
                Debug.LogWarning(
                    "[Resonance HUD] invalid local clip " + files[id] + "; using built-in"
                );
            }
            const int rate = 24000;
            var data = new float[
                id == 0 ? 3800
                : id == 1 ? 4200
                : 6300
            ];
            double f = id switch
            {
                0 => 1640,
                1 => 2360,
                2 => 920,
                3 => 1280,
                _ => 420,
            };
            var rng = new System.Random(37 + id);
            for (int n = 0; n < data.Length; n++)
            {
                double t = (double)n / rate,
                    noise = rng.NextDouble() * 2 - 1;
                double wave =
                    Math.Sin(2 * Math.PI * f * t * (1 - .68 * t))
                    + .38 * Math.Sin(2 * Math.PI * f * 1.61 * t);
                double tick = noise * Math.Exp(-t * 230);
                double hit =
                    wave
                    * Math.Exp(
                        -t
                            * (
                                id == 0 ? 32
                                : id == 3 ? 20
                                : 30
                            )
                    );
                if (id == 2 || id == 4)
                {
                    hit += noise * (Math.Exp(-t * 24) + .55 * Math.Exp(-Math.Abs(t - .051) * 75));
                }
                if (id == 3 && t > .047)
                {
                    hit += Math.Sin(2 * Math.PI * 1920 * (t - .047)) * Math.Exp(-(t - .047) * 17);
                }
                data[n] = (float)(
                    .34
                    * (hit + tick)
                    * Math.Min(1, n / 8.0)
                    * Math.Min(1, (data.Length - n) / 120.0)
                );
            }
            float peak = .001f;
            for (int n = 0; n < data.Length; n++)
            {
                peak = Math.Max(peak, Math.Abs(data[n]));
            }
            for (int n = 0; n < data.Length; n++)
            {
                data[n] *= .86f / peak;
            }
            var clip = AudioClip.Create("HUD feedback " + id, data.Length, 1, rate, false);
            if (!clip.SetData((Il2CppStructArray<float>)data, 0))
            {
                UnityEngine.Object.Destroy(clip);
                throw new InvalidOperationException("AudioClip.SetData failed");
            }
            clip.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            clips[id] = clip;
        }
    }

    static bool TryPlaySound(int id)
    {
        EnsureClip(id);
        if (clips[id].loadState == AudioDataLoadState.Loading)
        {
            return false;
        }
        bool ui = false;
        if (Plugin.gameAudio.Value)
        {
            try
            {
                var player = Comfort.Common.Singleton<EFT.UI.GUISounds>.Instance;
                if (player)
                {
                    player.PlaySound(clips[id], false, true, Plugin.volume.Value * .01f);
                    ui = true;
                    native++;
                }
            }
            catch (Exception ex)
            {
                if (!routeWarning)
                {
                    Debug.LogWarning("[Resonance HUD] UI audio fallback " + ex.Message);
                }
                routeWarning = true;
            }
        }
        if (!ui)
        {
            source.PlayOneShot(clips[id], 1f);
        }
        if (id == 3 && audition != id)
        {
            kills++;
        }
        if (audition == id || played == 0)
        {
            Debug.Log(
                $"[Resonance HUD] audio submit {files[id]} ui={ui} preview={audition == id} local={local[id]} state={clips[id].loadState} volume={source.volume}"
            );
        }
        played++;
        return true;
    }

    internal static void ReleaseAudio()
    {
        request?.Dispose();
        request = null;
        if (source)
        {
            UnityEngine.Object.Destroy(source);
        }
        foreach (var clip in clips)
        {
            if (clip)
            {
                UnityEngine.Object.Destroy(clip);
            }
        }
    }
}
