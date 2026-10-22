// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Strafth
{
    // The hex color field in the menu: click it, type a color code, enter or click away to apply it.
    internal sealed class HexBox : MonoBehaviour, IPointerClickHandler, IEventSystemHandler
    {
        private Image back;

        private TextMeshProUGUI text;

        private string value;

        private string good;

        private Action<string> changed;

        private bool editing;

        public void Init(Image b, TextMeshProUGUI t, string start, Action<string> onChange)
        {
            back = b;
            text = t;
            value = (good = start);
            changed = onChange;
            Show();
        }

        // shown from outside (a color picker dragged): not while you're typing in it
        public void Set(string hex)
        {
            if (editing || hex == null) return;
            value = good = hex;
            Show();
        }

        // the whole code is selected while it's untouched since the click: typing or pasting replaces it
        private bool allSelected;

        public void OnPointerClick(PointerEventData e)
        {
            editing = true;
            allSelected = true;
            Show();
        }

        private static bool Ctrl { get { return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl); } }

        // the hex digits of what's pasted, "#FF8800" or "ff8800" alike
        private static string Digits(string s)
        {
            var sb = new System.Text.StringBuilder(6);
            foreach (char c in s ?? "") if (Uri.IsHexDigit(c) && sb.Length < 6) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }

        private void Update()
        {
            if (!editing)
            {
                return;
            }
            if (Input.GetMouseButtonDown(0) && !RectTransformUtility.RectangleContainsScreenPoint(back.rectTransform, Input.mousePosition, null))
            {
                Finish();
                return;
            }
            if (Ctrl && Input.GetKeyDown(KeyCode.C)) GUIUtility.systemCopyBuffer = "#" + value;
            if (Ctrl && Input.GetKeyDown(KeyCode.A)) allSelected = true;
            if (Ctrl && Input.GetKeyDown(KeyCode.V))
            {
                string pasted = Digits(GUIUtility.systemCopyBuffer);
                if (pasted.Length > 0)
                {
                    value = allSelected ? pasted : Digits(value + pasted);
                    allSelected = false;
                }
            }
            string inputString = Ctrl ? "" : Input.inputString;
            foreach (char c in inputString)
            {
                switch (c)
                {
                case '\b':
                    if (allSelected) value = "";
                    else if (value.Length > 0)
                    {
                        value = value.Substring(0, value.Length - 1);
                    }
                    allSelected = false;
                    break;
                case '\n':
                case '\r':
                    Finish();
                    return;
                default:
                    if (Uri.IsHexDigit(c))
                    {
                        if (allSelected) value = "";
                        allSelected = false;
                        if (value.Length < 6) value += char.ToLowerInvariant(c);
                    }
                    break;
                }
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Finish();
                return;
            }
            if (value.Length == 6 && value != good)
            {
                good = value;
                changed(good);
            }
            Show();
        }

        private void Finish()
        {
            editing = false;
            allSelected = false;
            if (value.Length != 6)
            {
                value = good;
            }
            Show();
        }

        private void OnDisable()
        {
            if (editing)
            {
                Finish();
            }
        }

        private void Show()
        {
            back.color = (editing ? UI.Tint(0.24f) : UI.Tint(0.14f));
            // the cursor is always there, only its color blinks, so the text never shifts
            bool on = editing && Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f;
            // selected: highlighted like selected text, no cursor
            string shown = editing && allSelected && value.Length > 0
                ? "#<mark=#" + ColorUtility.ToHtmlStringRGB(UI.Txt) + "55>" + value + "</mark>"
                : "#" + value + (on ? "|" : "<alpha=#00>|</alpha>");
            if (this.text.text != shown)
            {
                this.text.text = shown;
            }
        }
    }
}
