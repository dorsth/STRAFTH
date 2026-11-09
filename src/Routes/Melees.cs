// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
// A melee only acts right (no collision when it's dropped at your feet, the light/heavy cancel works) when it's the one
// the map came with; one made after that doesn't. So the route trainer never lets the map's own melees be replaced: the
// first time it sets a map up it notes where each melee is, and on every try after it puts that same melee back there,
// as it was, instead of making a new one.
using System;
using System.Collections.Generic;
using System.Reflection;
using DG.Tweening;
using HarmonyLib;
using UnityEngine;

namespace Strafth.Routes
{
    internal static class Melees
    {
        private sealed class Home
        {
            public ItemBehaviour Ib;
            public Transform Parent;
            public Vector3 Pos, Scale;
            public Quaternion Rot;
            public int Layer;
            public ItemSpawner Spawner;
            public Vector3 BobFrom;
            // every part of the weapon as it was (holding it tilts some, like the aim strafe pivot, and dropping it
            // leaves them tilted)
            public List<KeyValuePair<Transform, Pose>> Parts;
        }

        private static List<KeyValuePair<Transform, Pose>> PartsOf(Transform root)
        {
            var l = new List<KeyValuePair<Transform, Pose>>();
            foreach (var c in root.GetComponentsInChildren<Transform>(true))
                if (c != root) l.Add(new KeyValuePair<Transform, Pose>(c, new Pose(c.localPosition, c.localRotation)));
            return l;
        }

        private static readonly List<Home> homes = new List<Home>();
        private static int scene = int.MinValue;
        private static readonly FieldInfo TempRb = AccessTools.Field(typeof(ItemBehaviour), "tempRb");
        private static readonly FieldInfo GroundMov = AccessTools.Field(typeof(ItemBehaviour), "groundMov");
        private static readonly FieldInfo StartPos = AccessTools.Field(typeof(ItemBehaviour), "initialLocalPosition");
        private static readonly FieldInfo FireTimer = AccessTools.Field(typeof(MeleeWeapon), "fireTimer");

        // the first time on this map: every melee lying where the map put it
        public static void Note()
        {
            int h = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (h == scene) return;
            scene = h;
            homes.Clear();
            var spawners = UnityEngine.Object.FindObjectsOfType<ItemSpawner>();
            foreach (var ib in UnityEngine.Object.FindObjectsOfType<ItemBehaviour>())
            {
                if (ib == null || ib.GetComponentInChildren<MeleeWeapon>(true) == null || ib.rootObject != null) continue;
                var t = ib.transform;
                ItemSpawner near = null; float best = 4f;
                foreach (var s in spawners) { if (s == null) continue; float d = (s.transform.position - t.position).sqrMagnitude; if (d < best) { best = d; near = s; } }
                var bob = StartPos != null ? (Vector3)StartPos.GetValue(ib) : Vector3.zero;
                homes.Add(new Home { Ib = ib, Parent = t.parent, Pos = t.localPosition, Rot = t.localRotation, Scale = t.localScale, Layer = ib.gameObject.layer, Spawner = near, BobFrom = bob, Parts = PartsOf(t) });
            }
        }

        // the cup swaps this weapon for another (its spawner makes the other one instead)
        public static bool Swapped(ItemBehaviour ib)
        {
            try
            {
                var sm = SpawnerManager.Instance;
                if (ib == null || sm == null || sm.Swaps == null || !sm.sync___get_value_swapGuns()) return false;
                string n = ib.name.Replace("(Clone)", "").Trim();
                return sm.Swaps.ContainsKey(n);
            }
            catch { return false; }
        }

        // A melee a spawner made after the map loaded (one the cup swaps in, like a flamberge for a katana): from now on
        // it's that spawner's own, put back on every try like the map's own instead of made new each time.
        public static void Adopt(ItemBehaviour ib, ItemSpawner s)
        {
            if (ib == null || s == null || ib.rootObject != null) return;
            homes.RemoveAll(h => h.Spawner == s);
            var t = ib.transform;
            var bob = StartPos != null ? (Vector3)StartPos.GetValue(ib) : Vector3.zero;
            homes.Add(new Home { Ib = ib, Parent = t.parent, Pos = t.localPosition, Rot = t.localRotation, Scale = t.localScale, Layer = ib.gameObject.layer, Spawner = s, BobFrom = bob, Parts = PartsOf(t) });
        }

        // the map's own melee for a spawner, or null (none when the cup swaps it for another weapon)
        public static ItemBehaviour Of(ItemSpawner s)
        {
            foreach (var h in homes) if (h.Spawner == s && h.Ib != null && !Swapped(h.Ib)) return h.Ib;
            return null;
        }

        public static bool IsOwn(ItemBehaviour ib)
        {
            foreach (var h in homes) if (h.Ib == ib) return !Swapped(ib);
            return false;
        }

        // a spawner one of the map's own melees belongs to (while that melee is still around)
        public static bool Owns(ItemSpawner s)
        {
            foreach (var h in homes) if (h.Spawner == s && h.Ib != null && !Swapped(h.Ib)) return true;
            return false;
        }

        // every one of the map's own melees not in a hand: back where it was, as it was
        public static List<ItemBehaviour> Back(HashSet<GameObject> inHands)
        {
            var back = new List<ItemBehaviour>();
            foreach (var h in homes)
            {
                var ib = h.Ib;
                if (ib == null || inHands.Contains(ib.gameObject) || ib.rootObject != null || Swapped(ib)) continue;
                back.Add(ib);
                var t = ib.transform;
                // (still on its spawner, bobbing as it does: left completely alone)
                bool moved = t.parent != h.Parent || (t.localPosition - h.Pos).sqrMagnitude > 1.5f || ib.isTaken || (TempRb != null && TempRb.GetValue(ib) != null) || ib.GetComponent<Rigidbody>() != null;
                if (!moved) continue;
                try
                {
                    var rb = ib.GetComponent<Rigidbody>();
                    if (rb != null) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.isKinematic = true; UnityEngine.Object.Destroy(rb); }
                    TempRb?.SetValue(ib, null);
                    t.DOKill();
                    t.SetParent(h.Parent, false);
                    t.localPosition = h.Pos; t.localRotation = h.Rot; t.localScale = h.Scale;
                    ib.gameObject.layer = h.Layer;
                    if (h.Parts != null) foreach (var kv in h.Parts) if (kv.Key != null) { kv.Key.localPosition = kv.Value.position; kv.Key.localRotation = kv.Value.rotation; }
                    ib.isTaken = false;
                    ib.lastPlayerHolder = null;
                    ib.dispenserStart = false;
                    ib.enabled = true;
                    var w = ib.GetComponent<Weapon>();
                    // (a weapon that's been held and has no holder anymore despawns itself: "never held" again, as on its spawner)
                    if (w != null) { w.isClicked = false; w.heldOnce = false; w.inRightHand = false; w.inLeftHand = false; }
                    var mw = ib.GetComponent<MeleeWeapon>();
                    if (mw != null) FireTimer?.SetValue(mw, 0f);
                    foreach (var mc in ib.GetComponentsInChildren<MeleeChildCollision>(true)) { mc.canHit = false; mc.canHitEnvi = false; }
                    // the bob it had where it was
                    if (h.BobFrom != Vector3.zero && t.parent != null)
                    {
                        StartPos?.SetValue(ib, h.BobFrom);
                        t.localPosition = h.BobFrom;
                        GroundMov?.SetValue(ib, t.DOLocalMove(h.BobFrom + t.parent.up / 2f, 1.4f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo));
                    }
                }
                catch (Exception ex) { Plugin.Log.LogInfo("Melee: couldn't put " + ib.name + " back (" + ex.Message + ")"); }
            }
            return back;
        }
    }
}
