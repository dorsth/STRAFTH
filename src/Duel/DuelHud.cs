// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BepInEx;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Strafth.Duels
{
    // What you see during a match: the time or score at the top, the 3 2 1, a short line under the crosshair for
    // kills and respawns, the scoreboard while you hold tab or once the match is over, and in smash who's
    // still alive with their lives in the top right. The scoreboard looks like the menu, a bit see-through.
    //
    // Everything is made once and only its text changes: rebuilding the board every time a score changed (several
    // times a second with the accuracy reports) is what made holding tab stutter.
    internal sealed class DuelHud
    {
        // the scoreboard: header (mode, map, pills, clock), then a bar per player
        private const float W = 860f,RowH = 44f,RowStep = 56f,BoardTop = 104f;
        private const int MaxRows = 8;
        private readonly DuelSession duel;
        private Canvas canvas;
        private TextMeshProUGUI line,top,count,status,pct;
        private string results;
        private float nextTop;
        private RectTransform board,rows;
        private float lineUntil;
        private bool dirty = true;
        private readonly Dictionary<ulong, Texture2D> avatars = new Dictionary<ulong, Texture2D>();
        private float nextAvatarTry;

        private TextMeshProUGUI title,sub,watchers;
        // the end of a match: the winner big over the scoreboard, their steam picture and name
        private RectTransform banner;
        private RawImage winnerPic;
        private TextMeshProUGUI winnerTag,winnerName;
        private ulong winnerId;
        private Texture2D winnerTex;
        private float nextWinnerTry;
        private readonly TextMeshProUGUI[] headers = new TextMeshProUGUI[5];
        private sealed class Row
        {
            public GameObject Root;
            public RectTransform Rt;
            public Image Highlight,Frame,Bar;
            public RawImage Avatar;
            public TextMeshProUGUI Place,Name;
            public readonly TextMeshProUGUI[] Cells = new TextMeshProUGUI[4];
        }
        private TextMeshProUGUI playersPill,limitPill,clock;
        private RectTransform clockBox;

        private readonly Row[] boardRows = new Row[8];

        // smash: lives in the top right
        private RectTransform livesPanel;
        private sealed class LifeRow { public GameObject Root; public TextMeshProUGUI Name,Pct,Out; public readonly Image[] Pips = new Image[MaxPips]; 

            public RectTransform Rt;


}
        private const int MaxPips = 5;
        private readonly LifeRow[] lifeRows = new LifeRow[8];

        // the first column is the one that decides the order (kills, gun, lives): bigger than the rest
        private static readonly float[] CellX = new float[4] { 430f, 550f, 650f, 750f };
        private static readonly float[] CellW = new float[4] { 110f, 90f, 90f, 90f };

        public DuelHud(DuelSession duel)
        {
            this.duel = duel;
        }

        // Everything that builds or paints the hud runs in the hud's own colors (UI.Swap).
        private int hudVer = -1;
        private float nextRecolor;

        public void Show(bool on) { using (Theme.Hud()) ShowIn(on); }
        public void Say(string text) { using (Theme.Hud()) SayIn(text); }
        public void Results(string text, ulong winner, int team = 0) { using (Theme.Hud()) ResultsIn(text, winner, team); }
        public void Update() { using (Theme.Hud()) { Recolor(); UpdateIn(); } }
        public void HitNumber(ulong victim, Vector3 at, float value) { using (Theme.Hud()) HitNumberIn(victim, at, value); }
        public void TickHitNumbers() { using (Theme.Hud()) TickHitNumbersIn(); }

        // the hud colors changed while it is up: build it again in the new ones (a few times a second at most while
        // a color is being dragged). Not over the end of a match: the winner and stats stay as they are until it's gone.
        private void Recolor()
        {
            if (canvas == null || hudVer == UI.HudVersion || results != null || Time.unscaledTime < nextRecolor) return;
            nextRecolor = Time.unscaledTime + 0.15f;
            bool on = canvas.gameObject.activeSelf;
            ClearWinner();
            Object.Destroy(canvas.gameObject);
            canvas = null;
            Build();
            canvas.gameObject.SetActive(on);
            dirty = true;
            nextTop = 0f;
            countShown = int.MinValue;
            shownWatched = 0;
        }

        private void ShowIn(bool on)
        {
            if (on && canvas == null) Build();
            if (canvas != null) canvas.gameObject.SetActive(on);
            if (!on)
            {
                results = null;
                ClearWinner();
                foreach (var t in avatars.Values) if (t != null) Object.Destroy(t);
                avatars.Clear();
            }
            dirty = true;
        }

        private void SayIn(string text)
        {
            if (line == null) return;
            line.text = text;
            line.gameObject.SetActive(true);
            lineUntil = Time.unscaledTime + 2.5f;
        }

        public void BoardChanged() { dirty = true; }

        // The match is over: the scoreboard stays up with the winner on top, and the winner big above it.
        private void ResultsIn(string text, ulong winner, int team = 0)
        {
            results = text;
            dirty = true;
            ClearWinner();
            if (banner == null)
            {
                return;
            }
            banner.gameObject.SetActive(value: true);
            winnerName.color = UI.Txt;
            if (team > 0)
            {
                List<string> lines = new List<string>();
                foreach (ulong id in duel.Roster)
                {
                    if (duel.TeamOf(id) == team)
                    {
                        lines.Add(Game.PlainName(id));
                    }
                }
                SetText(winnerTag, (duel.TeamOf(Net.Me) == team) ? ("your team wins  ·  " + string.Join(", ", lines)) : string.Join(", ", lines));
                SetText(winnerName, DuelSession.TeamName(team) + " team");
                winnerName.color = DuelSession.TeamColor(team);
            }
            else if (winner == 0L)
            {
                SetText(winnerTag, "");
                SetText(winnerName, "draw");
            }
            else
            {
                winnerId = winner;
                SetText(winnerTag, (winner == Net.Me) ? "you win" : "winner");
                SetText(winnerName, Game.NameOf(winner));
                TryWinnerPic();
            }
            LayoutWinner();
        }

        private void TryWinnerPic()
        {
            nextWinnerTry = Time.unscaledTime + 1f;
            if (winnerId == 0 || winnerTex != null) return;
            winnerTex = UI.Avatar(winnerId, true);
            if (winnerTex == null) return;
            winnerPic.texture = winnerTex;
            LayoutWinner();
        }

        // picture and name side by side, centered together
        private void LayoutWinner()
        {
            bool pic = winnerTex != null;
            winnerPic.enabled = pic;
            float nameW = Mathf.Min(620f, winnerName.GetPreferredValues(winnerName.text, 2000f, 80f).x);
            const float picW = 116f, gap = 26f;
            float total = (pic ? picW + gap : 0f) + nameW;
            float x = (BannerW - total) * 0.5f;
            if (pic) { UI.At(winnerPic.rectTransform, x, 12f, picW, picW); x += picW + gap; }
            UI.At(winnerTag.rectTransform, x, 14f, Mathf.Max(nameW + 40f, BannerW - x - 20f), 30f);
            UI.At(winnerName.rectTransform, x, 42f, nameW + 40f, 80f);
        }

        private void ClearWinner()
        {
            winnerId = 0;
            if (winnerTex != null) Object.Destroy(winnerTex);
            winnerTex = null;
            if (winnerPic != null) winnerPic.texture = null;
            if (banner != null) banner.gameObject.SetActive(false);
        }

        private const float BannerW = 1000f,BannerH = 140f;

        private static TextMeshProUGUI Centered(RectTransform root, float size, Color c, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var t = UI.Label(root, "", size, c, TextAlignmentOptions.Center);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.sizeDelta = box;
            rt.anchoredPosition = pos;
            return t;
        }

        private void Build()
        {
            hudVer = UI.HudVersion;
            UI.Prepare();
            canvas = UI.MakeCanvas("ST_DuelHud", 450);
            Object.Destroy(canvas.GetComponent<GraphicRaycaster>());
            RectTransform root = (RectTransform)canvas.transform;
            line = Centered(root, 24f, UI.Txt, new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(900f, 40f));
            line.gameObject.SetActive(value: false);
            top = Centered(root, 22f, UI.Txt, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(900f, 36f));
            status = Centered(root, 18f, UI.A(UI.Txt, 0.6f), new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(700f, 30f));
            count = Centered(root, 150f, UI.Txt, new Vector2(0.5f, 0.5f), new Vector2(0f, 140f), new Vector2(400f, 220f));
            pct = UI.Label(root, "", 64f, Color.white, TextAlignmentOptions.Center, UI.HudFont);
            RectTransform pctRt = pct.rectTransform;
            Vector2 anchorMin = (pctRt.anchorMax = new Vector2(0.5f, 0f));
            pctRt.anchorMin = anchorMin;
            pctRt.sizeDelta = new Vector2(400f, 90f);
            pctRt.anchoredPosition = new Vector2(0f, 80f);
            pct.gameObject.SetActive(value: false);
            watched = Centered(root, 28f, UI.Txt, new Vector2(0.5f, 0f), new Vector2(0f, 168f), new Vector2(700f, 40f));
            watched.gameObject.SetActive(value: false);
            for (int i = 0; i < hitNums.Length; i++)
            {
                TextMeshProUGUI label = UI.Label(root, "", 28f, Color.white, TextAlignmentOptions.Center, UI.HudFont);
                RectTransform labelRt = label.rectTransform;
                anchorMin = (label.rectTransform.anchorMax = Vector2.zero);
                labelRt.anchorMin = anchorMin;
                label.rectTransform.sizeDelta = new Vector2(160f, 50f);
                label.enableWordWrapping = false;
                label.outlineWidth = 0.22f;
                label.outlineColor = new Color32(0, 0, 0, 220);
                label.fontMaterial.EnableKeyword("OUTLINE_ON");
                label.gameObject.SetActive(value: false);
                hitNums[i] = new HitNum
                {
                    Text = label
                };
            }
            count.gameObject.SetActive(value: false);
            banner = UI.Node("winner", root);
            RectTransform bannerRt = banner;
            anchorMin = (banner.anchorMax = new Vector2(0.5f, 1f));
            bannerRt.anchorMin = anchorMin;
            banner.pivot = new Vector2(0.5f, 1f);
            banner.sizeDelta = new Vector2(1000f, BannerH);
            banner.anchoredPosition = new Vector2(0f, -96f);
            GameObject gameObject = new GameObject("pic", typeof(RectTransform));
            gameObject.transform.SetParent(banner, worldPositionStays: false);
            winnerPic = gameObject.AddComponent<RawImage>();
            winnerPic.raycastTarget = false;
            winnerTag = UI.Label(banner, "", 22f, UI.A(UI.Txt, 0.6f));
            winnerName = UI.Label(banner, "", 64f, UI.Txt);
            winnerName.enableWordWrapping = false;
            winnerName.overflowMode = TextOverflowModes.Ellipsis;
            banner.gameObject.SetActive(value: false);
            Image boardBox = UI.Glass(root, UI.MenuGlassAlpha);
            board = boardBox.rectTransform;
            RectTransform boardRt = board;
            anchorMin = (board.anchorMax = new Vector2(0.5f, 0.5f));
            boardRt.anchorMin = anchorMin;
            Image rowsBox = UI.Panel(boardBox.transform, Color.clear, UI.Round);
            UI.Fill(rowsBox.rectTransform, 1f);
            rows = rowsBox.rectTransform;
            // header: map over the mode in small, the mode big, facts in pills and the clock on the right
            sub = UI.Label(rows, "", 15f, UI.Dim);
            sub.enableWordWrapping = false;
            UI.At(sub.rectTransform, 28f, 20f, 440f, 22f);
            title = UI.Label(rows, "", 32f, UI.Txt);
            title.enableWordWrapping = false;
            UI.At(title.rectTransform, 28f, 44f, 440f, 42f);
            playersPill = UI.Pill(rows, "");
            limitPill = UI.Pill(rows, "");
            // a box like the tags next to it
            var cb = UI.Panel(rows, UI.Tint(0.1f), UI.RoundSmall);
            UI.Edge(cb, UI.Tint(0.28f));
            clockBox = cb.rectTransform;
            clock = UI.Label(clockBox, "", 26f, UI.Txt, TextAlignmentOptions.Center, UI.HudFont);
            clock.enableWordWrapping = false;
            UI.Fill(clock.rectTransform);
            for (int j = 0; j < 5; j++)
            {
                headers[j] = UI.Label(rows, "", 14f, UI.Dim, (j == 0) ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center);
                headers[j].enableWordWrapping = false;
            }
            for (int k = 0; k < 8; k++)
            {
                Row row = new Row();
                RectTransform rowRt = UI.Node("row", rows);
                UI.At(rowRt, 0f, 0f, W, RowH);
                row.Root = rowRt.gameObject;
                row.Rt = rowRt;
                row.Bar = UI.Panel(rowRt, UI.RowBack, UI.RoundSmall);
                UI.At(row.Bar.rectTransform, 16f, 0f, W - 32f, RowH);
                row.Highlight = UI.Accent(rowRt);
                UI.At(row.Highlight.rectTransform, 16f, 0f, W - 32f, RowH);
                row.Place = UI.Label(rowRt, "", 17f, UI.Dim, TextAlignmentOptions.Center);
                UI.At(row.Place.rectTransform, 24f, 0f, 30f, RowH);
                row.Frame = UI.Panel(rowRt, UI.Tint(0.2f), UI.RoundSmall);
                UI.At(row.Frame.rectTransform, 62f, 6f, 32f, 32f);
                row.Avatar = UI.Node("avatar", rowRt).gameObject.AddComponent<RawImage>();
                row.Avatar.raycastTarget = false;
                UI.At(row.Avatar.rectTransform, 62f, 6f, 32f, 32f);
                row.Name = UI.Label(rowRt, "", 20f, UI.Txt);
                row.Name.enableWordWrapping = false;
                UI.At(row.Name.rectTransform, 106f, 0f, 310f, RowH);
                for (int l = 0; l < 4; l++)
                {
                    row.Cells[l] = UI.Label(rowRt, "", l == 0 ? 24f : 18f, l == 0 ? UI.Txt : UI.Mix(0.82f), TextAlignmentOptions.Center);
                    row.Cells[l].enableWordWrapping = false;
                    UI.At(row.Cells[l].rectTransform, CellX[l], 0f, CellW[l], RowH);
                }
                boardRows[k] = row;
            }
            watchers = UI.Label(rows, "", 15f, UI.Dim);
            board.gameObject.SetActive(value: false);
            BuildStats(root);
            // see-through background like the aim trainer stats bar, the text stays solid
            Image livesBox = UI.Glass(root, UI.HudGlassAlpha, edge: false);
            livesPanel = livesBox.rectTransform;
            RectTransform livesRt = livesPanel;
            anchorMin = (livesPanel.anchorMax = new Vector2(1f, 1f));
            livesRt.anchorMin = anchorMin;
            livesPanel.pivot = new Vector2(1f, 1f);
            livesPanel.anchoredPosition = new Vector2(-24f, -24f);
            for (int m = 0; m < 8; m++)
            {
                LifeRow lifeRow = new LifeRow();
                RectTransform life = UI.Node("life", livesPanel);
                UI.At(life, 0f, 10f + (float)m * 30f, 380f, 28f);
                lifeRow.Root = life.gameObject;
                lifeRow.Rt = life;
                lifeRow.Name = UI.Label(life, "", 18f, UI.Txt);
                UI.MainFont(lifeRow.Name);
                UI.At(lifeRow.Name.rectTransform, 14f, 0f, 170f, 28f);
                lifeRow.Name.enableWordWrapping = false;
                lifeRow.Name.overflowMode = TextOverflowModes.Ellipsis;
                lifeRow.Pct = UI.Label(life, "", 18f, UI.Txt, TextAlignmentOptions.MidlineRight, UI.HudFont);
                UI.At(lifeRow.Pct.rectTransform, 184f, 0f, 70f, 28f);
                lifeRow.Out = UI.Label(life, "out", 18f, UI.Mix(0.35f), TextAlignmentOptions.MidlineRight);
                UI.At(lifeRow.Out.rectTransform, 260f, 0f, 106f, 28f);
                for (int n = 0; n < 5; n++)
                {
                    lifeRow.Pips[n] = UI.Panel(life, UI.Txt, UI.RoundSmall);
                }
                lifeRows[m] = lifeRow;
            }
            for (int made = 0; made < teamHeads.Length; made++)
            {
                TeamHead teamHead = new TeamHead();
                RectTransform team = UI.Node("team", livesPanel);
                UI.At(team, 0f, 0f, 380f, 26f);
                teamHead.Root = team.gameObject;
                teamHead.Rt = team;
                teamHead.Name = UI.Label(team, "", 17f, UI.Txt);
                UI.MainFont(teamHead.Name);
                UI.At(teamHead.Name.rectTransform, 14f, 0f, 200f, 26f);
                teamHead.Left = UI.Label(team, "", 17f, UI.Txt, TextAlignmentOptions.MidlineRight);
                UI.At(teamHead.Left.rectTransform, 200f, 0f, 166f, 26f);
                teamHead.Root.SetActive(value: false);
                teamHeads[made] = teamHead;
            }
            livesPanel.gameObject.SetActive(value: false);
        }

        private void UpdateIn()
        {
            if (canvas == null || !canvas.gameObject.activeSelf)
            {
                return;
            }
            if (this.line.gameObject.activeSelf && Time.unscaledTime > lineUntil)
            {
                this.line.gameObject.SetActive(value: false);
            }
            float countdownLeft = duel.CountdownLeft;
            bool counting = countdownLeft > 0f && !duel.Over && !Cover.Up;
            if (count.gameObject.activeSelf != counting)
            {
                count.gameObject.SetActive(counting);
                countShown = int.MinValue;
            }
            if (counting)
            {
                int c = Mathf.CeilToInt(countdownLeft);
                if (c != countShown) { countShown = c; SetText(count, c.ToString(CultureInfo.InvariantCulture)); }
            }
            if (Time.unscaledTime >= nextTop)
            {
                nextTop = Time.unscaledTime + 0.1f;
                SetText(top, duel.TopLine());
                if (board != null && board.gameObject.activeSelf) LayoutPills();
                string s = "";
                if (duel.Spectating)
                {
                    s = "spectating";
                }
                else if (duel.Mode.Smash && duel.LineOf(Net.Me).State == 2)
                {
                    s = "out of lives, spectating";
                }
                else if (duel.SmashDown)
                {
                    s = "knocked out";
                }
                else if (duel.Immune)
                {
                    s = "spawn immunity " + duel.ImmuneLeft.ToString("0.0", CultureInfo.InvariantCulture);
                }
                SetText(status, s);
            }
            bool smashPlayer = duel.Mode.Smash && !duel.Spectating;
            if (pct.gameObject.activeSelf != smashPlayer)
            {
                pct.gameObject.SetActive(smashPlayer);
            }
            if (smashPlayer)
            {
                SetText(pct, duel.PctText);
                Color pctColor = DuelSession.PctColor(duel.LineOf(Net.Me).Pct);
                if (pct.color != pctColor)
                {
                    pct.color = pctColor;
                }
            }
            ulong watchedId = duel.WatchedId;
            bool smash = duel.Mode.Smash;
            if (watched.gameObject.activeSelf != (watchedId != 0))
            {
                watched.gameObject.SetActive(watchedId != 0);
            }
            int shown = ((watchedId != 0L) ? (smash ? Mathf.RoundToInt(duel.LineOf(watchedId).Pct) : duel.HealthShown(watchedId)) : 0);
            int state = ((smash && watchedId != 0L) ? duel.LineOf(watchedId).State : 0);
            if (watchedId != 0L && (watchedId != shownWatched || shown != shownWatchedPct || state != shownWatchedState))
            {
                DuelSession.Line line = duel.LineOf(watchedId);
                shownWatched = watchedId;
                shownWatchedPct = shown;
                shownWatchedState = state;
                Color nameColor = (duel.TeamsOn ? DuelSession.TeamColor(duel.TeamOf(watchedId)) : UI.Txt);
                string info = ((!smash) ? (shown.ToString(CultureInfo.InvariantCulture) + " hp") : ((state == 0) ? (shown.ToString(CultureInfo.InvariantCulture) + "%") : "-"));
                Color infoColor = ((!smash) ? UI.Txt : ((state == 0) ? DuelSession.PctColor(line.Pct) : UI.Dim));
                SetText(watched, "<color=#" + ColorUtility.ToHtmlStringRGB(nameColor) + ">" + duel.ShownName(watchedId) + "</color>   <color=#" + ColorUtility.ToHtmlStringRGB(infoColor) + ">" + info + "</color>");
            }
            bool smash2 = duel.Mode.Smash;
            if (livesPanel.gameObject.activeSelf != smash2)
            {
                livesPanel.gameObject.SetActive(smash2);
                dirty = true;
            }
            if (smash2 && Time.unscaledTime >= nextFeedCheck)
            {
                nextFeedCheck = Time.unscaledTime + 0.25f;
                AvoidFeed();
            }
            if (results != null && winnerId != 0L && winnerTex == null && Time.unscaledTime >= nextWinnerTry)
            {
                TryWinnerPic();
            }
            bool showBoard = results != null || (!Shell.IsOpen && !Game.Typing && UnityInput.Current.GetKey(KeyCode.Tab));
            bool detailed = duel.Mode.Smash && Cfg.SmashDetailed.Value;
            bool showStats = showBoard && detailed;
            bool showList = showBoard && !detailed;
            if (board.gameObject.activeSelf != showList)
            {
                board.gameObject.SetActive(showList);
                dirty = true;
            }
            if (stats.gameObject.activeSelf != showStats)
            {
                stats.gameObject.SetActive(showStats);
                dirty = true;
            }
            if (showBoard && Time.unscaledTime >= nextAvatarTry)
            {
                nextAvatarTry = Time.unscaledTime + 1f;
                foreach (ulong id in duel.Roster)
                {
                    if ((!avatars.TryGetValue(id, out var value) || !(value != null)) && AvatarOf(id) != null)
                    {
                        dirty = true;
                    }
                }
            }
            if (dirty)
            {
                dirty = false;
                if (smash2)
                {
                    FillLives();
                }
                if (showStats)
                {
                    FillStats();
                }
                else if (showBoard)
                {
                    Fill();
                }
                else
                {
                    dirty = false;
                }
            }
        }

        private int countShown = int.MinValue;
        private static void SetText(TextMeshProUGUI t, string s) { if (t.text != s) t.text = s; }

        // The lives panel never covers the kill feed: wherever the game (or another mod) puts the feed, if its lines
        // reach into the top right corner, the panel moves down below them, and back up once they're gone.
        private float nextFeedCheck;
        private const float LivesTop = -24f;

        private void AvoidFeed()
        {
            float y = LivesTop;
            try
            {
                var logs = MatchLogs.Instance;
                var parent = logs != null ? logs.parentForChatLines : null;
                var feedCanvas = parent != null ? parent.GetComponentInParent<Canvas>() : null;
                if (feedCanvas != null && parent.gameObject.activeInHierarchy)
                {
                    feedCanvas = feedCanvas.rootCanvas;
                    var cam = feedCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : feedCanvas.worldCamera;
                    // where the panel would be at its normal spot, in screen pixels
                    float scale = canvas.scaleFactor;
                    Vector2 size = livesPanel.rect.size * scale;
                    var panel = new Rect(Screen.width - 24f * scale - size.x, Screen.height - 24f * scale - size.y, size.x, size.y);
                    float lowest = float.MaxValue;
                    for (int i = 0; i < parent.childCount; i++)
                    {
                        var line = parent.GetChild(i);
                        if (!line.gameObject.activeInHierarchy) continue;
                        // the text itself, not its box (that can stretch across the screen)
                        var t = line.GetComponentInChildren<TMP_Text>();
                        if (t == null || string.IsNullOrEmpty(t.text)) continue;
                        var tb = t.textBounds;
                        Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, t.transform.TransformPoint(tb.min));
                        Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, t.transform.TransformPoint(tb.max));
                        var r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
                        if (r.Overlaps(panel)) lowest = Mathf.Min(lowest, r.yMin);
                    }
                    // just under the lowest line in the way
                    if (lowest < float.MaxValue) y = -((Screen.height - lowest) / scale + 12f);
                }
            }
            catch { }
            if (Mathf.Abs(livesPanel.anchoredPosition.y - y) > 0.5f) livesPanel.anchoredPosition = new Vector2(-24f, y);
        }

        private List<ulong> Sorted(bool trim = true)
        {
            var ids = new List<ulong>(duel.Roster);
            bool smash = duel.Mode.Smash;
            bool gg = duel.Mode.GunGame;
            ids.Sort((a, b) =>
            {
                var la = duel.LineOf(a);
                var lb = duel.LineOf(b);
                // gun game: furthest along the guns first
                if (gg && la.Level != lb.Level) return lb.Level.CompareTo(la.Level);
                int c = smash ? lb.Lives.CompareTo(la.Lives) : lb.Kills.CompareTo(la.Kills);
                if (c != 0) return c;
                c = smash ? lb.Kills.CompareTo(la.Kills) : la.Deaths.CompareTo(lb.Deaths);
                return c != 0 ? c : la.Deaths.CompareTo(lb.Deaths);
            });
            if (trim && ids.Count > MaxRows) ids.RemoveRange(MaxRows, ids.Count - MaxRows);
            return ids;
        }

        // player, kills, deaths, k/d, accuracy. In smash: player, lives, percent, knockouts.
        private void Fill()
        {
            List<ulong> all = Sorted(false);
            List<ulong> shown = all.Count > MaxRows ? all.GetRange(0, MaxRows) : all;
            bool smash = duel.Mode.Smash;
            bool gg = duel.Mode.GunGame;
            CultureInfo inv = CultureInfo.InvariantCulture;

            SetText(title, results ?? duel.Mode.Name);
            SetText(sub, results != null ? duel.Mode.Name + "  ·  " + duel.Stage.Name : duel.Stage.Name);
            LayoutPills();

            float y = BoardTop;

            string[] heads = gg ? new string[5] { "", "gun", "kills", "deaths", "accuracy" }
                : (!smash ? new string[5] { "", "kills", "deaths", "k/d", "accuracy" } : new string[5] { "", "lives", "percent", "knockouts", "damage" });
            for (int i = 0; i < 5; i++)
            {
                SetText(headers[i], heads[i]);
                if (i == 0) UI.At(headers[i].rectTransform, 106f, y, 300f, 24f);
                else UI.At(headers[i].rectTransform, CellX[i - 1], y, CellW[i - 1], 24f);
            }
            y += 34f;

            for (int j = 0; j < MaxRows; j++)
            {
                Row row = boardRows[j];
                bool on = j < shown.Count;
                if (row.Root.activeSelf != on) row.Root.SetActive(on);
                if (!on) continue;
                UI.At(row.Rt, 0f, y + j * RowStep, W, RowH);
                ulong id = shown[j];
                DuelSession.Line line = duel.LineOf(id);
                bool me = id == Net.Me;
                row.Highlight.enabled = me;
                row.Bar.enabled = !me;
                SetText(row.Place, PlaceOf(all, j).ToString(inv));
                Texture2D tex = AvatarOf(id);
                row.Avatar.texture = tex;
                row.Avatar.enabled = tex != null;
                row.Frame.enabled = tex == null;
                bool outNow = smash && line.State == 2;
                Color main = outNow ? UI.Mix(0.45f) : UI.Txt;
                Color rest = outNow ? UI.Mix(0.45f) : UI.Mix(0.82f);
                row.Name.color = (duel.TeamsOn && !outNow) ? DuelSession.TeamColor(duel.TeamOf(id)) : main;
                SetText(row.Name, gg ? duel.ShownName(id) + "  <size=80%><color=#" + ColorUtility.ToHtmlStringRGB(UI.Dim) + ">" + GunGame.NameAt(line.Level) + "</color></size>" : duel.ShownName(id));
                row.Cells[0].color = main;
                for (int k = 1; k < 4; k++) row.Cells[k].color = rest;
                if (gg)
                {
                    SetText(row.Cells[0], (line.Level + 1).ToString(inv) + "/" + GunGame.Count.ToString(inv));
                    SetText(row.Cells[1], line.Kills.ToString(inv));
                    SetText(row.Cells[2], line.Deaths.ToString(inv));
                    SetText(row.Cells[3], line.Shots > 0 ? PageUI.Pct((float)line.Hits / line.Shots) : "-");
                    // the golden impetus
                    if (line.Level >= GunGame.Last) row.Cells[0].color = new Color(1f, 0.78f, 0.25f);
                }
                else if (smash)
                {
                    SetText(row.Cells[0], line.State == 2 ? "out" : line.Lives.ToString(inv));
                    SetText(row.Cells[1], line.State == 0 ? Mathf.RoundToInt(line.Pct).ToString(inv) + "%" : "-");
                    if (line.State == 0) row.Cells[1].color = DuelSession.PctColor(line.Pct);
                    SetText(row.Cells[2], line.Kills.ToString(inv));
                    SetText(row.Cells[3], Short(Mathf.RoundToInt(Dealt(line))) + "%");
                }
                else
                {
                    SetText(row.Cells[0], line.Kills.ToString(inv));
                    SetText(row.Cells[1], line.Deaths.ToString(inv));
                    SetText(row.Cells[2], KD(line).ToString("0.00", inv));
                    SetText(row.Cells[3], line.Shots > 0 ? PageUI.Pct((float)line.Hits / line.Shots) : "-");
                }
            }
            y += shown.Count * RowStep;

            string watching = WatchList();
            watchers.gameObject.SetActive(watching.Length > 0);
            if (watching.Length > 0)
            {
                SetText(watchers, watching);
                UI.At(watchers.rectTransform, 28f, y + 4f, W - 56f, 30f);
                y += 40f;
            }
            board.sizeDelta = new Vector2(W + 2f, y + 18f);
        }

        private static float Dealt(DuelSession.Line line)
        {
            float d = 0f;
            foreach (float g in line.GunDealt) d += g;
            return d;
        }

        private static float KD(DuelSession.Line line) { return line.Deaths > 0 ? (float)line.Kills / line.Deaths : line.Kills; }

        // what puts a player higher on the board, to see who is level with whom
        private float Key(ulong id)
        {
            var l = duel.LineOf(id);
            if (duel.Mode.GunGame) return l.Level * 1000f + l.Kills;
            if (duel.Mode.Smash) return l.Lives;
            return l.Kills;
        }

        // 1 for the first, the same number for players level with the one above
        private int PlaceOf(List<ulong> all, int index)
        {
            int i = index;
            while (i > 0 && Key(all[i - 1]) == Key(all[index])) i--;
            return i + 1;
        }

        // facts in pills and the clock, from the right edge in
        private void LayoutPills()
        {
            string t = duel.ClockText();
            bool hasClock = t.Length > 0;
            SetText(clock, t);
            if (clockBox.gameObject.activeSelf != hasClock) clockBox.gameObject.SetActive(hasClock);
            float x = W - 28f;
            if (hasClock)
            {
                UI.At(clockBox, x - 96f, 30f, 96f, 52f);
                x -= 96f + 10f;
            }
            int n = duel.Roster.Count;
            float w2 = UI.SetPill(limitPill, duel.LimitText());
            if (w2 > 0f) { UI.At((RectTransform)limitPill.transform.parent, x - w2, 41f, w2, 30f); x -= w2 + 10f; }
            float w1 = UI.SetPill(playersPill, n == 1 ? "1 player" : n + " players");
            UI.At((RectTransform)playersPill.transform.parent, x - w1, 41f, w1, 30f);
        }

        private string WatchList()
        {
            var sb = new StringBuilder();
            foreach (var id in duel.Watchers)
            {
                if (duel.Roster.Contains(id)) continue;
                sb.Append(sb.Length == 0 ? "spectating: " : ", ").Append(Game.NameOf(id));
            }
            return sb.ToString();
        }

        // Who's still in, with a dot per life left. Out of lives: dimmed.
        private void FillLives()
        {
            float x = 10f;
            int i = 0;
            if (!duel.TeamsOn)
            {
                TeamHead[] heads = teamHeads;
                foreach (TeamHead teamHead in heads)
                {
                    if (teamHead.Root.activeSelf)
                    {
                        teamHead.Root.SetActive(value: false);
                    }
                }
                foreach (ulong id in Sorted())
                {
                    LifeLine(i++, id, x, teams: false);
                    x += 30f;
                }
            }
            else
            {
                int k = 0;
                foreach (int team in TeamOrder())
                {
                    if (k >= teamHeads.Length)
                    {
                        break;
                    }
                    int lives = TeamLives(team);
                    TeamHead teamHead2 = teamHeads[k++];
                    if (!teamHead2.Root.activeSelf)
                    {
                        teamHead2.Root.SetActive(value: true);
                    }
                    UI.At(teamHead2.Rt, 0f, x, 380f, 26f);
                    // the team name in its color, the lives in white
                    teamHead2.Name.color = lives > 0 ? DuelSession.TeamColor(team) : UI.Mix(0.35f);
                    teamHead2.Left.color = lives > 0 ? UI.Txt : UI.Mix(0.35f);
                    SetText(teamHead2.Name, DuelSession.TeamName(team).ToUpperInvariant());
                    SetText(teamHead2.Left, (lives > 0) ? (lives.ToString(CultureInfo.InvariantCulture) + ((lives == 1) ? " life" : " lives")) : "out");
                    x += 26f;
                    foreach (ulong id in TeamPlayers(team))
                    {
                        if (i >= lifeRows.Length)
                        {
                            break;
                        }
                        LifeLine(i++, id, x, teams: true);
                        x += 30f;
                    }
                    x += 8f;
                }
                for (; k < teamHeads.Length; k++)
                {
                    if (teamHeads[k].Root.activeSelf)
                    {
                        teamHeads[k].Root.SetActive(value: false);
                    }
                }
                x -= 8f;
            }
            for (; i < lifeRows.Length; i++)
            {
                if (lifeRows[i].Root.activeSelf)
                {
                    lifeRows[i].Root.SetActive(value: false);
                }
            }
            livesPanel.sizeDelta = new Vector2(380f, x + 10f);
        }

        private Texture2D AvatarOf(ulong id)
        {
            Texture2D t;
            if (avatars.TryGetValue(id, out t) && t != null) return t;
            t = UI.Avatar(id, false);
            if (t != null) avatars[id] = t;
            return t;
        }


        private sealed class TeamHead
        {
            public GameObject Root;

            public RectTransform Rt;

            public TextMeshProUGUI Name;

            public TextMeshProUGUI Left;
        }


        private sealed class HitNum
        {
            public TextMeshProUGUI Text;

            public ulong Victim;

            public Vector3 At;

            public float Born = -10f;

            public float Value;

            public float Side;
        }


        private sealed class StatBlock
        {
            public RectTransform Root;

            public Image Frame;

            public RawImage Avatar;

            public TextMeshProUGUI Name;

            public TextMeshProUGUI Info;

            public readonly TextMeshProUGUI[] Labels = new TextMeshProUGUI[4];

            public readonly TextMeshProUGUI[,] Cells = new TextMeshProUGUI[5, 4];
        }


        private static string WhiteTag { get { return "<color=#" + ColorUtility.ToHtmlStringRGB(UI.Txt) + ">"; } }

        private sealed class TeamTitle
        {
            public TextMeshProUGUI Name;
        }


        private sealed class Group
        {
            public int Team;

            public readonly List<ulong> Ids = new List<ulong>();
        }


        private TextMeshProUGUI watched;


        private ulong shownWatched;


        private int shownWatchedPct;


        private int shownWatchedState;


        private readonly TeamHead[] teamHeads = new TeamHead[4];








        private readonly HitNum[] hitNums = new HitNum[16];


        private const float HitLife = 0.85f;


        private const float HitMerge = 0.3f;


        private float hitSide = 1f;










        private static readonly Color[] KnockStops = new Color[5]
        {
            Color.white,
            new Color(1f, 0.92f, 0.25f),
            new Color(1f, 0.55f, 0.12f),
            new Color(0.95f, 0.16f, 0.1f),
            new Color(0.6f, 0.04f, 0.04f)
        };


        private static readonly float[] KnockAt = new float[5] { 0f, 6f, 12f, 20f, 32f };


























        private static readonly string[] StatHeads = new string[4] { "hits", "acc", "dmg", "ko" };


        private static readonly float[] WideW = new float[4] { 120f, 76f, 88f, 60f };


        private static readonly float[] NarrowW = new float[4] { 0f, 66f, 76f, 48f };


        private RectTransform stats;


        private RectTransform statsWin;


        private TextMeshProUGUI statsTitle;


        private TextMeshProUGUI statsSub;


        private TextMeshProUGUI statsWatchers;


        private TextMeshProUGUI totalLabel;


        private Image totalLine;


        private static Color GunTxt { get { return UI.Mix(0.7f); } }


        private readonly Image[] bands = new Image[5];


        private readonly RawImage[] icons = new RawImage[4];


        private readonly StatBlock[] blocks = new StatBlock[8];


        private readonly TeamTitle[] teamTitles = new TeamTitle[4];


        private void HitNumberIn(ulong victim, Vector3 at, float value)
        {
            if (canvas == null || !Cfg.HitNumbers.Value)
            {
                return;
            }
            float unscaledTime = Time.unscaledTime;
            HitNum hitNum = null;
            HitNum[] nums = hitNums;
            foreach (HitNum hitNum2 in nums)
            {
                if (hitNum2 != null && hitNum2.Victim == victim && unscaledTime - hitNum2.Born < HitMerge)
                {
                    hitNum = hitNum2;
                    break;
                }
            }
            if (hitNum != null)
            {
                hitNum.Value += value;
                hitNum.Born = unscaledTime;
                hitNum.At = at;
            }
            else
            {
                nums = hitNums;
                foreach (HitNum hitNum3 in nums)
                {
                    if (hitNum == null || hitNum3.Born < hitNum.Born)
                    {
                        hitNum = hitNum3;
                    }
                }
                hitNum.Victim = victim;
                hitNum.Value = value;
                hitNum.Born = unscaledTime;
                hitNum.At = at;
                hitSide = 0f - hitSide;
                hitNum.Side = hitSide * Random.Range(0.75f, 1f);
            }
            SetText(hitNum.Text, Mathf.RoundToInt(hitNum.Value).ToString(CultureInfo.InvariantCulture));
            hitNum.Text.color = KnockColor(hitNum.Value);
        }


        public static Color KnockColor(float k)
        {
            return DuelSession.Ramp(KnockStops, KnockAt, k);
        }


        private void TickHitNumbersIn()
        {
            if (canvas == null || !canvas.gameObject.activeSelf)
            {
                return;
            }
            Camera camera = null;
            FirstPersonController localPlayer = Game.LocalPlayer;
            if (localPlayer != null && localPlayer.playerCamera != null && localPlayer.playerCamera.enabled)
            {
                camera = localPlayer.playerCamera;
            }
            else
            {
                KillCam killCam = Game.KillCam;
                if (killCam != null)
                {
                    camera = killCam.GetComponent<Camera>();
                }
            }
            float unscaledTime = Time.unscaledTime;
            float scaleFactor = canvas.scaleFactor;
            HitNum[] nums = hitNums;
            foreach (HitNum hitNum in nums)
            {
                float age = (unscaledTime - hitNum.Born) / HitLife;
                bool visible = age >= 0f && age < 1f && camera != null;
                Vector3 screen = Vector3.zero;
                if (visible)
                {
                    screen = camera.WorldToScreenPoint(hitNum.At);
                    visible = screen.z > 0.1f;
                }
                if (hitNum.Text.gameObject.activeSelf != visible)
                {
                    hitNum.Text.gameObject.SetActive(visible);
                }
                if (visible)
                {
                    float rise = 1f - (1f - age) * (1f - age);
                    float x = screen.x + hitNum.Side * (18f + 32f * rise) * scaleFactor;
                    float y = screen.y + (12f + 40f * rise) * scaleFactor;
                    hitNum.Text.rectTransform.position = new Vector3(x, y, 0f);
                    float size = Mathf.Lerp(1f, 0.72f, Mathf.InverseLerp(8f, 60f, screen.z));
                    float pop = ((age < 0.1f) ? Mathf.Lerp(1.35f, 1f, age / 0.1f) : 1f);
                    hitNum.Text.rectTransform.localScale = Vector3.one * (pop * size);
                    Color col = hitNum.Text.color;
                    col.a = ((age < 0.5f) ? 1f : (1f - (age - 0.5f) / 0.5f));
                    hitNum.Text.color = col;
                }
            }
        }


        private void LifeLine(int r, ulong id, float y, bool teams)
        {
            LifeRow lifeRow = lifeRows[r];
            if (!lifeRow.Root.activeSelf)
            {
                lifeRow.Root.SetActive(value: true);
            }
            UI.At(lifeRow.Rt, 0f, y, 380f, 28f);
            DuelSession.Line line = duel.LineOf(id);
            bool isOut = line.State == 2 || line.Lives <= 0;
            Color col = (isOut ? UI.Mix(0.35f) : ((id == Net.Me) ? UI.Txt : UI.Mix(0.8f)));
            int team = (teams ? duel.TeamOf(id) : 0);
            if (teams && !isOut)
            {
                col = DuelSession.TeamColor(team);
            }
            UI.At(lifeRow.Name.rectTransform, 14f, 0f, 170f, 28f);
            lifeRow.Name.color = col;
            SetText(lifeRow.Name, duel.ShownName(id));
            lifeRow.Out.enabled = isOut;
            bool alive = !isOut && line.State == 0;
            SetText(lifeRow.Pct, alive ? (Mathf.RoundToInt(line.Pct).ToString(CultureInfo.InvariantCulture) + "%") : "");
            if (alive)
            {
                lifeRow.Pct.color = DuelSession.PctColor(line.Pct);
            }
            int max = Mathf.Clamp(duel.Mode.Lives, 1, 5);
            for (int i = 0; i < 5; i++)
            {
                bool shown = !isOut && i < max;
                lifeRow.Pips[i].enabled = shown;
                if (shown)
                {
                    UI.At(lifeRow.Pips[i].rectTransform, 352f - (float)(max - 1 - i) * 18f, 8f, 12f, 12f);
                    bool has = i >= max - Mathf.Min(max, line.Lives);
                    lifeRow.Pips[i].color = ((!has) ? UI.Mix(0.2f) : ((line.State == 1) ? UI.Mix(0.55f) : UI.Txt));
                }
            }
        }


        private int TeamLives(int team)
        {
            int lives = 0;
            foreach (ulong id in duel.Roster)
            {
                if (duel.TeamOf(id) == team)
                {
                    lives += Mathf.Max(0, duel.LineOf(id).Lives);
                }
            }
            return lives;
        }


        private List<int> TeamOrder()
        {
            List<int> teams = new List<int>();
            foreach (ulong id in duel.Roster)
            {
                int team = duel.TeamOf(id);
                if (team > 0 && !teams.Contains(team))
                {
                    teams.Add(team);
                }
            }
            int mine = duel.TeamOf(Net.Me);
            teams.Sort(delegate(int a, int b)
            {
                int byLives = TeamLives(b).CompareTo(TeamLives(a));
                if (byLives != 0)
                {
                    return byLives;
                }
                if (a == mine)
                {
                    return -1;
                }
                return (b == mine) ? 1 : a.CompareTo(b);
            });
            return teams;
        }


        private List<ulong> TeamPlayers(int team)
        {
            List<ulong> ids = new List<ulong>();
            foreach (ulong id in duel.Roster)
            {
                if (duel.TeamOf(id) == team)
                {
                    ids.Add(id);
                }
            }
            ids.Sort(delegate(ulong a, ulong b)
            {
                DuelSession.Line line = duel.LineOf(a);
                DuelSession.Line line2 = duel.LineOf(b);
                int byLives = line2.Lives.CompareTo(line.Lives);
                return (byLives == 0) ? line.Pct.CompareTo(line2.Pct) : byLives;
            });
            return ids;
        }


        private void BuildStats(RectTransform root)
        {
            Image box = UI.Glass(root, UI.MenuGlassAlpha);
            stats = box.rectTransform;
            RectTransform statsRt = stats;
            Vector2 anchorMin = (stats.anchorMax = new Vector2(0.5f, 0.5f));
            statsRt.anchorMin = anchorMin;
            Image inner = UI.Panel(box.transform, Color.clear, UI.Round);
            UI.Fill(inner.rectTransform, 1f);
            statsWin = inner.rectTransform;
            statsTitle = UI.Label(statsWin, "", 30f, UI.Txt);
            statsSub = UI.Label(statsWin, "", 18f, UI.Dim, TextAlignmentOptions.MidlineRight);
            for (int i = 0; i <= 4; i++)
            {
                bands[i] = UI.Panel(statsWin, (i == 0) ? UI.Tint(0.12f) : UI.Tint(0.04f), UI.RoundSmall);
            }
            totalLine = UI.Panel(statsWin, UI.A(UI.Txt, 0.5f));
            totalLabel = UI.Label(statsWin, "<b>TOTAL</b>", 18f, UI.Txt, TextAlignmentOptions.Center);
            for (int j = 0; j < 4; j++)
            {
                icons[j] = UI.Node("gun", statsWin).gameObject.AddComponent<RawImage>();
                icons[j].raycastTarget = false;
                icons[j].color = GunTxt;
            }
            for (int k = 0; k < blocks.Length; k++)
            {
                StatBlock statBlock = new StatBlock();
                statBlock.Root = UI.Node("player", statsWin);
                statBlock.Frame = UI.Panel(statBlock.Root, UI.Tint(0.2f), UI.RoundSmall);
                statBlock.Avatar = UI.Node("avatar", statBlock.Root).gameObject.AddComponent<RawImage>();
                statBlock.Avatar.raycastTarget = false;
                statBlock.Name = UI.Label(statBlock.Root, "", 20f, UI.Txt);
                statBlock.Name.enableWordWrapping = false;
                statBlock.Name.overflowMode = TextOverflowModes.Ellipsis;
                statBlock.Info = UI.Label(statBlock.Root, "", 15f, UI.Dim);
                statBlock.Info.enableWordWrapping = false;
                for (int l = 0; l < 4; l++)
                {
                    statBlock.Labels[l] = UI.Label(statBlock.Root, StatHeads[l], 14f, UI.Dim, TextAlignmentOptions.Center);
                }
                for (int m = 0; m <= 4; m++)
                {
                    for (int n = 0; n < 4; n++)
                    {
                        TextMeshProUGUI cell = UI.Label(statBlock.Root, "", (m == 0) ? 23f : 17f, UI.Txt, TextAlignmentOptions.Center);
                        if (m == 0)
                        {
                            cell.fontStyle = FontStyles.Bold;
                        }
                        cell.enableWordWrapping = false;
                        cell.fontSizeMax = cell.fontSize;
                        cell.fontSizeMin = cell.fontSize * 0.7f;
                        cell.enableAutoSizing = true;
                        statBlock.Cells[m, n] = cell;
                    }
                }
                statBlock.Root.gameObject.SetActive(value: false);
                blocks[k] = statBlock;
            }
            for (int made = 0; made < teamTitles.Length; made++)
            {
                TeamTitle teamTitle = new TeamTitle
                {
                    Name = UI.Label(statsWin, "", 18f, UI.Txt)
                };
                teamTitle.Name.enableWordWrapping = false;
                teamTitle.Name.gameObject.SetActive(value: false);
                teamTitles[made] = teamTitle;
            }
            statsWatchers = UI.Label(statsWin, "", 16f, UI.Dim);
            stats.gameObject.SetActive(value: false);
        }


        private List<Group> Groups()
        {
            List<Group> groups = new List<Group>();
            if (duel.TeamsOn)
            {
                foreach (int team in TeamOrder())
                {
                    Group group = new Group
                    {
                        Team = team
                    };
                    group.Ids.AddRange(TeamPlayers(team));
                    if (group.Ids.Count > 0)
                    {
                        groups.Add(group);
                    }
                }
                Group group2 = new Group();
                foreach (ulong id in Sorted())
                {
                    if (duel.TeamOf(id) == 0)
                    {
                        group2.Ids.Add(id);
                    }
                }
                if (group2.Ids.Count > 0)
                {
                    groups.Add(group2);
                }
            }
            else
            {
                Group group3 = new Group();
                group3.Ids.AddRange(Sorted());
                groups.Add(group3);
            }
            return groups;
        }


        private void FillStats()
        {
            List<Group> groups = Groups();
            int players = 0;
            foreach (Group g in groups)
            {
                players += g.Ids.Count;
            }
            bool teamsOn = duel.TeamsOn;
            bool versus = ((!teamsOn) ? (players == 2) : (groups.Count == 2 && groups[0].Ids.Count <= 4 && groups[1].Ids.Count <= 4));
            List<ulong> left = null;
            List<ulong> right = null;
            if (versus)
            {
                if (teamsOn)
                {
                    int mine = ((groups[1].Team == duel.TeamOf(Net.Me)) ? 1 : 0);
                    left = groups[mine].Ids;
                    right = groups[1 - mine].Ids;
                }
                else
                {
                    List<ulong> ids = groups[0].Ids;
                    int mine = ((ids.Count > 1 && ids[1] == Net.Me) ? 1 : 0);
                    left = new List<ulong> { ids[mine] };
                    right = new List<ulong> { ids[1 - mine] };
                }
            }
            int perSide = (versus ? Mathf.Max(left.Count, right.Count) : players);
            float[] cw = ((versus ? (perSide == 1) : (players <= 4)) ? WideW : NarrowW);
            float bw = 0f;
            float[] widths = cw;
            foreach (float w in widths)
            {
                bw += w;
            }
            float yTeams = 60f;
            float yHead = yTeams + (teamsOn ? 30f : 0f);
            float yLabels = yHead + 58f;
            float yTotal = yLabels + 26f;
            float yGuns = yTotal + 42f;
            string watching = WatchList();
            float totalH = yGuns + 160f + 14f + ((watching.Length > 0) ? 34f : 0f);
            List<KeyValuePair<ulong, float>> places = new List<KeyValuePair<ulong, float>>();
            HashSet<ulong> mirrored = new HashSet<ulong>();
            List<KeyValuePair<int, Vector2>> teamSpans = new List<KeyValuePair<int, Vector2>>();
            float totalW;
            float labelX;
            if (versus)
            {
                float sideW = (float)perSide * bw + (float)(perSide - 1) * 12f;
                totalW = 48f + sideW * 2f + 150f + 24f;
                labelX = 24f + sideW + 12f;
                for (int j = 0; j < left.Count; j++)
                {
                    places.Add(new KeyValuePair<ulong, float>(left[j], labelX - 12f - (float)(j + 1) * bw - (float)j * 12f));
                }
                for (int k = 0; k < right.Count; k++)
                {
                    places.Add(new KeyValuePair<ulong, float>(right[k], labelX + 150f + 12f + (float)k * (bw + 12f)));
                    mirrored.Add(right[k]);
                }
                if (teamsOn)
                {
                    teamSpans.Add(new KeyValuePair<int, Vector2>(duel.TeamOf(left[0]), new Vector2(labelX - 12f - (float)left.Count * bw - (float)(left.Count - 1) * 12f, labelX - 12f)));
                    teamSpans.Add(new KeyValuePair<int, Vector2>(duel.TeamOf(right[0]), new Vector2(labelX + 150f + 12f, labelX + 150f + 12f + (float)right.Count * bw + (float)(right.Count - 1) * 12f)));
                }
            }
            else
            {
                labelX = 24f;
                float nextX = 186f;
                for (int l = 0; l < groups.Count; l++)
                {
                    if (l > 0)
                    {
                        nextX += 20f;
                    }
                    float x = nextX;
                    foreach (ulong id in groups[l].Ids)
                    {
                        places.Add(new KeyValuePair<ulong, float>(id, nextX));
                        nextX += bw + 12f;
                    }
                    if (teamsOn && groups[l].Team > 0)
                    {
                        teamSpans.Add(new KeyValuePair<int, Vector2>(groups[l].Team, new Vector2(x, nextX - 12f)));
                    }
                }
                totalW = nextX - 12f + 24f;
            }
            stats.sizeDelta = new Vector2(totalW + 2f, totalH + 2f);
            SetText(statsTitle, results ?? duel.Mode.Name);
            UI.At(statsTitle.rectTransform, 24f, 12f, totalW - 48f, 40f);
            SetText(statsSub, (results != null) ? (duel.Mode.Name + "   " + duel.Stage.Name) : duel.Stage.Name);
            UI.At(statsSub.rectTransform, totalW - 24f - 400f, 12f, 400f, 40f);
            for (int m = 0; m <= 4; m++)
            {
                bands[m].enabled = m == 0 || m % 2 == 0;
                float y = ((m == 0) ? yTotal : (yGuns + (float)(m - 1) * 40f));
                UI.At(bands[m].rectTransform, 12f, y + 2f, totalW - 24f, ((m == 0) ? 42f : 40f) - 4f);
            }
            UI.At(totalLine.rectTransform, 12f, yTotal + 42f - 3f, totalW - 24f, 2f);
            UI.At(totalLabel.rectTransform, labelX, yTotal, 150f, 42f);
            for (int n = 0; n < 4; n++)
            {
                Texture2D icon = GunIcons.Of(n);
                icons[n].texture = icon;
                icons[n].enabled = icon != null;
                float iconH = 26f;
                float iconW = ((icon != null) ? (iconH * (float)icon.width / (float)icon.height) : iconH);
                if (iconW > 134f)
                {
                    iconH *= 134f / iconW;
                    iconW = 134f;
                }
                UI.At(icons[n].rectTransform, labelX + (150f - iconW) * 0.5f, yGuns + (float)n * 40f + (40f - iconH) * 0.5f, iconW, iconH);
            }
            for (int t = 0; t < teamTitles.Length; t++)
            {
                TeamTitle teamTitle = teamTitles[t];
                bool on = t < teamSpans.Count;
                if (teamTitle.Name.gameObject.activeSelf != on) teamTitle.Name.gameObject.SetActive(on);
                if (on)
                {
                    int key = teamSpans[t].Key;
                    Vector2 value = teamSpans[t].Value;
                    int lives = TeamLives(key);
                    // the team name in its color, the lives in white
                    teamTitle.Name.color = lives > 0 ? DuelSession.TeamColor(key) : UI.Mix(0.35f);
                    UI.At(teamTitle.Name.rectTransform, value.x, yTeams, value.y - value.x, 24f);
                    SetText(teamTitle.Name, DuelSession.TeamName(key).ToUpperInvariant() + "   <size=15>" + ((lives > 0) ? (WhiteTag + lives.ToString(CultureInfo.InvariantCulture) + ((lives == 1) ? " life" : " lives") + "</color>") : "out") + "</size>");
                }
            }
            int blockAt = 0;
            for (int p = 0; p < places.Count; p++)
            {
                if (blockAt >= blocks.Length)
                {
                    break;
                }
                ulong key2 = places[p].Key;
                int rank = ((!teamsOn && !versus) ? (p + 1) : 0);
                Block(blocks[blockAt++], key2, places[p].Value, bw, cw, mirrored.Contains(key2), rank, yHead, yLabels, yTotal, yGuns, totalH);
            }
            for (; blockAt < blocks.Length; blockAt++)
            {
                if (blocks[blockAt].Root.gameObject.activeSelf)
                {
                    blocks[blockAt].Root.gameObject.SetActive(value: false);
                }
            }
            statsWatchers.gameObject.SetActive(watching.Length > 0);
            if (watching.Length > 0)
            {
                SetText(statsWatchers, watching);
                UI.At(statsWatchers.rectTransform, 24f, yGuns + 160f + 8f, totalW - 48f, 28f);
            }
        }


        private static string Short(int n)
        {
            CultureInfo invariantCulture = CultureInfo.InvariantCulture;
            if (n < 1000)
            {
                return n.ToString(invariantCulture);
            }
            if (n < 10000)
            {
                return (Mathf.Floor((float)n / 100f) / 10f).ToString("0.#", invariantCulture) + "k";
            }
            return (n / 1000).ToString(invariantCulture) + "k";
        }


        private void Block(StatBlock bl, ulong id, float x, float bw, float[] cw, bool mirrored, int rank, float yHead, float yLabels, float yTotal, float yGuns, float height)
        {
            if (!bl.Root.gameObject.activeSelf)
            {
                bl.Root.gameObject.SetActive(value: true);
            }
            UI.At(bl.Root, x, 0f, bw, height);
            CultureInfo invariantCulture = CultureInfo.InvariantCulture;
            DuelSession.Line line = duel.LineOf(id);
            bool isOut = line.State == 2;
            Texture2D avatar = AvatarOf(id);
            bl.Avatar.texture = avatar;
            bl.Avatar.enabled = avatar != null;
            bl.Frame.enabled = avatar == null;
            float x2 = (mirrored ? (bw - 40f) : 0f);
            float x3 = (mirrored ? 0f : 48f);
            UI.At(bl.Avatar.rectTransform, x2, yHead + 6f, 40f, 40f);
            UI.At(bl.Frame.rectTransform, x2, yHead + 6f, 40f, 40f);
            TextAlignmentOptions textAlignmentOptions = (mirrored ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft);
            TextMeshProUGUI name = bl.Name;
            TextAlignmentOptions alignment = (bl.Info.alignment = textAlignmentOptions);
            name.alignment = alignment;
            UI.At(bl.Name.rectTransform, x3, yHead + 2f, bw - 48f, 28f);
            UI.At(bl.Info.rectTransform, x3, yHead + 28f, bw - 48f, 22f);
            bl.Name.color = ((duel.TeamsOn && !isOut) ? DuelSession.TeamColor(duel.TeamOf(id)) : (isOut ? UI.Mix(0.4f) : UI.Txt));
            SetText(bl.Name, duel.ShownName(id));
            string info = (isOut ? "out" : (line.Lives.ToString(invariantCulture) + ((line.Lives == 1) ? " life" : " lives")));
            if (rank > 0)
            {
                info = "#" + rank.ToString(invariantCulture) + "   " + info;
            }
            if (line.State == 0)
            {
                info = info + "   <color=#" + ColorUtility.ToHtmlStringRGB(DuelSession.PctColor(line.Pct)) + ">" + Mathf.RoundToInt(line.Pct).ToString(invariantCulture) + "%</color>";
            }
            SetText(bl.Info, info);
            float[] colX = new float[4];
            float colAt = 0f;
            for (int i = 0; i < 4; i++)
            {
                int col = (mirrored ? (3 - i) : i);
                colX[col] = colAt;
                colAt += cw[col];
            }
            for (int j = 0; j < 4; j++)
            {
                bool shown = cw[j] > 0f;
                bl.Labels[j].gameObject.SetActive(shown);
                if (shown)
                {
                    UI.At(bl.Labels[j].rectTransform, colX[j], yLabels, cw[j], 26f);
                }
            }
            for (int k = 0; k <= 4; k++)
            {
                int shots;
                int hits;
                float dealt;
                int kos;
                if (k == 0)
                {
                    shots = (hits = (kos = 0));
                    dealt = 0f;
                    for (int l = 0; l < 4; l++)
                    {
                        shots += line.GunShots[l];
                        hits += line.GunHits[l];
                        dealt += line.GunDealt[l];
                    }
                    kos = line.Kills;
                }
                else
                {
                    shots = line.GunShots[k - 1];
                    hits = line.GunHits[k - 1];
                    kos = line.GunKos[k - 1];
                    dealt = line.GunDealt[k - 1];
                }
                float y = ((k == 0) ? yTotal : (yGuns + (float)(k - 1) * 40f));
                float h = ((k == 0) ? 42f : 40f);
                string[] cells = new string[4]
                {
                    Short(hits) + "/" + Short(shots),
                    (shots > 0) ? (Mathf.RoundToInt(100f * (float)hits / (float)shots).ToString(invariantCulture) + "%") : "-",
                    Short(Mathf.RoundToInt(dealt)) + "%",
                    kos.ToString(invariantCulture)
                };
                bool empty = shots == 0 && dealt <= 0f && kos == 0;
                for (int m = 0; m < 4; m++)
                {
                    TextMeshProUGUI cell = bl.Cells[k, m];
                    bool shown = cw[m] > 0f;
                    if (cell.gameObject.activeSelf != shown)
                    {
                        cell.gameObject.SetActive(shown);
                    }
                    if (shown)
                    {
                        UI.At(cell.rectTransform, colX[m], y, cw[m], h);
                        SetText(cell, cells[m]);
                        cell.color = (empty ? UI.Mix((k == 0) ? 0.45f : 0.3f) : ((k == 0) ? UI.Txt : GunTxt));
                    }
                }
            }
        }
    }
}
