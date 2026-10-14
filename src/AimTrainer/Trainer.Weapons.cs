// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FishNet;
using FishNet.Object;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Strafth.AimTrainer
{
    // The scenario's gun in your hand. Gear does the handing over and the upkeep, this picks the gun.
    internal sealed partial class Trainer
    {
        private readonly Gear gear = new Gear();
        private GunKind gearKind;
        private bool gearDual,granting;
        private int grantFailures;
        private float nextWeaponCheck;

        public bool IsTrainerWeapon(Weapon w) { return arena != null && gear.Holds(w); }

        public void ApplyViewmodelSetting(FirstPersonController p) { if (cur != null) gear.ApplyViewmodel(p); }

        public void RetuneWeapons() { gear.Retune(); }

        private void EnsureWeapons(ScenarioDef def)
        {
            grantFailures = 0;
            kickLeft = Vector2.zero;
            if (!gear.Has || gearKind != def.Gun || gearDual != def.Dual) { if (!granting) StartCoroutine(Grant(def.Gun, def.Dual)); }
        }

        private void RemoveWeapons()
        {
            if (gear.Has) StartCoroutine(gear.Remove());
        }

        // Checked twice a second: if the gun went missing (or the scenario wants another one), hand it out again.
        private void MaintainWeapons(FirstPersonController p)
        {
            gear.Maintain(p);
            HeadRule();
            TickKick(p);
            if (Time.time < nextWeaponCheck || granting || grantFailures >= 3 || cur == null) return;
            nextWeaponCheck = Time.time + 0.5f;
            var pickup = p.GetComponent<PlayerPickup>();
            if (pickup == null) return;
            bool holding = gear.Right != null && pickup.sync___get_value_objInHand() == gear.Right;
            if (cur.Dual && (gear.Left == null || pickup.sync___get_value_objInLeftHand() != gear.Left)) holding = false;
            if (!cur.Dual && gear.Left != null) holding = false;
            if (!holding || gearKind != cur.Gun || gearDual != cur.Dual) StartCoroutine(Grant(cur.Gun, cur.Dual));
        }

        private IEnumerator Grant(GunKind kind, bool dual)
        {
            granting = true;
            if (gear.Has) yield return gear.Remove();

            var p = Game.LocalPlayer;
            if (p == null || arena == null) { granting = false; yield break; }
            var pickup = p.GetComponent<PlayerPickup>();
            if (pickup == null) { granting = false; yield break; }
            Gear.DropHeld(p);
            yield return null;

            string wanted = Scenarios.WeaponName(kind);
            var prefab = Game.FindWeapon(wanted);
            if (prefab == null || prefab.GetComponent<Weapon>() == null || prefab.GetComponent<ItemBehaviour>() == null)
            {
                Game.Notify("could not find the " + wanted.ToLowerInvariant());
                grantFailures = 99;
                granting = false;
                yield break;
            }

            gearKind = kind;
            gearDual = dual;
            gear.Tuned = !Scenarios.Vanilla(kind);
            gear.ShowAlways = Scenarios.AlwaysVisible(kind);
            bool ok = true;
            for (int hand = 0; hand < (dual ? 2 : 1); hand++)
            {
                bool right = hand == 0;
                var ib = prefab.GetComponent<ItemBehaviour>();
                var anchor = Gear.Anchor(pickup, prefab.GetComponent<Weapon>().requireBothHands, right, right ? ib.camChildIndex : ib.camChildIndexLeftHand);
                GameObject go = null;
                try
                {
                    // spawned under a parent, the gun's own Start needs one
                    go = Object.Instantiate(prefab, anchor.position, anchor.rotation, arena.Root.transform);
                    gear.HideNew(go);
                    InstanceFinder.ServerManager.Spawn(go);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError("Weapon spawn failed: " + e);
                    if (go != null) Destroy(go);
                    grantFailures++;
                    granting = false;
                    yield break;
                }

                var nob = go.GetComponent<NetworkObject>();
                for (int i = 0; i < 90 && go != null && nob != null && !nob.IsSpawned; i++) yield return null;
                // let the gun finish its own setup first (it finds its grips and starts its floating bob in Start)
                yield return null;
                yield return null;
                if (go == null || arena == null || Game.LocalPlayer == null) { Gear.Despawn(go); grantFailures++; granting = false; yield break; }

                SetUpWeapon(go.GetComponent<Weapon>(), kind);
                gear.Set(go, right);
                HeadRule();
                if (!Gear.Equip(pickup, go, right)) ok = false;
                yield return null;
            }
            if (ok) grantFailures = 0;
            else { grantFailures++; Game.Notify("could not put the weapon in your hand, check the log"); }
            ApplyViewmodelSetting(p);
            granting = false;
        }

        // The guns' own headshot multiplier, kept to put back: a scenario where headshots do the same damage as body
        // shots (silenzzio ground strafes) turns it off while it runs, the next one on the same gun gets it back.
        private readonly Dictionary<Weapon, float> ownHead = new Dictionary<Weapon, float>();

        private void HeadRule()
        {
            HeadRule(gear.RightW);
            HeadRule(gear.LeftW);
        }

        private void HeadRule(Weapon w)
        {
            if (w == null) return;
            float own;
            if (!ownHead.TryGetValue(w, out own))
            {
                if (ownHead.Count > 8)
                {
                    var gone = new List<Weapon>();
                    foreach (var k in ownHead.Keys) if (k == null) gone.Add(k);
                    foreach (var k in gone) ownHead.Remove(k);
                }
                own = w.headMultiplier;
                ownHead[w] = own;
            }
            float want = cur != null && cur.NoHeadDamage ? 1f : own;
            if (w.headMultiplier != want) w.headMultiplier = want;
        }

        // The training AR's kick goes straight into where you're looking. The game kicks a separate camera tilt on
        // top of your aim instead, piles it up while the trigger is held and turns it back when you let go: that
        // undid your pull down against the recoil, and with ammo that never runs out a long spray tilted it past
        // straight up until the view wobbled and flipped. Here each shot moves your real aim by the gun's own kick,
        // eased in over the gun's own kick time, and nothing turns back.
        private static readonly FieldInfo RecoilField = AccessTools.Field(typeof(Weapon), "recoil");
        private Vector2 kickLeft;
        private float kickTime = 0.05f;

        // Called instead of the game's kick (times: the bigger alternate kick is three of them). True: handled here.
        public static bool KickInstead(Weapon w, float times)
        {
            var t = I;
            if (t == null || t.arena == null || t.cur == null || !Scenarios.KeepsRecoil(t.cur.Gun) || !t.gear.Holds(w) || !w.akAnim || RecoilField == null) return false;
            Vector3 r = (Vector3)RecoilField.GetValue(w);
            t.kickLeft += new Vector2(-r.x, -r.y) * times;
            t.kickTime = Mathf.Max(0.01f, w.duration);
            return true;
        }

        private void TickKick(FirstPersonController p)
        {
            if (kickLeft.sqrMagnitude < 1e-8f) { kickLeft = Vector2.zero; return; }
            float k = 1f - Mathf.Exp(-Time.deltaTime * 3f / kickTime);
            Vector2 step = kickLeft * k;
            kickLeft -= step;
            p.rotationX = Mathf.Clamp(p.rotationX + step.x, -90f, 90f);
            if (p.playerCameraHolder != null)
            {
                var holder = p.playerCameraHolder.transform;
                holder.localRotation = Quaternion.Euler(p.rotationX, 0f, holder.localEulerAngles.z);
            }
            if (Mathf.Abs(step.y) > 0.00001f) p.transform.rotation *= Quaternion.Euler(0f, step.y, 0f);
        }

        // Once per spawned gun: the changes its kind gets (see GunTags).
        internal static void SetUpWeapon(Weapon w, GunKind kind) { GunTags.Tag(w, kind); }
    }
}
