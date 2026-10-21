// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Strafth.AimTrainer
{
    // The full log of a trainer run, posted with the score so strafth.com can check it (nothing of it is shown on
    // the site). The server adds the score up again from it, so a typed-in score doesn't pass, and it keeps it to
    // look into anyone whose numbers look too good:
    //
    // - every shot (hit, head or miss, how long the crosshair had been on that player before it, how far off it was),
    //   every kill (and how long that player had been alive), every player appearing (in sight or not), and how long
    //   your crosshair took to first reach each player that appeared in sight (and how far it had to go)
    // - 50 times a second: how much your view turned from your mouse, and how much it turned from anything else
    //   (an aim bot turns the view without the mouse; recoil does too, but only while you shoot), whether you were
    //   shooting and whether the crosshair was on someone, and when in the frame the view turned without the mouse
    //   (FrameSpots)
    // - the clock: game time against real time (a sped up game), frame rate, the game's speed setting
    // - your look settings, field of view and every mod you have loaded
    // - which mods hook the game's aiming and shooting, and any code in the game that isn't the game's or a mod's
    //   own (see RunLogCode), and for every shot how far it went from where you were looking
    internal static class RunLog
    {
        public static bool On { get; private set; }
        // the ticket strafth.com gave this run when it started, null without one
        public static string Ticket;

        private static StringBuilder ev,fr;
        private static float mouseYaw,mousePitch,lastYaw,lastPitch;
        private static bool haveLast;
        private static float bucketEnd;
        private static float bMouseYaw,bMousePitch,bOtherYaw,bOtherPitch;
        private static bool bFired,bOnTarget;
        private static float onTargetSince = -1f,lastShot = -10f;
        private static double realSum,gameSum;
        private static int frames;
        private static float worstFrame;
        private static float minScale = 1f,maxScale = 1f;
        // the lowest field of view setting (not the zoom while aiming) during the run
        public static float MinFov { get; private set; }
        private static int shots;

        private const float Bucket = 0.02f;
        // degrees turned without the mouse while not firing, by when in the frame (FrameSpots)
        private static readonly double[] when = new double[4];

        public static void Begin()
        {
            On = true;
            ev = new StringBuilder(4096);
            fr = new StringBuilder(32768);
            mouseYaw = mousePitch = 0f;
            haveLast = false;
            bucketEnd = Bucket;
            bMouseYaw = bMousePitch = bOtherYaw = bOtherPitch = 0f;
            bFired = bOnTarget = false;
            for (int i = 0; i < when.Length; i++) when[i] = 0;
            FrameSpots.Clear();
            onTargetSince = -1f;
            lastShot = -10f;
            realSum = gameSum = 0;
            frames = 0;
            worstFrame = 0f;
            minScale = maxScale = Time.timeScale;
            MinFov = 999f;
            shots = 0;
        }

        public static void Stop() { On = false; }

        // From the game's own mouse look: how far it turned the view this frame.
        public static void MouseLook(float yaw, float pitch)
        {
            if (!On) return;
            mouseYaw += yaw;
            mousePitch += pitch;
        }

        // Which part of the frame most of this sample's turning without the mouse happened in: 0 none (under half a
        // degree), else 1 to 4 (FrameSpots' parts 0 to 3).
        private static int When()
        {
            float[] b = FrameSpots.Bucket;
            int best = 0;
            for (int i = 1; i < b.Length; i++) if (b[i] > b[best]) best = i;
            return b[best] >= 0.5f ? best + 1 : 0;
        }

        // Once a frame while the run is going (t is seconds into the run).
        public static void Frame(FirstPersonController p, float t, bool onTarget)
        {
            if (!On || p == null) return;
            if (p.defaultFOV < MinFov) MinFov = p.defaultFOV;
            float yaw = p.transform.eulerAngles.y, pitch = p.rotationX;
            if (haveLast)
            {
                float dy = Mathf.DeltaAngle(lastYaw, yaw), dp = pitch - lastPitch;
                bMouseYaw += mouseYaw;
                bMousePitch += mousePitch;
                bOtherYaw += dy - mouseYaw;
                bOtherPitch += dp - mousePitch;
            }
            haveLast = true;
            lastYaw = yaw;
            lastPitch = pitch;
            mouseYaw = mousePitch = 0f;
            if (onTarget) { if (onTargetSince < 0f) onTargetSince = t; }
            else onTargetSince = -1f;
            bOnTarget |= onTarget;
            realSum += Time.unscaledDeltaTime;
            gameSum += Time.deltaTime;
            frames++;
            worstFrame = Mathf.Max(worstFrame, Time.unscaledDeltaTime);
            minScale = Mathf.Min(minScale, Time.timeScale);
            maxScale = Mathf.Max(maxScale, Time.timeScale);
            if (t >= bucketEnd)
            {
                fr.Append(Ms(t)).Append(',').Append(C(bMouseYaw)).Append(',').Append(C(bMousePitch)).Append(',')
                  .Append(C(bOtherYaw)).Append(',').Append(C(bOtherPitch)).Append(',').Append(bFired ? 1 : 0).Append(bOnTarget ? 1 : 0).Append(',').Append(When()).Append(';');
                if (!bFired) for (int i = 0; i < when.Length; i++) when[i] += FrameSpots.Bucket[i];
                for (int i = 0; i < FrameSpots.Bucket.Length; i++) FrameSpots.Bucket[i] = 0f;
                bMouseYaw = bMousePitch = bOtherYaw = bOtherPitch = 0f;
                bFired = bOnTarget = false;
                bucketEnd = t + Bucket;
            }
        }

        // result: 0 missed, 1 body, 2 head. counts: it's the shot that scored (one per shotgun blast).
        // err: degrees from the crosshair to the nearest player's chest.
        // view: degrees between where the shot went and where you were looking (the gun's spread; a shot steered
        // somewhere else than the view, "silent aim", shows up as much more). -1 when there was no camera.
        public static void Shot(float t, int result, bool counts, float err, float view)
        {
            if (!On) return;
            shots++;
            bFired = true;
            int onFor = onTargetSince >= 0f ? Ms(t - onTargetSince) : -1;
            // the first shot after a pause: a click, or the start of a spray
            int fresh = t - lastShot > 0.25f ? 1 : 0;
            lastShot = t;
            ev.Append("s,").Append(Ms(t)).Append(',').Append(result).Append(',').Append(counts ? 1 : 0).Append(',')
              .Append(onFor).Append(',').Append(Mathf.RoundToInt(err * 10f)).Append(',').Append(fresh).Append(',')
              .Append(view < 0f ? -1 : Mathf.RoundToInt(view * 10f)).Append(';');
        }

        public static void Kill(float t, bool head, float alive)
        {
            if (On) ev.Append("k,").Append(Ms(t)).Append(',').Append(head ? 1 : 0).Append(',').Append(Ms(alive)).Append(';');
        }

        // Your crosshair reached a player for the first time, `took` seconds after it came into sight `angle` degrees
        // from where you were looking: a reaction time (a person takes a fifth of a second or more).
        public static void Acquire(float t, float took, float angle)
        {
            if (On) ev.Append("a,").Append(Ms(t)).Append(',').Append(Ms(took)).Append(',').Append(Mathf.RoundToInt(angle * 10f)).Append(';');
        }

        // The run was paused (the pause menu or STRAFTH's menu) at `t` seconds in, for `seconds` of real time.
        public static void Pause(float t, float seconds)
        {
            if (!On) return;
            ev.Append("p,").Append(Ms(t)).Append(',').Append(Ms(seconds)).Append(';');
        }

        public static void Spawn(float t, bool inSight)
        {
            if (On) ev.Append("b,").Append(Ms(t)).Append(',').Append(inSight ? 1 : 0).Append(';');
        }

        // The whole log as JSON, then nothing more is written to it.
        public static string Finish(FirstPersonController p, float duration, float recordBefore)
        {
            On = false;
            CultureInfo ic = CultureInfo.InvariantCulture;
            var sb = new StringBuilder(ev.Length + fr.Length + 1024);
            sb.Append("{\"v\":1");
            sb.Append(",\"dur\":").Append(duration.ToString("0.###", ic));
            sb.Append(",\"real\":").Append(realSum.ToString("0.###", ic));
            sb.Append(",\"game\":").Append(gameSum.ToString("0.###", ic));
            sb.Append(",\"frames\":").Append(frames);
            sb.Append(",\"worst\":").Append(worstFrame.ToString("0.####", ic));
            sb.Append(",\"scale\":[").Append(minScale.ToString("0.###", ic)).Append(',').Append(maxScale.ToString("0.###", ic)).Append(']');
            sb.Append(",\"shots\":").Append(shots);
            sb.Append(",\"before\":").Append(recordBefore.ToString("0.##", ic));
            if (p != null)
            {
                sb.Append(",\"look\":[").Append(p.lookSpeedX.ToString("0.####", ic)).Append(',').Append(p.lookSpeedY.ToString("0.####", ic)).Append(',')
                  .Append(p.lookSpeedAim.ToString("0.####", ic)).Append(',').Append(p.lookSpeedAimNoScope.ToString("0.####", ic)).Append(']');
                float fov = p.playerCamera != null ? p.playerCamera.fieldOfView : 0f;
                sb.Append(",\"fov\":").Append(fov.ToString("0.##", ic));
                sb.Append(",\"bfov\":").Append(Mathf.Min(MinFov, p.defaultFOV).ToString("0.##", ic));
            }
            sb.Append(",\"mods\":[");
            bool first = true;
            try
            {
                foreach (var kv in BepInEx.Bootstrap.Chainloader.PluginInfos)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    Str(sb, kv.Key + "@" + (kv.Value != null && kv.Value.Metadata != null ? kv.Value.Metadata.Version.ToString() : "?"));
                }
            }
            catch { }
            sb.Append(']');
            RunLogCode.AppendHooks(sb, Str);
            RunLogCode.AppendCode(sb, Str);
            // degrees turned without the mouse, not firing: before Update, in Update before the mouse look, after
            // it, after LateUpdate (just before the frame is drawn)
            sb.Append(",\"when\":[");
            for (int i = 0; i < when.Length; i++) sb.Append(i > 0 ? "," : "").Append(when[i].ToString("0.#", ic));
            sb.Append(']');
            RunLogCode.AppendOutside(sb, Str);
            sb.Append(",\"ev\":");
            Str(sb, ev.ToString());
            sb.Append(",\"fr\":");
            Str(sb, fr.ToString());
            sb.Append('}');
            return sb.ToString();
        }

        // ---------------------------------------------------------- signing

        // Signs what a run claims (and its log) with this install's id, so the server can tell the post came from
        // STRAFTH as it is. Not unbreakable (the key is in the dll), but nothing typed into a request passes.
        public static string Sign(string token, string what)
        {
            using (var h = new HMACSHA256(Encoding.UTF8.GetBytes(Key() + token)))
                return Hex(h.ComputeHash(Encoding.UTF8.GetBytes(what)));
        }

        public static string Sha(string s)
        {
            using (var h = SHA256.Create()) return Hex(h.ComputeHash(Encoding.UTF8.GetBytes(s)));
        }

        private static string Key()
        {
            // put together at run time rather than one plain string in the dll
            var parts = new[] { "c7f2", "STRAFTH", "9e41", "dorsth", "b03a", "runlog", "5d8e" };
            var sb = new StringBuilder();
            for (int i = parts.Length - 1; i >= 0; i--) sb.Append(parts[i]).Append(i * 7 % 5);
            return sb.ToString();
        }

        private static string Hex(byte[] b)
        {
            var sb = new StringBuilder(b.Length * 2);
            foreach (var x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }

        private static int Ms(float s) { return Mathf.RoundToInt(s * 1000f); }

        // angles in hundredths of a degree
        private static int C(float deg) { return Mathf.RoundToInt(deg * 100f); }

        private static void Str(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s ?? "")
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            sb.Append('"');
        }
    }
}
