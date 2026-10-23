// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Strafth.AimTrainer;
using UnityEngine;

namespace Strafth
{
    // Which kind of arena gun a weapon is, and the changes that kind gets. Every gun the trainer or a multiplayer
    // mode hands out is tagged here once, so the patches can tell a training shotgun or the smash rocket launcher
    // apart from a gun lying on the map.
    internal static class GunTags
    {
        private static readonly Dictionary<Weapon, GunKind> kinds = new Dictionary<Weapon, GunKind>();
        private static readonly HashSet<Weapon> setUp = new HashSet<Weapon>();

        private static readonly FieldInfo PunchField = AccessTools.Field(typeof(Weapon), "animationPunch");
        private static readonly FieldInfo ForeArmPunchField = AccessTools.Field(typeof(Weapon), "foreArmAnimationPunch");
        // read once per pellet: field refs, no reflection or boxing
        private static readonly AccessTools.FieldRef<Shotgun, int> Pellets = AccessTools.FieldRefAccess<Shotgun, int>("bulletAmount");
        private static readonly AccessTools.FieldRef<Shotgun, float> Spread = AccessTools.FieldRefAccess<Shotgun, float>("spread");

        public static void Tag(Weapon w, GunKind kind)
        {
            if (w == null) return;
            kinds[w] = kind;
            if (!setUp.Add(w)) return;
            SetUp(w, kind);
            if (kinds.Count > 64) Prune();
        }

        public static bool TryKind(Weapon w, out GunKind kind)
        {
            kind = GunKind.None;
            return w != null && kinds.TryGetValue(w, out kind);
        }

        public static GunKind KindOf(Weapon w)
        {
            GunKind k;
            return TryKind(w, out k) ? k : GunKind.None;
        }

        // Once per gun.
        // SMG and yangtse: the kick plays from the same spot every shot instead of piling up, the smg fires 10% slower
        // and does the same damage anywhere (no headshot multiplier).
        // Silenzzio: half the kick animation, it cocked back a lot.
        // Training shotguns (sawed off, havoc, the smash shotgun): no headshot multiplier, a steady pellet pattern.
        // Webley: headshots do double damage instead of four times.
        // Smash rocket launcher: 2.2 times as long between shots, no push back when you fire.
        private static void SetUp(Weapon w, GunKind kind)
        {
            switch (kind)
            {
            case GunKind.Yangtse:
                Game.SetField(w, "instantComebackOnFire", true);
                break;
            case GunKind.Track:
                Game.SetField(w, "instantComebackOnFire", true);
                w.timeBetweenFire /= 0.9f;
                w.headMultiplier = 1f;
                break;
            case GunKind.Click:
                if (PunchField != null)
                {
                    PunchField.SetValue(w, (Vector3)PunchField.GetValue(w) * 0.5f);
                }
                if (ForeArmPunchField != null)
                {
                    ForeArmPunchField.SetValue(w, (Vector3)ForeArmPunchField.GetValue(w) * 0.5f);
                }
                break;
            case GunKind.SawedOff:
            case GunKind.Havoc:
            case GunKind.Shotgun:
                w.headMultiplier = 1f;
                if (!(w is Shotgun))
                {
                    float scale = ((kind == GunKind.Shotgun) ? 0.55f : 0.75f);
                    w.minSpread *= scale;
                    w.maxSpread *= scale;
                }
                break;
            case GunKind.Webley:
                w.headMultiplier = 2f;
                break;
            case GunKind.AR:
                w.headMultiplier = 1f;
                break;
            case GunKind.Lightning:
                w.movementFactor = 1.375f;
                w.headMultiplier = 1f;
                break;
            case GunKind.Rocket:
                w.timeBetweenFire *= 2.2f;
                Game.SetField(w, "playerKnockback", 0f);
                break;
            case GunKind.Sniper:
            case GunKind.Smith:
            case GunKind.Revolver:
            case GunKind.FG:
            case GunKind.Kusma:
            case GunKind.Flamberge:
                break;
            }
        }

        // ---------------------------------------------------------- shotgun pattern

        // How tight the pattern is next to the gun's own spread: a little tighter on the training sawed off and
        // havoc, clearly tighter on the smash shotgun.
        public static bool Pattern(Weapon w, out float tight)
        {
            tight = 1f;
            switch (KindOf(w))
            {
                case GunKind.SawedOff: case GunKind.Havoc: tight = 0.75f; return true;
                case GunKind.Shotgun: tight = 0.55f; return true;
                default: return false;
            }
        }

        private static readonly Dictionary<Weapon, int> pelletFrame = new Dictionary<Weapon, int>();
        private static readonly Dictionary<Weapon, int> pelletIndex = new Dictionary<Weapon, int>();

        // The direction of the next pellet of this shot: one in the middle, a small inner ring and an outer ring,
        // the same every shot. The game rolls each pellet anywhere in a square instead.
        public static Vector3 PelletDirection(Shotgun gun, Vector3 fallback, float tight)
        {
            var cam = gun.cam;
            if (cam == null) return fallback;
            int frame = Time.frameCount, idx, last;
            if (!pelletFrame.TryGetValue(gun, out last) || last != frame) { pelletFrame[gun] = frame; idx = 0; }
            else pelletIndex.TryGetValue(gun, out idx);
            pelletIndex[gun] = idx + 1;

            int n = Pellets(gun);
            float spread = Spread(gun);
            Vector2 o = PatternPoint(idx, Mathf.Max(1, n)) * spread * tight;
            var t = cam.transform;
            return t.forward + t.right * o.x + t.up * o.y;
        }

        private static Vector2 PatternPoint(int i, int n)
        {
            if (i <= 0 || n <= 1) return Vector2.zero;
            int rest = n - 1;
            int inner = rest >= 6 ? rest / 3 : 0;
            int outer = rest - inner;
            int k = i - 1;
            if (k < inner)
            {
                float a = (k / (float)inner) * Mathf.PI * 2f + Mathf.PI * 0.5f;
                return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.45f;
            }
            k -= inner;
            float b = (k / (float)Mathf.Max(1, outer)) * Mathf.PI * 2f + Mathf.PI / Mathf.Max(1, outer);
            return new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * 0.95f;
        }

        // ---------------------------------------------------------- the rest

        // no camera kick when it fires (the smash rocket launcher, its screenshake is gone too)
        public static bool NoKick(Weapon w) { return KindOf(w) == GunKind.Rocket; }

        private static void Prune()
        {
            var gone = new List<Weapon>();
            foreach (var w in kinds.Keys) if (w == null) gone.Add(w);
            foreach (var w in gone) { kinds.Remove(w); setUp.Remove(w); pelletFrame.Remove(w); pelletIndex.Remove(w); }
        }


        public static void SlowerReload(Weapon w)
        {
            if (!(w == null) && !(w.GetComponent<SlowReload>() != null))
            {
                FieldInfo reloadField = AccessTools.Field(w.GetType(), "reloadTime");
                if (!(reloadField == null) && !(reloadField.FieldType != typeof(float)))
                {
                    reloadField.SetValue(w, (float)reloadField.GetValue(w) * SlowReload.Longer);
                    w.gameObject.AddComponent<SlowReload>().Gun = w;
                }
            }
        }
    }
}
