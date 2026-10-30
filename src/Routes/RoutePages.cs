// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Steamworks;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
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

    // ---------------------------------------------------------- menu: play, routes

    internal sealed class RoutesPage : MenuPage
    {
        public override string[] Path { get { return new[] { "play", "routes" }; } }
        public override bool InSearch { get { return false; } }
        public override string Live() { return RoutePool.Version.ToString(CultureInfo.InvariantCulture); }

        private static string pool = "1v1";

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            if (ui.Reading) return;
            RoutePool.Ask();
            // the pool tabs, the picked one filled
            const float gap = 8f;
            float w = (PageUI.CW - gap) / 2f, x = 0f;
            foreach (string p in RoutePool.Pools)
            {
                string pick = p;
                List<RoutePool.MapEntry> l;
                int n = RoutePool.Maps.TryGetValue(p, out l) ? l.Count : 0;
                var b = UI.Btn(ui.Root, p + " map pool  " + n, 20f, () => { pool = pick; ui.Rebuild(); }, filled: pool == p);
                UI.At((RectTransform)b.transform, x, ui.Y, w, PageUI.RowH);
                UI.Center(b);
                x += w + gap;
            }
            ui.Y += PageUI.Step + 4f;
            List<RoutePool.MapEntry> maps;
            if (!RoutePool.Maps.TryGetValue(pool, out maps) || maps.Count == 0)
            {
                ui.Text(RoutePool.Loading ? "loading the map pool" : RoutePool.Failed ? "strafth.com can't be reached" : "there's no " + pool + " map pool right now",
                    18f, UI.Mix(0.5f), PageUI.Pad, ui.Y, PageUI.CW, 30f);
                return;
            }
            ui.Text("from spawn to a weapon, against the clock. the cup's weapon swaps, solo, as host", 16f, UI.Mix(0.55f), PageUI.Pad, ui.Y, PageUI.CW - PageUI.Pad, 26f);
            ui.Y += 34f;
            string scene = SceneManager.GetActiveScene().name;
            var list = ui.List();
            ui.FillList(list, () =>
            {
                foreach (var m in maps)
                {
                    var e = m;
                    string swaps = e.Swaps.Count == 0 ? "no swaps" : e.Swaps.Count + (e.Swaps.Count == 1 ? " swap" : " swaps");
                    ui.Link(MapName(e.Map), (Game.InExploration && scene == e.Map ? "you're here  ·  " : "") + swaps, () => Child(new RouteMapPage(e.Pool, e.Map)), RouteTrainer.Map == e.Map && RouteTrainer.Pool == e.Pool);
                }
            });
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

    // One map: open it, pick a spawn and a weapon, start. Your best and the record on each; the route's board beside.
    internal sealed class RouteMapPage : MenuPage
    {
        private readonly string pool, map;
        public RouteMapPage(string pool, string map) { this.pool = pool; this.map = map; }
        public override string[] Path { get { return new[] { "play", "routes", RoutesPage.MapName(map) }; } }
        public override bool InSearch { get { return false; } }
        public override bool HasSide { get { return true; } }
        public override string Live() { return RouteBoards.Version + "|" + (RoutePost.Line ?? "") + "|" + SceneManager.GetActiveScene().name; }

        private bool Here { get { return Game.InExploration && !Game.InMainMenu && SceneManager.GetActiveScene().name == map; } }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            if (ui.Reading) return;
            if (!Here)
            {
                ui.Text("routes are timed on the map itself, alone in explore mode.", 18f, UI.Mix(0.6f), PageUI.Pad, ui.Y, PageUI.CW - PageUI.Pad, 30f);
                ui.Y += 40f;
                string why;
                if (Game.InMainMenu && Game.CanEnterExplore(out why))
                    ui.Button("open " + RoutesPage.MapName(map), 0f, 320f, () =>
                    {
                        RouteTrainer.Pool = pool; RouteTrainer.Map = map;
                        if (Game.EnterExplore(map)) Shell.I.Close(byUser: false);
                    }, filled: true);
                else ui.Text("go back to the main menu to open it from here", 16f, UI.Mix(0.5f), PageUI.Pad, ui.Y, PageUI.CW, 26f);
                return;
            }
            RouteTrainer.Pool = pool;
            RouteTrainer.Map = map;
            string why2;
            var entry = RouteTrainer.Here(out why2);
            if (entry == null) { ui.Text(why2, 18f, UI.Mix(0.6f), PageUI.Pad, ui.Y, PageUI.CW, 30f); return; }
            var spawns = RouteTrainer.Spawns(pool);
            var weapons = RouteTrainer.Weapons(entry);
            if (RouteTrainer.Spawn >= spawns.Length) RouteTrainer.Spawn = -1;
            if (RouteTrainer.Weapon != null && !weapons.Contains(RouteTrainer.Weapon)) RouteTrainer.Weapon = null;
            if (RouteTrainer.Spawn < 0 && spawns.Length > 0) RouteTrainer.Spawn = 0;
            if (RouteTrainer.Weapon == null && weapons.Count > 0) RouteTrainer.Weapon = weapons[0];

            var recs = RouteBoards.GetMap(pool, map);
            // the spawns: one row of buttons
            ui.Header("spawn");
            if (spawns.Length == 0) { ui.Text("no spawns found on this map", 16f, UI.Mix(0.5f), PageUI.Pad, ui.Y, PageUI.CW, 26f); ui.Y += 34f; }
            else
            {
                const float gap = 6f;
                int n = Mathf.Min(spawns.Length, 12);
                float w = (PageUI.CW - gap * (n - 1)) / n, x = 0f;
                for (int i = 0; i < n; i++)
                {
                    int k = i;
                    var b = UI.Btn(ui.Root, (i + 1).ToString(CultureInfo.InvariantCulture), 20f, () => { RouteTrainer.Spawn = k; ui.Rebuild(); }, filled: RouteTrainer.Spawn == i);
                    UI.At((RectTransform)b.transform, x, ui.Y, w, PageUI.RowH);
                    UI.Center(b);
                    x += w + gap;
                }
                ui.Y += PageUI.Step + 4f;
            }
            ui.Button("start  (" + PageUI.KeyLabel(Cfg.RestartKey.Value.MainKey) + ")", 0f, 320f, () => { if (RouteTrainer.I != null) RouteTrainer.I.StartRun(); }, filled: true);
            if (!string.IsNullOrEmpty(RoutePost.Line)) { ui.Text(RoutePost.Line, 16f, UI.Mix(0.6f), 340f, ui.Y - PageUI.Step, PageUI.CW - 340f, PageUI.RowH); }
            ui.Header("weapon", null);
            var list = ui.List();
            ui.FillList(list, () =>
            {
                foreach (string wpn in weapons)
                {
                    string w = wpn;
                    int mine = RouteRecords.Best(pool, map, RouteTrainer.Spawn, w);
                    int site;
                    if (recs.Mine.TryGetValue(RouteTrainer.Spawn + "|" + w, out site) && (mine < 0 || site < mine)) mine = site;
                    RouteBoards.Record rec = null;
                    foreach (var r in recs.Records) if (r.Spawn == RouteTrainer.Spawn && r.Weapon == w) { rec = r; break; }
                    string right = (mine > 0 ? "best " + RouteTrainer.Secs(mine) : "no time yet") + (rec != null ? "  ·  record " + RouteTrainer.Secs(rec.Ms) : "");
                    ui.Row(RouteTrainer.Pretty(w), right, () => { RouteTrainer.Weapon = w; ui.Rebuild(); }, RouteTrainer.Weapon == w);
                }
            });
        }

        public override void BuildSide(PageUI ui)
        {
            const float W = Shell.SideW, Pad = 18f, RowH = 40f;
            ui.Text("leaderboard", 22f, UI.Txt, Pad, 16f, 200f, 34f);
            UI.At(UI.Panel(ui.Root, UI.Tint(0.15f)).rectTransform, 0f, 64f, W, 1f);
            if (!Here || RouteTrainer.Spawn < 0 || RouteTrainer.Weapon == null)
            {
                ui.Text(Here ? "pick a spawn and a weapon" : "open the map to see its routes", 16f, UI.Mix(0.5f), Pad, 84f, W - Pad * 2f, 30f);
                return;
            }
            ui.Text("spawn " + (RouteTrainer.Spawn + 1) + " to " + RouteTrainer.Pretty(RouteTrainer.Weapon), 16f, UI.Mix(0.6f), Pad, 72f, W - Pad * 2f, 26f);
            var b = RouteBoards.Get(pool, map, RouteTrainer.Spawn, RouteTrainer.Weapon);
            if (b.Rows.Count == 0)
            {
                ui.Text(b.Loading ? "loading" : b.Failed ? "strafth.com can't be reached" : "no times on this route yet", 16f, UI.Mix(0.5f), Pad, 106f, W - Pad * 2f, 30f);
                return;
            }
            float y = 104f;
            ulong me = Net.Me;
            for (int i = 0; i < b.Rows.Count && i < 12; i++)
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
