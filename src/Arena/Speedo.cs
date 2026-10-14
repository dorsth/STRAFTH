// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using TMPro;
using UnityEngine;

namespace Strafth
{
    // The game's speedometer (its "Speed : 8.50" text), hidden in the aim trainer and the STRAFTH box. The game
    // writes the text every frame, so the text itself is switched off rather than emptied.
    internal static class Speedo
    {
        private static TextMeshProUGUI text;
        private static bool hidden;
        private static float nextFind;

        public static void Hide()
        {
            if (text == null)
            {
                if (Time.unscaledTime < nextFind) return;
                nextFind = Time.unscaledTime + 2f;
                var go = GameObject.Find("Speedometer");
                text = go != null ? go.GetComponent<TextMeshProUGUI>() : null;
                if (text == null) return;
            }
            if (text.enabled) text.enabled = false;
            hidden = true;
        }

        public static void Show()
        {
            if (!hidden) return;
            hidden = false;
            if (text != null) text.enabled = true;
        }
    }
}
