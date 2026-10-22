// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using UnityEngine;

namespace Strafth
{
    // The menu and hud color (visuals, menu and hud): a preset or any color. The menu takes it right away, the hud
    // in a run or match from the next one.
    internal static class Theme
    {
        public static readonly string[] Names = { "mint", "white", "amber", "red", "blue", "pink", "purple" };
        private static readonly string[] Hex = { "B5F7B7", "E8E8E4", "FFCF7E", "FF9A92", "9EC9FF", "FFAADB", "CBB6FF" };
        public const string Custom = "custom";

        public static Color Of(string v)
        {
            int i = System.Array.IndexOf(Names, (v ?? "").Trim().ToLowerInvariant());
            string hex = i >= 0 ? Hex[i] : (v ?? "").Trim().TrimStart('#');
            return ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : UI.MintTxt;
        }

        // the preset's name, or "custom" for a color of your own
        public static string NameOf(string v)
        {
            string n = (v ?? "").Trim().ToLowerInvariant();
            return System.Array.IndexOf(Names, n) >= 0 ? n : Custom;
        }

        public static void Apply()
        {
            UI.SetAccent(Of(Cfg.MenuColor != null ? Cfg.MenuColor.Value : "mint"));
        }

        // the presets in order, then custom when a color of your own is set
        public static List<string> Choices()
        {
            var l = new List<string>(Names);
            if (NameOf(Cfg.MenuColor.Value) == Custom) l.Add(Custom);
            return l;
        }
    }
}
