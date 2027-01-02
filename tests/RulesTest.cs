using static ResonanceHUD.HudRules;

class Test
{
    static void CheckReticleRecovery()
    {
        foreach (int fps in new[] { 30, 60, 120, 144, 240 })
        {
            float position = 100;
            float step = 1f / fps;
            for (int frame = 0; frame <= fps / 2; frame++)
            {
                float weight = ReticleFollowWeight(frame * step, step);
                float next = position * (1 - weight);
                if (!float.IsFinite(next) || next < 0 || next > position || frame == 0 && next == 0)
                {
                    throw new System.Exception("Recoil discontinuity");
                }
                position = next;
            }
            if (
                position != 0
                || ReticleFollowWeight(-1, step) != 1
                || ReticleFollowWeight(0, .2f) != 1
                || ReticleFollowWeight(0, 0) != 0
            )
            {
                throw new System.Exception("Reticle recovery reset");
            }
        }
        System.Console.WriteLine("Reticle recovery 30/60/120/144/240 passed");
    }

    static void CheckMasks()
    {
        for (int scale = 50; scale <= 200; scale++)
        {
            foreach (int right in new[] { PanelWidth, PanelWidth - 80 })
            {
                float width = ModeWidth(right);
                if (
                    (right - 8 - width) * scale < 194 * scale
                    || width < (right == PanelWidth ? 9 : 5) * 16 * .75f
                )
                {
                    throw new System.Exception("mode bounds");
                }
                if (right == PanelWidth && width < 4 * 16 + 8)
                {
                    throw new System.Exception("mounted CJK");
                }
            }
        }
        System.Console.WriteLine("Mode bounds: 302 layouts passed");
        foreach (int rpm in new[] { 600, 900, 1200 })
        {
            var display = new BonusDisplay();
            display.Sample(true, true, 30, 0);
            float t = 0;
            for (int shot = 0; shot < 30; shot++)
            {
                t = shot * 60f / rpm;
                display.Shot(shot == 0, t);
                display.Sample(false, true, 29 - shot, t + .01f);
                if (!display.Held(t + .049f))
                {
                    throw new System.Exception("burst flicker");
                }
            }
            display.Shot(false, t + .05f);
            if (display.Held(t + .051f))
            {
                throw new System.Exception("last shot");
            }
            display.Sample(true, false, 5, 1);
            display.Shot(true, 1);
            if (display.Held(1))
            {
                throw new System.Exception("manual");
            }
            display.Sample(true, true, 5, 2);
            display.Shot(true, 2);
            if (display.Held(2.23f))
            {
                throw new System.Exception("timeout");
            }
            display.Sample(true, true, 5, 3);
            display.Shot(true, 3);
            display.Sample(false, false, 4, 3.01f);
            if (display.Held(3.02f))
            {
                throw new System.Exception("cancel");
            }
        }
        System.Console.WriteLine("Chamber display passed");
        for (int i = 0; i <= 60; i++)
        {
            float r = Ratio(i, 60);
            if (MagazineFill(r, true) != r || MagazineFill(r, false) != 1)
            {
                throw new System.Exception("mag fill");
            }
        }
        System.Console.WriteLine("122 hollow/solid magazine cases passed");
        var jam = new JamAlert();
        jam.Trigger(true, 1);
        jam.Sample(true, 2);
        jam.Trigger(true, 3);
        jam.Sample(true, 4);
        if (!jam.active || jam.start != 2)
        {
            throw new System.Exception("jam held");
        }
        jam.Trigger(false, 5);
        jam.Trigger(true, 6);
        if (jam.start != 6)
        {
            throw new System.Exception("jam retry");
        }
        jam.Sample(false, 7);
        jam.Trigger(false, 8);
        jam.Trigger(true, 9);
        if (jam.active || jam.start != 6)
        {
            throw new System.Exception("jam cleared");
        }
        if (
            JamRing(.1f).alpha <= 0
            || JamRing(.1f - .072f).alpha <= 0
            || JamRing(.26f).alpha != 0
            || JamPose(.35f) != (1f, 0f, 0f)
        )
        {
            throw new System.Exception("jam animation");
        }
        var glyph = JamGlyph();
        var edges = new byte[glyph.Length * 4];
        OutlineMask(glyph, JamW, JamH, 5, edges);
        int solid = 0,
            edge = 0;
        for (int i = 0; i < glyph.Length; i++)
        {
            solid += glyph[i];
            edge += edges[i * 4 + 3];
        }
        if (edge <= 0 || solid <= edge)
        {
            throw new System.Exception("jam outline");
        }
        System.Console.WriteLine(
            "JAM first fault, held trigger, new press, repair, hollow double echo passed"
        );
        var src = new byte[100];
        src[90] = 255;
        if (InkBounds(src, 8, 8, out _, out _, out _, out _))
        {
            throw new System.Exception("pooled tail");
        }
        var pix = new byte[100];
        src[12] = 255;
        SmoothMask(src, 5, 5, pix);
        if (pix[51] != 128 || pix[47] != 21 || pix[27] != 11 || pix[3] != 0)
        {
            throw new System.Exception("smooth kernel");
        }
        System.Array.Fill(src, (byte)255);
        OutlineMask(src, 5, 5, 1, pix);
        for (int i = 0; i < 25; i++)
        {
            if (pix[4 * i + 3] != (i < 5 || i >= 20 || i % 5 == 0 || i % 5 == 4 ? 255 : 0))
            {
                throw new System.Exception("hollow");
            }
        }
        src[0] = 0;
        OutlineMask(src, 5, 5, 1, pix);
        if (pix[3] != 0 || pix[27] != 255 || pix[51] != 0)
        {
            throw new System.Exception("angled edge");
        }
        foreach (
            var (n, expected) in new[]
            {
                (60, 0),
                (38, 0),
                (20, 0),
                (19, 1),
                (14, 1),
                (1, 1),
                (0, 2),
            }
        )
            if (AmmoTier(Ratio(n, 60)) != expected)
            {
                throw new System.Exception("ammo tier " + n);
            }
        System.Console.WriteLine("Ammo white/yellow/red tiers passed");
        src = new byte[128 * 192];
        pix = new byte[src.Length * 4];
        System.Array.Fill(src, (byte)255);
        OutlineMask(src, 128, 192, 9, pix);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        long start = System.GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 200; i++)
        {
            OutlineMask(src, 128, 192, 9, pix);
        }
        long bytes = System.GC.GetAllocatedBytesForCurrentThread() - start;
        sw.Stop();
        System.Console.WriteLine(
            $"128x192 edge only {sw.Elapsed.TotalMilliseconds / 200:F3} ms/bake, {bytes} B allocated over 200 runs"
        );
    }

    static void CheckBars()
    {
        var cuts = new float[7];
        if (
            WeightCuts(cuts, 100, 50, 20, 80, 50, 51, float.NaN, 110) != 3
            || cuts[0] != .2f
            || cuts[1] != .5f
            || cuts[2] != .8f
        )
        {
            throw new System.Exception("weight intervals");
        }
        if (WeightCuts(cuts, 0, 1, 2, 3, 4, 5, 6, 7) != 0)
        {
            throw new System.Exception("invalid capacity");
        }
        var water = new VitalMotion();
        if (water.Sample(34, 100, false, 0).fill != .34f)
        {
            throw new System.Exception("initial");
        }
        water.Sample(84, 100, false, .1f);
        var mid = water.Sample(84, 100, false, .45f);
        if (System.Math.Abs(mid.fill - .59f) > .0001f || mid.glow <= 0 || mid.loss != 0)
        {
            throw new System.Exception("drink");
        }
        var full = water.Sample(84, 100, false, .81f);
        if (System.Math.Abs(full.fill - .84f) > .0001f || full.glow != 0)
        {
            throw new System.Exception("end");
        }
        water.Sample(30, 100, false, 1);
        var lower = water.Sample(30, 100, false, 1.16f);
        if (lower.fill <= .30f || lower.fill >= .84f || lower.loss != 0)
        {
            throw new System.Exception("use");
        }
        var health = new VitalMotion();
        health.Sample(440, 440, true, 0);
        var hit = health.Sample(330, 440, true, .1f);
        if (hit.fill != .75f || hit.loss != .25f)
        {
            throw new System.Exception("damage");
        }
        var twice = health.Sample(220, 440, true, .2f);
        if (twice.fill != .5f || twice.loss != .5f || health.Sample(220, 440, true, .81f).loss != 0)
        {
            throw new System.Exception("double damage");
        }
        health.Sample(440, 440, true, 1f);
        var stopped = health.Sample(390, 440, true, 1.1f);
        if (stopped.fill != 390f / 440 || stopped.loss <= 0 || stopped.glow != 0)
        {
            throw new System.Exception("interrupt");
        }
        if (
            health.Sample(50, 100, true, 1.2f).fill != .5f
            || health.Sample(99, 100, true, 5).fill != .99f
        )
        {
            throw new System.Exception("reset");
        }
        if (
            SkinPriority(1, true) >= SkinPriority(0, false)
            || SkinPriority(0, true) >= SkinPriority(1, true)
            || SkinPriority(0, false) >= SkinPriority(1, false)
        )
        {
            throw new System.Exception("LOD");
        }
        System.Console.WriteLine(
            "Recovery, use, consecutive hits, interruptions, resets and skin priority passed"
        );
    }

    static void CheckNumerals()
    {
        var a = Numerals.Bake();
        for (int row = 0; row < 2; row++)
        {
            for (int glyph = 0; glyph < 16; glyph++)
            {
                int pixels = 0;
                for (int y = 0; y < Numerals.Height; y++)
                {
                    for (int x = 0; x < Numerals.Cell; x++)
                    {
                        if (
                            a[
                                (row * Numerals.Height + y) * Numerals.Width
                                    + glyph * Numerals.Cell
                                    + x
                            ] == 0
                        )
                        {
                            continue;
                        }
                        if (x == 0 || x == Numerals.Cell - 1 || y == 0 || y == Numerals.Height - 1)
                        {
                            throw new System.Exception("glyph bleed " + glyph);
                        }
                        pixels++;
                    }
                }
                if ((pixels == 0) != (glyph == 15))
                {
                    throw new System.Exception("empty glyph " + glyph);
                }
            }
        }
        for (int i = -720; i < 1025; i++)
        {
            if (
                Heading(i) != Bearing(i).ToString("000") + "°"
                || CountText(i) != i.ToString()
                || CountText(i, true) != (i < 0 ? i.ToString() : i.ToString("00"))
            )
            {
                throw new System.Exception("format");
            }
        }
        long start = System.GC.GetAllocatedBytesForCurrentThread();
        int n = 0;
        for (int i = 0; i < 100000; i++)
        {
            n += Heading(i).Length + CountText(i % 100, true).Length + CountText(i % 100).Length;
        }
        long cached = System.GC.GetAllocatedBytesForCurrentThread() - start;
        for(int j=0;j<520;j++){
            string id="demo"+j;
            if(ShortKey(id)!=id+" ShortName" || Caliber("Caliber"+id)!="")
                throw new System.Exception("lookup eviction");
        }
        string[] ids={"gun","ammo","magazine"};
        foreach(var id in ids) ShortKey(id);
        if(Caliber("Caliber762x51")!="7.62×51")throw new System.Exception("caliber label");
        long beginLookup=System.GC.GetAllocatedBytesForCurrentThread();
        for(int j=0;j<100000;j++){
            if(ShortKey(ids[j%3]).Length<=10 || Caliber("Caliber762x51")!="7.62×51")
                throw new System.Exception("lookup mismatch");
        }
        long lookupBytes=System.GC.GetAllocatedBytesForCurrentThread()-beginLookup;
        if(lookupBytes!=0)throw new System.Exception("lookup allocation");
        System.Console.WriteLine("100k warm short keys and caliber lookups: "+lookupBytes+" B");
        start = System.GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100000; i++)
        {
            n -=
                (Bearing(i).ToString("000") + "°").Length
                + (i % 100).ToString("00").Length
                + (i % 100).ToString().Length;
        }
        long direct = System.GC.GetAllocatedBytesForCurrentThread() - start;
        if (n != 0)
        {
            throw new System.Exception("length");
        }
        System.Console.WriteLine(
            $"Atlas bounds passed. 100k heading and counts: direct {direct} B, cached {cached} B"
        );
    }

    static void CheckLauncherAndLayout()
    {
        foreach (var slot in new[] { (21f, 35f), (15f, 24f), (15f, 35f), (12f, 25f), (8f, 25f) })
        {
            float w = CartridgeWidth(slot.Item1, slot.Item2),
                h = w * 112 / 48;
            if (
                w <= 0
                || w > slot.Item1
                || h > slot.Item2 + .001f
                || System.Math.Abs(System.Math.Min(slot.Item1 - w, slot.Item2 - h)) > .001f
            )
            {
                throw new System.Exception("ammo aspect");
            }
        }
        if (
            !ShotShell(Caliber("Caliber12g"))
            || !ShotShell(Caliber("Caliber20g"))
            || !ShotShell(Caliber("Caliber23x75"))
            || ShotShell(Caliber("Caliber26x75"))
            || ScanPocket("Backpack")
            || !ScanPocket("TacticalVest")
            || !ScanPocket("Pockets")
            || ScanPocket("Backpack")
            || ScanPocket("SecuredContainer")
        )
        {
            throw new System.Exception("shotgun reserves");
        }
        if (
            !IsHull(Caliber("Caliber12g"))
            || !IsHull(Caliber("Caliber23x75"))
            || IsHull(Caliber("Caliber127x55"))
            || VisibleCells(75) != 0
        )
        {
            throw new System.Exception("feed icon");
        }
        int checkedDrums=0;
        for(int n=1;n<=MaxDrum;n++){
            for(int mask=0;mask<=Cells(n);mask++){
                int expected=0;
                for(int j=0;j<n;j++) expected+=(mask>>j)&1;
                if(LoadedCells(mask,n)!=expected || FiredCells(mask,0,0,true)!=mask)
                    throw new System.Exception("extended drum count");
                checkedDrums++;
            }
            foreach(bool lower in new[]{true,false}){
                var dots=DrumMarkers(n,lower);
                if(n>=3 && (dots.size+dots.ring)*.46f >= (lower?42:32)*System.Math.Sin(System.Math.PI/n))
                    throw new System.Exception("drum marker overlap");
            }
        }
        System.Console.WriteLine($"{checkedDrums} drum masks passed");
        for (int n = 2; n <= MaxDrum; n++)
        {
            for (int a = 0; a < n; a++)
            {
                for (int b = 0; b < n; b++)
                {
                    int step = StepN(a, b, n);
                    if ((a + step + n) % n != b || System.Math.Abs(step) > n / 2)
                    {
                        throw new System.Exception("index wrap");
                    }
                }
            }
        }
        for (int n = 1; n <= 20; n++)
        {
            if (VisibleCells(n) != n)
            {
                throw new System.Exception("tube width");
            }
        }
        if (PairCenter(0) != 185 || PairCenter(1) != 207 || PairCenter(1) + 6.5f >= 222)
            throw new System.Exception("Double barrel layout");
        for (int count = 16; count <= 43; count++)
        for (int total = 18; total <= 46; total++)
        {
            float width = PairNameWidth(100, total, count);
            if (width < 11 || 344 - total - count - 16 - width < 228)
                throw new System.Exception("Double barrel reserve overlap");
        }
        for (int left = 0; left < 3; left++)
        for (int rightState = 0; rightState < 3; rightState++)
        {
            int loadedMask = (left == 1 ? 1 : 0) | (rightState == 1 ? 2 : 0);
            int spentMask = (left == 2 ? 1 : 0) | (rightState == 2 ? 2 : 0);
            if (
                TubeState(loadedMask, spentMask, 0) != left
                || TubeState(loadedMask, spentMask, 1) != rightState
            )
                throw new System.Exception("Double barrel side");
        }
        if (
            PairAmmo(null, "7mm") != "7mm"
            || PairAmmo("7mm", null) != "7mm"
            || PairAmmo(null, null) != "EMPTY"
            || PairAmmo("7mm", "7mm") != "7mm"
            || PairAmmo("7mm", "AP") != "7mm / AP"
        )
            throw new System.Exception("Double barrel ammo");
        int cases = 0;
        for (int live = 0; live < 64; live++)
        {
            for (int used = 0; used < 64; used++)
            {
                if ((live & used) != 0)
                {
                    continue;
                }
                int total = 0;
                for (int i = 0; i < 6; i++)
                {
                    int state = TubeState(live, used, i);
                    int bit = 1 << i;
                    if (
                        state
                        != (
                            (live & bit) != 0 ? 1
                            : (used & bit) != 0 ? 2
                            : 0
                        )
                    )
                    {
                        throw new System.Exception("tube state");
                    }
                    if (state == 1)
                    {
                        total++;
                    }
                }
                if (total != Loaded6(live))
                {
                    throw new System.Exception("shell count");
                }
                cases++;
            }
        }
        for (int a = 0; a < 6; a++)
        {
            for (int b = 0; b < 6; b++)
            {
                int d = Step6(a, b);
                if ((a + d + 6) % 6 != b || System.Math.Abs(d) > 3)
                {
                    throw new System.Exception("drum step");
                }
            }
        }
        if (Step6(5, 0) != 1 || Step6(0, 5) != -1 || EaseTurn(0) != 0 || EaseTurn(1) != 1)
        {
            throw new System.Exception("drum wrap");
        }
        float prev = 0;
        for (int n = 0; n <= 100; n++)
        {
            float v = EaseTurn(n * .01f);
            if (v < prev || v > 1)
            {
                throw new System.Exception("ease");
            }
            prev = v;
        }
        int totalMoves = 0;
        foreach (int screen in new[] { 810, 1080, 1440, 2560, 3440 })
        {
            for (int scale = 50; scale <= 200; scale += 5)
            {
                for (int dx = -4000; dx <= 4000; dx += 37)
                {
                    float x = 12,
                        right = 12 + 320 * scale * .01f;
                    float step = ShiftGroup(dx, x, right, screen);
                    if (x + step < -.001f || right + step > screen + .001f)
                    {
                        throw new System.Exception("group escaped");
                    }
                    totalMoves++;
                }
            }
        }
        System.Console.WriteLine(
            cases
                + " drum combinations, 36 index transitions, "
                + totalMoves
                + " group moves passed"
        );
    }

    static void TestPresets()
    {
        var random = new System.Random(120);
        for (int n = 0; n < 1000; n++)
        {
            int[] v = new int[50];
            for (int j = 0; j < 14; j++)
            {
                v[3 * j] = j == 10 || j == 11 ? random.Next(-4096, 4097) : random.Next(-1, 10001);
                v[3 * j + 1] =
                    j == 10 || j == 11 ? random.Next(-4096, 4097) : random.Next(-1, 10001);
                v[3 * j + 2] = random.Next(50, 201);
            }
            v[42] = n % 2;
            v[43] = (n / 2) % 2;
            v[44] = random.Next(301);
            v[45] = random.Next(161);
            v[46] = random.Next(-185, 1201);
            v[47] = random.Next(-580, 101);
            v[48] = n % 2;
            v[49] = n % 2;
            var text = WriteLayout(v);
            if (!System.Linq.Enumerable.SequenceEqual(v, ReadSharedLayout(" " + text + "\r\n")))
                    throw new System.Exception("shared layout");
            if (ReadSharedLayout(text+"\n10 Themes|Selection|MQ==")!=null ||
                ReadSharedLayout(text+"\0")!=null || ReadSharedLayout(new string(' ',517)+text)!=null ||
                ReadSharedLayout(null)!=null || ReadSharedLayout(text.Replace("RHUD1","RHUD2"))!=null)
                throw new System.Exception("bad clipboard accepted");
            var w = ReadLayout(text);
            if (!System.Linq.Enumerable.SequenceEqual(v, w))
            {
                throw new System.Exception("preset roundtrip");
            }
            var expanded = new int[56];
            System.Array.Copy(v, expanded, 50);
            expanded[50] = expanded[51] = expanded[53] = expanded[54] = -1;
            expanded[52] = 75;
            expanded[55] = 100;
            if (!System.Linq.Enumerable.SequenceEqual(expanded, ReadSharedLayout(WriteLayout(expanded))))
                throw new System.Exception("target preset");
            var split = new int[65];
            System.Array.Copy(expanded, split, 56);
            split[56] = split[57] = split[59] = split[60] = -1;
            split[58] = split[61] = 75;
            split[62] = n % 101;
            split[63] = 0;
            split[64] = 100;
            if (!System.Linq.Enumerable.SequenceEqual(split, ReadSharedLayout(WriteLayout(split))))
                throw new System.Exception("split layout");
            split[56 + n % 9] = int.MaxValue;
            if (ValidLayout(split))
                throw new System.Exception("split bounds");
            expanded[50 + n % 6] = int.MaxValue;
            if (ValidLayout(expanded))
                throw new System.Exception("target preset bounds");
            int i = n % 50;
            v[i] = int.MaxValue;
            if (ValidLayout(v) || ReadLayout("RHUD1|" + string.Join(",", v)) != null)
            {
                throw new System.Exception("limits");
            }
            if (ReadLayout(text + ",") != null || ReadLayout(text.Substring(1)) != null)
            {
                throw new System.Exception("malformed");
            }
        }
        var asm = typeof(ResonanceHUD.HudRules).Assembly;
        foreach (string id in new[] { "tab0", "tab1", "tab2", "tab3", "tab4", "range", "brand" })
        {
            using var file = asm.GetManifestResourceStream(id + ".gz");
            using var gz = new System.IO.Compression.GZipStream(
                file,
                System.IO.Compression.CompressionMode.Decompress
            );
            using var read = new System.IO.BinaryReader(gz);
            int w = read.ReadInt32(),
                h = read.ReadInt32();
            if (
                w <= 0
                || h <= 0
                || read.ReadBytes(w * h * 4).Length != w * h * 4
                || gz.ReadByte() != -1
            )
            {
                throw new System.Exception("image resource");
            }
        }
        System.Console.WriteLine(
            "1000 layout round trips, 3000 rejected inputs, 7 textures passed"
        );
    }

    static void Main()
    {
        foreach(var (sw,sh) in new[]{(1024,768),(1920,1080),(2560,1440),(3440,1440),(5120,1440),(3840,2160)})
        {
            float p=DisplayScale(sw,sh), w=sw/p,h=sh/p;
            foreach(float unit in new[]{.5f,.85f,1f,2f})
            foreach(float size in new[]{.25f,1f,3f})
            foreach(float delta in new[]{-1500f,-33f,0f,98f,2100f}){
                float parent=w-347*unit-41,childWidth=146*unit*size;
                float target=parent+(271+delta)*unit-childWidth/2;
                float x=SafeClamp(target,w,childWidth,0,0);
                float local=(x-parent)/unit;
                float rendered=parent+(198*size+local-198*size)*unit;
                if(System.Math.Abs(rendered-x)>.001f || rendered<-.001f || rendered+childWidth>w+.001f)
                    throw new System.Exception("Weapon component bounds");
            }
            foreach(int lp in new[]{0,25,50,100})foreach(int rp in new[]{0,35,100}){
                float safeLeft=WideInset(w,h,lp),safeRight=WideInset(w,h,rp);
                foreach(float x in new[]{-300f,w/2,w+123}){
                    float pos=SafeClamp(x,w,347,safeLeft,safeRight);
                    if(pos<safeLeft-.001f || pos+347>w-safeRight+.001f)throw new System.Exception("Asymmetric safe area");
                }
                if(lp==100 && rp==100 && w>1440 && System.Math.Abs(w-safeLeft-safeRight-1440)>.01f)throw new System.Exception("16:9 safe area");
            }
            float mini=FitScale(w,h,1344,756);
            foreach(float scale in new[]{mini,4f/3})
            {
                foreach(float localY in new[]{-13f,-10f,-12f})
                foreach(float zoom in new[]{.5f,DialFactor,.85f,1f,2f})
                {
                    float anchor=sh*.88f;
                    float expected=anchor+localY*scale*zoom;
                    float translated=anchor+(localY-32)*scale*zoom;
                    if(System.Math.Abs(translated+32*scale*zoom-expected)>.001f)
                        throw new System.Exception("Local preview label origin");
                }
                float span=w*scale;
                if(System.Math.Abs(span/(h*scale)-(float)sw/sh)>.0001f ||
                    KeepInside(99999,470,span)+470>span/2+.01f ||
                    KeepInside(-99999,470,span)<-span/2)throw new System.Exception("Preview frame");
                foreach(int ax in new[]{0,1200,5000,9350,10000})
                foreach(float factor in new[]{1f,DialFactor}){
                    float available=w-600*factor;
                    float x=DecodeAxis(ax,available,0);
                    float projected=1207+(x-w/2)*scale;
                    float restored=(projected-1207)/scale+w/2;
                    if(EncodeAxis(restored,available)!=ax || System.Math.Abs(restored*p-x*p)>.01f)
                        throw new System.Exception("Preview drag");
                }
            }
        }
        System.Console.WriteLine("Window and fullscreen projection, dial drag and panel bounds passed");
        foreach (int testWidth in new[] { 1440, 1920, 2560, 3440, 3840, 5120 })
        {
            const float testHeight = 1440;
            float extra = System.Math.Max(0, testWidth - 2560);
            foreach (int percent in new[] { 0, 50, 100 })
            {
                float edge = WideInset(testWidth, testHeight, percent);
                if (System.Math.Abs(edge - extra * percent / 200) > .01f ||
                    DecodeAxis(5000, testWidth - 100, edge) != (testWidth - 100) / 2)
                    throw new System.Exception("Ultrawide placement");
            }
        }
        foreach (var pair in new[] { (1920,1080,0), (2560,1440,0), (2560,1080,50),
            (3440,1440,50), (3840,1080,25), (5120,1440,25), (7680,2160,25) })
            if (AutoInset(pair.Item1, pair.Item2) != pair.Item3)
                throw new System.Exception("Aspect ratio detection");
        System.Console.WriteLine("Ultrawide auto and manual anchors passed");
        TestPresets();
        if (
            !MediaName("Test.TTF", true)
            || !MediaName("Example.otf", true)
            || !MediaName("test.WAV", false)
            || !MediaName("a.ogg", false)
            || MediaName("../sample.wav", false)
            || MediaName("x.dll", true)
            || MediaName("x.ttf", false)
        )
        {
            throw new System.Exception("media");
        }
        for (int i = 0; i <= 180; i++)
        {
            float a = SideFade(i);
            if (
                a != SideFade(-i)
                || a < 0
                || a > 1
                || i <= 60 && a != 1
                || i > 0 && a > SideFade(i - 1)
                || i == 180 && a != 0
            )
            {
                throw new System.Exception("edge opacity");
            }
        }
        System.Console.WriteLine("Media filenames and edge opacity passed");
        for (int w = 3; w <= 560; w++)
        {
            byte[] data = new byte[(w + 4) * 8];
            System.Array.Fill(data, (byte)255);
            FadeReserve(data, w + 4, 2, w);
            for (int j = 0; j < w; j++)
            {
                int i = (2 + j) * 4 + 3;
                if (
                    data[i] != data[i + 4 * (w + 4)]
                    || data[i] > data[i - 4]
                    || data[i - 1] != 255
                    || j == 0 && data[i] != 255
                    || j == w - 1 && data[i] != 0
                )
                {
                    throw new System.Exception("reserve fade");
                }
            }
        }
        System.Console.WriteLine("Reserve fade widths 3-560 passed");
        for (int head = 0; head < 360; head++)
        {
            for (int source = 0; source < 360; source += 15)
            {
                float dir = Offset(head, source);
                bool visible = WarnDigit(dir, 0);
                for (int tick = head / 5 * 5 - 60; tick <= head + 60; tick += 5)
                {
                    if (
                        tick % 15 == 0
                        && System.Math.Abs(tick - head) * 4.5f >= 56
                        && System.Math.Abs(tick - head) <= 60
                        && WarnDigit(dir, tick - head)
                    )
                    {
                        visible = true;
                    }
                }
                if (!visible)
                {
                    throw new System.Exception("bearing gap");
                }
            }
        }
        System.Console.WriteLine("8640 heading and incoming pairs passed");
        bool held = false;
        if (
            SnapAxis(205, 0, 600, 1000, 2, true, ref held) != 200
            || SnapAxis(209, 0, 600, 1000, 2, true, ref held) != 200
            || SnapAxis(210, 0, 600, 1000, 2, true, ref held) != 210
            || SnapAxis(201, 0, 600, 1000, 2, false, ref held) != 201
        )
        {
            throw new System.Exception("snap");
        }
        CheckLauncherAndLayout();
        foreach (
            var (label, value) in new[]
            {
                ("×1", 1f),
                ("2x", 2f),
                ("X 4.2", 4.2f),
                ("<b>6,5 Х</b>", 6.5f),
                ("× 12.0", 12f),
            }
        )
            if (!ZoomLabel(label, out var z) || z != value)
            {
                throw new System.Exception("zoom label " + label);
            }
        foreach (
            var label in new[]
            {
                "2x3",
                "50 m",
                "×0",
                "xNaN",
                "×",
                "AUTO",
                "x2x",
                "1000×",
                "30",
                "F-1 × 2",
            }
        )
        {
            if (ZoomLabel(label, out _))
            {
                throw new System.Exception("unrelated label " + label);
            }
        }
        foreach (
            var (testFov, expected) in new[]
            {
                (26.5f, 1f),
                (13.25f, 2f),
                (26.5f / 4.2f, 4.2f),
                (4.4167f, 6f),
                (4.4f, 6f),
            }
        )
        {
            float z = OpticValue(1, testFov, 1, 6, 26.5f, 4.4167f);
            if (System.Math.Abs(z - expected) > .001f)
            {
                throw new System.Exception("1-6 FOV " + testFov);
            }
        }
        if (
            OpticValue(4, 0, 4, 4, 0, 0) != 4
            || OpticValue(1, 0, 1, 1, 0, 0) != 0
            || OpticValue(1, float.NaN, 1, 6, 26.5f, 4.4167f) != 1
            || OpticValue(6, 0, 1, 6, 26.5f, 4.4167f) != 6
            || OpticValue(1, 26.5f, 6, 1, 4.4167f, 26.5f) != 1
            || OpticValue(5, 1.028f, 5, 25, 5.14f, 1.028f) != 25
        )
        {
            throw new System.Exception("scope fallback and reversed endpoints");
        }
        if (
            UseOpticSample(true, true, 1, 1)
            || !UseOpticSample(true, false, 1, 1)
            || !UseOpticSample(true, true, 1, 4.2f)
            || !UseOpticSample(false, true, 4, 4)
        )
        {
            throw new System.Exception("stale sample overwrote event");
        }
        System.Console.WriteLine(
            "Live, stepped and native zoom labels and stale sample guard passed"
        );

        foreach (int fps in new[] { 30, 60, 90, 144, 240 })
        {
            float shot = -1,
                sampled = -1,
                nextFull = 0;
            int idle = 0,
                extra = 0,
                steady = 0;
            long start = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < fps * 60; i++)
            {
                float now = i / (float)fps;
                if (now >= nextFull)
                {
                    sampled = now;
                    nextFull = now + .1f;
                    continue;
                }
                if (now >= 10 && now < 50)
                {
                    shot = now;
                }
                if (!BurstRead(now, shot, sampled, nextFull))
                {
                    continue;
                }
                sampled = now;
                if (now < 10 || now >= 50.17f)
                {
                    idle++;
                }
                else if (now < 50)
                {
                    steady++;
                }
                extra++;
            }
            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - start;
            if (idle != 0 || steady > 40 * 20 || allocated != 0)
            {
                throw new System.Exception("burst gate");
            }
            System.Console.WriteLine(
                $"{fps} fps simulation: {idle} idle extra reads, {steady / 40f:F1} extra reads/s during continuous fire, gate allocated {allocated} B"
            );
        }
        if (
            LoadTier(false, false, 33, 40, 70, 80) != 0
            || LoadTier(true, true, 90, 40, 70, 80) != 0
            || LoadTier(true, false, 33, 40, 70, 80) != 1
            || LoadTier(true, false, 42, 40, 70, 80) != 2
            || LoadTier(true, false, 55, 40, 70, 80) != 3
            || LoadTier(true, false, 85, 40, 70, 80) != 3
        )
        {
            throw new System.Exception("load thresholds");
        }
        if (
            ZoomStep(41, 42, false, true) != 0
            || ZoomStep(41, 46, true, true) != 0
            || ZoomStep(40, 80, false, true) != 1
            || ZoomStep(80, 10, false, true) != -1
            || ZoomStep(80, 10, false, false) != 0
        )
        {
            throw new System.Exception("zoom transitions");
        }
        if (
            !RollAmmo(60, 59, true, false)
            || !RollAmmo(1, 0, true, false)
            || RollAmmo(60, 30, false, false)
            || RollAmmo(30, 60, true, false)
            || RollAmmo(60, 59, true, true)
            || RollAmmo(4, 4, true, false)
        )
        {
            throw new System.Exception("round transitions");
        }
        System.Console.WriteLine("Load tiers, scope switching, magazine and launcher gates passed");
        CheckNumerals();
        var carry = new GrenadeCarry();
        if (carry.WhileSwitching(true, false, 0) != "")
        {
            throw new System.Exception("no weapon at spawn");
        }
        carry.Remember("M4A1", 1);
        if (
            carry.WhileSwitching(false, true, 1.2f) != "M4A1"
            || carry.WhileSwitching(true, false, 1.4f) != "M4A1"
            || carry.WhileSwitching(true, false, 40) != "M4A1"
            || carry.WhileSwitching(false, true, 40.2f) != "M4A1"
        )
        {
            throw new System.Exception("switch and hold grenade");
        }
        carry.Remember("MPX", 41);
        if (
            carry.WhileSwitching(true, false, 41.1f) != "MPX"
            || carry.WhileSwitching(false, false, 42) != ""
            || carry.WhileSwitching(true, false, 43) != ""
        )
        {
            throw new System.Exception("weapon replacement and unrelated item");
        }
        carry.Remember("MPX", 44);
        if (
            carry.WhileSwitching(false, true, 45) != ""
            || carry.WhileSwitching(true, false, 46) != ""
        )
        {
            throw new System.Exception("stale weapon");
        }
        System.Console.WriteLine("Grenade weapon retention and expiry passed");
        var mounted = new MountedIndicator();
        bool M(int n, int belt, bool live, float time, int gun = 1, int mag = 2, int slots = 1) =>
            mounted.Sample((System.IntPtr)gun, (System.IntPtr)mag, n, belt, slots, live, time);
        if (
            M(98, 98, false, 0)
            || !M(98, 98, true, .1f)
            || !M(98, 98, false, .2f)
            || M(98, 98, false, .4f)
            || M(99, 98, true, .5f)
            || M(98, -1, true, .6f)
            || M(99, 99, true, .7f, slots: 0)
            || M(99, 99, true, .8f, slots: 2)
            || !M(0, 0, true, .9f)
            || M(0, 0, false, 1)
            || !M(50, 50, true, 2)
            || M(50, 50, false, 2.1f, gun: 3)
            || !M(50, 50, true, 3)
            || M(50, 50, false, 3.1f, mag: 4)
            || M(50, 50, true, 4, mag: 0)
        )
        {
            throw new System.Exception("mounted indicator");
        }
        System.Console.WriteLine("Mounted +1: 15 cases passed");
        if (
            MountedAmmo(0, 30, 100, 100) != (0, 100)
            || MountedAmmo(58, 30, 0, 100) != (58, 100)
            || MountedAmmo(-1, 19, 30, 0) != (19, 30)
            || MountedAmmo(-1, -1, 0, 0) != (-1, 0)
            || MountedAmmo(74, 0, 0, 30) != (74, 0)
        )
        {
            throw new System.Exception("stationary belt");
        }
        int cases = 0;
        foreach (
            var (w, h) in new[] { (1440f, 810f), (1440f, 1080f), (1920f, 810f), (2880f, 810f) }
        )
        foreach (bool compass in new[] { false, true })
        {
            foreach (float size in new[] { .5f, .85f, 1f, 1.5f, 2f })
            {
                for (int dx = -560; dx <= 560; dx += 40)
                {
                    for (int dy = -440; dy <= 220; dy += 20)
                    {
                        var pos = PreviewKill(w, h, dx, dy, size, compass);
                        float z = size * .54f;
                        if (
                            pos.x - 138 * z < 22
                            || pos.x + 138 * z > 390
                            || pos.y - 46 * z < 154
                            || pos.y + 36 * z > 346
                            || dx == 0 && pos.x != 206
                            || pos.x < PreviewKill(w, h, dx - 1, dy, size, compass).x
                            || pos.y < PreviewKill(w, h, dx, dy - 1, size, compass).y
                        )
                        {
                            throw new System.Exception("preview bounds");
                        }
                        cases++;
                    }
                }
            }
        }
        System.Console.WriteLine($"Mounted ammo and {cases} kill preview placements passed");
        if (
            Offset(0, 90) != 90
            || Offset(0, 270) != -90
            || Offset(359, 1) != 2
            || Offset(90, 90) != 0
            || Offset(90, 270) != -180
        )
        {
            throw new System.Exception("squad arrow");
        }
        if (
            !VisibleRate(0, 440, 440, 1)
            || !VisibleRate(0, 440, 440, -1)
            || VisibleRate(0, 440, 440, 0)
            || VisibleRate(1, 100, 100, 1)
        )
        {
            throw new System.Exception("rate");
        }
        for (int n = 1; n <= 20; n++)
        {
            var g = new AmmoGrid(n);
            if (
                Cells(n) - Cells(n - 1) != (1 << (n - 1))
                || g.Two != (n > 9)
                || g.chamber - 5.5f < 156
            )
            {
                throw new System.Exception("grid");
            }
            float gapLeft = g.divider - .5f - (g.chamber + 25f * 3 / 14);
            float right = g.first - g.height * 3 / 14 - (g.divider + .5f);
            if (System.Math.Abs(gapLeft - 8) > .001 || System.Math.Abs(right - gapLeft) > .001)
            {
                throw new System.Exception("divider");
            }
            for (int i = 0; i < n; i++)
            {
                if (
                    g.Center(i, n) + 5.5f > 344
                    || g.Top(i) + g.height + (g.Two ? 2 : 5) > (g.Two ? 119 : 114)
                )
                {
                    throw new System.Exception("bounds");
                }
                if (
                    i > 0
                    && i != g.columns
                    && System.Math.Abs(g.Center(i, n) - g.Center(i - 1, n) - g.step) > .001
                )
                {
                    throw new System.Exception("pitch");
                }
            }
            if (
                g.Two
                && System.Math.Abs(g.Center(g.columns, n) + g.Center(n - 1, n) - g.first - 338)
                    > .001
            )
            {
                throw new System.Exception("centering");
            }
        }
        System.Console.WriteLine(
            "1-20 grid: equal divider gaps, pitch, wrap, lift and bounds passed"
        );
        if (
            !UseCells(true, false, false)
            || !UseCells(false, true, false)
            || UseCells(false, false, false)
            || UseCells(false, true, true)
            || UseCells(true, false, true)
        )
        {
            throw new System.Exception("feed routing");
        }
        for (int cap = 1; cap <= 100; cap++)
        {
            for (int start = 0; start < cap; start++)
            {
                ReserveProgress stock = default;
                stock.Begin(start);
                int remaining = 150;
                for (int n = 1; n <= cap - start; n++)
                {
                    bool earlyEvent = n % 2 == 0;
                    remaining -= stock.Advance(
                        start + n - (earlyEvent ? 1 : 0),
                        n - (earlyEvent ? 0 : 1)
                    );
                    if (
                        remaining != 150 - n
                        || stock.Advance(start + n, n) != 0
                        || stock.Advance(start + n - 1, n) != 0
                        || stock.Advance(start + n, n) != 0
                    )
                        throw new System.Exception("Reserve double charge or missed insert");
                }
                stock = default;
                stock.Begin(start);
                if (stock.Advance(start, 0) != 0)
                    throw new System.Exception("Cancellation carryover");
            }
        }
        LoadProgress batch = default;
        int batchVisible = batch.Sample(0, 6, 6, true);
        for (int n = 1; n <= 6; n++)
        {
            batch.Insert(batchVisible);
            batchVisible = batch.Sample(batchVisible, 6, 6, true);
            if (batchVisible != n || batch.Sample(batchVisible, 6, 6, true) != n)
                throw new System.Exception("Batch revealed reserved round before insertion");
        }
        for (int mask = 1; mask < 64; mask++)
        {
            int after = Loaded6(mask & (mask - 1));
            if (
                !RollAmmo(Loaded6(mask), after, true, false)
                || RollAmmo(Loaded6(mask), after, false, false)
            )
                throw new System.Exception("Chamber count animation");
        }
        System.Console.WriteLine(
            "Reserve timing, interruption, batch last slot and chamber rolls passed"
        );
        System.Console.WriteLine("Fixed, detachable, single top-up and full swap passed");
        foreach (int mode in new[] { 0, 1, 2 })
        {
            LoadProgress anim = default;
            int last = anim.Sample(0, mode == 2 ? 6 : 0, 6, true);
            if (last != 0)
            {
                throw new System.Exception("premature fill");
            }
            for (int i = 1; i <= 4; i++)
            {
                anim.Insert(last);
                last = anim.Sample(
                    last,
                    mode == 2 ? 6
                        : mode == 1 ? i
                        : 0,
                    6,
                    true
                );
                if (last != i)
                {
                    throw new System.Exception("single insert");
                }
            }
            if (anim.Sample(last, 4, 6, false) != 4 || anim.Active)
            {
                throw new System.Exception("cancel");
            }
        }
        System.Console.WriteLine("Full HP rate, separate chamber and interrupted reload passed");
        if (
            StatusIndex("HeavyBleeding") != 0
            || StatusIndex("FractureSuppressed") != -1
            || StatusIndex(null) != -1
            || StatusIndex("PainKiller") != 9
            || StatusIndex("Pain") != 6
            || StatusIndex("Regeneration") != 10
        )
        {
            throw new System.Exception("squad status");
        }
        System.Console.WriteLine("Squad bearings and effect classifications passed");
        if (
            MagOrder(true, true, 0, 60, 30, 60, 30) >= 0
            || MagOrder(true, true, 0, 15, 30, 60, 30) <= 0
            || MagOrder(true, true, 0, 30, 30, 60, 30) >= 0
            || MagOrder(false, true, 0, 60, 30, 60, 30) <= 0
            || MagOrder(true, true, 1, 60, 30, 60, 30) <= 0
            || MagOrder(true, true, 0, 30, 30, 30, 30) != 0
        )
        {
            throw new System.Exception("native magazine priority / fallback");
        }
        for (int n = 1; n <= 3; n++)
        {
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j <= 100; j++)
                {
                    float t = j / 100f;
                    float a = MagX(178, n, i, t, true),
                        b = MagX(178, n, i, t, false);
                    if (
                        System.Math.Abs(b - a - MagStep) > .001f
                        || System.Math.Abs(a - (178 - (n - i) * MagStep - t * MagStep)) > .001f
                        || (i > 0 && System.Math.Abs(a - MagX(178, n, i - 1, t, false)) > .001f)
                    )
                    {
                        throw new System.Exception("magazine strip");
                    }
                }
            }
        }
        System.Console.WriteLine("Magazine ordering and 606 strip positions passed");

        var cycle = new ChamberCycle();
        System.IntPtr a1 = new(41),
            a2 = new(42);
        if (!cycle.Read(a1, false, true))
        {
            throw new System.Exception("initial chamber");
        }
        cycle.Fire(a1);
        for (int j = 0; j < 500; j++)
        {
            if (cycle.Read(a1, false, true) || cycle.Read(a2, false, true))
            {
                throw new System.Exception("held bolt");
            }
        }
        if (cycle.VisibleCount(4, 3, false) != 4 || cycle.VisibleCount(4, 4, false) != 4)
        {
            throw new System.Exception("premature deduction");
        }
        cycle.Eject();
        if (cycle.Read(a2, false, true) || cycle.VisibleCount(4, 3, false) != 4)
        {
            throw new System.Exception("ejection alone");
        }
        if (
            cycle.Read(a1, false, true)
            || cycle.Read(default, false, true)
            || !cycle.Read(a2, false, true)
        )
        {
            throw new System.Exception("ejection");
        }
        if (cycle.VisibleCount(4, 3, false) != 3)
        {
            throw new System.Exception("transfer");
        }
        cycle.Fire(a2);
        cycle.BeginReload();
        if (cycle.Read(a1, true, true))
        {
            throw new System.Exception("staged shell");
        }
        cycle.FeedRound();
        if (
            cycle.Read(default, true, true)
            || !cycle.Read(a1, true, true)
            || !cycle.Read(a1, true, true)
        )
        {
            throw new System.Exception("feed while topping up");
        }
        if (cycle.VisibleCount(1, 0, true) != 0)
        {
            throw new System.Exception("last round committed");
        }
        cycle.Fire(a1);
        cycle.FeedRound();
        if (cycle.Read(default, false, true) || cycle.VisibleCount(1, 0, false) != 1)
        {
            throw new System.Exception("event before slot");
        }
        if (!cycle.Read(a2, false, true) || cycle.VisibleCount(1, 0, false) != 0)
        {
            throw new System.Exception("last round feed");
        }
        cycle = default;
        if (cycle.VisibleCount(5, 4, true) != 5 || cycle.VisibleCount(0, 0, false) != 0)
        {
            throw new System.Exception("initial feed");
        }
        System.Console.WriteLine(
            "Magazine transfer: held, ejected, delayed feed, last cartridge and initial load passed"
        );
        cycle.Fire(a1);
        if (cycle.Read(a1, false, false) || !cycle.Read(a2, false, false))
        {
            throw new System.Exception("semi auto");
        }
        System.Console.WriteLine(
            "Chamber cycle held bolt, spent round, ejection, late shell, continued reload and semi auto passed"
        );
        if (
            !ChamberBonus(true, 1, 1, true)
            || ChamberBonus(true, 1, 0, false)
            || ChamberBonus(true, 1, 1, false)
            || ChamberBonus(false, 1, 1, true)
            || ChamberBonus(true, 6, 1, true)
            || ChamberBonus(true, 0, 0, false)
        )
        {
            throw new System.Exception("chamber bonus");
        }
        System.Console.WriteLine(
            "Chamber bonus: live, empty, spent, chamber-only, cylinder and open bolt passed"
        );
        var squad = SquadLayout(20, 810);
        if (
            squad.x != 11.25f
            || squad.y != 193.5f
            || squad.scale != .85f
            || SquadLayout(0, 810).x < 0
        )
        {
            throw new System.Exception("squad anchor");
        }
        for (int i = 0; i < 11; i++)
        {
            float x = PreviewTrackX(47 + 54 * .74f, 45 * .226f, i, 11);
            if (x < 47 || x + 216 - 54 * .74f + 3 > 278)
            {
                throw new System.Exception("preview overflow");
            }
        }
        System.Console.WriteLine("Squad placement and local preview rails passed");
        if (GrenadeSlide(-1) != 0 || GrenadeSlide(1) != 1 || GrenadeSlide(.24f) != .5f)
        {
            throw new System.Exception("slide endpoints");
        }
        for (int i = 0; i <= 48; i++)
        {
            if (GrenadeSlide(i * .01f) < GrenadeSlide((i - 1) * .01f))
            {
                throw new System.Exception("slide reversal");
            }
        }
        foreach (var scale in new[] { .5f, .85f, 1f, 2f })
        {
            foreach (var below in new[] { true, false })
            {
                for (int top = 0; top <= 662; top++)
                {
                    float y = GrenadeY(top, 148, 810, scale, below);
                    if (y < 0 || y + 32 * scale > 810 || y < top + 148 && y + 32 * scale > top)
                    {
                        throw new System.Exception("grenade bounds");
                    }
                }
            }
        }
        System.Console.WriteLine("Grenade timing, direction and 5304 placement cases passed");
        if(EffectColumns(126)!=5 || EffectColumns(119)!=4 || EffectColumns(0)!=1) throw new System.Exception("status columns");
        if(PoseMark(1,false)!=0 || PoseMark(0,false)!=6f/7 || PoseMark(.5f,false)!=3f/7 || PoseMark(1,true)!=1)
            throw new System.Exception("pose indicator");
        for(int z=0;z<=100;z++){
            float total=0;
            for(int q=0;q<16;q++)total+=StaminaCell(z*.01f,q);
            if(System.Math.Abs(total-z*.16f)>.0001f)throw new System.Exception("stamina fill");
        }
        if(!DestroyedLimb(true,1,65)||!DestroyedLimb(false,0,65)||DestroyedLimb(false,.1f,65)||DestroyedLimb(false,0,0))
            throw new System.Exception("destroyed limb flag");
        var limbSample=new byte[]{0,0,0,0,0, 12,230,33,246,9, 0,0,0,0,0};
        SolidLimb(limbSample,5,3);
        for(int ix=0;ix<15;ix++)if(limbSample[ix]!=(ix>=6&&ix<=8?255:0))throw new System.Exception("solid limb alpha");
        if(CompactRate(1132f)!="+1132" || CompactRate(-8.78f)!="-8.78")throw new System.Exception("compact rate");
        System.Console.WriteLine("Destroyed limb, silhouette and rate tests passed");
        if(LimbInk(1)!=0xe1e8ed || LimbInk(.99f)!=0xffdf82 || LimbInk(.55f)!=0xff9036 ||
            LimbInk(.2f)!=0xff4740 || LimbInk(0)!=0)throw new System.Exception("limb palette");
        int peaks=0;
        for(int ms=1;ms<900;ms++)
            if(LimbFlash(ms*.001f)>.5f && LimbFlash((ms-1)*.001f)<=.5f)peaks++;
        for(int tick=1;tick<=900;tick++)
            if(StartLimbFlash(.1f,tick) || StartLimbFlash(.99f,tick))
                throw new System.Exception("periodic chip damage flashed");
        if(!StartLimbFlash(1f,.64f) || StartLimbFlash(4,.63f) || !StartLimbFlash(4,1) || StartLimbFlash(-5,1) || peaks!=2 || LimbFlash(.64f)!=0 || CarePulse(0)>.21f || CarePulse(.75f)<.89f ||
            System.Math.Abs(CarePulse(1.5f)-CarePulse(0))>.001f)throw new System.Exception("limb response");
        System.Console.WriteLine("Limb colors, double flash and treatment cycle passed");
        if(AvoidVital(157,85,770,790,187,311,748,788,1440)!=321 ||
           AvoidVital(321,85,770,790,187,311,748,788,1440)!=321 ||
           AvoidVital(157,85,720,740,187,311,748,788,1440)!=157 ||
           AvoidVital(157,85,770,790,187,311,748,788,390)!=157)throw new System.Exception("quick hint");
        System.Console.WriteLine("Quick command collision, stable placement and bounds passed");
        if(HintLift(157,85,770,790,165,254,739.5f,782)!=70.5f ||
           HintLift(157,85,699.5f,719.5f,165,254,739.5f,782)!=0 ||
           HintLift(20,85,770,790,165,254,739.5f,782)!=0)throw new System.Exception("row hint");
        System.Console.WriteLine("Horizontal quick command clearance passed");
        int screens=0;
        foreach(var (sw,sh) in new[]{(1024,768),(1280,1024),(1280,720),(1366,768),(1920,1080),(1920,1200),(2560,1440),(3840,2160),(2560,1080),(3440,1440),(3840,1600),(5120,1440),(7680,2160)})
        foreach(int pct in new[]{0,50,100,AutoInset(sw,sh)})
        foreach(float gunScale in new[]{.5f,.85f,1f,2f})
        foreach(float opticScale in new[]{.5f,.85f,1f,2f})
        foreach(float grenadeScale in new[]{.5f,.85f,1f,2f})
        foreach(bool leftSlot in new[]{false,true}){
            float k=DisplayScale(sw,sh), screenW=sw/k,screenH=sh/k, inset=WideInset(screenW,screenH,pct);
            foreach(float px in new[]{inset,screenW-inset-41-344*gunScale})
            foreach(float py in new[]{0f,screenH-148*gunScale}){
                var dock=OpticDock(px,py,screenH,gunScale,grenadeScale,leftSlot,false,true,opticScale,inset);
                if(dock.grenadeX<inset-.01f || dock.opticX+76*opticScale>screenW-inset+.01f ||
                    dock.grenadeX+139*grenadeScale>dock.opticX+.01f ||
                    dock.opticY-11*opticScale<-.01f || dock.opticY+11*opticScale>screenH+.01f ||
                    dock.grenadeY<-.01f || dock.grenadeY+32*grenadeScale>screenH+.01f ||
                    (py==0?dock.opticY-11*opticScale<148*gunScale:dock.opticY+11*opticScale>py))
                    throw new System.Exception($"dock {sw} {sh} {dock}");
                screens++;
            }
        }
        if(ClearBottomPanel(450,700,540,110,165,720,384,50,6)!=604 ||
           ClearBottomPanel(557,700,326,66,165,720,384,50,6)!=700)
            throw new System.Exception("dial clearance");
        System.Console.WriteLine($"{screens} scaled docks across 13 resolutions passed");
        int layouts = 0;
        foreach (float w in new[] { .5f, .85f, 1f, 1.5f, 2f })
        {
            foreach (float g in new[] { .5f, .85f, 1f, 1.5f, 2f })
            {
                foreach (float x in new[] { 0f, 300f, 720f })
                {
                    foreach (bool leftAligned in new[] { true, false })
                    {
                        for (int y = 0; y <= 810 - 148 * w; y++)
                        {
                            var a = OpticDock(x, y, 810, w, g, leftAligned, false, true);
                            if (
                                a.opticY < 11 * w - .001f
                                || a.opticY + 11 * w > 810.001f
                                || a.grenadeY < -.001f
                                || a.grenadeY + 32 * g > 810.001f
                                || a.grenadeX < -.001f
                                || a.grenadeX + 139 * g > 1440.001f
                            )
                            {
                                throw new System.Exception(
                                    $"dock outside screen {x} {y} {w} {g} {leftAligned} {a}"
                                );
                            }
                            if (a.divider != (x + 264 * w >= 139 * g))
                            {
                                throw new System.Exception("alignment divider");
                            }
                            if (
                                a.divider
                                && (
                                    System.Math.Abs(a.grenadeY + 16 * g - a.opticY) > .001f
                                    || System.Math.Abs(
                                        a.grenadeX
                                            - (
                                                leftAligned
                                                    ? System.Math.Min(x, a.opticX - 139 * g)
                                                    : a.opticX - 139 * g
                                            )
                                    ) > .001f
                                )
                            )
                            {
                                throw new System.Exception("dock centers");
                            }
                            if (
                                a.grenadeX + 139 * g > a.opticX + 1 * w
                                && a.grenadeX < a.opticX + 76 * w
                                && System.Math.Abs(a.grenadeY + 16 * g - a.opticY)
                                    < 16 * g + 11 * w - .001f
                            )
                            {
                                throw new System.Exception("dock overlap");
                            }
                            if (
                                OpticDock(x, y, 810, w, g, leftAligned, true, true).divider
                                || OpticDock(x, y, 810, w, g, leftAligned, false, false).divider
                            )
                            {
                                throw new System.Exception("orphan divider");
                            }
                            layouts++;
                        }
                    }
                }
            }
        }
        System.Console.WriteLine($"{layouts} optic and grenade layout cases passed");
        if (
            !EmptyAmmo(0, false, true)
            || EmptyAmmo(0, true, true)
            || EmptyAmmo(1, false, true)
            || EmptyAmmo(0, false, false)
            || EmptyAmmo(-1, false, true)
        )
        {
            throw new System.Exception("empty ammo");
        }
        System.Console.WriteLine(
            "Confirmed empty, chamber bonus, reload gap and unknown ammo passed"
        );
        CheckBars();
        foreach (float screenSpan in new[] { 810f, 1080f, 1440f, 1920f, 2560f, 3440f })
        {
            foreach (float dim in new[] { 48f, 58f, 222f, 347f, 148f })
            {
                for (int size = 50; size <= 200; size += 5)
                {
                    float span = screenSpan - dim * size * .01f;
                    foreach (float relative in new[] { -.5f, 0, .05f, .33f, .5f, .84f, 1f, 1.15f })
                    {
                        float px = relative * span;
                        int anchor = EncodeAxis(px, span);
                        float actual = DecodeAxis(anchor, span, 7);
                        if (
                            actual < 0
                            || actual > span
                            || System.Math.Abs(actual - System.Math.Clamp(px, 0, span)) > .2f
                        )
                        {
                            throw new System.Exception("layout bounds");
                        }
                        if (System.Math.Abs(DecodeAxis(anchor, span * 2, 7) - 2 * actual) > .01f)
                        {
                            throw new System.Exception("resolution");
                        }
                    }
                }
            }
        }
        if (DecodeAxis(-1, 800, 215) != 215 || EncodeAxis(200, 0) != 0)
        {
            throw new System.Exception("auto layout");
        }
        System.Console.WriteLine("7440 layout bounds, scale and resolution cases passed");
        foreach (float stackHeight in new[] { 117f, 154f, 161f, 198f })
        {
            var bars = VitalLayout(620, 620 + stackHeight, 900, 18, 0);
            if (
                bars.top != 620
                || System.Math.Abs(4 * bars.row + 3 * bars.gap - stackHeight) > .01f
            )
            {
                throw new System.Exception("stance alignment");
            }
        }
        if (
            VitalLayout(0, 0, 810, 18, 0).top != 626
            || VitalLayout(650, 800, 810, 18, 100).top != 660
        )
        {
            throw new System.Exception("fallback");
        }
        System.Console.WriteLine("Vitals: top, bottom, row spacing and bounds passed");
        if (
            Output(0, 0, 2f / 3, 2f / 3, 2560, 1440, true) != (0f, 0f, 2560f, 1440f)
            || Output(.25f, .25f, .5f, .5f, 2560, 1440, true) != (640f, 360f, 1280f, 720f)
        )
        {
            throw new System.Exception("scaled viewport");
        }
        for (int i = 0; i < 16; i++)
        {
            if (
                FreshOutline(
                    12,
                    12 + (i & 1),
                    8,
                    8 + (i & 2),
                    2560,
                    1440,
                    2560 + (i & 4),
                    1440 + (i & 8)
                ) != (i == 0)
            )
            {
                throw new System.Exception("outline frame");
            }
        }
        System.Console.WriteLine("16 outline frame, camera and viewport gates passed");
        for (int i = 0; i < 32; i++)
        {
            if (
                SuppressZero((i & 1) != 0, (i & 2) != 0, (i & 4) != 0, (i & 8) != 0, (i & 16) != 0)
                != (i == 30)
            )
            {
                throw new System.Exception("zeroing gate");
            }
        }
        foreach (var str in new[] { "25", "100 m", " 50米 ", "200 м" })
        {
            if (!DistanceLabel(str))
            {
                throw new System.Exception("distance");
            }
        }
        foreach (var str in new[] { null, "", "4x", "1.5×", "AUTO", "25/30", "0" })
        {
            if (DistanceLabel(str))
            {
                throw new System.Exception("optic zoom");
            }
        }
        System.Console.WriteLine("Native zeroing gate and distance labels passed");
        if (
            ZeroRange(0, 0, 0, 100, true) != 100
            || ZeroRange(0, 150, 0, 100, true) != 150
            || ZeroRange(0, 0, 200, 100, true) != 200
            || ZeroRange(50, 150, 0, 100, false) != 50
            || ZeroRange(0, 0, 0, 100, false) != 0
            || ZeroRange(0, 0, 0, 0, true) != 0
            || ParseDistance("150 m") != 150
            || ParseDistance("50米") != 50
            || ParseDistance("1.5×") != 0
        )
        {
            throw new System.Exception("iron zero");
        }
        System.Console.WriteLine(
            "Iron zero: live, indexed, native, fixed, no range and scope switch passed"
        );
        if (
            ZeroDirection(25, 100, true) != 1
            || ZeroDirection(100, 25, true) != -1
            || ZeroDirection(25, 25, true) != 0
            || ZeroDirection(25, 100, false) != 0
            || ZeroDirection(0, 25, true) != 0
            || ZeroDirection(25, 0, true) != 0
        )
        {
            throw new System.Exception("zero direction");
        }
        float lastSlide = 0;
        for (int ms = 0; ms <= 240; ms++)
        {
            float slide = ZeroSlide(ms * .001f);
            if (slide < lastSlide || slide > 1 || ms >= 210 && slide != 1)
            {
                throw new System.Exception("slide");
            }
            lastSlide = slide;
        }
        if (
            Caliber("Caliber556x45NATO") != "5.56×45"
            || Caliber("Caliber9x19PARA") != "9×19"
            || Caliber("Caliber762x54R") != "7.62×54R"
            || Caliber(null) != ""
            || Caliber("unknown") != ""
        )
        {
            throw new System.Exception("caliber");
        }
        System.Console.WriteLine("Zeroing directions, sight switch, timing and caliber passed");
        for (int deg = -720; deg <= 720; deg++)
        {
            if (Bearing(deg) < 0 || Bearing(deg) >= 360 || (Bearing(deg) - deg) % 360 != 0)
            {
                throw new System.Exception("heading");
            }
        }
        foreach (float w in new[] { 1440f, 1890f, 2880f })
        {
            foreach (float h in new[] { 810f, 900f, 1080f })
            {
                foreach (bool compass in new[] { false, true })
                {
                    for (int pct = 50; pct <= 200; pct++)
                    {
                        float z = pct * .01f;
                        foreach (int dx in new[] { -560, 0, 560 })
                        {
                            float xx = KillX(w, dx, z);
                            if (xx < 137.25f * z || xx > w - 137.25f * z)
                            {
                                throw new System.Exception("kill x");
                            }
                        }
                        foreach (int dy in new[] { -440, 0, 220 })
                        {
                            float yy = KillY(h, dy, z, compass);
                            if (yy < 40 * z || yy + 30 * z > h - (compass ? 112 : 10))
                            {
                                throw new System.Exception("kill y");
                            }
                        }
                    }
                }
            }
        }
        System.Console.WriteLine("Compass wrap and 50-200% kill layout passed");
        if (
            !Skull(0, -12)
            || Skull(7, 0)
            || Skull(-7, 0)
            || Skull(0, 5)
            || !Skull(0, 12)
            || Skull(2, 12)
            || Skull(14, -14)
        )
        {
            throw new System.Exception("skull alpha");
        }
        if (
            Chain(2, 2.019f) != 3
            || Chain(3, 2.02f) != 1
            || Chain(0, 12) != 1
            || Open(-1) != 0
            || Open(1) != 1
        )
        {
            throw new System.Exception("kill timing");
        }
        for (int d = 0; d <= 270; d++)
        {
            float bend = DialBend(d);
            if (
                bend != DialBend(-d)
                || bend < 0
                || 57 + bend + 12 + 21 > 110
                || d > 0 && bend < DialBend(d - 1)
            )
            {
                throw new System.Exception("arc bounds");
            }
        }
        System.Console.WriteLine("Compass arc 541 offsets passed");
        for (int mode = 0; mode < 4; mode++)
        {
            int partials = 0;
            for (int u = -1080; u < 1080; u++)
            {
                float px = (u + .5f) * .25f;
                for (int v = -48; v <= 88; v++)
                {
                    float py = (v + .5f) * .25f;
                    var a = DialCoverage(mode, px, py, 1.5f, 9);
                    if (a != DialCoverage(mode, -px, py, 1.5f, 9))
                    {
                        throw new System.Exception("mask symmetry");
                    }
                    if (a > 0 && a < 255)
                    {
                        partials++;
                    }
                }
                if (mode == 0 && DialCoverage(0, px, DialBend(px), 0, 0) != 255)
                {
                    throw new System.Exception("arc discontinuity");
                }
            }
            if (partials == 0)
            {
                throw new System.Exception("missing antialiasing");
            }
        }
        System.Console.WriteLine("Compass antialias masks passed");
        for (int i = 0; i <= 2020; i++)
        {
            float t = i * .001f;
            var (x, y, opacity) = BannerFrame(t, DefaultBannerTenths / 10f);
            if (i == 0 && (x < .8f || y < .8f || opacity < .75f) || opacity < 0 || opacity > 1)
            {
                throw new System.Exception("banner latency");
            }
            if (x < 0 || x > 1 || y < 0 || y > 1 || y > x + .001f)
            {
                throw new System.Exception("fold bounds");
            }
        }
        for (int d = MinBannerTenths; d <= MaxBannerTenths; d++)
        {
            float duration = d / 10f;
            if (BannerFrame(duration - .201f, duration).alpha < .999f
                || System.Math.Abs(BannerFrame(duration - .1f, duration).alpha - .5f) > .00001f
                || BannerFrame(duration, duration).alpha != 0
                || BannerFrame(duration + .1f, duration).alpha != 0
                || Chain(1, 1.9f) != 2 || Chain(1, 2.02f) != 1)
                throw new System.Exception("Independent banner duration and chain window");
        }
        System.Console.WriteLine("All 26 banner durations, 200 ms fade and 2.02 s chain window passed");
        System.Console.WriteLine("Skull, chain and 2021 animation samples passed");
        for (int i = 0; i <= 3600; i++)
        {
            float t = i / 1000f;
            int step = PreviewStep(9, t);
            if (
                step
                    != (
                        i < 790 ? 0
                        : i < 1580 ? 1
                        : 2
                    )
                || PreviewKind(9, step) != (step == 1 ? 7 : 6)
            )
            {
                throw new System.Exception("triple");
            }
            foreach (int sample in new[] { 0, 1, 3, 8, 5, 6, 7 })
            {
                if (PreviewStep(sample, t) != 0 || PreviewKind(sample, 0) != sample)
                {
                    throw new System.Exception("single");
                }
            }
        }
        System.Console.WriteLine("8 preview routes, 3601 timing samples passed");
        var alpha = new byte[80];
        alpha[23] = 255;
        alpha[56] = 128;
        alpha[0] = 8;
        if (
            !InkBounds(alpha, 10, 8, out var left, out var bottom, out var width, out var height)
            || left != 2
            || bottom != 1
            || width != 6
            || height != 6
        )
        {
            throw new System.Exception("trim");
        }
        if (InkBounds(new byte[4], 2, 2, out _, out _, out _, out _))
        {
            throw new System.Exception("empty");
        }
        if (
            !InkBounds(
                new byte[] { 255, 0, 0, 255 },
                2,
                2,
                out left,
                out bottom,
                out width,
                out height
            )
            || left != 0
            || bottom != 0
            || width != 2
            || height != 2
        )
        {
            throw new System.Exception("edges");
        }
        if (PanelWidth - 4 - OverflowWidth - 3 * MagStep < ReserveStart)
        {
            throw new System.Exception("mag layout");
        }
        CheckMasks();
        if (
            !BadgePoint(.5f, .5f, 4, 1440, 810, 702, 390, 210, out var bx, out var by)
            || bx != 702
            || by != 390
            || !BadgePoint(.75f, .25f, 4, 1440, 810, 702, 390, 210, out bx, out by)
            || bx != 807
            || by != 495
            || !BadgePoint(.25f, .5f, 4, 1440, 810, 0, 0, 0, out bx, out by)
            || bx != 360
            || by != 405
            || BadgePoint(.99f, .99f, 4, 1440, 810, 702, 390, 210, out _, out _)
            || BadgePoint(.5f, .5f, -1, 1440, 810, 0, 0, 0, out _, out _)
            || BadgePoint(1.2f, .5f, 4, 1440, 810, 0, 0, 0, out _, out _)
        )
        {
            throw new System.Exception("ADS projection");
        }
        HandFade fadeTest = default;
        if (fadeTest.Sample(0, false, false) != 1 || fadeTest.Sample(5, false, true) != 1)
            throw new System.Exception("Idle transition start");
        float partialAlpha = fadeTest.Sample(5.17f, false, true);
        if (
            partialAlpha <= 0
            || partialAlpha >= 1
            || fadeTest.Sample(5.17f, false, false) != partialAlpha
            || fadeTest.Sample(5.27f, false, false) != 1
        )
            throw new System.Exception("Interrupted idle fade");
        fadeTest.Sample(6, true, false);
        if (
            fadeTest.Sample(6.23f, true, false) != 0
            || fadeTest.Sample(7, false, false) != 0
            || fadeTest.Sample(7.1f, false, false) != 1
        )
            throw new System.Exception("Stowed restore");
        foreach (int radius in new[] { 42, 80, 162, 271, 350 })
        {
            for (int dx = 0; dx < radius + 50; dx++)
            {
                float aIn = LensAlpha(dx, 0, radius, true);
                float aOut = LensAlpha(dx, 0, radius, false);
                if (
                    aIn * aOut != 0
                    || aIn < 0
                    || aIn > 1
                    || aOut < 0
                    || aOut > 1
                    || (dx == 0 && aIn != 1)
                    || (dx == radius && aIn + aOut != 0)
                    || (dx > radius + 40 && aOut != 1)
                )
                    throw new System.Exception("PIP rim guards");
            }
        }
        if (
            LensBlend(1, 1, .01f, false) != 1
            || LensBlend(15, 0, .01f, true) != 1
            || LensBlend(0, 1, .01f, true) >= 1
        )
            throw new System.Exception("Lens reset and jitter filter");
        System.Console.WriteLine("Lens rim, zoom reset, stow and idle interruption passed");
        foreach (int fps in new[] { 30, 60, 144 })
        {
            float dt = 1f / fps,
                position = 0,
                peak = 0;
            for (int i = 0; i < fps; i++)
            {
                float delta = (i % 2 == 0 ? 3 : -3) - position;
                position += delta * PipBlend(delta * delta, dt, true);
                if (i > fps / 2)
                    peak = System.Math.Max(peak, System.Math.Abs(position));
            }
            if (peak > 1.5f || PipBlend(324, dt, true) != 1 || PipBlend(1, dt, false) != 1)
                throw new System.Exception("PiP jitter or scope reset");
            System.Console.WriteLine($"PiP {fps} fps simulated +/-3 peak {peak:F2}");
            float old = 0,
                walk = 0,
                oldPeak = 0,
                walkPeak = 0;
            for (int i = 0; i < fps * 3; i++)
            {
                float y = 8 * System.MathF.Sin(4 * System.MathF.PI * i * dt);
                old += (y - old) * PipBlend((y - old) * (y - old), dt, true);
                walk = WalkBadgeY(walk, y, dt);
                if (i < fps)
                    continue;
                oldPeak = System.Math.Max(oldPeak, System.Math.Abs(old));
                walkPeak = System.Math.Max(walkPeak, System.Math.Abs(walk));
            }
            if (walkPeak > oldPeak * .55f || WalkBadgeY(0, 30, dt) != 30)
                throw new System.Exception("Walking bob or large vertical step");
            System.Console.WriteLine(
                $"PiP walking {fps} fps 2Hz peak {oldPeak:F2} -> {walkPeak:F2}"
            );
        }
        var impacts = new System.Collections.Generic.HashSet<string>();
        int accepted = 0;
        for (int shot = 0; shot < 40; shot++)
        {
            if (shot % 4 == 0)
                continue;
            for (int repeat = 0; repeat < 3; repeat++)
                if (NewImpact(impacts, "round" + shot, shot + repeat, shot))
                    accepted++;
        }
        if (
            accepted != 30
            || !NewImpact(impacts, null, 88, 1)
            || NewImpact(impacts, "", 88, 1)
            || !NewImpact(impacts, null, 88, 2)
        )
            throw new System.Exception("impact count");
        System.Console.WriteLine(
            "40 shots, 10 misses, 90 callbacks -> 30 hits; mixed IDs and fallback passed"
        );
        System.Console.WriteLine("ADS badge projection passed");
        var pins = new System.Collections.Generic.List<(float x, int count, int alert)>();
        for (int n = 1; n <= 4; n++)
        {
            pins.Clear();
            for (int k = 0; k < n; k++)
            {
                AddPin(pins, 270);
            }
            MergePins(pins);
            if (
                pins.Count != 1
                || pins[0].count != n
                || pins[0].x != 270
                || PinDistance(0, 0, n) >= 0
            )
            {
                throw new System.Exception("pin count");
            }
            foreach (int side in new[] { -1, 0, 1 })
            {
                foreach (int sign in new[] { -1, 1 })
                {
                    for (int k = 1; k <= 3; k++)
                    {
                        if (
                            (PinDistance(sign * (11.6f + 5 * (k - 1)), 0, n, side) < 0)
                            != (k < n && sign * side >= 0)
                        )
                        {
                            throw new System.Exception("directional pin");
                        }
                    }
                }
            }
            if (
                PinSide(-14) != -1
                || PinSide(14) != 1
                || PinSide(-13.5f) != 0
                || PinSide(13.5f) != 0
            )
            {
                throw new System.Exception("center band");
            }
        }
        pins.Clear();
        foreach (float x in new float[] { 103, -100, 100, -99 })
        {
            AddPin(pins, x);
        }
        MergePins(pins);
        if (pins.Count != 2 || pins[0].x != -99.5f || pins[1].x != 101.5f)
        {
            throw new System.Exception("split pairs");
        }
        pins.Clear();
        foreach (float x in new float[] { 113, 20, 0, 100 })
        {
            AddPin(pins, x);
        }
        MergePins(pins);
        if (pins.Count != 4)
        {
            throw new System.Exception("separate pins");
        }
        System.Console.WriteLine(
            "Compass diamonds, left/right/center arrows, edge clamp, split pairs and separation passed"
        );
        if (
            AlertBearing(0, -1) != 0
            || AlertBearing(-1, 0) != 90
            || AlertBearing(1, 0) != 270
            || !float.IsNaN(AlertBearing(0, 0))
            || CompassEdge(145) != 1
            || CompassEdge(270) > .17f
            || CompassEdge(-210) != CompassEdge(210)
            || CompassEdge(210) <= CompassEdge(270)
            || ExitScale(0) != 1
            || ExitScale(1.4f) != 0
            || ExitGap(1.7f) != 62
            || ExitGap(2.1f) != 0
        )
        {
            throw new System.Exception("events");
        }
        pins.Clear();
        AddPin(pins, 10, 1);
        AddPin(pins, 11, 3);
        MergePins(pins);
        if (pins[0].alert != 3 || FriendAlert(false, true, true) != 2)
        {
            throw new System.Exception("priority");
        }
        System.Console.WriteLine(
            "Incoming angles, compass expansion, group priority, shutdown and gap passed"
        );
        float previousGap = 124;
        for (int frame = 0; frame <= 220; frame++)
        {
            float age = frame * .01f;
            float gap = ExitGap(age) + ExitGap(age - .08f);
            if (gap > previousGap || gap < 0 || gap > 124)
            {
                throw new System.Exception("double exit");
            }
            previousGap = gap;
        }
        if (previousGap != 0)
        {
            throw new System.Exception("exit gap");
        }
        System.Console.WriteLine("Two simultaneous squad exits: row spacing passed");
        if (
            Distant(false, 99 * 99)
            || !Distant(false, 101 * 101)
            || !Distant(true, 96 * 96)
            || Distant(true, 95 * 95)
        )
        {
            throw new System.Exception("distance hysteresis");
        }
        foreach (int fps in new[] { 30, 60, 120, 144 })
        {
            foreach (float delay in new[] { 0f, .2f })
            {
                float prior = 248;
                int done = 0;
                for (int frame = 0; frame <= fps * 3; frame++)
                {
                    float total = 0;
                    done = 0;
                    foreach (int index in new[] { 2, 0, 3, 1 })
                    {
                        float age = (float)frame / fps - index * delay;
                        float gap = ExitGap(age);
                        if (gap < 0 || gap > 62 || ExitScale(age) < 0 || ExitScale(age) > 1)
                        {
                            throw new System.Exception("exit bounds");
                        }
                        if (age >= 2.07f)
                        {
                            if (gap != 0)
                            {
                                throw new System.Exception("gap at removal");
                            }
                            done++;
                        }
                        total += gap;
                    }
                    if (total > prior + .001f)
                    {
                        throw new System.Exception("exit jump");
                    }
                    prior = total;
                }
                if (done != 4 || prior != 0)
                {
                    throw new System.Exception("exit cleanup");
                }
            }
        }
        System.Console.WriteLine(
            "Four exits: simultaneous and staggered at 30/60/120/144 FPS, distance hysteresis passed"
        );
        int reserve = 0;
        foreach (
            var (slot, n) in new[]
            {
                ("TacticalVest", 28),
                ("Pockets", 5),
                ("Backpack", 40),
                ("SecuredContainer", 20),
            }
        )
            if (ScanPocket(slot))
            {
                reserve += n;
            }
        if (reserve != 33)
        {
            throw new System.Exception("loose reserves");
        }
        System.Console.WriteLine("Loose ammo sources: 28+5=33, excluded 40+20");
        int mdrSpare = 0;
        foreach (var source in new[] { "TacticalVest", "Backpack", "Backpack" })
        {
            if (MagazineSource(source))
            {
                mdrSpare++;
            }
        }
        if (
            mdrSpare != 1
            || !MagazineSource("Pockets")
            || MagazineSource("SecuredContainer")
            || MagazineSource("FirstPrimaryWeapon")
            || ScanPocket("Backpack")
        )
        {
            throw new System.Exception("magazine sources");
        }
        System.Console.WriteLine(
            "MDR one rig + two backpack magazines: 1 spare. Pockets and loose stock passed"
        );
        foreach (bool compact in new[] { false, true })
        {
            var strip = new ReserveRow(compact);
            if (
                strip.icon > strip.bar
                || strip.bar + 1 > strip.text
                || strip.text + strip.font + 6 > strip.height
                || compact && 81 + strip.height > 122
            )
            {
                throw new System.Exception("reserve vertical crop");
            }
            for (int n = 1; n <= 8; n++)
            {
                int show = System.Math.Min(n, 3),
                    right = PanelWidth - ReserveStart - 4 - (n > 3 ? OverflowWidth : 0);
                if (
                    n > 3
                    && (
                        OverflowWidth != 56
                        || right + OverflowWidth != PanelWidth - ReserveStart - 4
                    )
                )
                {
                    throw new System.Exception("extra magazine count alignment");
                }
                for (int i = 0; i < show; i++)
                {
                    float x = MagX(right, show, i, 1, false);
                    if (x < 0 || x + 40 > PanelWidth - ReserveStart)
                    {
                        throw new System.Exception("reserve horizontal crop");
                    }
                }
            }
        }
        System.Console.WriteLine("Standard and compact reserve bounds passed (1-8 magazines)");
        if (
            !SingleReserve("40×46", true, false)
            || !SingleReserve("40×46", false, true)
            || SingleReserve(".357 MAG", false, true)
            || SingleReserve("40×46", false, false)
        )
        {
            throw new System.Exception("stock");
        }
        if (
            FiredCells(63, 59, 4, false) != 4
            || FiredCells(5, 1, 0, false) != 0
            || FiredCells(1, 0, 0, true) != 1
            || FiredCells(0, 1, 0, true) != 0
        )
        {
            throw new System.Exception("flash");
        }
        if (
            Profile(32, false) != 0
            || Profile(20, false) != 20
            || Profile(80, true) >= Profile(40, true)
            || Profile(104, true) >= Profile(80, true)
        )
        {
            throw new System.Exception("profile");
        }
        System.Console.WriteLine("Reserve, flash and shell profiles passed");
        System.Console.WriteLine("Alpha crop and layout passed");
        const string key = "60194943740c5d77f6705eea ShortName",
            raw = "patron_556x45_mk_318_mod_0";
        if (
            ItemLabel(key, "SOST", raw, "—") != "SOST"
            || ItemLabel(key, key, raw, "—") != "—"
            || ItemLabel(key, null, "M4A1", "—") != "M4A1"
        )
        {
            throw new System.Exception("ammo labels");
        }
        System.Console.WriteLine("3 item labels passed");
        for (int mask = 0; mask < 32; mask++)
        {
            bool Bit(int b) => (mask & (1 << b)) != 0;
            int expected = Bit(4) ? 5 : 0;
            if (Bit(2))
            {
                expected = Bit(3) ? 2 : 1;
            }
            if (Bit(1))
            {
                expected = 4;
            }
            if (Bit(0))
            {
                expected = 3;
            }
            if (HitKind(Bit(0), Bit(1), Bit(2), Bit(3), Bit(4)) != expected)
            {
                throw new System.Exception("armor/head priority");
            }
        }
        if (
            MarkerLife(0, true) != .36f
            || MarkerLife(0, false) != .28f
            || MarkerLife(7, true) != .30f
        )
        {
            throw new System.Exception("marker time");
        }
        for (int k = 0; k < 8; k++)
        {
            foreach (bool alt in new[] { false, true })
            {
                foreach (bool burst in new[] { false, true })
                {
                    if (MarkerDuration(k, alt, false, burst) != MarkerLife(k, alt))
                    {
                        throw new System.Exception("legacy marker");
                    }
                    if (k >= 6 && MarkerDuration(k, alt, true, burst) != .30f)
                    {
                        throw new System.Exception("kill");
                    }
                    if (k < 6 && MarkerDuration(k, alt, true, burst) > .20f)
                    {
                        throw new System.Exception("hit time");
                    }
                }
            }
        }
        for (int i = 50; i <= 200; i++)
        {
            foreach (bool alt in new[] { false, true })
            {
                float size = i / 100f;
                if (
                    ClearRadius(size, 0, alt) < 15
                    || ClearRadius(size, 1, alt) < ClearRadius(size, 0, alt)
                )
                {
                    throw new System.Exception("clear radius");
                }
            }
        }
        if (
            !BurstHit(0, 1, .1f)
            || BurstHit(6, 0, .05f)
            || BurstHit(0, 1, .25f)
            || PreviewStep(10, 2) != 7
            || PreviewKind(10, 7) != 0
            || AimOpacity(.04f, 0, 0, 0) != .6f
            || AimOpacity(.04f, 6, 0, 0) != 1
            || AimOpacity(.04f, 0, 40, 0) != 1
            || AimOpacity(.22f, 0, 0, 0) != 1
        )
        {
            throw new System.Exception("burst preview");
        }
        for (int k = 0; k < 8; k++)
        {
            foreach (bool alt in new[] { false, true })
            {
                foreach (bool clear in new[] { false, true })
                {
                    foreach (bool burst in new[] { false, true })
                    {
                        float original = MarkerDuration(k, alt, clear, burst);
                        for (int percent = 50; percent <= 175; percent++)
                        {
                            float actual = StrokeLife(k, alt, clear, burst, percent);
                            if (
                                System.Math.Abs(
                                    actual - (k >= 6 ? original : original * percent / 100f)
                                ) > .000001f
                                || actual >= 1
                                || actual <= 0
                            )
                            {
                                throw new System.Exception("stroke duration");
                            }
                        }
                    }
                }
            }
        }
        for (int gap = -12; gap <= 20; gap++)
        {
            if (
                StrokeGap(8, gap) < 3
                || StrokeGap(18, gap) != 18 + gap
                || StrokeGap(10, gap) > StrokeGap(10, gap + 1)
            )
            {
                throw new System.Exception("stroke gap");
            }
        }
        System.Console.WriteLine(
            "32 hit classifications, clear sight, legacy markers, 8064 duration cases, gap and burst preview passed"
        );
        int[] sounds = { 0, 0, 0, 2, 0, 1, 3, 3 };
        for (int i = 0; i < sounds.Length; i++)
        {
            if (Cue(i) != sounds[i])
            {
                throw new System.Exception("cue");
            }
        }
        System.Console.WriteLine("8 audio routes passed");
        var categories = new[] { 0, 1, 1, 2, 1, 3, 4, 5, 6 };
        for (int i = 0; i < categories.Length; i++)
        {
            if (VisualGroup(i) != categories[i])
            {
                throw new System.Exception("visual category");
            }
        }
        for (int i = 0; i <= 100; i++)
        {
            float p = i / 100f;
            if (
                StrokeMotion(0, p) != 0
                || StrokeMotion(3, p) != 0
                || System.Math.Abs(StrokeMotion(1, p) + StrokeMotion(2, p) - 6) > .0001f
                || System.Math.Abs(StrokeMotion(2, p) - 6 * p) > .0001f
            )
            {
                throw new System.Exception("stroke motion");
            }
        }
        System.Console.WriteLine("7 visual groups and stroke movement passed");
        foreach (float scale in new[] { 1f, 1.5f, 2560f / 1440f, 2f })
        {
            float w = 2560 / scale,
                h = 1440 / scale;
            if (
                !ProjectReticle(.5f, .5f, 1, w, h, out float x, out float y)
                || System.Math.Abs(x * scale - 1280) > .01f
                || System.Math.Abs(y * scale - 720) > .01f
            )
            {
                throw new System.Exception("screen center");
            }
            if (
                !ProjectReticle(.25f, .75f, 2, w, h, out x, out y)
                || System.Math.Abs(x * scale - 640) > .01f
                || System.Math.Abs(y * scale - 360) > .01f
            )
            {
                throw new System.Exception("screen quarter");
            }
            if (
                ProjectReticle(.5f, .5f, -1, w, h, out x, out y)
                || ProjectReticle(3, .5f, 1, w, h, out x, out y)
                || ProjectReticle(float.NaN, .5f, 1, w, h, out x, out y)
                || ProjectReticle(.5f, .5f, float.PositiveInfinity, w, h, out x, out y)
            )
            {
                throw new System.Exception("clip");
            }
        }
        if (
            FactionLabel(true, "Pmc", null) != "PMC"
            || FactionLabel(false, "ScavRole/Boss", "Boss") != "Boss"
            || FactionLabel(false, "ScavRole/Follower", "保镖") != "保镖"
            || FactionLabel(false, "ScavRole/Sectant", "???") != "???"
            || FactionLabel(false, "ScavRole/Unknown", "ScavRole/Unknown") != "Scav"
        )
        {
            throw new System.Exception("Faction localization fallback");
        }
        System.Console.WriteLine("Faction labels passed");
        CheckReticleRecovery();
        System.Console.WriteLine("Projection passed");
        foreach (int fps in new[] { 30, 60, 120, 144, 240 })
        {
            float v = 1,
                dt = 1f / fps;
            for (int j = 0; j < System.Math.Ceiling(.24 * fps); j++)
            {
                v = SprintVisibility(v, true, dt);
            }
            if (v > .0001f)
            {
                throw new System.Exception("sprint hide");
            }
            for (int j = 0; j < System.Math.Ceiling(.16 * fps); j++)
            {
                v = SprintVisibility(v, false, dt);
            }
            if (v < .9999f)
            {
                throw new System.Exception("sprint show");
            }
            if (
                BadgeBlend(.0001f, dt, true) >= BadgeBlend(.04f, dt, true)
                || BadgeBlend(.12f, dt, true) != 1
                || BadgeBlend(0, dt, false) != 1
            )
            {
                throw new System.Exception("ADS stability");
            }
        }
        if (
            FeedbackMask(false, false, false, true, false, false) != 0
            || FeedbackMask(false, false, true, true, false, false) != 6
            || FeedbackMask(false, false, false, false, true, false) != 2
            || FeedbackMask(false, false, false, false, false, true) != 2
            || FeedbackMask(false, true, false, false, false, false) != 3
            || FeedbackMask(true, false, false, false, false, false) != 3
        )
            throw new System.Exception("feedback consumers");
        foreach (int hz in new[] { 30, 60, 144 })
        {
            float a = 0;
            for (int j = 0; j < hz / 5; j++)
                a = RangeFade(a, true, 1f / hz);
            if (a != 1)
                throw new System.Exception("range enter");
            for (int j = 0; j < hz / 3; j++)
                a = RangeFade(a, false, 1f / hz);
            if (a != 0)
                throw new System.Exception("range exit");
        }
        System.Console.WriteLine("Feedback gates, extended layouts and range transitions passed");
        System.Console.WriteLine("Sprint fade and ADS stabilization passed");
        for (int i = 0; i < 32; i++)
        {
            if (
                ShowShot(
                    "A",
                    (i & 1) == 0 ? "A" : "B",
                    (i & 2) == 0,
                    (i & 4) != 0,
                    (i & 8) == 0,
                    (i & 16) == 0
                ) != (i == 0)
            )
            {
                throw new System.Exception("shot");
            }
            if (
                ShowShot(
                    "A",
                    (i & 1) == 0 ? "A" : "B",
                    false,
                    (i & 4) != 0,
                    (i & 8) == 0,
                    (i & 16) == 0,
                    (i & 2) == 0
                ) != (i == 0)
            )
            {
                throw new System.Exception("Fika remote bot filter");
            }
        }
        if (
            !Squad("a", "a", false, false)
            || Squad("0", "0", false, false)
            || Squad("a", "b", false, false)
            || Squad("a", "a", true, false)
            || Squad("a", "a", false, true)
        )
        {
            throw new System.Exception("group");
        }
        if (Ratio(3, 0) != 0 || Ratio(1, 2) != .5f || Ratio(3, 2) != 1 || Ratio(-1, 2) != 0)
        {
            throw new System.Exception("ratio");
        }
        if (
            Offset(359, 1) != 2
            || Offset(1, 359) != -2
            || Offset(0, -90) != -90
            || Offset(270, 0) != 90
            || Offset(0, 180) != -180
        )
        {
            throw new System.Exception("compass wrap");
        }
        for (int heading = 0; heading < 360; heading++)
        {
            for (int target = -180; target <= 180; target++)
            {
                float d = Offset(heading, target);
                if (d < -180 || d >= 180 || (heading + d - target) % 360 != 0)
                {
                    throw new System.Exception("bearing");
                }
            }
        }
        if (
            Squad(null, null, false, false)
            || Squad("", "", false, false)
            || Squad(" ", " ", false, false)
        )
        {
            throw new System.Exception("empty group");
        }
        System.Console.WriteLine("Shot, group, ratio and 129960 heading pairs passed");
    }
}
