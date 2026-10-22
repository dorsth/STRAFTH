// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Strafth
{
    // A search field in the menu: click it and type, every letter filters right away. Enter, escape or a click
    // elsewhere stops typing (the text stays). While typing, keys are letters, not the menu key or the game's binds.
    internal sealed class SearchBox : MonoBehaviour, IPointerClickHandler, IEventSystemHandler
    {
        public static bool Editing { get { return current != null && current.editing; } }
        private static SearchBox current;

        private Image back;
        private TextMeshProUGUI text;
        private string value, hint;
        private Action<string> changed;
        private bool editing;
        // made this frame by a page change while typing: this frame's letters were already typed into the old box
        private int madeFrame;

        public void Init(Image b, TextMeshProUGUI t, string start, string placeholder, Action<string> onChange, bool focus)
        {
            back = b;
            text = t;
            value = start ?? "";
            hint = placeholder;
            changed = onChange;
            madeFrame = Time.frameCount;
            if (focus) Begin();
            Show();
        }

        public void OnPointerClick(PointerEventData e) { Begin(); }

        private void Begin()
        {
            editing = true;
            current = this;
            Show();
        }

        private void Update()
        {
            if (!editing || Time.frameCount == madeFrame) return;
            if (Input.GetMouseButtonDown(0) && !RectTransformUtility.RectangleContainsScreenPoint(back.rectTransform, Input.mousePosition, null))
            {
                Finish();
                return;
            }
            string before = value;
            foreach (char c in Input.inputString)
            {
                if (c == '\b') { if (value.Length > 0) value = value.Substring(0, value.Length - 1); }
                else if (c == '\n' || c == '\r') { Finish(); break; }
                else if (!char.IsControl(c) && value.Length < 30) value += char.ToLowerInvariant(c);
            }
            if (editing && Input.GetKeyDown(KeyCode.Escape)) Finish();
            if (value != before) changed(value);
            Show();
        }

        private void Finish()
        {
            editing = false;
            if (current == this) current = null;
            Show();
        }

        private void OnDisable()
        {
            editing = false;
            if (current == this) current = null;
        }

        private void Show()
        {
            back.color = editing ? UI.Tint(0.24f) : UI.Tint(0.14f);
            // the cursor is always there, only its color blinks, so the text never shifts
            bool on = editing && Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f;
            string cursor = on ? "|" : "<alpha=#00>|</alpha>";
            string shown = value.Length == 0 && !editing
                ? "<color=#" + ColorUtility.ToHtmlStringRGB(UI.Dim) + ">" + hint + "</color>"
                : "<noparse>" + value + "</noparse>" + cursor;
            if (text.text != shown) text.text = shown;
        }
    }
}
