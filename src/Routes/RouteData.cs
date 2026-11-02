// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using UnityEngine;
using UnityEngine.Networking;
using Strafth.AimTrainer;

namespace Strafth.Routes
{
    // The cup map pools from strafth.com (set on /tournamentadmin, the same ones the tournament mod plays): each
    // pool's maps and, per map, the weapon swaps of its swapper. Read when needed, again when it's 5 minutes old.
    internal static class RoutePool
    {
        internal sealed class MapEntry
        {
            public string Pool, Map;
            public readonly Dictionary<string, string> Swaps = new Dictionary<string, string>();
        }

        // a route on the picked list: a spawn to a weapon on one map
        internal sealed class Route
        {
            public string Pool, Map, Weapon, Label;
            public int Spawn;
            public string Key { get { return RouteBoards.Key(Pool, Map, Spawn, Weapon); } }
        }

        public static readonly string[] Pools = { "1v1", "2v2" };
        public static readonly Dictionary<string, List<MapEntry>> Maps = new Dictionary<string, List<MapEntry>>();
        // the picked routes (the high value ones only): the ones shipped with the mod, plus any strafth.com adds
        public static readonly List<Route> Picked = new List<Route>();

        // the routes picked for this release, "pool|map|spawn|weapon" (spawn from 0)
        private static readonly string[] Shipped =
        {
            "2v2|Chateaux_05|1|Flamberge",
            "2v2|Chateaux_05|2|Flamberge",
            "2v2|Canliferous_fluorspar|0|Flamberge",
            "2v2|Canliferous_fluorspar|0|Revolver",
            "2v2|Canliferous_fluorspar|0|SawedOff",
            "2v2|Canliferous_fluorspar|0|HandGrenade",
            "2v2|Canliferous_fluorspar|1|Flamberge",
            "2v2|Canliferous_fluorspar|1|HandGrenade",
            "2v2|Canliferous_fluorspar|1|SawedOff",
            "2v2|Canliferous_fluorspar|1|Revolver",
            "2v2|Canliferous_fluorspar|2|Flamberge",
            "2v2|Canliferous_fluorspar|2|HandGrenade",
            "2v2|Canliferous_fluorspar|2|Revolver",
            "2v2|Canliferous_fluorspar|2|SawedOff",
            "2v2|Canliferous_fluorspar|3|Flamberge",
            "2v2|Canliferous_fluorspar|3|HandGrenade",
            "2v2|Canliferous_fluorspar|3|Revolver",
            "2v2|Canliferous_fluorspar|3|SawedOff",
            "2v2|Arena_13|0|Havoc",
            "2v2|Arena_13|0|AK-K",
            "2v2|Arena_13|0|Dispenser",
            "2v2|Arena_13|1|AK-K",
            "2v2|Arena_13|1|Dispenser",
            "2v2|Arena_13|1|Havoc",
            "2v2|Arena_13|2|AK-K",
            "2v2|Arena_13|2|Dispenser",
            "2v2|Arena_13|2|Havoc",
            "2v2|Arena_13|3|AK-K",
            "2v2|Arena_13|3|Dispenser",
            "2v2|Arena_13|3|Havoc",
            "2v2|Chateaux_05|0|Flamberge",
            "2v2|Chateaux_05|3|Flamberge",
            "2v2|Arena_24|0|Havoc",
            "2v2|Arena_24|1|Havoc",
            "2v2|Arena_24|2|Havoc",
            "2v2|Arena_24|3|Havoc",
            "2v2|Hushardzan_Ikiz|0|Katana",
            "2v2|Hushardzan_Ikiz|1|Katana",
            "2v2|Hushardzan_Ikiz|2|Katana",
            "2v2|Hushardzan_Ikiz|3|Katana",
            "2v2|Adobe_00|1|AK-K_ground",
            "2v2|Adobe_00|2|Havoc",
            "2v2|Adobe_00|3|AK-K_ground",
            "2v2|Dragonfly_Space|0|Flamberge",
            "2v2|Dragonfly_Space|0|Elephant",
            "2v2|Dragonfly_Space|1|Elephant",
            "2v2|Dragonfly_Space|1|Flamberge",
            "2v2|Dragonfly_Space|2|Elephant",
            "2v2|Dragonfly_Space|2|Flamberge",
            "2v2|Dragonfly_Space|3|Flamberge",
            "2v2|Dragonfly_Space|3|Elephant",
            "2v2|Aquatic_01|0|Havoc",
            "2v2|Aquatic_01|1|Havoc",
            "2v2|Aquatic_01|2|Havoc",
            "2v2|Aquatic_01|3|Havoc",
            "2v2|Basket_Crosshair_Alt|0|Flamberge",
            "2v2|Basket_Crosshair_Alt|1|Flamberge",
            "2v2|Basket_Crosshair_Alt|2|Flamberge",
            "2v2|Basket_Crosshair_Alt|3|Flamberge",
            "2v2|Sonova_TheDome|0|Dispenser",
            "2v2|Sonova_TheDome|0|Revolver",
            "2v2|Sonova_TheDome|0|SmithCarbine",
            "2v2|Sonova_TheDome|1|Dispenser",
            "2v2|Sonova_TheDome|1|Revolver",
            "2v2|Sonova_TheDome|1|SmithCarbine",
            "2v2|Sonova_TheDome|2|Dispenser",
            "2v2|Sonova_TheDome|2|Revolver",
            "2v2|Sonova_TheDome|2|SmithCarbine",
            "2v2|Sonova_TheDome|3|Dispenser",
            "2v2|Sonova_TheDome|3|Revolver",
            "2v2|Sonova_TheDome|3|SmithCarbine",
            "2v2|Arena_06|0|Shotgun",
            "2v2|Arena_06|1|Shotgun",
            "2v2|Arena_06|2|Shotgun",
            "2v2|Arena_06|3|Shotgun",
            "2v2|Arena_29|1|Havoc",
            "2v2|Arena_29|2|Havoc",
                    "1v1|Arena_06|0|Dispenser",
            "1v1|Arena_06|1|Dispenser",
            "1v1|Bazaar_03|0|AR15",
            "1v1|Bazaar_03|1|AR15",
            "1v1|Bazaar_03|1|SmithCarbine",
            "1v1|Bazaar_03|0|SmithCarbine",
            "1v1|Bazaar_03|0|M2000",
            "1v1|Bazaar_03|1|M2000",
            "1v1|WestVillage_04|0|Havoc",
            "1v1|WestVillage_04|1|Havoc",
            "1v1|Sonova_TheDome|0|SmithCarbine",
            "1v1|Sonova_TheDome|1|SmithCarbine",
            "1v1|Sonova_RoadSide_Alt|0|SmithCarbine",
            "1v1|Sonova_RoadSide_Alt|1|SmithCarbine",
            "1v1|Chateaux_01|0|AR15",
            "1v1|Chateaux_01|1|AR15",
            "1v1|Chateaux_06_NoGrass|0|Gun_x2",
            "1v1|Chateaux_06_NoGrass|0|Shotgun",
            "1v1|Neo_Arena_01|1|Glock_x2",
            "1v1|Impasse01|0|Revolver_x2",
            "1v1|Impasse01|0|SmithCarbine",
            "1v1|Impasse01|1|Revolver_x2",
            "1v1|Impasse01|1|SmithCarbine",
            "1v1|Arena_06|0|Revolver_x2",
            "1v1|Arena_06|1|Revolver_x2",
            "2v2|Arena_29|0|Havoc",
            "2v2|Arena_29|3|Havoc",
            "2v2|Arena_06|0|SMG_x2",
            "2v2|Arena_06|1|SMG_x2",
            "2v2|Arena_06|2|SMG_x2",
            "2v2|Arena_06|3|SMG_x2",
            "2v2|Adobe_00|1|AK-K_balcony",
            "2v2|Canliferous_fluorspar|2|Revolver_x2",
            "2v2|Canliferous_fluorspar|3|Revolver_x2",
            "2v2|Canliferous_fluorspar|0|Revolver_x2",
            "2v2|Canliferous_fluorspar|1|Revolver_x2",
        };

        static RoutePool() { AddShipped(); }

        private static void AddShipped()
        {
            foreach (string line in Shipped)
            {
                var f = line.Split('|');
                int sp;
                if (f.Length == 4 && int.TryParse(f[2], out sp)) Picked.Add(new Route { Pool = f[0], Map = f[1], Spawn = sp, Weapon = f[3] });
            }
        }
        // what each pool map's spawners hold, from strafth.com, so a map's weapons show before it's open
        public static readonly Dictionary<string, List<string>> MapItems = new Dictionary<string, List<string>>();
        public static readonly Dictionary<string, string> Names = new Dictionary<string, string>();
        public static bool Loading, Failed;
        public static int Version;
        private static float loadedAt = -10000f;

        public static void Ask()
        {
            // read again after 5 minutes, so a change to the list on strafth.com shows without restarting the game
            if (Loading || (Maps.Count > 0 && Time.realtimeSinceStartup - loadedAt < 300f) || Plugin.I == null) return;
            Plugin.I.StartCoroutine(Load());
        }

        public static MapEntry Find(string pool, string map)
        {
            List<MapEntry> list;
            if (pool == null || !Maps.TryGetValue(pool, out list)) return null;
            foreach (var m in list) if (m.Map == map) return m;
            return null;
        }

        // the pool a map is in, 2v2 first (a map can be in both)
        public static MapEntry ForScene(string scene)
        {
            for (int i = Pools.Length - 1; i >= 0; i--) { var m = Find(Pools[i], scene); if (m != null) return m; }
            return null;
        }

        // the picked routes on a map (the curator also sees the ones picked on this pc, not on strafth.com yet)
        public static List<Route> RoutesOn(string pool, string map)
        {
            var list = new List<Route>();
            var seen = new HashSet<string>();
            // (a weapon a map splits by spawner, like adobe 00's balcony and ground ak: not the plain one too, from strafth.com
            // or an older pick)
            foreach (var r in Picked) if (r.Pool == pool && r.Map == map && !RouteTrainer.Split(map, r.Weapon) && seen.Add(r.Key)) list.Add(r);
            if (RoutePicks.Curator) foreach (var r in RoutePicks.All()) if (r.Pool == pool && r.Map == map && !RouteTrainer.Split(map, r.Weapon) && seen.Add(r.Key)) list.Add(r);
            return list;
        }

        private static IEnumerator Load()
        {
            Loading = true;
            Failed = false;
            Version++;
            using (var req = UnityWebRequest.Get(Leaderboard.Site + "/api/routes/pool"))
            {
                req.timeout = 15;
                yield return req.SendWebRequest();
                Loading = false;
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Failed = true;
                    Version++;
                    Plugin.Log.LogInfo("Routes: no map pool from strafth.com (" + req.error + ")");
                    yield break;
                }
                Maps.Clear();
                Names.Clear();
                Picked.Clear();
                AddShipped();
                MapItems.Clear();
                foreach (string raw in req.downloadHandler.text.Split('\n'))
                {
                    var f = raw.Trim().Split('|');
                    if (f.Length >= 3 && f[0] == "P") Names[f[1]] = f[2];
                    // "W|map|item;item": what the map's spawners hold
                    if (f.Length >= 3 && f[0] == "W")
                    {
                        var items = new List<string>();
                        foreach (string it in f[2].Split(';')) if (it.Length > 0) items.Add(it);
                        MapItems[f[1]] = items;
                    }
                    // "R|pool|map|spawn|weapon|label": a picked route
                    int sp;
                    if (f.Length >= 5 && f[0] == "R" && int.TryParse(f[3], out sp))
                        Picked.Add(new Route { Pool = f[1], Map = f[2], Spawn = sp, Weapon = f[4], Label = f.Length >= 6 && f[5].Length > 0 ? f[5] : null });
                    if (f.Length < 4 || f[0] != "M") continue;
                    var e = new MapEntry { Pool = f[1], Map = f[2] };
                    foreach (string s in f[3].Split(';'))
                    {
                        int k = s.IndexOf('>');
                        if (k > 0) e.Swaps[s.Substring(0, k)] = s.Substring(k + 1);
                    }
                    List<MapEntry> list;
                    if (!Maps.TryGetValue(e.Pool, out list)) Maps[e.Pool] = list = new List<MapEntry>();
                    list.Add(e);
                }
                loadedAt = Time.realtimeSinceStartup;
                Version++;
                RoutesPage.Preload();
            }
        }
    }

    // Times from strafth.com: one route's board, and a map's records (with yours).
    internal static class RouteBoards
    {
        internal sealed class Row { public ulong Steam; public int Ms; public string Name; }
        internal sealed class Record { public int Spawn; public string Weapon; public int Ms; public string Name; public int Players; }
        internal sealed class MapRecords { public readonly List<Record> Records = new List<Record>(); public readonly Dictionary<string, int> Mine = new Dictionary<string, int>(); public bool Loading, Failed; public float At = -10000f; }
        internal sealed class Board { public readonly List<Row> Rows = new List<Row>(); public bool Loading, Failed; public float At = -10000f; }

        public static int Version;
        private static readonly Dictionary<string, Board> boards = new Dictionary<string, Board>();
        private static readonly Dictionary<string, MapRecords> maps = new Dictionary<string, MapRecords>();

        public static string Key(string pool, string map, int spawn, string weapon) { return pool + "|" + map + "|" + spawn + "|" + weapon; }

        public static Board Get(string pool, string map, int spawn, string weapon, bool fresh = false)
        {
            string k = Key(pool, map, spawn, weapon);
            Board b;
            if (!boards.TryGetValue(k, out b)) boards[k] = b = new Board();
            if (!b.Loading && (fresh || Time.realtimeSinceStartup - b.At > 60f) && Plugin.I != null)
            {
                b.Loading = true;
                b.At = Time.realtimeSinceStartup;
                string url = Leaderboard.Site + "/api/routes/board?fmt=txt&pool=" + pool + "&map=" + Uri.EscapeDataString(map) + "&spawn=" + spawn + "&weapon=" + Uri.EscapeDataString(weapon);
                Plugin.I.StartCoroutine(Fetch(url, (text) =>
                {
                    b.Loading = false;
                    if (text == null) { b.Failed = true; return; }
                    b.Failed = false;
                    b.Rows.Clear();
                    foreach (string raw in text.Split('\n'))
                    {
                        var f = raw.Trim().Split('|');
                        ulong s; int ms;
                        if (f.Length >= 3 && ulong.TryParse(f[0], out s) && int.TryParse(f[1], out ms)) b.Rows.Add(new Row { Steam = s, Ms = ms, Name = f[2] });
                    }
                }));
            }
            return b;
        }

        // the route's #1 time as last read, without asking (-1: not read yet, 0: nobody on it)
        public static int KnownTop(string pool, string map, int spawn, string weapon)
        {
            Board b;
            if (boards.TryGetValue(Key(pool, map, spawn, weapon), out b) && !b.Failed && b.At > -10000f && (!b.Loading || b.Rows.Count > 0))
                return b.Rows.Count > 0 ? b.Rows[0].Ms : 0;
            MapRecords m;
            if (maps.TryGetValue(pool + "|" + map, out m) && !m.Failed && m.At > -10000f && (!m.Loading || m.Records.Count > 0))
            {
                foreach (var r in m.Records) if (r.Spawn == spawn && r.Weapon == weapon) return r.Ms;
                return 0;
            }
            return -1;
        }

        public static MapRecords GetMap(string pool, string map, bool fresh = false)
        {
            string k = pool + "|" + map;
            MapRecords m;
            if (!maps.TryGetValue(k, out m)) maps[k] = m = new MapRecords();
            if (!m.Loading && (fresh || Time.realtimeSinceStartup - m.At > 60f) && Plugin.I != null)
            {
                m.Loading = true;
                m.At = Time.realtimeSinceStartup;
                string url = Leaderboard.Site + "/api/routes/map?fmt=txt&pool=" + pool + "&map=" + Uri.EscapeDataString(map) + "&steam=" + Net.Me.ToString(CultureInfo.InvariantCulture);
                Plugin.I.StartCoroutine(Fetch(url, (text) =>
                {
                    m.Loading = false;
                    if (text == null) { m.Failed = true; return; }
                    m.Failed = false;
                    m.Records.Clear();
                    m.Mine.Clear();
                    foreach (string raw in text.Split('\n'))
                    {
                        var f = raw.Trim().Split('|');
                        int a, b, c;
                        if (f.Length >= 4 && f[0] == "Y" && int.TryParse(f[1], out a) && int.TryParse(f[3], out b)) m.Mine[a + "|" + f[2]] = b;
                        else if (f.Length >= 5 && int.TryParse(f[0], out a) && int.TryParse(f[2], out b) && int.TryParse(f[4], out c))
                            m.Records.Add(new Record { Spawn = a, Weapon = f[1], Ms = b, Name = f[3], Players = c });
                    }
                }));
            }
            return m;
        }

        private static IEnumerator Fetch(string url, Action<string> done)
        {
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = 15;
                yield return req.SendWebRequest();
                done(req.result == UnityWebRequest.Result.Success ? req.downloadHandler.text : null);
                Version++;
                if (Shell.IsOpen) Shell.I.Rebuild();
            }
        }
    }

    // What each map has, read the last time it was open (or by the curator's scan): its 2v2 and 1v1 spawns and what its
    // spawners hold before the cup's swaps. So a map's routes can be picked before it's open. "map|spawns|item;item" a
    // line in the config folder.
    internal static class RouteMaps
    {
        internal sealed class Info { public int Spawns, Spawns1 = 2; public readonly List<string> Items = new List<string>(); }
        private static Dictionary<string, Info> maps;
        private static string PathOf() { return System.IO.Path.Combine(Paths.ConfigPath, Plugin.Guid + ".route-maps.txt"); }

        private static void Load()
        {
            if (maps != null) return;
            maps = new Dictionary<string, Info>();
            try
            {
                if (!File.Exists(PathOf())) return;
                foreach (string raw in File.ReadAllLines(PathOf()))
                {
                    var f = raw.Split('|');
                    int n;
                    if (f.Length < 3 || !int.TryParse(f[1], out n)) continue;
                    var i = new Info { Spawns = n };
                    foreach (string it in f[2].Split(';')) if (it.Length > 0) i.Items.Add(it);
                    // (the 1v1 spawns, from 2.0.5)
                    int n1;
                    if (f.Length >= 4 && int.TryParse(f[3], out n1)) i.Spawns1 = n1;
                    maps[f[0]] = i;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Routes: couldn't read the map list (" + e.Message + ")"); }
        }

        // what the map was read as on this pc, else strafth.com's list with a 2v2 map's 4 spawns
        public static Info Get(string map)
        {
            Load();
            Info i;
            if (maps.TryGetValue(map, out i)) return i;
            List<string> items;
            if (!RoutePool.MapItems.TryGetValue(map, out items)) return null;
            i = new Info { Spawns = 4 };
            i.Items.AddRange(items);
            return i;
        }

        public static bool Read(string map) { Load(); return maps.ContainsKey(map); }

        public static void Record(string map, int spawns, int spawns1, List<string> items)
        {
            Load();
            items.Sort(StringComparer.Ordinal);
            Info had;
            maps.TryGetValue(map, out had);
            if (had != null && had.Spawns == spawns && had.Spawns1 == spawns1 && string.Join(";", had.Items.ToArray()) == string.Join(";", items.ToArray())) return;
            var i = new Info { Spawns = spawns, Spawns1 = spawns1 };
            i.Items.AddRange(items);
            maps[map] = i;
            try
            {
                var lines = new List<string>();
                foreach (var kv in maps) lines.Add(kv.Key + "|" + kv.Value.Spawns.ToString(CultureInfo.InvariantCulture) + "|" + string.Join(";", kv.Value.Items.ToArray()) + "|" + kv.Value.Spawns1.ToString(CultureInfo.InvariantCulture));
                File.WriteAllLines(PathOf(), lines.ToArray());
            }
            catch (Exception e) { Plugin.Log.LogWarning("Routes: couldn't save the map list (" + e.Message + ")"); }
        }
    }

    // The curator's picks (Dorsth only): routes marked in the menu, kept in the config folder as "pool|map|spawn|weapon"
    // a line, then put on strafth.com's list by hand.
    internal static class RoutePicks
    {
        public const ulong CuratorSteam = 76561198121410669UL;
        public static bool Curator { get { return Net.Me == CuratorSteam; } }
        private static List<RoutePool.Route> picks;
        private static string PathOf() { return System.IO.Path.Combine(Paths.ConfigPath, Plugin.Guid + ".route-picks.txt"); }

        public static List<RoutePool.Route> All()
        {
            if (picks != null) return picks;
            picks = new List<RoutePool.Route>();
            try
            {
                if (File.Exists(PathOf()))
                    foreach (string raw in File.ReadAllLines(PathOf()))
                    {
                        var f = raw.Split('|');
                        int sp;
                        if (f.Length >= 4 && int.TryParse(f[2], out sp)) picks.Add(new RoutePool.Route { Pool = f[0], Map = f[1], Spawn = sp, Weapon = f[3] });
                    }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Routes: couldn't read your picks (" + e.Message + ")"); }
            return picks;
        }

        public static bool Has(string pool, string map, int spawn, string weapon)
        {
            string k = RouteBoards.Key(pool, map, spawn, weapon);
            foreach (var r in All()) if (r.Key == k) return true;
            return false;
        }

        public static void Toggle(string pool, string map, int spawn, string weapon)
        {
            string k = RouteBoards.Key(pool, map, spawn, weapon);
            var list = All();
            int at = list.FindIndex(r => r.Key == k);
            if (at >= 0) list.RemoveAt(at);
            else list.Add(new RoutePool.Route { Pool = pool, Map = map, Spawn = spawn, Weapon = weapon });
            try
            {
                var lines = new List<string>();
                foreach (var r in list) lines.Add(r.Pool + "|" + r.Map + "|" + r.Spawn.ToString(CultureInfo.InvariantCulture) + "|" + r.Weapon);
                File.WriteAllLines(PathOf(), lines.ToArray());
            }
            catch (Exception e) { Plugin.Log.LogWarning("Routes: couldn't save your picks (" + e.Message + ")"); }
        }
    }

    // Your own best per route on this pc, kept in the config folder: "pool|map|spawn|weapon|ms" a line.
    internal static class RouteRecords
    {
        private static Dictionary<string, int> best;
        private static string PathOf() { return System.IO.Path.Combine(Paths.ConfigPath, Plugin.Guid + ".routes.txt"); }

        private static void Load()
        {
            if (best != null) return;
            best = new Dictionary<string, int>();
            try
            {
                if (!File.Exists(PathOf())) return;
                foreach (string raw in File.ReadAllLines(PathOf()))
                {
                    var f = raw.Split('|');
                    int sp, ms;
                    if (f.Length == 5 && int.TryParse(f[2], out sp) && int.TryParse(f[4], out ms)) best[RouteBoards.Key(f[0], f[1], sp, f[3])] = ms;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Routes: couldn't read your times (" + e.Message + ")"); }
        }

        public static int Best(string pool, string map, int spawn, string weapon)
        {
            Load();
            int ms;
            return best.TryGetValue(RouteBoards.Key(pool, map, spawn, weapon), out ms) ? ms : -1;
        }

        // true when it's a new best
        public static bool Add(string pool, string map, int spawn, string weapon, int ms)
        {
            Load();
            string k = RouteBoards.Key(pool, map, spawn, weapon);
            int had;
            if (best.TryGetValue(k, out had) && had <= ms) return false;
            best[k] = ms;
            try
            {
                var lines = new List<string>();
                foreach (var kv in best) lines.Add(kv.Key + "|" + kv.Value.ToString(CultureInfo.InvariantCulture));
                File.WriteAllLines(PathOf(), lines.ToArray());
            }
            catch (Exception e) { Plugin.Log.LogWarning("Routes: couldn't save your time (" + e.Message + ")"); }
            return true;
        }
    }
}
