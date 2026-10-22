// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Strafth.AimTrainer
{
    // play / single-player: the scenarios by group, each with its page, best score and last runs.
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
            if (Scenarios.InGroup(d.Group).Count > 1) parent = new GroupPage(d.Group) { Tab = tab, Parent = parent };
            return new ScenarioPage(id) { Tab = tab, Parent = parent };
        }
    }

    internal sealed class SinglePlayerPage : MenuPage
    {
        public override string[] Path { get { return new[] { "play", "single-player" }; } }

        // what's typed in the search, kept while you open a scenario and come back
        private string query = "";

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            PageUI.ScrollList list = null;
            ui.Search("search scenarios: a name, a gun or a group", query, q =>
            {
                query = q;
                if (list != null) ui.FillList(list, () => Rows(ui));
            });
            list = ui.List();
            ui.FillList(list, () => Rows(ui));
        }

        // the groups, or with something typed, every scenario that matches it
        private void Rows(PageUI ui)
        {
            if (query.Trim().Length == 0)
            {
                foreach (var g in Scenarios.Groups)
                {
                    var list = Scenarios.InGroup(g);
                    string group = g;
                    ui.Row(g, list.Count == 1 ? "1 scenario" : list.Count + " scenarios", () =>
                    {
                        if (list.Count == 1) ui.Show(Child(new ScenarioPage(list[0].Id)));
                        else ui.Show(Child(new GroupPage(group)));
                    });
                }
                return;
            }
            var found = Scenarios.Find(query);
            if (found.Count == 0)
            {
                ui.Text("no scenario matches that", 18f, UI.Dim, PageUI.Pad, ui.Y + 8f, PageUI.CW, 30f);
                ui.Y += PageUI.Step;
                return;
            }
            foreach (var d in found) GroupPage.ScenarioRow(ui, d, id => ui.Show(Child(new ScenarioPage(id))));
        }
    }

    internal sealed class GroupPage : MenuPage
    {
        private readonly string group;
        public GroupPage(string group) { this.group = group; }
        public override string[] Path { get { return new[] { "play", "single-player", group }; } }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            var scenarios = Scenarios.InGroup(group);
            // scrolls when there are more than fit
            var list = ui.List();
            ui.FillList(list, () =>
            {
                foreach (var d in scenarios) ScenarioRow(ui, d, id => ui.Show(Child(new ScenarioPage(id))));
            });
        }

        // a scenario's row: its name and your best, opening its page
        public static void ScenarioRow(PageUI ui, ScenarioDef d, System.Action<ScenarioId> open)
        {
            var rec = Records.Get(d.Id);
            var id = d.Id;
            ui.Row(d.Title, rec.High >= 0f ? "best " + ArenaFeature.Fmt(rec.High) : "not played yet", () => open(id), d.Id == Cfg.Scenario.Value);
        }
    }

    // Title, what it is, how it scores, play. After a run: the result, and your last runs on a graph.
    internal sealed class ScenarioPage : MenuPage
    {
        private readonly ScenarioId id;
        public ScenarioPage(ScenarioId id) { this.id = id; }

        public override string[] Path
        {
            get
            {
                var d = Scenarios.Get(id);
                return Scenarios.InGroup(d.Group).Count > 1 ? new[] { "play", "single-player", d.Group } : new[] { "play", "single-player" };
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
            // the scenario's board on strafth.com, in the browser
            if (Cfg.ShareScores.Value)
            {
                var board = UI.Btn(ui.Root, "leaderboard", 18f, () => Application.OpenURL(Leaderboard.BoardUrl(d.Id)));
                UI.At((RectTransform)board.transform, 620f, y + 64f, 190f, 40f);
                UI.Center(board);
            }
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
