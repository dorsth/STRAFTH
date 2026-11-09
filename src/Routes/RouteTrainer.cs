// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using FishNet;
using FishNet.Object;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Strafth.AimTrainer;

namespace Strafth.Routes
{
    // The route trainer: on a 2v2 cup map in explore mode, alone, it times how fast you get from a spawn to a weapon.
    // The map gets the cup's weapon swaps, every weapon goes back on its spawner, barrels and doors go back where they
    // were, and you start at the spawn after the aim trainer's countdown. The timer stops the moment you pick up the
    // route's weapon (any spawner's, or one spawner's for a route like "balcony ak"), but the time only counts once
    // you've held it for a second, alive (2.0.5): drop it, swap or die before then and it doesn't count. Anything else picked up on the way (a katana for wall jumps, a barrel) is
    // fine. Dying starts the route again. Your path is kept every 30 ms and posted with the time; ghosts of your best
    // and of other players' runs run beside you (Ghosts.cs).
    internal sealed class RouteTrainer : MonoBehaviour
    {
        public static RouteTrainer I;

        // the route picked (pool, map, spawn, weapon)
        public static string Pool = "2v2", Map, Weapon;
        public static int Spawn = -1;
        // a route picked in the menu while not on its map: started as soon as the map is ready
        public static bool PendingStart;
        // Set when a route is picked (or started with the restart key), cleared when you leave its map: going into
        // explore on that map later by yourself is just explore, not the route trainer again.
        private static bool armed;
        // a melee was made new on this map (picked up and respawned, or replaced): the next start opens the map again
        private static bool meleeRemade;
        private static string lastScene;
        private float pendingAt;

        private enum St { Idle, Countdown, Running, Done }
        private St st;
        private float countEnd, goAt, nextSample;
        private int lastTick;
        private Vector3 spawnPos;
        private readonly StringBuilder path = new StringBuilder();
        private readonly HashSet<int> held = new HashSet<int>();
        private string appliedFor;
        private int sceneHandle = int.MinValue;
        private bool wasDead, againOnSpawn;
        private int doneMs = -1;
        private bool donePb;
        // the route's weapon picked up, and when: the time, once it's been held for HoldFor
        private GameObject pickGo;
        private float pickT;
        public const float HoldFor = 1f;

        public static string Result;

        public static bool Running { get { return I != null && (I.st == St.Countdown || I.st == St.Running); } }

        // settings, route trainer
        public static BepInEx.Configuration.ConfigEntry<bool> TimerHud, KeysHud, SpeedHud, ShareTimes;
        public static BepInEx.Configuration.ConfigEntry<int> CountdownCfg;
        public static int CountdownSeconds { get { return Mathf.Clamp(CountdownCfg != null ? CountdownCfg.Value : 3, 0, 3); } }

        public static void BindConfig(BepInEx.Configuration.ConfigFile c)
        {
            TimerHud = c.Bind("Route trainer", "Timer hud", true, "Time, your best and the record at the top on a route.");
            KeysHud = c.Bind("Route trainer", "Keys hud", true, "The keys you press at the bottom on a route.");
            SpeedHud = c.Bind("Route trainer", "Speed hud", true, "Your speed at the bottom on a route.");
            ShareTimes = c.Bind("Route trainer", "Share times", true, "Post your route times to the route times on strafth.com, under your Steam name. Separate from sharing aim trainer scores.");
            Ghosts.BindConfig(c);
            CountdownCfg = c.Bind("Route trainer", "Countdown", 3, new BepInEx.Configuration.ConfigDescription("Seconds of countdown before a route starts, 1 to 3, or 0 to start right away.", new BepInEx.Configuration.AcceptableValueRange<int>(0, 3)));
        }

        private void Awake() { I = this; }

        // ---------------------------------------------------------- the map

        // On a cup map in explore mode, hosting, alone: the pool entry for it (the picked pool when it's in both).
        public static RoutePool.MapEntry Here(out string why)
        {
            why = null;
            if (Game.InMainMenu || !Game.InExploration) { why = "open the map first"; return null; }
            if (!InstanceFinder.IsServer) { why = "only the lobby host can time routes"; return null; }
            if (Game.OthersPresent) { why = "only works when you're alone in the lobby"; return null; }
            if (Trainer.Active || Duels.DuelSession.Active) { why = "leave the aim trainer or the duel first"; return null; }
            string scene = SceneManager.GetActiveScene().name;
            var e = Pool != null ? RoutePool.Find(Pool, scene) : null;
            if (e == null) e = RoutePool.ForScene(scene);
            if (e == null) why = "this map isn't in the tournament map pool";
            return e;
        }

        // The spawns of the pool's mode: 1v1 spawns for the 1v1 pool, the 4 player ones for 2v2 (1v1's when a map has none).
        public static SpawnPoint[] Spawns(string pool)
        {
            SpawnPoint[] list = null;
            try
            {
                if (pool == "2v2")
                {
                    var g4 = GameObject.FindGameObjectWithTag("Spawnpoints4Player");
                    if (g4 != null) list = g4.GetComponentsInChildren<SpawnPoint>(true);
                }
                if (list == null || list.Length == 0)
                {
                    var g = GameObject.FindGameObjectWithTag("Spawnpoints");
                    if (g != null) list = g.GetComponentsInChildren<SpawnPoint>(true);
                }
            }
            catch { }
            return list ?? new SpawnPoint[0];
        }

        // what the map's spawners hold, by the game's names (before the cup's swaps)
        public static List<string> SpawnerItems()
        {
            var list = new List<string>();
            foreach (var s in FindObjectsOfType<ItemSpawner>())
                if (s != null && s.itemToSpawn != null) list.Add(s.itemToSpawn.name);
            return list;
        }

        // The weapons on a map after the cup's swaps, by the game's names.
        public static List<string> Weapons(RoutePool.MapEntry e, IEnumerable<string> items)
        {
            var set = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in items)
            {
                string n = raw, to;
                if (e != null && e.Swaps.TryGetValue(n, out to)) n = to;
                if (!string.IsNullOrEmpty(n)) set.Add(n);
            }
            // where the map has a weapon on two spawners or more: a route to two of it, one in each hand, and on the maps
            // where it matters which one you go for, a route to each (Spots)
            var count = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in items)
            {
                string n = raw, to;
                if (e != null && e.Swaps.TryGetValue(n, out to)) n = to;
                if (string.IsNullOrEmpty(n)) continue;
                int c;
                count.TryGetValue(n, out c);
                count[n] = c + 1;
            }
            var list = new List<string>();
            foreach (string w in set)
            {
                // (a map with spots for the weapon has only those: on adobe 00 it's the balcony ak or the ground ak, not either)
                bool spots = false;
                if (e != null && count.TryGetValue(w, out int k) && k >= 2)
                    foreach (var sp in Spots) if (sp.Map == e.Map && sp.Weapon == w) { list.Add(w + "_" + sp.Name); spots = true; }
                if (!spots) list.Add(w);
            }
            foreach (string w in set) if (count.TryGetValue(w, out int k) && k >= 2) list.Add(w + TwoOf);
            return list;
        }

        // the names strafth.com uses (the map pool page)
        private static readonly Dictionary<string, string> GunNames = new Dictionary<string, string>
        {
            { "Gun", "pistol" }, { "AK-K", "ak" }, { "AR15", "ar" }, { "Mac10", "mac-10" }, { "SmithCarbine", "smith carbine" }, { "SawedOff", "sawed-off" },
            { "HandCanon", "hand canon" }, { "BeamLoad", "beam load" }, { "Impetus", "golden impetus" }, { "HandGrenade", "grenade" },
            { "GlandGrenade", "gland grenade" }, { "StunGrenade", "stun grenade" }, { "ProximityMine", "proximity mine" }, { "BigFattyBro", "big fatty bro" },
            { "DF_Torrent", "torrent" }, { "DualLauncher", "dual launcher" }, { "HK_G11", "g11" }, { "Yangtse", "yangtse" },
        };

        // for lists by name: by the weapon's own name, its plain route before its 2x and spawner ones
        public static string SortKey(string weapon) { return Pretty(Base(weapon)) + "\u0001" + (weapon == Base(weapon) ? "" : Pretty(weapon)); }

        public static string Pretty(string weapon)
        {
            if (string.IsNullOrEmpty(weapon)) return weapon;
            if (Need(weapon) > 1) return "2x " + Pretty(Base(weapon));
            var spot = SpotOf(weapon);
            if (spot != null) return spot.Name + " " + Pretty(Base(weapon));
            string n;
            if (GunNames.TryGetValue(weapon, out n)) return n;
            return RoutesPage.MapName(weapon);
        }

        private static readonly FieldInfo SpawnerItem = AccessTools.Field(typeof(Spawner), "ItemBehaviour");

        // the cup's swaps on this map (as the host), and every weapon, barrel and door back where it started
        private void Prepare(RoutePool.MapEntry e, bool swapsChanged)
        {
            try
            {
                var sm = SpawnerManager.Instance;
                if (sm != null && swapsChanged)
                {
                    sm.sync___set_value_randomiseWeapons(false, true);
                    sm.sync___set_value_swapGuns(e.Swaps.Count > 0, true);
                    sm.SyncRandomSettings(new Dictionary<string, string>(e.Swaps));
                }
            }
            catch (Exception ex) { Plugin.Log.LogWarning("Routes: couldn't set the cup's weapon swaps (" + ex.Message + ")"); }
            // every try: all weapons fresh from their spawners, like at the start of a round. A melee still on its
            // spawner stays, also the first time (setting the swaps as you come onto the map made the map's own melee
            // new, and only the map's own has no collision, so the light/heavy cancel works with it)
            ResetItems(all: true, keepMelee: true);
            Props.Reset();
        }

        // in your hands right now (the game's isTaken stays on once a weapon was ever picked up, so it can't tell)
        private static readonly HashSet<GameObject> inHands = new HashSet<GameObject>();
        private static void NoteHands()
        {
            inHands.Clear();
            try
            {
                var p = Game.LocalPlayer;
                var pk = p != null ? p.GetComponent<PlayerPickup>() : null;
                if (pk == null) return;
                var r = pk.sync___get_value_objInHand();
                var l = pk.sync___get_value_objInLeftHand();
                if (r != null) inHands.Add(r);
                if (l != null) inHands.Add(l);
            }
            catch { }
        }

        // A melee made while you're on the map doesn't act like the one the map loads with (dropped at your feet it
        // shoves you, the light/heavy cancel doesn't work), so a melee that's still on its spawner is kept, not made new.
        private static void ResetItems(bool all, bool keepMelee = true)
        {
            MeleeDump.All("before a reset");
            if (!InstanceFinder.IsServer || SpawnerItem == null) return;
            NoteHands();
            var keep = new HashSet<ItemBehaviour>();
            // the map's own melees: noted the first time, put back where they were every time after, never made new
            Melees.Note();
            var spawners = FindObjectsOfType<ItemSpawner>();
            foreach (var m in Melees.Back(inHands)) keep.Add(m);
            foreach (var s in spawners)
            {
                if (s == null) continue;
                var ib = SpawnerItem.GetValue(s) as ItemBehaviour;
                // a spawner whose melee is one of the map's own (back on it now, or still in your hands): that one is its
                // weapon again, and anything the spawner made in the meantime goes
                var own = Melees.Of(s);
                if (own != null)
                {
                    if (ib != null && ib != own && !inHands.Contains(ib.gameObject)) { Plugin.Log.LogInfo("Melee: removed " + ib.name + " #" + ib.GetInstanceID() + " (a new one on " + s.name + ")"); Remove(ib); }
                    SpawnerItem.SetValue(s, own);
                    keep.Add(own);
                    continue;
                }
                // still sitting on its spawner: stays (unless the swaps changed)
                bool held = ib != null && inHands.Contains(ib.gameObject);
                // (a weapon floats above its pad and bobs half a metre: within two metres counts as on it)
                bool onSpawner = ib != null && !held && !ib.isTaken && ib.rootObject == null && (ib.transform.position - s.transform.position).sqrMagnitude < 4f;
                if (ib != null && ib.GetComponent<MeleeWeapon>() != null) Plugin.Log.LogInfo("Melee: reset " + s.name + " has " + ib.name + " #" + ib.GetInstanceID() + ", " + (ib.transform.position - s.transform.position).magnitude.ToString("0.00") + " m away, held " + held + ", taken " + ib.isTaken + ", kept " + (onSpawner && (!all || keepMelee)));
                if (onSpawner && (!all || (keepMelee && ib.GetComponent<MeleeWeapon>() != null))) { keep.Add(ib); continue; }
                if (ib != null && !held) Remove(ib);
                SpawnerItem.SetValue(s, null);
                try { s.Spawn(); } catch (Exception ex) { Plugin.Log.LogInfo("Routes: a spawner didn't spawn (" + ex.Message + ")"); }
                var nb = SpawnerItem.GetValue(s) as ItemBehaviour;
                if (nb != null) keep.Add(nb);
                if (nb != null && nb.GetComponent<MeleeWeapon>() != null) Plugin.I.StartCoroutine(LikeMapLoad(nb));
            }
            // every other weapon lying around goes (dropped on an earlier try, anywhere on the map), so the only weapons
            // are the ones on their spawners (only spawned ones, not the map's own props)
            foreach (var ib in FindObjectsOfType<ItemBehaviour>())
            {
                if (ib == null || keep.Contains(ib) || inHands.Contains(ib.gameObject) || Melees.IsOwn(ib) || !ib.name.Contains("(Clone)")) continue;
                if (ib.GetComponent<MeleeWeapon>() != null) Plugin.Log.LogInfo("Melee: removed " + ib.name + " #" + ib.GetInstanceID());
                Remove(ib);
            }
        }

        // A melee made while you're on the map has its animation set up the moment it's made, before the weapon has set
        // itself up; one made as the map loads gets it later, after. Only that late one acts right (no shove when it's
        // dropped at your feet, the light/heavy cancel works), so a melee made here has its animation set up again once
        // the weapon has set itself up, the way it is on a fresh map.
        private static System.Collections.IEnumerator LikeMapLoad(ItemBehaviour ib)
        {
            yield return null; yield return null; yield return null;
            if (ib == null || ib.rootObject != null) yield break;
            try { foreach (var an in ib.GetComponentsInChildren<Animator>(true)) { an.Rebind(); an.Update(0f); } }
            catch (Exception ex) { Plugin.Log.LogInfo("Routes: melee setup " + ex.Message); }
        }

        private static void Remove(ItemBehaviour ib)
        {
            try
            {
                var no = ib.GetComponent<NetworkObject>();
                if (no != null && no.IsSpawned) InstanceFinder.ServerManager.Despawn(no.gameObject);
                else Destroy(ib.gameObject);
            }
            catch { }
        }

        // ---------------------------------------------------------- a run

        // Picked in the menu: straight into the route, opening its map first when you're not on it.
        public static void Go(RoutePool.Route r)
        {
            Pool = r.Pool; Map = r.Map; Spawn = r.Spawn; Weapon = r.Weapon;
            armed = true;
            if (OpenMap(r.Map, start: true) && I != null && OnRouteMap()) I.StartRun();
        }

        // On the map already: true. Otherwise opens it (from the main menu, or straight from another explore map).
        public static bool OpenMap(string map, bool start)
        {
            if (Shell.IsOpen) Shell.I.Close(byUser: false);
            if (!Game.InMainMenu && Game.InExploration && SceneManager.GetActiveScene().name == map) return true;
            string why;
            if (Game.InMainMenu)
            {
                if (!Game.CanEnterExplore(out why)) { Game.Notify(why); return false; }
                if (!Game.EnterExplore(map)) return false;
            }
            else if (Game.InExploration && InstanceFinder.IsServer && !Duels.DuelSession.Active && !Trainer.Active)
            {
                if (!Game.SwitchExplore(map)) return false;
            }
            else { Game.Notify("go back to the main menu to start a route"); return false; }
            PendingStart = start;
            if (I != null) I.pendingAt = Time.realtimeSinceStartup;
            return false;
        }

        public void StartRun()
        {
            string why;
            var e = Here(out why);
            if (e == null) { Game.Notify(why); return; }
            if (Map != e.Map) { Pool = e.Pool; Map = e.Map; }
            armed = true;
            // a melee was made new since the map opened: the map is opened again, so every melee is the map's own
            // (only that one has no collision and lets you cancel with it), and the route starts once it's there
            meleeRemade = false;
            var p = Game.LocalPlayer;
            if (p == null) { againOnSpawn = true; return; }
            var spawns = Spawns(Pool);
            if (Spawn < 0 || Spawn >= spawns.Length || string.IsNullOrEmpty(Weapon)) { Game.Notify("pick a route in the menu first"); return; }
            if (Shell.IsOpen) Shell.I.Close(byUser: false);
            Gear.DropHeld(p);
            // the map is set back a moment later, once the drop went through (else the weapon still counts as held)
            prepareAt = Time.realtimeSinceStartup + 0.15f;
            prepareSwaps = appliedFor != e.Pool + "|" + e.Map;
            dropTries = 0;
            appliedFor = e.Pool + "|" + e.Map;
            var sp = spawns[Spawn].transform;
            spawnPos = sp.position;
            Gear.Teleport(p, spawnPos, sp.eulerAngles.y);
            Hold(p, spawnPos);
            held.Clear();
            gotItems.Clear();
            path.Length = 0;
            lastMs = -1;
            pickGo = null;
            Result = null;
            doneMs = -1;
            Ghosts.Ready(Pool, Map, Spawn, Weapon, p);
            againOnSpawn = false;
            st = St.Countdown;
            countEnd = -1f;
            lastTick = -1;
            ShowHud(true);
        }

        // Through the countdown your keys do nothing (you can still look around), the way a round starts in the game:
        // everywhere the game asks whether you can move (walking, jumping, picking up, shooting) it hears "no" until
        // the go, and crouching and sliding are held off too. (The game reads that straight from its field, so the
        // places that read it are pointed at Frozen instead.)
        private static readonly FieldInfo CanMoveField = AccessTools.Field(typeof(FirstPersonController), "canMove");
        private static readonly MethodInfo CanMoveGet = AccessTools.Method(typeof(FirstPersonController), "sync___get_value_canMove");

        public static void PatchCountdown()
        {
            Patcher.Post(typeof(ItemSpawner), "Spawn", typeof(RouteTrainer), nameof(SpawnedLog));
            // (the client side takes a new object on in this one; NetworkObject.Initialize itself is inlined)
            var cache = AccessTools.TypeByName("FishNet.Managing.Client.ClientObjectCache");
            MethodInfo process = null;
            if (cache != null) foreach (var m in AccessTools.GetDeclaredMethods(cache)) if (m.Name.Contains("ProcessObject")) process = m;
            if (process != null) Patcher.Patch(process, typeof(RouteTrainer), nameof(MeleeClientSpawn), null);
            else Plugin.Log.LogWarning("Routes: no ClientObjectCache.ProcessObject, melees made later keep their collision");
            var tr = new HarmonyMethod(AccessTools.Method(typeof(RouteTrainer), nameof(CanMoveTranspiler)));
            var targets = new List<MethodBase>();
            // (not the player's own Update: it keeps running so a crouch stands back up and the camera follows; the
            // keys themselves are off, see LockKeys)
            foreach (var n in new[] { "HandleInteraction", "PlayerGrab" }) targets.Add(AccessTools.Method(typeof(PlayerPickup), n));
            foreach (var t in typeof(Weapon).Assembly.GetTypes())
            {
                if (!typeof(Weapon).IsAssignableFrom(t) && t.Name != "WeaponHandSpawner") continue;
                var f = AccessTools.DeclaredMethod(t, "Fire", Type.EmptyTypes);
                if (f != null) targets.Add(f);
            }
            foreach (var m in targets)
            {
                if (m == null) continue;
                try { Plugin.Harmony.Patch(m, null, null, tr); }
                catch (Exception ex) { Plugin.Log.LogWarning("Countdown lock: " + m.DeclaringType?.Name + "." + m.Name + " " + ex.Message); }
            }
            foreach (var n in new[] { "SetCrouch", "Slide" }) Patcher.Pre(typeof(FirstPersonController), n, typeof(RouteTrainer), nameof(NoCrouchPrefix));
        }

        // What makes a map's own melee act right (no collision, the light/heavy cancel works): you're the host, and it
        // was made while the map loaded, so your own game (the "client" side of the host) never set it up as a networked
        // object; only the server side did. One made later gets set up on your side too, and that's the one with the
        // collision. So on a route trainer map, a melee made later skips that client side set up as well, the same as
        // the map's own. (The comparison of both, field by field, showed nothing else different.)
        private static FieldInfo cachedNob, cachedId;
        private static bool MeleeClientSpawn(object cnob, bool spawn)
        {
            try
            {
                if (!spawn || cnob == null || !OnRouteMap() || !InstanceFinder.IsServer) return true;
                if (cachedNob == null) cachedNob = AccessTools.Field(cnob.GetType(), "NetworkObject");
                var nob = cachedNob != null ? cachedNob.GetValue(cnob) as FishNet.Object.NetworkObject : null;
                // (as the host the object is the server's own, found by its id)
                if (nob == null)
                {
                    if (cachedId == null) cachedId = AccessTools.Field(cnob.GetType(), "ObjectId");
                    int id = cachedId != null ? (int)cachedId.GetValue(cnob) : -1;
                    if (id >= 0) InstanceFinder.ServerManager.Objects.Spawned.TryGetValue(id, out nob);
                }
                if (nob == null || nob.GetComponent<MeleeWeapon>() == null) return true;
                Plugin.Log.LogInfo("Melee: " + nob.name + " #" + nob.GetInstanceID() + " not set up on the client side, like the map's own");
                return false;
            }
            catch (Exception ex) { Plugin.Log.LogInfo("Melee: client spawn " + ex.Message); return true; }
        }

        // (for finding what happens to a melee: every melee a spawner makes, with where it came from)
        private static void SpawnedLog(ItemSpawner __instance)
        {
            try
            {
                var ib = SpawnerItem != null ? SpawnerItem.GetValue(__instance) as ItemBehaviour : null;
                if (ib == null || ib.GetComponent<MeleeWeapon>() == null) return;
                // a melee made after the map was set up never acts like the map's own: the next start reloads the map
                if (I != null && I.appliedFor != null) meleeRemade = true;
                Plugin.Log.LogInfo("Melee: " + __instance.name + " made " + ib.name + " #" + ib.GetInstanceID() + " (frame " + Time.frameCount + ", scene " + SceneName + ", route trainer " + (I != null ? I.st.ToString() : "-") + ")\n" + Environment.StackTrace);
            }
            catch { }
        }

        private static IEnumerable<CodeInstruction> CanMoveTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var frozen = AccessTools.Method(typeof(RouteTrainer), nameof(Frozen));
            foreach (var ci in instructions)
            {
                if ((CanMoveField != null && ci.LoadsField(CanMoveField)) || (CanMoveGet != null && ci.Calls(CanMoveGet)))
                {
                    ci.opcode = OpCodes.Call; ci.operand = frozen;
                }
                yield return ci;
            }
        }

        // Through the countdown the keys themselves are off (moving, jumping, sprinting, crouching and sliding, leaning,
        // picking up and dropping), on again on the go: what you hold then counts right away. Looking around stays on.
        private static readonly string[] PlayerKeys = { "move", "jump", "run", "crouch", "moveUp", "leanLeft", "leanRight" };
        private static readonly string[] PickupKeys = { "interact", "drop", "change" };
        private static readonly List<UnityEngine.InputSystem.InputAction> keysOff = new List<UnityEngine.InputSystem.InputAction>();

        private static void LockKeys(FirstPersonController p)
        {
            if (p == null)
            {
                if (keysOff.Count == 0) return;
                foreach (var a in keysOff) try { if (a != null && !a.enabled) a.Enable(); } catch { }
                keysOff.Clear();
                return;
            }
            // every frame while it counts: the game turns its keys back on now and then (a menu closing)
            try
            {
                Off(p, PlayerKeys);
                var pick = p.GetComponentInChildren<PlayerPickup>(true);
                if (pick != null) Off(pick, PickupKeys);
            }
            catch (Exception ex) { Plugin.Log.LogInfo("Routes: keys " + ex.Message); }
        }

        private static readonly Dictionary<string, FieldInfo> keyFields = new Dictionary<string, FieldInfo>();
        private static void Off(object owner, string[] names)
        {
            foreach (var n in names)
            {
                string k = owner.GetType().Name + "." + n;
                if (!keyFields.TryGetValue(k, out var f)) keyFields[k] = f = AccessTools.Field(owner.GetType(), n);
                var a = f != null ? f.GetValue(owner) as UnityEngine.InputSystem.InputAction : null;
                if (a == null || !a.enabled) continue;
                a.Disable();
                if (!keysOff.Contains(a)) keysOff.Add(a);
            }
        }

        private void OnDisable() { LockKeys(null); }

        private static bool Locked(FirstPersonController p)
        {
            return I != null && I.st == St.Countdown && p != null && p.IsOwner;
        }

        // the player's "can move", or false for you through the countdown (looking around stays on, like a round start)
        private static bool Frozen(FirstPersonController p)
        {
            bool can = p != null && p.canMove;
            if (can && Locked(p)) { p.startOfRound = true; return false; }
            return can;
        }

        // crouching and sliding: off through the countdown (letting go still counts, so nothing stays held)
        private static bool NoCrouchPrefix(FirstPersonController __instance, UnityEngine.InputSystem.InputAction.CallbackContext ctx)
        {
            return ctx.canceled || !Locked(__instance);
        }

        public void Stop()
        {
            st = St.Idle;
            Ghosts.Clear();
            ShowHud(Map != null && OnRouteMap());
        }

        public static bool OnMapNow { get { return OnRouteMap(); } }

        // the open scene's name, read again only when the scene changes (its name is a new string each time it's asked)
        private static int nameHandle = int.MinValue;
        private static string sceneName;
        public static string SceneName
        {
            get
            {
                var sc = SceneManager.GetActiveScene();
                if (sc.handle != nameHandle) { nameHandle = sc.handle; sceneName = sc.name; }
                return sceneName;
            }
        }

        // on the route's map, and not in the aim trainer, a duel or the STRAFTH box there (those open on the same map)
        private static bool OnRouteMap()
        {
            return armed && Map != null && !Game.InMainMenu && Game.InExploration && SceneName == Map && !ModeLocks.InStrafth;
        }

        private static bool Dead(FirstPersonController p)
        {
            if (p == null) return true;
            try { var h = p.GetComponent<PlayerHealth>(); return h != null && h.sync___get_value_isKilled(); }
            catch { return false; }
        }

        private void Update()
        {
            var s = SceneManager.GetActiveScene();
            if (s.handle != sceneHandle)
            {
                sceneHandle = s.handle;
                // left the route's map (to the main menu or anywhere else): not the route trainer anymore
                if (lastScene != null && lastScene == Map && s.name != Map) armed = false;
                meleeRemade = false;
                lastScene = s.name;
                st = St.Idle;
                appliedFor = null;
                againOnSpawn = false;
                ShowHud(false);
            }
            if (PendingStart && Time.realtimeSinceStartup - pendingAt > 90f) PendingStart = false;
            var p = Game.LocalPlayer;
            if (!OnRouteMap())
            {
                if (hudCanvas != null && hudCanvas.gameObject.activeSelf) ShowHud(false);
                GameHud.Restore();
                // left for the aim trainer or a duel: the run ends there
                if (st != St.Idle) { st = St.Idle; againOnSpawn = false; }
                Ghosts.Clear();
                return;
            }
            if (p != null) GameHud.Apply(p);
            // back from the aim trainer or a duel on this map: the route hud again
            if (appliedFor != null && (hudCanvas == null || !hudCanvas.gameObject.activeSelf)) ShowHud(true);
            // the cup's weapons as soon as you're on the map, before the first run
            if (appliedFor == null && p != null && InstanceFinder.IsServer && !Game.OthersPresent)
            {
                string why;
                var e = Here(out why);
                if (e != null)
                {
                    Props.Snapshot();
                    RouteMaps.Record(SceneName, Spawns("2v2").Length, Spawns("1v1").Length, SpawnerItems());
                    Prepare(e, true);
                    appliedFor = e.Pool + "|" + e.Map;
                    ShowHud(true);
                }
            }
            // picked in the menu before the map was open: go once it's set up
            if (PendingStart && appliedFor != null && p != null && !Cover.Up && st == St.Idle)
            {
                PendingStart = false;
                StartRun();
                return;
            }
            // dying starts the route again, once you're back
            bool dead = Dead(p);
            if (dead && !wasDead && Spawn >= 0 && Weapon != null && st != St.Idle) { againOnSpawn = true; st = St.Idle; }
            wasDead = dead;
            if (dead) { Ghosts.Clear(); UpdateHud(); return; }
            if (againOnSpawn) { StartRun(); return; }
            if (!Game.Typing && !Shell.IsOpen && Shell.KeyDown(Cfg.RestartKey.Value.MainKey) && Spawn >= 0 && Weapon != null) { StartRun(); return; }
            if (st == St.Countdown) Countdown(p);
            else if (st == St.Running) Run(p);
            // the time trained counts route runs too
            AimTrainer.Trained.Tick(st == St.Countdown || st == St.Running);
            // the ghosts: from the go, on the run's clock (and a moment past their end); not through the countdown, where
            // they'd stand right where you are
            Ghosts.Frame(st == St.Running || st == St.Done, Time.realtimeSinceStartup - goAt);
            UpdateHud();
        }

        private float prepareAt = -1f;
        private bool prepareSwaps;
        private int dropTries;

        private void Countdown(FirstPersonController p)
        {
            // held at the spawn (you can look around)
            Hold(p, spawnPos);
            if (prepareAt > 0f)
            {
                if (Time.realtimeSinceStartup < prepareAt) return;
                prepareAt = -1f;
                string why;
                var e = Here(out why);
                if (e != null) Prepare(e, prepareSwaps);
                // anything still in your hands now (a drop that didn't go through) goes too
                NoteHands();
                if (inHands.Count > 0 && dropTries++ < 5) { Gear.DropHeld(p); prepareAt = Time.realtimeSinceStartup + 0.15f; return; }
            }
            // like the aim trainer: the count starts once a loading screen is gone
            if (Cover.Up) return;
            if (countEnd < 0f) { countEnd = Time.realtimeSinceStartup + CountdownSeconds; lastTick = CountdownSeconds + 1; }
            float left = countEnd - Time.realtimeSinceStartup;
            int n = Mathf.CeilToInt(left);
            if (n >= 1 && n < lastTick) { lastTick = n; try { Sounds.Tick(); } catch { } }
            if (left > 0f) return;
            try { Sounds.Go(); } catch { }
            st = St.Running;
            goAt = Time.realtimeSinceStartup;
            // every weapon made new on the go, the way a round starts: each one is its spawner's first, turning from the
            // same pose every try whatever the countdown was (a melee still on its spawner stays as it is)
            ResetItems(all: true, keepMelee: true);
            nextSample = 0f;
            Sample(p, 0f);
            RouteCheck.Begin(p);
            NoteRouteItems();
            RoutePost.AskTicket();
            // what's in your hands when it starts doesn't count as picked up
            Held(p, null);
        }

        // Through the countdown the weapons on their spawners stand still in the pose a spawner gives them (their own
        // script, which turns and bobs them, held off). On the go they're all made new anyway.
        private static readonly FieldInfo BobTween = AccessTools.Field(typeof(ItemBehaviour), "groundMov");
        private static readonly Dictionary<ItemBehaviour, Vector3> stillAt = new Dictionary<ItemBehaviour, Vector3>();
        private void LateUpdate()
        {
            LockKeys(st == St.Countdown && OnRouteMap() ? Game.LocalPlayer : null);
            if (OnRouteMap()) MeleeDump.Tick();
            if (st != St.Countdown || prepareAt >= 0f || SpawnerItem == null) { if (stillAt.Count > 0) stillAt.Clear(); return; }
            try
            {
                foreach (var s in FindObjectsOfType<ItemSpawner>())
                {
                    var ib = s != null ? SpawnerItem.GetValue(s) as ItemBehaviour : null;
                    // still on its spawner (not taken, not in anyone's hands, near the pad: some sit under the
                    // spawner, some above it on their own)
                    if (ib == null || ib.isTaken || ib.rootObject != null || (ib.transform.position - s.transform.position).sqrMagnitude > 4f) continue;
                    // a melee is left alone: it's kept from try to try (not made new), and one held off like this
                    // stays off, so it wouldn't act like the map's own (the light/heavy cancel, no shove when dropped)
                    if (ib.GetComponent<MeleeWeapon>() != null) continue;
                    if (ib.enabled) ib.enabled = false;
                    // the up and down bob is a tween on the weapon: paused, and the weapon held where it was first seen
                    var t = ib.transform;
                    try
                    {
                        DG.Tweening.ShortcutExtensions.DOPause(t);
                        var bob = BobTween != null ? BobTween.GetValue(ib) as DG.Tweening.Tween : null;
                        if (bob != null && DG.Tweening.TweenExtensions.IsActive(bob)) DG.Tweening.TweenExtensions.Pause(bob);
                    }
                    catch { }
                    if (!stillAt.TryGetValue(ib, out var home)) stillAt[ib] = home = t.position;
                    t.position = home;
                    t.rotation = Quaternion.LookRotation(s.transform.right);
                }
            }
            catch (Exception ex) { Plugin.Log.LogInfo("Routes: still " + ex.Message); }
        }

        // Held at the spawn, standing on the floor: put just above it, then moved down onto it, so the start is from the
        // ground and not from a small drop (a spawn point can sit a little above the floor).
        private static readonly FieldInfo CrouchPress = AccessTools.Field(typeof(FirstPersonController), "crouchPress");
        private static readonly FieldInfo CrouchExit = AccessTools.Field(typeof(FirstPersonController), "crouchExit");
        private static readonly FieldInfo StandHeight = AccessTools.Field(typeof(FirstPersonController), "standHeight");

        // standing up straight away (a restart while crouched or sliding starts standing, not still crouched)
        private static void Stand(FirstPersonController p, CharacterController cc)
        {
            try
            {
                p.isCrouching = false;
                p.isSliding = false;
                CrouchPress?.SetValue(p, false);
                CrouchExit?.SetValue(p, false);
                if (cc != null && StandHeight != null)
                {
                    float h = (float)StandHeight.GetValue(p);
                    if (h > 0f && Mathf.Abs(cc.height - h) > 0.001f) { cc.height = h; cc.center = new Vector3(0f, h / 2f, 0f); }
                }
            }
            catch (Exception ex) { Plugin.Log.LogInfo("Routes: stand " + ex.Message); }
        }

        private static void Hold(FirstPersonController p, Vector3 at)
        {
            var cc = p.characterController != null ? p.characterController : p.GetComponent<CharacterController>();
            Stand(p, cc);
            bool was = cc != null && cc.enabled;
            if (cc != null) cc.enabled = false;
            p.transform.position = at + Vector3.up * 0.05f;
            p.moveDirection = Vector3.zero;
            if (cc != null)
            {
                cc.enabled = true;
                try { cc.Move(Vector3.down * 0.6f); } catch { }
                cc.enabled = was;
            }
        }

        private void Run(FirstPersonController p)
        {
            float t = Time.realtimeSinceStartup - goAt;
            if (t > 120f) { Result = "over two minutes, not timed"; Stop(); return; }
            RouteCheck.Frame(p);
            if (pickGo != null)
            {
                // holding the route's weapon: the time is the pickup, once it's been held long enough. The path stops at
                // the pickup (so it matches the time); what's walked while holding is kept aside, for if it's dropped
                if (!HoldingAll(p))
                {
                    // what was let go of can be picked up again and count
                    foreach (var g in gotItems) if (g == null || !InHands(p, g)) held.Remove(g != null ? g.GetInstanceID() : 0);
                    gotItems.RemoveAll(g => g == null || !InHands(p, g));
                    held.Remove(pickGo.GetInstanceID());
                    pickGo = null;
                    path.Append(holdPath);
                    holdPath.Length = 0;
                    Game.Notify(Need(Weapon) > 1 ? "hold both for a second" : "hold the weapon for a second");
                }
                // (alive the whole second: dying in it starts the route again, before this is reached)
                else if (t - pickT >= HoldFor && !Dead(p)) { RouteCheck.Held(t - pickT); Finish(p, pickT); return; }
                else { Tick(holdPath, p, t); return; }
            }
            Tick(path, p, t);
            GameObject got;
            if (Held(p, Base(Weapon), out got))
            {
                if (!gotItems.Contains(got)) gotItems.Add(got);
                gotItems.RemoveAll(g => g == null || !InHands(p, g));
                // the route's weapon in as many hands as it asks for (2x: one in each hand)
                if (gotItems.Count >= Need(Weapon)) { pickGo = got; pickT = t; holdPath.Length = 0; Sample(p, t); }
            }
        }

        // A route can ask for two of its weapon, one in each hand ("Glock_x2", shown as "2x glock"): it counts once
        // both are held, each off a spawner.
        public const string TwoOf = "_x2";
        // or one spawner of it, on the maps where it matters which ("AK-K_balcony", shown as "balcony ak"): the spawner
        // highest up for a high one, the lowest for a low one, so it's the same one from every spawn
        internal sealed class Spot { public string Map, Weapon, Name; public bool High; }
        private static readonly Spot[] Spots =
        {
            new Spot { Map = "Adobe_00", Weapon = "AK-K", Name = "balcony", High = true },
            new Spot { Map = "Adobe_00", Weapon = "AK-K", Name = "ground", High = false },
        };
        // the plain weapon on a map that has spots for it (adobe 00's ak): not a route there
        public static bool Split(string map, string weapon)
        {
            foreach (var sp in Spots) if (sp.Map == map && sp.Weapon == weapon) return true;
            return false;
        }
        private static Spot SpotOf(string weapon)
        {
            if (weapon == null) return null;
            foreach (var sp in Spots) if (weapon == sp.Weapon + "_" + sp.Name) return sp;
            return null;
        }
        public static string Base(string weapon)
        {
            if (weapon == null) return null;
            if (weapon.EndsWith(TwoOf, StringComparison.Ordinal)) return weapon.Substring(0, weapon.Length - TwoOf.Length);
            var sp = SpotOf(weapon);
            return sp != null ? sp.Weapon : weapon;
        }
        public static int Need(string weapon) { return weapon != null && weapon.EndsWith(TwoOf, StringComparison.Ordinal) ? 2 : 1; }
        // the route's weapons picked up this run, still to be held
        private readonly List<GameObject> gotItems = new List<GameObject>();
        private bool HoldingAll(FirstPersonController p)
        {
            if (Need(Weapon) <= 1) return InHands(p, pickGo);
            int n = 0;
            foreach (var g in gotItems) if (g != null && InHands(p, g)) n++;
            return n >= Need(Weapon);
        }

        private int lastMs = -1;


        private readonly StringBuilder holdPath = new StringBuilder();

        private void Sample(FirstPersonController p, float t) { Sample(path, p, t); }

        // a sample every SampleEvery, taken at the moment of the frame it falls in (so where you were and when match;
        // a long stall is filled in at the steps it skipped, so the path has no gap the site turns away)
        private const float SampleEvery = 0.03f;
        private void Tick(StringBuilder sb, FirstPersonController p, float t)
        {
            if (t < nextSample) return;
            while (t - nextSample > 0.2f) { Sample(sb, p, nextSample); nextSample += SampleEvery; }
            Sample(sb, p, t);
            nextSample = Mathf.Max(nextSample + SampleEvery, t + SampleEvery * 0.5f);
        }

        private void Sample(StringBuilder path, FirstPersonController p, float t)
        {
            int at = Mathf.RoundToInt(t * 1000f);
            if (at <= lastMs) return;
            lastMs = at;
            var v = p.transform.position;
            path.Append(at.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(Mathf.RoundToInt(v.x * 100f).ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(Mathf.RoundToInt(v.y * 100f).ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(Mathf.RoundToInt(v.z * 100f).ToString(CultureInfo.InvariantCulture));
            // the body's facing and animations, for the ghost (2.0.5 on)
            Ghosts.AppendState(path, p);
            path.Append(';');
        }

        // the route's weapon as it sits on the map's spawners when the run starts, with each spawner's spot: only one of
        // these stops the timer (a weapon spawned in some other way, by a mod or a command, doesn't count)
        private static readonly Dictionary<GameObject, Vector3> routeItems = new Dictionary<GameObject, Vector3>();
        private static void NoteRouteItems()
        {
            routeItems.Clear();
            if (SpawnerItem == null || string.IsNullOrEmpty(Weapon)) return;
            try
            {
                var found = new List<KeyValuePair<GameObject, Vector3>>();
                foreach (var s in FindObjectsOfType<ItemSpawner>())
                {
                    if (s == null) continue;
                    var ib = SpawnerItem.GetValue(s) as ItemBehaviour;
                    if (ib != null && BaseName(ib.name) == Base(Weapon)) found.Add(new KeyValuePair<GameObject, Vector3>(ib.gameObject, s.transform.position));
                }
                // one spawner's route: only that spawner's counts (the highest one, or the lowest)
                var spot = SpotOf(Weapon);
                if (spot != null && found.Count > 0)
                {
                    found.Sort((a, b) => a.Value.y.CompareTo(b.Value.y));
                    found = new List<KeyValuePair<GameObject, Vector3>> { spot.High ? found[found.Count - 1] : found[0] };
                }
                foreach (var f in found) routeItems[f.Key] = f.Value;
            }
            catch (Exception ex) { Plugin.Log.LogInfo("Routes: couldn't read the spawners (" + ex.Message + ")"); }
        }

        private bool Held(FirstPersonController p, string weapon) { GameObject g; return Held(p, weapon, out g); }

        private static bool InHands(FirstPersonController p, GameObject go)
        {
            try
            {
                var pk = p.GetComponent<PlayerPickup>();
                return pk != null && (pk.sync___get_value_objInHand() == go || pk.sync___get_value_objInLeftHand() == go);
            }
            catch { return false; }
        }

        // true when something new in your hands is the weapon (null: just takes note of what you hold)
        private bool Held(FirstPersonController p, string weapon, out GameObject got)
        {
            got = null;
            bool hit = false;
            try
            {
                var pk = p.GetComponent<PlayerPickup>();
                if (pk == null) return false;
                foreach (var go in new[] { pk.sync___get_value_objInHand(), pk.sync___get_value_objInLeftHand() })
                {
                    if (go == null || !held.Add(go.GetInstanceID())) continue;
                    if (weapon == null || BaseName(go.name) != weapon) continue;
                    Vector3 at;
                    if (routeItems.TryGetValue(go, out at)) { RouteCheck.Picked(at); hit = true; got = go; }
                    // the route's weapon, but not one off a spawner: doesn't count, and the log says so
                    else RouteCheck.NotFromSpawner();
                }
            }
            catch { }
            return hit;
        }

        private static string BaseName(string n)
        {
            int k = n.IndexOf("(Clone)", StringComparison.Ordinal);
            return (k >= 0 ? n.Substring(0, k) : n).Trim();
        }

        private void Finish(FirstPersonController p, float t)
        {
            Sample(p, t);
            st = St.Done;
            int ms = Mathf.RoundToInt(t * 1000f);
            int had = RouteRecords.Best(Pool, Map, Spawn, Weapon);
            bool pb = RouteRecords.Add(Pool, Map, Spawn, Weapon, ms);
            if (pb) Ghosts.SaveMine(Pool, Map, Spawn, Weapon, ms, path.ToString());
            doneMs = ms;
            donePb = pb;
            Result = pb ? (had > 0 ? "new best, " + Secs(had - ms) + " faster" : "first time") : "best " + Secs(had);
            // a new personal best: the aim trainer's sound (not on the first time, like there)
            if (pb && had > 0) { try { Sounds.Highscore(); } catch { } }
            RoutePost.Post(Pool, Map, Spawn, Weapon, ms, path.ToString(), RouteCheck.Finish(p));
        }

        public static string Secs(int ms) { return (ms / 1000f).ToString("0.00", CultureInfo.InvariantCulture) + "s"; }

        // ---------------------------------------------------------- hud, like the aim trainer's

        private Canvas hudCanvas;
        private GameObject hudPanel;
        private TextMeshProUGUI hudTime, hudBest, hudRecord, hudCount, hudLine;
        private int hudVer = -1, shownCount = int.MinValue, shownHund = int.MinValue, shownBest = int.MinValue, shownRec = int.MinValue;
        private string shownLine;
        private const float StatsH = 68f, CellW = 140f;

        private void ShowHud(bool on)
        {
            if (on && (hudCanvas == null || hudVer != UI.HudVersion)) BuildHud();
            if (hudCanvas != null) hudCanvas.gameObject.SetActive(on);
        }

        private void BuildHud()
        {
            if (hudCanvas != null) Destroy(hudCanvas.gameObject);
            using (Theme.Hud()) BuildHudIn();
            hudVer = UI.HudVersion;
            shownCount = shownHund = shownBest = shownRec = int.MinValue;
            shownLine = null;
        }

        private void BuildHudIn()
        {
            UI.Prepare();
            hudCanvas = UI.MakeCanvas("ST_RouteHud", 400);
            Destroy(hudCanvas.GetComponent<GraphicRaycaster>());
            var root = (RectTransform)hudCanvas.transform;
            var panel = UI.Glass(root, UI.HudGlassAlpha, edge: false);
            var prt = panel.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 1f);
            prt.pivot = new Vector2(0.5f, 1f);
            prt.anchoredPosition = new Vector2(0f, -18f);
            prt.sizeDelta = new Vector2(CellW * 3f, StatsH);
            hudPanel = panel.gameObject;
            hudTime = Cell(panel.transform, 0f, "time");
            hudBest = Cell(panel.transform, CellW, "your best");
            hudRecord = Cell(panel.transform, CellW * 2f, "record");

            hudLine = UI.Label(root, "", 20f, UI.Mix(0.75f), TextAlignmentOptions.Center);
            UI.Secondary(hudLine);
            var lrt = hudLine.rectTransform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 1f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.sizeDelta = new Vector2(800f, 32f);
            lrt.anchoredPosition = new Vector2(0f, -18f - StatsH - 12f);

            hudCount = UI.Label(root, "", 150f, UI.Txt, TextAlignmentOptions.Center);
            hudCount.enableWordWrapping = false;
            hudCount.richText = true;
            var crt = hudCount.rectTransform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(400f, 220f);
            crt.anchoredPosition = new Vector2(0f, 140f);

            // the second's hold of the weapon: a thin bar under the crosshair that fills up
            var track = UI.Panel(root, UI.Tint(0.22f), UI.RoundSmall);
            var trt = track.rectTransform;
            trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 0.5f);
            trt.sizeDelta = new Vector2(90f, 6f);
            trt.anchoredPosition = new Vector2(0f, -42f);
            hudHold = track.gameObject;
            var fill = UI.Panel(track.transform, UI.Txt, UI.RoundSmall);
            hudHoldFill = fill.rectTransform;
            hudHoldFill.anchorMin = Vector2.zero;
            hudHoldFill.anchorMax = new Vector2(0f, 1f);
            hudHoldFill.offsetMin = hudHoldFill.offsetMax = Vector2.zero;
            hudHold.SetActive(false);

            BuildKeys(root);
        }
        private GameObject hudHold;
        private RectTransform hudHoldFill;

        // ---- the keys you press, at the bottom: q w e, a s d, crouch and jump, solid squares that fill in the hud's text
        // color while held, and your speed as a plain number under them (the game's speedometer is hidden here). Read
        // from the game's own inputs (what it takes as forward, lean, crouch, jump), not from fixed keys.
        private const float KeyS = 50f, KeyGap = 4f, SpeedH = 34f;
        private Image[] keyBox;
        private GameObject keysRoot;
        private GameObject[] keyGroup;
        private bool keysShown = true;
        private TextMeshProUGUI[] keyText;
        private TextMeshProUGUI hudSpeed;
        private int shownKeys = -1, shownSpeed = int.MinValue;
        private readonly char[] speedChars = new char[12];
        // the hud's colors, kept when it's built (outside of building, UI's colors are the menu's)
        private Color keyTxt, keyOff, keyOn;

        private void BuildKeys(RectTransform root)
        {
            var box = UI.Node("keys", root);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0f);
            box.pivot = new Vector2(0.5f, 0f);
            float w = KeyS * 3f + KeyGap * 2f, keysH = KeyS * 3f + KeyGap * 2f;
            box.sizeDelta = new Vector2(w, keysH + SpeedH);
            box.anchoredPosition = new Vector2(0f, 20f);
            keysRoot = box.gameObject;
            keyTxt = UI.Txt;
            keyOff = UI.A(UI.Bg, 0.6f);
            // the word on a held key: black on a light fill, white on a dark one
            keyOn = (0.299f * keyTxt.r + 0.587f * keyTxt.g + 0.114f * keyTxt.b) > 0.5f ? Color.black : Color.white;
            keyBox = new Image[8];
            keyText = new TextMeshProUGUI[8];
            float step = KeyS + KeyGap, half = (w - KeyGap) / 2f;
            Key(box, 0, "Q", 0f, 0f, KeyS);
            Key(box, 1, "W", step, 0f, KeyS);
            Key(box, 2, "E", step * 2f, 0f, KeyS);
            Key(box, 3, "A", 0f, step, KeyS);
            Key(box, 4, "S", step, step, KeyS);
            Key(box, 5, "D", step * 2f, step, KeyS);
            Key(box, 6, "CROUCH", 0f, step * 2f, half);
            Key(box, 7, "JUMP", half + KeyGap, step * 2f, half);
            hudSpeed = UI.Label(box, "", 22f, UI.Txt, TextAlignmentOptions.Center);
            keyGroup = new GameObject[8];
            for (int k = 0; k < 8; k++) keyGroup[k] = keyBox[k].gameObject;
            UI.At(hudSpeed.rectTransform, 0f, keysH + 2f, w, SpeedH - 2f);
            shownKeys = -1;
            shownSpeed = int.MinValue;
        }

        private void Key(RectTransform parent, int i, string label, float x, float y, float w)
        {
            var img = UI.Panel(parent, keyOff);
            UI.At(img.rectTransform, x, y, w, KeyS);
            var t = UI.Label(img.transform, label, label.Length > 1 ? 15f : 20f, keyTxt, TextAlignmentOptions.Center);
            t.raycastTarget = false;
            UI.Fill(t.rectTransform);
            t.margin = Vector4.zero;
            keyBox[i] = img;
            keyText[i] = t;
        }

        private void UpdateKeys(FirstPersonController p)
        {
            if (keyBox == null) return;
            bool keys = KeysHud.Value, speed = SpeedHud.Value;
            if (keysRoot.activeSelf != (keys || speed)) keysRoot.SetActive(keys || speed);
            if (keys != keysShown) { keysShown = keys; foreach (var g in keyGroup) g.SetActive(keys); }
            if (hudSpeed.gameObject.activeSelf != speed) hudSpeed.gameObject.SetActive(speed);
            int bits = 0;
            try
            {
                if (p != null && p.move != null)
                {
                    var v = p.move.ReadValue<Vector2>();
                    if (p.leanLeft != null && p.leanLeft.IsPressed()) bits |= 1;
                    if (v.y > 0.1f) bits |= 2;
                    if (p.leanRight != null && p.leanRight.IsPressed()) bits |= 4;
                    if (v.x < -0.1f) bits |= 8;
                    if (v.y < -0.1f) bits |= 16;
                    if (v.x > 0.1f) bits |= 32;
                    if (p.crouch != null && p.crouch.IsPressed()) bits |= 64;
                    if (p.jump != null && p.jump.IsPressed()) bits |= 128;
                }
            }
            catch { }
            // the speed the game works out (what its speedometer shows), to two decimals, written without a new string
            if (hudSpeed != null)
            {
                int hund = p != null ? Mathf.RoundToInt(p.playerSpeed * 100f) : 0;
                if (hund != shownSpeed) { shownSpeed = hund; hudSpeed.SetCharArray(speedChars, 0, Hundredths(hund, speedChars)); }
            }
            if (bits == shownKeys) return;
            shownKeys = bits;
            for (int i = 0; i < 8; i++)
            {
                bool on = (bits & (1 << i)) != 0;
                keyBox[i].color = on ? keyTxt : keyOff;
                keyText[i].color = on ? keyOn : keyTxt;
            }
        }

        // 1234 as "12.34" into the buffer; returns its length
        private static int Hundredths(int hund, char[] buf)
        {
            if (hund < 0) hund = 0;
            int whole = hund / 100, frac = hund % 100, n = 0;
            if (whole == 0) buf[n++] = '0';
            else
            {
                int start = n;
                while (whole > 0 && n < buf.Length - 3) { buf[n++] = (char)('0' + whole % 10); whole /= 10; }
                System.Array.Reverse(buf, start, n - start);
            }
            buf[n++] = '.';
            buf[n++] = (char)('0' + frac / 10);
            buf[n++] = (char)('0' + frac % 10);
            return n;
        }

        private TextMeshProUGUI Cell(Transform parent, float x, string caption)
        {
            var c = UI.Label(parent, caption, 13f, UI.Dim, TextAlignmentOptions.Center);
            UI.At(c.rectTransform, x, 6f, CellW, 18f);
            var v = UI.Label(parent, "", 30f, UI.Txt, TextAlignmentOptions.Center);
            v.richText = true;
            UI.At(v.rectTransform, x, 22f, CellW, 40f);
            if (x > 0f) UI.At(UI.Panel(parent, UI.Tint(0.2f)).rectTransform, x, 12f, 1f, StatsH - 24f);
            return v;
        }

        // every digit as wide as the others (the dot keeps its own width), so a centred time that's counting doesn't shake
        private static string Hund(int hund)
        {
            if (hund < 0) return "-";
            return "<mspace=0.6em>" + (hund / 100).ToString(CultureInfo.InvariantCulture) + "</mspace>.<mspace=0.6em>" + (hund % 100).ToString("00", CultureInfo.InvariantCulture) + "</mspace>";
        }

        // the words and stats change rarely: worked out again only when something they show changed, or every quarter
        // second for the record (nothing is made new each frame)
        private St shownSt;
        private string shownResult, shownPost, shownWeapon;
        private int shownSpawn = int.MinValue;
        private float statsAt;

        private void UpdateHud()
        {
            if (hudCanvas == null || !hudCanvas.gameObject.activeSelf) return;
            bool changed = st != shownSt || !ReferenceEquals(Result, shownResult) || !ReferenceEquals(RoutePost.Line, shownPost) || Spawn != shownSpawn || !ReferenceEquals(Weapon, shownWeapon);
            if (changed) { shownSt = st; shownResult = Result; shownPost = RoutePost.Line; shownSpawn = Spawn; shownWeapon = Weapon; }
            if (hudVer != UI.HudVersion) { BuildHud(); hudCanvas.gameObject.SetActive(true); }
            UpdateKeys(Game.LocalPlayer);
            float now = Time.realtimeSinceStartup;
            // holding the route's weapon: how much of the second is done
            bool holding = st == St.Running && pickGo != null;
            if (hudHold != null)
            {
                if (hudHold.activeSelf != holding) hudHold.SetActive(holding);
                if (holding) hudHoldFill.anchorMax = new Vector2(Mathf.Clamp01((now - goAt - pickT) / HoldFor), 1f);
            }
            bool counting = st == St.Countdown && countEnd > 0f && countEnd > now;
            hudCount.gameObject.SetActive(counting);
            if (counting)
            {
                // the seconds big, the hundredths after them smaller ("2.47"), every digit as wide as the others so the
                // number stays put while it counts down (a "1" is narrower than a "2", which shook the centred text)
                int n = CountText.Units(countEnd - now);
                if (n != shownCount) { shownCount = n; hudCount.text = CountText.Of(n); }
            }
            bool route = Spawn >= 0 && Weapon != null;
            bool timer = route && TimerHud.Value;
            if (hudPanel.activeSelf != timer) hudPanel.SetActive(timer);
            if (hudLine.gameObject.activeSelf != TimerHud.Value) hudLine.gameObject.SetActive(TimerHud.Value);
            if (route)
            {
                int hund = st == St.Running ? Mathf.FloorToInt((pickGo != null ? pickT : now - goAt) * 100f) : st == St.Done && doneMs >= 0 ? doneMs / 10 : 0;
                if (hund != shownHund) { shownHund = hund; hudTime.text = Hund(hund); }
            }
            if (route && (changed || Time.realtimeSinceStartup >= statsAt))
            {
                statsAt = Time.realtimeSinceStartup + 0.25f;
                int best = RouteRecords.Best(Pool, Map, Spawn, Weapon);
                if (best != shownBest) { shownBest = best; hudBest.text = Hund(best < 0 ? -1 : best / 10); }
                int rec = -1;
                var recs = RouteBoards.GetMap(Pool, Map);
                foreach (var r in recs.Records) if (r.Spawn == Spawn && r.Weapon == Weapon) { rec = r.Ms; break; }
                if (rec != shownRec) { shownRec = rec; hudRecord.text = Hund(rec < 0 ? -1 : rec / 10); }
            }
            if (!changed && shownLine != null) return;
            string line = st == St.Done ? (Result ?? "") + (RoutePost.Line != null ? ", " + RoutePost.Line : "")
                : st == St.Idle && Result != null ? Result
                : route && st != St.Idle ? "spawn " + (Spawn + 1) + " to " + Pretty(Weapon) : "";
            if (line != shownLine) { shownLine = line; hudLine.text = line; }

        }
    }

    // The map's movable things back where they were when the map opened, on every start: barrels (dropped if held,
    // still), doors (open or shut as they were). Kept once per map visit, a few transforms, nothing reloaded.
    // Broken glass stays broken until the map is opened again.
    internal static class Props
    {
        private struct Barrel { public PhysicsProp P; public Vector3 Pos; public Quaternion Rot; }
        private struct DoorState { public Door D; public bool Open; public Quaternion Rot; }
        private static readonly List<Barrel> barrels = new List<Barrel>();
        private static readonly List<DoorState> doors = new List<DoorState>();
        private static readonly FieldInfo Impact = AccessTools.Field(typeof(PhysicsProp), "impact");
        private static readonly FieldInfo Push = AccessTools.Field(typeof(PhysicsProp), "customForceFinal");
        private static readonly FieldInfo DoorTween = AccessTools.Field(typeof(Door), "tween");

        public static void Snapshot()
        {
            barrels.Clear();
            doors.Clear();
            foreach (var p in UnityEngine.Object.FindObjectsOfType<PhysicsProp>())
                if (p != null) barrels.Add(new Barrel { P = p, Pos = p.transform.position, Rot = p.transform.rotation });
            foreach (var d in UnityEngine.Object.FindObjectsOfType<Door>())
                if (d != null) doors.Add(new DoorState { D = d, Open = d.sync___get_value_isOpen(), Rot = d.transform.localRotation });
        }

        public static void Reset()
        {
            if (!InstanceFinder.IsServer) return;
            var me = Game.LocalPlayer;
            var pickup = me != null ? me.GetComponent<PlayerPickup>() : null;
            foreach (var b in barrels)
            {
                var p = b.P;
                if (p == null) continue;
                try
                {
                    if (p.sync___get_value_grabbed())
                    {
                        p.sync___set_value_grabbed(false, true);
                        p.sync___set_value_playerThatHasGrabbedBarrel(null, true);
                    }
                    if (pickup != null && pickup.heldEnvironmentInteractable == p) pickup.heldEnvironmentInteractable = null;
                    var cc = p.GetComponent<CharacterController>();
                    bool was = cc != null && cc.enabled;
                    if (cc != null) cc.enabled = false;
                    p.transform.SetPositionAndRotation(b.Pos, b.Rot);
                    if (cc != null) cc.enabled = was;
                    p.moveDirection = Vector3.zero;
                    if (Impact != null) Impact.SetValue(p, Vector3.zero);
                    if (Push != null) Push.SetValue(p, Vector3.zero);
                }
                catch (Exception ex) { Plugin.Log.LogInfo("Routes: a barrel didn't reset (" + ex.Message + ")"); }
            }
            foreach (var d in doors)
            {
                if (d.D == null) continue;
                try
                {
                    if (d.D.sync___get_value_isOpen() == d.Open) continue;
                    var tw = DoorTween != null ? DoorTween.GetValue(d.D) as DG.Tweening.Tween : null;
                    if (tw != null) DG.Tweening.TweenExtensions.Kill(tw);
                    d.D.sync___set_value_previousIsOpen(!d.Open, true);
                    d.D.sync___set_value_isOpen(d.Open, true);
                    d.D.transform.localRotation = d.Rot;
                }
                catch (Exception ex) { Plugin.Log.LogInfo("Routes: a door didn't reset (" + ex.Message + ")"); }
            }
        }
    }

    // The game's own hud on a route map: no health or ammo (like the aim trainer), and no speedometer of the game's
    // (the route hud shows your speed under the keys). Put back as it was when you leave.
    internal static class GameHud
    {
        private static bool on;

        public static void Apply(FirstPersonController p)
        {
            on = true;
            HudLock.Force(p);
        }

        public static void Restore()
        {
            if (!on) return;
            on = false;
            HudLock.Restore();
        }
    }

    // settings, route trainer: what the hud shows, and the countdown
    internal sealed class RouteSettingsPage : MenuPage
    {
        public override string[] Path { get { return new[] { "settings", "route trainer" }; } }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            ui.Header("hud");
            ui.Toggle("timer", "time, your best and the record at the top", RouteTrainer.TimerHud.Value, v => RouteTrainer.TimerHud.Value = v);
            ui.Toggle("key presses", "the keys you press, at the bottom", RouteTrainer.KeysHud.Value, v => RouteTrainer.KeysHud.Value = v);
            ui.Toggle("speed", "your speed at the bottom", RouteTrainer.SpeedHud.Value, v => RouteTrainer.SpeedHud.Value = v);
            ui.Header("runs");
            int secs = RouteTrainer.CountdownSeconds;
            ui.Pick("countdown", secs == 1 ? "1 second" : secs == 0 ? "off" : secs + " seconds", st =>
            {
                // 3, 2, 1, off and round again
                RouteTrainer.CountdownCfg.Value = (RouteTrainer.CountdownSeconds + st + 4) % 4;
                ui.Rebuild();
            });
            ui.Toggle("detailed countdown", "the countdown as \"2.47\" instead of whole seconds, here and in the aim trainer", Cfg.CountdownHundredths.Value, v => Cfg.CountdownHundredths.Value = v);
        }
    }

    // What a route run did that a speedrun cheat would show, sent with the time for strafth.com to check: game time
    // against real time and the game's speed (a slowed or sped up game), flying or the player's collision off
    // (noclip), and the player's movement values against the game's own (more speed, higher jumps, less gravity).
    // Plus the mods that were on. Read every frame of a run from a few fields, nothing made new each frame.
    internal static class RouteCheck
    {
        private static double real, game;
        private static int frames, flyFrames, offFrames, odd;
        private static Vector3? pickAt;
        public static void Picked(Vector3 at) { pickAt = at; }
        public static void NotFromSpawner() { odd++; }
        private static float worst, minScale, maxScale, nextCompare;
        private static readonly List<string> changed = new List<string>();
        private static readonly AccessTools.FieldRef<FirstPersonController, bool> Fly = Field<bool>("flymode");
        // the movement values a cheat would change (the weapon factors aren't here: weapons change those)
        // (deceleration isn't here: the game changes it itself while you play)
        private static readonly string[] Tuning = { "walkSpeed", "sprintSpeed", "crouchSpeed", "slopeSpeed", "airSpeed", "sprintAirSpeed", "globalAcceleration",
            "walkAcceleration", "sprintAcceleration", "crouchAcceleration", "airAcceleration", "sprintAirAcceleration", "jumpForce", "jumpSlopeForce", "gravity",
            "crouchGravity", "jumpGravity", "walkSlideImpulsion", "sprintSlideImpulsion", "walkSlideDuration", "sprintSlideDuration" };
        private static FieldInfo[] tuning;
        private static float[] stock;

        private static AccessTools.FieldRef<FirstPersonController, T> Field<T>(string name)
        {
            try { return AccessTools.FieldRefAccess<FirstPersonController, T>(name); } catch { return null; }
        }

        // the game's own values, off the player prefab, once
        private static void Stock()
        {
            if (stock != null) return;
            var list = new List<FieldInfo>();
            foreach (string n in Tuning) { var f = AccessTools.Field(typeof(FirstPersonController), n); if (f != null && f.FieldType == typeof(float)) list.Add(f); }
            tuning = list.ToArray();
            var prefab = Game.CharacterPrefab();
            var src = prefab != null ? prefab.GetComponentInChildren<FirstPersonController>(true) : null;
            if (src == null) return;
            stock = new float[tuning.Length];
            for (int i = 0; i < tuning.Length; i++) stock[i] = (float)tuning[i].GetValue(src);
        }

        private static float heldFor;
        public static void Held(float secs) { heldFor = secs; }

        public static void Begin(FirstPersonController p)
        {
            real = game = 0;
            frames = flyFrames = offFrames = odd = 0;
            pickAt = null;
            heldFor = 0f;
            worst = 0f;
            minScale = maxScale = Time.timeScale;
            changed.Clear();
            nextCompare = 0f;
            try { Stock(); } catch { }
            Compare(p);
        }

        public static void Frame(FirstPersonController p)
        {
            real += Time.unscaledDeltaTime;
            game += Time.deltaTime;
            frames++;
            if (Time.unscaledDeltaTime > worst) worst = Time.unscaledDeltaTime;
            float sc = Time.timeScale;
            if (sc < minScale) minScale = sc;
            if (sc > maxScale) maxScale = sc;
            if (p == null) return;
            try { if (Fly != null && Fly(p)) flyFrames++; } catch { }
            var cc = p.characterController;
            if (cc != null && !cc.enabled) offFrames++;
            if (Time.unscaledTime >= nextCompare) { nextCompare = Time.unscaledTime + 0.25f; Compare(p); }
        }

        private static void Compare(FirstPersonController p)
        {
            if (p == null || stock == null) return;
            for (int i = 0; i < tuning.Length; i++)
            {
                float v;
                try { v = (float)tuning[i].GetValue(p); } catch { continue; }
                if (Mathf.Abs(v - stock[i]) > 0.001f && !changed.Exists(c => c.StartsWith(tuning[i].Name + " ", StringComparison.Ordinal)))
                    changed.Add(tuning[i].Name + " " + v.ToString("0.###", CultureInfo.InvariantCulture) + " (game " + stock[i].ToString("0.###", CultureInfo.InvariantCulture) + ")");
            }
        }

        private static void Str(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s ?? "")
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c >= 0x20) sb.Append(c);
            }
            sb.Append('"');
        }

        public static string Finish(FirstPersonController p)
        {
            Compare(p);
            var ic = CultureInfo.InvariantCulture;
            var sb = new StringBuilder(512);
            sb.Append("{\"v\":1");
            sb.Append(",\"real\":").Append(real.ToString("0.###", ic));
            sb.Append(",\"game\":").Append(game.ToString("0.###", ic));
            sb.Append(",\"frames\":").Append(frames);
            sb.Append(",\"worst\":").Append(worst.ToString("0.####", ic));
            sb.Append(",\"scale\":[").Append(minScale.ToString("0.###", ic)).Append(',').Append(maxScale.ToString("0.###", ic)).Append(']');
            sb.Append(",\"fly\":").Append(flyFrames);
            sb.Append(",\"noclip\":").Append(offFrames);
            // the spawner the weapon came off (metres), and route weapons picked up that weren't off a spawner
            if (pickAt.HasValue) sb.Append(",\"pick\":[").Append(pickAt.Value.x.ToString("0.##", ic)).Append(',').Append(pickAt.Value.y.ToString("0.##", ic)).Append(',').Append(pickAt.Value.z.ToString("0.##", ic)).Append(']');
            // (2.0.5) seconds the weapon was held after the pickup before the time counted: in real, not in the time
            sb.Append(",\"hold\":").Append(heldFor.ToString("0.###", ic));
            sb.Append(",\"odd\":").Append(odd);
            sb.Append(",\"stock\":").Append(stock != null ? "true" : "false");
            sb.Append(",\"changed\":[");
            for (int i = 0; i < changed.Count; i++) { if (i > 0) sb.Append(','); Str(sb, changed[i]); }
            sb.Append("],\"mods\":[");
            bool first = true;
            try
            {
                foreach (var kv in BepInEx.Bootstrap.Chainloader.PluginInfos)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    Str(sb, kv.Key + "@" + (kv.Value != null && kv.Value.Metadata != null ? kv.Value.Metadata.Version.ToString() : "?"));
                }
            }
            catch { }
            // other mods with Harmony patches on the player's movement (anything patching FirstPersonController)
            sb.Append("],\"hooks\":[");
            first = true;
            foreach (string h in Hooks()) { if (!first) sb.Append(','); first = false; Str(sb, h); }
            sb.Append("]}");
            return sb.ToString();
        }

        private static List<string> hooks;
        private static List<string> Hooks()
        {
            if (hooks != null) return hooks;
            var found = new List<string>();
            try
            {
                foreach (MethodBase m in Harmony.GetAllPatchedMethods())
                {
                    if (m == null || m.DeclaringType != typeof(FirstPersonController)) continue;
                    var info = Harmony.GetPatchInfo(m);
                    if (info == null) continue;
                    foreach (string owner in info.Owners)
                        if (owner != "dorsth.straftat.strafth" && !found.Contains(owner)) found.Add(owner);
                }
            }
            catch { }
            hooks = found;
            return hooks;
        }
    }
}
