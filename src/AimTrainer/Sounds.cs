// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Strafth.AimTrainer
{
    // Small synthesized sounds made of struck wood and soft drums rather than arcade beeps. Nine choices each, after
    // "default": the game's own hit, headshot and kill sounds, which is what you get unless you pick another.
    internal static class Sounds
    {
        public const string Default = "default";
        public static readonly string[] HitNames = { Default, "wood knock", "soft tap", "rim", "thud", "click", "pop", "tink", "thock", "keycap" };
        public static readonly string[] HeadNames = { Default, "hollow block", "bamboo", "tom", "rimshot", "low bell", "ding", "chime", "crack", "marble" };
        public static readonly string[] KillNames = { Default, "soft tom", "deep kick", "double clack", "bass drop", "brush", "rise", "punch", "bell", "vice" };

        // The game's sound for a kind (0 body, 1 head, 2 kill) is kept: its guns play it themselves.
        public static bool GameSound(int kind)
        {
            string v = kind == 0 ? Cfg.HitSound.Value : kind == 1 ? Cfg.HeadSound.Value : Cfg.KillSound.Value;
            return v == Default || Array.IndexOf(kind == 0 ? HitNames : kind == 1 ? HeadNames : KillNames, v) < 0;
        }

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

        // A quick pitch drop with a tiny click on top: a round, bubbly pop.
        private static float[] Pop(float fStart, float fEnd, float sweep, float decay, float dur, int seed)
        {
            int n = (int)(dur * Rate);
            var d = new float[n];
            var rng = new System.Random(seed);
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float f = fEnd + (fStart - fEnd) * Mathf.Exp(-t * sweep);
                phase += 2f * Mathf.PI * f / Rate;
                float click = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 900f) * 0.35f;
                d[i] = (Mathf.Sin(phase) * Mathf.Exp(-t * decay) + click) * Mathf.Clamp01(t / 0.001f);
            }
            return d;
        }

        // A sharp snap: a burst of noise that's gone in a few milliseconds over a short high ping. The noise is
        // smoothed a little and dies fast, and the end fades out, so no hiss is left under the ping and it doesn't
        // pop when it stops.
        private static float[] Snap(float ping, float dur, int seed)
        {
            int n = (int)(dur * Rate);
            var d = new float[n];
            var rng = new System.Random(seed);
            int fade = (int)(0.02f * Rate);
            float prev = 0f, hp = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float nz = (float)(rng.NextDouble() * 2.0 - 1.0);
                hp = 0.85f * (hp + nz - prev);
                prev = nz;
                lp += (hp - lp) * 0.55f;
                float att = Mathf.Min(1f, t / 0.0008f);
                float s = lp * Mathf.Exp(-t * 420f) * 1.1f * att
                    + (Mathf.Sin(2f * Mathf.PI * ping * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * ping * 2.01f * t) * 0.12f) * Mathf.Exp(-t * 45f) * att;
                if (i > n - fade) s *= 0.5f - 0.5f * Mathf.Cos(Mathf.PI * (n - i) / fade);
                d[i] = s;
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

        // a bit of soft saturation makes them sound louder at the same peak, they got lost under the guns (less of
        // it on a sound made of noise, which it turns into static)
        private static AudioClip Clip(string name, float[] d, float drive = 2.5f)
        {
            float peak = 0.0001f;
            foreach (var x in d) peak = Mathf.Max(peak, Mathf.Abs(x));
            float norm = 0.95f / (float)Math.Tanh(drive);
            for (int i = 0; i < d.Length; i++) d[i] = (float)Math.Tanh(d[i] / peak * drive) * norm;
            // every sound fades to nothing over its last quarter, 150 ms at most: one that stops while it still rings
            // (the bass drop did, a fifth of full volume) ends in a click
            int fade = Mathf.Min(d.Length / 4, (int)(0.15f * Rate));
            for (int i = 1; i <= fade; i++) d[d.Length - i] *= 0.5f - 0.5f * Mathf.Cos(Mathf.PI * (i - 1) / fade);
            var c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        // A recorded sound: 16 bit samples, 44.1kHz mono, base64. Saturated the same way as the made ones, by
        // its own amount.
        private static AudioClip Recorded(string name, string base64, float drive)
        {
            var bytes = Convert.FromBase64String(base64);
            var d = new float[bytes.Length / 2];
            for (int i = 0; i < d.Length; i++) d[i] = (short)(bytes[2 * i] | (bytes[2 * i + 1] << 8)) / 32768f;
            return Clip(name, d, drive);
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
                // pop: round and bubbly, falls in pitch
                Clip("AT_Hit5", Pop(980f, 420f, 70f, 38f, 0.09f, 15)),
                // tink: a small bright metal ping
                Clip("AT_Hit6", Wood(1250f, new[] { 1f, 2.76f, 5.4f }, new[] { 1f, 0.35f, 0.12f }, new[] { 40f, 70f, 110f }, 0.11f, 0.5f, 16)),
                // thock: a padded mid knock with weight under it
                Clip("AT_Hit7", Mix(Drum(230f, 150f, 40f, 34f, 0.1f, 0.15f, 90f, 0.25f, 17), 0.9f, Wood(520f, new[] { 1f, 2.3f }, new[] { 1f, 0.2f }, new[] { 50f, 80f }, 0.08f, 0.6f, 18), 0.6f, 0)),
                // keycap: a short plastic clack, a mechanical keyboard key
                Clip("AT_Hit8", Mix(Drum(380f, 281.2f, 70f, 34f, 0.1f, 0.35f, 260f, 0.45f, 51), 1f, Wood(1900f, new[] { 1f, 2.4f }, new[] { 1f, 0.25f }, new[] { 150f, 230f }, 0.05f, 0.6f, 52), 0.28f, 0)),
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
                // ding: the clean bell everyone knows from hit sounds, rings a little
                Clip("AT_Head5", Wood(1046f, new[] { 1f, 2f, 3f, 4.2f }, new[] { 1f, 0.28f, 0.12f, 0.05f }, new[] { 9f, 13f, 20f, 30f }, 0.38f, 0.25f, 26)),
                // chime: two bright notes together, a fifth apart
                Clip("AT_Head6", Mix(Wood(1318f, new[] { 1f, 2f }, new[] { 1f, 0.2f }, new[] { 14f, 24f }, 0.3f, 0.3f, 27), 0.8f, Wood(1975f, new[] { 1f, 2f }, new[] { 1f, 0.15f }, new[] { 18f, 30f }, 0.26f, 0.2f, 28), 0.55f, (int)(0.012f * Rate))),
                // crack: a sharp snap with a high ping
                Clip("AT_Head7", Snap(2100f, 0.12f, 29), 1.4f),
                // marble: a glassy click with a short ring
                Clip("AT_Head8", Mix(Wood(2300f, new[] { 1f, 2.71f, 5.2f }, new[] { 1f, 0.35f, 0.12f }, new[] { 90f, 144f, 234f }, 0.14f, 0.25f, 53), 1f, Wood(2737f, new[] { 1f, 2.71f }, new[] { 1f, 0.3f }, new[] { 117f, 189f }, 0.1f, 0.2f, 54), 0.55f, 705)),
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
                // rise: three quick notes going up, a little reward
                Clip("AT_Kill5", Mix(Mix(Wood(659f, new[] { 1f, 2f }, new[] { 1f, 0.2f }, new[] { 22f, 40f }, 0.2f, 0.35f, 37), 1f, Wood(880f, new[] { 1f, 2f }, new[] { 1f, 0.2f }, new[] { 20f, 36f }, 0.2f, 0.35f, 38), 0.95f, (int)(0.055f * Rate)), 1f, Wood(1318f, new[] { 1f, 2f, 3f }, new[] { 1f, 0.25f, 0.1f }, new[] { 10f, 18f, 28f }, 0.4f, 0.3f, 39), 0.9f, (int)(0.11f * Rate))),
                // punch: a deep, tight kick with a hard front
                Clip("AT_Kill6", Mix(Drum(190f, 52f, 22f, 9f, 0.38f, 0.5f, 120f, 0.35f, 40), 1f, Snap(1500f, 0.04f, 41), 0.35f, 0)),
                // bell: a low and a high bell struck together, rings out
                Clip("AT_Kill7", Mix(Wood(523f, new[] { 1f, 2f, 3f }, new[] { 1f, 0.3f, 0.12f }, new[] { 5f, 9f, 15f }, 0.6f, 0.3f, 42), 0.9f, Wood(1046f, new[] { 1f, 2f }, new[] { 1f, 0.2f }, new[] { 8f, 14f }, 0.5f, 0.2f, 43), 0.5f, 0)),
                // vice: a recorded sound
                Recorded("AT_Kill8", SoundData.Vice, 4f),
            };
        }

        // the clip for a name (the names start with "default", the clips don't)
        private static AudioClip Pick(AudioClip[] clips, string[] names, string v)
        {
            int i = Array.IndexOf(names, v) - 1;
            return clips != null && i >= 0 && i < clips.Length ? clips[i] : null;
        }

        // The game's own clip, from any gun that has one: for the beam (no gun of the game's plays it) and the
        // preview in the menu.
        private static AudioClip gameBody,gameHead,gameKill;
        // looked for again at most once a second while one is missing, not on every hit
        private static float nextClipFind;
        private static AudioClip GameClip(int kind)
        {
            if ((gameBody == null || gameHead == null || gameKill == null) && Time.unscaledTime >= nextClipFind)
            {
                nextClipFind = Time.unscaledTime + 1f;
                try
                {
                    foreach (var w in Resources.FindObjectsOfTypeAll<Weapon>())
                    {
                        if (w == null) continue;
                        if (gameBody == null) gameBody = w.bodyHitClip;
                        if (gameHead == null) gameHead = w.headHitClip;
                        if (gameKill == null) gameKill = w.deathClip;
                        if (gameBody != null && gameHead != null && gameKill != null) break;
                    }
                }
                catch (System.Exception fail) { Plugin.WarnOnce("Sounds.GameClip", fail); }
            }
            return kind == 0 ? gameBody : kind == 1 ? gameHead : gameKill;
        }

        private static void Play(AudioClip c, float vol, bool vary = true)
        {
            if (src == null || c == null) return;
            src.pitch = vary ? Random.Range(0.96f, 1.04f) : 1f;
            // 100% on the slider plays them near full scale
            src.PlayOneShot(c, Mathf.Min(1f, vol * 1.6f) * Cfg.Volume.Value);
        }

        // A hit that counted. On "default" the gun already played the game's own sound, unless asked to play it
        // here (the lightning beam has no gun of the game's behind it).
        public static void Body(bool gameToo = false)
        {
            if (hits == null || Time.unscaledTime - lastBody < 0.045f) return;
            lastBody = Time.unscaledTime;
            if (GameSound(0)) { if (gameToo) PlayGame(0); return; }
            Play(Pick(hits, HitNames, Cfg.HitSound.Value), 0.55f);
        }

        // "default": your CombatSounds sound if you use that mod and picked one, otherwise the game's own
        private static void PlayGame(int kind)
        {
            if (!PlayCombatSounds(kind)) PlayGameClip(GameClip(kind));
        }

        // a game clip at the game's effects volume
        public static void PlayGameClip(AudioClip c)
        {
            if (src == null || c == null) return;
            var sm = SoundManager.Instance;
            src.pitch = 1f;
            src.PlayOneShot(c, sm != null && sm._effectsSource != null ? sm._effectsSource.volume : 1f);
        }

        public const string CombatSoundsId = "dorsth.straftat.combatsounds";

        // A type from another mod, looked up in that mod's own file. Looking it up by name alone goes through every
        // type in every loaded file, which with a few mods takes long enough to drop frames (it was the hitch on
        // the first hit in the trainer).
        public static Type ModType(string guid, string typeName)
        {
            try
            {
                BepInEx.PluginInfo info;
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(guid, out info) || info == null || info.Instance == null) return null;
                return info.Instance.GetType().Assembly.GetType(typeName, false);
            }
            catch { return null; }
        }

        // Found once the game has started (Trainer.Start), not on the first hit
        public static void LookUpCombatSounds() { CombatSlot(0); }

        // CombatSounds' slot for a kind (hit, head hit, kill), found by name so neither mod needs the other
        private static bool csLooked;
        private static FieldInfo[] csSlots;
        private static PropertyInfo csReplaces;
        private static MethodInfo csPlay;
        private static object CombatSlot(int kind)
        {
            if (!csLooked)
            {
                csLooked = true;
                var plugin = ModType(CombatSoundsId, "CombatSounds.CombatSoundsPlugin");
                var slot = ModType(CombatSoundsId, "CombatSounds.SoundSlot");
                if (plugin != null && slot != null)
                {
                    csSlots = new[] { AccessTools.Field(plugin, "Hit"), AccessTools.Field(plugin, "HeadHit"), AccessTools.Field(plugin, "Kill") };
                    csReplaces = AccessTools.Property(slot, "ReplacesGameSound");
                    csPlay = AccessTools.Method(slot, "Play");
                }
            }
            if (csSlots == null || kind < 0 || kind > 2 || csSlots[kind] == null) return null;
            try { return csSlots[kind].GetValue(null); }
            catch { return null; }
        }

        // CombatSounds plays its own sound for this kind instead of the game's
        public static bool CombatSoundsReplaces(int kind)
        {
            var s = CombatSlot(kind);
            try { return s != null && csReplaces != null && (bool)csReplaces.GetValue(s, null); }
            catch { return false; }
        }

        private static bool PlayCombatSounds(int kind)
        {
            if (!CombatSoundsReplaces(kind)) return false;
            try { if (csPlay != null) csPlay.Invoke(CombatSlot(kind), null); }
            catch (System.Exception fail) { Plugin.WarnOnce("Sounds.PlayCombatSounds", fail); }
            return true;
        }

        public static void Preview(int kind)
        {
            if (hits == null) return;
            if (GameSound(kind)) { PlayGame(kind); return; }
            if (kind == 0) Play(Pick(hits, HitNames, Cfg.HitSound.Value), 0.55f, false);
            else if (kind == 1) Play(Pick(heads, HeadNames, Cfg.HeadSound.Value), 0.6f, false);
            else Play(Pick(kills, KillNames, Cfg.KillSound.Value), 0.8f, false);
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
            catch (System.Exception fail) { Plugin.WarnOnce("Sounds.MatchEnd", fail); }
            if (clip != null && SoundManager.Instance != null) { SoundManager.Instance.PlaySound(clip); return; }
            Play(won ? winSyn : loseSyn, 0.7f, false);
        }
        public static void Go() { Play(go, 0.6f, false); }

        public static void Head() { if (heads != null && !GameSound(1)) Play(Pick(heads, HeadNames, Cfg.HeadSound.Value), 0.6f); }
        public static void Kill() { if (kills != null && !GameSound(2)) Play(Pick(kills, KillNames, Cfg.KillSound.Value), 0.8f); }
        // a kill the game never sees (fg random flicks: the player jumps away instead of dying), so the game plays no
        // kill sound of its own: the picked one, or with the game's own picked, the first of ours
        public static void KillUnseen()
        {
            if (kills == null || kills.Length == 0) return;
            if (!GameSound(2)) Kill(); else Play(kills[0], 0.8f);
        }
    }
}
