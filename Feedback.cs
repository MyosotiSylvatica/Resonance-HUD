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
        "headkill",
        "armorhit",
    };
    static readonly AudioClip[] clips = new AudioClip[files.Length];
    static UnityWebRequest request;
    static AudioSource source;
    static GameObject audioRoot;
    static bool stopped,
        refreshAfterRaid;

    static void DestroyAudioRoot()
    {
        if (audioRoot)
        {
            UnityEngine.Object.Destroy(audioRoot);
        }
        audioRoot = null;
        source = null;
        appliedVolume = -1;
    }

    static void EnsureSource()
    {
        if (source && audioRoot)
        {
            return;
        }
        DestroyAudioRoot();
        audioRoot = new GameObject("ResonanceHUD.Audio");
        UnityEngine.Object.DontDestroyOnLoad(audioRoot);
        source = audioRoot.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0;
        source.loop = false;
        source.priority = 8;
        source.ignoreListenerPause = true;
        source.volume = 1f;
    }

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

    // At most one observation per real sound type per session. Preview plays are separate.
    static int reportedCues;
    static int pendingProbe = -1;
    static int queuedKills;
    static float recoverAfter;
    static readonly float[] waiting = new float[files.Length];

    // Keep the source, but rebuild menu clips after the local player becomes available.
    static readonly string[] wavePaths = new string[files.Length];
    static readonly int[] attempts = new int[files.Length];
    static readonly float[] due = new float[files.Length];
    static int repairMask;

    internal static void RaidStarted()
    {
        reload = true;
        failed = false;
        Debug.Log("[Resonance HUD] local player ready; audio rebuild queued");
        audition = pendingProbe = -1;
        reportedCues = 0;
        if (source)
        {
            source.Stop();
        }
    }

    internal static void RaidEnded()
    {
        ClearPendingSounds();
        audition = pendingProbe = -1;
        if (source)
        {
            source.Stop();
        }
        reload |= refreshAfterRaid;
        refreshAfterRaid = false;
        failed = false;
        recoverAfter = 0;
        Debug.Log(
            $"[Resonance HUD] audio session queued={queued} submitted={played} kill={kills} killQueued={queuedKills} ui={native} local={loaded}"
        );
        queued = played = kills = native = queuedKills = 0;
        routeWarning = false;
    }

    static readonly bool[] local = new bool[files.Length];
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
        : next < clips.Length ? Plugin.Localize("Loading", "加载中", "Загрузка")
        : loaded == 0 ? Plugin.Localize("Built-in", "内置", "Встроенные")
        : Plugin.Localize("Local audio", "本地音效", "Свои звуки") + $" {loaded}/{clips.Length}";

    internal static void QueueSound(int kind)
    {
        if (!Enabled)
        {
            return;
        }
        queued++;
        if (kind is 3 or 5)
        {
            queuedKills++;
        }
        if (kind == 4)
        {
            own = true;
        }
        else
        {
            static int Priority(int cue) =>
                cue switch
                {
                    6 => 1,
                    0 => 0,
                    -1 => -1,
                    _ => cue + 1,
                };
            if (Priority(kind) > Priority(pending))
                pending = kind;
        }
    }

    internal static void ClearPendingSounds()
    {
        pending = -1;
        own = false;
    }

    // Diagnostics run only on first submissions and explicit previews, never on idle frames.
    static Il2CppStructArray<float> probe;
    static float probeStart,
        nextProbe,
        outputPeak;
    static bool observedPlaying;

    static float ReadPeak()
    {
        float peak = 0;
        for (int i = 0; i < probe.Length; i++)
        {
            peak = Math.Max(peak, Math.Abs(probe[i]));
        }
        return peak;
    }

    static void CheckOutput()
    {
        float now = Time.unscaledTime;
        if (now < nextProbe)
        {
            return;
        }
        try
        {
            if (!source)
            {
                pendingProbe = -1;
                return;
            }
            observedPlaying |= source.isPlaying;
            source.GetOutputData(probe, 0);
            outputPeak = Math.Max(outputPeak, ReadPeak());
            nextProbe = now + .024f;
            if (now - probeStart < .12f)
            {
                return;
            }
            int id = pendingProbe;
            pendingProbe = -1;
            Debug.Log(
                $"[Resonance HUD] source window preview={probePreview} cue={files[id]} playing={observedPlaying} peak={outputPeak:F5} virtual={source.isVirtual} priority={source.priority} mute={source.mute} enabled={source.enabled} listener={AudioListener.volume:F2} paused={AudioListener.pause}"
            );
        }
        catch (Exception error)
        {
            pendingProbe = -1;
            Debug.LogWarning("[Resonance HUD] audio output probe unavailable: " + error.Message);
        }
    }

    static bool probePreview;

    static void BeginProbe(int id, bool preview)
    {
        try
        {
            probe ??= new Il2CppStructArray<float>(1024);
            if (pendingProbe < 0 || (!preview && (probePreview || id == 3)))
            {
                probePreview = preview;
                pendingProbe = id;
                probeStart = nextProbe = Time.unscaledTime;
                outputPeak = 0;
                observedPlaying = false;
            }
            float peak = clips[id].GetData(probe, 0) ? ReadPeak() : -1;
            if (peak < 0 && (repairMask & (1 << id)) == 0)
                ValidatePcm(id);
            Debug.Log(
                $"[Resonance HUD] clip preview={preview} cue={files[id]} firstBlockPeak={peak:F5}"
            );
        }
        catch (Exception error)
        {
            Debug.LogWarning("[Resonance HUD] clip probe unavailable: " + error.Message);
        }
    }

    internal static void UpdateAudio()
    {
        if (!Enabled)
        {
            if (!stopped)
            {
                if (source)
                    source.Stop();
                stopped = true;
                ClearPendingSounds();
                audition = pendingProbe = -1;
            }
            return;
        }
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
            if (pendingProbe >= 0)
            {
                CheckOutput();
            }
            stopped = false;
            int volume = Plugin.volume.Value;
            if (
                !failed
                && next >= clips.Length
                && warm == clips.Length
                && repairMask == 0
                && !own
                && pending < 0
                && audition < 0
                && volume == appliedVolume
            )
            {
                return;
            }
            EnsureSource();
            if (!source.enabled)
            {
                source.enabled = true;
            }
            if (source.mute)
            {
                source.mute = false;
            }
            if (Math.Abs(source.volume - 1f) > .001f)
            {
                source.volume = 1f;
            }
            appliedVolume = volume;
            if (next < clips.Length)
            {
                LoadNextSound();
            }
            else if (warm < clips.Length && !own && pending < 0 && audition < 0)
            {
                EnsureClip(warm);
                ValidatePcm(warm++);
            }
            else if (repairMask != 0 && !own && pending < 0 && audition < 0)
            {
                RepairOne();
            }
            // Merge duplicate damage callbacks within this update only. Do not suppress
            // the next update's hit when callbacks arrive less than 34 ms apart.
            if (audition >= 0 && next > audition)
            {
                if (TryPlaySound(audition, true))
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
            DestroyAudioRoot();
            if (Time.unscaledTime >= recoverAfter)
            {
                reload = true;
                recoverAfter = Time.unscaledTime + 10;
            }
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
        refreshAfterRaid = false;
        repairMask = 0;
        Array.Clear(attempts, 0, attempts.Length);
        Array.Clear(wavePaths, 0, wavePaths.Length);
        Array.Clear(backup, 0, backup.Length);
        Array.Clear(nextRestore, 0, nextRestore.Length);
        reportedCues = 0;
        pendingProbe = -1;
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
        }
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

    internal static float[] DecodeWave(byte[] bytes, out int rate, out int channels)
    {
        using var input = new MemoryStream(bytes);
        using var reader = new BinaryReader(input);
        if (reader.ReadUInt32() != 0x46464952)
            throw new InvalidDataException("Missing RIFF");
        long end = 8L + reader.ReadUInt32();
        if (end > bytes.Length || reader.ReadUInt32() != 0x45564157)
            throw new InvalidDataException("Invalid WAVE");
        rate = channels = 0;
        int start = 0,
            size = 0,
            bits = 0,
            format = 0;
        while (input.Position + 8 <= end)
        {
            uint tag = reader.ReadUInt32();
            int length = reader.ReadInt32();
            long limit = input.Position + length;
            if (length < 0 || limit > end)
                throw new InvalidDataException("Invalid chunk size");
            if (tag == 0x20746D66 && length >= 16)
            {
                format = reader.ReadUInt16();
                channels = reader.ReadUInt16();
                rate = reader.ReadInt32();
                reader.ReadUInt32();
                int alignment = reader.ReadUInt16();
                bits = reader.ReadUInt16();
                if (alignment != channels * bits / 8)
                    throw new InvalidDataException("Invalid alignment");
            }
            if (tag == 0x61746164)
            {
                start = (int)input.Position;
                size = length;
            }
            input.Position = limit + (length & 1);
        }
        if (!(format == 1 && bits is 8 or 16 or 24 or 32 || format == 3 && bits == 32))
            throw new InvalidDataException("Unsupported WAV encoding");
        int stride = channels * bits / 8;
        if (
            channels is < 1 or > 2
            || rate is < 8000 or > 192000
            || size <= 0
            || size % stride != 0
            || size / stride > rate * 5
        )
            throw new InvalidDataException("Invalid WAV dimensions");
        input.Position = start;
        var data = new float[size / (bits / 8)];
        for (int i = 0; i < data.Length; ++i)
        {
            float sample = bits switch
            {
                8 => (reader.ReadByte() - 128) / 128f,
                16 => reader.ReadInt16() / 32768f,
                24 => (reader.ReadUInt16() | (reader.ReadSByte() << 16)) / 8388608f,
                _ => format == 3 ? reader.ReadSingle() : reader.ReadInt32() / 2147483648f,
            };
            if (!float.IsFinite(sample))
                throw new InvalidDataException("Invalid sample");
            data[i] = Math.Clamp(sample, -1f, 1f);
        }
        return data;
    }

    static readonly (float[] data, int channels, int rate)[] backup = new (float[], int, int)[
        files.Length
    ];
    static readonly float[] nextRestore = new float[files.Length];
    static Il2CppStructArray<float> playbackProbe;

    static void LoadWave(string path, int id)
    {
        var data = DecodeWave(File.ReadAllBytes(path), out int rate, out int channels);
        InstallPcm(id, data, channels, rate);
        wavePaths[id] = path;
        if (!local[id])
            loaded++;
        local[id] = true;
        Debug.Log(
            $"[Resonance HUD] PCM {files[id]} frames={data.Length / channels} rate={rate} channels={channels} state={clips[id].loadState}"
        );
    }

    static void InstallPcm(int id, float[] data, int channels, int rate)
    {
        var clip = AudioClip.Create("HUD PCM " + id, data.Length / channels, channels, rate, false);
        try
        {
            clip.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            if (!clip.SetData((Il2CppStructArray<float>)data, 0))
                throw new InvalidOperationException("PCM SetData failed");
        }
        catch
        {
            UnityEngine.Object.Destroy(clip);
            throw;
        }
        if (clips[id])
            UnityEngine.Object.Destroy(clips[id]);
        clips[id] = clip;
        backup[id] = (data, channels, rate);
    }

    // The engine can drop sample data after warm-up without changing loadState.
    static void CheckBeforePlayback(int id)
    {
        var saved = backup[id];
        if (saved.data == null || Time.unscaledTime < nextRestore[id])
            return;
        playbackProbe ??= new Il2CppStructArray<float>(16);
        var clip = clips[id];
        if (clip && clip.loadState == AudioDataLoadState.Loading)
            return;
        if (clip && clip.loadState == AudioDataLoadState.Loaded && clip.GetData(playbackProbe, 0))
            return;
        nextRestore[id] = Time.unscaledTime + 1f;
        InstallPcm(id, saved.data, saved.channels, saved.rate);
        repairMask &= ~(1 << id);
        reportedCues &= ~(1 << id);
        Debug.Log(
            $"[Resonance HUD] restored before playback {files[id]} readable={clips[id].GetData(playbackProbe, 0)}"
        );
    }

    static void ValidatePcm(int id)
    {
        // Compressed OGG clips may play without supporting PCM readback.
        if (local[id] && wavePaths[id] == null)
            return;
        try
        {
            probe ??= new Il2CppStructArray<float>(1024);
            if (clips[id] && clips[id].GetData(probe, 0))
            {
                Debug.Log(
                    $"[Resonance HUD] PCM verified {files[id]} peak={ReadPeak():F5} retries={attempts[id]}"
                );
                return;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[Resonance HUD] PCM check " + ex.Message);
        }
        Debug.LogWarning($"[Resonance HUD] PCM unreadable {files[id]} retries={attempts[id]}");
        if (attempts[id] >= 2)
            return;
        due[id] = Time.unscaledTime + (attempts[id] == 0 ? .5f : 2f);
        repairMask |= 1 << id;
    }

    static void RepairOne()
    {
        for (int id = 0; id < clips.Length; id++)
        {
            if ((repairMask & (1 << id)) == 0 || Time.unscaledTime < due[id])
                continue;
            repairMask &= ~(1 << id);
            attempts[id]++;
            try
            {
                if (wavePaths[id] != null)
                {
                    LoadWave(wavePaths[id], id);
                }
                else
                {
                    if (clips[id])
                        UnityEngine.Object.Destroy(clips[id]);
                    clips[id] = null;
                    EnsureClip(id);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Resonance HUD] PCM repair " + files[id] + " " + ex.Message);
            }
            ValidatePcm(id);
            return;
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
                if (path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                {
                    LoadWave(path, next);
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
                    backup[next] = default;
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
            Debug.LogWarning("[Resonance HUD] audio file " + files[next] + " " + e.Message);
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
                // Keep the other clips and the playing source intact until the raid ends.
                refreshAfterRaid = true;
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
            InstallPcm(id, data, 1, rate);
        }
    }

    static bool TryPlaySound(int id, bool preview = false)
    {
        CheckBeforePlayback(id);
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
                    if (!preview)
                    {
                        native++;
                    }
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
            source.PlayOneShot(clips[id], Plugin.volume.Value * .01f);
        }
        if ((id is 3 or 5) && !preview)
        {
            kills++;
        }

        if (preview || (reportedCues & (1 << id)) == 0)
        {
            if (!preview)
            {
                reportedCues |= 1 << id;
            }
            if (!ui)
            {
                BeginProbe(id, preview);
            }
            Debug.Log(
                $"[Resonance HUD] audio submit {files[id]} ui={ui} preview={preview} local={local[id]} state={clips[id].loadState} gain={Plugin.volume.Value * .01f}"
            );
        }
        if (!preview)
        {
            played++;
        }
        return true;
    }

    internal static void ReleaseAudio()
    {
        request?.Dispose();
        request = null;
        DestroyAudioRoot();
        foreach (var clip in clips)
        {
            if (clip)
            {
                UnityEngine.Object.Destroy(clip);
            }
        }
    }
}
