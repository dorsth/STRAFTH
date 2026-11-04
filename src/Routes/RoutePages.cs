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
        private static bool sending;
        private static float sendingAt;

        // the ticket strafth.com gave when the run started (its clock, to tell a slowed game), and when it was asked for
        private static string ticket;
        public static void AskTicket()
        {
            ticket = null;
            if (Plugin.I == null || (RouteTrainer.ShareTimes != null && !RouteTrainer.ShareTimes.Value)) return;
            Plugin.I.StartCoroutine(GetTicket());
        }

        private static IEnumerator GetTicket()
        {
            using (var req = UnityWebRequest.Get(Leaderboard.Site + "/api/routes/ticket"))
            {
                req.timeout = 10;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) ticket = req.downloadHandler.text.Trim();
            }
        }

        public static void Post(string pool, string map, int spawn, string weapon, int ms, string pathText, string log)
        {
            if (Plugin.I == null || Net.Me == 0) return;
            // shared on its own setting, apart from the aim trainer's scores
            if (RouteTrainer.ShareTimes != null && !RouteTrainer.ShareTimes.Value) { Line = "not posted: sharing route times is off"; return; }
            string t = ticket;
            ticket = null;
            // under the #1 time as last read: "new record!" now, not when strafth.com answers (that can take a while)
            int top = RouteBoards.KnownTop(pool, map, spawn, weapon);
            saidRecord = top >= 0 && (top == 0 || ms < top);
            if (saidRecord) { try { Announcer.Say(Announcer.Line.NewRecord, 10, "record", 5f); } catch { } }
            Plugin.I.StartCoroutine(Send(pool, map, spawn, weapon, ms, pathText, log, t));
        }

        // the run's "new record!" already played when it ended
        private static bool saidRecord;

        private static IEnumerator Send(string pool, string map, int spawn, string weapon, int ms, string pathText, string log, string runTicket)
        {
            bool said = saidRecord;
            Line = "posting to strafth.com";
            // one at a time: two quick runs in a row used to post together, and strafth.com turned the second away
            while (sending && Time.realtimeSinceStartup - sendingAt < 40f) yield return null;
            sending = true;
            sendingAt = Time.realtimeSinceStartup;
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
            Leaderboard.JsonField(sb, "log", log ?? "", true);
            // the training time counted since the last post (aim trainer and route trainer together), for the profile
            int trained = Trained.Unsent;
            Leaderboard.JsonField(sb, "trained", trained.ToString(CultureInfo.InvariantCulture), false);
            if (!string.IsNullOrEmpty(runTicket)) Leaderboard.JsonField(sb, "ticket", runTicket, true);
            if (ticket != null)
            {
                Leaderboard.JsonField(sb, "steamticket", ticket, true);
                uint app = 0u;
                try { app = SteamUtils.GetAppID().m_AppId; } catch { }
                Leaderboard.JsonField(sb, "appid", app.ToString(CultureInfo.InvariantCulture), false);
            }
            // (the log signed too, so it's the one this run made)
            string what = string.Join("|", me, pool, map, spawn.ToString(CultureInfo.InvariantCulture), weapon, ms.ToString(CultureInfo.InvariantCulture), RunLog.Sha(pathText), RunLog.Sha(log ?? ""));
            Leaderboard.JsonField(sb, "sig", RunLog.Sign(token, what), true);
            sb.Length--;
            sb.Append('}');
            string reply = null;
            byte[] body = Encoding.UTF8.GetBytes(sb.ToString());
            for (int tries = 0; tries < 2; tries++)
            {
                // too soon after the last one: once more, after the wait
                if (tries > 0) yield return new WaitForSecondsRealtime(2.5f);
                using (var req = new UnityWebRequest(Leaderboard.Site + "/api/routes/run", "POST"))
                {
                    req.uploadHandler = new UploadHandlerRaw(body);
                    req.downloadHandler = new DownloadHandlerBuffer();
                    req.SetRequestHeader("Content-Type", "application/json");
                    req.timeout = 15;
                    lastAt = Time.realtimeSinceStartup;
                    yield return req.SendWebRequest();
                    reply = req.downloadHandler != null ? req.downloadHandler.text : null;
                }
                if (reply == null || !reply.Contains("slow down")) break;
            }
            sending = false;
            if (handle != HAuthTicket.Invalid) Leaderboard.DoneWithTicket(handle);
            int rank = Num(reply, "rank"), total = Num(reply, "total");
            bool improved = reply != null && reply.Contains("\"improved\":true");
            if (reply != null && (reply.Contains("\"held\":true") || (rank > 0 && total > 0))) Trained.Sent(trained);
            if (reply != null && reply.Contains("\"held\":true")) Line = "strafth.com: held for a look before it goes on the leaderboard";
            else if (rank > 0 && total > 0)
            {
                Line = (improved ? "new best on strafth.com: #" : "strafth.com: still #") + rank + " of " + total;
                // a new #1: the announcer's new record, like the aim trainer
                if (improved && rank == 1 && !said) { try { Announcer.Say(Announcer.Line.NewRecord, 10, "record", 5f); } catch { } }
            }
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

    // The cup maps that have picked routes, 2v2 or 1v1 (a switch at the top). Hovering a map shows its picture on the side.
    internal sealed class RoutesPage : MenuPage
    {
        // the maps without routes yet, for picking (Dorsth only)
        private readonly bool others;
        public RoutesPage() { }
        public RoutesPage(bool others) { this.others = others; }
        public override string[] Path { get { return others ? new[] { "play", "route trainer", "other maps" } : new[] { "play", "route trainer" }; } }
        public override bool InSearch { get { return false; } }
        public override bool HasSide { get { return true; } }
        public override string Live() { return RoutePool.Version.ToString(CultureInfo.InvariantCulture); }

        // the cup pool shown, 2v2 or 1v1 (kept while the game runs)
        public static string Pool = "2v2";

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            if (ui.Reading) return;
            RoutePool.Ask();
            // the two cup pools, side by side
            {
                const float gap = 6f, w = 120f;
                float x = 0f;
                foreach (string p in new[] { "2v2", "1v1" })
                {
                    string pick = p;
                    var b = UI.Btn(ui.Root, p, 20f, () => { Pool = pick; picFor = null; ui.Rebuild(); }, filled: Pool == p);
                    UI.At((RectTransform)b.transform, x, ui.Y, w, PageUI.RowH);
                    UI.Center(b);
                    x += w + gap;
                }
                ui.Y += PageUI.Step + 4f;
            }
            List<RoutePool.MapEntry> maps;
            if (!RoutePool.Maps.TryGetValue(Pool, out maps) || maps.Count == 0)
            {
                ui.Text(RoutePool.Loading ? "loading" : RoutePool.Failed ? "strafth.com can't be reached" : "no " + Pool + " map pool right now", 20f, UI.Dim, PageUI.Pad, ui.Y, PageUI.CW, 30f);
                return;
            }
            // the maps with routes; the rest only for picking (Dorsth), behind a link at the bottom
            var shown = new List<RoutePool.MapEntry>();
            foreach (var m in maps) if ((RoutePool.RoutesOn(Pool, m.Map).Count > 0) != others) shown.Add(m);
            // A to Z by the name shown
            shown.Sort((x, y) => string.CompareOrdinal(MapName(x.Map), MapName(y.Map)));
            if (shown.Count == 0)
            {
                ui.Text(others ? "every map has routes" : "no routes yet", 20f, UI.Dim, PageUI.Pad, ui.Y, PageUI.CW, 30f);
                // (the curator can still pick some on this pool's maps)
                if (RoutePicks.Curator && !others) { ui.Y += 40f; ui.Link("pick routes on other maps", null, () => Child(new RoutesPage(true))); }
                return;
            }
            var list = ui.List();
            ui.FillList(list, () =>
            {
                foreach (var m in shown)
                {
                    var e = m;
                    int n = RoutePool.RoutesOn(Pool, e.Map).Count;
                    ui.Link(MapName(e.Map), n == 0 ? null : n.ToString(CultureInfo.InvariantCulture), () => Child(new RouteMapPage(Pool, e.Map)), RouteTrainer.Map == e.Map);
                    var row = ui.Root.GetChild(ui.Root.childCount - 1);
                    row.gameObject.AddComponent<MapHover>().Map = e.Map;
                }
                if (RoutePicks.Curator && !others) ui.Link("pick routes on other maps", null, () => Child(new RoutesPage(true)));
            });
            if (picFor == null || !shown.Exists(m => m.Map == picFor)) picFor = shown.Exists(m => m.Map == RouteTrainer.Map) ? RouteTrainer.Map : shown[0].Map;
            ShowPic(picFor);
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

        // the pictures of the maps with routes, loaded in the background once the list is known, so they're there
        // before the page opens
        private static bool preloading;
        public static void Preload()
        {
            if (preloading || Plugin.I == null) return;
            List<RoutePool.MapEntry> maps;
            if (!RoutePool.Maps.TryGetValue(Pool, out maps) || maps.Count == 0) return;
            preloading = true;
            Plugin.I.StartCoroutine(PreloadAll(new List<RoutePool.MapEntry>(maps)));
        }

        private static System.Collections.IEnumerator PreloadAll(List<RoutePool.MapEntry> maps)
        {
            foreach (var m in maps)
            {
                if (pics.ContainsKey(m.Map) || RoutePool.RoutesOn(Pool, m.Map).Count == 0) continue;
                var req = Resources.LoadAsync<Texture2D>("MapSprites/" + m.Map);
                yield return req;
                if (!pics.ContainsKey(m.Map)) pics[m.Map] = req.asset as Texture2D;
            }
        }

        public override void BuildSide(PageUI ui)
        {
            const float W = Shell.SideW, Pad = 18f;
            pic = UI.Node("map picture", ui.Root).gameObject.AddComponent<RawImage>();
            pic.raycastTarget = false;
            // hidden until it has a picture (an empty one shows as a white box)
            pic.enabled = false;
            UI.At(pic.rectTransform, Pad, Pad, W - Pad * 2f, (W - Pad * 2f) * 9f / 16f);
            picName = ui.Text("", 22f, UI.Txt, Pad, Pad + (W - Pad * 2f) * 9f / 16f + 12f, W - Pad * 2f, 32f);
            picInfo = ui.Text("", 17f, UI.Dim, Pad, Pad + (W - Pad * 2f) * 9f / 16f + 46f, W - Pad * 2f, 26f);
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
                picInfo.text = sb.ToString();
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
        public override string Live() { return RouteBoards.Version + "|" + RoutePool.Version + "|" + (RoutePost.Line ?? "") + "|" + RouteTrainer.Spawn + RouteTrainer.Weapon + "|" + (RouteMaps.Get(map) != null) + "|" + RoutePicks.All().Count; }

        public static string Label(RoutePool.Route r)
        {
            return r.Label ?? "spawn " + (r.Spawn + 1) + " to " + RouteTrainer.Pretty(r.Weapon);
        }

        // the spawn picked on each map
        private static readonly Dictionary<string, int> picked = new Dictionary<string, int>();
        // the route last hovered on each map ("spawn|weapon"): its board is the one on the side
        private static readonly Dictionary<string, string> hovered = new Dictionary<string, string>();

        internal sealed class RouteHover : MonoBehaviour, IPointerEnterHandler
        {
            public string Map, Key;
            public PageUI Ui;
            public void OnPointerEnter(PointerEventData e)
            {
                string was;
                if (hovered.TryGetValue(Map, out was) && was == Key) return;
                hovered[Map] = Key;
                Ui.RebuildSide();
            }
        }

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
            bool curate = RoutePicks.Curator && info != null;
            // the spawns to show: the ones with routes, or every spawn for the curator
            var spawns = new List<int>();
            if (curate) for (int i = 0, n = pool == "1v1" ? info.Spawns1 : info.Spawns; i < n; i++) spawns.Add(i);
            else foreach (var r in routes) if (!spawns.Contains(r.Spawn)) spawns.Add(r.Spawn);
            spawns.Sort();
            if (spawns.Count == 0) { ui.Text(RoutePool.Loading ? "loading" : "no routes yet", 20f, UI.Dim, PageUI.Pad, ui.Y, PageUI.CW, 30f); return; }
            int sel = Selected(spawns);
            // the spawns: one row of buttons
            {
                const float gap = 6f;
                int n = Mathf.Min(spawns.Count, 12);
                float w = Mathf.Min(120f, (PageUI.CW - gap * (n - 1)) / n), x = 0f;
                for (int i = 0; i < n; i++)
                {
                    int k = spawns[i];
                    var b = UI.Btn(ui.Root, "spawn " + (k + 1), 20f, () => { picked[map] = k; ui.Rebuild(); }, filled: sel == k);
                    UI.At((RectTransform)b.transform, x, ui.Y, w, PageUI.RowH);
                    UI.Center(b);
                    x += w + gap;
                }
                ui.Y += PageUI.Step + 4f;
            }
            var recs = RouteBoards.GetMap(pool, map);
            // by name, not in the order they were picked (the weapon's own name first: revolver, then 2x revolver)
            routes = new List<RoutePool.Route>(routes);
            routes.Sort((a, b) => string.Compare(a.Label ?? RouteTrainer.SortKey(a.Weapon), b.Label ?? RouteTrainer.SortKey(b.Weapon), StringComparison.OrdinalIgnoreCase));
            foreach (var route in routes)
            {
                if (route.Spawn != sel) continue;
                var r = route;
                int mine = RouteRecords.Best(pool, map, r.Spawn, r.Weapon);
                int site;
                if (recs.Mine.TryGetValue(r.Spawn + "|" + r.Weapon, out site) && (mine < 0 || site < mine)) mine = site;
                var row = ui.Row(r.Label ?? RouteTrainer.Pretty(r.Weapon), mine > 0 ? RouteTrainer.Secs(mine) : null, () => RouteTrainer.Go(r),
                    RouteTrainer.Map == map && RouteTrainer.Spawn == r.Spawn && RouteTrainer.Weapon == r.Weapon);
                // hovering a route shows its leaderboard on the side, without opening it
                var hover = row.gameObject.AddComponent<RouteHover>();
                hover.Map = map; hover.Key = r.Spawn + "|" + r.Weapon; hover.Ui = ui;
            }
            if (curate) Curate(ui, info, sel);
        }

        // Dorsth only: every weapon on the map (after the cup's swaps); a click puts the route from the picked spawn on
        // the list or takes it off. Kept on this pc and shown above right away; strafth.com's list is updated by hand.
        private void Curate(PageUI ui, RouteMaps.Info info, int sel)
        {
            ui.Header("add routes");
            var entry = RoutePool.Find(pool, map);
            var offer = RouteTrainer.Weapons(entry, info.Items);
            offer.Sort((a, b) => string.Compare(RouteTrainer.SortKey(a), RouteTrainer.SortKey(b), StringComparison.OrdinalIgnoreCase));
            foreach (string wpn in offer)
            {
                string wp = wpn;
                bool site = RoutePool.Picked.Exists(r => r.Pool == pool && r.Map == map && r.Spawn == sel && r.Weapon == wp);
                bool on = site || RoutePicks.Has(pool, map, sel, wp);
                // (one that ships with the mod or is on strafth.com's list can't be taken off here: it's in the release)
                ui.Row(RouteTrainer.Pretty(wp), site ? "in the release" : on ? "added" : null, () => { if (!site) { RoutePicks.Toggle(pool, map, sel, wp); ui.Rebuild(); } }, on);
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
            // the route hovered last, else the one you're on, else the first one from the picked spawn
            var routes = RoutePool.RoutesOn(pool, map);
            var spawns = new List<int>();
            foreach (var r in routes) if (!spawns.Contains(r.Spawn)) spawns.Add(r.Spawn);
            spawns.Sort();
            int sel = Selected(spawns);
            RoutePool.Route route = null;
            string hov;
            hovered.TryGetValue(map, out hov);
            RoutePool.Route first = null, on = null, over = null;
            foreach (var r in routes)
            {
                if (r.Spawn != sel) continue;
                if (first == null) first = r;
                if (hov != null && r.Spawn + "|" + r.Weapon == hov) over = r;
                if (RouteTrainer.Map == map && r.Spawn == RouteTrainer.Spawn && r.Weapon == RouteTrainer.Weapon) on = r;
            }
            route = over ?? on ?? first;
            ui.Text("leaderboard", 22f, UI.Txt, Pad, y, 200f, 34f);
            y += 40f;
            if (route == null) { ui.Text("no routes yet", 17f, UI.Dim, Pad, y, W - Pad * 2f, 30f); return; }
            ui.Text(Label(route), 17f, UI.Dim, Pad, y, W - Pad * 2f, 26f);
            y += 32f;
            var b = RouteBoards.Get(pool, map, route.Spawn, route.Weapon);
            if (b.Rows.Count == 0)
            {
                ui.Text(b.Loading ? "loading" : b.Failed ? "strafth.com can't be reached" : "no times yet", 17f, UI.Dim, Pad, y, W - Pad * 2f, 30f);
                return;
            }
            ulong me = Net.Me;
            // the ghost you race: the record, or a name clicked here (click it again: back to the record)
            ulong ghost = Ghosts.Others != null && Ghosts.Others.Value ? Ghosts.Other(pool, map, route.Spawn, route.Weapon) : 0UL;
            for (int i = 0; i < b.Rows.Count && i < 10; i++)
            {
                var r = b.Rows[i];
                Color c = r.Steam == me ? UI.Txt : UI.Mix(0.75f);
                var place = PageUI.Podium(i + 1);
                bool racing = r.Steam == ghost;
                // the ghost you race: marked like a picked row anywhere in the menu (0: none)
                if (racing) UI.At(UI.Accent(ui.Root).rectTransform, Pad - 8f, y + 2f, W - Pad * 2f + 16f, RowH - 4f);
                // the whole row is the button, yours too: a faint fill on hover
                if (Ghosts.Others != null && Ghosts.Others.Value)
                {
                    var bg = UI.Panel(ui.Root, new Color(1f, 1f, 1f, 0.001f), UI.RoundSmall);
                    UI.At(bg.rectTransform, Pad - 8f, y + 2f, W - Pad * 2f + 16f, RowH - 4f);
                    bg.raycastTarget = true;
                    var btn = bg.gameObject.AddComponent<Button>();
                    btn.targetGraphic = bg;
                    btn.transition = Selectable.Transition.ColorTint;
                    var cb = btn.colors;
                    cb.normalColor = Color.white;
                    cb.highlightedColor = new Color(1f, 1f, 1f, 60f);
                    cb.pressedColor = new Color(1f, 1f, 1f, 90f);
                    cb.selectedColor = Color.white;
                    cb.colorMultiplier = 1f;
                    btn.colors = cb;
                    ulong who = r.Steam;
                    var rt = route;
                    btn.onClick.AddListener(() => { Ghosts.Pick(pool, map, rt.Spawn, rt.Weapon, who); ui.Rebuild(); });
                }
                ui.Text("#" + (i + 1), 16f, place ?? UI.Mix(0.5f), Pad, y, 40f, RowH).raycastTarget = false;
                var n = ui.Text((r.Name ?? "") + (racing ? "  <size=13><color=#" + ColorUtility.ToHtmlStringRGB(UI.Dim) + ">ghost</color></size>" : ""), 17f, c, Pad + 44f, y, W - Pad * 2f - 44f - 80f, RowH);
                n.enableWordWrapping = false;
                n.overflowMode = TextOverflowModes.Ellipsis;
                n.richText = true;
                n.raycastTarget = false;
                ui.Text(RouteTrainer.Secs(r.Ms), 17f, c, W - Pad - 80f, y, 80f, RowH, TextAlignmentOptions.Right).raycastTarget = false;
                y += RowH;
            }
        }
    }
}
