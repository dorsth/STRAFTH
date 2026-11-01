// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using Strafth.AimTrainer;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

namespace Strafth.Routes
{
    // Ghosts on a route (2.0.5): a see-through body running a best run beside you, from the same spawn, on the same clock.
    // Two at most: your own best (kept on this pc with its path when you set it, else read from strafth.com) and another
    // player's (the record by default; a name on the route's leaderboard in the menu picks theirs instead). Only on your
    // screen, nothing in the game is touched: no collision, nobody else sees them.
    internal static class Ghosts
    {
        public static BepInEx.Configuration.ConfigEntry<bool> Mine, Others;

        public static void BindConfig(BepInEx.Configuration.ConfigFile c)
        {
            Mine = c.Bind("Route trainer", "Ghost of your best", true, "A ghost runs your best time on the route beside you.");
            Others = c.Bind("Route trainer", "Ghost of another player", true, "A ghost runs another player's time beside you: the record, or whoever you pick on the route's leaderboard.");
        }

        // a run: its time and where it was every 50 ms (metres)
        internal sealed class Run
        {
            public int Ms;
            public string Name;
            public readonly List<float> T = new List<float>();
            public readonly List<Vector3> P = new List<Vector3>();

            public static Run Parse(string path, int ms, string name)
            {
                var r = new Run { Ms = ms, Name = name };
                foreach (string s in (path ?? "").Split(';'))
                {
                    var f = s.Split(',');
                    int t, x, y, z;
                    if (f.Length != 4 || !int.TryParse(f[0], out t) || !int.TryParse(f[1], out x) || !int.TryParse(f[2], out y) || !int.TryParse(f[3], out z)) continue;
                    if (r.T.Count > 0 && t / 1000f <= r.T[r.T.Count - 1]) continue;
                    r.T.Add(t / 1000f);
                    r.P.Add(new Vector3(x / 100f, y / 100f, z / 100f));
                }
                return r.T.Count >= 2 ? r : null;
            }

            // where it was at t (between two samples, in a straight line)
            public Vector3 At(float t, out Vector3 dir)
            {
                int n = T.Count;
                dir = Vector3.zero;
                if (t <= T[0]) return P[0];
                if (t >= T[n - 1]) return P[n - 1];
                int lo = 0, hi = n - 1;
                while (hi - lo > 1) { int m = (lo + hi) / 2; if (T[m] <= t) lo = m; else hi = m; }
                dir = P[hi] - P[lo];
                return Vector3.Lerp(P[lo], P[hi], (t - T[lo]) / Mathf.Max(0.0001f, T[hi] - T[lo]));
            }

            public float End { get { return T[T.Count - 1]; } }
        }

        // ---------------------------------------------------------- your own, on this pc

        private static string Dir() { return Path.Combine(Paths.ConfigPath, Plugin.Guid + ".ghosts"); }
        private static string FileOf(string pool, string map, int spawn, string weapon)
        {
            string k = pool + "_" + map + "_" + spawn + "_" + weapon;
            foreach (char c in Path.GetInvalidFileNameChars()) k = k.Replace(c, '-');
            return Path.Combine(Dir(), k + ".txt");
        }

        public static void SaveMine(string pool, string map, int spawn, string weapon, int ms, string path)
        {
            try
            {
                Directory.CreateDirectory(Dir());
                File.WriteAllText(FileOf(pool, map, spawn, weapon), ms.ToString(CultureInfo.InvariantCulture) + "\n" + path);
            }
            catch (Exception e) { Plugin.Log.LogInfo("Routes: couldn't keep your ghost (" + e.Message + ")"); }
            mineRun = null;
            mineKey = null;
        }

        private static Run LoadMine(string pool, string map, int spawn, string weapon)
        {
            try
            {
                string f = FileOf(pool, map, spawn, weapon);
                if (!File.Exists(f)) return null;
                string[] parts = File.ReadAllText(f).Split(new[] { '\n' }, 2);
                int ms;
                if (parts.Length < 2 || !int.TryParse(parts[0].Trim(), out ms)) return null;
                return Run.Parse(parts[1], ms, "you");
            }
            catch { return null; }
        }

        // ---------------------------------------------------------- from strafth.com

        // the player picked on each route's leaderboard (none: the record)
        private static readonly Dictionary<string, ulong> picked = new Dictionary<string, ulong>();
        private static readonly Dictionary<string, Run> fetched = new Dictionary<string, Run>();
        private static readonly HashSet<string> asking = new HashSet<string>();

        public static ulong Picked(string pool, string map, int spawn, string weapon)
        {
            ulong s;
            return picked.TryGetValue(RouteBoards.Key(pool, map, spawn, weapon), out s) ? s : 0UL;
        }

        // a name clicked on the leaderboard: race them (again: back to the record)
        public static void Pick(string pool, string map, int spawn, string weapon, ulong steam)
        {
            string k = RouteBoards.Key(pool, map, spawn, weapon);
            if (picked.ContainsKey(k) && picked[k] == steam) picked.Remove(k);
            else picked[k] = steam;
            if (RouteTrainer.Map == map && RouteTrainer.Spawn == spawn && RouteTrainer.Weapon == weapon) Refresh();
        }

        // the player whose ghost runs: the one picked, else the record holder (not you: yours is the other ghost)
        public static ulong Other(string pool, string map, int spawn, string weapon)
        {
            ulong s = Picked(pool, map, spawn, weapon);
            if (s != 0) return s;
            var b = RouteBoards.Get(pool, map, spawn, weapon);
            foreach (var r in b.Rows) if (r.Steam != Net.Me) return r.Steam;
            return 0;
        }

        private static Run Fetched(string pool, string map, int spawn, string weapon, ulong steam)
        {
            if (steam == 0 || Plugin.I == null) return null;
            string k = RouteBoards.Key(pool, map, spawn, weapon) + "|" + steam;
            Run r;
            if (fetched.TryGetValue(k, out r)) return r;
            if (asking.Add(k))
            {
                string url = Leaderboard.Site + "/api/routes/ghost?pool=" + pool + "&map=" + Uri.EscapeDataString(map) + "&spawn=" + spawn + "&weapon=" + Uri.EscapeDataString(weapon) + "&steam=" + steam.ToString(CultureInfo.InvariantCulture);
                Plugin.I.StartCoroutine(Fetch(url, text =>
                {
                    asking.Remove(k);
                    Run got = null;
                    if (text != null)
                    {
                        string[] parts = text.Split(new[] { '\n' }, 2);
                        var head = parts[0].Split('|');
                        int ms;
                        if (parts.Length == 2 && head.Length >= 2 && int.TryParse(head[0], out ms)) got = Run.Parse(parts[1].Trim(), ms, head[1]);
                    }
                    // (kept even when there's none, so it isn't asked for every run; a new pick asks again)
                    fetched[k] = got;
                    Refresh();
                }));
            }
            return null;
        }

        private static IEnumerator Fetch(string url, Action<string> done)
        {
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = 15;
                yield return req.SendWebRequest();
                done(req.result == UnityWebRequest.Result.Success ? req.downloadHandler.text : null);
            }
        }

        // ---------------------------------------------------------- on the map

        private static Run mineRun, otherRun;
        private static string mineKey;
        private static string pool, map, weapon;
        private static int spawn = -1;
        private static Body mineBody, otherBody;
        private static float height = 1.8f, radius = 0.35f;
        private static Vector3 offset = new Vector3(0f, 0.9f, 0f);

        // a run is about to start: the ghosts for its route, at the spawn, sized like you
        public static void Ready(string pl, string mp, int sp, string wp, FirstPersonController p)
        {
            pool = pl; map = mp; spawn = sp; weapon = wp;
            try
            {
                var cc = p != null ? (p.characterController != null ? p.characterController : p.GetComponent<CharacterController>()) : null;
                if (cc != null)
                {
                    float s = Mathf.Abs(p.transform.lossyScale.y);
                    height = Mathf.Max(0.5f, cc.height * s);
                    radius = Mathf.Clamp(cc.radius * Mathf.Abs(p.transform.lossyScale.x), 0.15f, 0.6f);
                    offset = p.transform.rotation * Vector3.Scale(cc.center, p.transform.lossyScale);
                }
            }
            catch { }
            Refresh();
        }

        // the runs for the route, again (a new best, a pick, a download in)
        public static void Refresh()
        {
            if (map == null) return;
            string key = RouteBoards.Key(pool, map, spawn, weapon);
            if (mineKey != key) { mineKey = key; mineRun = LoadMine(pool, map, spawn, weapon); }
            Run mine = Mine != null && Mine.Value ? (mineRun ?? Fetched(pool, map, spawn, weapon, Net.Me)) : null;
            Run other = Others != null && Others.Value ? Fetched(pool, map, spawn, weapon, Other(pool, map, spawn, weapon)) : null;
            otherRun = other;
            if (mine != null && mineRun == null) mineRun = mine;
            if (Mine == null || !Mine.Value) mine = null;
            Show(ref mineBody, mine, false);
            Show(ref otherBody, other, true);
        }

        private static void Show(ref Body b, Run r, bool other)
        {
            if (r == null) { if (b != null) b.Hide(); return; }
            if (b == null || !b.Alive) b = new Body(other);
            b.Set(r, height, radius);
        }

        // every frame on the route: where the ghosts are at the run's time (-1: before it starts, at the spawn), or gone
        public static void Frame(bool on, float t)
        {
            Run mine = Mine != null && Mine.Value ? mineRun : null;
            Run other = Others != null && Others.Value ? otherRun : null;
            if (mineBody != null) mineBody.Place(on && mine != null ? mine : null, t, offset);
            if (otherBody != null) otherBody.Place(on && other != null ? other : null, t, offset);
        }

        public static void Clear()
        {
            if (mineBody != null) mineBody.Hide();
            if (otherBody != null) otherBody.Hide();
        }

        // one ghost: a see-through capsule with the name over it
        private sealed class Body
        {
            private readonly GameObject root, capsule;
            private readonly TextMeshPro label;
            private readonly Material mat;
            private readonly Color color;
            private Run run;
            public bool Alive { get { return root != null; } }

            public Body(bool other)
            {
                color = other ? new Color(1f, 0.82f, 0.35f, 0.32f) : new Color(1f, 1f, 1f, 0.26f);
                root = new GameObject("ST_RouteGhost");
                UnityEngine.Object.DontDestroyOnLoad(root);
                capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                var col = capsule.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.Destroy(col);
                capsule.transform.SetParent(root.transform, false);
                var mr = capsule.GetComponent<MeshRenderer>();
                mat = new Material(Duels.Shields.LineMaterial()) { color = color, renderQueue = 3100 };
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var lg = new GameObject("name");
                lg.transform.SetParent(root.transform, false);
                label = lg.AddComponent<TextMeshPro>();
                label.alignment = TextAlignmentOptions.Center;
                label.fontSize = 2.2f;
                label.color = new Color(color.r, color.g, color.b, 0.8f);
                label.enableWordWrapping = false;
                root.SetActive(false);
            }

            public void Set(Run r, float height, float radius)
            {
                run = r;
                capsule.transform.localScale = new Vector3(radius * 2f, height / 2f, radius * 2f);
                label.transform.localPosition = new Vector3(0f, height / 2f + 0.35f, 0f);
                label.text = (r.Name ?? "") + "  " + RouteTrainer.Secs(r.Ms);
            }

            public void Place(Run r, float t, Vector3 offset)
            {
                if (r == null || r != run) { if (root.activeSelf) root.SetActive(false); return; }
                // a moment at the end, holding the weapon where it was picked up, then gone
                if (t > r.End + 1.5f) { if (root.activeSelf) root.SetActive(false); return; }
                Vector3 dir;
                Vector3 at = r.At(Mathf.Max(0f, t), out dir);
                root.transform.position = at + offset;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.0001f) root.transform.rotation = Quaternion.LookRotation(dir);
                var cam = Camera.main;
                if (cam != null) label.transform.rotation = Quaternion.LookRotation(label.transform.position - cam.transform.position);
                if (!root.activeSelf) root.SetActive(true);
            }

            public void Hide() { if (root != null && root.activeSelf) root.SetActive(false); }
        }
    }
}
