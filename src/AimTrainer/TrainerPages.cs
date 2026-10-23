// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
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

    // play / aim trainer: every scenario in one list, each tagged with its kind, and buttons at the top to show only
    // clicking, tracking or switching.
    internal sealed class SinglePlayerPage : MenuPage
    {
        public override string[] Path { get { return new[] { "play", "aim trainer" }; } }
        // the search lists the scenarios itself
        public override bool InSearch { get { return false; } }

        // the filter picked, kept while the game runs (null shows them all)
        private static string filter;

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            if (ui.Reading) return;
            // the filters, one row of equal buttons: the picked one filled in
            var names = new string[Scenarios.Groups.Length + 1];
            names[0] = null;
            for (int i = 0; i < Scenarios.Groups.Length; i++) names[i + 1] = Scenarios.Groups[i];
            const float gap = 8f;
            float w = (PageUI.CW - gap * (names.Length - 1)) / names.Length, x = 0f;
            foreach (string n in names)
            {
                string pick = n;
                int count = n == null ? Scenarios.All.Length : Scenarios.InGroup(n).Count;
                var b = UI.Btn(ui.Root, (n ?? "all") + "  " + count, 20f, () => { filter = pick; ui.Rebuild(); }, filled: filter == n);
                UI.At((RectTransform)b.transform, x, ui.Y, w, PageUI.RowH);
                UI.Center(b);
                x += w + gap;
            }
            ui.Y += PageUI.Step + 4f;
            var list = ui.List();
            ui.FillList(list, () =>
            {
                foreach (var d in Scenarios.All)
                {
                    if (filter != null && d.Group != filter) continue;
                    var id = d.Id;
                    ScenarioRow(ui, d, () => Child(new ScenarioPage(id)), filter == null);
                }
            });
        }

        // a scenario's row: its name (and its kind, when they're all shown) and your best, opening its page
        public static void ScenarioRow(PageUI ui, ScenarioDef d, System.Func<MenuPage> open, bool tag)
        {
            var rec = Records.Get(d.Id);
            ui.Link(d.Title, rec.High >= 0f ? "best " + ArenaFeature.Fmt(rec.High) : "not played yet", open, d.Id == Cfg.Scenario.Value, tag ? d.Group : null);
        }
    }

    // Title, what it is, how it scores, play. After a run: the result, and your last runs on a graph.
    internal sealed class ScenarioPage : MenuPage
    {
        private readonly ScenarioId id;
        public ScenarioPage(ScenarioId id) { this.id = id; }
        public override bool InSearch { get { return false; } }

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
            // the scenario's board on strafth.com, in the browser (to look at it, sharing doesn't have to be on)
            var board = UI.Btn(ui.Root, "leaderboard", 18f, () => Application.OpenURL(Leaderboard.BoardUrl(d.Id)));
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
