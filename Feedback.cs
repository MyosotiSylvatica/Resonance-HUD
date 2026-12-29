// Resonance HUD | Copyright (c) 2026 Echo
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Networking;

namespace ResonanceHUD;

static class Feedback
{
    static readonly string[] files =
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
        killPrepared;
    static float retryAt,
        warnAt;
    internal static bool Enabled => Plugin.hitAudio.Value && Plugin.volume.Value > 0;
    internal static string Status =>
        failed ? Plugin.L("Unavailable", "不可用", "Недоступно")
        : next < 5 ? Plugin.L("Loading", "加载中", "Загрузка")
        : loaded == 0 ? Plugin.L("Built-in", "内置", "Встроенные")
        : Plugin.L("Local OGG", "本地 OGG", "Свои OGG") + $" {loaded}/5";

    internal static void Queue(int kind)
    {
        if (!Enabled)
            return;
        if (kind == 4)
            own = true;
        else
            pending = Math.Max(pending, kind);
    }

    internal static void Cancel()
    {
        pending = -1;
        own = false;
    }

    internal static void Tick(Overlay owner)
    {
        if (failed && Time.unscaledTime < retryAt)
        {
            Cancel();
            return;
        }
        try
        {
            if (!Enabled)
            {
                if (source && source.isPlaying)
                    source.Stop();
                return;
            }
            int volume = Plugin.volume.Value;
            if (
                !failed
                && next >= clips.Length
                && killPrepared
                && !own
                && pending < 0
                && volume == appliedVolume
            )
                return;
            if (!source)
            {
                appliedVolume = -1;
                source = owner.gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0;
                source.loop = false;
                source.priority = 32;
            }
            if (!source.enabled)
                source.enabled = true;
            if (volume != appliedVolume)
            {
                source.volume = volume * .01f;
                appliedVolume = volume;
            }
            if (next < 5)
                Load();
            else if (!killPrepared && !own && pending < 0)
            {
                killPrepared = true;
                EnsureClip(3);
            }
            // Merge duplicate damage callbacks within this update only. Do not suppress
            // the next update's hit when callbacks arrive less than 34 ms apart.
            if (pending >= 0)
                Play(pending);
            if (own)
                Play(4);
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
                UnityEngine.Object.Destroy(source);
            source = null;
            appliedVolume = -1;
        }
        finally
        {
            Cancel();
        }
    }

    static void Load()
    {
        try
        {
            if (request == null)
            {
                string path = Path.Combine(
                    Path.GetDirectoryName(typeof(Feedback).Assembly.Location),
                    "Sounds",
                    files[next] + ".ogg"
                );
                if (!File.Exists(path))
                {
                    next++;
                    return;
                }
                request = UnityWebRequestMultimedia.GetAudioClip(
                    new Uri(path).AbsoluteUri,
                    AudioType.OGGVORBIS
                );
                request.timeout = 5;
                request.SendWebRequest();
                return;
            }
            if (!request.isDone)
                return;
            if (string.IsNullOrEmpty(request.error))
            {
                var clip = DownloadHandlerAudioClip.GetContent(request);
                if (clip && clip.length > 0 && clip.length <= 5)
                {
                    if (clips[next])
                        UnityEngine.Object.Destroy(clips[next]);
                    clip.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                    clips[next] = clip;
                    loaded++;
                }
                else if (clip)
                    UnityEngine.Object.Destroy(clip);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Resonance HUD] OGG " + e.Message);
        }
        request?.Dispose();
        request = null;
        next++;
    }

    static void EnsureClip(int id)
    {
        if (!clips[id])
        {
            const int rate = 24000;
            var data = new float[
                id == 0 ? 2200
                : id == 1 ? 3400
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
                double hit = wave * Math.Exp(-t * (id == 0 ? 74 : 30));
                if (id == 2 || id == 4)
                    hit += noise * (Math.Exp(-t * 24) + .55 * Math.Exp(-Math.Abs(t - .051) * 75));
                if (id == 3 && t > .047)
                    hit += Math.Sin(2 * Math.PI * 1920 * (t - .047)) * Math.Exp(-(t - .047) * 26);
                data[n] = (float)(
                    .34
                    * (hit + tick)
                    * Math.Min(1, n / 8.0)
                    * Math.Min(1, (data.Length - n) / 120.0)
                );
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

    static void Play(int id)
    {
        EnsureClip(id);
        source.PlayOneShot(clips[id], 1f);
    }

    internal static void Stop()
    {
        request?.Dispose();
        request = null;
        if (source)
            UnityEngine.Object.Destroy(source);
        foreach (var clip in clips)
            if (clip)
                UnityEngine.Object.Destroy(clip);
    }
}
