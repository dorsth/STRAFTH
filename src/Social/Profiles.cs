// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Networking;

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

        // what strafth.com sends, filled in by JsonUtility (so the compiler never sees them set)
#pragma warning disable CS0649
        [Serializable] public sealed class Best { public string scenario; public float score; public int rank; public int total; public int plays; }
        [Serializable] private sealed class PlayerJson { public string name; public bool banned; public Best[] best; }
        [Serializable] public sealed class BenchRow { public string steam; public int place; public float level; }
        [Serializable] private sealed class BenchJson { public int min; public BenchRow[] rows; }
        [Serializable] public sealed class Hit { public string steam; public string name; }
        [Serializable] private sealed class SearchJson { public Hit[] players; }
#pragma warning restore CS0649

        public sealed class Player
        {
            public State State = State.Loading;
            public string Name;
            public bool Banned;
            public readonly Dictionary<string, Best> Best = new Dictionary<string, Best>();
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
                if (stale) { next.Name = p.Name; next.State = p.State; foreach (var kv in p.Best) next.Best[kv.Key] = kv.Value; }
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
            using (var req = UnityWebRequest.Get(AimTrainer.Leaderboard.Site + "/api/player?steam=" + steam.ToString(CultureInfo.InvariantCulture)))
            {
                req.timeout = 10;
                yield return req.SendWebRequest();
                code = req.responseCode;
                if (req.result == UnityWebRequest.Result.Success || code == 404) body = req.downloadHandler.text;
            }
            p.At = Time.unscaledTime;
            if (code == 404) p.State = State.None;
            else if (body == null) { if (p.State == State.Loading) p.State = State.Failed; }
            else
            {
                try
                {
                    var j = JsonUtility.FromJson<PlayerJson>(body);
                    p.Name = j.name;
                    p.Banned = j.banned;
                    p.Best.Clear();
                    if (j.best != null) foreach (var b in j.best) if (b != null && b.scenario != null) p.Best[b.scenario] = b;
                    p.State = State.Ready;
                }
                catch { p.State = State.Failed; }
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
        public static int BenchMin { get { return benchMin; } }

        private static IEnumerator LoadBench()
        {
            benchLoading = true;
            string body = null;
            using (var req = UnityWebRequest.Get(AimTrainer.Leaderboard.Site + "/api/bench"))
            {
                req.timeout = 10;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) body = req.downloadHandler.text;
            }
            benchLoading = false;
            benchAt = Time.unscaledTime;
            if (body != null)
            {
                try
                {
                    var j = JsonUtility.FromJson<BenchJson>(body);
                    var map = new Dictionary<string, BenchRow>();
                    if (j.rows != null) foreach (var r in j.rows) if (r != null && r.steam != null) map[r.steam] = r;
                    bench = map;
                    benchPlayers = map.Count;
                    benchMin = j.min;
                }
                catch { }
            }
            Version++;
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
                    var j = JsonUtility.FromJson<SearchJson>(body);
                    if (j.players != null) foreach (var h in j.players) if (h != null && ulong.TryParse(h.steam, out _)) hits.Add(h);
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
