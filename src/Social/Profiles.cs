// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Networking;
using Newtonsoft.Json.Linq;

namespace Strafth.Social
{
    // What strafth.com knows about players: their best scores, their place on the benchmark, and finding them by
    // name. Read only, asked when a page needs it and kept a minute. Version goes up whenever an answer comes in,
    // so a live page (MenuPage.Live) sees it.
    internal static class Profiles
    {
        // keep in step with RANKS on the site (src/scenarios.js)
        public static readonly string[] Ranks = { "postman", "sewer guy", "fencer", "chef", "pirate", "knight", "stuntman", "racer", "aboubi" };

        public enum State { Loading, Ready, None, Failed }

        // what strafth.com sends
#pragma warning disable CS0649
        [Serializable] public sealed class Best { public string scenario; public float score; public int rank; public int total; public int plays; }
        public sealed class RouteTime { public string Pool, Map, Weapon; public int Spawn, Ms, Rank, Total; }
        [Serializable] public sealed class BenchRow { public string steam; public int place; public float level; }
        [Serializable] public sealed class Hit { public string steam; public string name; }
#pragma warning restore CS0649

        public sealed class Player
        {
            public State State = State.Loading;
            public string Name;
            public bool Banned;
            // seconds trained, -1 when strafth.com didn't say (before 2.0.0's site)
            public int Trained = -1;
            public readonly Dictionary<string, Best> Best = new Dictionary<string, Best>();
            // their page on strafth.com when they made one ("/name"), and their route times with the place on each
            public string Handle;
            public readonly List<RouteTime> Routes = new List<RouteTime>();
            public float At;
        }

        public static int Version { get; private set; }

        private const float Keep = 60f;
        private static readonly Dictionary<ulong, Player> players = new Dictionary<ulong, Player>();
        private static MonoBehaviour runner;

        public static void Init(MonoBehaviour host) { runner = host; }

        // A player's profile, asked for again when it's a minute old. Loading until the answer is in.
        public static Player Get(ulong steam)
        {
            players.TryGetValue(steam, out var p);
            bool stale = p != null && p.State != State.Loading && Time.unscaledTime - p.At > Keep;
            if (p == null || stale)
            {
                var next = new Player();
                if (stale) { next.Name = p.Name; next.State = p.State; next.Trained = p.Trained; foreach (var kv in p.Best) next.Best[kv.Key] = kv.Value; }
                players[steam] = next;
                next.At = Time.unscaledTime;
                p = next;
                Start(LoadPlayer(steam, p));
            }
            return p;
        }

        private static IEnumerator LoadPlayer(ulong steam, Player p)
        {
            string body = null;
            long code = 0;
            using (var req = UnityWebRequest.Get(AimTrainer.Leaderboard.Site + "/api/player?routes=1&steam=" + steam.ToString(CultureInfo.InvariantCulture)))
            {
                req.timeout = 10;
                yield return req.SendWebRequest();
                code = req.responseCode;
                if (req.result == UnityWebRequest.Result.Success || code == 404) body = req.downloadHandler.text;
                else Note("player", req);
            }
            p.At = Time.unscaledTime;
            if (code == 404) p.State = State.None;
            else if (body == null) { if (p.State == State.Loading) p.State = State.Failed; }
            else
            {
                try
                {
                    // read with Json.NET: Unity's own reader left the scores empty
                    var j = JObject.Parse(body);
                    p.Name = (string)j["name"];
                    p.Banned = (bool?)j["banned"] ?? false;
                    p.Trained = (int?)j["trained"] ?? -1;
                    p.Handle = (string)j["handle"];
                    p.Routes.Clear();
                    if (j["routes"] is JArray rts)
                        foreach (var t in rts)
                        {
                            var r = new RouteTime { Pool = (string)t["pool"], Map = (string)t["map"], Weapon = (string)t["weapon"], Spawn = (int?)t["spawn"] ?? -1, Ms = (int?)t["ms"] ?? 0, Rank = (int?)t["rank"] ?? 0, Total = (int?)t["total"] ?? 0 };
                            if (r.Pool != null && r.Map != null && r.Weapon != null && r.Spawn >= 0 && r.Ms > 0) p.Routes.Add(r);
                        }
                    p.Best.Clear();
                    if (j["best"] is JArray arr)
                        foreach (var t in arr)
                        {
                            string sc = (string)t["scenario"];
                            if (sc == null) continue;
                            p.Best[sc] = new Best
                            {
                                scenario = sc, score = (float?)t["score"] ?? 0f, rank = (int?)t["rank"] ?? 0,
                                total = (int?)t["total"] ?? 0, plays = (int?)t["plays"] ?? 0,
                            };
                        }
                    p.State = State.Ready;
                    NoteOnce("player " + steam, "HTTP " + code + ", " + p.Best.Count + " scores, answer: " + (body.Length > 240 ? body.Substring(0, 240) : body), false);
                }
                catch (Exception e) { p.State = State.Failed; NoteOnce("player answer", e.Message); }
            }
            Version++;
        }

        // ---- the benchmark board, one answer for everyone

        private static Dictionary<string, BenchRow> bench;
        private static int benchPlayers, benchMin;
        private static float benchAt = -999f;
        private static bool benchLoading;

        // a player's row on the benchmark, null when they're not on it (or it isn't in yet: see BenchReady)
        public static BenchRow Bench(ulong steam)
        {
            if (!benchLoading && Time.unscaledTime - benchAt > Keep) Start(LoadBench());
            if (bench == null) return null;
            bench.TryGetValue(steam.ToString(CultureInfo.InvariantCulture), out var r);
            return r;
        }

        public static bool BenchReady { get { return bench != null; } }
        public static int BenchPlayers { get { return benchPlayers; } }

        private static IEnumerator LoadBench()
        {
            benchLoading = true;
            string body = null;
            using (var req = UnityWebRequest.Get(AimTrainer.Leaderboard.Site + "/api/bench"))
            {
                req.timeout = 10;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) body = req.downloadHandler.text;
                else Note("benchmark", req);
            }
            benchLoading = false;
            benchAt = Time.unscaledTime;
            if (body != null)
            {
                try
                {
                    var j = JObject.Parse(body);
                    var map = new Dictionary<string, BenchRow>();
                    if (j["rows"] is JArray rows)
                        foreach (var t in rows)
                        {
                            string st = (string)t["steam"];
                            if (st == null) continue;
                            map[st] = new BenchRow { steam = st, place = (int?)t["place"] ?? 0, level = (float?)t["level"] ?? 0f };
                        }
                    bench = map;
                    benchPlayers = map.Count;
                    benchMin = (int?)j["min"] ?? 0;
                    NoteOnce("benchmark", map.Count + " players, min " + benchMin + ", answer starts: " + (body.Length > 160 ? body.Substring(0, 160) : body), false);
                }
                catch (Exception e) { NoteOnce("benchmark answer", e.Message); }
            }
            Version++;
        }

        // ---- a rank from anyone's scores, like the player page on the site: also before they've played enough of
        // the benchmark (BenchMin of them) to get a place on its board

        private static List<KeyValuePair<string, float[]>>[] benchSets;
        private static string[] benchCats;
        private static bool defsLoading;
        private static float defsAt = -999f;

        private static IEnumerator LoadDefs()
        {
            defsLoading = true;
            string body = null;
            using (var req = UnityWebRequest.Get(AimTrainer.Leaderboard.Site + "/api/scenarios"))
            {
                req.timeout = 10;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) body = req.downloadHandler.text;
            }
            defsLoading = false;
            defsAt = Time.unscaledTime;
            if (body != null)
            {
                try
                {
                    var j = JObject.Parse(body);
                    if (j["bench"] is JArray cats && j["scenarios"] is JArray all)
                    {
                        var sets = new List<KeyValuePair<string, float[]>>[cats.Count];
                        for (int c = 0; c < cats.Count; c++)
                        {
                            sets[c] = new List<KeyValuePair<string, float[]>>();
                            foreach (var s in all)
                            {
                                var b = s["bench"] as JObject;
                                if (b == null || (string)b["category"] != (string)cats[c] || !(b["ranks"] is JArray r) || r.Count != Ranks.Length) continue;
                                var ranks = new float[r.Count];
                                for (int i = 0; i < r.Count; i++) ranks[i] = (float)r[i];
                                sets[c].Add(new KeyValuePair<string, float[]>((string)s["id"], ranks));
                            }
                        }
                        benchSets = sets;
                        benchCats = new string[cats.Count];
                        for (int c = 0; c < cats.Count; c++) benchCats[c] = (string)cats[c];
                    }
                }
                catch (System.Exception fail) { Plugin.WarnOnce("Profiles.LoadDefs", fail); }
            }
            Version++;
        }

        private static float LevelOf(float score, float[] ranks)
        {
            if (score < ranks[0]) return Mathf.Max(0f, score / ranks[0]);
            for (int i = 0; i < ranks.Length - 1; i++)
                if (score < ranks[i + 1]) return i + 1 + (score - ranks[i]) / (ranks[i + 1] - ranks[i]);
            return ranks.Length;
        }

        // the rank one benchmark scenario's score is worth, false for a scenario that isn't on the benchmark (or before
        // the benchmark's scenarios are in)
        public static bool ScenarioLevel(string id, float score, out float level)
        {
            level = 0f;
            if (benchSets == null) return false;
            foreach (var set in benchSets)
                foreach (var kv in set)
                    if (kv.Key == id) { level = LevelOf(score, kv.Value); return true; }
            return false;
        }

        // the player's level in one benchmark category (clicking, tracking, switching), unplayed ones as 0
        public static bool CategoryLevel(Player p, string category, out float level)
        {
            level = 0f;
            if (benchSets == null || benchCats == null || p == null || p.State != State.Ready) return false;
            for (int c = 0; c < benchSets.Length && c < benchCats.Length; c++)
            {
                if (benchCats[c] != category || benchSets[c].Count == 0) continue;
                float sum = 0f;
                foreach (var kv in benchSets[c]) if (p.Best.TryGetValue(kv.Key, out var b)) sum += LevelOf(b.score, kv.Value);
                level = sum / benchSets[c].Count;
                return true;
            }
            return false;
        }

        // the player's benchmark level from their scores (unplayed scenarios count as 0), false until the benchmark's
        // scenarios are in
        public static bool OwnLevel(Player p, out float level, out int played, out int of)
        {
            level = 0f; played = 0; of = 0;
            if (benchSets == null)
            {
                if (!defsLoading && Time.unscaledTime - defsAt > 30f) Start(LoadDefs());
                return false;
            }
            if (p == null || p.State != State.Ready) return false;
            float sum = 0f;
            int cats = 0;
            foreach (var set in benchSets)
            {
                if (set.Count == 0) continue;
                float c = 0f;
                foreach (var kv in set)
                {
                    of++;
                    if (!p.Best.TryGetValue(kv.Key, out var b)) continue;
                    played++;
                    c += LevelOf(b.score, kv.Value);
                }
                sum += c / set.Count;
                cats++;
            }
            if (cats == 0) return false;
            level = sum / cats;
            return true;
        }

        // a request that didn't work, in the log once per kind (so a profile that stays empty can be looked into)
        private static readonly HashSet<string> noted = new HashSet<string>();
        private static void Note(string what, UnityWebRequest req) { NoteOnce(what, req.responseCode + " " + req.error); }
        private static void NoteOnce(string what, string why, bool warn = true)
        {
            if (!noted.Add(what)) return;
            if (warn) Plugin.Log.LogWarning("strafth.com " + what + ": " + why);
            else Plugin.Log.LogInfo("strafth.com " + what + ": " + why);
        }

        // each rank's color, the same as on strafth.com (postman to aboubi)
        private static readonly Color[] RankColors =
        {
            new Color32(0x91, 0xb9, 0xdf, 0xff), new Color32(0xc3, 0xb5, 0x78, 0xff), new Color32(0xc2, 0xd9, 0xb9, 0xff),
            new Color32(0xef, 0x9c, 0x87, 0xff), new Color32(0x45, 0xcc, 0xc0, 0xff), new Color32(0x86, 0xb4, 0xff, 0xff),
            new Color32(0xec, 0x90, 0xd4, 0xff), new Color32(0xe9, 0x47, 0x43, 0xff), new Color32(0xb5, 0xf7, 0xb7, 0xff),
        };

        public static Color RankColor(float level)
        {
            int top = Mathf.Min(Ranks.Length, Mathf.FloorToInt(level));
            return top >= 1 ? RankColors[top - 1] : new Color(0.6f, 0.6f, 0.6f, 1f);
        }

        // "knight", from a benchmark level (1 is the first rank)
        public static string RankName(float level)
        {
            int top = Mathf.Min(Ranks.Length, Mathf.FloorToInt(level));
            return top >= 1 ? Ranks[top - 1] : "unranked";
        }

        // ---- finding players by name or Steam link

        public static string SearchFor { get; private set; } = "";
        public static List<Hit> Hits { get; private set; } = new List<Hit>();
        public static bool Searching { get; private set; }
        public static bool SearchFailed { get; private set; }
        private static string pending;
        private static float pendingAt;

        // asked as you type: sent once you stop for a moment
        public static void Search(string q)
        {
            q = (q ?? "").Trim();
            if (q == SearchFor && pending == null) return;
            pending = q;
            pendingAt = Time.unscaledTime + 0.35f;
            if (q.Length == 0) { pending = null; SearchFor = ""; Hits = new List<Hit>(); SearchFailed = false; Version++; }
        }

        // the runner calls this every frame: nothing to do unless a search is waiting
        public static void Tick()
        {
            if (pending == null || Time.unscaledTime < pendingAt || Searching) return;
            string q = pending;
            pending = null;
            Start(LoadSearch(q));
        }

        private static IEnumerator LoadSearch(string q)
        {
            Searching = true;
            Version++;
            string body = null;
            using (var req = UnityWebRequest.Get(AimTrainer.Leaderboard.Site + "/api/search?q=" + UnityWebRequest.EscapeURL(q)))
            {
                req.timeout = 10;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) body = req.downloadHandler.text;
            }
            Searching = false;
            SearchFor = q;
            SearchFailed = body == null;
            var hits = new List<Hit>();
            if (body != null)
            {
                try
                {
                    var j = JObject.Parse(body);
                    if (j["players"] is JArray ps)
                        foreach (var t in ps)
                        {
                            string st = (string)t["steam"];
                            if (st != null && ulong.TryParse(st, out _)) hits.Add(new Hit { steam = st, name = (string)t["name"] });
                        }
                }
                catch { SearchFailed = true; }
            }
            Hits = hits;
            Version++;
        }

        private static void Start(IEnumerator job)
        {
            if (runner == null) return;
            runner.StartCoroutine(job);
        }
    }
}
