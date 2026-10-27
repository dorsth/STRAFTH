// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using UnityEngine;

namespace Strafth
{
    // The menu and hud colors (visuals, menu and hud): a text color and a background for the menu, and another
    // pair for the hud, each any color. Both take a change right away.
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

        // the hud: its own text and background; left empty, the same as the menu
        public static Color HudText { get { string v = Cfg.HudColor != null ? Cfg.HudColor.Value : ""; return string.IsNullOrEmpty(v) ? Text : Of(v, DefaultText); } }
        public static Color HudBack { get { string v = Cfg.HudBackground != null ? Cfg.HudBackground.Value : ""; return string.IsNullOrEmpty(v) ? Back : Of(v, DefaultBack); } }
        public static UI.Swap Hud() { return new UI.Swap(HudText, HudBack); }

        public static bool IsDefault
        {
            get { return Hex(Text) == DefaultText && Hex(Back) == DefaultBack && Hex(HudText) == DefaultText && Hex(HudBack) == DefaultBack; }
        }

        public static string Hex(Color c) { return ColorUtility.ToHtmlStringRGB(c); }

        public static void Apply() { UI.SetColors(Text, Back); UI.HudVersion++; }

        public static void Reset()
        {
            Cfg.MenuColor.Value = DefaultText;
            Cfg.MenuBackground.Value = DefaultBack;
            Cfg.HudColor.Value = "";
            Cfg.HudBackground.Value = "";
            Apply();
        }
    }
}
