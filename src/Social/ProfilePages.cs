// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Steamworks;
using UnityEngine;
using Strafth.AimTrainer;
using Routes_ = Strafth.Routes;

namespace Strafth.Social
{
    // profile: a player (you on the tab, or anyone you open), their benchmark rank and best scores
    internal sealed class ProfilePage : MenuPage
    {
        private readonly ulong id;
        private readonly string hint;
        public ProfilePage(ulong id, string name = null) { this.id = id; hint = name; }

        private bool Me { get { return id != 0 && id == Net.Me; } }

        public override string[] Path
        {
            get
            {
                if (Parent == null) return new[] { "profile" };
                var up = new List<string>(Parent.Path) { DisplayName() };
                return up.ToArray();
            }
        }

        private string DisplayName()
        {
            if (Me) { try { return SteamFriends.GetPersonaName(); } catch { } }
            string n = Friends.IsFriend(id) ? Friends.Name(id) : null;
            if (string.IsNullOrEmpty(n) && Profiles.Get(id).Name != null) n = Profiles.Get(id).Name;
            return string.IsNullOrEmpty(n) ? hint ?? "player" : n;
        }

        public override string Live()
        {
            var sb = new StringBuilder();
            sb.Append(Profiles.Version).Append(Friends.HasFace(id, true) ? 'F' : '-').Append(Cfg.ShareScores.Value ? 'S' : '-');
            if (Me)
            {
                var all = Friends.Online();
                sb.Append(Summary(all));
            }
            else sb.Append(Friends.IsFriend(id) ? 'f' : '-').Append(Friends.InLobby ? 'L' : '-').Append(Friends.Invited(id) ? 'I' : '-');
            return sb.ToString();
        }

        private static string Summary(List<Friends.Friend> all)
        {
            int inGame = 0;
            foreach (var f in all) if (f.InGame) inGame++;
            if (all.Count == 0) return "no one online";
            if (inGame == 0) return all.Count + " online";
            return inGame + " in straftat  ·  " + all.Count + " online";
        }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            // the search reads the two pages it leads to, nothing from strafth.com or Steam
            if (ui.Reading)
            {
                ui.Link("friends", null, () => Child(new FriendsPage()));
                ui.Link("find a player", null, () => Child(new FindPage()));
                return;
            }
            if (id == 0)
            {
                ui.Note("steam isn't running");
                return;
            }
            bool share = Cfg.ShareScores.Value;
            // your own scores from strafth.com only while you share them, otherwise the ones on this pc
            var p = Me && !share ? null : Profiles.Get(id);
            string line = RankLine(p, share, out string rank, out Color rankColor);
            // the picture opens their page on strafth.com (the one they made, else their scores)
            var site = p != null && p.State == Profiles.State.Ready ? p : Profiles.Get(id);
            string url = site.State == Profiles.State.Ready && !string.IsNullOrEmpty(site.Handle) ? Leaderboard.Site + "/" + site.Handle : Leaderboard.PlayerUrl(id);
            ui.Head(Friends.Face(id, true), DisplayName(), line, Buttons(), rank, rankColor, () => Application.OpenURL(url));
            ui.Tiles(Tiles(p));
            // the route trainer at a glance, under the aim trainer's
            var routes = RouteTimes(p);
            if (routes.Count > 0) ui.Tiles(RouteTiles(routes));

            if (Me)
            {
                if (!share)
                    ui.Toggle("share my aim scores", "off hides your scores on strafth.com, on again brings them back", false, v => { Cfg.ShareScores.Value = v; ShareSync.Changed(); });
                ui.Link("friends", Summary(Friends.Online()), () => Child(new FriendsPage()));
                ui.Link("find a player", null, () => Child(new FindPage()));
            }
            Scores(ui, p);
            Routes(ui, p);
            if (p != null && p.State == Profiles.State.Ready)
                ui.Row("strafth.com", "open in browser", () => Application.OpenURL(Leaderboard.PlayerUrl(id)));
        }

        // the line under the name; a benchmark rank comes apart, for its colored box
        private string RankLine(Profiles.Player p, bool share, out string rank, out Color rankColor)
        {
            rank = null;
            rankColor = default(Color);
            if (Me && !share) return "score sharing is off, your ranks need it on";
            if (p.Banned) return "banned from the strafth.com leaderboards";
            var row = Profiles.Bench(id);
            if (row != null)
            {
                rank = Profiles.RankName(row.level);
                rankColor = Profiles.RankColor(row.level);
                return "#" + row.place + " of " + Profiles.BenchPlayers + " on the benchmark";
            }
            // not on the benchmark board yet (it takes BenchMin of the scenarios): the rank from the scores so far
            if (p.State == Profiles.State.Ready && Profiles.BenchReady && Profiles.OwnLevel(p, out float lv, out int played, out int of) && played > 0)
            {
                rank = Profiles.RankName(lv);
                rankColor = Profiles.RankColor(lv);
                return played + " of " + of + " benchmark scenarios played";
            }
            if (p.State == Profiles.State.Failed) return "couldn't reach strafth.com";
            if (p.State == Profiles.State.None) return "no scores on strafth.com yet";
            if (p.State == Profiles.State.Loading || !Profiles.BenchReady) return "loading";
            return "no benchmark rank yet";
        }

        private List<PageUI.RowButton> Buttons()
        {
            if (Me) return null;
            var list = new List<PageUI.RowButton>();
            if (!Friends.IsFriend(id))
            {
                list.Add(new PageUI.RowButton("add friend", () => Friends.AddFriend(id)));
                return list;
            }
            foreach (var f in Friends.Online())
                if (f.Id == id && f.Joinable && !f.InMyLobby)
                {
                    var target = f;
                    list.Add(new PageUI.RowButton("join", () => Friends.Join(target)));
                }
            if (Friends.InLobby)
                list.Add(Friends.Invited(id) ? new PageUI.RowButton("invited", null) : new PageUI.RowButton("invite", () => Friends.Invite(id)));
            return list;
        }

        // a few numbers at a glance: from strafth.com, or what this pc knows while it can't say
        private List<KeyValuePair<string, string>> Tiles(Profiles.Player p)
        {
            // how good: the average place as a share of each board, the best place, the top 10s; how much: the time
            // trained. From strafth.com; "-" for what isn't there yet
            const string none = "-";
            int boards = 0, best = 0, top10 = 0, runs = 0;
            float share = 0f;
            if (p != null && p.State == Profiles.State.Ready)
            {
                foreach (var d in Scenarios.All)
                {
                    if (!p.Best.TryGetValue(d.Id.ToString(), out var b) || b.rank <= 0 || b.total <= 0) continue;
                    boards++;
                    share += (float)b.rank / b.total;
                    runs += b.plays;
                    if (best == 0 || b.rank < best) best = b.rank;
                    if (b.rank <= 10) top10++;
                }
            }
            string average = none;
            if (boards > 0)
            {
                int pct = Mathf.Clamp(Mathf.CeilToInt(share / boards * 100f), 1, 100);
                average = "top " + pct.ToString(CultureInfo.InvariantCulture) + "%";
            }
            // the time trained: what strafth.com has, plus what this pc counted since its last post when it's you; this
            // pc's own count while strafth.com can't say; a minute a run from an older strafth.com
            double seconds;
            if (p != null && p.State == Profiles.State.Ready && p.Trained >= 0) seconds = p.Trained + (Me ? AimTrainer.Trained.Unsent : 0);
            else if (Me && (p == null || p.State != Profiles.State.Ready)) seconds = AimTrainer.Trained.Total;
            else seconds = runs * 60.0;
            string time = none;
            if (seconds >= 1.0)
            {
                int minutes = Mathf.Max(1, (int)(seconds / 60.0));
                time = minutes >= 60 ? (minutes / 60).ToString(CultureInfo.InvariantCulture) + " h " + (minutes % 60).ToString(CultureInfo.InvariantCulture) + " m"
                    : minutes.ToString(CultureInfo.InvariantCulture) + " m";
            }
            return new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("average", average),
                new KeyValuePair<string, string>("best place", best > 0 ? "#" + best : none),
                new KeyValuePair<string, string>("top 10s", boards > 0 ? top10.ToString(CultureInfo.InvariantCulture) : none),
                new KeyValuePair<string, string>("time trained", time),
            };
        }

        // their times on the route trainer's routes (the picked ones), best place first, each opening its map
        // their times on the routes the route trainer has (the picked ones), best place first
        private static List<Profiles.RouteTime> RouteTimes(Profiles.Player p)
        {
            var list = new List<Profiles.RouteTime>();
            if (p == null || p.State != Profiles.State.Ready || p.Routes.Count == 0) return list;
            var picked = new HashSet<string>();
            foreach (var r in Routes_.RoutePool.Picked) picked.Add(r.Pool + "|" + r.Map + "|" + r.Spawn + "|" + r.Weapon);
            foreach (var r in p.Routes) if (picked.Contains(r.Pool + "|" + r.Map + "|" + r.Spawn + "|" + r.Weapon)) list.Add(r);
            list.Sort((a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : b.Total.CompareTo(a.Total));
            return list;
        }

        // like the aim trainer's tiles: the average place, the best, the records, how many routes
        private static List<KeyValuePair<string, string>> RouteTiles(List<Profiles.RouteTime> list)
        {
            float share = 0f;
            int firsts = 0, best = 0;
            foreach (var r in list)
            {
                if (r.Total > 0) share += (float)r.Rank / r.Total;
                if (r.Rank == 1) firsts++;
                if (best == 0 || r.Rank < best) best = r.Rank;
            }
            int pct = Mathf.Clamp(Mathf.CeilToInt(share / list.Count * 100f), 1, 100);
            return new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("route average", "top " + pct.ToString(CultureInfo.InvariantCulture) + "%"),
                new KeyValuePair<string, string>("best route place", "#" + best.ToString(CultureInfo.InvariantCulture)),
                new KeyValuePair<string, string>("route records", firsts.ToString(CultureInfo.InvariantCulture)),
                new KeyValuePair<string, string>("routes run", list.Count.ToString(CultureInfo.InvariantCulture)),
            };
        }

        // the route times as rows, each opening its map
        private void Routes(PageUI ui, Profiles.Player p)
        {
            var list = RouteTimes(p);
            if (list.Count == 0) return;
            ui.Header("routes");
            foreach (var r in list)
            {
                var rt = r;
                string left = Routes_.RoutesPage.MapName(r.Map) + ", spawn " + (r.Spawn + 1) + " to " + Routes_.RouteTrainer.Pretty(r.Weapon);
                string place = "#" + r.Rank.ToString(CultureInfo.InvariantCulture) + " of " + r.Total.ToString(CultureInfo.InvariantCulture);
                ui.Row2(left, Routes_.RouteTrainer.Secs(r.Ms), place, () => Child(new Routes_.RouteMapPage(rt.Pool, rt.Map)), false, r.Rank);
            }
        }

        // best scores by group: from strafth.com with the place on each board, or your own from this pc
        private void Scores(PageUI ui, Profiles.Player p)
        {
            bool local = p == null || (Me && p.State != Profiles.State.Ready);
            if (!local && p.State != Profiles.State.Ready) return;
            var groups = new List<string>(Scenarios.Groups);
            foreach (var d in Scenarios.All) if (!groups.Contains(d.Group)) groups.Add(d.Group);
            foreach (string g in groups)
            {
                bool header = false;
                foreach (var d in Scenarios.All)
                {
                    if (d.Group != g) continue;
                    // the score and its place in two columns (lined up row to row); a score of 0 isn't a result
                    string value, place = null, tier = null;
                    int rank = 0;
                    Color tierColor = default;
                    if (local)
                    {
                        var rec = Records.Get(d.Id);
                        if (Mathf.RoundToInt(rec.High) <= 0) continue;
                        value = "best " + ArenaFeature.Fmt(rec.High);
                    }
                    else
                    {
                        if (!p.Best.TryGetValue(d.Id.ToString(), out var b) || Mathf.RoundToInt(b.score) <= 0) continue;
                        value = ArenaFeature.Fmt(b.score);
                        place = "#" + b.rank.ToString(CultureInfo.InvariantCulture) + " of " + b.total.ToString(CultureInfo.InvariantCulture);
                        rank = b.rank;
                        // the rank this score is worth on the benchmark, in its color (none below the first rank)
                        if (Profiles.ScenarioLevel(d.Id.ToString(), b.score, out float lv) && lv >= 1f) { tier = Profiles.RankName(lv); tierColor = Profiles.RankColor(lv); }
                    }
                    if (!header)
                    {
                        // the group's benchmark rank beside its name, to see at a glance where someone is strong
                        if (!local && Profiles.CategoryLevel(p, g, out float cl) && cl >= 1f) ui.Header(g, Profiles.RankName(cl), Profiles.RankColor(cl));
                        else ui.Header(g);
                        header = true;
                    }
                    var sid = d.Id;
                    ui.Row2(d.Title, value, place, () => ui.Show(TrainerPages.ScenarioPageFor(sid)), false, rank, tier, tierColor);
                }
            }
        }
    }

    // profile / friends: your Steam friends who are online, the ones in STRAFTAT first
    internal sealed class FriendsPage : MenuPage
    {
        public override string[] Path { get { return new[] { "profile", "friends" }; } }

        public override string Live()
        {
            var all = Friends.Online();
            int faces = 0;
            foreach (var f in all) if (Friends.HasFace(f.Id, false)) faces++;
            return Friends.Signature(all) + faces;
        }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            if (ui.Reading) return;
            var all = Friends.Online();
            if (all.Count == 0)
            {
                ui.Note("none of your steam friends are online");
                return;
            }
            if (!Friends.InLobby) ui.Note("make or join a lobby to invite friends");
            bool inGame = false, online = false;
            foreach (var f in all)
            {
                if (f.InGame && !inGame) { ui.Header("in straftat"); inGame = true; }
                if (!f.InGame && !online) { ui.Header("online"); online = true; }
                var friend = f;
                var buttons = new List<PageUI.RowButton>();
                if (f.Joinable && !f.InMyLobby) buttons.Add(new PageUI.RowButton("join", () => Friends.Join(friend)));
                if (Friends.InLobby && !f.InMyLobby)
                    buttons.Add(Friends.Invited(f.Id) ? new PageUI.RowButton("invited", null) : new PageUI.RowButton("invite", () => Friends.Invite(friend.Id)));
                ui.Person(Friends.Face(f.Id, false), f.Name, f.Status, () => ui.Show(Child(new ProfilePage(friend.Id, friend.Name))), buttons, f.HasStrafth ? "strafth" : null);
            }
        }
    }

    // profile / find a player: anyone with scores on strafth.com, by name or Steam profile link
    internal sealed class FindPage : MenuPage
    {
        private static string query = "";
        private bool opened;

        public override string[] Path { get { return new[] { "profile", "find a player" }; } }

        public override string Live()
        {
            int faces = 0;
            foreach (var h in Profiles.Hits) if (ulong.TryParse(h.steam, out ulong id) && Friends.HasFace(id, false)) faces++;
            return Profiles.Version + "|" + faces;
        }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            if (ui.Reading) return;
            ui.Field(new TextBox.Options
            {
                Text = query,
                Icon = true,
                Placeholder = "name or steam profile link",
                Limit = 100,
                Key = "find a player",
                Focus = !opened,
                Changed = q => { query = q; Profiles.Search(q); },
            });
            opened = true;
            if (query.Trim().Length == 0) return;
            var hits = Profiles.Hits;
            if (hits.Count == 0)
            {
                if (Profiles.Searching || Profiles.SearchFor != query.Trim()) ui.Note("searching");
                else if (Profiles.SearchFailed) ui.Note("couldn't reach strafth.com");
                else ui.Note("no one found. only players who share their scores are on strafth.com");
                return;
            }
            foreach (var h in hits)
            {
                if (!ulong.TryParse(h.steam, out ulong id)) continue;
                string name = h.name;
                ui.Person(Friends.Face(id, false), name, id == Net.Me ? "you" : Friends.IsFriend(id) ? "friend" : null,
                    () => ui.Show(Child(new ProfilePage(id, name))));
            }
        }
    }
}
