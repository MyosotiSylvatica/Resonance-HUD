using System;
using UnityEngine;

namespace Il2CppInterop.Runtime.InteropTypes.Arrays
{
    class Il2CppStructArray<T>
    {
        public static explicit operator Il2CppStructArray<T>(T[] v) => new();
    }
}

namespace UnityEngine
{
    class Object
    {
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
        public static void Log(string s) { }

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

    class AudioClip : Object
    {
        public AudioDataLoadState loadState;
        public float length = .1f;
        public HideFlags hideFlags;

        public void LoadAudioData() { }

        public bool SetData(object a, int b) => true;

        public static AudioClip Create(string n, int a, int b, int c, bool d) => new();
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
        public static AudioClip last;
        public static AudioSource src;

        public void Stop() { }

        public void PlayOneShot(AudioClip c, float f)
        {
            if (!enabled || mute || volume <= 0 || !c || c.loadState != AudioDataLoadState.Loaded)
            {
                throw new Exception("bad audio");
            }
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
    class Overlay
    {
        public Overlay gameObject => this;

        public T AddComponent<T>()
            where T : new() => new();
    }

    class Plugin
    {
        public static (bool Value, int _) gameAudio = (true, 0);
        public static (bool Value, int _) hitAudio = (true, 0);
        public static (int Value, int _) volume = (36, 0);

        public static string Localize(string a, string b, string c) => a;

        public static string SoundPath(int n) =>
            n == 3 ? System.IO.Path.GetFullPath("Feedback.cs") : null;

        static void Main()
        {
            var o = new Overlay();
            void Tick(int n = 1)
            {
                while (n-- > 0)
                {
                    Time.unscaledTime += .02f;
                    Feedback.UpdateAudio(o);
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
                for (int i = 0; i < 5; i++)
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
                if (prev)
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
            Console.WriteLine("Passed four simulated sessions / " + expected + " submissions");
        }
    }
}
