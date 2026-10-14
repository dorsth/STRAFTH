// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Strafth.AimTrainer
{
    // Small synthesized sounds made of struck wood and soft drums rather than arcade beeps. Five choices each.
    internal static class Sounds
    {
        public static readonly string[] HitNames = { "wood knock", "soft tap", "rim", "thud", "click" };
        public static readonly string[] HeadNames = { "hollow block", "bamboo", "tom", "rimshot", "low bell" };
        public static readonly string[] KillNames = { "soft tom", "deep kick", "double clack", "bass drop", "brush" };

        private static AudioSource src;
        private static AudioClip[] hits,heads,kills;
        private static AudioClip tick,go,winSyn,loseSyn;
        private static float lastBody;
        private const int Rate = 44100;

        // A struck bar: a few inharmonic partials that die away at different speeds, plus a short filtered click.
        private static float[] Wood(float f0, float[] ratios, float[] amps, float[] decays, float dur, float click, int seed)
        {
            int n = (int)(dur * Rate);
            var d = new float[n];
            var rng = new System.Random(seed);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float v = 0f;
                for (int k = 0; k < ratios.Length; k++) v += Mathf.Sin(2f * Mathf.PI * f0 * ratios[k] * t) * amps[k] * Mathf.Exp(-t * decays[k]);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.35f;
                v += lp * click * Mathf.Exp(-t * 400f);
                d[i] = v * Mathf.Clamp01(t / 0.0015f);
            }
            return d;
        }

        // A drum: a sine falling in pitch, plus some filtered noise.
        private static float[] Drum(float fStart, float fEnd, float sweep, float decay, float dur, float noise, float noiseDecay, float lpk, int seed)
        {
            int n = (int)(dur * Rate);
            var d = new float[n];
            var rng = new System.Random(seed);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float f = fEnd + (fStart - fEnd) * Mathf.Exp(-t * sweep);
                phase += 2f * Mathf.PI * f / Rate;
                float nz = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (nz - lp) * lpk;
                d[i] = (Mathf.Sin(phase) * Mathf.Exp(-t * decay) + lp * noise * Mathf.Exp(-t * noiseDecay)) * Mathf.Clamp01(t / 0.002f);
            }
            return d;
        }

        private static float[] Mix(float[] a, float ga, float[] b, float gb, int offset)
        {
            var d = new float[Math.Max(a.Length, b.Length + offset)];
            for (int i = 0; i < a.Length; i++) d[i] += a[i] * ga;
            for (int i = 0; i < b.Length; i++) d[i + offset] += b[i] * gb;
            return d;
        }

        private static AudioClip Clip(string name, float[] d)
        {
            float peak = 0.0001f;
            foreach (var x in d) peak = Mathf.Max(peak, Mathf.Abs(x));
            // a bit of soft saturation makes them sound louder at the same peak, they got lost under the guns
            const float Drive = 2.5f;
            float norm = 0.95f / (float)Math.Tanh(Drive);
            for (int i = 0; i < d.Length; i++) d[i] = (float)Math.Tanh(d[i] / peak * Drive) * norm;
            var c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        public static void Init(GameObject host)
        {
            src = host.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.bypassReverbZones = true;

            hits = new[]
            {
                Clip("AT_Hit0", Wood(360f, new[] { 1f, 2.57f, 4.2f }, new[] { 1f, 0.32f, 0.1f }, new[] { 32f, 50f, 80f }, 0.12f, 0.6f, 1)),
                Clip("AT_Hit1", Wood(260f, new[] { 1f, 2.3f }, new[] { 1f, 0.2f }, new[] { 45f, 70f }, 0.09f, 0.35f, 11)),
                Clip("AT_Hit2", Wood(620f, new[] { 1f, 2.76f }, new[] { 0.8f, 0.3f }, new[] { 55f, 80f }, 0.08f, 0.9f, 12)),
                Clip("AT_Hit3", Drum(160f, 90f, 30f, 30f, 0.12f, 0.3f, 80f, 0.2f, 13)),
                Clip("AT_Hit4", Wood(900f, new[] { 1f }, new[] { 0.4f }, new[] { 120f }, 0.05f, 1f, 14)),
            };
            var hollowHi = Wood(560f, new[] { 1f, 1.58f, 2.76f }, new[] { 1f, 0.35f, 0.1f }, new[] { 30f, 45f, 70f }, 0.16f, 0.7f, 2);
            var hollowLo = Wood(300f, new[] { 1f, 2.57f }, new[] { 1f, 0.25f }, new[] { 36f, 60f }, 0.16f, 0.4f, 5);
            heads = new[]
            {
                Clip("AT_Head0", Mix(hollowHi, 0.75f, hollowLo, 0.6f, 0)),
                Clip("AT_Head1", Wood(480f, new[] { 1f, 1.5f, 2.4f }, new[] { 1f, 0.5f, 0.2f }, new[] { 24f, 30f, 50f }, 0.18f, 0.5f, 21)),
                Clip("AT_Head2", Drum(220f, 150f, 15f, 14f, 0.25f, 0.2f, 40f, 0.15f, 22)),
                Clip("AT_Head3", Mix(Wood(400f, new[] { 1f, 2.6f }, new[] { 1f, 0.4f }, new[] { 30f, 60f }, 0.15f, 1.4f, 23), 1f, Drum(190f, 140f, 20f, 25f, 0.15f, 0.6f, 50f, 0.5f, 24), 0.5f, 0)),
                Clip("AT_Head4", Wood(392f, new[] { 1f, 2f, 3f }, new[] { 1f, 0.3f, 0.15f }, new[] { 9f, 14f, 20f }, 0.4f, 0.2f, 25)),
            };
            tick = Clip("AT_Tick", Mix(Wood(440f, new[] { 1f, 2.57f }, new[] { 1f, 0.25f }, new[] { 38f, 60f }, 0.12f, 0.5f, 41), 1f, Drum(170f, 110f, 25f, 30f, 0.12f, 0.2f, 60f, 0.2f, 42), 0.4f, 0));
            go = Clip("AT_Go", Mix(Wood(587f, new[] { 1f, 2.57f }, new[] { 1f, 0.25f }, new[] { 20f, 40f }, 0.3f, 0.5f, 43), 0.9f, Drum(150f, 80f, 15f, 12f, 0.3f, 0.3f, 40f, 0.15f, 44), 0.6f, 0));
            // the end of a match, when the game's own win and lose sounds can't be found: three notes up, two down
            var w1 = Wood(523f, new[] { 1f, 2.57f }, new[] { 1f, 0.25f }, new[] { 10f, 25f }, 0.5f, 0.4f, 51);
            var w2 = Wood(659f, new[] { 1f, 2.57f }, new[] { 1f, 0.25f }, new[] { 10f, 25f }, 0.5f, 0.4f, 52);
            var w3 = Wood(784f, new[] { 1f, 2f, 2.57f }, new[] { 1f, 0.3f, 0.2f }, new[] { 5f, 9f, 20f }, 0.9f, 0.4f, 53);
            winSyn = Clip("AT_Win", Mix(Mix(w1, 1f, w2, 1f, (int)(0.13f * Rate)), 1f, w3, 1.1f, (int)(0.26f * Rate)));
            var l1 = Wood(392f, new[] { 1f, 2.57f }, new[] { 1f, 0.25f }, new[] { 9f, 25f }, 0.5f, 0.3f, 54);
            var l2 = Wood(294f, new[] { 1f, 2.4f }, new[] { 1f, 0.2f }, new[] { 4f, 12f }, 0.9f, 0.3f, 55);
            loseSyn = Clip("AT_Lose", Mix(l1, 1f, l2, 1f, (int)(0.22f * Rate)));
            kills = new[]
            {
                Clip("AT_Kill0", Mix(Drum(150f, 75f, 18f, 8f, 0.45f, 0.9f, 22f, 0.08f, 4), 0.9f, Wood(520f, new[] { 1f, 2.57f }, new[] { 1f, 0.3f }, new[] { 26f, 45f }, 0.45f, 0.5f, 3), 0.35f, 0)),
                Clip("AT_Kill1", Drum(120f, 45f, 12f, 7f, 0.4f, 0.15f, 60f, 0.3f, 31)),
                Clip("AT_Kill2", Mix(Wood(420f, new[] { 1f, 2.57f }, new[] { 1f, 0.3f }, new[] { 30f, 50f }, 0.15f, 0.7f, 32), 1f, Wood(520f, new[] { 1f, 2.57f }, new[] { 1f, 0.3f }, new[] { 28f, 50f }, 0.2f, 0.7f, 33), 0.9f, (int)(0.07f * Rate))),
                Clip("AT_Kill3", Drum(90f, 40f, 4f, 4f, 0.6f, 0f, 1f, 0.1f, 34)),
                Clip("AT_Kill4", Mix(Drum(110f, 70f, 10f, 9f, 0.4f, 0f, 1f, 0.1f, 35), 0.6f, Drum(400f, 300f, 5f, 40f, 0.4f, 1.2f, 9f, 0.06f, 36), 0.7f, 0)),
            };
        }

        private static int Index(string[] names, string v)
        {
            int i = Array.IndexOf(names, v);
            return i < 0 ? 0 : i;
        }

        private static void Play(AudioClip c, float vol, bool vary = true)
        {
            if (src == null || c == null) return;
            src.pitch = vary ? Random.Range(0.96f, 1.04f) : 1f;
            // 100% on the slider plays them near full scale
            src.PlayOneShot(c, Mathf.Min(1f, vol * 1.6f) * Cfg.Volume.Value);
        }

        public static void Body()
        {
            if (hits == null || Time.unscaledTime - lastBody < 0.045f) return;
            lastBody = Time.unscaledTime;
            Play(hits[Index(HitNames, Cfg.HitSound.Value)], 0.55f);
        }

        public static void Preview(int kind)
        {
            if (hits == null) return;
            if (kind == 0) Play(hits[Index(HitNames, Cfg.HitSound.Value)], 0.55f, false);
            else if (kind == 1) Play(heads[Index(HeadNames, Cfg.HeadSound.Value)], 0.6f, false);
            else Play(kills[Index(KillNames, Cfg.KillSound.Value)], 0.8f, false);
        }

        // never twice in the same moment, whatever asks for it
        private static float lastTick = -1f;
        public static void Tick()
        {
            if (Time.unscaledTime - lastTick < 0.2f) return;
            lastTick = Time.unscaledTime;
            Play(tick, 0.45f, false);
        }

        private static readonly System.Reflection.FieldInfo RoundWin = HarmonyLib.AccessTools.Field(typeof(RoundManager), "winClip");
        private static readonly System.Reflection.FieldInfo RoundLose = HarmonyLib.AccessTools.Field(typeof(RoundManager), "loseClip");

        // A run beat your best score.
        public static void Highscore() { Play(winSyn, 0.7f, false); }

        // A match is over: the game's own round won or lost sound, ours if it can't be found.
        public static void MatchEnd(bool won)
        {
            AudioClip clip = null;
            try
            {
                var rm = RoundManager.Instance;
                if (rm == null)
                    foreach (var r in Resources.FindObjectsOfTypeAll<RoundManager>()) { rm = r; break; }
                var f = won ? RoundWin : RoundLose;
                if (rm != null && f != null) clip = f.GetValue(rm) as AudioClip;
            }
            catch { }
            if (clip != null && SoundManager.Instance != null) { SoundManager.Instance.PlaySound(clip); return; }
            Play(won ? winSyn : loseSyn, 0.7f, false);
        }
        public static void Go() { Play(go, 0.6f, false); }

        public static void Head() { if (heads != null) Play(heads[Index(HeadNames, Cfg.HeadSound.Value)], 0.6f); }
        public static void Kill() { if (kills != null) Play(kills[Index(KillNames, Cfg.KillSound.Value)], 0.8f); }
    }
}
