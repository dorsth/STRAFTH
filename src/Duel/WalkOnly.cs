// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using FishNet.Component.Animating;
using HarmonyLib;
using UnityEngine;

namespace Strafth.Duels
{
    // Vamp lg 1v1 only: everyone's player model is always in the walking animation, whatever they're doing (running,
    // sliding, crouching, jumping, in the air). Only the animation: they still move at their running speed, and the
    // walk plays faster to keep up with it (at the speed they're actually going, compared to a walk).
    // Each player sets their own model's animation and the game sends it to the others, so it's set on your own player,
    // every frame right after the game sets it, and the jump animation isn't started. How fast the walk plays is set by
    // each player for the models they see, from how fast those move.
    internal static class WalkOnly
    {
        private static readonly AccessTools.FieldRef<FirstPersonController, Animator> Anim =
            AccessTools.FieldRefAccess<FirstPersonController, Animator>("animator");

        public static void Apply()
        {
            Patcher.Post(typeof(FirstPersonController), "HandleAnimation", typeof(WalkOnly), nameof(AnimationPostfix));
            var trigger = AccessTools.Method(typeof(NetworkAnimator), "SetTrigger", new[] { typeof(string) });
            if (trigger != null) Patcher.Patch(trigger, typeof(WalkOnly), nameof(TriggerPrefix), null);
        }

        private static bool On { get { return DuelSession.Active && DuelSession.I != null && DuelSession.I.Mode.Id == DuelMode.VampLg1v1; } }

        // the game's walking speed: the walk animation is made for this
        private const float WalkSpeed = 7f;

        private sealed class Pace { public Vector3 Last; public float Speed; }
        private static readonly Dictionary<Animator, Pace> paced = new Dictionary<Animator, Pace>();

        private static void AnimationPostfix(FirstPersonController __instance)
        {
            if (__instance == null) return;
            Animator a = Anim(__instance);
            if (a == null) return;
            if (!On)
            {
                if (paced.Count > 0) Restore();
                return;
            }
            if (!__instance.IsOwner) return;
            a.SetBool("Crouch", false);
            a.SetBool("Grounded", true);
            a.SetBool("Slide", false);
            a.SetFloat("crouchMove", 0f);
            a.SetFloat("MovementSpeed", 0.5f);
            a.SetFloat("Vertical", -__instance.rotationX / 90f);
            a.SetBool("LeanRight", false);
            a.SetBool("LeanLeft", false);
        }

        // every frame in a vamp lg 1v1 match, for everyone in it
        public static void Tick(List<ulong> players)
        {
            foreach (ulong id in players)
            {
                FirstPersonController p = Game.PlayerOf(id);
                Animator a = p != null ? Anim(p) : null;
                if (a != null) PlayWalkAtTheirSpeed(p, a);
            }
        }

        private static void PlayWalkAtTheirSpeed(FirstPersonController p, Animator a)
        {
            Pace pace;
            Vector3 at = p.transform.position;
            if (!paced.TryGetValue(a, out pace))
            {
                pace = new Pace { Last = at };
                paced[a] = pace;
            }
            Vector3 moved = at - pace.Last;
            pace.Last = at;
            moved.y = 0f;
            float now = Time.deltaTime > 0.0001f ? moved.magnitude / Time.deltaTime : pace.Speed;
            if (now > 40f) now = pace.Speed; // a respawn or a teleport, not running
            pace.Speed = Mathf.Lerp(pace.Speed, now, 1f - Mathf.Exp(-Time.deltaTime * 10f));
            a.speed = Mathf.Clamp(pace.Speed / WalkSpeed, 1f, 2.2f);
        }

        // out of vamp lg: every model's animation back to its normal pace
        public static void Restore()
        {
            foreach (var a in paced.Keys) if (a != null) a.speed = 1f;
            paced.Clear();
        }

        private static bool TriggerPrefix(string __0) { return !(__0 == "Jump" && On); }
    }
}
