// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using UnityEngine;

namespace Strafth
{
    // A 6 digit hex color field (a TextBox that only takes hex digits). A full code applies right away; leaving it
    // with fewer than 6 digits puts the last good one back.
    internal static class HexBox
    {
        // Builds the field at x, y on parent. The returned action shows a code from outside (the picker dragged),
        // but not while you're typing in it.
        public static Action<string> Make(Transform parent, float x, float y, float w, float h, float size, Color start, Action<Color> set)
        {
            string good = ColorUtility.ToHtmlStringRGB(start).ToLowerInvariant();
            TextBox f = null;
            f = TextBox.Make(parent, x, y, w, h, new TextBox.Options
            {
                Text = good,
                Prefix = "#",
                Limit = 6,
                Size = size,
                Filter = c => Uri.IsHexDigit(c) ? char.ToLowerInvariant(c) : '\0',
                Changed = v =>
                {
                    if (v.Length != 6 || v == good || !ColorUtility.TryParseHtmlString("#" + v, out var c)) return;
                    good = v;
                    set(c);
                },
                Left = v => { if (v.Length != 6) f.SetTextWithoutNotify(good); },
            });
            return hex =>
            {
                if (f == null || f.isFocused || hex == null) return;
                good = hex;
                f.SetTextWithoutNotify(hex);
            };
        }
    }
}
