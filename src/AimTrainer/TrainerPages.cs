// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Strafth.AimTrainer
{
    // play / aim trainer: the scenarios, each with its page, best score and last runs.
    internal static class TrainerPages
    {
        public static void SetStatText(TextMeshProUGUI t, string v) { t.text = v; }
        // The page of one scenario, with play, group and back set up as if you'd clicked your way there.
        public static MenuPage ScenarioPageFor(ScenarioId id)
        {
            var d = Scenarios.Get(id);
            var tab = ArenaFeature.PlayTab;
            MenuPage parent = new PlayPage { Tab = tab };
            parent = new SinglePlayerPage { Tab = tab, Parent = parent };
            return new ScenarioPage(id) { Tab = tab, Parent = parent };
        }
    }

    // play / aim trainer: every scenario in one list, and buttons at the top to show only clicking, tracking or
    // switching.
    internal sealed class SinglePlayerPage : MenuPage
    {
        public override string[] Path { get { return new[] { "play", "aim trainer" }; } }
        // the search lists the scenarios itself
        public override bool InSearch { get { return false; } }

        // the filter picked, kept while the game runs (null shows them all); and only the benchmark's scenarios
        private static string filter;
        private static bool benchOnly;

        // the list as shown: A to Z by name (the m2000 and sawed off ones last), the benchmark's only when that's ticked
        private static List<ScenarioDef> Shown(string group)
        {
            var l = new List<ScenarioDef>();
            foreach (var d in Scenarios.All)
            {
                if (group != null && d.Group != group) continue;
                if (benchOnly && !Scenarios.Benchmark.Contains(d.Id)) continue;
                l.Add(d);
            }
            l.Sort((a, b) =>
            {
                int la = Scenarios.Last.Contains(a.Id) ? 1 : 0, lb = Scenarios.Last.Contains(b.Id) ? 1 : 0;
                return la != lb ? la - lb : string.Compare(SortKey(a), SortKey(b), System.StringComparison.OrdinalIgnoreCase);
            });
            return l;
        }

        // A to Z, except the ar scenarios come right after the smith ones
        private static string SortKey(ScenarioDef d)
        {
            return d.Title.StartsWith("ar ", System.StringComparison.OrdinalIgnoreCase) ? "smith\uffff" + d.Title : d.Title;
        }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            if (ui.Reading) return;
            // the filters, one row of equal buttons: the picked one filled in
            var names = new string[Scenarios.Groups.Length + 1];
            names[0] = null;
            for (int i = 0; i < Scenarios.Groups.Length; i++) names[i + 1] = Scenarios.Groups[i];
            // (narrower, with the benchmark checkbox at the end of the row)
            const float gap = 8f, boxW = 170f;
            float w = (PageUI.CW - boxW - gap * names.Length) / names.Length, x = 0f;
            foreach (string n in names)
            {
                string pick = n;
                int count = Shown(n).Count;
                var b = UI.Btn(ui.Root, (n ?? "all") + "  " + count, 20f, () => { filter = pick; ui.Rebuild(); }, filled: filter == n);
                UI.At((RectTransform)b.transform, x, ui.Y, w, PageUI.RowH);
                UI.Center(b);
                x += w + gap;
            }
            // benchmark only: a checkbox, a box with a filled square in it when ticked
            {
                var b = UI.Btn(ui.Root, "benchmark", 20f, () => { benchOnly = !benchOnly; ui.Rebuild(); });
                UI.At((RectTransform)b.transform, x, ui.Y, boxW, PageUI.RowH);
                var label = b.GetComponentInChildren<TMPro.TextMeshProUGUI>();
                if (label != null) { label.alignment = TMPro.TextAlignmentOptions.MidlineLeft; label.margin = new Vector4(44f, 0f, 8f, 0f); }
                var box = UI.Panel(b.transform, UI.Tint(0.06f), UI.RoundSmall);
                UI.Edge(box, UI.Tint(benchOnly ? 0.9f : 0.45f));
                var bt = box.rectTransform;
                bt.anchorMin = bt.anchorMax = new Vector2(0f, 0.5f);
                bt.pivot = new Vector2(0f, 0.5f);
                bt.sizeDelta = new Vector2(20f, 20f);
                bt.anchoredPosition = new Vector2(14f, 0f);
                if (benchOnly)
                {
                    var dot = UI.Panel(box.transform, UI.Txt, UI.RoundSmall);
                    var dt = dot.rectTransform;
                    dt.anchorMin = dt.anchorMax = dt.pivot = new Vector2(0.5f, 0.5f);
                    dt.sizeDelta = new Vector2(10f, 10f);
                    dt.anchoredPosition = Vector2.zero;
                }
            }
            ui.Y += PageUI.Step + 4f;
            var list = ui.List();
            ui.FillList(list, () =>
            {
                foreach (var d in Shown(filter))
                {
                    var id = d.Id;
                    ScenarioRow(ui, d, () => Child(new ScenarioPage(id)));
                }
            });
        }

        // a scenario's row: its name and your best, opening its page
        public static void ScenarioRow(PageUI ui, ScenarioDef d, System.Func<MenuPage> open)
        {
            var rec = Records.Get(d.Id);
            ui.Link(d.Title, rec.High >= 0f ? "best " + ArenaFeature.Fmt(rec.High) : "not played yet", open, d.Id == Cfg.Scenario.Value);
        }
    }

    // Title, what it is, how it scores, play. After a run: the result, and your last runs on a graph.
    internal sealed class ScenarioPage : MenuPage
    {
        private readonly ScenarioId id;
        public ScenarioPage(ScenarioId id) { this.id = id; }
        public override bool InSearch { get { return false; } }

        // ---- the board beside the menu: you at the top, then the top 20, or you and your friends; a click opens a row

        public override bool HasSide { get { return true; } }

        // kept while the game runs
        private static bool friendsOnly;
        private static ulong opened;
        private static float scrolled;
        private static ScenarioId scrollFor;
        private static bool scrollFriends;
        private readonly List<ulong> shown = new List<ulong>();

        public override string Live()
        {
            // rebuilt when the board comes in and as Steam pictures arrive
            int faces = 0;
            foreach (var s in shown) if (Social.Friends.HasFace(s, false)) faces++;
            return Boards.Version + "|" + faces;
        }

        public override void BuildSide(PageUI ui)
        {
            const float W = Shell.SideW, Pad = 18f, RowH = 50f, Gap = 4f, MoreH = 74f;
            ui.Text("leaderboard", 22f, UI.Txt, Pad, 16f, 180f, 34f);
            // top or friends, the picked one filled
            var friends = UI.Btn(ui.Root, "friends", 16f, () => { friendsOnly = true; ui.Rebuild(); }, filled: friendsOnly);
            UI.At((RectTransform)friends.transform, W - Pad - 84f, 18f, 84f, 30f);
            UI.Center(friends);
            var top = UI.Btn(ui.Root, "top", 16f, () => { friendsOnly = false; ui.Rebuild(); }, filled: !friendsOnly);
            UI.At((RectTransform)top.transform, W - Pad - 84f - 6f - 64f, 18f, 64f, 30f);
            UI.Center(top);
            UI.At(UI.Panel(ui.Root, UI.Tint(0.15f)).rectTransform, 0f, 64f, W, 1f);

            shown.Clear();
            openedRow = null;
            var b = Boards.Get(id);
            string empty = null;
            if (b.Rows.Count == 0) empty = b.Loading ? "loading" : b.Failed ? "strafth.com can't be reached" : "no runs on this leaderboard yet";
            ulong me = Net.Me;
            var rows = new List<Boards.Row>();
            Boards.Row mine = null;
            foreach (var r in b.Rows) if (r.Steam == me) { mine = r; break; }
            bool pinMe = false;
            if (friendsOnly)
            {
                foreach (var r in b.Rows) if (r.Steam == me || Social.Friends.IsFriend(r.Steam)) rows.Add(r);
                if (empty == null && rows.Count == 0) empty = "none of your friends are on this leaderboard";
            }
            else
            {
                for (int i = 0; i < b.Rows.Count && i < 20; i++) rows.Add(b.Rows[i]);
                pinMe = mine != null;
            }
            if (empty != null)
            {
                ui.Text(empty, 16f, UI.Mix(0.5f), Pad, 84f, W - Pad * 2f, 30f);
                return;
            }
            // laid out first, so the list knows how tall it is
            float h = 0f;
            foreach (var r in rows) h += RowH + Gap;
            if (pinMe) h += 14f + RowH;
            float listY = 76f, listH = Shell.H - listY - 14f;
            // stays where you were when a row is clicked (the page is built again for its card)
            if (scrollFor != id || scrollFriends != friendsOnly) { scrollFor = id; scrollFriends = friendsOnly; scrolled = 0f; }
            var list = ui.Scroller(Pad, listY, W - Pad * 2f + 6f, listH, h, scrolled, v => scrolled = v);
            float y = 0f, rw = W - Pad * 2f - (h > listH ? 10f : 0f);
            if (pinMe)
            {
                // your own place first, with a line under it, then the top 20
                y = BoardRow(ui, list, mine, y, rw, RowH, MoreH, me);
                UI.At(UI.Panel(list, UI.Tint(0.12f)).rectTransform, 0f, y + 5f, rw, 1f);
                y += 14f;
            }
            foreach (var r in rows) { y = BoardRow(ui, list, r, y, rw, RowH, MoreH, me); y += Gap; }
            if (!friendsOnly && mine == null && b.Total > 0)
            {
                // not on it yet: said under the list when there's room
                if (y + 30f < listH) { var t = UI.Label(list, "you're not on this leaderboard yet", 15f, UI.Mix(0.45f)); UI.At(t.rectTransform, 4f, y + 6f, rw, 24f); }
            }
        }

        // one place on the board: place, picture, name and accuracy, score. Clicked: the run's card floats beside it
        private float BoardRow(PageUI ui, RectTransform list, Boards.Row r, float y, float w, float rowH, float moreH, ulong me)
        {
            bool open = r.Steam == opened;
            bool you = r.Steam == me;
            var back = you || open ? UI.Accent(list) : UI.Panel(list, UI.MenuRow, UI.RoundSmall);
            UI.At(back.rectTransform, 0f, y, w, rowH);
            var click = UI.Btn(list, null, 16f, () => { opened = open ? 0UL : r.Steam; ui.Rebuild(); });
            UI.At((RectTransform)click.transform, 0f, y, w, rowH);
            var place = UI.Label(list, "#" + r.Rank.ToString(CultureInfo.InvariantCulture), 16f, UI.Mix(0.6f));
            place.enableWordWrapping = false;
            place.raycastTarget = false;
            UI.At(place.rectTransform, 10f, y, 46f, rowH);
            shown.Add(r.Steam);
            var face = Social.Friends.Face(r.Steam, false);
            if (face != null)
            {
                var img = UI.Node("face", list).gameObject.AddComponent<RawImage>();
                img.texture = face;
                img.raycastTarget = false;
                UI.At(img.rectTransform, 56f, y + 8f, 34f, 34f);
            }
            else UI.At(UI.Panel(list, UI.Tint(0.1f), UI.RoundSmall).rectTransform, 56f, y + 8f, 34f, 34f);
            var name = UI.Label(list, UI.Readable(r.Name), 17f, UI.Txt);
            name.richText = false;
            name.enableWordWrapping = false;
            name.overflowMode = TextOverflowModes.Ellipsis;
            name.raycastTarget = false;
            UI.At(name.rectTransform, 100f, y + 4f, w - 100f - 74f, 24f);
            var acc = UI.Label(list, PageUI.Pct(r.Acc) + " accuracy", 13f, UI.Dim);
            acc.enableWordWrapping = false;
            acc.raycastTarget = false;
            UI.Secondary(acc);
            UI.At(acc.rectTransform, 100f, y + 26f, w - 100f - 74f, 18f);
            var score = UI.Label(list, ArenaFeature.Fmt(r.Score), 18f, UI.Txt, TextAlignmentOptions.MidlineRight);
            score.enableWordWrapping = false;
            score.raycastTarget = false;
            UI.At(score.rectTransform, w - 84f, y, 72f, rowH);
            // your own row can be on the list twice (at the top and at your place): the card goes by the first
            if (open && openedRow == null) { openedRow = r; openedY = y - scrolled; }
            return y + rowH;
        }

        // the opened row and where it sits in the list, for the card
        private Boards.Row openedRow;
        private float openedY;

        // the run's card: floating over the window, left of the panel and level with its row. A click anywhere else
        // closes it.
        public override void BuildOver(PageUI ui)
        {
            var r = openedRow;
            if (r == null) return;
            const float CW = 390f, Pad = 18f, TileH = 58f, TileGap = 8f;
            const float TilesY = 86f, ButtonY = TilesY + TileH * 2f + TileGap + 18f, CH = ButtonY + 36f + Pad;
            var closer = UI.Btn(ui.Root, null, 16f, () => { opened = 0UL; ui.Rebuild(); });
            ((Image)closer.targetGraphic).color = new Color(0f, 0f, 0f, 0f);
            var cb = closer.colors; cb.highlightedColor = cb.normalColor; cb.pressedColor = cb.normalColor; UI.SetColors(closer, cb);
            UI.Fill((RectTransform)closer.transform);
            float x = Shell.W + Shell.SideGap - CW - 12f;
            float y = Mathf.Clamp(76f + openedY - 8f, 12f, Shell.H - CH - 12f);
            var card = UI.Glass(ui.Root, UI.MenuGlassAlpha);
            card.raycastTarget = true;
            UI.At(card.rectTransform, x, y, CW, CH);
            var c = card.rectTransform;
            var face = Social.Friends.Face(r.Steam, true) ?? Social.Friends.Face(r.Steam, false);
            if (face != null)
            {
                var img = UI.Node("face", c).gameObject.AddComponent<RawImage>();
                img.texture = face;
                img.raycastTarget = false;
                UI.At(img.rectTransform, Pad, Pad, 52f, 52f);
            }
            else UI.At(UI.Panel(c, UI.Tint(0.1f), UI.RoundSmall).rectTransform, Pad, Pad, 52f, 52f);
            var name = UI.Label(c, UI.Readable(r.Name), 22f, UI.Txt);
            name.richText = false;
            name.enableWordWrapping = false;
            name.overflowMode = TextOverflowModes.Ellipsis;
            UI.At(name.rectTransform, Pad + 64f, Pad, CW - Pad * 2f - 64f - 40f, 30f);
            var b = Boards.Get(id);
            var place = UI.Label(c, "#" + r.Rank.ToString(CultureInfo.InvariantCulture) + " of " + Mathf.Max(b.Total, r.Rank).ToString(CultureInfo.InvariantCulture), 15f, UI.Dim);
            UI.Secondary(place);
            UI.At(place.rectTransform, Pad + 64f, Pad + 30f, CW - Pad * 2f - 64f, 22f);
            var x0 = UI.Btn(c, "x", 18f, () => { opened = 0UL; ui.Rebuild(); });
            UI.At((RectTransform)x0.transform, CW - 12f - 32f, 12f, 32f, 32f);
            UI.Center(x0);
            // six small tiles, three across, like the profile's: a caption over a value
            var d = Scenarios.Get(id);
            bool kills = d.Kind == ScoreKind.Kills || d.Kind == ScoreKind.Clear;
            var tiles = new[]
            {
                new KeyValuePair<string, string>("score", ArenaFeature.Fmt(r.Score)),
                new KeyValuePair<string, string>("accuracy", PageUI.Pct(r.Acc)),
                kills ? new KeyValuePair<string, string>("kills", r.Kills.ToString(CultureInfo.InvariantCulture))
                      : new KeyValuePair<string, string>("place", "#" + r.Rank.ToString(CultureInfo.InvariantCulture)),
                new KeyValuePair<string, string>("set", Boards.Ago(r.At)),
                new KeyValuePair<string, string>("cm/360", r.Cm > 0f ? r.Cm.ToString("0.#", CultureInfo.InvariantCulture) : "-"),
                new KeyValuePair<string, string>("runs", r.Plays.ToString(CultureInfo.InvariantCulture)),
            };
            float tw = (CW - Pad * 2f - TileGap * 2f) / 3f;
            for (int i = 0; i < tiles.Length; i++)
            {
                float tx = Pad + (i % 3) * (tw + TileGap), ty = TilesY + (i / 3) * (TileH + TileGap);
                UI.At(UI.Panel(c, UI.MenuRow, UI.RoundSmall).rectTransform, tx, ty, tw, TileH);
                var v = UI.Stat(c, tiles[i].Key, tx + 12f, ty + 6f, tw - 20f, 17f, TextAlignmentOptions.TopLeft);
                v.overflowMode = TextOverflowModes.Ellipsis;
                SetStatText(v, tiles[i].Value);
                // a long value gets smaller instead of cut off
                v.enableAutoSizing = true; v.fontSizeMax = v.fontSize; v.fontSizeMin = v.fontSize * 0.6f;
            }
            var steam = r.Steam;
            var prof = UI.Btn(c, "open profile", 16f, () => { opened = 0UL; ui.Show(Child(new Social.ProfilePage(steam))); });
            UI.At((RectTransform)prof.transform, Pad, ButtonY, CW - Pad * 2f, 36f);
            UI.Center(prof);
            var seal = UI.Panel(c, Color.white, UI.Round);
            seal.material = Blur.AlphaOnly();
            UI.Fill(seal.rectTransform);
        }

        private static void SetStatText(TextMeshProUGUI t, string v) { TrainerPages.SetStatText(t, v); }

        public override string[] Path
        {
            get
            {
                return new[] { "play", "aim trainer" };
            }
        }

        public override void Build(PageUI ui)
        {
            ScenarioDef d = Scenarios.Get(id);
            ui.Crumb();
            float y = ui.Y;
            ui.Text(d.Title, 34f, UI.Txt, 0f, y, 590f, 44f);
            // like kovaak's: the name, how it scores and play, no description
            UI.At((RectTransform)UI.Btn(ui.Root, "play", 24f, delegate
            {
                if (Trainer.I != null)
                {
                    Trainer.I.RequestStart(d.Id);
                }
            }, filled: true).transform, 620f, y + 4f, 190f, 54f);
            // the whole board on strafth.com, in the browser (the top 20 is in the panel beside the menu) (to look at it, sharing doesn't have to be on)
            var board = UI.Btn(ui.Root, "strafth.com", 18f, () => Application.OpenURL(Leaderboard.BoardUrl(d.Id)));
            UI.At((RectTransform)board.transform, 620f, y + 64f, 190f, 40f);
            UI.Center(board);
            ui.Tags(Scenarios.Scoring(d), 0f, y + 56f);
            y += 118f;
            Record record = Records.Get(d.Id);
            Trainer.Result result = ((Trainer.I != null) ? Trainer.I.LastResult : null);
            if (result != null && result.Id == d.Id)
            {
                // the run, like your line on the scoreboard: small captions over the numbers
                Image run = UI.Accent(ui.Root);
                UI.At(run.rectTransform, 0f, y, 810f, 74f);
                TrainerPages.SetStatText(UI.Stat(run.transform, "score", 20f, 10f, 160f, 28f), ArenaFeature.Fmt(result.Score));
                float sx = 190f;
                TrainerPages.SetStatText(UI.Stat(run.transform, "accuracy", sx, 10f, 110f, 22f), PageUI.Pct(result.Acc));
                sx += 120f;
                if (d.Kind == ScoreKind.Kills || d.Kind == ScoreKind.Clear)
                {
                    TrainerPages.SetStatText(UI.Stat(run.transform, "kills", sx, 10f, 90f, 22f), result.Kills.ToString());
                    sx += 100f;
                }
                if (Scenarios.Headshots(d)) TrainerPages.SetStatText(UI.Stat(run.transform, "headshots", sx, 10f, 110f, 22f), PageUI.Pct(result.HeadRate));
                string vs = result.NewHigh ? "new best" : (result.PrevHigh < 0f ? "first run" : (result.Score >= result.PrevHigh ? "tied your best" : ArenaFeature.Fmt(result.PrevHigh - result.Score) + " under best"));
                var vl = UI.Label(run.transform, vs, 20f, result.NewHigh ? UI.Txt : UI.Dim, TextAlignmentOptions.MidlineRight);
                vl.enableWordWrapping = false;
                if (!result.NewHigh) UI.Secondary(vl);
                UI.At(vl.rectTransform, 550f, 6f, 240f, 62f);
                y += 86f;
                // where the run placed on strafth.com, once the site answers
                string place = Leaderboard.LineFor(d.Id);
                if (place != null)
                {
                    ui.Text(place, 15f, UI.Dim, 0f, y - 10f, 600f, 24f);
                    y += 20f;
                }
            }
            float graphH = Mathf.Max(120f, 560f - y);
            Image graphBox = UI.Panel(ui.Root, UI.Tint(0.05f), UI.RoundSmall);
            UI.At(graphBox.rectTransform, 0f, y, 810f, graphH);
            if (record.Scores.Count == 0)
            {
                UI.Fill(UI.Label(graphBox.transform, "your last 10 runs show up here", 18f, UI.Mix(0.4f), TextAlignmentOptions.Center).rectTransform);
                return;
            }
            float highY;
            Vector2[] pts;
            Texture2D texture = ui.Own(UI.Graph(record.Scores, record.High, 690, (int)graphH - 40, out highY, out pts));
            RawImage graph = UI.Node("graph", graphBox.transform).gameObject.AddComponent<RawImage>();
            graph.texture = texture;
            // hover a run for its date, time and score
            graph.raycastTarget = true;
            var labels = new string[pts.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                long at = i < record.At.Count ? record.At[i] : 0;
                string when = at > 0 ? System.DateTimeOffset.FromUnixTimeSeconds(at).LocalDateTime.ToString("yyyy-MM-dd  HH:mm", System.Globalization.CultureInfo.InvariantCulture) : "earlier run";
                labels[i] = "<size=80%><color=#" + ColorUtility.ToHtmlStringRGB(UI.Dim) + ">" + when + "</color></size>\n" + ArenaFeature.Fmt(record.Scores[i]);
            }
            var ring = UI.Panel(graph.transform, UI.Txt, UI.RoundRing);
            ring.rectTransform.anchorMin = ring.rectTransform.anchorMax = Vector2.zero;
            ring.rectTransform.sizeDelta = new Vector2(20f, 20f);
            ring.gameObject.SetActive(false);
            var hover = graph.gameObject.AddComponent<GraphHover>();
            hover.Points = pts;
            hover.Labels = labels;
            hover.Marker = ring.rectTransform;
            UI.At(graph.rectTransform, 20f, 20f, 690f, graphH - 40f);
            if (highY >= 0f)
            {
                UI.At(UI.Label(graphBox.transform, "best " + ArenaFeature.Fmt(record.High), 15f, UI.Mix(0.6f)).rectTransform, 714f, 20f + (graphH - 40f) - highY - 11f, 90f, 22f);
            }
        }
    }
}
