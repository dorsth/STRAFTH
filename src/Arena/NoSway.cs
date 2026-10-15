// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using HarmonyLib;
using UnityEngine;

namespace Strafth
{
    // No viewmodel sway anywhere in STRAFTH (the aim trainer, every multiplayer mode and the box): your gun doesn't
    // swing when you turn, jump or land. That's the game's arms turning with the mouse (up to maxRotationAmount) and
    // dipping on jumps and landings (jumpOffset, fallOffset): all set to nothing while you're in STRAFTH, and back to
    // what they were when you leave. The walking bob stays.
    internal static class NoSway
    {
        private static readonly AccessTools.FieldRef<FPArms, Vector3> Jump = AccessTools.FieldRefAccess<FPArms, Vector3>("jumpOffset");
        private static readonly AccessTools.FieldRef<FPArms, Vector3> Fall = AccessTools.FieldRefAccess<FPArms, Vector3>("fallOffset");

        private static FirstPersonController player;
        private static FPArms arms, zeroed;
        private static float rotation;
        private static Vector3 jump, fall;

        // every frame on a map
        public static void Tick(bool inStrafth)
        {
            FPArms now = inStrafth ? LocalArms() : null;
            if (zeroed != null && zeroed != now) Restore();
            if (now == null) return;
            if (zeroed == null)
            {
                zeroed = now;
                rotation = now.maxRotationAmount;
                jump = Jump(now);
                fall = Fall(now);
            }
            // set every frame: another mod (a viewmodel mod) may set them again
            now.maxRotationAmount = 0f;
            Jump(now) = Vector3.zero;
            Fall(now) = Vector3.zero;
        }

        private static void Restore()
        {
            if (zeroed != null)
            {
                zeroed.maxRotationAmount = rotation;
                Jump(zeroed) = jump;
                Fall(zeroed) = fall;
            }
            zeroed = null;
        }

        private static FPArms LocalArms()
        {
            var p = Game.LocalPlayer;
            if (p == null) return null;
            if (p != player || arms == null)
            {
                player = p;
                arms = p.GetComponentInChildren<FPArms>(true);
            }
            return arms;
        }
    }
}
