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

        // The style of every text field in the menu (this one, the hex codes, find a player). A field sits a shade
        // darker than the window, with a thin edge that lights up while typing. Over a dark background it's a lot
        // darker and half see-through, over a light one only a little darker and nearly solid: either way it reads
        // as a field, not a hole or a gray block.
        public static Color Fill
        {
            get
            {
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.6f, UI.Bg.grayscale));
                return UI.A(Color.Lerp(UI.Bg, Color.black, Mathf.Lerp(0.6f, 0.08f, t)), Mathf.Lerp(0.5f, 0.92f, t));
            }
        }
        public static Color EdgeIdle { get { return UI.Tint(0.2f); } }

        // the last frame this box was being typed in (escape there stops typing, it doesn't close the menu)
        public static int LastEditFrame { get; private set; } = -10;
        public static Color EdgeTyping { get { return UI.Tint(0.45f); } }

        private static Texture2D icon;

        // a magnifier: a ring with a short handle down to the right, drawn once
        public static Texture2D Icon()
        {
            if (icon != null) return icon;
            const int N = 64;
            icon = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "ST_SearchIcon" };
            var px = new Color32[N * N];
            Vector2 c = new Vector2(26f, 38f), a = new Vector2(38.5f, 25.5f), b = new Vector2(56f, 8f);
            const float r = 17f, ring = 3.2f, handle = 4.2f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float dRing = Mathf.Abs(Vector2.Distance(p, c) - r) - ring;
                    Vector2 ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    float dHandle = Vector2.Distance(p, a + ab * t) - handle;
                    float d = Mathf.Min(dRing, dHandle);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - d) * 255f));
                }
            icon.SetPixels32(px);
            icon.Apply(false, true);
            return icon;
        }

        private Image back, edge;
        private TextMeshProUGUI text;
        private string value, hint;
        private Action<string> changed;
        private bool editing;
        // made this frame by a page change while typing: this frame's letters were already typed into the old box
        private int madeFrame;

        public void Init(Image b, Image e, TextMeshProUGUI t, string start, string placeholder, Action<string> onChange, bool focus)
        {
            back = b;
            edge = e;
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
            LastEditFrame = Time.frameCount;
            if (Input.GetMouseButtonDown(0) && !RectTransformUtility.RectangleContainsScreenPoint(back.rectTransform, Input.mousePosition, UI.CamOf(back)))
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
            back.color = Fill;
            if (edge != null) edge.color = editing ? EdgeTyping : EdgeIdle;
            // the cursor is always there, only its color blinks, so the text never shifts
            bool on = editing && Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f;
            string cursor = on ? "|" : "<alpha=#00>|</alpha>";
            string shown = value.Length == 0 && !editing
                ? "<color=#" + ColorUtility.ToHtmlStringRGB(UI.Mix(0.45f)) + ">" + hint + "</color>"
                : "<noparse>" + value + "</noparse>" + cursor;
            if (text.text != shown) text.text = shown;
        }
    }
}
