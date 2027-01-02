using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using Comfort.Common;
using EFT;
using EFT.Ballistics;
using EFT.Counters;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

namespace ResonanceHUD;

using static ResonanceHUD.Plugin;

// A kill is confirmed only when the local statistics manager records a new victim.
static partial class Hud
{
    static float killTime = -10;
    // Capture once per event so moving the slider cannot revive an expired banner.
    static float activeBannerSeconds;
    static string killTitle = "",
        killDetail = "";
    static int chain;
    static bool killHead;
    static string victimDisplay;
    static bool killWarning;

    static double KillPoints(Player player)
    {
        var c = player.Profile.EftStats.SessionCounters;
        double parts =
            c.Get(PredefinedCounters.ExpKillBase)
            + c.Get(PredefinedCounters.ExpKillBodyPartBonus)
            + c.Get(PredefinedCounters.ExpKillStreakBonus);
        return parts;
    }

    // Measure only callback-to-draw submission, never network RTT or GPU presentation.
    struct FeedbackTiming
    {
        long start;
        int frame,
            count,
            maxFrames,
            merged,
            skipped;
        double sum,
            peak;
        internal bool Pending => start != 0;

        internal void Start(long stamp)
        {
            if (start != 0)
            {
                merged++;
                return;
            }
            start = stamp;
            frame = Time.frameCount;
        }

        internal void Draw(float age, float life)
        {
            if (start == 0)
            {
                return;
            }
            if (age >= 0 && age < life)
            {
                double ms =
                    (System.Diagnostics.Stopwatch.GetTimestamp() - start)
                    * 1000d
                    / System.Diagnostics.Stopwatch.Frequency;
                sum += ms;
                peak = Math.Max(peak, ms);
                count++;
                maxFrames = Math.Max(maxFrames, Time.frameCount - frame);
            }
            else
            {
                skipped++;
            }
            start = 0;
        }

        internal void Flush(string label, bool end = false)
        {
            if (!end && count < 20)
            {
                return;
            }
            if (count + merged + skipped > 0 || start != 0)
            {
                Debug.Log(
                    $"[Resonance HUD] callback-to-draw {label} n={count} avg={sum / Math.Max(1, count):F2}ms max={peak:F2}ms maxFrames={maxFrames} merged={merged} expired={skipped} pending={start != 0}"
                );
            }
            if (end)
            {
                this = default;
            }
            else
            {
                count = maxFrames = merged = skipped = 0;
                sum = peak = 0;
            }
        }
    }

    static FeedbackTiming hitTiming,
        killTiming;

    static (string profile, EBodyPart part, float time) syncedDeath;
    static int killPartLogs;

    sealed class KillSample
    {
        internal string profile;
        internal EBodyPart part = EBodyPart.Common;
        internal long stamp;
        internal int victims;
        internal string weapon;
        internal double points = double.NaN,
            total = double.NaN;
    }

    static void ReportKillFeedbackError(Exception e)
    {
        if (!killWarning)
        {
            Debug.LogWarning("[Resonance HUD] kill feedback " + e);
        }
        killWarning = true;
    }

    static void BeforeKill(BaseStatisticsManager __instance, DamageInfo __0, out KillSample __state)
    {
        __state = null;
        try
        {
            if (
                !me
                || __instance.Player != me
                || !me.IsYourPlayer
                || (!Plugin.hits.Value && !Feedback.Enabled)
            )
            {
                return;
            }
            long stamp = System.Diagnostics.Stopwatch.GetTimestamp();
            var stats = me.Profile.EftStats;
            __state = new KillSample { stamp = stamp, victims = stats.Victims.Count };
            __state.weapon = DisplayName(__0?.Weapon, "");
            __state.points = KillPoints(me);
            __state.total = stats.SessionCounters.Get(PredefinedCounters.ExpKill);
        }
        catch (Exception e)
        {
            ReportKillFeedbackError(e);
        }
    }

    // Use the recorded victim, including AI PMCs. Never infer a faction from a nickname.
    static string RecordedFaction(VictimStats victim)
    {
        bool isPmc = victim.Side is EPlayerSide.Bear or EPlayerSide.Usec;
        try
        {
            string key = isPmc
                ? EFT.UI.SessionEnd.KillListVictim.PMC
                : WildSpawnTypeExtension.GetScavRoleKey(victim.Role);
            string label = string.IsNullOrWhiteSpace(key) ? null : key.Localized();
            return HudRules.FactionLabel(isPmc, key, label);
        }
        catch (Exception error)
        {
            // A missing localization must not cancel the kill sound or XP feedback.
            Plugin.Warn(error);
            return isPmc ? "PMC" : "Scav";
        }
    }

    static void AfterKill(BaseStatisticsManager __instance, KillSample __state)
    {
        if (__state == null)
        {
            return;
        }
        try
        {
            if (!me || __instance.Player != me)
            {
                return;
            }
            var stats = me.Profile.EftStats;
            if (stats.Victims.Count != __state.victims + 1)
            {
                return;
            }
            var victim = stats.Victims[__state.victims];
            if (victim == null)
            {
                return;
            }
            var fatal = __state.part;
            bool matched =
                !string.IsNullOrEmpty(__state.profile)
                && syncedDeath.profile == __state.profile
                && Time.unscaledTime - syncedDeath.time is >= 0 and < 1f;
            if (matched)
            {
                if (syncedDeath.part != EBodyPart.Common)
                    fatal = syncedDeath.part;
                syncedDeath = default;
            }
            if (fatal == EBodyPart.Common)
                fatal = victim.BodyPart;
            killHead = fatal == EBodyPart.Head;
            if (killPartLogs++ < 8)
                Debug.Log(
                    $"[Resonance HUD] Kill part event={__state.part} stats={victim.BodyPart} synced={matched} final={fatal}"
                );
            killTitle = RecordedFaction(victim);
            victimDisplay = victim.Name?.Replace("<","").Replace(">","").Replace("\n"," ").Replace("\r"," ");
            string weapon = __state.weapon;
            if (
                string.IsNullOrWhiteSpace(weapon)
                && !string.IsNullOrWhiteSpace(victim.Weapon)
                && victim.Weapon.Length < 22
                && !victim.Weapon.Contains("_")
            )
            {
                weapon = victim.Weapon;
            }
            killDetail =
                (string.IsNullOrWhiteSpace(weapon) ? "" : weapon + "   /   ")
                + Mathf.RoundToInt(victim.Distance)
                + " m";
            float time = Time.unscaledTime;
            chain = HudRules.Chain(chain, time - killTime);
            killTime = time;
            activeBannerSeconds = Plugin.BannerSeconds;
            if (Plugin.hits.Value)
            {
                killTiming.Start(__state.stamp);
            }
            TriggerHitFeedback(killHead ? 7 : 6);
            double delta = stats.SessionCounters.Get(PredefinedCounters.ExpKill) - __state.total;
            if (!(delta > 0))
            {
                delta = KillPoints(me) - __state.points;
            }
            if (delta >= .5 && delta < int.MaxValue)
            {
                killDetail += "   /   +" + Math.Round(delta) + " XP";
            }
            if (chain > 1)
            {
                killDetail += "     × " + chain;
            }
        }
        catch (Exception e)
        {
            ReportKillFeedbackError(e);
        }
    }

    static Texture2D skull,
        killShade;
    static Font killFont;
    static GUIStyle caption;
    static int warmStep,
        warmFrame = -1;
    internal static bool WarmPending =>
        warmStep < 8 && Plugin.hits.Value && Time.unscaledTime >= 3f;

    internal static void WarmKillAssets()
    {
        int frame = Time.frameCount;
        if (frame == warmFrame)
        {
            return;
        }
        warmFrame = frame;
        try
        {
            int step = warmStep++;
            if (step < 3)
            {
                PrepareKill(step);
                return;
            }
            if (!killFont)
            {
                return;
            }
            const string letters =
                "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789.- ";
            const string detail =
                "0123456789 m/XP+×.- ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
            int size = step switch
            {
                3 => 21,
                4 => 22,
                5 => 15,
                6 => 14,
                _ => 13,
            };
            killFont.RequestCharactersInTexture(
                step == 3 ? "KILLHEADSHOT确认击杀爆头ХЕДШОТУБИЙСТВО"
                    : step == 5 || step == 7 ? detail
                    : letters,
                size,
                FontStyle.Bold
            );
        }
        catch (Exception e)
        {
            warmStep = 8;
            ReportKillFeedbackError(e);
        }
    }

    static void PrepareKill(int stage = -1)
    {
        if (!skull)
        {
            const int n = 128;
            var pixels = new Color[n * n];
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    pixels[j * n + i] = new Color(
                        1,
                        1,
                        1,
                        HudRules.Skull((i + .5f) / 4 - 16, 16 - (j + .5f) / 4) ? 1 : 0
                    );
                }
            }
            skull = new Texture2D(n, n, TextureFormat.RGBA32, true)
            {
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            skull.SetPixels(pixels);
            skull.filterMode = FilterMode.Trilinear;
            skull.Apply(true, true);
        }
        if (stage == 0)
        {
            return;
        }
        if (!killShade)
        {
            var ramp = new Color[128];
            for (int i = 0; i < 128; i++)
            {
                ramp[i] = new Color(
                    .024f,
                    .063f,
                    .102f,
                    .392f * Mathf.Clamp01(Math.Min(i, 127 - i) / 40.64f)
                );
            }
            killShade = new Texture2D(128, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            killShade.SetPixels(ramp);
            killShade.Apply(false, true);
        }
        if (stage == 1)
        {
            return;
        }
        if (caption == null)
        {
            caption = new GUIStyle(BattleUI.Template)
            {
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0),
            };
            caption.normal.textColor = Color.white;
            try
            {
                killFont = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 22);
                if (killFont)
                {
                    killFont.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                    caption.font = killFont;
                }
            }
            catch (Exception e)
            {
                ReportKillFeedbackError(e);
            }
        }
    }

    // IMGUI applies BattleUI.matrix after adding the modal window's clip origin.
    // Conjugate the local transform so scaling and rotation stay relative to the preview.
    static Vector3 WindowOrigin(Matrix4x4 saved)
    {
        try
        {
            BattleUI.matrix = Matrix4x4.identity;
            return GUIUtility.GUIToScreenPoint(Vector2.zero);
        }
        finally
        {
            BattleUI.matrix = saved;
        }
    }

    static void DrawKill(
        float cx,
        float cy,
        float age,
        bool killHead,
        string killTitle,
        string killDetail,
        float sizeFactor,
        bool preview = false
    )
    {
        float lifetime = preview ? Plugin.BannerSeconds : activeBannerSeconds;
        if (age < 0 || age >= lifetime)
        {
            return;
        }
        int badge=Kit(3), feed=Kit(4);
        if(badge==3 && feed==3)return;
        if(Kit(7)==0){
            int xp=killDetail.IndexOf("   /   +", StringComparison.Ordinal);
            if(xp>=0){
                int end=killDetail.IndexOf(" XP",xp,StringComparison.Ordinal);
                if(end>=0) killDetail=killDetail.Remove(xp,end+3-xp);
            }
        }
        PrepareKill();
        float Open(float t) => HudRules.Open(t);
        var (x, y, alpha) = HudRules.BannerFrame(age, lifetime);
        int tint = Tint(killHead ? Shade.HeadKill : Shade.Banner, killHead ? 0xffcb72 : 0xecfaff);
        var matrix = BattleUI.matrix;
        var color = BattleUI.color;
        try
        {
            // The original confirmation canvas was 1920 x 1080, HUD units are 1440 x 810.
            // ModalWindow clips negative local coordinates before the GUI matrix is applied.
            // Keep all geometry in a positive canvas, then translate the pivot back.
            const float ox = 192,
                oy = 64;
            var origin = preview ? WindowOrigin(matrix) : Vector3.zero;
            BattleUI.matrix =
                matrix
                * Matrix4x4.TRS(
                    origin + new Vector3(cx, cy, 0),
                    Quaternion.identity,
                    new Vector3(.75f * sizeFactor, .75f * sizeFactor, 1)
                )
                * Matrix4x4.Translate(-origin - new Vector3(ox, oy, 0));
            BattleUI.color = new Color(1, 1, 1, alpha);
            if (feed!=3 && x * y > 0)
            {
                BattleUI.DrawTexture(
                    new Rect(ox - 183 * x, oy - 38 * y, 366 * x, 76 * y),
                    killShade
                );
            }
            if(feed==0) for (int dx = -1; dx <= 1; dx += 2)
            {
                for (int dy = -1; dy <= 1; dy += 2)
                {
                    float px = ox + dx * (18 + 145 * x),
                        py = oy + dy * (3 + 29 * y);
                    DrawRectangle(
                        px - (dx > 0 ? 19 : 1),
                        py - (dy < 0 ? 1.6f : 0),
                        20,
                        1.6f,
                        tint,
                        alpha
                    );
                    if (y > 0)
                    {
                        DrawRectangle(
                            px - (dx < 0 ? 1.6f : 0),
                            py - (dy > 0 ? 8 * y : 0),
                            1.6f,
                            8 * y,
                            tint,
                            alpha
                        );
                    }
                }
            }
            float size =
                32
                * (
                    .86f
                    + .14f * Open(age / .085f)
                    + .26f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / .225f))
                )
                * (.6f + .4f * y);
            var ink = killHead
                ? new Color(1, .796f, .447f, alpha)
                : new Color(.925f, .98f, 1, alpha);
            if(badge==0){
            BattleUI.color = new Color(0, 0, 0, .8f * alpha);
            BattleUI.DrawTexture(
                new Rect(ox - size / 2 - 1, oy - 31 * y - size / 2, size + 2, size + 2),
                skull
            );
            ink = Ink(killHead ? Shade.HeadKill : Shade.Banner, ink);
            BattleUI.color = ink;
            BattleUI.DrawTexture(
                new Rect(ox - size / 2, oy - 31 * y - size / 2, size, size),
                skull
            );
            } else if(badge!=3){
                BattleUI.color=Color.white;
                float mid=oy-31*y;
                for(int j=-12;j<=12;j++){
                    if(badge==1){
                        float z=Mathf.Sqrt(144-j*j);
                        DrawRectangle(ox+j,mid-z,1.3f,2,tint,alpha);
                        DrawRectangle(ox+j,mid+z,1.3f,2,tint,alpha);
                    }else{
                        float z=Mathf.Abs(j)*.65f;
                        DrawRectangle(ox+j,mid-10+z,1.2f,4,tint,alpha);
                        DrawRectangle(ox+j,mid+z,1.2f,4,tint,alpha);
                    }
                }
                if(badge==1)for(int j=-1;j<=1;j+=2){
                    DrawRectangle(ox+10*j-6,mid-1,12,2,tint,alpha);
                    DrawRectangle(ox-1,mid+10*j-6,2,12,tint,alpha);
                }
            }
            if (feed==3 || y <= 0 || x <= 0)
            {
                return;
            }
            BattleUI.BeginGroup(new Rect(ox - 145 * x, oy - 17 * y, 290 * x, 49 * y));
            try
            {
                void Text(
                    string value,
                    float left,
                    float top,
                    float width,
                    int font,
                    TextAnchor align,
                    Color fg
                )
                {
                    var selectedFace = Typeface(11) ? Typeface(11) : killFont;
                    caption.fontStyle = Plugin.FaceStyle(11, true);
                    if (caption.font != selectedFace)
                    {
                        caption.font = selectedFace;
                    }
                    caption.alignment = align;
                    caption.fontSize = font;
                    var r = new Rect(145 * x + left, 17 * y + top, width, font + 4);
                    BattleUI.color = new Color(.027f, .063f, .098f, .83f * alpha * y);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        BattleUI.Label(new Rect(r.x + i, r.y, r.width, r.height), value, caption);
                        BattleUI.Label(new Rect(r.x, r.y + i, r.width, r.height), value, caption);
                    }
                    fg.a = alpha * y;
                    BattleUI.color = fg;
                    BattleUI.Label(r, value, caption);
                }
                if(feed==1 || feed==2){
                    string who=preview || killTitle!=Hud.killTitle?"Operator":victimDisplay;
                    string title=feed==1 ? (string.IsNullOrWhiteSpace(who)?killTitle:who+" #"+killTitle)
                        : Plugin.Localize("ELIMINATED","已淘汰","УСТРАНЁН")+"  "+killTitle;
                    if(title.Length>26) title=title.Substring(0,25)+"…";
                    DrawRectangle(145*x-126*x,17*y+9,252*x,2,feed==2?0xff5649:tint,alpha);
                    Text(title,-145,-17,290,title.Length>19?15:19,TextAnchor.MiddleCenter,feed==2?new Color(1,.42f,.33f):ink);
                } else {
                float gap = 12 + 36 * (1 - x);
                Text(
                    preview
                            ? Plugin.Localize(
                                killHead ? "HEADSHOT" : "KILL",
                                killHead ? "爆头击杀" : "确认击杀",
                                killHead ? "ХЕДШОТ" : "УБИЙСТВО"
                            )
                        : killFont && Plugin.language.Value == 1
                            ? (killHead ? "爆头击杀" : "确认击杀")
                        : (killHead ? "HEADSHOT" : "KILL"),
                    -130 - gap,
                    -15,
                    130,
                    21,
                    TextAnchor.MiddleRight,
                    ink
                );
                Text(
                    killTitle,
                    gap,
                    -15,
                    132,
                    killTitle.Length > 10 ? 14 : 22,
                    TextAnchor.MiddleLeft,
                    Color.white
                );
                DrawRectangle(145 * x - 1, 17 * y - 10, 2, 17, 0xffffff, .63f * alpha * y);
                }
                Text(
                    killDetail,
                    -145,
                    13,
                    290,
                    killDetail.Length > 34 ? 13 : 15,
                    TextAnchor.MiddleCenter,
                    Color.white
                );
            }
            finally
            {
                BattleUI.EndGroup();
            }
        }
        finally
        {
            BattleUI.matrix = matrix;
            BattleUI.color = color;
        }
    }
}
