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

        private const float BarW = 280f, SweepW = 70f;
        private static RectTransform[] letters;
        private static TextMeshProUGUI[] letterText;
        private static readonly float[] letterX = new float[7];
        private static RectTransform sweep;
        private static TextMeshProUGUI dots;
        private static Color textColor;
        private static int dotsShown = -1;
        // "loading" with 0 to 3 dots (the hidden ones keep their room, so the word doesn't move)
        private static readonly string[] Dotted =
        {
            "loading<alpha=#00>...", "loading.<alpha=#00>..", "loading..<alpha=#00>.", "loading..."
        };

        // the wave, the sweep and the dots for this moment
        private static void Animate(float t)
        {
            if (letters == null) return;
            for (int i = 0; i < letters.Length; i++)
            {
                // each letter a little after the one before: up, back down, then a rest
                float phase = Mathf.Repeat(t * 0.9f - i * 0.09f, 1f);
                float lift = phase < 0.4f ? Mathf.Sin(phase / 0.4f * Mathf.PI) : 0f;
                letters[i].anchoredPosition = new Vector2(letterX[i], 26f + lift * 12f);
                var c = textColor;
                c.a = 0.7f + 0.3f * lift;
                letterText[i].color = c;
            }
            // across and back, eased at the ends
            float s = Mathf.PingPong(t * 0.8f, 1f);
            s = s * s * (3f - 2f * s);
            sweep.anchoredPosition = new Vector2((BarW - SweepW) * s + SweepW / 2f, 0f);
            int n = Mathf.FloorToInt(t * 2.5f) % 4;
            if (n != dotsShown) { dotsShown = n; dots.text = Dotted[n]; }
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
            if (canvas != null && textColor != UI.LightOf(UI.Txt)) { Object.Destroy(canvas.gameObject); canvas = null; letters = null; }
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

            // STRAFTH, a letter each, in a wave; a light sweeping along a thin bar under it; "loading" with its dots.
            // Built once, moved each frame (no new objects or text while it runs)
            const string word = "STRAFTH";
            letters = new RectTransform[word.Length];
            letterText = new TextMeshProUGUI[word.Length];
            var probe = UI.Label(root, word, 72f, text, TextAlignmentOptions.Center);
            float total = probe.GetPreferredValues(word).x;
            float x = -total / 2f;
            for (int i = 0; i < word.Length; i++)
            {
                string ch = word[i].ToString();
                float w = probe.GetPreferredValues(ch).x;
                var t = UI.Label(root, ch, 72f, text, TextAlignmentOptions.Center);
                t.enableWordWrapping = false;
                var rt = t.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(w + 20f, 100f);
                letterX[i] = x + w / 2f;
                rt.anchoredPosition = new Vector2(letterX[i], 26f);
                letters[i] = rt;
                letterText[i] = t;
                x += w;
            }
            Object.Destroy(probe.gameObject);
            textColor = text;

            var track = UI.Panel(root, Color.Lerp(back, text, 0.12f), UI.RoundSmall);
            track.raycastTarget = false;
            var tr = track.rectTransform;
            tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
            tr.sizeDelta = new Vector2(BarW, 4f);
            tr.anchoredPosition = new Vector2(0f, -34f);
            var glow = UI.Panel(track.transform, text, UI.RoundSmall);
            glow.raycastTarget = false;
            sweep = glow.rectTransform;
            sweep.anchorMin = sweep.anchorMax = new Vector2(0f, 0.5f);
            sweep.sizeDelta = new Vector2(SweepW, 4f);

            dots = UI.Label(root, "loading", 20f, Color.Lerp(back, text, 0.5f), TextAlignmentOptions.Center);
            UI.Secondary(dots);
            var srt = dots.rectTransform;
            srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
            srt.sizeDelta = new Vector2(600f, 30f);
            srt.anchoredPosition = new Vector2(0f, -66f);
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
