// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Strafth
{
    // A full screen cover with STRAFTH on it, for starting something from the main menu: the game has to open a map
    // first, the cover hides it until you're in the arena.
    internal static class Cover
    {
        // a short hold once you're in (the first frames of a new map stutter), then a slow, eased fade
        private const float Hold = 0.12f,Fade = 0.55f;
        private static Canvas canvas;
        private static CanvasGroup group;
        private static float until,fadeAt = -1f,faded;
        private static bool leftMenu;

        private const float BarW = 220f, SweepW = 60f;
        private static RectTransform sweep;
        private static Color textColor;

        // the one thing that moves: a soft light sliding slowly along a thin line under the name
        private static void Animate(float t)
        {
            if (sweep == null) return;
            float s = Mathf.PingPong(t * 0.5f, 1f);
            s = s * s * (3f - 2f * s);
            sweep.anchoredPosition = new Vector2((BarW - SweepW) * s + SweepW / 2f, 0f);
        }

        public static bool Up { get { return canvas != null && canvas.gameObject.activeSelf; } }

        // seconds until the cover is fully gone, so a countdown can start right after it
        public static float Left
        {
            get
            {
                if (!Up) return 0f;
                return fadeAt < 0f ? Hold + Fade : Mathf.Max(0f, Fade - faded);
            }
        }

        // Stays up until Hide, at most this many seconds.
        public static void Show(float maxSeconds)
        {
            // made again in new menu colors
            if (canvas != null && textColor != UI.LightOf(UI.Txt)) { Object.Destroy(canvas.gameObject); canvas = null; sweep = null; }
            Build();
            group.alpha = 1f;
            canvas.gameObject.SetActive(true);
            until = Time.unscaledTime + maxSeconds;
            fadeAt = -1f;
            leftMenu = false;
        }

        public static void Hide()
        {
            if (Up && fadeAt < 0f) { fadeAt = Time.unscaledTime; faded = -Hold; }
        }

        private static void Build()
        {
            if (canvas != null) return;
            UI.Prepare();
            canvas = UI.MakeCanvas("ST_Cover", 31990);
            Object.Destroy(canvas.GetComponent<GraphicRaycaster>());
            group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            canvas.gameObject.AddComponent<Runner>();
            var root = (RectTransform)canvas.transform;

            // a whole screen of a light background color is blinding: the loading screen is always a deep shade of
            // it, with the text made light enough to read on that
            Color back = UI.Deep(UI.Bg), text = UI.LightOf(UI.Txt);
            var bg = UI.Panel(root, back, null);
            bg.raycastTarget = false;
            UI.Fill(bg.rectTransform);

            // STRAFTH, still, and a thin line under it with a light sliding along it. Built once, moved each frame
            var name = UI.Label(root, "STRAFTH", 64f, text, TextAlignmentOptions.Center);
            name.enableWordWrapping = false;
            var nrt = name.rectTransform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 0.5f);
            nrt.sizeDelta = new Vector2(800f, 90f);
            nrt.anchoredPosition = new Vector2(0f, 18f);
            textColor = text;

            var track = UI.Panel(root, Color.Lerp(back, text, 0.1f), UI.RoundSmall);
            track.raycastTarget = false;
            var tr = track.rectTransform;
            tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
            tr.sizeDelta = new Vector2(BarW, 3f);
            tr.anchoredPosition = new Vector2(0f, -32f);
            var glow = UI.Panel(track.transform, Color.Lerp(back, text, 0.6f), UI.RoundSmall);
            glow.raycastTarget = false;
            sweep = glow.rectTransform;
            sweep.anchorMin = sweep.anchorMax = new Vector2(0f, 0.5f);
            sweep.sizeDelta = new Vector2(SweepW, 3f);
            canvas.gameObject.SetActive(false);
        }

        private sealed class Runner : MonoBehaviour
        {
            private void Update()
            {
                float now = Time.unscaledTime;
                Animate(now);
                if (fadeAt >= 0f)
                {
                    // counted per frame and capped, so a long loading frame can't skip the fade
                    faded += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
                    float k = Mathf.Clamp01(faded / Fade);
                    if (k < 1f) { group.alpha = 1f - k * k * (3f - 2f * k); return; }
                    fadeAt = -1f;
                    gameObject.SetActive(false);
                    return;
                }
                // never stuck: gone after its time, or once you're back in the main menu after the map
                if (!Game.InMainMenu) leftMenu = true;
                if (now > until || (leftMenu && Game.InMainMenu)) Hide();
            }
        }
    }
}
