using System.Collections.Generic;
using UnityEngine;

namespace Strafth.AimTrainer
{
    // A real player in a match is seen through the netcode, which smooths their movement a little: their sharp turns
    // and stops come out slightly rounded. The trainer's players move on the spot, so they looked a touch robotic.
    // Their body (and the hitboxes on it, they move together) now trails where they really are by a few hundredths of
    // a second, eased; a jump to a new spot (a respawn, a quick run) isn't eased.
    internal sealed partial class Trainer
    {
        private const float SmoothTime = 0.035f;
        private static bool smoothChecked, smoothOk;

        private void SmoothBodies()
        {
            // no bots (every frame outside the aim trainer): nothing to ease, and nothing asked of the engine
            if (bots.Count == 0) return;
            float dt = Time.deltaTime;
            float k = 1f - Mathf.Exp(-dt / SmoothTime);
            foreach (var b in bots)
            {
                if (b == null || b.Dead || b.Health == null || b.Health.graphics == null) continue;
                var g = b.Health.graphics.transform;
                if (b.GraphicsHome == null)
                {
                    // only when the hitboxes are on the body that's eased, so what you see is what you hit
                    if (!smoothChecked)
                    {
                        smoothChecked = true;
                        var head = FindHead(b.Go);
                        smoothOk = head != null && head.IsChildOf(g);
                        Plugin.Log.LogInfo("Bot smoothing " + (smoothOk ? "on" : "off (the hitboxes aren't on the body)"));
                    }
                    if (!smoothOk) continue;
                    b.GraphicsHome = g.localPosition;
                    b.SmoothPos = g.position;
                }
                Vector3 home = g.parent != null ? g.parent.TransformPoint(b.GraphicsHome.Value) : b.GraphicsHome.Value;
                if ((home - b.SmoothPos).sqrMagnitude > 9f || b.DashUntil > 0f) b.SmoothPos = home;
                else b.SmoothPos = Vector3.Lerp(b.SmoothPos, home, k);
                g.position = b.SmoothPos;
            }
        }

        // how a gun changes a player's movement (the game's own Weapon.movementFactor and jumpFactor, measured with
        // MoveRecorder): its running speed and its jump. Empty hands and guns not measured yet: 1 and 1
        public static void MoveOf(GunKind g, out float move, out float jump)
        {
            switch (g)
            {
                case GunKind.FG: move = 0.87f; jump = 1.15f; return; // 7.4 running, jumps 9.2 (1.4 m, 0.61 s)
                default: move = 1f; jump = 1f; return;
            }
        }

        // where its body is drawn (and hit): its root, plus how far the eased body trails it
        private static Vector3 Drawn(Bot b)
        {
            if (b.GraphicsHome == null || b.Health == null || b.Health.graphics == null) return b.T.position;
            var g = b.Health.graphics.transform;
            Vector3 home = g.parent != null ? g.parent.TransformPoint(b.GraphicsHome.Value) : b.GraphicsHome.Value;
            return b.T.position + (b.SmoothPos - home);
        }

        // the body back where it belongs (a body put aside for later)
        private static void Unsmooth(Bot b)
        {
            if (b == null || b.GraphicsHome == null || b.Health == null || b.Health.graphics == null) return;
            b.Health.graphics.transform.localPosition = b.GraphicsHome.Value;
            b.GraphicsHome = null;
        }

        private static readonly List<Collider> smoothCols = new List<Collider>(32);
        private static Transform FindHead(GameObject go)
        {
            go.GetComponentsInChildren(true, smoothCols);
            Transform t = null;
            foreach (var c in smoothCols) if (c != null && c.gameObject.name == "Head_Col") { t = c.transform; break; }
            smoothCols.Clear();
            return t;
        }
    }
}
