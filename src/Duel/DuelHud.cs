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


            public Image Mark;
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

        public void Show(bool on)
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

        public void Say(string text)
        {
            if (line == null) return;
            line.text = text;
            line.gameObject.SetActive(true);
            lineUntil = Time.unscaledTime + 2.5f;
        }

        public void BoardChanged() { dirty = true; }

        // The match is over: the scoreboard stays up with the winner on top, and the winner big above it.
        public void Results(string text, ulong winner, int team = 0)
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
                List<string> list = new List<string>();
                foreach (ulong item in duel.Roster)
                {
                    if (duel.TeamOf(item) == team)
                    {
                        list.Add(Game.PlainName(item));
                    }
                }
                SetText(winnerTag, (duel.TeamOf(Net.Me) == team) ? ("your team wins  ·  " + string.Join(", ", list)) : string.Join(", ", list));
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
            UI.Prepare();
            canvas = UI.MakeCanvas("ST_DuelHud", 450);
            Object.Destroy(canvas.GetComponent<GraphicRaycaster>());
            RectTransform rectTransform = (RectTransform)canvas.transform;
            line = Centered(rectTransform, 24f, UI.Txt, new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(900f, 40f));
            line.gameObject.SetActive(value: false);
            top = Centered(rectTransform, 22f, UI.Txt, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(900f, 36f));
            status = Centered(rectTransform, 18f, UI.A(UI.Txt, 0.6f), new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(700f, 30f));
            count = Centered(rectTransform, 150f, UI.Txt, new Vector2(0.5f, 0.5f), new Vector2(0f, 140f), new Vector2(400f, 220f));
            pct = UI.Label(rectTransform, "", 64f, Color.white, TextAlignmentOptions.Center, UI.HudFont);
            RectTransform rectTransform2 = pct.rectTransform;
            Vector2 anchorMin = (rectTransform2.anchorMax = new Vector2(0.5f, 0f));
            rectTransform2.anchorMin = anchorMin;
            rectTransform2.sizeDelta = new Vector2(400f, 90f);
            rectTransform2.anchoredPosition = new Vector2(0f, 80f);
            pct.gameObject.SetActive(value: false);
            watched = Centered(rectTransform, 28f, UI.Txt, new Vector2(0.5f, 0f), new Vector2(0f, 168f), new Vector2(700f, 40f));
            watched.gameObject.SetActive(value: false);
            for (int i = 0; i < hitNums.Length; i++)
            {
                TextMeshProUGUI textMeshProUGUI = UI.Label(rectTransform, "", 28f, Color.white, TextAlignmentOptions.Center, UI.HudFont);
                RectTransform rectTransform3 = textMeshProUGUI.rectTransform;
                anchorMin = (textMeshProUGUI.rectTransform.anchorMax = Vector2.zero);
                rectTransform3.anchorMin = anchorMin;
                textMeshProUGUI.rectTransform.sizeDelta = new Vector2(160f, 50f);
                textMeshProUGUI.enableWordWrapping = false;
                textMeshProUGUI.outlineWidth = 0.22f;
                textMeshProUGUI.outlineColor = new Color32(0, 0, 0, 220);
                textMeshProUGUI.fontMaterial.EnableKeyword("OUTLINE_ON");
                textMeshProUGUI.gameObject.SetActive(value: false);
                hitNums[i] = new HitNum
                {
                    Text = textMeshProUGUI
                };
            }
            count.gameObject.SetActive(value: false);
            banner = UI.Node("winner", rectTransform);
            RectTransform rectTransform4 = banner;
            anchorMin = (banner.anchorMax = new Vector2(0.5f, 1f));
            rectTransform4.anchorMin = anchorMin;
            banner.pivot = new Vector2(0.5f, 1f);
            banner.sizeDelta = new Vector2(1000f, 140f);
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
            Image image = UI.Glass(rectTransform, 0.88f);
            board = image.rectTransform;
            RectTransform rectTransform5 = board;
            anchorMin = (board.anchorMax = new Vector2(0.5f, 0.5f));
            rectTransform5.anchorMin = anchorMin;
            Image image2 = UI.Panel(image.transform, Color.clear, UI.Round);
            UI.Fill(image2.rectTransform, 1f);
            rows = image2.rectTransform;
            // header: map over the mode in small, the mode big, facts in pills and the clock on the right
            sub = UI.Label(rows, "", 15f, UI.Dim);
            sub.enableWordWrapping = false;
            UI.At(sub.rectTransform, 28f, 20f, 440f, 22f);
            title = UI.Label(rows, "", 32f, UI.Txt);
            title.enableWordWrapping = false;
            UI.At(title.rectTransform, 28f, 44f, 440f, 42f);
            playersPill = UI.Pill(rows, "");
            limitPill = UI.Pill(rows, "");
            var cb = UI.Panel(rows, UI.RowBack, UI.RoundSmall);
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
                RectTransform rectTransform6 = UI.Node("row", rows);
                UI.At(rectTransform6, 0f, 0f, W, RowH);
                row.Root = rectTransform6.gameObject;
                row.Rt = rectTransform6;
                row.Bar = UI.Panel(rectTransform6, UI.RowBack, UI.RoundSmall);
                UI.At(row.Bar.rectTransform, 16f, 0f, W - 32f, RowH);
                row.Highlight = UI.Accent(rectTransform6);
                UI.At(row.Highlight.rectTransform, 16f, 0f, W - 32f, RowH);
                row.Place = UI.Label(rectTransform6, "", 17f, UI.Dim, TextAlignmentOptions.Center);
                UI.At(row.Place.rectTransform, 24f, 0f, 30f, RowH);
                row.Frame = UI.Panel(rectTransform6, UI.Tint(0.2f), UI.RoundSmall);
                UI.At(row.Frame.rectTransform, 62f, 6f, 32f, 32f);
                row.Avatar = UI.Node("avatar", rectTransform6).gameObject.AddComponent<RawImage>();
                row.Avatar.raycastTarget = false;
                UI.At(row.Avatar.rectTransform, 62f, 6f, 32f, 32f);
                row.Name = UI.Label(rectTransform6, "", 20f, UI.Txt);
                row.Name.enableWordWrapping = false;
                UI.At(row.Name.rectTransform, 106f, 0f, 310f, RowH);
                for (int l = 0; l < 4; l++)
                {
                    row.Cells[l] = UI.Label(rectTransform6, "", l == 0 ? 24f : 18f, l == 0 ? UI.Txt : UI.Mix(0.82f), TextAlignmentOptions.Center);
                    row.Cells[l].enableWordWrapping = false;
                    UI.At(row.Cells[l].rectTransform, CellX[l], 0f, CellW[l], RowH);
                }
                boardRows[k] = row;
            }
            watchers = UI.Label(rows, "", 15f, UI.Dim);
            board.gameObject.SetActive(value: false);
            BuildStats(rectTransform);
            Image image3 = UI.Glass(rectTransform);
            livesPanel = image3.rectTransform;
            RectTransform rectTransform7 = livesPanel;
            anchorMin = (livesPanel.anchorMax = new Vector2(1f, 1f));
            rectTransform7.anchorMin = anchorMin;
            livesPanel.pivot = new Vector2(1f, 1f);
            livesPanel.anchoredPosition = new Vector2(-24f, -24f);
            for (int m = 0; m < 8; m++)
            {
                LifeRow lifeRow = new LifeRow();
                RectTransform rectTransform8 = UI.Node("life", livesPanel);
                UI.At(rectTransform8, 0f, 10f + (float)m * 30f, 380f, 28f);
                lifeRow.Root = rectTransform8.gameObject;
                lifeRow.Rt = rectTransform8;
                lifeRow.Mark = UI.Panel(rectTransform8, UI.Txt);
                UI.At(lifeRow.Mark.rectTransform, 6f, 5f, 3f, 18f);
                lifeRow.Mark.enabled = false;
                lifeRow.Name = UI.Label(rectTransform8, "", 18f, UI.Txt);
                UI.MainFont(lifeRow.Name);
                UI.At(lifeRow.Name.rectTransform, 14f, 0f, 170f, 28f);
                lifeRow.Name.enableWordWrapping = false;
                lifeRow.Name.overflowMode = TextOverflowModes.Ellipsis;
                lifeRow.Pct = UI.Label(rectTransform8, "", 18f, UI.Txt, TextAlignmentOptions.MidlineRight, UI.HudFont);
                UI.At(lifeRow.Pct.rectTransform, 184f, 0f, 70f, 28f);
                lifeRow.Out = UI.Label(rectTransform8, "out", 18f, UI.Mix(0.35f), TextAlignmentOptions.MidlineRight);
                UI.At(lifeRow.Out.rectTransform, 260f, 0f, 106f, 28f);
                for (int n = 0; n < 5; n++)
                {
                    lifeRow.Pips[n] = UI.Panel(rectTransform8, UI.Txt, UI.RoundSmall);
                }
                lifeRows[m] = lifeRow;
            }
            for (int num = 0; num < teamHeads.Length; num++)
            {
                TeamHead teamHead = new TeamHead();
                RectTransform rectTransform9 = UI.Node("team", livesPanel);
                UI.At(rectTransform9, 0f, 0f, 380f, 26f);
                teamHead.Root = rectTransform9.gameObject;
                teamHead.Rt = rectTransform9;
                teamHead.Name = UI.Label(rectTransform9, "", 17f, UI.Txt);
                UI.MainFont(teamHead.Name);
                UI.At(teamHead.Name.rectTransform, 14f, 0f, 200f, 26f);
                teamHead.Left = UI.Label(rectTransform9, "", 17f, UI.Txt, TextAlignmentOptions.MidlineRight);
                UI.At(teamHead.Left.rectTransform, 200f, 0f, 166f, 26f);
                teamHead.Root.SetActive(value: false);
                teamHeads[num] = teamHead;
            }
            livesPanel.gameObject.SetActive(value: false);
        }

        public void Update()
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
            bool flag = countdownLeft > 0f && !duel.Over && !Cover.Up;
            if (count.gameObject.activeSelf != flag)
            {
                count.gameObject.SetActive(flag);
            }
            if (flag)
            {
                SetText(count, Mathf.CeilToInt(countdownLeft).ToString(CultureInfo.InvariantCulture));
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
            bool flag2 = duel.Mode.Smash && !duel.Spectating;
            if (pct.gameObject.activeSelf != flag2)
            {
                pct.gameObject.SetActive(flag2);
            }
            if (flag2)
            {
                SetText(pct, duel.PctText);
                Color color = DuelSession.PctColor(duel.LineOf(Net.Me).Pct);
                if (pct.color != color)
                {
                    pct.color = color;
                }
            }
            ulong watchedId = duel.WatchedId;
            bool smash = duel.Mode.Smash;
            if (watched.gameObject.activeSelf != (watchedId != 0))
            {
                watched.gameObject.SetActive(watchedId != 0);
            }
            int num = ((watchedId != 0L) ? (smash ? Mathf.RoundToInt(duel.LineOf(watchedId).Pct) : duel.HealthShown(watchedId)) : 0);
            int num2 = ((smash && watchedId != 0L) ? duel.LineOf(watchedId).State : 0);
            if (watchedId != 0L && (watchedId != shownWatched || num != shownWatchedPct || num2 != shownWatchedState))
            {
                DuelSession.Line line = duel.LineOf(watchedId);
                shownWatched = watchedId;
                shownWatchedPct = num;
                shownWatchedState = num2;
                Color color2 = (duel.TeamsOn ? DuelSession.TeamColor(duel.TeamOf(watchedId)) : UI.Txt);
                string text = ((!smash) ? (num.ToString(CultureInfo.InvariantCulture) + " hp") : ((num2 == 0) ? (num.ToString(CultureInfo.InvariantCulture) + "%") : "-"));
                Color color3 = ((!smash) ? UI.Txt : ((num2 == 0) ? DuelSession.PctColor(line.Pct) : UI.Dim));
                SetText(watched, "<color=#" + ColorUtility.ToHtmlStringRGB(color2) + ">" + duel.ShownName(watchedId) + "</color>   <color=#" + ColorUtility.ToHtmlStringRGB(color3) + ">" + text + "</color>");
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
            bool flag3 = results != null || (!Shell.IsOpen && !Game.Typing && UnityInput.Current.GetKey(KeyCode.Tab));
            bool flag4 = duel.Mode.Smash && Cfg.SmashDetailed.Value;
            bool flag5 = flag3 && flag4;
            bool flag6 = flag3 && !flag4;
            if (board.gameObject.activeSelf != flag6)
            {
                board.gameObject.SetActive(flag6);
                dirty = true;
            }
            if (stats.gameObject.activeSelf != flag5)
            {
                stats.gameObject.SetActive(flag5);
                dirty = true;
            }
            if (flag3 && Time.unscaledTime >= nextAvatarTry)
            {
                nextAvatarTry = Time.unscaledTime + 1f;
                foreach (ulong item in duel.Roster)
                {
                    if ((!avatars.TryGetValue(item, out var value) || !(value != null)) && AvatarOf(item) != null)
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
                if (flag5)
                {
                    FillStats();
                }
                else if (flag3)
                {
                    Fill();
                }
                else
                {
                    dirty = false;
                }
            }
        }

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
            List<ulong> list = all.Count > MaxRows ? all.GetRange(0, MaxRows) : all;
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
                bool on = j < list.Count;
                if (row.Root.activeSelf != on) row.Root.SetActive(on);
                if (!on) continue;
                UI.At(row.Rt, 0f, y + j * RowStep, W, RowH);
                ulong id = list[j];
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
            y += list.Count * RowStep;

            string text = WatchList();
            watchers.gameObject.SetActive(text.Length > 0);
            if (text.Length > 0)
            {
                SetText(watchers, text);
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
            float num = 10f;
            int i = 0;
            if (!duel.TeamsOn)
            {
                TeamHead[] array = teamHeads;
                foreach (TeamHead teamHead in array)
                {
                    if (teamHead.Root.activeSelf)
                    {
                        teamHead.Root.SetActive(value: false);
                    }
                }
                foreach (ulong item in Sorted())
                {
                    LifeLine(i++, item, num, teams: false);
                    num += 30f;
                }
            }
            else
            {
                int k = 0;
                foreach (int item2 in TeamOrder())
                {
                    if (k >= teamHeads.Length)
                    {
                        break;
                    }
                    int num2 = TeamLives(item2);
                    TeamHead teamHead2 = teamHeads[k++];
                    if (!teamHead2.Root.activeSelf)
                    {
                        teamHead2.Root.SetActive(value: true);
                    }
                    UI.At(teamHead2.Rt, 0f, num, 380f, 26f);
                    Color color = ((num2 > 0) ? DuelSession.TeamColor(item2) : UI.Mix(0.35f));
                    TextMeshProUGUI name = teamHead2.Name;
                    Color color3 = (teamHead2.Left.color = color);
                    name.color = color3;
                    SetText(teamHead2.Name, DuelSession.TeamName(item2).ToUpperInvariant());
                    SetText(teamHead2.Left, (num2 > 0) ? (num2.ToString(CultureInfo.InvariantCulture) + ((num2 == 1) ? " life" : " lives")) : "out");
                    num += 26f;
                    foreach (ulong item3 in TeamPlayers(item2))
                    {
                        if (i >= lifeRows.Length)
                        {
                            break;
                        }
                        LifeLine(i++, item3, num, teams: true);
                        num += 30f;
                    }
                    num += 8f;
                }
                for (; k < teamHeads.Length; k++)
                {
                    if (teamHeads[k].Root.activeSelf)
                    {
                        teamHeads[k].Root.SetActive(value: false);
                    }
                }
                num -= 8f;
            }
            for (; i < lifeRows.Length; i++)
            {
                if (lifeRows[i].Root.activeSelf)
                {
                    lifeRows[i].Root.SetActive(value: false);
                }
            }
            livesPanel.sizeDelta = new Vector2(380f, num + 10f);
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


        private sealed class TeamTitle
        {
            public Image Bar;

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


        private const float LifeRowH = 30f;


        private const float HeadH = 26f;


        private const float TeamGap = 8f;


        private readonly HitNum[] hitNums = new HitNum[16];


        private const float HitLife = 0.85f;


        private const float HitMerge = 0.3f;


        private float hitSide = 1f;


        private const float HitLift = 12f;


        private const float HitRise = 40f;


        private const float HitOut = 18f;


        private const float HitDrift = 32f;


        private static readonly Color[] KnockStops = new Color[5]
        {
            Color.white,
            new Color(1f, 0.92f, 0.25f),
            new Color(1f, 0.55f, 0.12f),
            new Color(0.95f, 0.16f, 0.1f),
            new Color(0.6f, 0.04f, 0.04f)
        };


        private static readonly float[] KnockAt = new float[5] { 0f, 6f, 12f, 20f, 32f };


        private const int MaxSide = 4;


        private const int Guns = 4;


        private const float SPad = 24f;


        private const float Mid = 150f;


        private const float BlockGap = 12f;


        private const float GroupGap = 20f;


        private const float STitle = 60f;


        private const float STeam = 30f;


        private const float SHead = 58f;


        private const float SLabels = 26f;


        private const float STotal = 42f;


        private const float SRow = 40f;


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


        private static readonly Color GunTxt = UI.Mix(0.7f);


        private readonly Image[] bands = new Image[5];


        private readonly RawImage[] icons = new RawImage[4];


        private readonly StatBlock[] blocks = new StatBlock[8];


        private readonly TeamTitle[] teamTitles = new TeamTitle[4];


        public void HitNumber(ulong victim, Vector3 at, float value)
        {
            if (canvas == null || !Cfg.HitNumbers.Value)
            {
                return;
            }
            float unscaledTime = Time.unscaledTime;
            HitNum hitNum = null;
            HitNum[] array = hitNums;
            foreach (HitNum hitNum2 in array)
            {
                if (hitNum2 != null && hitNum2.Victim == victim && unscaledTime - hitNum2.Born < 0.3f)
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
                array = hitNums;
                foreach (HitNum hitNum3 in array)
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


        public void TickHitNumbers()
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
            HitNum[] array = hitNums;
            foreach (HitNum hitNum in array)
            {
                float num = (unscaledTime - hitNum.Born) / 0.85f;
                bool flag = num >= 0f && num < 1f && camera != null;
                Vector3 vector = Vector3.zero;
                if (flag)
                {
                    vector = camera.WorldToScreenPoint(hitNum.At);
                    flag = vector.z > 0.1f;
                }
                if (hitNum.Text.gameObject.activeSelf != flag)
                {
                    hitNum.Text.gameObject.SetActive(flag);
                }
                if (flag)
                {
                    float num2 = 1f - (1f - num) * (1f - num);
                    float x = vector.x + hitNum.Side * (18f + 32f * num2) * scaleFactor;
                    float y = vector.y + (12f + 40f * num2) * scaleFactor;
                    hitNum.Text.rectTransform.position = new Vector3(x, y, 0f);
                    float num3 = Mathf.Lerp(1f, 0.72f, Mathf.InverseLerp(8f, 60f, vector.z));
                    float num4 = ((num < 0.1f) ? Mathf.Lerp(1.35f, 1f, num / 0.1f) : 1f);
                    hitNum.Text.rectTransform.localScale = Vector3.one * (num4 * num3);
                    Color color = hitNum.Text.color;
                    color.a = ((num < 0.5f) ? 1f : (1f - (num - 0.5f) / 0.5f));
                    hitNum.Text.color = color;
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
            bool flag = line.State == 2 || line.Lives <= 0;
            Color color = (flag ? UI.Mix(0.35f) : ((id == Net.Me) ? UI.Txt : UI.Mix(0.8f)));
            int team = (teams ? duel.TeamOf(id) : 0);
            if (teams && !flag)
            {
                color = DuelSession.TeamColor(team);
            }
            lifeRow.Mark.enabled = teams;
            if (teams)
            {
                lifeRow.Mark.color = UI.A(DuelSession.TeamColor(team), flag ? 0.35f : 1f);
            }
            float num = (teams ? 18f : 14f);
            UI.At(lifeRow.Name.rectTransform, num, 0f, 184f - num, 28f);
            lifeRow.Name.color = color;
            SetText(lifeRow.Name, duel.ShownName(id));
            lifeRow.Out.enabled = flag;
            bool flag2 = !flag && line.State == 0;
            SetText(lifeRow.Pct, flag2 ? (Mathf.RoundToInt(line.Pct).ToString(CultureInfo.InvariantCulture) + "%") : "");
            if (flag2)
            {
                lifeRow.Pct.color = DuelSession.PctColor(line.Pct);
            }
            int num2 = Mathf.Clamp(duel.Mode.Lives, 1, 5);
            for (int i = 0; i < 5; i++)
            {
                bool flag3 = !flag && i < num2;
                lifeRow.Pips[i].enabled = flag3;
                if (flag3)
                {
                    UI.At(lifeRow.Pips[i].rectTransform, 352f - (float)(num2 - 1 - i) * 18f, 8f, 12f, 12f);
                    bool flag4 = i >= num2 - Mathf.Min(num2, line.Lives);
                    lifeRow.Pips[i].color = ((!flag4) ? UI.Mix(0.2f) : ((line.State == 1) ? UI.Mix(0.55f) : UI.Txt));
                }
            }
        }


        private int TeamLives(int team)
        {
            int num = 0;
            foreach (ulong item in duel.Roster)
            {
                if (duel.TeamOf(item) == team)
                {
                    num += Mathf.Max(0, duel.LineOf(item).Lives);
                }
            }
            return num;
        }


        private List<int> TeamOrder()
        {
            List<int> list = new List<int>();
            foreach (ulong item in duel.Roster)
            {
                int num = duel.TeamOf(item);
                if (num > 0 && !list.Contains(num))
                {
                    list.Add(num);
                }
            }
            int mine = duel.TeamOf(Net.Me);
            list.Sort(delegate(int a, int b)
            {
                int num2 = TeamLives(b).CompareTo(TeamLives(a));
                if (num2 != 0)
                {
                    return num2;
                }
                if (a == mine)
                {
                    return -1;
                }
                return (b == mine) ? 1 : a.CompareTo(b);
            });
            return list;
        }


        private List<ulong> TeamPlayers(int team)
        {
            List<ulong> list = new List<ulong>();
            foreach (ulong item in duel.Roster)
            {
                if (duel.TeamOf(item) == team)
                {
                    list.Add(item);
                }
            }
            list.Sort(delegate(ulong a, ulong b)
            {
                DuelSession.Line line = duel.LineOf(a);
                DuelSession.Line line2 = duel.LineOf(b);
                int num = line2.Lives.CompareTo(line.Lives);
                return (num == 0) ? line.Pct.CompareTo(line2.Pct) : num;
            });
            return list;
        }


        private void BuildStats(RectTransform root)
        {
            Image image = UI.Glass(root, 0.8f);
            stats = image.rectTransform;
            RectTransform rectTransform = stats;
            Vector2 anchorMin = (stats.anchorMax = new Vector2(0.5f, 0.5f));
            rectTransform.anchorMin = anchorMin;
            Image image2 = UI.Panel(image.transform, Color.clear, UI.Round);
            UI.Fill(image2.rectTransform, 1f);
            statsWin = image2.rectTransform;
            statsTitle = UI.Label(statsWin, "", 30f, UI.Txt);
            statsSub = UI.Label(statsWin, "", 18f, UI.Dim, TextAlignmentOptions.MidlineRight);
            for (int i = 0; i <= 4; i++)
            {
                bands[i] = UI.Panel(statsWin, (i == 0) ? UI.Mix(0.2f) : UI.A(UI.Mix(0.1f), 0.4f), UI.RoundSmall);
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
                statBlock.Frame = UI.Panel(statBlock.Root, UI.Mix(0.2f), UI.RoundSmall);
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
                        TextMeshProUGUI textMeshProUGUI = UI.Label(statBlock.Root, "", (m == 0) ? 23f : 17f, UI.Txt, TextAlignmentOptions.Center);
                        if (m == 0)
                        {
                            textMeshProUGUI.fontStyle = FontStyles.Bold;
                        }
                        textMeshProUGUI.enableWordWrapping = false;
                        textMeshProUGUI.fontSizeMax = textMeshProUGUI.fontSize;
                        textMeshProUGUI.fontSizeMin = textMeshProUGUI.fontSize * 0.7f;
                        textMeshProUGUI.enableAutoSizing = true;
                        statBlock.Cells[m, n] = textMeshProUGUI;
                    }
                }
                statBlock.Root.gameObject.SetActive(value: false);
                blocks[k] = statBlock;
            }
            for (int num = 0; num < teamTitles.Length; num++)
            {
                TeamTitle teamTitle = new TeamTitle
                {
                    Bar = UI.Panel(statsWin, UI.Txt),
                    Name = UI.Label(statsWin, "", 18f, UI.Txt)
                };
                teamTitle.Name.enableWordWrapping = false;
                teamTitle.Bar.gameObject.SetActive(value: false);
                teamTitle.Name.gameObject.SetActive(value: false);
                teamTitles[num] = teamTitle;
            }
            statsWatchers = UI.Label(statsWin, "", 16f, UI.Dim);
            stats.gameObject.SetActive(value: false);
        }


        private List<Group> Groups()
        {
            List<Group> list = new List<Group>();
            if (duel.TeamsOn)
            {
                foreach (int item in TeamOrder())
                {
                    Group group = new Group
                    {
                        Team = item
                    };
                    group.Ids.AddRange(TeamPlayers(item));
                    if (group.Ids.Count > 0)
                    {
                        list.Add(group);
                    }
                }
                Group group2 = new Group();
                foreach (ulong item2 in Sorted())
                {
                    if (duel.TeamOf(item2) == 0)
                    {
                        group2.Ids.Add(item2);
                    }
                }
                if (group2.Ids.Count > 0)
                {
                    list.Add(group2);
                }
            }
            else
            {
                Group group3 = new Group();
                group3.Ids.AddRange(Sorted());
                list.Add(group3);
            }
            return list;
        }


        private void FillStats()
        {
            List<Group> list = Groups();
            int num = 0;
            foreach (Group item in list)
            {
                num += item.Ids.Count;
            }
            bool teamsOn = duel.TeamsOn;
            bool flag = ((!teamsOn) ? (num == 2) : (list.Count == 2 && list[0].Ids.Count <= 4 && list[1].Ids.Count <= 4));
            List<ulong> list2 = null;
            List<ulong> list3 = null;
            if (flag)
            {
                if (teamsOn)
                {
                    int num2 = ((list[1].Team == duel.TeamOf(Net.Me)) ? 1 : 0);
                    list2 = list[num2].Ids;
                    list3 = list[1 - num2].Ids;
                }
                else
                {
                    List<ulong> ids = list[0].Ids;
                    int num3 = ((ids.Count > 1 && ids[1] == Net.Me) ? 1 : 0);
                    list2 = new List<ulong> { ids[num3] };
                    list3 = new List<ulong> { ids[1 - num3] };
                }
            }
            int num4 = (flag ? Mathf.Max(list2.Count, list3.Count) : num);
            float[] array = ((flag ? (num4 == 1) : (num <= 4)) ? WideW : NarrowW);
            float num5 = 0f;
            float[] array2 = array;
            foreach (float num6 in array2)
            {
                num5 += num6;
            }
            float num7 = 60f;
            float num8 = num7 + (teamsOn ? 30f : 0f);
            float num9 = num8 + 58f;
            float num10 = num9 + 26f;
            float num11 = num10 + 42f;
            string text = WatchList();
            float num12 = num11 + 160f + 14f + ((text.Length > 0) ? 34f : 0f);
            List<KeyValuePair<ulong, float>> list4 = new List<KeyValuePair<ulong, float>>();
            HashSet<ulong> hashSet = new HashSet<ulong>();
            List<KeyValuePair<int, Vector2>> list5 = new List<KeyValuePair<int, Vector2>>();
            float num14;
            float num15;
            if (flag)
            {
                float num13 = (float)num4 * num5 + (float)(num4 - 1) * 12f;
                num14 = 48f + num13 * 2f + 150f + 24f;
                num15 = 24f + num13 + 12f;
                for (int j = 0; j < list2.Count; j++)
                {
                    list4.Add(new KeyValuePair<ulong, float>(list2[j], num15 - 12f - (float)(j + 1) * num5 - (float)j * 12f));
                }
                for (int k = 0; k < list3.Count; k++)
                {
                    list4.Add(new KeyValuePair<ulong, float>(list3[k], num15 + 150f + 12f + (float)k * (num5 + 12f)));
                    hashSet.Add(list3[k]);
                }
                if (teamsOn)
                {
                    list5.Add(new KeyValuePair<int, Vector2>(duel.TeamOf(list2[0]), new Vector2(num15 - 12f - (float)list2.Count * num5 - (float)(list2.Count - 1) * 12f, num15 - 12f)));
                    list5.Add(new KeyValuePair<int, Vector2>(duel.TeamOf(list3[0]), new Vector2(num15 + 150f + 12f, num15 + 150f + 12f + (float)list3.Count * num5 + (float)(list3.Count - 1) * 12f)));
                }
            }
            else
            {
                num15 = 24f;
                float num16 = 186f;
                for (int l = 0; l < list.Count; l++)
                {
                    if (l > 0)
                    {
                        num16 += 20f;
                    }
                    float x = num16;
                    foreach (ulong id in list[l].Ids)
                    {
                        list4.Add(new KeyValuePair<ulong, float>(id, num16));
                        num16 += num5 + 12f;
                    }
                    if (teamsOn && list[l].Team > 0)
                    {
                        list5.Add(new KeyValuePair<int, Vector2>(list[l].Team, new Vector2(x, num16 - 12f)));
                    }
                }
                num14 = num16 - 12f + 24f;
            }
            stats.sizeDelta = new Vector2(num14 + 2f, num12 + 2f);
            SetText(statsTitle, results ?? duel.Mode.Name);
            UI.At(statsTitle.rectTransform, 24f, 12f, num14 - 48f, 40f);
            SetText(statsSub, (results != null) ? (duel.Mode.Name + "   " + duel.Stage.Name) : duel.Stage.Name);
            UI.At(statsSub.rectTransform, num14 - 24f - 400f, 12f, 400f, 40f);
            for (int m = 0; m <= 4; m++)
            {
                bands[m].enabled = m == 0 || m % 2 == 0;
                float num17 = ((m == 0) ? num10 : (num11 + (float)(m - 1) * 40f));
                UI.At(bands[m].rectTransform, 12f, num17 + 2f, num14 - 24f, ((m == 0) ? 42f : 40f) - 4f);
            }
            UI.At(totalLine.rectTransform, 12f, num10 + 42f - 3f, num14 - 24f, 2f);
            UI.At(totalLabel.rectTransform, num15, num10, 150f, 42f);
            for (int n = 0; n < 4; n++)
            {
                Texture2D texture2D = GunIcons.Of(n);
                icons[n].texture = texture2D;
                icons[n].enabled = texture2D != null;
                float num18 = 26f;
                float num19 = ((texture2D != null) ? (num18 * (float)texture2D.width / (float)texture2D.height) : num18);
                if (num19 > 134f)
                {
                    num18 *= 134f / num19;
                    num19 = 134f;
                }
                UI.At(icons[n].rectTransform, num15 + (150f - num19) * 0.5f, num11 + (float)n * 40f + (40f - num18) * 0.5f, num19, num18);
            }
            for (int num20 = 0; num20 < teamTitles.Length; num20++)
            {
                TeamTitle teamTitle = teamTitles[num20];
                bool flag2 = num20 < list5.Count;
                if (teamTitle.Bar.gameObject.activeSelf != flag2)
                {
                    teamTitle.Bar.gameObject.SetActive(flag2);
                    teamTitle.Name.gameObject.SetActive(flag2);
                }
                if (flag2)
                {
                    int key = list5[num20].Key;
                    Vector2 value = list5[num20].Value;
                    int num21 = TeamLives(key);
                    Color color = ((num21 > 0) ? DuelSession.TeamColor(key) : UI.Mix(0.35f));
                    Image bar = teamTitle.Bar;
                    Color color3 = (teamTitle.Name.color = color);
                    bar.color = color3;
                    UI.At(teamTitle.Bar.rectTransform, value.x, num7 + 30f - 6f, value.y - value.x, 3f);
                    UI.At(teamTitle.Name.rectTransform, value.x, num7, value.y - value.x, 24f);
                    SetText(teamTitle.Name, DuelSession.TeamName(key).ToUpperInvariant() + "   <size=15>" + ((num21 > 0) ? (num21.ToString(CultureInfo.InvariantCulture) + ((num21 == 1) ? " life" : " lives")) : "out") + "</size>");
                }
            }
            int num22 = 0;
            for (int num23 = 0; num23 < list4.Count; num23++)
            {
                if (num22 >= blocks.Length)
                {
                    break;
                }
                ulong key2 = list4[num23].Key;
                int rank = ((!teamsOn && !flag) ? (num23 + 1) : 0);
                Block(blocks[num22++], key2, list4[num23].Value, num5, array, hashSet.Contains(key2), rank, num8, num9, num10, num11, num12);
            }
            for (; num22 < blocks.Length; num22++)
            {
                if (blocks[num22].Root.gameObject.activeSelf)
                {
                    blocks[num22].Root.gameObject.SetActive(value: false);
                }
            }
            statsWatchers.gameObject.SetActive(text.Length > 0);
            if (text.Length > 0)
            {
                SetText(statsWatchers, text);
                UI.At(statsWatchers.rectTransform, 24f, num11 + 160f + 8f, num14 - 48f, 28f);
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
            bool flag = line.State == 2;
            Texture2D texture2D = AvatarOf(id);
            bl.Avatar.texture = texture2D;
            bl.Avatar.enabled = texture2D != null;
            bl.Frame.enabled = texture2D == null;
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
            bl.Name.color = ((duel.TeamsOn && !flag) ? DuelSession.TeamColor(duel.TeamOf(id)) : (flag ? UI.Mix(0.4f) : UI.Txt));
            SetText(bl.Name, duel.ShownName(id));
            string text = (flag ? "out" : (line.Lives.ToString(invariantCulture) + ((line.Lives == 1) ? " life" : " lives")));
            if (rank > 0)
            {
                text = "#" + rank.ToString(invariantCulture) + "   " + text;
            }
            if (line.State == 0)
            {
                text = text + "   <color=#" + ColorUtility.ToHtmlStringRGB(DuelSession.PctColor(line.Pct)) + ">" + Mathf.RoundToInt(line.Pct).ToString(invariantCulture) + "%</color>";
            }
            SetText(bl.Info, text);
            float[] array = new float[4];
            float num = 0f;
            for (int i = 0; i < 4; i++)
            {
                int num2 = (mirrored ? (3 - i) : i);
                array[num2] = num;
                num += cw[num2];
            }
            for (int j = 0; j < 4; j++)
            {
                bool flag2 = cw[j] > 0f;
                bl.Labels[j].gameObject.SetActive(flag2);
                if (flag2)
                {
                    UI.At(bl.Labels[j].rectTransform, array[j], yLabels, cw[j], 26f);
                }
            }
            for (int k = 0; k <= 4; k++)
            {
                int num5;
                int num4;
                float num6;
                int num3;
                if (k == 0)
                {
                    num5 = (num4 = (num3 = 0));
                    num6 = 0f;
                    for (int l = 0; l < 4; l++)
                    {
                        num5 += line.GunShots[l];
                        num4 += line.GunHits[l];
                        num6 += line.GunDealt[l];
                    }
                    num3 = line.Kills;
                }
                else
                {
                    num5 = line.GunShots[k - 1];
                    num4 = line.GunHits[k - 1];
                    num3 = line.GunKos[k - 1];
                    num6 = line.GunDealt[k - 1];
                }
                float y = ((k == 0) ? yTotal : (yGuns + (float)(k - 1) * 40f));
                float h = ((k == 0) ? 42f : 40f);
                string[] array2 = new string[4]
                {
                    Short(num4) + "/" + Short(num5),
                    (num5 > 0) ? (Mathf.RoundToInt(100f * (float)num4 / (float)num5).ToString(invariantCulture) + "%") : "-",
                    Short(Mathf.RoundToInt(num6)) + "%",
                    num3.ToString(invariantCulture)
                };
                bool flag3 = num5 == 0 && num6 <= 0f && num3 == 0;
                for (int m = 0; m < 4; m++)
                {
                    TextMeshProUGUI textMeshProUGUI = bl.Cells[k, m];
                    bool flag4 = cw[m] > 0f;
                    if (textMeshProUGUI.gameObject.activeSelf != flag4)
                    {
                        textMeshProUGUI.gameObject.SetActive(flag4);
                    }
                    if (flag4)
                    {
                        UI.At(textMeshProUGUI.rectTransform, array[m], y, cw[m], h);
                        SetText(textMeshProUGUI, array2[m]);
                        textMeshProUGUI.color = (flag3 ? UI.Mix((k == 0) ? 0.45f : 0.3f) : ((k == 0) ? UI.Txt : GunTxt));
                    }
                }
            }
        }
    }
}
