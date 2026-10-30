// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using BepInEx.Configuration;
using FishNet;
using FishNet.Object;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Strafth.AimTrainer;

namespace Strafth.Routes
{
    // The route trainer: on a cup map in explore mode, alone, it times how fast you get from a spawn to a weapon.
    // The map gets the cup's weapon swaps, every weapon goes back on its spawner and you start at the spawn after a
    // countdown. The timer stops the moment you pick up the route's weapon (any spawner's); anything else picked up on
    // the way (a katana for wall jumps, a barrel) is fine. Your path is kept every 50 ms and posted with the time.
    //
    // Saved spot: one key keeps where you stand, another puts you back there, any time on a route map, to practice a
    // stretch. Using it during a timed run ends the run without a time.
    internal sealed class RouteTrainer : MonoBehaviour
    {
        public static RouteTrainer I;
        public static ConfigEntry<KeyboardShortcut> SaveKey, LoadKey;

        // the route picked (pool, map, spawn, weapon)
        public static string Pool = "2v2", Map, Weapon;
        public static int Spawn = -1;
        // a route picked in the menu while not on its map: started as soon as the map is ready
        public static bool PendingStart;
        private float pendingAt;

        private enum St { Idle, Countdown, Running, Done }
        private St st;
        private float countEnd, goAt, nextSample;
        private int lastTick;
        private Vector3 spawnPos;
        private float spawnYaw;
        private readonly StringBuilder path = new StringBuilder();
        private readonly HashSet<int> held = new HashSet<int>();
        private string appliedFor;
        private int sceneHandle = int.MinValue;

        private bool hasSpot;
        private Vector3 spotPos;
        private float spotYaw, spotPitch;

        private Canvas canvas;
        private TextMeshProUGUI big, line, keys;
        public static string Result;

        public static bool Running { get { return I != null && (I.st == St.Countdown || I.st == St.Running); } }

        public static void BindConfig(ConfigFile c)
        {
            SaveKey = c.Bind("Keys", "Route: save spot", new KeyboardShortcut(KeyCode.F3), "On a route map: keeps where you stand.");
            LoadKey = c.Bind("Keys", "Route: back to spot", new KeyboardShortcut(KeyCode.F4), "On a route map: puts you back where you saved.");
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
            if (e == null) why = "this map isn't in the cup map pool";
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

        // The weapons on the map's spawners, after the cup's swaps, by the game's names.
        public static List<string> Weapons(RoutePool.MapEntry e)
        {
            var set = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in FindObjectsOfType<ItemSpawner>())
            {
                if (s == null || s.itemToSpawn == null) continue;
                string n = s.itemToSpawn.name, to;
                if (e != null && e.Swaps.TryGetValue(n, out to)) n = to;
                if (!string.IsNullOrEmpty(n)) set.Add(n);
            }
            return new List<string>(set);
        }

        // the names strafth.com uses (the map pool page)
        private static readonly Dictionary<string, string> GunNames = new Dictionary<string, string>
        {
            { "Gun", "pistol" }, { "AK-K", "ak" }, { "AR15", "ar" }, { "Mac10", "mac-10" }, { "SmithCarbine", "smith carbine" }, { "SawedOff", "sawed-off" },
            { "HandCanon", "hand canon" }, { "BeamLoad", "beam load" }, { "Impetus", "golden impetus" }, { "HandGrenade", "grenade" },
            { "GlandGrenade", "gland grenade" }, { "StunGrenade", "stun grenade" }, { "ProximityMine", "proximity mine" }, { "BigFattyBro", "big fatty bro" },
            { "DF_Torrent", "torrent" }, { "DualLauncher", "dual launcher" }, { "HK_G11", "g11" }, { "Yangtse", "yangtse" },
        };

        public static string Pretty(string weapon)
        {
            if (string.IsNullOrEmpty(weapon)) return weapon;
            string n;
            if (GunNames.TryGetValue(weapon, out n)) return n;
            return RoutesPage.MapName(weapon);
        }

        private static readonly FieldInfo SpawnerItem = AccessTools.Field(typeof(Spawner), "ItemBehaviour");

        // the cup's swaps on this map (as the host), and every weapon back on its spawner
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
            ResetItems(all: swapsChanged);
            Props.Reset();
        }

        private static void ResetItems(bool all)
        {
            if (!InstanceFinder.IsServer || SpawnerItem == null) return;
            var keep = new HashSet<ItemBehaviour>();
            foreach (var s in FindObjectsOfType<ItemSpawner>())
            {
                if (s == null) continue;
                var ib = SpawnerItem.GetValue(s) as ItemBehaviour;
                // still sitting on its spawner: stays (unless the swaps changed)
                if (!all && ib != null && !ib.isTaken && (ib.transform.position - s.transform.position).sqrMagnitude < 4f) { keep.Add(ib); continue; }
                if (ib != null && !ib.isTaken) Remove(ib);
                SpawnerItem.SetValue(s, null);
                try { s.Spawn(); } catch (Exception ex) { Plugin.Log.LogInfo("Routes: a spawner didn't spawn (" + ex.Message + ")"); }
                var nb = SpawnerItem.GetValue(s) as ItemBehaviour;
                if (nb != null) keep.Add(nb);
            }
            // weapons dropped on an earlier try go, so none is closer than its spawner (only spawned ones, not the map's own props)
            foreach (var ib in FindObjectsOfType<ItemBehaviour>())
            {
                if (ib == null || keep.Contains(ib) || ib.isTaken || !ib.name.Contains("(Clone)")) continue;
                Remove(ib);
            }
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
            string scene = SceneManager.GetActiveScene().name;
            if (!Game.InMainMenu && Game.InExploration && scene == r.Map)
            {
                if (Shell.IsOpen) Shell.I.Close(byUser: false);
                if (I != null) I.StartRun();
                return;
            }
            string why;
            if (Game.InMainMenu)
            {
                if (!Game.CanEnterExplore(out why)) { Game.Notify(why); return; }
                if (!Game.EnterExplore(r.Map)) return;
            }
            else if (Game.InExploration && InstanceFinder.IsServer && !Duels.DuelSession.Active && !Trainer.Active)
            {
                if (!Game.SwitchExplore(r.Map)) return;
            }
            else { Game.Notify("go back to the main menu to start a route"); return; }
            PendingStart = true;
            if (I != null) I.pendingAt = Time.realtimeSinceStartup;
            if (Shell.IsOpen) Shell.I.Close(byUser: false);
        }

        public void StartRun()
        {
            string why;
            var e = Here(out why);
            if (e == null) { Game.Notify(why); return; }
            if (Map != e.Map) { Pool = e.Pool; Map = e.Map; }
            var p = Game.LocalPlayer;
            if (p == null) { Game.Notify("spawn in first"); return; }
            var spawns = Spawns(Pool);
            if (Spawn < 0 || Spawn >= spawns.Length || string.IsNullOrEmpty(Weapon)) { Game.Notify("pick a spawn and a weapon first"); return; }
            if (Shell.IsOpen) Shell.I.Close(byUser: false);
            Gear.DropHeld(p);
            Prepare(e, appliedFor != e.Pool + "|" + e.Map);
            appliedFor = e.Pool + "|" + e.Map;
            var sp = spawns[Spawn].transform;
            spawnPos = sp.position;
            spawnYaw = sp.eulerAngles.y;
            Gear.Teleport(p, spawnPos, spawnYaw);
            held.Clear();
            path.Length = 0;
            lastMs = -1;
            Result = null;
            st = St.Countdown;
            countEnd = Time.realtimeSinceStartup + Mathf.Max(1, Cfg.CountdownSeconds);
            lastTick = -1;
            ShowHud(true);
        }

        public void Stop()
        {
            st = St.Idle;
            ShowHud(Map != null && OnRouteMap());
        }

        private static bool OnRouteMap()
        {
            return Map != null && !Game.InMainMenu && Game.InExploration && SceneManager.GetActiveScene().name == Map;
        }

        private void Update()
        {
            var s = SceneManager.GetActiveScene();
            if (s.handle != sceneHandle)
            {
                sceneHandle = s.handle;
                st = St.Idle;
                appliedFor = null;
                hasSpot = false;
                ShowHud(false);
            }
            if (PendingStart && Time.realtimeSinceStartup - pendingAt > 90f) PendingStart = false;
            if (!OnRouteMap()) { if (canvas != null && canvas.gameObject.activeSelf) ShowHud(false); return; }
            var p = Game.LocalPlayer;
            // the cup's weapons as soon as you're on the map, before the first run
            if (appliedFor == null && p != null && InstanceFinder.IsServer && !Game.OthersPresent)
            {
                string why;
                var e = Here(out why);
                if (e != null) { Props.Snapshot(); Prepare(e, true); appliedFor = e.Pool + "|" + e.Map; ShowHud(true); }
            }
            // picked in the menu before the map was open: go once it's set up
            if (PendingStart && appliedFor != null && p != null && st == St.Idle)
            {
                PendingStart = false;
                StartRun();
                return;
            }
            if (p == null) { if (st != St.Idle) Stop(); return; }
            if (!Game.Typing && !Shell.IsOpen)
            {
                if (Shell.KeyDown(Cfg.RestartKey.Value.MainKey) && Spawn >= 0 && Weapon != null) { StartRun(); return; }
                if (Shell.KeyDown(SaveKey.Value.MainKey)) SaveSpot(p);
                if (Shell.KeyDown(LoadKey.Value.MainKey)) LoadSpot(p);
            }
            if (st == St.Countdown) Countdown(p);
            else if (st == St.Running) Run(p);
            UpdateHud();
        }

        private void Countdown(FirstPersonController p)
        {
            float left = countEnd - Time.realtimeSinceStartup;
            // held at the spawn (you can look around)
            Hold(p, spawnPos);
            int n = Mathf.CeilToInt(left);
            if (n != lastTick && n > 0) { lastTick = n; try { Sounds.Tick(); } catch { } }
            if (left > 0f) return;
            try { Sounds.Go(); } catch { }
            st = St.Running;
            goAt = Time.realtimeSinceStartup;
            nextSample = 0f;
            Sample(p, 0f);
            // what's in your hands when it starts doesn't count as picked up
            Held(p, null);
        }

        private static void Hold(FirstPersonController p, Vector3 at)
        {
            var cc = p.characterController != null ? p.characterController : p.GetComponent<CharacterController>();
            bool was = cc != null && cc.enabled;
            if (cc != null) cc.enabled = false;
            p.transform.position = at + Vector3.up * 0.1f;
            p.moveDirection = Vector3.zero;
            if (cc != null) cc.enabled = was;
        }

        private void Run(FirstPersonController p)
        {
            float t = Time.realtimeSinceStartup - goAt;
            if (t > 120f) { Result = "over two minutes, not timed"; Stop(); return; }
            while (t >= nextSample) { Sample(p, nextSample); nextSample += 0.05f; }
            if (Held(p, Weapon)) Finish(p, t);
        }

        private int lastMs = -1;

        private void Sample(FirstPersonController p, float t)
        {
            int at = Mathf.RoundToInt(t * 1000f);
            if (at <= lastMs) return;
            lastMs = at;
            var v = p.transform.position;
            path.Append(at.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(Mathf.RoundToInt(v.x * 100f).ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(Mathf.RoundToInt(v.y * 100f).ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(Mathf.RoundToInt(v.z * 100f).ToString(CultureInfo.InvariantCulture)).Append(';');
        }

        // true when something new in your hands is the weapon (null: just takes note of what you hold)
        private bool Held(FirstPersonController p, string weapon)
        {
            bool hit = false;
            try
            {
                var pk = p.GetComponent<PlayerPickup>();
                if (pk == null) return false;
                foreach (var go in new[] { pk.sync___get_value_objInHand(), pk.sync___get_value_objInLeftHand() })
                {
                    if (go == null || !held.Add(go.GetInstanceID())) continue;
                    if (weapon != null && BaseName(go.name) == weapon) hit = true;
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
            Result = Secs(ms) + (pb ? (had > 0 ? "  new best, " + Secs(had - ms) + " faster" : "  first time") : "  best " + Secs(had));
            try { if (pb) Sounds.Highscore(); else Sounds.Go(); } catch { }
            RoutePost.Post(Pool, Map, Spawn, Weapon, ms, path.ToString());
        }

        private static string K(ConfigEntry<KeyboardShortcut> k) { return PageUI.KeyLabel(k.Value.MainKey); }

        public static string Secs(int ms) { return (ms / 1000f).ToString("0.00", CultureInfo.InvariantCulture) + "s"; }

        // ---------------------------------------------------------- saved spot

        private void SaveSpot(FirstPersonController p)
        {
            hasSpot = true;
            spotPos = p.transform.position;
            spotYaw = p.transform.eulerAngles.y;
            spotPitch = p.rotationX;
            Game.Notify("spot saved");
        }

        private void LoadSpot(FirstPersonController p)
        {
            if (!hasSpot) { Game.Notify("save a spot first (" + K(SaveKey) + ")"); return; }
            if (st == St.Countdown || st == St.Running) { st = St.Idle; Result = "back to your spot, not timed"; }
            Gear.Teleport(p, spotPos - Vector3.up * 0.1f, spotYaw);
            p.rotationX = spotPitch;
            if (p.playerCameraHolder != null) p.playerCameraHolder.transform.localRotation = Quaternion.Euler(spotPitch, 0f, 0f);
        }

        // ---------------------------------------------------------- hud

        private void ShowHud(bool on)
        {
            if (on && canvas == null)
            {
                canvas = UI.MakeCanvas("STRAFTH routes", 40);
                var box = UI.Node("box", canvas.transform);
                box.anchorMin = box.anchorMax = new Vector2(0.5f, 1f);
                box.pivot = new Vector2(0.5f, 1f);
                box.anchoredPosition = new Vector2(0f, -24f);
                box.sizeDelta = new Vector2(620f, 120f);
                big = UI.Label(box, "", 44f, UI.Txt, TextAlignmentOptions.Center, UI.HudFont);
                UI.At(big.rectTransform, 0f, 0f, 620f, 56f);
                line = UI.Label(box, "", 20f, UI.Txt, TextAlignmentOptions.Center);
                UI.At(line.rectTransform, 0f, 56f, 620f, 28f);
                keys = UI.Label(box, "", 15f, UI.Mix(0.6f), TextAlignmentOptions.Center);
                UI.At(keys.rectTransform, 0f, 86f, 620f, 24f);
            }
            if (canvas != null) canvas.gameObject.SetActive(on);
        }

        private void UpdateHud()
        {
            if (canvas == null || !canvas.gameObject.activeSelf) return;
            string route = Spawn >= 0 && Weapon != null ? "spawn " + (Spawn + 1) + " to " + Pretty(Weapon) : "pick a route in the menu: play, route trainer";
            if (st == St.Countdown) { big.text = Mathf.CeilToInt(Mathf.Max(0f, countEnd - Time.realtimeSinceStartup)).ToString(CultureInfo.InvariantCulture); line.text = route; }
            else if (st == St.Running) { big.text = (Time.realtimeSinceStartup - goAt).ToString("0.00", CultureInfo.InvariantCulture); line.text = route; }
            else { big.text = Result != null ? Result.Split(' ')[0] : ""; line.text = Result != null ? (Result.Length > big.text.Length ? Result.Substring(big.text.Length).Trim() + "  ·  " : "") + (RoutePost.Line ?? route) : route; }
            keys.text = (Spawn >= 0 && Weapon != null ? K(Cfg.RestartKey) + " start  ·  " : "") + K(SaveKey) + " save spot  ·  " + K(LoadKey) + " back to spot";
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
}
