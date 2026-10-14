// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using FishNet;
using FishNet.Object;
using HarmonyLib;
using Strafth.AimTrainer;
using UnityEngine;
using Object = UnityEngine.Object;
using FishNet.Component.Transforming;
using FishNet.Managing.Client;
using FishNet.Managing.Timing;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Strafth.Duels
{
    // Smash. No health: every hit adds to the victim's knockback percent and launches them away from the
    // shot, harder the higher their percent. Falling off the arena (or flying out the sides or the top) costs a
    // life; 3 seconds later you're back with 0% and 2 seconds where nothing touches you. Out of lives, you watch.
    // The last one with lives left wins.
    //
    // Hits are spotted by the shooter's own gun, like any hit in the game, and sent to the host as a hit
    // (who, with what, which way). The host keeps everyone's percent and lives, works out the launch and sends it
    // to the victim, who flies on their own side, so it's smooth for them. The numbers are the same every time.
    //
    // Everyone carries four guns, on 1 to 4 (rebindable): the trainer's kusma, the trainer's smith, a shotgun with
    // a steady tight pattern, and a rocket launcher at half the fire rate whose blast knocks back harder the closer
    // to its middle (and rocket jumps you, always the same). Switching is instant: the other three stay in your
    // hand, hidden on everyone's side.
    internal sealed partial class DuelSession
    {
        public static bool SmashActive { get { return Active && I.Mode.Smash; } }
        // health in a smash match: never runs out, it isn't shown
        private const float SmashHealth = 4000f;
        private const float RespawnDelay = 3f,Immunity = 2f;
        private const float MaxKnock = 60f,RocketJump = 16f;
        // how far a rocket's blast reaches: the closer to the middle, the harder it hits
        private const float BlastRadius = 4f,BlastEdge = 0.32f;

        public static readonly GunKind[] Kit = new GunKind[4]
        {
            GunKind.Kusma,
            GunKind.Smith,
            GunKind.Shotgun,
            GunKind.Rocket
        };

        // How a gun's hit adds percent and knocks back: percent gained, launch speed at 0%, and how much each
        // percent adds to it. The shotgun's numbers are per pellet.
        private struct Knockback { public float Gain,Base,Growth; }

        private static Knockback KnockOf(GunKind k)
        {
            switch (k)
            {
            case GunKind.Kusma:
            {
                Knockback result = default(Knockback);
                result.Gain = 1.5f;
                result.Base = 0.63f;
                result.Growth = 0.014f;
                return result;
            }
            case GunKind.Smith:
            {
                Knockback result = default(Knockback);
                result.Gain = 12f;
                result.Base = 5f;
                result.Growth = 0.088f;
                return result;
            }
            case GunKind.Shotgun:
            {
                Knockback result = default(Knockback);
                result.Gain = 1.75f;
                result.Base = 1.1f;
                result.Growth = 0.02f;
                return result;
            }
            case GunKind.Rocket:
            {
                Knockback result = default(Knockback);
                result.Gain = 13f;
                result.Base = 8f;
                result.Growth = 0.14f;
                return result;
            }
            default:
                return default(Knockback);
            }
        }

        // host: everyone's four guns, and what each one is
        private readonly Dictionary<ulong, GameObject[]> hostKits = new Dictionary<ulong, GameObject[]>();
        private readonly Dictionary<GameObject, GunKind> hostKinds = new Dictionary<GameObject, GunKind>();
        private readonly Dictionary<ulong, float> downUntil = new Dictionary<ulong, float>();
        private readonly Dictionary<ulong, float> immuneUntil = new Dictionary<ulong, float>();

        // everyone: everyone's four guns by network id, and which one they hold
        private readonly Dictionary<ulong, int[]> kits = new Dictionary<ulong, int[]>();
        private readonly Dictionary<ulong, int> wielding = new Dictionary<ulong, int>();
        private readonly Dictionary<int, Renderer[]> kitRenderers = new Dictionary<int, Renderer[]>();
        private readonly Dictionary<int, Collider[]> kitColliders = new Dictionary<int, Collider[]>();
        private readonly HashSet<int> kitHidden = new HashSet<int>();

        // you
        private readonly GameObject[] myKit = new GameObject[Kit.Length];
        private bool kitPending,localDown;
        private float kitSeenAt = -1f,kitAskedAt,myImmuneUntil,lastKbAt = -10f,nextKitHide;
        private int mySlot;
        private readonly Dictionary<ulong, int> pendingHits = new Dictionary<ulong, int>();
        private readonly Dictionary<ulong, GunKind> pendingKinds = new Dictionary<ulong, GunKind>();

        // knocked out or out of lives: watching for now
        public bool SmashDown { get { return Mode.Smash && !Spectating && (localDown || LineOf(Net.Me).State != 0); } }
        public bool Immune { get { return Time.time < myImmuneUntil; } }
        public float ImmuneLeft { get { return myImmuneUntil - Time.time; } }

        private void SmashAwake()
        {
            Net.On("kit", OnKit);
            Net.On("wield", delegate(ulong from, string[] f)
            {
                if (Active && f.Length > 1 && ULong(f[0]) == from)
                {
                    wielding[from] = Mathf.Clamp(Int(f[1]), 0, Kit.Length - 1);
                }
            });
            Net.On("sh", OnSmashHit);
            Net.On("kb", OnKnock);
            Net.On("gnd", delegate(ulong from, string[] f)
            {
                if (IsHost && f.Length != 0)
                {
                    if (Int(f[0]) == 1)
                    {
                        onGround.Add(from);
                    }
                    else
                    {
                        onGround.Remove(from);
                    }
                }
            });
            Net.On("ko", delegate(ulong from, string[] f)
            {
                if (IsHost && Mode.Smash)
                {
                    HostKnockedOut(from);
                }
            });
            Net.On("down", OnDown);
            Net.On("shield", delegate(ulong from, string[] f)
            {
                if (FromHost(from) && f.Length >= 2)
                {
                    ulong num2 = ULong(f[0]);
                    if (num2 != Net.Me)
                    {
                        shields.Give(num2, Float(f[1]), Game.PlayerOf(num2));
                    }
                }
            });
            Net.On("unshield", delegate(ulong from, string[] f)
            {
                if (IsHost && !Mode.Smash && immuneUntil.Remove(from))
                {
                    SendEveryone("shield", from, 0f);
                }
            });
            Net.On("kn", delegate(ulong from, string[] f)
            {
                if (FromHost(from) && f.Length >= 2 && hud != null && Mode.Smash)
                {
                    ulong num = ULong(f[0]);
                    FirstPersonController firstPersonController2 = Game.PlayerOf(num);
                    if (firstPersonController2 != null)
                    {
                        hud.HitNumber(num, firstPersonController2.transform.position + Vector3.up * 2f, Float(f[1]));
                    }
                }
            });
            Net.On("aj", delegate(ulong from, string[] f)
            {
                if (Active && Mode.Smash && from != Net.Me)
                {
                    FirstPersonController firstPersonController = Game.PlayerOf(from);
                    if (firstPersonController != null)
                    {
                        Puff(firstPersonController.transform.position);
                    }
                }
            });
            Net.On("needkit", delegate(ulong from, string[] f)
            {
                if (IsHost && Mode.Smash && hostKits.TryGetValue(from, out var value))
                {
                    SendKit(from, value);
                }
            });
        }

        private void SmashReset()
        {
            lastGun.Clear();
            kits.Clear();
            wielding.Clear();
            kitRenderers.Clear();
            kitColliders.Clear();
            kitHidden.Clear();
            kitOff.Clear();
            downUntil.Clear();
            immuneUntil.Clear();
            pendingHits.Clear();
            pendingKinds.Clear();
            pendingHeads.Clear();
            for (int i = 0; i < myKit.Length; i++)
            {
                myKit[i] = null;
            }
            kitPending = (localDown = false);
            kitSeenAt = -1f;
            mySlot = 0;
            myImmuneUntil = 0f;
            lastKbAt = -10f;
            onGround.Clear();
            groundSent = -1;
        }

        private readonly Shields shields = new Shields();

        private void SmashLeave()
        {
            shields.Clear();
            kitHidden.Clear();
            rockets.Clear();
            veiled.Clear();
            SmashHud(on: false);
            OutCam(on: false);
            LeanBack();
        }

        // ---------------------------------------------------------- the kit

        private IEnumerator HostKits()
        {
            GameObject[] array = new GameObject[Kit.Length];
            for (int j = 0; j < Kit.Length; j++)
            {
                array[j] = Game.FindWeapon(Scenarios.WeaponName(Kit[j]));
                if (array[j] == null)
                {
                    Game.Notify("could not find the " + Scenarios.WeaponName(Kit[j]).ToLowerInvariant());
                }
            }
            List<NetworkObject> made = new List<NetworkObject>();
            ulong[] array2 = roster.ToArray();
            foreach (ulong num in array2)
            {
                GameObject[] array3 = new GameObject[Kit.Length];
                Vector3 position = arena.World(Stage.Spawns[StartSpawn(num)]) + Vector3.up;
                for (int l = 0; l < Kit.Length; l++)
                {
                    if (array[l] == null)
                    {
                        continue;
                    }
                    try
                    {
                        GameObject gameObject = UnityEngine.Object.Instantiate(array[l], position, Quaternion.identity, arena.Root.transform);
                        InstanceFinder.ServerManager.Spawn(gameObject);
                        array3[l] = gameObject;
                        hostKinds[gameObject] = Kit[l];
                        NetworkObject component = gameObject.GetComponent<NetworkObject>();
                        if (component != null)
                        {
                            made.Add(component);
                        }
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log.LogError("Smash gun spawn failed: " + ex);
                    }
                }
                hostKits[num] = array3;
            }
            for (int i = 0; i < 120; i++)
            {
                bool flag = true;
                foreach (NetworkObject item in made)
                {
                    if (item != null && !item.IsSpawned)
                    {
                        flag = false;
                    }
                }
                if (flag)
                {
                    break;
                }
                yield return null;
            }
            RefreshGunList();
            foreach (Weapon gunWeapon in gunWeapons)
            {
                Gear.SetVolume(gunWeapon);
            }
            yield return new WaitForSeconds(0.5f);
            if (!IsHost)
            {
                yield break;
            }
            foreach (KeyValuePair<ulong, GameObject[]> hostKit in hostKits)
            {
                SendKit(hostKit.Key, hostKit.Value);
            }
        }

        private void SendKit(ulong owner, GameObject[] objs)
        {
            var ids = new List<string>();
            foreach (var go in objs)
            {
                var nob = go != null ? go.GetComponent<NetworkObject>() : null;
                ids.Add(nob != null ? nob.ObjectId.ToString(CultureInfo.InvariantCulture) : "-1");
            }
            SendEveryone("kit", owner, string.Join(",", ids));
        }

        private void HostDropKit(ulong id)
        {
            GameObject[] objs;
            if (!hostKits.TryGetValue(id, out objs)) return;
            hostKits.Remove(id);
            foreach (var go in objs) { if (go != null) { hostKinds.Remove(go); Gear.Despawn(go); } }
        }

        private void OnKit(ulong from, string[] f)
        {
            if (!FromHost(from) || f.Length < 2) return;
            ulong owner = ULong(f[0]);
            var parts = f[1].Split(',');
            var ids = new int[Kit.Length];
            for (int i = 0; i < ids.Length; i++) ids[i] = i < parts.Length ? Int(parts[i]) : -1;
            kits[owner] = ids;
            if (!wielding.ContainsKey(owner)) wielding[owner] = 0;
            if (owner == Net.Me) { kitPending = true; kitSeenAt = -1f; }
        }

        private static GameObject Spawned(int id)
        {
            NetworkObject nob;
            var cm = InstanceFinder.ClientManager;
            if (id < 0 || cm == null || !cm.Objects.Spawned.TryGetValue(id, out nob) || nob == null) return null;
            return nob.gameObject;
        }

        // Your four guns showed up: set them up and take the one you had out.
        private void TakeKit()
        {
            if (!kitPending || !kits.TryGetValue(Net.Me, out var value))
            {
                return;
            }
            int num = 0;
            for (int i = 0; i < value.Length; i++)
            {
                myKit[i] = Spawned(value[i]);
                if (myKit[i] != null)
                {
                    num++;
                }
            }
            if (num == 0)
            {
                return;
            }
            if (kitSeenAt < 0f)
            {
                kitSeenAt = Time.time;
            }
            if (Time.time - kitSeenAt < 0.2f || (num < value.Length && Time.time - kitSeenAt < 3f))
            {
                return;
            }
            kitPending = false;
            for (int j = 0; j < myKit.Length; j++)
            {
                if (!(myKit[j] == null))
                {
                    Weapon component = myKit[j].GetComponent<Weapon>();
                    GunTags.Tag(component, Kit[j]);
                    if (Kit[j] == GunKind.Smith)
                    {
                        GunTags.SlowerReload(component);
                    }
                }
            }
            FirstPersonController localPlayer = Game.LocalPlayer;
            if (localPlayer != null)
            {
                Gear.DropHeld(localPlayer);
            }
            Wield(mySlot, force: true);
        }

        // Out with the gun on this slot, the one you had goes away. No drop, no animation.
        private void Wield(int slot, bool force = false)
        {
            var p = Game.LocalPlayer;
            var pickup = p != null ? p.GetComponent<PlayerPickup>() : null;
            if (pickup == null || slot < 0 || slot >= myKit.Length) return;
            var go = myKit[slot];
            if (go == null) return;
            if (!force && gear.Right == go && pickup.sync___get_value_objInHand() == go) return;
            var old = gear.Right;
            if (old != null && old != go)
            {
                var ow = old.GetComponent<Weapon>();
                if (ow != null) { ow.inRightHand = false; ow.inLeftHand = false; ow.isClicked = false; }
            }
            mySlot = slot;
            wielding[Net.Me] = slot;
            gear.Forget();
            gear.Set(go, true);
            for (int i = 0; i < myKit.Length; i++)
                if (i != slot && myKit[i] != null) { var w = myKit[i].GetComponent<Weapon>(); if (w != null) gear.Spare.Add(w); }
            HideKits(true);
            if (!Gear.Equip(pickup, go, true)) Game.Notify("could not put the gun in your hand, check the log");
            gear.ApplyViewmodel(p);
            SendEveryone("wield", Net.Me, slot);
        }

        // Everyone's kit guns but the one they hold are hidden and can't be touched, on your side. A player who's
        // knocked out shows none.
        private void HideKits(bool now = false)
        {
            if (!now && Time.time < nextKitHide) return;
            nextKitHide = Time.time + 0.2f;
            foreach (var kv in kits)
            {
                int slot;
                if (!wielding.TryGetValue(kv.Key, out slot)) slot = 0;
                bool gone = kv.Key == Net.Me ? SmashDown : LineOf(kv.Key).State != 0 || !roster.Contains(kv.Key);
                for (int i = 0; i < kv.Value.Length; i++)
                {
                    int id = kv.Value[i];
                    if (id < 0) continue;
                    if (!kitRenderers.ContainsKey(id))
                    {
                        // first sight of this gun on your side: what it is, and its sound at the right volume
                        var go = Spawned(id);
                        var w = go != null ? go.GetComponent<Weapon>() : null;
                        if (w != null) { GunTags.Tag(w, Kit[i]); Gear.SetVolume(w); }
                    }
                    bool show = !gone && i == slot;
                    if (show == !kitHidden.Contains(id)) continue;
                    if (ShowKitGun(id, show)) { if (show) kitHidden.Remove(id); else kitHidden.Add(id); }
                }
            }
        }

        private bool ShowKitGun(int id, bool show)
        {
            Renderer[] rs;
            if (!kitRenderers.TryGetValue(id, out rs))
            {
                var go = Spawned(id);
                if (go == null) return false;
                rs = go.GetComponentsInChildren<Renderer>(true);
                kitRenderers[id] = rs;
                kitColliders[id] = go.GetComponentsInChildren<Collider>(true);
            }
            foreach (var r in rs) if (r != null) r.forceRenderingOff = !show;
            List<Collider> off;
            if (!show)
            {
                Collider[] cs;
                if (!kitColliders.TryGetValue(id, out cs)) return true;
                if (!kitOff.TryGetValue(id, out off)) { off = new List<Collider>(); kitOff[id] = off; }
                foreach (var c in cs) if (c != null && c.enabled) { c.enabled = false; off.Add(c); }
            }
            else if (kitOff.TryGetValue(id, out off))
            {
                foreach (var c in off) if (c != null) c.enabled = true;
                off.Clear();
            }
            return true;
        }

        private static readonly Dictionary<Type, MethodInfo> reloadOf = new Dictionary<Type, MethodInfo>();

        // The smith and the shotgun reload by themselves when they're empty: the gun's own reload, with its sound
        // and animation, and no shooting until it's done, the same as pressing reload.
        private void AutoReload()
        {
            if (SmashDown || mySlot < 0 || mySlot >= myKit.Length || myKit[mySlot] == null)
            {
                return;
            }
            Weapon component = myKit[mySlot].GetComponent<Weapon>();
            if (component == null || !component.reloadWeapon || component.isReloading || component.chargedBullets > 0f || !component.isActiveAndEnabled)
            {
                emptyGun = null;
                return;
            }
            GunKind gunKind = GunTags.KindOf(component);
            if (gunKind != GunKind.Smith && gunKind != GunKind.Shotgun)
            {
                return;
            }
            if (gunKind == GunKind.Shotgun)
            {
                if (emptyGun != component)
                {
                    emptyGun = component;
                    emptySince = Time.time;
                }
                if (Time.time - emptySince < component.timeBetweenFire)
                {
                    return;
                }
            }
            emptyGun = null;
            if (!reloadOf.TryGetValue(component.GetType(), out var value))
            {
                value = AccessTools.Method(component.GetType(), "Reload");
                if (value != null && (value.ReturnType != typeof(IEnumerator) || value.GetParameters().Length != 0))
                {
                    value = null;
                }
                reloadOf[component.GetType()] = value;
            }
            if (value == null)
            {
                return;
            }
            try
            {
                component.StartCoroutine((IEnumerator)value.Invoke(component, null));
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Auto reload: " + ex.Message);
                reloadOf[component.GetType()] = null;
            }
        }

        private readonly Dictionary<int, List<Collider>> kitOff = new Dictionary<int, List<Collider>>();

        // ---------------------------------------------------------- double jump

        // One jump in the air, every time you leave the ground (it comes back when you land, not when you're hit):
        // your fall stops and you go up a normal jump's worth, steered a little toward where you're holding. Your
        // sideways speed stays, so it saves you from falling short, not from a big launch. Everyone sees a puff
        // under you.
        private bool airJumpUsed;
        private float groundedAt;

        private void TickAirJump(FirstPersonController p)
        {
            CharacterController characterController = ((p != null) ? p.characterController : null);
            if (characterController == null || SmashDown || Frozen)
            {
                return;
            }
            if (characterController.isGrounded)
            {
                airJumpUsed = false;
                groundedAt = Time.time;
            }
            else
            {
                if (airJumpUsed || p.jump == null || !p.jump.triggered || Shell.IsOpen || Game.Typing)
                {
                    return;
                }
                PauseManager instance = PauseManager.Instance;
                if ((!(instance != null) || !instance.pause) && !(Time.time - groundedAt < 0.05f) && !p.CanWallJump && (!(p.moveDirection.y <= 0f) || !Physics.Raycast(p.transform.position + Vector3.up * 0.1f, Vector3.down, 1.2f, -1, QueryTriggerInteraction.Ignore)))
                {
                    airJumpUsed = true;
                    Knock.Scale(p, 0.5f);
                    Vector3 moveDirection = p.moveDirection;
                    moveDirection.y = p.jumpForce * Mathf.Max(1f, p.jumpFactor) * 1.4f;
                    p.moveDirection = moveDirection;
                    Vector2 vector = ((p.move != null) ? p.move.ReadValue<Vector2>() : Vector2.zero);
                    if (vector.sqrMagnitude > 0.01f)
                    {
                        Vector3 forward = p.transform.forward;
                        Vector3 right = p.transform.right;
                        forward.y = 0f;
                        right.y = 0f;
                        Knock.Launch(p, (forward.normalized * vector.y + right.normalized * vector.x).normalized * 6f, replace: false);
                    }
                    Puff(p.transform.position);
                    SendEveryone("aj", Net.Me);
                }
            }
        }

        // a ring at the feet that opens up and fades
        private static void Puff(Vector3 at)
        {
            Ring(at + Vector3.up * 0.05f, Vector3.up, 1f);
        }

        private sealed class PuffFade : MonoBehaviour
        {
            private float born;
            private LineRenderer line;

            private void Start() { born = Time.time; line = GetComponent<LineRenderer>(); }

            private void Update()
            {
                float num = (Time.time - born) / 0.35f;
                if (num >= 1f || line == null)
                {
                    UnityEngine.Object.Destroy(base.gameObject);
                    return;
                }
                base.transform.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.3f, num) * Size;
                Color color = UI.A(UI.Txt, 0.8f * (1f - num));
                line.startColor = color;
                line.endColor = color;
            }

            public float Size = 1f;
        }

        // ---------------------------------------------------------- every frame

        private void SmashTick(FirstPersonController p)
        {
            TakeKit();
            TickRockets();
            HideKits();
            AutoReload();
            TickAirJump(p);
            TickAirControl(p);
            TickOutCam(p);
            NoLean(p);
            ReportGround(p);
            if (!SmashDown && !kitPending && !Shell.IsOpen && !Game.Typing)
            {
                PauseManager instance = PauseManager.Instance;
                if (instance == null || !instance.pause || Frozen)
                {
                    for (int i = 0; i < Kit.Length && i < Cfg.SmashKeys.Length; i++)
                    {
                        if (Shell.KeyDown(Cfg.SmashKeys[i].Value))
                        {
                            Wield(i);
                            break;
                        }
                    }
                }
            }
            if (localDown && !Over && LineOf(Net.Me).State == 0 && Time.time - koSentAt > 2.5f)
            {
                koSentAt = Time.time;
                Net.Send(host, "ko");
            }
            if (kitPending && kitSeenAt < 0f && Time.time - startedAt > 8f && Time.time - kitAskedAt > 5f)
            {
                kitAskedAt = Time.time;
                Net.Send(host, "needkit");
            }
        }

        private void SmashLateUpdate()
        {
            FlushHits();
            KeepOutCam();
            FirstPersonController localPlayer = Game.LocalPlayer;
            if (localPlayer != null && !Spectating)
            {
                SmashHud(on: true, localPlayer);
            }
        }

        // Fell, or flew out of the sides or the top: a life gone.
        private void SmashBlastCheck(FirstPersonController p, Vector3 l)
        {
            if (Frozen || Over) return;
            var st = Stage;
            if (l.y > st.KillY && l.y < st.BlastTop && Mathf.Abs(l.x) < st.BlastSide && Mathf.Abs(l.z) < st.BlastSide) return;
            localDown = true;
            koSentAt = Time.time;
            Net.Send(host, "ko");
            GoWatch(p);
            HideKits(true);
        }

        private float koSentAt;

        private void SmashRespawn(FirstPersonController p, int index, float immune, int variant)
        {
            localDown = false;
            Line l;
            if (Board.TryGetValue(Net.Me, out l)) { l.State = 0; l.Pct = 0f; }
            SpawnAt(p, index, variant);
            p.moveDirection = Vector3.zero;
            // every gun ready to go, no reload left over
            foreach (var go in myKit) Gear.Reload(go != null ? go.GetComponent<Weapon>() : null);
            myImmuneUntil = Time.time + Mathf.Max(0f, immune);
            if (hud != null) hud.Say("back in");
            Wield(mySlot, true);
        }

        private void FlushHits()
        {
            if (pendingHits.Count == 0)
            {
                return;
            }
            FirstPersonController localPlayer = Game.LocalPlayer;
            Vector3 dir = ((localPlayer != null && localPlayer.playerCamera != null) ? localPlayer.playerCamera.transform.forward : Vector3.forward);
            foreach (KeyValuePair<ulong, int> pendingHit in pendingHits)
            {
                pendingKinds.TryGetValue(pendingHit.Key, out var value);
                SendHit(pendingHit.Key, value, pendingHit.Value, dir, 1f, pendingHeads.Contains(pendingHit.Key));
            }
            pendingHits.Clear();
            pendingKinds.Clear();
            pendingHeads.Clear();
        }

        // The host works out what a hit does.
        private void OnSmashHit(ulong from, string[] f)
        {
            if (!IsHost || !Mode.Smash || Over || Time.time < graceUntil || f.Length < 6)
            {
                return;
            }
            ulong num = ULong(f[0]);
            GunKind gunKind = (GunKind)Int(f[1]);
            int num2 = Mathf.Clamp(Int(f[2]), 1, 30);
            Vector3 vector = new Vector3(Float(f[3]), Float(f[4]), Float(f[5]));
            if (num == from || !Board.TryGetValue(from, out var value) || value.State != 0 || SameTeam(from, num) || !Board.TryGetValue(num, out var value2) || value2.State != 0 || (immuneUntil.TryGetValue(num, out var value3) && Time.time < value3))
            {
                return;
            }
            Knockback knockback = KnockOf(gunKind);
            if (knockback.Gain <= 0f)
            {
                return;
            }
            float num3 = ((f.Length > 6) ? Mathf.Clamp(Float(f[6]), 0.05f, 1f) : 1f);
            if ((gunKind == GunKind.Smith || gunKind == GunKind.Kusma) && f.Length > 7 && Int(f[7]) == 1)
            {
                num3 *= 1.25f;
            }
            float num4 = knockback.Gain * (float)num2 * num3;
            value2.Pct = Mathf.Min(999f, value2.Pct + num4);
            int num5 = GunIndex(gunKind);
            if (num5 >= 0)
            {
                value.GunDealt[num5] += num4;
                lastGun[num] = num5;
            }
            float b = (knockback.Base + knockback.Growth * value2.Pct) * (float)((gunKind != GunKind.Shotgun) ? 1 : num2) * num3;
            b = Mathf.Min(60f, b);
            if (gunKind == GunKind.Kusma && onGround.Contains(num))
            {
                b *= 0.5f;
            }
            Vector3 vector2 = new Vector3(vector.x, 0f, vector.z);
            if (vector2.sqrMagnitude < 0.01f)
            {
                FirstPersonController firstPersonController = Game.PlayerOf(from);
                FirstPersonController firstPersonController2 = Game.PlayerOf(num);
                if (firstPersonController != null && firstPersonController2 != null)
                {
                    vector2 = firstPersonController2.transform.position - firstPersonController.transform.position;
                }
                vector2.y = 0f;
            }
            if (vector2.sqrMagnitude < 0.0001f)
            {
                vector2 = Vector3.forward;
            }
            Vector3 vector3 = vector2.normalized * b * 0.9f + Vector3.up * ((b >= 2.5f) ? (b * 0.55f) : 0f);
            lastHit[num] = new KeyValuePair<ulong, float>(from, Time.time);
            CultureInfo invariantCulture = CultureInfo.InvariantCulture;
            Net.Send(from, "kn", num, b.ToString("0.##", invariantCulture));
            float num6 = ((gunKind == GunKind.Kusma) ? 6f : 0f);
            Net.Send(num, "kb", vector3.x.ToString("0.###", invariantCulture), vector3.y.ToString("0.###", invariantCulture), vector3.z.ToString("0.###", invariantCulture), value2.Pct.ToString("0.#", invariantCulture), num6.ToString("0.##", invariantCulture));
            if (boardDirtyAt < 0f || boardDirtyAt > Time.time + 0.15f)
            {
                boardDirtyAt = Time.time + 0.15f;
            }
        }

        // The host's launch reaches you: off you go.
        private void OnKnock(ulong from, string[] f)
        {
            if (!FromHost(from) || f.Length < 4 || !Mode.Smash || SmashDown)
            {
                return;
            }
            FirstPersonController localPlayer = Game.LocalPlayer;
            if (!(localPlayer == null))
            {
                Vector3 v = new Vector3(Float(f[0]), Float(f[1]), Float(f[2]));
                float num = ((f.Length > 4) ? Float(f[4]) : 0f);
                if (num > 0f)
                {
                    Knock.LaunchCapped(localPlayer, v, num);
                }
                else
                {
                    Knock.Launch(localPlayer, v, replace: false);
                }
                if (Board.TryGetValue(Net.Me, out var value))
                {
                    value.Pct = Float(f[3]);
                }
                lastKbAt = Time.time;
                if (hud != null)
                {
                    hud.BoardChanged();
                }
            }
        }

        // ---------------------------------------------------------- rockets

        private static readonly FieldInfo ProjPassed = AccessTools.Field(typeof(PredictedProjectile), "actualPassedTime");
        private static readonly FieldInfo ProjRoot = AccessTools.Field(typeof(PredictedProjectile), "_rootObject");
        private static readonly FieldInfo ProjGun = AccessTools.Field(typeof(PredictedProjectile), "_gun");
        private static readonly FieldInfo ProjRadius = AccessTools.Field(typeof(PredictedProjectile), "radius");
        private static readonly FieldInfo ProjMask = AccessTools.Field(typeof(PredictedProjectile), "playerLayer");
        private static readonly FieldInfo ProjGraph = AccessTools.Field(typeof(PredictedProjectile), "graph");
        private static readonly FieldInfo ProjAudio = AccessTools.Field(typeof(PredictedProjectile), "audio");

        // A smash rocket's flight, in place of the game's: no explosion, particles, splash or screenshake. It stops
        // on the first thing it touches. A direct hit knocks the player back, and your own rocket going off right by
        // you rocket jumps you, always the same, whatever your percent (and it adds none).
        public bool SmashProjectile(PredictedProjectile proj)
        {
            if (!SmashActive || proj == null || !proj.enabled)
            {
                return false;
            }
            Weapon weapon = proj.weapon;
            bool flag = weapon != null && gear.Holds(weapon);
            if (!flag && !InArenaSpace(proj.transform.position))
            {
                return false;
            }
            try
            {
                Vector3 position = proj.transform.position;
                if (flag)
                {
                    RevealWhenAway(proj, position);
                }
                if (((ProjPassed != null) ? ((float)ProjPassed.GetValue(proj)) : 1f) < 0.05f)
                {
                    return true;
                }
                GameObject root = ((ProjRoot != null) ? (ProjRoot.GetValue(proj) as GameObject) : null);
                GameObject gun = ((ProjGun != null) ? (ProjGun.GetValue(proj) as GameObject) : null);
                int layerMask = ((ProjMask != null) ? ((LayerMask)ProjMask.GetValue(proj)).value : (-1));
                float radius = Mathf.Max(0.2f, (ProjRadius != null) ? ((float)ProjRadius.GetValue(proj)) : 0.2f);
                bool flag2 = false;
                Collider[] array = Physics.OverlapSphere(position, Mathf.Max(0.12f, 0.2f), 2048, QueryTriggerInteraction.Collide);
                foreach (Collider collider in array)
                {
                    if (!Owned(collider, root, gun))
                    {
                        PlayerHealth componentInParent = collider.GetComponentInParent<PlayerHealth>();
                        if (componentInParent != null && Member(componentInParent) != 0L && LineOf(Member(componentInParent)).State == 0)
                        {
                            flag2 = true;
                            break;
                        }
                    }
                }
                if (!flag2)
                {
                    array = Physics.OverlapSphere(position, radius, layerMask, QueryTriggerInteraction.Ignore);
                    foreach (Collider collider2 in array)
                    {
                        if (!Owned(collider2, root, gun) && !(collider2.GetComponentInParent<PlayerHealth>() != null))
                        {
                            flag2 = true;
                            break;
                        }
                    }
                }
                if (!flag2)
                {
                    return true;
                }
                proj.enabled = false;
                GameObject gameObject = ((ProjGraph != null) ? (ProjGraph.GetValue(proj) as GameObject) : null);
                if (gameObject != null)
                {
                    gameObject.SetActive(value: false);
                }
                AudioSource audioSource = ((ProjAudio != null) ? (ProjAudio.GetValue(proj) as AudioSource) : null);
                if (audioSource != null)
                {
                    audioSource.volume = Gear.GunVolumeNow() * 0.17f;
                    audioSource.Play();
                }
                UnityEngine.Object.Destroy(proj.gameObject, 3f);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Smash rocket: " + ex.Message);
                return false;
            }
            return true;
        }

        // Your own rocket starts at your camera. Everything of it (the model, its smoke and trail, its light) is
        // switched off the moment it's made, before it's ever drawn, and back on once it's a couple of meters away
        // with its trail and smoke started over from there: up close it covered the screen for a frame, a white
        // flash with a ring in it.
        private readonly Dictionary<PredictedProjectile, KeyValuePair<List<Renderer>, List<Light>>> veiled = new Dictionary<PredictedProjectile, KeyValuePair<List<Renderer>, List<Light>>>();

        public void SmashRocketMade(PredictedProjectile proj, GameObject gun)
        {
            if (!SmashActive || proj == null || gun == null)
            {
                return;
            }
            Weapon component = gun.GetComponent<Weapon>();
            if (component == null || !gear.Holds(component))
            {
                return;
            }
            List<Renderer> list = new List<Renderer>();
            List<Light> list2 = new List<Light>();
            Renderer[] componentsInChildren = proj.GetComponentsInChildren<Renderer>(includeInactive: true);
            foreach (Renderer renderer in componentsInChildren)
            {
                if (!renderer.forceRenderingOff)
                {
                    renderer.forceRenderingOff = true;
                    list.Add(renderer);
                }
            }
            Light[] componentsInChildren2 = proj.GetComponentsInChildren<Light>(includeInactive: true);
            foreach (Light light in componentsInChildren2)
            {
                if (light.enabled)
                {
                    light.enabled = false;
                    list2.Add(light);
                }
            }
            foreach (PredictedProjectile item in new List<PredictedProjectile>(veiled.Keys))
            {
                if (item == null)
                {
                    veiled.Remove(item);
                }
            }
            veiled[proj] = new KeyValuePair<List<Renderer>, List<Light>>(list, list2);
            proj.transform.position -= proj.transform.forward * 1.1f;
        }

        private void RevealWhenAway(PredictedProjectile proj, Vector3 pos)
        {
            if (!veiled.TryGetValue(proj, out var value))
            {
                return;
            }
            FirstPersonController localPlayer = Game.LocalPlayer;
            Camera camera = ((localPlayer != null) ? localPlayer.playerCamera : null);
            float num = ((camera != null) ? (pos - camera.transform.position).sqrMagnitude : float.MaxValue);
            if (num < 1.44f)
            {
                return;
            }
            if (value.Key.Count > 0)
            {
                TrailRenderer[] componentsInChildren = proj.GetComponentsInChildren<TrailRenderer>(includeInactive: true);
                for (int i = 0; i < componentsInChildren.Length; i++)
                {
                    componentsInChildren[i].Clear();
                }
                ParticleSystem[] componentsInChildren2 = proj.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
                for (int i = 0; i < componentsInChildren2.Length; i++)
                {
                    componentsInChildren2[i].Clear(withChildren: true);
                }
                foreach (Renderer item in value.Key)
                {
                    if (item != null)
                    {
                        item.forceRenderingOff = false;
                    }
                }
                value.Key.Clear();
            }
            if (num < 6.25f)
            {
                return;
            }
            veiled.Remove(proj);
            foreach (Light item2 in value.Value)
            {
                if (item2 != null)
                {
                    item2.enabled = true;
                }
            }
        }

        // ---------------------------------------------------------- your rockets

        // Your rockets' hits are worked out here, from where and which way you fired, flying at the rocket's own
        // speed and checked with a sweep every frame so nothing is skipped. The rocket you see is the game's, it
        // just disappears when it touches something (SmashProjectile).
        private sealed class Rocket
        {
            public Vector3 Pos,Dir;
            public float Speed,Friction,Grav,GravRate,Age;
            public bool Drag,Falls;
        }

        private readonly List<Rocket> rockets = new List<Rocket>();
        private static readonly FieldInfo LauncherProjectile = AccessTools.Field(typeof(DualLauncher), "_projectile");
        private static readonly FieldInfo LauncherForce = AccessTools.Field(typeof(DualLauncher), "launchForce");
        private static readonly FieldInfo ProjRate = AccessTools.Field(typeof(PredictedProjectile), "MOVE_RATE");
        private static readonly FieldInfo ProjPhysics = AccessTools.Field(typeof(PredictedProjectile), "usePhysics");
        private static readonly FieldInfo ProjFriction = AccessTools.Field(typeof(PredictedProjectile), "friction");
        private static readonly FieldInfo ProjUseGravity = AccessTools.Field(typeof(PredictedProjectile), "useGravity");
        private static readonly FieldInfo ProjGravStart = AccessTools.Field(typeof(PredictedProjectile), "gravityStart");
        private static readonly FieldInfo ProjGravity = AccessTools.Field(typeof(PredictedProjectile), "gravity");

        private static T Get<T>(FieldInfo f, object o, T fallback)
        {
            try { return f != null && o != null ? (T)f.GetValue(o) : fallback; } catch { return fallback; }
        }

        // The rocket launcher in your hand just fired.
        public void SmashRocketFired(DualLauncher w, Vector3 from, Vector3 dir)
        {
            if (SmashActive && !(w == null) && gear.Holds(w) && GunTags.KindOf(w) == GunKind.Rocket && !SmashDown)
            {
                shots++;
                gunShots[3]++;
                PredictedProjectile o = Get<PredictedProjectile>(LauncherProjectile, w, null);
                Rocket rocket = new Rocket
                {
                    Pos = from,
                    Dir = ((dir.sqrMagnitude > 0.0001f) ? dir.normalized : Vector3.forward)
                };
                rocket.Drag = Get(ProjPhysics, o, fallback: false);
                rocket.Speed = (rocket.Drag ? Get(LauncherForce, w, 12f) : Get(ProjRate, o, 40f));
                if (rocket.Speed < 1f)
                {
                    rocket.Speed = 40f;
                }
                rocket.Friction = Get(ProjFriction, o, 0f);
                rocket.Falls = Get(ProjUseGravity, o, fallback: false);
                rocket.Grav = Get(ProjGravStart, o, 0f);
                rocket.GravRate = Get(ProjGravity, o, 0f);
                if (!speedLogged)
                {
                    speedLogged = true;
                    Plugin.Log.LogInfo("Smash rocket speed " + rocket.Speed.ToString("0.#") + " m/s");
                }
                if (!Fly(rocket, rocket.Dir * 1.1f))
                {
                    rockets.Add(rocket);
                }
            }
        }

        private static readonly RaycastHit[] sweep = new RaycastHit[32];

        private void TickRockets()
        {
            if (rockets.Count == 0)
            {
                return;
            }
            float deltaTime = Time.deltaTime;
            for (int num = rockets.Count - 1; num >= 0; num--)
            {
                Rocket rocket = rockets[num];
                rocket.Age += deltaTime;
                if (rocket.Age > 6f || Over)
                {
                    rockets.RemoveAt(num);
                }
                else
                {
                    if (rocket.Drag)
                    {
                        rocket.Speed = Mathf.Max(0f, rocket.Speed - rocket.Friction * deltaTime);
                    }
                    Vector3 step = rocket.Dir * rocket.Speed * deltaTime;
                    if (rocket.Falls)
                    {
                        rocket.Grav += rocket.GravRate * deltaTime;
                        step -= Vector3.up * rocket.Grav * deltaTime;
                    }
                    if (Fly(rocket, step))
                    {
                        rockets.RemoveAt(num);
                    }
                }
            }
        }

        private static bool Owned(Collider c, GameObject root, GameObject gun)
        {
            return (root != null && c.transform.IsChildOf(root.transform)) || (gun != null && c.transform.IsChildOf(gun.transform));
        }

        // the point of a standing body (feet to head, about 0.4m wide) closest to a spot
        private static Vector3 NearestOnBody(Vector3 feet, Vector3 at)
        {
            Vector3 a = feet + Vector3.up * 0.4f, b = feet + Vector3.up * 1.5f;
            Vector3 onLine = a + Vector3.Project(at - a, Vector3.up);
            if (onLine.y < a.y) onLine = a;
            if (onLine.y > b.y) onLine = b;
            Vector3 off = at - onLine;
            return off.magnitude <= 0.4f ? at : onLine + off.normalized * 0.4f;
        }

        // ---------------------------------------------------------- knockouts, respawns, the winner

        private void HostKnockedOut(ulong id)
        {
            if (Over || !Board.TryGetValue(id, out var value) || value.State != 0)
            {
                return;
            }
            value.Deaths++;
            value.Lives = Mathf.Max(0, value.Lives - 1);
            KeyValuePair<ulong, float> value2;
            ulong num = ((lastHit.TryGetValue(id, out value2) && Time.time - value2.Value < 8f) ? value2.Key : 0);
            if (num != 0L && num != id && Board.TryGetValue(num, out var value3))
            {
                value3.Kills++;
                if (lastGun.TryGetValue(id, out var value4) && value4 >= 0 && value4 < 4)
                {
                    value3.GunKos[value4]++;
                }
            }
            Feed((num != 0L && num != id) ? (FeedName(id, victim: true) + " was knocked out by " + FeedName(num, victim: false)) : (FeedName(id, victim: true) + " fell"));
            value.State = ((value.Lives > 0) ? 1 : 2);
            value.Pct = 0f;
            downUntil[id] = Time.time + 3f;
            lastHit.Remove(id);
            SendEveryone("down", id, num, value.Lives);
            SendBoard();
            CheckSmashWinner();
        }

        private void HostSmashTick()
        {
            if (Over) return;
            foreach (var id in roster.ToArray())
            {
                Line l;
                float until;
                if (!Board.TryGetValue(id, out l) || l.State != 1 || !downUntil.TryGetValue(id, out until) || Time.time < until) continue;
                l.State = 0;
                l.Pct = 0f;
                immuneUntil[id] = Time.time + Immunity;
                var ph = HealthOf(id);
                if (ph != null) ph.sync___set_value_health(SmashHealth, true);
                int at = FarSpawn(id), v = UnityEngine.Random.Range(0, 3);
                Net.Send(id, "spawn", at, 0, Immunity, v);
                SendEveryone("at", id, at, v);
                // everyone sees the spawn protection around them
                SendEveryone("shield", id, Immunity);
                SendBoard();
            }
        }

        public int AliveCount()
        {
            int n = 0;
            foreach (var id in roster) if (LineOf(id).Lives > 0) n++;
            return n;
        }

        private void CheckSmashWinner()
        {
            if (Over || !Mode.Smash) return;
            ulong last = 0;
            int alive = 0;
            var aliveTeams = new HashSet<int>();
            foreach (var id in roster) if (LineOf(id).Lives > 0) { alive++; last = id; aliveTeams.Add(TeamOf(id)); }
            if (TeamsOn)
            {
                // the last team with anyone left wins
                if (aliveTeams.Count <= 1) EndMatch(alive > 0 ? last : 0, aliveTeams.Count == 1 ? TeamOf(last) : 0);
                return;
            }
            if (alive <= 1) EndMatch(alive == 1 ? last : 0);
        }

        private void OnDown(ulong from, string[] f)
        {
            if (!FromHost(from) || f.Length < 3)
            {
                return;
            }
            ulong num = ULong(f[0]);
            ulong num2 = ULong(f[1]);
            int num3 = Int(f[2]);
            if (Board.TryGetValue(num, out var value))
            {
                value.State = ((num3 > 0) ? 1 : 2);
                value.Lives = num3;
                value.Pct = 0f;
            }
            CallDown(num, num2, num3);
            if (num == Net.Me)
            {
                localDown = true;
                FirstPersonController localPlayer = Game.LocalPlayer;
                if (localPlayer != null)
                {
                    GoWatch(localPlayer);
                }
                HideKits(now: true);
            }
            if (hud != null)
            {
                string text = ((num2 == 0L || num2 == num) ? null : ((num2 == Net.Me) ? "you" : ShownName(num2)));
                if (num == Net.Me)
                {
                    hud.Say((num3 > 0) ? (((text != null) ? ("knocked out by " + text) : "you fell") + ", back in 3") : "out of lives, you're spectating");
                }
                else if (num2 == Net.Me)
                {
                    hud.Say("you knocked out " + ShownName(num) + ((num3 > 0) ? "" : ", they're out"));
                }
                else
                {
                    hud.Say(ShownName(num) + ((text != null) ? (" knocked out by " + text) : " fell") + ((num3 > 0) ? "" : ", out"));
                }
                hud.BoardChanged();
            }
        }

        // The game's minimal hud, with your knockback percent in place of "health : 100", colored from white through
        // yellow, orange and red to dark red as it climbs. No ammo counter.
        private static void SmashHud(bool on, FirstPersonController p = null)
        {
            if (on)
            {
                HudLock.Force(p);
            }
            else
            {
                HudLock.Restore();
            }
        }

        // your percent at the bottom of the screen: "", "out" or "57%"
        public string PctText
        {
            get
            {
                var l = LineOf(Net.Me);
                return l.State == 2 ? "out" : SmashDown ? "" : Mathf.RoundToInt(l.Pct).ToString(CultureInfo.InvariantCulture) + "%";
            }
        }

        // white, yellow, orange, red, dark red as the percent climbs
        public static Color PctColor(float pct)
        {
            return Ramp(PctStops, PctAt, pct);
        }
    }

    // Launching your own player: the side to side part goes into the game's own knockback (it carries on in the
    // air and slows down on the ground), the upward part becomes your vertical speed, like a jump.
    internal static class Knock
    {
        private static readonly FieldInfo Impact = AccessTools.Field(typeof(CustomAddForce), "impact");

        public static void Launch(FirstPersonController p, Vector3 v, bool replace)
        {
            if (p == null) return;
            var force = p.customForceScript != null ? p.customForceScript : p.GetComponent<CustomAddForce>();
            if (force != null && Impact != null)
            {
                Vector3 cur = replace ? Vector3.zero : (Vector3)Impact.GetValue(force);
                cur.y = 0f;
                cur += new Vector3(v.x, 0f, v.z);
                Impact.SetValue(force, cur);
            }
            if (v.y > 0.3f)
            {
                // off the ground first, or the controller would pin it back down this frame
                var cc = p.characterController;
                if (cc != null && cc.enabled && cc.isGrounded) cc.Move(Vector3.up * 0.08f);
                var md = p.moveDirection;
                md.y = (replace ? 0f : Mathf.Max(md.y, 0f)) + v.y;
                p.moveDirection = md;
            }
        }


        private static CustomAddForce ForceOf(FirstPersonController p)
        {
            if (!(p.customForceScript != null))
            {
                return p.GetComponent<CustomAddForce>();
            }
            return p.customForceScript;
        }


        public static void Scale(FirstPersonController p, float keep)
        {
            CustomAddForce customAddForce = ((p != null) ? ForceOf(p) : null);
            if (!(customAddForce == null) && !(Impact == null))
            {
                Vector3 vector = (Vector3)Impact.GetValue(customAddForce);
                Impact.SetValue(customAddForce, new Vector3(vector.x * keep, vector.y, vector.z * keep));
            }
        }


        public static void Steer(FirstPersonController p, Vector3 wish, float degrees, float brake)
        {
            CustomAddForce customAddForce = ((p != null) ? ForceOf(p) : null);
            if (customAddForce == null || Impact == null)
            {
                return;
            }
            Vector3 vector = (Vector3)Impact.GetValue(customAddForce);
            Vector3 vector2 = new Vector3(vector.x, 0f, vector.z);
            float magnitude = vector2.magnitude;
            if (magnitude < 0.5f)
            {
                return;
            }
            float num = Vector3.Angle(vector2, wish);
            if (num > 150f)
            {
                vector2 *= Mathf.Max(0f, 1f - brake);
            }
            else if (num > 1f)
            {
                vector2 = Vector3.RotateTowards(vector2, wish * magnitude, Mathf.Min(num, degrees) * (MathF.PI / 180f), 0f);
                float num2 = Vector3.Dot(vector2, wish);
                if (num2 < 0f)
                {
                    vector2 -= wish * num2 * Mathf.Min(1f, brake);
                }
            }
            Impact.SetValue(customAddForce, new Vector3(vector2.x, vector.y, vector2.z));
        }


        public static void LaunchCapped(FirstPersonController p, Vector3 v, float cap)
        {
            CustomAddForce customAddForce = ((p != null) ? ForceOf(p) : null);
            Vector3 vector = new Vector3(v.x, 0f, v.z);
            if (customAddForce == null || Impact == null || vector.sqrMagnitude < 0.0001f)
            {
                Launch(p, v, replace: false);
                return;
            }
            Vector3 vector2 = (Vector3)Impact.GetValue(customAddForce);
            Vector3 normalized = vector.normalized;
            float num = Vector3.Dot(new Vector3(vector2.x, 0f, vector2.z), normalized);
            float num2 = Mathf.Min(vector.magnitude, Mathf.Max(0f, cap - num));
            Launch(p, normalized * num2 + Vector3.up * v.y, replace: false);
        }
    }
}
