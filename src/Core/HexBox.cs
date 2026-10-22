// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Strafth
{
    // A 6 digit hex color field: a normal text field (click to place the cursor, drag or shift+arrows to select,
    // double-click, ctrl+a/c/v/x), that only takes hex digits. A full code applies right away; leaving it with fewer
    // than 6 digits puts the last good one back.
    internal sealed class HexBox : TMP_InputField
    {
        private string good;
        private Image edge;

        // the wheel over the field scrolls the page, like anywhere else on it
        public override void OnScroll(PointerEventData e)
        {
            if (transform.parent != null) ExecuteEvents.ExecuteHierarchy(transform.parent.gameObject, e, ExecuteEvents.scrollHandler);
        }

        // Builds the field at x, y on parent. The returned action shows a code from outside (the picker dragged),
        // but not while you're typing in it.
        public static Action<string> Make(Transform parent, float x, float y, float w, float h, float size, Color start, Action<Color> set)
        {
            // the same field as the search box: darker than the window, a thin edge that lights up while typing
            var bg = UI.Panel(parent, SearchBox.Fill, UI.RoundSmall);
            bg.raycastTarget = true;
            UI.At(bg.rectTransform, x, y, w, h);
            var edge = UI.Edge(bg, SearchBox.EdgeIdle);
            edge.raycastTarget = false;

            // "#" sits in front and isn't part of the text, so selecting and copying get just the digits
            var hash = UI.Label(bg.transform, "#", size, UI.Txt, TextAlignmentOptions.Left);
            hash.enableWordWrapping = false;
            hash.raycastTarget = false;
            hash.characterSpacing = 0f;
            UI.Fill(hash.rectTransform);
            // measured without the margin, so the digits start right after the "#"
            hash.margin = Vector4.zero;
            float left = 12f + hash.GetPreferredValues("#").x + 2f;
            hash.margin = new Vector4(12f, 0f, 0f, 0f);

            var area = UI.Node("area", bg.transform);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(left, 0f);
            area.offsetMax = new Vector2(-8f, 0f);
            area.gameObject.AddComponent<RectMask2D>();
            // middle by the font's line height, not the letters': the text doesn't move as you type
            var text = UI.Label(area, "", size, UI.Txt, TextAlignmentOptions.Left);
            text.enableWordWrapping = false;
            text.richText = false;
            UI.Fill(text.rectTransform);
            text.margin = Vector4.zero;

            // set up while inactive, so the field starts with its parts in place
            var go = bg.gameObject;
            go.SetActive(false);
            var f = go.AddComponent<HexBox>();
            f.edge = edge;
            f.textViewport = area;
            f.textComponent = text;
            f.targetGraphic = bg;
            f.transition = Selectable.Transition.None;
            f.navigation = new Navigation { mode = Navigation.Mode.None };
            f.lineType = LineType.SingleLine;
            f.contentType = ContentType.Custom;
            f.characterValidation = CharacterValidation.None;
            f.characterLimit = 6;
            f.richText = false;
            f.restoreOriginalTextOnEscape = true;
            f.onValidateInput = (s, i, c) => Uri.IsHexDigit(c) ? char.ToLowerInvariant(c) : '\0';
            f.customCaretColor = true;
            f.caretColor = UI.Txt;
            f.caretWidth = 2;
            f.caretBlinkRate = 1.6f;
            f.selectionColor = UI.A(UI.Txt, 0.35f);
            f.good = ColorUtility.ToHtmlStringRGB(start).ToLowerInvariant();
            f.SetTextWithoutNotify(f.good);
            f.onValueChanged.AddListener(v =>
            {
                if (v.Length != 6 || v == f.good || !ColorUtility.TryParseHtmlString("#" + v, out var c)) return;
                f.good = v;
                set(c);
            });
            f.onSelect.AddListener(v => f.edge.color = SearchBox.EdgeTyping);
            f.onDeselect.AddListener(v =>
            {
                f.edge.color = SearchBox.EdgeIdle;
                if (f.text.Length != 6) f.SetTextWithoutNotify(f.good);
            });
            go.AddComponent<MenuSound>();
            go.SetActive(true);

            return hex =>
            {
                if (f == null || f.isFocused || hex == null) return;
                f.good = hex;
                f.SetTextWithoutNotify(hex);
            };
        }
    }
}
