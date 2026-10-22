// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using UnityEngine;

namespace Strafth
{
    // The menu and hud colors (visuals, menu and hud): the text color and the background, each any color. The
    // menu takes them right away, the hud in a run or match from the next one.
    internal static class Theme
    {
        public const string DefaultText = "B5F7B7", DefaultBack = "151610";

        public static Color Of(string v, string fallback)
        {
            string hex = (v ?? "").Trim().TrimStart('#');
            // an older setting saved the color's name; only mint was ever the default
            if (hex.Length != 6) hex = fallback;
            return ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : (ColorUtility.TryParseHtmlString("#" + fallback, out var d) ? d : Color.white);
        }

        public static Color Text { get { return Of(Cfg.MenuColor != null ? Cfg.MenuColor.Value : DefaultText, DefaultText); } }
        public static Color Back { get { return Of(Cfg.MenuBackground != null ? Cfg.MenuBackground.Value : DefaultBack, DefaultBack); } }

        public static bool IsDefault
        {
            get { return Hex(Text) == DefaultText && Hex(Back) == DefaultBack; }
        }

        public static string Hex(Color c) { return ColorUtility.ToHtmlStringRGB(c); }

        public static void Apply() { UI.SetColors(Text, Back); }

        public static void Reset()
        {
            Cfg.MenuColor.Value = DefaultText;
            Cfg.MenuBackground.Value = DefaultBack;
            Apply();
        }
    }
}
