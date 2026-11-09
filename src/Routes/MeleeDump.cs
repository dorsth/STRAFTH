// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
// For finding why a melee the map loaded with acts differently from one made later: everything about each melee on
// the map written to the log (its objects, layers, colliders, rigidbodies and the game's own fields), to compare.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace Strafth.Routes
{
    internal static class MeleeDump
    {
        // each melee once while someone holds it, half a second after it was picked up
        private static readonly HashSet<int> heldDone = new HashSet<int>();
        private static readonly Dictionary<int, float> heldSince = new Dictionary<int, float>();
        private static float nextScan;
        public static void Tick()
        {
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 0.25f;
            try
            {
                foreach (var ib in UnityEngine.Object.FindObjectsOfType<ItemBehaviour>())
                {
                    if (ib == null || ib.rootObject == null || ib.GetComponentInChildren<MeleeWeapon>(true) == null) continue;
                    int id = ib.GetInstanceID();
                    if (heldDone.Contains(id)) continue;
                    if (!heldSince.TryGetValue(id, out var since)) { heldSince[id] = Time.unscaledTime; continue; }
                    if (Time.unscaledTime - since < 0.5f) continue;
                    heldDone.Add(id);
                    One(ib, "held");
                }
            }
            catch { }
        }

        public static void All(string why)
        {
            Plugin.Log.LogInfo("MeleeDump: all, " + why);
            try
            {
                foreach (var ib in UnityEngine.Object.FindObjectsOfType<ItemBehaviour>())
                {
                    if (ib == null || ib.GetComponentInChildren<MeleeWeapon>(true) == null) continue;
                    One(ib, why);
                }
            }
            catch (Exception ex) { Plugin.Log.LogInfo("MeleeDump: " + ex); }
        }

        private static void One(ItemBehaviour ib, string why)
        {
            var sb = new StringBuilder();
            sb.Append("MeleeDump (" + why + ") " + ib.name + " #" + ib.GetInstanceID() + " frame " + Time.frameCount + "\n");
            var go = ib.gameObject;
            sb.Append(" scene " + go.scene.name + " (handle " + go.scene.handle + ", loaded " + go.scene.isLoaded + ") physics scene " + go.scene.GetPhysicsScene().GetHashCode() + ", active scene " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + "\n");
            // up the parents: what it hangs from, and any rigidbody or character controller above it
            for (var up = ib.transform.parent; up != null; up = up.parent)
            {
                sb.Append(" parent " + up.name + " layer " + up.gameObject.layer + " scene " + up.gameObject.scene.name);
                var rb = up.GetComponent<Rigidbody>(); if (rb != null) sb.Append(" rigidbody kinematic " + rb.isKinematic + " detect " + rb.detectCollisions);
                var cc = up.GetComponent<CharacterController>(); if (cc != null) sb.Append(" charactercontroller");
                sb.Append("\n");
            }
            // what each collider of it ignores or hits, by layer (the physics settings for its layers)
            foreach (var col in ib.GetComponentsInChildren<Collider>(true))
            {
                sb.Append(" collider " + col.name + " layer " + col.gameObject.layer + " attached rigidbody " + (col.attachedRigidbody != null ? col.attachedRigidbody.name + "#" + col.attachedRigidbody.GetInstanceID() : "-") + " hits layers:");
                for (int l = 0; l < 32; l++) if (!Physics.GetIgnoreLayerCollision(col.gameObject.layer, l)) sb.Append(" " + l);
                sb.Append("\n");
            }
            // held: from the hand's root, so the player's side shows too (only the weapon's own objects are walked)
            Walk(ib.transform, "", sb);
            // its own file next to the game's log (BepInEx/strafth-melee-dump.txt): too long for the log
            try { System.IO.File.AppendAllText(System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath, "strafth-melee-dump.txt"), sb.ToString() + "\n"); }
            catch (Exception e) { Plugin.Log.LogInfo("MeleeDump: couldn't write (" + e.Message + ")"); }
            Plugin.Log.LogInfo("MeleeDump: " + why + " " + ib.name + " #" + ib.GetInstanceID() + " (" + sb.Length + " chars)");
        }

        private static void Walk(Transform t, string path, StringBuilder sb)
        {
            path = path + "/" + t.name;
            sb.Append(" " + path + " active " + t.gameObject.activeSelf + "/" + t.gameObject.activeInHierarchy + " layer " + t.gameObject.layer + " tag " + t.tag + "\n");
            foreach (var c in t.GetComponents<Component>())
            {
                if (c == null) { sb.Append("   (missing component)\n"); continue; }
                var type = c.GetType();
                sb.Append("   " + type.Name);
                if (c is Behaviour b) sb.Append(" enabled " + b.enabled);
                if (c is Collider col) sb.Append(" enabled " + col.enabled + " trigger " + col.isTrigger + " bounds " + col.bounds.size.ToString("F2"));
                if (c is Rigidbody rb) sb.Append(" kinematic " + rb.isKinematic + " detect " + rb.detectCollisions + " gravity " + rb.useGravity + " mode " + rb.collisionDetectionMode);
                if (c is Animator an) sb.Append(" controller " + (an.runtimeAnimatorController != null ? an.runtimeAnimatorController.name : "-") + " initialized " + an.isInitialized + " state " + (an.isInitialized && an.layerCount > 0 ? an.GetCurrentAnimatorStateInfo(0).fullPathHash.ToString() : "-"));
                sb.Append("\n");
                if (type.Assembly == typeof(ItemBehaviour).Assembly || type.Name.Contains("NetworkAnimator") || type.Name == "NetworkObject")
                    Fields(c, type, sb);
            }
            for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), path, sb);
        }

        private static void Fields(object o, Type type, StringBuilder sb)
        {
            for (var tt = type; tt != null && tt != typeof(MonoBehaviour) && tt != typeof(Behaviour) && tt != typeof(Component); tt = tt.BaseType)
                foreach (var f in tt.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (f.Name.StartsWith("<") && f.Name.Contains("k__")) { }
                    string v;
                    try { v = Show(f.GetValue(o)); } catch (Exception e) { v = "(" + e.GetType().Name + ")"; }
                    if (v == null) continue;
                    sb.Append("     " + tt.Name + "." + f.Name + " = " + v + "\n");
                }
        }

        private static string Show(object v)
        {
            if (v == null) return "null";
            if (v is UnityEngine.Object uo) return uo == null ? "null(destroyed)" : uo.name + "#" + uo.GetInstanceID();
            var t = v.GetType();
            if (t.IsPrimitive || t.IsEnum || v is string) return v.ToString();
            if (v is Vector3 v3) return v3.ToString("F3");
            if (v is Vector2 v2) return v2.ToString("F3");
            if (v is Quaternion q) return q.eulerAngles.ToString("F1");
            if (v is LayerMask lm) return lm.value.ToString();
            if (v is System.Collections.ICollection col) return t.Name + "[" + col.Count + "]";
            return null;
        }
    }
}
