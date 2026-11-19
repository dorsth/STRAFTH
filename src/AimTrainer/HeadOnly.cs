using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Strafth.AimTrainer
{
    // yangtse float track: only the player's head is drawn and can be hit, a little bigger than a player's. Every body
    // part but the head is hidden, the head bone scaled up (its hitbox with it), and every other hitbox off. Such a
    // body is never kept for reuse.
    internal sealed partial class Trainer
    {
        public const float HeadScale = 1.35f;
        private static readonly List<Collider> headCols = new List<Collider>(32);
        private static readonly List<SkinnedMeshRenderer> headSkins = new List<SkinnedMeshRenderer>(16);

        private static void HeadOnly(Bot b)
        {
            if (b == null || b.Go == null) return;
            b.HeadOnly = true;
            try
            {
                // the head's hitbox, and the bone it hangs off (the first of its parents a mesh is skinned to)
                Collider headCol = null;
                b.Go.GetComponentsInChildren(true, headCols);
                foreach (var c in headCols) if (c != null && c.gameObject.name == "Head_Col") { headCol = c; break; }
                if (headCol == null) { headCols.Clear(); Plugin.Log.LogWarning("Head only: no head hitbox"); return; }
                Transform hat = b.Setup != null ? b.Setup.hatToWearPosition : null;
                b.Go.GetComponentsInChildren(true, headSkins);
                Transform headBone = null;
                foreach (var smr in headSkins)
                {
                    if (smr == null || smr.bones == null) continue;
                    var set = new HashSet<Transform>(smr.bones);
                    for (var p = headCol.transform; p != null && p != b.T; p = p.parent)
                        if (set.Contains(p)) { headBone = p; break; }
                    if (headBone != null) break;
                }
                // the body is made of parts, the head one of them (aboubi's head, SM_Aboubi_Head00, with its outline):
                // that one stays, every other part is hidden
                bool shown = false;
                Material look = null;
                var names = new List<string>();
                foreach (var smr in headSkins)
                {
                    if (smr == null || (hat != null && smr.transform.IsChildOf(hat))) continue;
                    string n = smr.gameObject.name;
                    names.Add(n);
                    if (look == null) look = smr.sharedMaterial;
                    if (n.IndexOf("head", StringComparison.OrdinalIgnoreCase) >= 0) shown = true;
                    else { smr.enabled = false; b.HiddenParts.Add(smr); }
                }
                headSkins.Clear();
                if (!seenParts) { seenParts = true; Plugin.Log.LogInfo("Head only: body parts " + string.Join(", ", names)); }
                // no head part: a ball the size of the head's hitbox in its place, in the outfit's colour
                if (!shown)
                {
                    Plugin.Log.LogWarning("Head only: no head part, a ball instead");
                    var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(ball.GetComponent<Collider>());
                    ball.name = "AT_Head";
                    ball.transform.SetParent(headCol.transform, false);
                    var bounds = headCol.bounds;
                    float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                    Vector3 ls = headCol.transform.lossyScale;
                    float k = Mathf.Max(0.0001f, Mathf.Max(ls.x, ls.y, ls.z));
                    ball.transform.localScale = Vector3.one * (size / k);
                    ball.transform.position = bounds.center;
                    if (look != null) ball.GetComponent<Renderer>().sharedMaterial = look;
                }
                // the way the head looks, against its bone, taken now while the body still stands in its first pose facing
                // you: from then on it's turned to look straight at you every frame (AimHeads)
                if (headBone != null)
                {
                    var inv = Quaternion.Inverse(headBone.rotation);
                    b.HeadBone = headBone;
                    b.HeadFix = Quaternion.Inverse(Quaternion.LookRotation(inv * b.T.forward, inv * Vector3.up));
                }
                // bigger: the head bone (the head, its hat and its hitbox with it), or the hitbox alone if it isn't under it
                if (headBone != null) headBone.localScale *= HeadScale;
                if (headBone == null || !headCol.transform.IsChildOf(headBone)) headCol.transform.localScale *= HeadScale;
                // only the head can be hit: the body's hitboxes off (the character controller stays, it moves the bot)
                foreach (var c in headCols)
                    if (c != null && c != headCol && c.gameObject.layer == 11 && !(c is CharacterController)) c.enabled = false;
                headCols.Clear();
            }
            catch (Exception e) { Plugin.Log.LogWarning("Head only failed: " + e.Message); headCols.Clear(); headSkins.Clear(); }
        }

        private static bool seenParts;

        // after the animation each frame: every head-only player's head looks straight at you, level, whatever its
        // body's animation does (a floating player's sprint pose had it looking down)
        private void AimHeads()
        {
            // no bots (every frame outside the aim trainer): no player or camera looked up for nothing
            if (bots.Count == 0) return;
            var p = Game.LocalPlayer;
            if (p == null) return;
            Vector3 eye = p.playerCamera != null ? p.playerCamera.transform.position : p.transform.position + Vector3.up * 1.6f;
            foreach (var b in bots)
            {
                if (b == null || !b.HeadOnly || b.Dead) continue;
                // the game's own setup of a new body turns its parts back on a frame after it spawns: kept off
                foreach (var r in b.HiddenParts) if (r != null && r.enabled) r.enabled = false;
                if (b.HeadBone == null) continue;
                Vector3 to = eye - b.HeadBone.position;
                if (to.sqrMagnitude < 0.01f) continue;
                b.HeadBone.rotation = Quaternion.LookRotation(to, Vector3.up) * b.HeadFix;
            }
        }
    }
}
