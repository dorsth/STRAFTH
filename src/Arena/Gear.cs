// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FishNet;
using FishNet.Object;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Strafth
{
    // The guns the arena puts in your hands, and everything around them: your arms and viewmodel, unlimited ammo,
    // the trainer's tuning, faded trails, blood sparks and the hitmarker setting. The trainer and duels each have one.
    // Nothing here touches a gun you picked up yourself, only the ones handed to you in the arena.
    internal sealed class Gear
    {
        private static readonly List<Gear> all = new List<Gear>();

        public GameObject Right,Left;
        public Weapon RightW,LeftW;
        // no reloads, no spread, no camera kick, no slow down while firing
        public bool Tuned;
        // the gun shows even with the viewmodel setting off (scopes and reloads you need to see)
        public bool ShowAlways;

        // a set: the game turns some of these back on, and they're hidden again every second
        private readonly HashSet<Renderer> hidden = new HashSet<Renderer>();
        private bool vmHidden;
        private float nextTune;

        public Gear() { all.Add(this); }

        // the rest of a smash kit: guns you carry but aren't holding right now
        public readonly List<Weapon> Spare = new List<Weapon>();

        public bool Has { get { return Right != null; } }
        public bool Holds(Weapon w) { return w != null && (w == RightW || w == LeftW || Spare.Contains(w)); }

        // Tuned for this gun: by its kind when it has one (a smash kit mixes tuned and vanilla guns), else the gear's.
        public bool TunedFor(Weapon w)
        {
            AimTrainer.GunKind k;
            if (GunTags.TryKind(w, out k)) return !AimTrainer.Scenarios.Vanilla(k);
            return Tuned;
        }

        // The gear a gun belongs to, if the arena handed it out.
        public static Gear Of(Weapon w)
        {
            if (w == null) return null;
            foreach (var g in all) if (g.Holds(w)) return g;
            return null;
        }

        public void Set(GameObject go, bool right)
        {
            var w = go != null ? go.GetComponent<Weapon>() : null;
            if (right) { Right = go; RightW = w; }
            else { Left = go; LeftW = w; }
            Tune(w);
        }

        // Lets go of the gun references. What the viewmodel hid stays tracked, RestoreViewmodel brings it back.
        public void Forget()
        {
            Right = Left = null;
            RightW = LeftW = null;
            Spare.Clear();
        }

        // The player is gone (scene change): nothing left to give back.
        public void Reset()
        {
            HoldReloads(false);
            Forget();
            vmHidden = false;
            hidden.Clear();
        }

        // Every frame while in the arena: ammo every frame, the rest once a second since the game resets some of it.
        public void Maintain(FirstPersonController p)
        {
            Refill(RightW);
            Refill(LeftW);
            if (Time.time < nextTune) return;
            nextTune = Time.time + 1f;
            Retune();
            if (vmHidden && GunHidden) { HideArms(p); HideGun(); }
        }

        public void Retune()
        {
            Tune(RightW);
            Tune(LeftW);
            foreach (var w in Spare) Tune(w);
        }

        private void Refill(Weapon w)
        {
            if (w == null) return;
            try
            {
                if (w.sync___get_value_currentAmmo() < 500) w.sync___set_value_currentAmmo(1000, true);
                if (TunedFor(w)) w.chargedBullets = 999f;
            }
            catch (System.Exception fail) { Plugin.WarnOnce("Gear.Refill", fail); }
        }

        private void Tune(Weapon w)
        {
            if (w == null)
            {
                return;
            }
            try
            {
                if (w.sync___get_value_currentAmmo() < 500)
                {
                    w.sync___set_value_currentAmmo(1000, asServer: true);
                }
            }
            catch (System.Exception fail) { Plugin.WarnOnce("Gear.Tune", fail); }
            SetVolume(w);
            SetHitmarker(w);
            SetBlood(w);
            if (TunedFor(w))
            {
                Game.SetField(w, "needsAmmo", false);
                Game.SetField(w, "reloadWeapon", false);
                Game.SetField(w, "isReloading", false);
                Game.SetField(w, "chargedBullets", 999f);
                Game.SetField(w, "ammoCharge", 0);
                Game.SetField(w, "minSpread", 0f);
                Game.SetField(w, "maxSpread", 0f);
                Game.SetField(w, "notAimingAccuracy", 0f);
                Game.SetField(w, "additionalPrecision", 0f);
                Game.SetField(w, "standingAccuracy", 1f);
                Game.SetField(w, "walkAccuracy", 1f);
                Game.SetField(w, "sprintAccuracy", 1f);
                Game.SetField(w, "fireSlowDown", false);
            }
        }

        // ---------------------------------------------------------- viewmodel

        private static readonly FieldInfo SetupArms = AccessTools.Field(typeof(PlayerSetup), "fpArms");

        private bool GunHidden { get { return !Cfg.Viewmodel.Value && !ShowAlways; } }

        // Your arms and gun follow the viewmodel setting (some guns always show).
        public void ApplyViewmodel(FirstPersonController p)
        {
            if (p == null) return;
            RestoreViewmodel();
            vmHidden = true;
            if (GunHidden) { HideArms(p); HideGun(); }
        }

        public void RestoreViewmodel()
        {
            vmHidden = false;
            foreach (var r in hidden) if (r != null) r.enabled = true;
            hidden.Clear();
        }

        // the arm meshes and the outfit's sleeves over them
        private void HideArms(FirstPersonController p)
        {
            var setup = p != null ? p.GetComponent<PlayerSetup>() : null;
            if (setup == null) return;
            HideAll(SetupArms != null ? SetupArms.GetValue(setup) as GameObject[] : null);
            HideAll(setup.fpArmsSuits);
        }

        // A gun that was just made and isn't in your hand yet: hidden right away when the viewmodel is off,
        // so it doesn't show while it's being handed to you.
        public void HideNew(GameObject go)
        {
            if (go == null || !GunHidden) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) Hide(r);
        }

        private void HideGun()
        {
            if (Right != null) foreach (var r in Right.GetComponentsInChildren<Renderer>(true)) Hide(r);
            if (Left != null) foreach (var r in Left.GetComponentsInChildren<Renderer>(true)) Hide(r);
        }

        private void HideAll(GameObject[] objects)
        {
            if (objects == null) return;
            foreach (var o in objects)
                if (o != null)
                    foreach (var r in o.GetComponentsInChildren<Renderer>(true)) Hide(r);
        }

        private void Hide(Renderer r)
        {
            if (r == null || !r.enabled) return;
            r.enabled = false;
            hidden.Add(r);
        }

        // ---------------------------------------------------------- taking guns away

        // Lets go of both guns, then removes them. Left first, so dropping the right one doesn't move the left one over.
        public IEnumerator Remove()
        {
            var a = Right;
            var b = Left;
            Forget();
            var p = Game.LocalPlayer;
            var pickup = p != null ? p.GetComponent<PlayerPickup>() : null;
            Drop(pickup, b);
            Drop(pickup, a);
            yield return null;
            yield return null;
            Despawn(a);
            Despawn(b);
            PruneHidden();
            Prune();
        }

        // Right away, for when the player is already gone.
        public void Despawn()
        {
            Despawn(Right);
            Despawn(Left);
            Forget();
        }

        private static void Drop(PlayerPickup pickup, GameObject go)
        {
            if (go == null || pickup == null) return;
            try
            {
                if (pickup.sync___get_value_objInHand() == go) pickup.RightHandDrop();
                else if (pickup.sync___get_value_objInLeftHand() == go) pickup.LeftHandDrop();
                // the game skips a drop while you look at something you can interact with, so let go by hand
                if (pickup.sync___get_value_objInHand() == go)
                {
                    pickup.sync___set_value_hasObjectInHand(false, true);
                    pickup.sync___set_value_objInHand(null, true);
                    pickup.HandsReconstruct();
                }
                else if (pickup.sync___get_value_objInLeftHand() == go)
                {
                    pickup.sync___set_value_hasObjectInLeftHand(false, true);
                    pickup.sync___set_value_objInLeftHand(null, true);
                    pickup.HandsReconstruct();
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Drop failed: " + e.Message); }
        }

        // A spawned networked object is despawned if we're the server (a client leaves it to the server); anything else is destroyed.
        public static void Despawn(GameObject go)
        {
            if (go == null) return;
            var nob = go.GetComponent<NetworkObject>();
            try
            {
                if (nob != null && nob.IsSpawned)
                {
                    if (InstanceFinder.IsServer) InstanceFinder.ServerManager.Despawn(nob);
                    return;
                }
                Object.Destroy(go);
            }
            catch { Object.Destroy(go); }
        }

        // ---------------------------------------------------------- player helpers

        private static readonly FieldInfo ForceImpact = AccessTools.Field(typeof(CustomAddForce), "impact");
        private static readonly FieldInfo PickupCam = AccessTools.Field(typeof(PlayerPickup), "cam");
        private static readonly FieldInfo PickupRig = AccessTools.Field(typeof(PlayerPickup), "RigBuilder");
        private static readonly MethodInfo PickupSetInHand = AccessTools.Method(typeof(PlayerPickup), "SetObjectInHandServer");
        private static readonly FieldInfo LeftIdle = AccessTools.Field(typeof(PlayerPickup), "LeftIdlePosition");

        public static void Teleport(FirstPersonController p, Vector3 pos, float yaw)
        {
            var cc = p.characterController != null ? p.characterController : p.GetComponent<CharacterController>();
            bool was = cc != null && cc.enabled;
            if (cc != null) cc.enabled = false;
            p.transform.position = pos + Vector3.up * 0.1f;
            p.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            p.rotationX = 0f;
            // the camera only follows rotationX on the next mouse look, which waits out the countdown, so set it now
            if (p.playerCameraHolder != null) p.playerCameraHolder.transform.localRotation = Quaternion.identity;
            p.moveDirection = Vector3.zero;
            StopPush(p.GetComponent<CustomAddForce>());
            if (cc != null) cc.enabled = was;
            Physics.SyncTransforms();
        }

        // Clears knockback still pushing you.
        public static void StopPush(CustomAddForce force)
        {
            if (force != null && ForceImpact != null) ForceImpact.SetValue(force, BoxedZero);
        }

        private static readonly object BoxedZero = Vector3.zero;

        public static void DropHeld(FirstPersonController p)
        {
            var pickup = p.GetComponent<PlayerPickup>();
            if (pickup == null) return;
            try
            {
                if (pickup.sync___get_value_hasObjectInLeftHand()) pickup.LeftHandDrop();
                if (pickup.sync___get_value_hasObjectInHand()) pickup.RightHandDrop();
            }
            catch (Exception e) { Plugin.Log.LogWarning("Drop failed: " + e.Message); }
        }

        public static Transform Anchor(PlayerPickup pickup, bool bothHands, bool right, int index)
        {
            var arr = bothHands ? pickup.pickupPositionBothHand : right ? pickup.pickupPositionRightHand : pickup.pickupPositionLeftHand;
            if (arr == null || arr.Length == 0) return pickup.transform;
            return arr[Mathf.Clamp(index, 0, arr.Length - 1)];
        }

        // The same steps the game takes when you pick a gun up. Works on a client too, the game does it there.
        public static bool Equip(PlayerPickup pickup, GameObject go, bool right)
        {
            try
            {
                var ib = go.GetComponent<ItemBehaviour>();
                var w = go.GetComponent<Weapon>();
                var anchor = Anchor(pickup, w.requireBothHands, right, right ? ib.camChildIndex : ib.camChildIndexLeftHand);
                object camObj = PickupCam != null ? PickupCam.GetValue(pickup) : null;
                GameObject camGo = camObj as GameObject;
                if (camGo == null && camObj is Component) camGo = ((Component)camObj).gameObject;
                if (camGo == null && Game.LocalPlayer != null) camGo = Game.LocalPlayer.playerCamera.gameObject;
                if (right)
                {
                    pickup.sync___set_value_objInHand(go, true);
                    pickup.sync___set_value_hasObjectInHand(true, true);
                }
                PickupSetInHand.Invoke(pickup, new object[] { go, anchor.position, anchor.rotation, camGo, right });
                if (right)
                {
                    pickup.SetRightIKTarget(ib.gripRight);
                    if (w.requireBothHands) pickup.SetLeftIKTarget(ib.gripLeft);
                    // a one handed gun after a two handed one: the left hand lets go of the old gun's grip and goes
                    // back to rest (it stayed where that gun was), unless it holds a gun of its own
                    else if (!pickup.sync___get_value_hasObjectInLeftHand() && LeftIdle != null)
                        pickup.SetLeftIKTarget(LeftIdle.GetValue(pickup) as Transform);
                }
                else
                {
                    pickup.sync___set_value_objInLeftHand(go, true);
                    pickup.sync___set_value_hasObjectInLeftHand(true, true);
                    pickup.SetLeftIKTarget(ib.gripLeft);
                }
                // The arms' rig is built once. Building it again (the game does on every pickup) puts the arms in
                // their rest pose for a frame, which flickered with guns handed over this often (every spawn and
                // switch). Once built, the hands follow the gun through their targets, which the game moves every frame.
                var rig = PickupRig != null ? PickupRig.GetValue(pickup) as RigBuilder : null;
                if (rig != null && !rig.graph.IsValid()) rig.Build();
                ib.KillTweens();
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Equip failed: " + e);
                return false;
            }
        }

        // ---------------------------------------------------------- shot sound

        private static readonly FieldInfo PlayerVolumeSource = AccessTools.Field(typeof(SetPlayerVolume), "audio");

        // On an arena gun: when it last played its shot.
        internal sealed class ShotSound : MonoBehaviour
        {
            public float Last = -1f;
        }

        // The game plays a host's shot twice, a moment apart: once right away and once more when the host's own
        // server gets the shot. That doubled, slightly late copy is skipped. Called before a gun plays its shot
        // effect, false skips it.
        public static bool ShotEffect(Weapon w)
        {
            var s = w != null ? w.GetComponent<ShotSound>() : null;
            if (s == null) return true;
            float now = Time.unscaledTime;
            if (s.Last >= 0f && now - s.Last < Mathf.Min(0.05f, w.timeBetweenFire * 0.7f)) return false;
            s.Last = now;
            return true;
        }

        // The gun's sounds at the gun volume from the audio settings (on this side). The game sets a gun's volume
        // to the effects volume every frame, so that's switched off for our guns and we set it instead:
        // 100% on the slider is about 40% of the effects volume, full was too loud next to the hit sounds.
        public static void SetVolume(Weapon w)
        {
            if (w == null) return;
            if (w.GetComponent<ShotSound>() == null) w.gameObject.AddComponent<ShotSound>();
            var a = w.audio != null ? w.audio : w.GetComponent<AudioSource>();
            if (a == null) return;
            foreach (var s in a.GetComponents<SetEffectVolume>()) if (s.enabled) s.enabled = false;
            foreach (var s in w.GetComponentsInChildren<SetPlayerVolume>(true))
                if (s.enabled && PlayerVolumeSource != null && (AudioSource)PlayerVolumeSource.GetValue(s) == a) s.enabled = false;
            float want = GunVolumeNow();
            // the rocket launcher is a lot louder than the other guns
            if (GunTags.KindOf(w) == AimTrainer.GunKind.Rocket || Duels.GunGame.IsRocketLauncher(w)) want *= 0.55f;
            if (a.volume != want) a.volume = want;
        }

        // the volume an arena gun plays at
        public static float GunVolumeNow()
        {
            var sm = SoundManager.Instance;
            float fx = sm != null && sm._effectsSource != null ? sm._effectsSource.volume : 1f;
            return fx * 0.390625f * Cfg.GunVolume.Value;
        }

        // A full magazine, no reload going. For guns that reload (the havoc, the shotguns, the smith), at a respawn.
        public static void Reload(Weapon w)
        {
            if (w == null || !w.reloadWeapon) return;
            if (w.ammoCharge > 0) w.chargedBullets = w.ammoCharge;
            w.isReloading = false;
        }

        public void ReloadHeld() { Reload(RightW); Reload(LeftW); }

        // ---------------------------------------------------------- hitmarker

        private static GameObject noMarker;
        private static readonly Dictionary<Weapon, GameObject> markers = new Dictionary<Weapon, GameObject>();

        // The gun spawns its hitmarker from a prefab, so turning it off swaps in an invisible one.
        private static void SetHitmarker(Weapon w)
        {
            if (noMarker == null)
            {
                noMarker = new GameObject("ST_NoMarker", typeof(RectTransform));
                noMarker.SetActive(false);
                noMarker.AddComponent<Image>().enabled = false;
                noMarker.hideFlags = HideFlags.HideAndDontSave;
                Object.DontDestroyOnLoad(noMarker);
            }
            if (!Cfg.Hitmarker.Value)
            {
                if (w.hitMarker != null && w.hitMarker != noMarker) { markers[w] = w.hitMarker; w.hitMarker = noMarker; }
            }
            else if (w.hitMarker == noMarker)
            {
                GameObject orig;
                if (markers.TryGetValue(w, out orig)) w.hitMarker = orig;
            }
        }

        // ---------------------------------------------------------- trails

        private const float TrailAlpha = 0.25f;
        private static readonly Dictionary<LineRenderer, Gradient> trails = new Dictionary<LineRenderer, Gradient>();
        private static readonly Dictionary<LineFade, Color> trailFades = new Dictionary<LineFade, Color>();

        // Puts the trail prefabs back, once no arena is using them.
        public static void RestoreTrails()
        {
            foreach (Gear g in all)
            {
                if (g.Has)
                {
                    return;
                }
            }
            foreach (KeyValuePair<LineFade, Color> trailFade in trailFades)
            {
                if (trailFade.Key != null)
                {
                    trailFade.Key.color = trailFade.Value;
                }
            }
            foreach (KeyValuePair<LineRenderer, Gradient> trail in trails)
            {
                if (trail.Key != null)
                {
                    trail.Key.colorGradient = trail.Value;
                }
            }
            trailFades.Clear();
            trails.Clear();
            fadedTrails.Clear();
            Prune();
        }

        private void PruneHidden() { hidden.RemoveWhere(r => r == null); }

        private static void Prune()
        {
            var gone = new List<Weapon>();
            foreach (var w in markers.Keys) if (w == null) gone.Add(w);
            foreach (var w in gone) markers.Remove(w);
        }

        // ---------------------------------------------------------- blood

        // No gore in the arena: no blood clouds, splatter, decals or death blood. With blood sparks on, every gun
        // shows the SMG's small hit sparks instead, the body one on body shots and the head one on headshots.
        // The guns spawn these from prefabs on their own fields, so the arena's guns get their fields swapped.
        private static GameObject sparkBody,sparkHead,noFx;
        private static float sparksLookedAt = -100f;

        // An effect that removes itself as soon as it's spawned. The game always spawns something, so null won't do.
        public static GameObject NoFx
        {
            get
            {
                if (noFx == null)
                {
                    var holder = new GameObject("ST_NoFxHolder");
                    holder.SetActive(false);
                    holder.hideFlags = HideFlags.HideAndDontSave;
                    Object.DontDestroyOnLoad(holder);
                    noFx = new GameObject("ST_NoFx");
                    noFx.transform.SetParent(holder.transform, false);
                    noFx.AddComponent<Vanish>();
                }
                return noFx;
            }
        }

        private static void FindSparks()
        {
            // found, or looked very recently (no smg on this map yet): don't search the guns again
            if (sparkBody != null || Time.unscaledTime - sparksLookedAt < 10f) return;
            sparksLookedAt = Time.unscaledTime;
            var smg = Game.FindWeapon("SMG");
            var w = smg != null ? smg.GetComponent<Weapon>() : null;
            if (w == null) return;
            sparkBody = w.bodyImpact;
            sparkHead = w.headImpact != null ? w.headImpact : w.bodyImpact;
        }

        // The gun copies other players hold on your side spawn their blood from their own fields too.
        public static void Bloodless(Weapon w) { if (w != null) SetBlood(w); }

        private static void SetBlood(Weapon w)
        {
            FindSparks();
            bool sparks = Cfg.BloodSparks.Value;
            w.bodyImpact = sparks && sparkBody != null ? sparkBody : NoFx;
            w.headImpact = sparks && sparkHead != null ? sparkHead : NoFx;
            // never null: melee weapons spawn it without checking
            w.genericBodyImpact = NoFx;
            w.bloodSplatter = NoFx;
        }

        private static readonly Dictionary<LineRenderer, Gradient> fadedTrails = new Dictionary<LineRenderer, Gradient>();

        // guns whose reload animation and sound are held still, with the animation speed to go back to
        private readonly Dictionary<Weapon, float> heldReloads = new Dictionary<Weapon, float>();

        // A reload going on stands still (hold) or carries on: the animation stops and the reload sound pauses.
        public void HoldReloads(bool hold)
        {
            if (!hold)
            {
                if (heldReloads.Count == 0) return;
                foreach (var kv in heldReloads)
                {
                    if (kv.Key == null) continue;
                    if (kv.Key.animator != null) kv.Key.animator.speed = kv.Value;
                    if (kv.Key.audio != null) kv.Key.audio.UnPause();
                }
                heldReloads.Clear();
                return;
            }
            Weapon[] guns = new Weapon[2] { RightW, LeftW };
            foreach (Weapon weapon in guns)
            {
                if (weapon == null || !weapon.isReloading || heldReloads.ContainsKey(weapon)) continue;
                heldReloads[weapon] = weapon.animator != null ? weapon.animator.speed : 1f;
                if (weapon.animator != null) weapon.animator.speed = 0f;
                if (weapon.audio != null) weapon.audio.Pause();
            }
        }

        public void FreshMags()
        {
            Weapon[] guns = new Weapon[2] { RightW, LeftW };
            foreach (Weapon weapon in guns)
            {
                if (!(weapon == null) && weapon.reloadWeapon)
                {
                    weapon.StopAllCoroutines();
                    Reload(weapon);
                    // (a stopped reload doesn't put back the smith's faster reload animation)
                    if (weapon.animator != null) weapon.animator.speed = 1f;
                    if (weapon.animator != null && weapon.animator.isActiveAndEnabled)
                    {
                        weapon.animator.Rebind();
                        weapon.animator.Update(0f);
                    }
                }
            }
        }

        public static bool TrailPrefix(Weapon __instance)
        {
            if (Of(__instance) == null)
            {
                return true;
            }
            if (!Cfg.Trails.Value)
            {
                return false;
            }
            FadeTrail(__instance.bulletTrailLocal);
            return true;
        }

        public static void TrailPostfix(Weapon __instance)
        {
            if (__instance != null)
            {
                UnfadeTrail(__instance.bulletTrailLocal);
            }
        }

        private static void FadeTrail(LineRenderer lr)
        {
            if (lr == null)
            {
                return;
            }
            LineFade fade = lr.GetComponent<LineFade>();
            if (fade != null)
            {
                if (!trailFades.TryGetValue(fade, out var value))
                {
                    value = fade.color;
                    trailFades[fade] = value;
                }
                fade.color = new Color(value.r, value.g, value.b, value.a * TrailAlpha);
            }
            if (!trails.TryGetValue(lr, out var original))
            {
                original = lr.colorGradient;
                trails[lr] = original;
            }
            if (!fadedTrails.TryGetValue(lr, out var faded))
            {
                GradientAlphaKey[] alphaKeys = original.alphaKeys;
                for (int i = 0; i < alphaKeys.Length; i++)
                {
                    alphaKeys[i].alpha *= TrailAlpha;
                }
                faded = new Gradient
                {
                    mode = original.mode
                };
                faded.SetKeys(original.colorKeys, alphaKeys);
                fadedTrails[lr] = faded;
            }
            lr.colorGradient = faded;
        }

        private static void UnfadeTrail(LineRenderer lr)
        {
            if (!(lr == null))
            {
                if (trails.TryGetValue(lr, out var value))
                {
                    lr.colorGradient = value;
                }
                LineFade fade = lr.GetComponent<LineFade>();
                if (fade != null && trailFades.TryGetValue(fade, out var original))
                {
                    fade.color = original;
                }
            }
        }
    }

    // Removes its object the moment it's spawned. Stands in for effects the game insists on spawning.
    internal sealed class Vanish : MonoBehaviour
    {
        private void Awake() { Destroy(gameObject); }
    }
}
