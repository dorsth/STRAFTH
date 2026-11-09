// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Strafth.AimTrainer
{
    internal sealed partial class Trainer
    {
        // ---------------------------------------------------------- hud

        private Canvas hudCanvas;
        private TextMeshProUGUI hudTime,hudScore,hudAcc,hudCount,hudHint,hudArrow,hudPaused;
        private GameObject hudPanel;
        // the pb bar under the stats, like KovaaK's: it fills up to your best score on this scenario, green while
        // you're on pace for it (as far along as the time is) and red when you're behind. See-through like KovaaK's,
        // on the hud's background, with a solid arrow in the hud's text color under it (pointing up, a third of it
        // over the bar) that moves with the time
        private GameObject pbPanel;
        private RectTransform pbFill, pbArrow;
        private Image pbFillImg;
        // the stats box's height, and the room between it and the pb bar
        private const float StatsH = 68f, PbGap = 26f, CellW = 140f;
        private const float PbBarW = 240f, PbBarH = 22f, PbArrowW = 17f, PbArrowH = 13f;
        // the pb bar's colors (visuals, menu and hud, pb bar), a little see-through; read again when they change
        private Color pbOnPace, pbBehind;
        private int pbColorsAt = -1;
        private void PbColors()
        {
            if (pbColorsAt == UI.HudVersion) return;
            pbColorsAt = UI.HudVersion;
            pbOnPace = Theme.OnPace; pbOnPace.a = 0.7f;
            pbBehind = Theme.Behind; pbBehind.a = 0.7f;
        }

        private void ShowHud(bool on)
        {
            if (on && hudCanvas == null) BuildHud();
            if (hudCanvas != null) hudCanvas.gameObject.SetActive(on);
        }

        private int hudVer = -1;

        private void BuildHud()
        {
            using (Theme.Hud()) BuildHudIn();
            hudVer = UI.HudVersion;
        }

        // the hud colors changed while it is up: build it again in the new ones, showing what it showed
        private void HudColorsChanged()
        {
            if (hudCanvas == null || hudVer == UI.HudVersion) return;
            bool on = hudCanvas.gameObject.activeSelf;
            Destroy(hudCanvas.gameObject);
            hudCanvas = null;
            BuildHud();
            hudCanvas.gameObject.SetActive(on);
            shownCount = shownTenths = shownScore = shownAcc = shownHint = shownPb = int.MinValue;
            shownArrow = "";
        }

        private void BuildHudIn()
        {
            UI.Prepare();
            hudCanvas = UI.MakeCanvas("ST_Hud", 400);
            Destroy(hudCanvas.GetComponent<GraphicRaycaster>());
            var root = (RectTransform)hudCanvas.transform;

            // see-through background like the tab scoreboard, the text stays solid
            var panel = UI.Glass(root, UI.HudGlassAlpha, edge: false);
            var prt = panel.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 1f);
            prt.pivot = new Vector2(0.5f, 1f);
            prt.anchoredPosition = new Vector2(0f, -18f);
            prt.sizeDelta = new Vector2(CellW * 3f, StatsH);
            hudPanel = panel.gameObject;
            hudTime = Cell(panel.transform, 0f, "time");
            hudScore = Cell(panel.transform, CellW, "score");
            hudAcc = Cell(panel.transform, CellW * 2f, "accuracy");

            var pb = UI.Node("pb bar", root);
            pb.anchorMin = pb.anchorMax = new Vector2(0.5f, 1f);
            pb.pivot = new Vector2(0.5f, 1f);
            pb.anchoredPosition = new Vector2(0f, -18f - StatsH - PbGap);
            pb.sizeDelta = new Vector2(PbBarW, PbBarH + PbArrowH * 0.55f);
            pbPanel = pb.gameObject;
            // the track in the hud's background, the same see-through glass as the stats box, the fill over it
            var track = UI.Glass(pb, UI.HudGlassAlpha, edge: false);
            // (square, like the fill)
            track.sprite = null;
            track.type = Image.Type.Simple;
            UI.At(track.rectTransform, 0f, 0f, PbBarW, PbBarH);
            PbColors();
            pbFillImg = UI.Panel(pb, pbOnPace);
            pbFill = UI.At(pbFillImg.rectTransform, 0f, 0f, 0f, PbBarH);
            var arrow = UI.Node("arrow", pb).gameObject.AddComponent<Image>();
            arrow.sprite = UpArrow();
            arrow.color = UI.Txt;
            arrow.raycastTarget = false;
            pbArrow = UI.At(arrow.rectTransform, -PbArrowW / 2f, PbBarH - PbArrowH * 0.45f, PbArrowW, PbArrowH);
            pbPanel.SetActive(false);

            hudCount = UI.Label(root, "", 150f, UI.Txt, TextAlignmentOptions.Center);
            hudCount.enableWordWrapping = false;
            hudCount.richText = true;
            var crt = hudCount.rectTransform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(400f, 220f);
            crt.anchoredPosition = new Vector2(0f, 140f);

            hudArrow = UI.Label(root, "", 20f, UI.A(UI.Txt, 0.45f), TextAlignmentOptions.Center);
            var art = hudArrow.rectTransform;
            art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.5f);
            art.sizeDelta = new Vector2(500f, 60f);
            art.anchoredPosition = new Vector2(0f, -110f);

            hudHint = UI.Label(root, "", 20f, UI.Mix(0.75f), TextAlignmentOptions.Center);
            UI.Secondary(hudHint);
            var hrt = hudHint.rectTransform;
            hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.sizeDelta = new Vector2(800f, 40f);
            hrt.anchoredPosition = new Vector2(0f, -24f);

            hudPaused = UI.Label(root, "paused", 40f, UI.Txt, TextAlignmentOptions.Center);
            var pzt = hudPaused.rectTransform;
            pzt.anchorMin = pzt.anchorMax = new Vector2(0.5f, 0.5f);
            pzt.sizeDelta = new Vector2(400f, 60f);
            pzt.anchoredPosition = new Vector2(0f, 140f);

        }

        // small caption over a big number, like the scoreboard
        private TextMeshProUGUI Cell(Transform parent, float x, string caption)
        {
            var c = UI.Label(parent, caption, 13f, UI.Dim, TextAlignmentOptions.Center);
            UI.At(c.rectTransform, x, 6f, CellW, 18f);
            var v = UI.Label(parent, "", 30f, UI.Txt, TextAlignmentOptions.Center);
            UI.At(v.rectTransform, x, 22f, CellW, 40f);
            if (x > 0f) UI.At(UI.Panel(parent, UI.Tint(0.2f)).rectTransform, x, 12f, 1f, StatsH - 24f);
            return v;
        }

        private int shownCount = int.MinValue,shownTenths = int.MinValue,shownScore = int.MinValue,shownAcc = int.MinValue;
        private int shownHint = int.MinValue, shownPb = int.MinValue;

        // a small white triangle pointing up, drawn once
        private static Sprite upArrow;
        private static Sprite UpArrow()
        {
            if (upArrow != null) return upArrow;
            const int W = 24, H = 18;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    // the point at the top, the flat side at the bottom (rows count up from the bottom)
                    float half = (H - y - 0.5f) / H * (W * 0.5f);
                    float d = Mathf.Abs(x + 0.5f - W * 0.5f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(half - d + 0.5f)));
                }
            t.Apply();
            upArrow = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            return upArrow;
        }

        // the fill goes up to your best score and is full once you pass it; the number is your best, then how far
        // over it you are
        private void UpdatePb(bool running)
        {
            float high = running && cur != null ? Records.Get(cur.Id).High : -1f;
            bool on = running && Cfg.PbBar.Value && high > 0f;
            if (pbPanel.activeSelf != on) { pbPanel.SetActive(on); shownPb = int.MinValue; }
            if (!on) return;
            // in the stats' place when they're off
            var prt = (RectTransform)pbPanel.transform;
            float y = Cfg.StatsHud.Value ? -18f - StatsH - PbGap : -18f;
            if (prt.anchoredPosition.y != y) prt.anchoredPosition = new Vector2(0f, y);
            int score = Mathf.RoundToInt(ScoreNow());
            float k = Mathf.Clamp01(score / high);
            float time = Mathf.Clamp01(1f - (runEnd - Clock) / Duration);
            pbArrow.anchoredPosition = new Vector2(PbBarW * time - PbArrowW / 2f, pbArrow.anchoredPosition.y);
            PbColors();
            pbFillImg.color = k >= time ? pbOnPace : pbBehind;
            if (score == shownPb) return;
            shownPb = score;
            pbFill.sizeDelta = new Vector2(PbBarW * k, pbFill.sizeDelta.y);
        }
        private string shownArrow = "";

        private static void SetNum(TextMeshProUGUI label, ref int shown, int value, string suffix)
        {
            if (value == shown) return;
            shown = value;
            label.text = suffix == null ? value.ToString(CultureInfo.InvariantCulture) : value.ToString(CultureInfo.InvariantCulture) + suffix;
        }
    }
}
