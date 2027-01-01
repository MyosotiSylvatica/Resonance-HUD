using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using ResonanceHUD;
using UnityEngine;

class HostTest
{
    static void Main(string[] args)
    {
        AssemblyLoadContext.Default.Resolving += (ctx, name) =>
        {
            foreach (var folder in new[] { "interop", "core" })
            {
                string path = Path.Combine(args[0], folder, name.Name + ".dll");
                if (File.Exists(path))
                    return ctx.LoadFromAssemblyPath(path);
            }
            return null;
        };
        Check();
    }

    static void Check()
    {
        string seen = "";
        IDisposable Register(int v) => HudHost.Register(v, "Suit", _ => { },
            frame => new Rect(frame.Origin.x, frame.Origin.y - 32 * frame.Scale, 200, 32),
            () => new Vector3(0, 0, 1), _ => { }, show => seen += show ? "1" : "0");
        try { Register(2); throw new Exception(); } catch (NotSupportedException) { }
        var a = Register(1);
        try { Register(1); throw new Exception(); } catch (InvalidOperationException) { }
        var notify = typeof(HudHost).GetMethod("SetVisible", BindingFlags.NonPublic | BindingFlags.Static);
        void Set(bool v) => notify.Invoke(null, new object[] { v });
        Set(true);
        Set(true);
        a.Dispose();
        using (var b = Register(1))
        {
            a.Dispose();
            Set(true);
            Set(false);
        }
        Set(true);
        if (seen != "1010")
            throw new Exception(seen);
        Console.WriteLine("Host API lifecycle passed");
    }
}
