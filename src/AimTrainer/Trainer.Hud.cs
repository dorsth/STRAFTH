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
        // the pb bar under the stats: your score so far against your best on this scenario, like KovaaK's
        private GameObject pbPanel;
        private RectTransform pbFill;
        private TextMeshProUGUI pbValue;
        private const float PbBarX = 52f, PbBarW = 316f;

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
            prt.sizeDelta = new Vector2(480f, 88f);
            hudPanel = panel.gameObject;
            hudTime = Cell(panel.transform, 0f, "time");
            hudScore = Cell(panel.transform, 160f, "score");
            hudAcc = Cell(panel.transform, 320f, "accuracy");

            var pb = UI.Glass(root, UI.HudGlassAlpha, edge: false);
            var pbrt = pb.rectTransform;
            pbrt.anchorMin = pbrt.anchorMax = new Vector2(0.5f, 1f);
            pbrt.pivot = new Vector2(0.5f, 1f);
            pbrt.anchoredPosition = new Vector2(0f, -18f - 88f - 8f);
            pbrt.sizeDelta = new Vector2(480f, 34f);
            pbPanel = pb.gameObject;
            UI.At(UI.Label(pb.transform, "pb", 14f, UI.Dim, TextAlignmentOptions.MidlineLeft).rectTransform, 18f, 0f, 40f, 34f);
            UI.At(UI.Panel(pb.transform, UI.Tint(0.18f), UI.RoundSmall).rectTransform, PbBarX, 13f, PbBarW, 8f);
            pbFill = UI.At(UI.Panel(pb.transform, UI.Txt, UI.RoundSmall).rectTransform, PbBarX, 13f, 0f, 8f);
            pbValue = UI.Label(pb.transform, "", 16f, UI.Txt, TextAlignmentOptions.MidlineRight);
            UI.At(pbValue.rectTransform, PbBarX + PbBarW + 8f, 0f, 480f - 18f - PbBarX - PbBarW - 8f, 34f);
            pbPanel.SetActive(false);

            hudCount = UI.Label(root, "", 150f, UI.Txt, TextAlignmentOptions.Center);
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
            var c = UI.Label(parent, caption, 14f, UI.Dim, TextAlignmentOptions.Center);
            UI.At(c.rectTransform, x, 10f, 160f, 20f);
            var v = UI.Label(parent, "", 34f, UI.Txt, TextAlignmentOptions.Center);
            UI.At(v.rectTransform, x, 30f, 160f, 48f);
            if (x > 0f) UI.At(UI.Panel(parent, UI.Tint(0.2f)).rectTransform, x, 16f, 1f, 56f);
            return v;
        }

        private int shownCount = int.MinValue,shownTenths = int.MinValue,shownScore = int.MinValue,shownAcc = int.MinValue;
        private int shownHint = int.MinValue, shownPb = int.MinValue;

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
            float y = Cfg.StatsHud.Value ? -18f - 88f - 8f : -18f;
            if (prt.anchoredPosition.y != y) prt.anchoredPosition = new Vector2(0f, y);
            int score = Mathf.RoundToInt(ScoreNow());
            if (score == shownPb) return;
            shownPb = score;
            float k = Mathf.Clamp01(score / high);
            pbFill.sizeDelta = new Vector2(PbBarW * k, pbFill.sizeDelta.y);
            int best = Mathf.RoundToInt(high);
            pbValue.text = score > best ? "+" + (score - best).ToString(CultureInfo.InvariantCulture) : best.ToString(CultureInfo.InvariantCulture);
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
