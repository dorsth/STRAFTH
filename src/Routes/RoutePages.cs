// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Steamworks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Strafth.AimTrainer;

namespace Strafth.Routes
{
    // Posts a timed route to strafth.com, signed like an aim trainer run, with the path it took.
    internal static class RoutePost
    {
        // what strafth.com said about the last run, for the hud and the menu
        public static string Line;
        private static float lastAt = -100f;

        public static void Post(string pool, string map, int spawn, string weapon, int ms, string pathText)
        {
            if (Plugin.I == null || Net.Me == 0) return;
            Plugin.I.StartCoroutine(Send(pool, map, spawn, weapon, ms, pathText));
        }

        private static IEnumerator Send(string pool, string map, int spawn, string weapon, int ms, string pathText)
        {
            Line = "posting to strafth.com";
            // strafth.com takes one every 2 seconds
            float wait = 2.2f - (Time.realtimeSinceStartup - lastAt);
            if (wait > 0f) yield return new WaitForSecondsRealtime(wait);
            string token = Leaderboard.PcToken();
            string me = Net.Me.ToString(CultureInfo.InvariantCulture);
            string name = "";
            try { name = SteamFriends.GetPersonaName(); } catch { }
            string ticket = null;
            HAuthTicket handle = HAuthTicket.Invalid;
            yield return Leaderboard.WebTicket((t, h) => { ticket = t; handle = h; });
            var sb = new StringBuilder("{");
            Leaderboard.JsonField(sb, "steam", me, true);
            Leaderboard.JsonField(sb, "token", token, true);
            Leaderboard.JsonField(sb, "name", name, true);
            Leaderboard.JsonField(sb, "version", Plugin.Version, true);
            Leaderboard.JsonField(sb, "pool", pool, true);
            Leaderboard.JsonField(sb, "map", map, true);
            Leaderboard.JsonField(sb, "spawn", spawn.ToString(CultureInfo.InvariantCulture), false);
            Leaderboard.JsonField(sb, "weapon", weapon, true);
            Leaderboard.JsonField(sb, "ms", ms.ToString(CultureInfo.InvariantCulture), false);
            Leaderboard.JsonField(sb, "pathz", Leaderboard.Zip(pathText) ?? "", true);
            if (ticket != null)
            {
                Leaderboard.JsonField(sb, "steamticket", ticket, true);
                uint app = 0u;
                try { app = SteamUtils.GetAppID().m_AppId; } catch { }
                Leaderboard.JsonField(sb, "appid", app.ToString(CultureInfo.InvariantCulture), false);
            }
            string what = string.Join("|", me, pool, map, spawn.ToString(CultureInfo.InvariantCulture), weapon, ms.ToString(CultureInfo.InvariantCulture), RunLog.Sha(pathText));
            Leaderboard.JsonField(sb, "sig", RunLog.Sign(token, what), true);
            sb.Length--;
            sb.Append('}');
            string reply = null;
            using (var req = new UnityWebRequest(Leaderboard.Site + "/api/routes/run", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(sb.ToString()));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 15;
                lastAt = Time.realtimeSinceStartup;
                yield return req.SendWebRequest();
                reply = req.downloadHandler != null ? req.downloadHandler.text : null;
            }
            if (handle != HAuthTicket.Invalid) Leaderboard.DoneWithTicket(handle);
            int rank = Num(reply, "rank"), total = Num(reply, "total");
            if (rank > 0 && total > 0) Line = (reply.Contains("\"improved\":true") ? "new best on strafth.com: #" : "strafth.com: still #") + rank + " of " + total;
            else
            {
                string err = Err(reply);
                Line = err != null ? "strafth.com: " + err : "strafth.com can't be reached";
                Plugin.Log.LogInfo("Routes: post failed (" + (reply ?? "no answer") + ")");
            }
            RouteBoards.Get(pool, map, spawn, weapon, fresh: true);
            RouteBoards.GetMap(pool, map, fresh: true);
            if (Shell.IsOpen) Shell.I.Rebuild();
        }

        private static int Num(string json, string key)
        {
            if (string.IsNullOrEmpty(json)) return 0;
            var m = System.Text.RegularExpressions.Regex.Match(json, "\"" + key + "\":(\\d+)");
            int v;
            return m.Success && int.TryParse(m.Groups[1].Value, out v) ? v : 0;
        }

        private static string Err(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            var m = System.Text.RegularExpressions.Regex.Match(json, "\"error\":\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : null;
        }
    }

    // ---------------------------------------------------------- menu: play, route trainer

    // The 2v2 cup maps that have picked routes. Hovering a map shows its picture on the side.
    internal sealed class RoutesPage : MenuPage
    {
        public override string[] Path { get { return new[] { "play", "route trainer" }; } }
        public override bool InSearch { get { return false; } }
        public override bool HasSide { get { return true; } }
        public override string Live() { return RoutePool.Version + "|" + RouteTrainer.ScanQueue.Count; }

        public const string Pool = "2v2";

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            if (ui.Reading) return;
            RoutePool.Ask();
            List<RoutePool.MapEntry> maps;
            if (!RoutePool.Maps.TryGetValue(Pool, out maps) || maps.Count == 0)
            {
                ui.Text(RoutePool.Loading ? "loading the map pool" : RoutePool.Failed ? "strafth.com can't be reached" : "there's no 2v2 map pool right now",
                    18f, UI.Mix(0.5f), PageUI.Pad, ui.Y, PageUI.CW, 30f);
                return;
            }
            ui.Text("the routes that matter on the 2v2 cup maps: spawn to a weapon, against the clock. pick a map, then a route", 16f, UI.Mix(0.55f), PageUI.Pad, ui.Y, PageUI.CW - PageUI.Pad, 26f);
            ui.Y += 34f;
            var shown = new List<RoutePool.MapEntry>();
            foreach (var m in maps) if (RoutePicks.Curator || RoutePool.RoutesOn(Pool, m.Map).Count > 0) shown.Add(m);
            if (shown.Count == 0)
            {
                ui.Text(RoutePool.Loading ? "loading" : "no routes picked yet", 18f, UI.Mix(0.5f), PageUI.Pad, ui.Y, PageUI.CW, 30f);
                return;
            }
            if (RoutePicks.Curator)
            {
                int unread = 0;
                foreach (var m in maps) if (RouteMaps.Get(m.Map) == null) unread++;
                if (RouteTrainer.ScanQueue.Count > 0) { ui.Text("reading the maps, " + RouteTrainer.ScanQueue.Count + " to go", 16f, UI.Mix(0.6f), PageUI.Pad, ui.Y, PageUI.CW, 26f); ui.Y += 34f; }
                else if (unread > 0) { ui.Button("read the " + unread + " unread 2v2 maps (only you see this)", 0f, 520f, () => ScanUnread(), filled: true); ui.Y += 8f; }
            }
            string scene = SceneManager.GetActiveScene().name;
            var list = ui.List();
            ui.FillList(list, () =>
            {
                foreach (var m in shown)
                {
                    var e = m;
                    int n = RoutePool.RoutesOn(Pool, e.Map).Count;
                    string right = (Game.InExploration && scene == e.Map ? "you're here  ·  " : "") + (n == 0 ? "no routes yet" : n + (n == 1 ? " route" : " routes"));
                    ui.Link(MapName(e.Map), right, () => Child(new RouteMapPage(Pool, e.Map)), RouteTrainer.Map == e.Map);
                    var row = ui.Root.GetChild(ui.Root.childCount - 1);
                    row.gameObject.AddComponent<MapHover>().Map = e.Map;
                }
            });
            if (picFor == null || !shown.Exists(m => m.Map == picFor)) picFor = shown.Exists(m => m.Map == RouteTrainer.Map) ? RouteTrainer.Map : shown[0].Map;
            ShowPic(picFor);
        }

        // the curator's scan of every 2v2 map not read yet
        public static void ScanUnread()
        {
            List<RoutePool.MapEntry> maps;
            if (!RoutePool.Maps.TryGetValue(Pool, out maps)) return;
            var todo = new List<string>();
            foreach (var m in maps) if (RouteMaps.Get(m.Map) == null) todo.Add(m.Map);
            RouteTrainer.Scan(todo);
        }

        // ---- the picture on the side

        private static string picFor;
        private static RawImage pic;
        private static TextMeshProUGUI picName, picInfo;
        private static readonly Dictionary<string, Texture2D> pics = new Dictionary<string, Texture2D>();

        // the game's own map picture (the one its map list shows)
        public static Texture2D Picture(string map)
        {
            Texture2D t;
            if (pics.TryGetValue(map, out t)) return t;
            try { t = Resources.Load<Texture2D>("MapSprites/" + map); } catch { t = null; }
            pics[map] = t;
            return t;
        }

        public override void BuildSide(PageUI ui)
        {
            const float W = Shell.SideW, Pad = 18f;
            pic = UI.Node("map picture", ui.Root).gameObject.AddComponent<RawImage>();
            pic.raycastTarget = false;
            UI.At(pic.rectTransform, Pad, Pad, W - Pad * 2f, (W - Pad * 2f) * 9f / 16f);
            picName = ui.Text("", 22f, UI.Txt, Pad, Pad + (W - Pad * 2f) * 9f / 16f + 12f, W - Pad * 2f, 32f);
            picInfo = ui.Text("", 16f, UI.Mix(0.55f), Pad, Pad + (W - Pad * 2f) * 9f / 16f + 46f, W - Pad * 2f, 26f);
            if (picFor != null) ShowPic(picFor);
        }

        public static void ShowPic(string map)
        {
            picFor = map;
            if (pic == null) return;
            const float W = Shell.SideW, Pad = 18f;
            var t = Picture(map);
            pic.texture = t;
            pic.enabled = t != null;
            float w = W - Pad * 2f, h = t != null && t.width > 0 ? w * t.height / t.width : w * 9f / 16f;
            UI.At(pic.rectTransform, Pad, Pad, w, h);
            if (picName != null) { picName.text = MapName(map); UI.At(picName.rectTransform, Pad, Pad + h + 12f, w, 32f); }
            if (picInfo != null)
            {
                var routes = RoutePool.RoutesOn(Pool, map);
                var sb = new StringBuilder();
                foreach (var r in routes) { if (sb.Length > 0) sb.Append('\n'); sb.Append(RouteMapPage.Label(r)); }
                picInfo.text = sb.Length > 0 ? sb.ToString() : "no routes yet";
                UI.At(picInfo.rectTransform, Pad, Pad + h + 46f, w, 26f * Mathf.Max(1, routes.Count));
            }
        }

        internal sealed class MapHover : MonoBehaviour, IPointerEnterHandler
        {
            public string Map;
            public void OnPointerEnter(PointerEventData e) { if (Map != picFor) ShowPic(Map); }
        }

        public static string MapName(string scene)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < scene.Length; i++)
            {
                char c = scene[i];
                if (c == '_') { sb.Append(' '); continue; }
                if (i > 0 && char.IsUpper(c) && char.IsLower(scene[i - 1])) sb.Append(' ');
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString().Trim();
        }
    }

    // One map: its spawns on top, the routes from the picked one under them (just the weapon, the spawn is above).
    // Click a route and you're in it (the map opens first if you're not on it). Your best and the record on each; the
    // map's picture and the route's board beside. Dorsth also picks the routes here, without opening the map.
    internal sealed class RouteMapPage : MenuPage
    {
        private readonly string pool, map;
        public RouteMapPage(string pool, string map) { this.pool = pool; this.map = map; }
        public override string[] Path { get { return new[] { "play", "route trainer", RoutesPage.MapName(map) }; } }
        public override bool InSearch { get { return false; } }
        public override bool HasSide { get { return true; } }
        public override string Live() { return RouteBoards.Version + "|" + RoutePool.Version + "|" + (RoutePost.Line ?? "") + "|" + RouteTrainer.Spawn + RouteTrainer.Weapon + "|" + RouteTrainer.ScanQueue.Count; }

        public static string Label(RoutePool.Route r)
        {
            return r.Label ?? "spawn " + (r.Spawn + 1) + " to " + RouteTrainer.Pretty(r.Weapon);
        }

        // the spawn picked on each map
        private static readonly Dictionary<string, int> picked = new Dictionary<string, int>();

        private int Selected(List<int> spawns)
        {
            int sp;
            if (picked.TryGetValue(map, out sp) && spawns.Contains(sp)) return sp;
            if (RouteTrainer.Map == map && spawns.Contains(RouteTrainer.Spawn)) return RouteTrainer.Spawn;
            return spawns.Count > 0 ? spawns[0] : -1;
        }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            if (ui.Reading) return;
            RoutePool.Ask();
            var routes = RoutePool.RoutesOn(pool, map);
            var info = RouteMaps.Get(map);
            bool curate = RoutePicks.Curator;
            // the spawns to show: the ones with routes, or every spawn for the curator once the map is known
            var spawns = new List<int>();
            if (curate && info != null) for (int i = 0; i < info.Spawns; i++) spawns.Add(i);
            else foreach (var r in routes) if (!spawns.Contains(r.Spawn)) spawns.Add(r.Spawn);
            spawns.Sort();
            ui.Text("click a route to go.  " + PageUI.KeyLabel(Cfg.RestartKey.Value.MainKey) + " restarts it, dying does too", 16f, UI.Mix(0.55f), PageUI.Pad, ui.Y, PageUI.CW - PageUI.Pad, 26f);
            ui.Y += 34f;
            if (!string.IsNullOrEmpty(RoutePost.Line) && RouteTrainer.Map == map) { ui.Text(RoutePost.Line, 16f, UI.Mix(0.6f), PageUI.Pad, ui.Y, PageUI.CW, 26f); ui.Y += 34f; }
            if (spawns.Count == 0)
            {
                if (!curate) { ui.Text("no routes picked on this map yet", 18f, UI.Mix(0.5f), PageUI.Pad, ui.Y, PageUI.CW, 30f); return; }
                ui.Text(RouteTrainer.ScanQueue.Count > 0 ? "reading the maps, " + RouteTrainer.ScanQueue.Count + " to go" : "this map hasn't been read yet: its spawns and weapons are read once, then you can pick routes without opening it",
                    16f, UI.Mix(0.5f), PageUI.Pad, ui.Y, PageUI.CW - PageUI.Pad, 50f);
                ui.Y += 58f;
                if (RouteTrainer.ScanQueue.Count == 0) ui.Button("read the 2v2 maps", 0f, 320f, () => RoutesPage.ScanUnread(), filled: true);
                return;
            }
            int sel = Selected(spawns);
            // the spawns: one row of buttons
            {
                const float gap = 6f;
                int n = Mathf.Min(spawns.Count, 12);
                float w = Mathf.Min(90f, (PageUI.CW - gap * (n - 1)) / n), x = 0f;
                for (int i = 0; i < n; i++)
                {
                    int k = spawns[i];
                    bool has = routes.Exists(r => r.Spawn == k);
                    var b = UI.Btn(ui.Root, "spawn " + (k + 1), 18f, () => { picked[map] = k; ui.Rebuild(); }, filled: sel == k);
                    UI.At((RectTransform)b.transform, x, ui.Y, w, PageUI.RowH);
                    UI.Center(b);
                    if (curate && !has && sel != k) b.GetComponentInChildren<TextMeshProUGUI>().color = UI.Mix(0.45f);
                    x += w + gap;
                }
                ui.Y += PageUI.Step + 4f;
            }
            var recs = RouteBoards.GetMap(pool, map);
            bool any = false;
            foreach (var route in routes)
            {
                if (route.Spawn != sel) continue;
                any = true;
                var r = route;
                int mine = RouteRecords.Best(pool, map, r.Spawn, r.Weapon);
                int site;
                if (recs.Mine.TryGetValue(r.Spawn + "|" + r.Weapon, out site) && (mine < 0 || site < mine)) mine = site;
                RouteBoards.Record rec = null;
                foreach (var x in recs.Records) if (x.Spawn == r.Spawn && x.Weapon == r.Weapon) { rec = x; break; }
                string right = (mine > 0 ? "best " + RouteTrainer.Secs(mine) : "no time yet") + (rec != null ? "  ·  record " + RouteTrainer.Secs(rec.Ms) : "");
                ui.Row(r.Label ?? RouteTrainer.Pretty(r.Weapon), right, () => RouteTrainer.Go(r), RouteTrainer.Map == map && RouteTrainer.Spawn == r.Spawn && RouteTrainer.Weapon == r.Weapon);
            }
            if (!any) { ui.Text("no routes from this spawn yet", 16f, UI.Mix(0.5f), PageUI.Pad, ui.Y, PageUI.CW, 26f); ui.Y += 34f; }
            if (curate && info != null) Curate(ui, info, sel);
        }

        // Dorsth only: every weapon on the map (after the cup's swaps), a click puts the route from the picked spawn on
        // the list or takes it off. Kept on this pc and shown above right away; strafth.com's list is updated by hand.
        private void Curate(PageUI ui, RouteMaps.Info info, int sel)
        {
            ui.Header("pick routes from spawn " + (sel + 1) + " (only you see this)");
            var entry = RoutePool.Find(pool, map);
            foreach (string wpn in RouteTrainer.Weapons(entry, info.Items))
            {
                string wp = wpn;
                bool on = RoutePicks.Has(pool, map, sel, wp);
                bool site = RoutePool.Picked.Exists(r => r.Pool == pool && r.Map == map && r.Spawn == sel && r.Weapon == wp);
                string right = site ? "on strafth.com's list" : on ? "picked" : "add";
                ui.Row(RouteTrainer.Pretty(wp), right, () => { if (!site) { RoutePicks.Toggle(pool, map, sel, wp); ui.Rebuild(); } }, on || site);
            }
        }

        public override void BuildSide(PageUI ui)
        {
            const float W = Shell.SideW, Pad = 18f, RowH = 40f;
            float y = Pad;
            var t = RoutesPage.Picture(map);
            if (t != null)
            {
                var img = UI.Node("map picture", ui.Root).gameObject.AddComponent<RawImage>();
                img.texture = t;
                img.raycastTarget = false;
                float h = (W - Pad * 2f) * t.height / Mathf.Max(1, t.width);
                UI.At(img.rectTransform, Pad, y, W - Pad * 2f, h);
                y += h + 14f;
            }
            // the route you're on, else the first one from the picked spawn
            var routes = RoutePool.RoutesOn(pool, map);
            var spawns = new List<int>();
            foreach (var r in routes) if (!spawns.Contains(r.Spawn)) spawns.Add(r.Spawn);
            spawns.Sort();
            int sel = Selected(spawns);
            RoutePool.Route route = null;
            foreach (var r in routes)
            {
                if (r.Spawn != sel) continue;
                if (route == null) route = r;
                if (RouteTrainer.Map == map && r.Spawn == RouteTrainer.Spawn && r.Weapon == RouteTrainer.Weapon) { route = r; break; }
            }
            ui.Text("leaderboard", 22f, UI.Txt, Pad, y, 200f, 34f);
            y += 40f;
            if (route == null) { ui.Text("no routes here yet", 16f, UI.Mix(0.5f), Pad, y, W - Pad * 2f, 30f); return; }
            ui.Text(Label(route), 16f, UI.Mix(0.6f), Pad, y, W - Pad * 2f, 26f);
            y += 32f;
            var b = RouteBoards.Get(pool, map, route.Spawn, route.Weapon);
            if (b.Rows.Count == 0)
            {
                ui.Text(b.Loading ? "loading" : b.Failed ? "strafth.com can't be reached" : "no times on this route yet", 16f, UI.Mix(0.5f), Pad, y, W - Pad * 2f, 30f);
                return;
            }
            ulong me = Net.Me;
            for (int i = 0; i < b.Rows.Count && i < 10; i++)
            {
                var r = b.Rows[i];
                Color c = r.Steam == me ? UI.Txt : UI.Mix(0.75f);
                var place = PageUI.Podium(i + 1);
                ui.Text("#" + (i + 1), 16f, place ?? UI.Mix(0.5f), Pad, y, 40f, RowH);
                var n = ui.Text(r.Name ?? "", 17f, c, Pad + 44f, y, W - Pad * 2f - 44f - 80f, RowH);
                n.enableWordWrapping = false;
                n.overflowMode = TextOverflowModes.Ellipsis;
                ui.Text(RouteTrainer.Secs(r.Ms), 17f, c, W - Pad - 80f, y, 80f, RowH, TextAlignmentOptions.Right);
                y += RowH;
            }
        }
    }
}
