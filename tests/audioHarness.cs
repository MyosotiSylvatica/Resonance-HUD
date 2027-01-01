using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace Il2CppInterop.Runtime.InteropTypes.Arrays
{
    class Il2CppStructArray<T>
    {
        public T[] values;
        public int Length => values.Length;
        public T this[int index] => values[index];

        public Il2CppStructArray(int n)
        {
            values = new T[n];
        }

        public static explicit operator Il2CppStructArray<T>(T[] v) => new(v.Length) { values = v };
    }
}

namespace UnityEngine
{
    class Object
    {
        public static void DontDestroyOnLoad(Object o)
        {
            GameObject.persistent++;
        }

        bool dead;

        public static implicit operator bool(Object a) => a != null && !a.dead;

        public static void Destroy(Object a) => a.dead = true;
    }

    class Time
    {
        public static float unscaledTime;
    }

    class Debug
    {
        public static string summary;

        public static void Log(string s)
        {
            if (s.Contains("audio session"))
            {
                summary = s;
            }
        }

        public static void LogWarning(string s) => Console.WriteLine(s);
    }

    enum AudioDataLoadState
    {
        Loaded,
        Unloaded,
        Loading,
        Failed,
    }

    enum HideFlags
    {
        DontUnloadUnusedAsset,
    }

    enum AudioType
    {
        WAV,
        OGGVORBIS,
    }

    static class AudioListener
    {
        public static float volume => 1;
        public static bool pause => false;
    }

    class AudioClip : Object
    {
        public AudioDataLoadState loadState;
        public float length = .1f;
        public HideFlags hideFlags;

        public void LoadAudioData() { }

        float[] pcm;
        public static int checkedCues,
            builds,
            unreadable;
        int index;

        public bool SetData(Il2CppStructArray<float> a, int b)
        {
            builds++;
            pcm = (float[])a.values.Clone();
            double energy = 0;
            float peak = 0;
            foreach (float sample in pcm)
            {
                energy += sample * sample;
                peak = Math.Max(peak, Math.Abs(sample));
            }
            double rms = Math.Sqrt(energy / pcm.Length);
            if (!(peak > .8f && peak <= 1 && rms > .01))
            {
                throw new Exception("Invalid PCM");
            }
            if ((checkedCues & (1 << index)) == 0)
            {
                System.IO.Directory.CreateDirectory("bin/Defaults");
                using var writer = new System.IO.BinaryWriter(
                    System.IO.File.Create(
                        "bin/Defaults/"
                            + ResonanceHUD.Feedback.files[
                                index == 5 ? 3
                                : index == 6 ? 0
                                : index
                            ]
                            + ".wav"
                    )
                );
                writer.Write("RIFF"u8);
                writer.Write(36 + pcm.Length * 2);
                writer.Write("WAVEfmt "u8);
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(24000);
                writer.Write(48000);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write("data"u8);
                writer.Write(pcm.Length * 2);
                foreach (float sample in pcm)
                {
                    writer.Write((short)(sample * 32767));
                }
                Console.WriteLine($"PCM cue {index} peak={peak:F3} RMS={rms:F3}");
            }
            checkedCues |= 1 << index;
            return true;
        }

        public bool GetData(Il2CppStructArray<float> data, int offset)
        {
            if (index == 3 && unreadable > 0)
            {
                unreadable--;
                return false;
            }
            if (pcm == null)
            {
                return false;
            }
            Array.Copy(pcm, data.values, data.Length);
            return true;
        }

        public static AudioClip Create(string n, int a, int b, int c, bool d) =>
            new() { index = int.Parse(n.Substring(n.Length - 1)) };
    }

    class GameObject : Object
    {
        public static int created,
            persistent;

        public GameObject(string name)
        {
            created++;
        }

        public T AddComponent<T>()
            where T : new() => new();
    }

    class AudioSource : Object
    {
        public bool isPlaying = false,
            enabled,
            mute,
            loop,
            ignoreListenerPause,
            playOnAwake;
        public float volume,
            spatialBlend;
        public int priority;
        public static int count;
        public static float gain;
        public bool isVirtual => false;

        public void GetOutputData(Il2CppStructArray<float> a, int b) { }

        public static AudioClip last;
        public static AudioSource src;

        public void Stop()
        {
            isPlaying = false;
        }

        public void PlayOneShot(AudioClip c, float f)
        {
            if (!enabled || mute || volume <= 0 || !c || c.loadState != AudioDataLoadState.Loaded)
            {
                throw new Exception("bad audio");
            }
            gain = f;
            isPlaying = true;
            count++;
            last = c;
            src = this;
        }
    }
}

namespace UnityEngine.Networking
{
    class UnityWebRequest
    {
        public int timeout;
        public bool isDone => true;
        public string error => null;

        public void Dispose() { }

        public void Abort() { }

        public void SendWebRequest() { }
    }

    class UnityWebRequestMultimedia
    {
        public static UnityWebRequest GetAudioClip(string s, AudioType t) => new();
    }

    class DownloadHandlerAudioClip
    {
        public static AudioClip GetContent(UnityWebRequest r) => new();
    }
}

namespace Comfort.Common
{
    class Singleton<T>
    {
        public static T Instance;
    }
}

namespace EFT.UI
{
    class GUISounds : UnityEngine.Object
    {
        public static int total;

        public void PlaySound(AudioClip clip, bool single, bool common, float gain)
        {
            if (!clip || single || !common || Math.Abs(gain - .36f) > .001)
            {
                throw new Exception();
            }
            total++;
        }
    }
}

namespace ResonanceHUD
{
    class Plugin
    {
        public static (bool Value, int _) gameAudio = (true, 0);
        public static (bool Value, int _) hitAudio = (true, 0);
        public static (int Value, int _) volume = (36, 0);

        public static string Localize(string a, string b, string c) => a;

        static bool useWaves;

        public static string SoundPath(int n) =>
            useWaves
                ? "bin/Defaults/"
                    + Feedback.files[
                        n == 5 ? 3
                        : n == 6 ? 0
                        : n
                    ]
                    + ".wav"
            : n == 3 ? System.IO.Path.GetFullPath("Feedback.cs")
            : null;

        static void Main()
        {
            void Tick(int n = 1)
            {
                while (n-- > 0)
                {
                    Time.unscaledTime += .02f;
                    Feedback.UpdateAudio();
                }
            }
            int expected = 0;
            void Check(int add)
            {
                expected += add;
                if (AudioSource.count != expected)
                {
                    throw new Exception("expected " + expected + " actual " + AudioSource.count);
                }
            }
            for (int r = 0; r < 4; r++)
            {
                Tick(14);
                for (int i = 0; i < Feedback.files.Length; i++)
                {
                    Feedback.Preview(i);
                    Tick();
                    Check(1);
                }
                AudioSource.src.mute = true;
                AudioSource.src.enabled = false;
                Feedback.QueueSound(0);
                Feedback.QueueSound(3);
                Feedback.QueueSound(4);
                Tick();
                Check(2);
                AudioSource.last.loadState = AudioDataLoadState.Loading;
                Feedback.QueueSound(4);
                Tick();
                Check(0);
                AudioSource.last.loadState = AudioDataLoadState.Loaded;
                Tick();
                Check(1);
                AudioSource.last.loadState = AudioDataLoadState.Failed;
                Feedback.QueueSound(4);
                Tick();
                Check(1);
                AudioSource.last.loadState = AudioDataLoadState.Loading;
                Feedback.QueueSound(4);
                Tick(12);
                Check(1);
                Feedback.QueueSound(3);
                Tick();
                Check(1);
                UnityEngine.Object.Destroy(AudioSource.last);
                Feedback.QueueSound(3);
                Tick();
                Check(1);
                var prev = AudioSource.src;
                Feedback.RaidEnded();
                Tick();
                if (!prev || prev != AudioSource.src)
                {
                    throw new Exception("stale source");
                }
            }
            Tick(16);
            Comfort.Common.Singleton<EFT.UI.GUISounds>.Instance = new();
            Feedback.QueueSound(3);
            Tick();
            Feedback.Preview(0);
            Tick();
            Check(0);
            if (EFT.UI.GUISounds.total != 2)
            {
                throw new Exception("route");
            }
            Plugin.gameAudio.Value = false;
            Feedback.QueueSound(3);
            Tick();
            Check(1);
            for (int raid = 0; raid < 3; raid++)
            {
                Feedback.RaidEnded();
                Tick(16);
                for (int cue = 0; cue < Feedback.files.Length; cue++)
                {
                    Feedback.QueueSound(cue);
                    Tick();
                    Check(1);
                    Tick();
                    Check(0);
                }
                if (EFT.UI.GUISounds.total != 2)
                {
                    throw new Exception("Independent route reached UI mixer");
                }
            }
            Feedback.RaidEnded();
            Tick(16);
            Feedback.Preview(3);
            Tick();
            Check(1);
            var menuSource = AudioSource.src;
            Feedback.RaidStarted();
            Feedback.QueueSound(3);
            Tick();
            Check(1);
            if (!menuSource || menuSource != AudioSource.src)
            {
                throw new Exception("Source not replaced");
            }
            Feedback.RaidEnded();
            if (!Debug.summary.Contains("queued=1 submitted=1 kill=1 killQueued=1 ui=0"))
            {
                throw new Exception(Debug.summary);
            }
            Console.WriteLine("Preview excluded from combat counts and persistent source reused");
            if (GameObject.created != 1 || GameObject.persistent != 1)
            {
                throw new Exception("Unexpected audio roots");
            }
            Tick(32);
            long before = GC.GetAllocatedBytesForCurrentThread();
            Tick(100000);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            Console.WriteLine(
                $"Simulated idle updates=100000 allocated={bytes} bytes roots={GameObject.created}"
            );
            Plugin.volume.Value = 150;
            Feedback.QueueSound(3);
            Tick();
            Check(1);
            if (Math.Abs(AudioSource.gain - 1.5f) > .001f)
            {
                throw new Exception("Gain");
            }
            var retained = AudioSource.last;
            Feedback.RaidEnded();
            Tick(20);
            Feedback.RaidStarted();
            Feedback.QueueSound(3);
            Tick();
            Check(1);
            if (retained == AudioSource.last || retained)
            {
                throw new Exception("Old clip survived raid rebuild");
            }
            retained = AudioSource.last;
            var rootCount = GameObject.created;
            Feedback.Reload();
            Tick(20);
            if (GameObject.created != rootCount || retained)
            {
                throw new Exception("Explicit reload failed");
            }
            UnityEngine.Object.Destroy(AudioSource.src);
            Feedback.QueueSound(3);
            Tick();
            Check(1);
            if (GameObject.created != rootCount + 1 || !AudioSource.src)
            {
                throw new Exception("Source recovery failed");
            }
            Console.WriteLine(
                "Raid clip refresh, explicit reload and destroyed source recovery passed"
            );
            if (AudioClip.checkedCues != (1 << Feedback.files.Length) - 1)
            {
                throw new Exception("Missing cue");
            }
            foreach (string cue in Feedback.files[..5])
            {
                var wavBytes = System.IO.File.ReadAllBytes("bin/Defaults/" + cue + ".wav");
                var pcm = Feedback.DecodeWave(wavBytes, out int rate, out int channels);
                float peak = 0;
                foreach (float sample in pcm)
                    peak = Math.Max(peak, Math.Abs(sample));
                if (rate != 24000 || channels != 1 || Math.Abs(peak - .86f) > .001f)
                    throw new Exception("PCM mismatch " + cue);
                Array.Resize(ref wavBytes, wavBytes.Length - 1);
                try
                {
                    Feedback.DecodeWave(wavBytes, out _, out _);
                    throw new Exception("Truncated PCM accepted");
                }
                catch (System.IO.InvalidDataException) { }
            }
            if (AudioSource.src.priority != 8)
                throw new Exception("Source priority");
            Console.WriteLine("5 WAV round trips, truncation and priority passed");
            useWaves = true;
            int baseline = AudioClip.builds;
            AudioClip.unreadable = 1;
            Feedback.RaidStarted();
            for (int frame = 1; frame <= Feedback.files.Length; frame++)
            {
                Tick();
                if (AudioClip.builds != baseline + frame)
                    throw new Exception("Expected one WAV per update");
            }
            Tick(200);
            if (
                AudioClip.builds != baseline + Feedback.files.Length + 1
                || AudioClip.unreadable != 0
            )
                throw new Exception("Transient repair failed");
            baseline = AudioClip.builds;
            AudioClip.unreadable = 50;
            Feedback.RaidStarted();
            Tick(400);
            if (
                AudioClip.builds != baseline + Feedback.files.Length + 2
                || AudioClip.unreadable != 47
            )
                throw new Exception("Repair limit failed");
            Console.WriteLine("WAV staging, transient repair and persistent failure cap passed");
            AudioClip.unreadable = 0;
            Feedback.RaidStarted();
            Tick(20);
            baseline = AudioClip.builds;
            AudioClip.unreadable = 1;
            Feedback.QueueSound(3);
            Tick();
            Check(1);
            if (AudioClip.builds != baseline + 1 || AudioClip.unreadable != 0)
                throw new Exception("Did not recover before first kill submission");
            Tick(50);
            Check(0);
            Console.WriteLine("Post-warmup PCM loss restored on first kill without replay");
            Console.WriteLine(
                "Passed nine simulated sessions plus three rebuild tests / "
                    + expected
                    + " submissions"
            );
        }
    }
}
