// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using TMPro;
using UnityEngine;
using System.Collections.Generic;

namespace Strafth.Duels
{
    // What every multiplayer arena gets on top of its layout, whatever map it is, including ones added later:
    // STRAFTH on the walls or in the sky, the jump pads, and a spot for spectators.
    internal static class Dressing
    {

        // A thin plate with an arrow on it for every jump pad, pointing where it throws you.
        public static void Pads(Arena a, Pad[] pads)
        {
            if (a == null || a.Root == null || pads == null)
            {
                return;
            }
            if (padMat == null)
            {
                padMat = Looks.Solid(PadTint);
                Object.DontDestroyOnLoad(padMat);
            }
            arrows.RemoveAll((TextMeshPro t) => t == null);
            foreach (Pad pad in pads)
            {
                Vector3 center = pad.Center;
                a.Plate(new Vector3(center.x - pad.Half.x, center.y, center.z - pad.Half.y), new Vector3(center.x + pad.Half.x, center.y + 0.12f, center.z + pad.Half.y)).sharedMaterials = new Material[2] { padMat, padMat };
                GameObject gameObject = new GameObject("ST_PadArrow");
                gameObject.transform.SetParent(a.Root.transform, worldPositionStays: false);
                gameObject.transform.localPosition = center + Vector3.up * 0.14f;
                float y = Mathf.Atan2(pad.Launch.x, pad.Launch.z) * 57.29578f;
                gameObject.transform.localRotation = Quaternion.Euler(90f, y, 0f);
                TextMeshPro textMeshPro = gameObject.AddComponent<TextMeshPro>();
                if (UI.Font != null)
                {
                    textMeshPro.font = UI.Font;
                }
                textMeshPro.fontStyle = UI.Style;
                textMeshPro.text = "^";
                textMeshPro.fontSize = Mathf.Min(pad.Half.x, pad.Half.y) * 22f;
                textMeshPro.color = ArrowOn(PadTint);
                textMeshPro.alignment = TextAlignmentOptions.Center;
                textMeshPro.enableWordWrapping = false;
                textMeshPro.rectTransform.sizeDelta = new Vector2(pad.Half.x * 2f, pad.Half.y * 2f);
                arrows.Add(textMeshPro);
            }
        }

        // Somewhere to watch from: a small invisible floor with invisible walls round it, high over one end of the
        // arena looking in, or up under the ceiling of a closed room. Spectators can't be seen or hit, so it can be
        // anywhere. Returns where to stand.
        public static Vector3 SpectatorSpot(Arena a, bool build = true)
        {
            var e = a.Extent;
            Vector3 at = a.Roofed
                ? new Vector3(e.center.x, e.max.y - 1f - 2.3f, e.center.z)
                : new Vector3(e.center.x, Mathf.Max(e.max.y, 0f) + 7f, e.min.z - 7f);
            const float r = 2.5f;
            if (!build) return at;
            a.Invisible(new Vector3(at.x - r, at.y - 0.4f, at.z - r), new Vector3(at.x + r, at.y, at.z + r));
            a.Invisible(new Vector3(at.x - r - 0.3f, at.y, at.z - r), new Vector3(at.x - r, at.y + 3f, at.z + r));
            a.Invisible(new Vector3(at.x + r, at.y, at.z - r), new Vector3(at.x + r + 0.3f, at.y + 3f, at.z + r));
            a.Invisible(new Vector3(at.x - r, at.y, at.z - r - 0.3f), new Vector3(at.x + r, at.y + 3f, at.z - r));
            a.Invisible(new Vector3(at.x - r, at.y, at.z + r), new Vector3(at.x + r, at.y + 3f, at.z + r + 0.3f));
            return at;
        }

        private static Material padMat;


        private static readonly List<TextMeshPro> arrows = new List<TextMeshPro>();


        public static Color PadTint
        {
            get
            {
                if (!ColorUtility.TryParseHtmlString("#" + Cfg.PadColor.Value, out var color))
                {
                    return UI.Txt;
                }
                return color;
            }
            set
            {
                Cfg.PadColor.Value = ColorUtility.ToHtmlStringRGB(value);
                Recolor();
            }
        }


        private static Color ArrowOn(Color pad)
        {
            if (!(0.299f * pad.r + 0.587f * pad.g + 0.114f * pad.b > 0.45f))
            {
                return Color.Lerp(pad, Color.white, 0.75f);
            }
            return Color.Lerp(pad, Color.black, 0.75f);
        }


        public static void Recolor()
        {
            Color padTint = PadTint;
            if (padMat != null)
            {
                padMat.color = padTint;
            }
            arrows.RemoveAll((TextMeshPro t) => t == null);
            foreach (TextMeshPro arrow in arrows)
            {
                arrow.color = ArrowOn(padTint);
            }
        }
    }
}
