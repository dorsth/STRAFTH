// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
// A melee only acts right (no shove when it's dropped at your feet, the light/heavy cancel works) when it's the one its
// spawner made when the map loaded; every one after that doesn't. So the route trainer never makes a melee again: it
// keeps each spawner's first one and puts that same weapon back on its spawner, as it was, for every try.
using System;
using System.Collections.Generic;
using System.Reflection;
using DG.Tweening;
using HarmonyLib;
using UnityEngine;

namespace Strafth.Routes
{
    internal static class FirstMelee
    {
        private static readonly Dictionary<ItemSpawner, ItemBehaviour> first = new Dictionary<ItemSpawner, ItemBehaviour>();
        private static readonly FieldInfo SpawnerItem = AccessTools.Field(typeof(Spawner), "ItemBehaviour");
        private static readonly FieldInfo TempRb = AccessTools.Field(typeof(ItemBehaviour), "tempRb");
        private static readonly FieldInfo GroundMov = AccessTools.Field(typeof(ItemBehaviour), "groundMov");
        private static readonly FieldInfo StartPos = AccessTools.Field(typeof(ItemBehaviour), "initialLocalPosition");
        private static readonly FieldInfo FireTimer = AccessTools.Field(typeof(MeleeWeapon), "fireTimer");
        private static readonly FieldInfo Hits = AccessTools.Field(typeof(MeleeChildCollision), "hitsCounter");

        public static void Apply() { Patcher.Post(typeof(ItemSpawner), "Spawn", typeof(FirstMelee), nameof(Spawned)); }

        // the first weapon each spawner makes on this map (spawners are new on every map load, so this starts over)
        private static void Spawned(ItemSpawner __instance)
        {
            try
            {
                var gone = new List<ItemSpawner>();
                foreach (var k in first.Keys) if (k == null) gone.Add(k);
                foreach (var k in gone) first.Remove(k);
                if (first.ContainsKey(__instance)) return;
                var ib = SpawnerItem.GetValue(__instance) as ItemBehaviour;
                if (ib != null && ib.GetComponent<MeleeWeapon>() != null) first[__instance] = ib;
            }
            catch { }
        }

        public static bool IsFirst(ItemBehaviour ib) => ib != null && first.ContainsValue(ib);

        // The spawner's first melee back on it, as it came out of the spawner. False when there's none to put back (the
        // spawner makes guns, or its first melee is gone or still in a hand).
        public static bool PutBack(ItemSpawner s)
        {
            if (!first.TryGetValue(s, out var ib) || ib == null) return false;
            if (ib.rootObject != null) return false;
            try
            {
                var t = ib.transform;
                t.DOKill();
                var rb = ib.GetComponent<Rigidbody>();
                if (rb != null) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.isKinematic = true; UnityEngine.Object.Destroy(rb); }
                TempRb?.SetValue(ib, null);
                t.SetParent(s.transform, true);
                t.position = s.transform.position + Vector3.up * 0.5f;
                t.rotation = Quaternion.LookRotation(s.transform.right);
                t.localScale = new Vector3(2f, 2f, 2f);
                ib.gameObject.layer = 7;
                ib.isTaken = false;
                ib.lastPlayerHolder = null;
                ib.dispenserStart = false;
                ib.enabled = true;
                var w = ib.GetComponent<Weapon>();
                if (w != null) { w.heldOnce = false; w.inRightHand = false; w.inLeftHand = false; w.isClicked = false; }
                var mw = ib.GetComponent<MeleeWeapon>();
                if (mw != null) FireTimer?.SetValue(mw, 0f);
                foreach (var mc in ib.GetComponentsInChildren<MeleeChildCollision>(true)) { mc.canHit = false; mc.canHitEnvi = false; Hits?.SetValue(mc, 0); }
                // the bob up and down it had on the spawner, from the start
                StartPos?.SetValue(ib, t.localPosition);
                GroundMov?.SetValue(ib, t.DOLocalMove(t.localPosition + t.parent.up / 2f, 1.4f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo));
                SpawnerItem.SetValue(s, ib);
                return true;
            }
            catch (Exception ex) { Plugin.Log.LogInfo("Routes: couldn't put the first melee back (" + ex.Message + ")"); return false; }
        }
    }
}
