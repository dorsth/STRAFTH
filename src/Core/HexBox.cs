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

        public void OnPointerClick(PointerEventData e)
        {
            editing = true;
            Show();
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
            string inputString = Input.inputString;
            foreach (char c in inputString)
            {
                switch (c)
                {
                case '\b':
                    if (value.Length > 0)
                    {
                        value = value.Substring(0, value.Length - 1);
                    }
                    break;
                case '\n':
                case '\r':
                    Finish();
                    return;
                default:
                    if (Uri.IsHexDigit(c) && value.Length < 6)
                    {
                        value += char.ToLowerInvariant(c);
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
            string shown = "#" + value + (on ? "|" : "<alpha=#00>|</alpha>");
            if (this.text.text != shown)
            {
                this.text.text = shown;
            }
        }
    }
}
