using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Strafth.AimTrainer
{
    // yangtse float track: only the player's head is drawn and can be hit, a little bigger than a player's. The body's
    // meshes are swapped for copies with only the head's triangles (the parts skinned to the head bone and below it),
    // the head bone scaled up (its hitbox with it), and every other hitbox off. Such a body is never kept for reuse.
    internal sealed partial class Trainer
    {
        public const float HeadScale = 1.35f;
        private static readonly Dictionary<Mesh, Mesh> headMeshes = new Dictionary<Mesh, Mesh>();
        private static readonly List<int> headTris = new List<int>(4096);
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
                bool shown = false;
                Material look = null;
                foreach (var smr in headSkins)
                {
                    if (smr == null || (hat != null && smr.transform.IsChildOf(hat))) continue;
                    if (look == null) look = smr.sharedMaterial;
                    var cut = headBone != null ? HeadMesh(smr, headBone) : null;
                    if (cut != null) { smr.sharedMesh = cut; shown = true; }
                    else smr.enabled = false;
                }
                headSkins.Clear();
                // the meshes couldn't be cut: a ball the size of the head's hitbox in its place, in the outfit's colour
                if (!shown)
                {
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
                // bigger: the head bone (the hat and the head's hitbox with it), or the hitbox alone if it isn't under it
                if (headBone != null) headBone.localScale *= HeadScale;
                if (headBone == null || !headCol.transform.IsChildOf(headBone)) headCol.transform.localScale *= HeadScale;
                // only the head can be hit: the body's hitboxes off (the character controller stays, it moves the bot)
                foreach (var c in headCols)
                    if (c != null && c != headCol && c.gameObject.layer == 11 && !(c is CharacterController)) c.enabled = false;
                headCols.Clear();
            }
            catch (Exception e) { Plugin.Log.LogWarning("Head only failed: " + e.Message); headCols.Clear(); headSkins.Clear(); }
        }

        // a copy of a body mesh with only the triangles skinned to the head (its bone and the ones under it); null when
        // the mesh can't be read or has no head in it
        private static Mesh HeadMesh(SkinnedMeshRenderer smr, Transform headBone)
        {
            var src = smr.sharedMesh;
            if (src == null) return null;
            if (headMeshes.TryGetValue(src, out var done)) return done;
            Mesh cut = null;
            try
            {
                if (!src.isReadable) { Plugin.Log.LogWarning("Head only: mesh " + src.name + " can't be read"); }
                else
                {
                    var bones = smr.bones;
                    var inHead = new bool[bones.Length];
                    for (int i = 0; i < bones.Length; i++) inHead[i] = bones[i] != null && bones[i].IsChildOf(headBone);
                    var w = src.boneWeights;
                    var keep = new bool[w.Length];
                    int kept = 0;
                    for (int v = 0; v < w.Length; v++)
                    {
                        var bw = w[v];
                        float head = 0f;
                        if (bw.boneIndex0 < inHead.Length && inHead[bw.boneIndex0]) head += bw.weight0;
                        if (bw.boneIndex1 < inHead.Length && inHead[bw.boneIndex1]) head += bw.weight1;
                        if (bw.boneIndex2 < inHead.Length && inHead[bw.boneIndex2]) head += bw.weight2;
                        if (bw.boneIndex3 < inHead.Length && inHead[bw.boneIndex3]) head += bw.weight3;
                        keep[v] = head >= 0.5f;
                        if (keep[v]) kept++;
                    }
                    if (kept > 0)
                    {
                        cut = Object.Instantiate(src);
                        cut.name = src.name + " (head)";
                        for (int sub = 0; sub < src.subMeshCount; sub++)
                        {
                            var tris = src.GetTriangles(sub);
                            headTris.Clear();
                            for (int i = 0; i + 2 < tris.Length; i += 3)
                                if (keep[tris[i]] && keep[tris[i + 1]] && keep[tris[i + 2]])
                                { headTris.Add(tris[i]); headTris.Add(tris[i + 1]); headTris.Add(tris[i + 2]); }
                            cut.SetTriangles(headTris, sub, false);
                        }
                        headTris.Clear();
                    }
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Head only: " + e.Message); cut = null; }
            headMeshes[src] = cut;
            return cut;
        }
    }
}
