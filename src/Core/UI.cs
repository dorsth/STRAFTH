// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using Steamworks;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Strafth
{
    // The menu's raycaster: its clicks come before the game's own menus under it (those are drawn flat over the
    // screen, which the event system would otherwise put first).
    internal sealed class TopRaycaster : GraphicRaycaster
    {
        public override int sortOrderPriority { get { return int.MaxValue; } }
        public override int renderOrderPriority { get { return int.MaxValue; } }
    }

    // The menu window's top bar: drag it to move the window (never past the edge of the screen), double-click it to
    // put the window back in the middle.
    internal sealed class WindowDrag : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        public RectTransform Window;
        public Func<Vector2, Vector2> Clamp;
        // while it moves (kept, so the menu built again mid drag stays put) and once it's let go (saved)
        public Action<Vector2> Moving, Moved;
        // where a double-click puts it
        public Vector2 Center;
        // dragged since the last press: letting go of a drag is never half of a double-click
        private static bool dragged;
        private static float lastDrag = -10f;

        public void OnPointerDown(PointerEventData e) { dragged = false; }

        public void OnBeginDrag(PointerEventData e) { dragged = true; }

        public void OnDrag(PointerEventData e)
        {
            var c = Window.GetComponentInParent<Canvas>();
            float scale = c != null && c.rootCanvas.scaleFactor > 0f ? c.rootCanvas.scaleFactor : 1f;
            Window.anchoredPosition = Clamp(Window.anchoredPosition + e.delta / scale);
            Moving(Window.anchoredPosition);
        }

        public void OnEndDrag(PointerEventData e)
        {
            lastDrag = Time.unscaledTime;
            Moved(Window.anchoredPosition);
        }

        public void OnPointerClick(PointerEventData e)
        {
            // two clicks without moving it, not right after a drag
            if (e.clickCount < 2 || dragged || Time.unscaledTime - lastDrag < 0.5f) return;
            Window.anchoredPosition = Center;
            Moved(Center);
        }
    }

    // A small button on a row (invite, join): hovering it keeps the row lit and fills the button in, so it's clear
    // what a click there does.
    internal sealed class Chip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Image Back;
        public TextMeshProUGUI Label;
        public Selectable Row;
        public Color Idle, IdleText;

        public void OnPointerEnter(PointerEventData e)
        {
            Back.color = UI.Txt;
            Label.color = UI.OnFill;
            if (Row != null) ExecuteEvents.Execute(Row.gameObject, e, ExecuteEvents.pointerEnterHandler);
        }

        public void OnPointerExit(PointerEventData e)
        {
            Back.color = Idle;
            Label.color = IdleText;
            // back onto the row: the event system lights it again right after this
            if (Row != null) ExecuteEvents.Execute(Row.gameObject, e, ExecuteEvents.pointerExitHandler);
        }
    }

    // Reports where you click or drag inside it, from 0 to 1 on both axes.
    internal sealed class DragArea : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public Action<Vector2> OnPick;

        private void Handle(PointerEventData e)
        {
            var rt = (RectTransform)transform;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out local)) return;
            var r = rt.rect;
            if (OnPick != null) OnPick(new Vector2(Mathf.Clamp01((local.x - r.x) / r.width), Mathf.Clamp01((local.y - r.y) / r.height)));
        }

        public void OnPointerDown(PointerEventData e) { Handle(e); }
        public void OnDrag(PointerEventData e) { Handle(e); }
    }

    // The game's own menu sounds on STRAFTH's buttons, sliders and fields: a tick on hover, a press on mouse down and
    // a release on a click, the same clips and volume as the game's menus (PauseManager's menu clips).
    internal sealed class MenuSound : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler
    {
        private Selectable sel;

        private void Awake()
        {
            sel = GetComponent<Selectable>();
            var b = sel as Button;
            if (b != null) b.onClick.AddListener(() => Play(2));
        }

        private bool Live { get { return Application.isFocused && (sel == null || sel.IsInteractable()); } }

        // a click often rebuilds the menu under the mouse: the new button there isn't a hover of its own
        private static float lastClick = -10f;

        public void OnPointerEnter(PointerEventData e) { if (Live && Time.unscaledTime - lastClick > 0.3f) Play(0); }

        public void OnPointerDown(PointerEventData e) { if (Live && e.button == PointerEventData.InputButton.Left) Play(1); }

        // 0 hover, 1 press, 2 release
        private static void Play(int kind)
        {
            if (kind > 0) lastClick = Time.unscaledTime;
            try
            {
                var pm = PauseManager.Instance;
                if (pm == null || SoundManager.Instance == null) return;
                AudioClip clip = kind == 0 ? pm.genericMenuClip : kind == 1 ? pm.pressMenuClip : pm.releaseMenuClip;
                if (clip != null) pm.PlayMenuClip(clip);
            }
            catch (System.Exception fail) { Plugin.WarnOnce("UI.Play", fail); }
        }
    }

    // Shows a short tip next to the cursor while it's over this.
    internal sealed class TipArea : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler
    {
        public string Text;

        public void OnPointerEnter(PointerEventData e) { if (Shell.I != null) Shell.I.ShowTip(Text, e.position); }
        public void OnPointerMove(PointerEventData e) { if (Shell.I != null) Shell.I.MoveTip(e.position); }
        public void OnPointerExit(PointerEventData e) { if (Shell.I != null) Shell.I.HideTip(); }
    }

    // Hovering a graph: the run nearest the cursor gets a ring and a tip with its date, time and score.
    internal sealed class GraphHover : MonoBehaviour, IPointerMoveHandler, IPointerExitHandler
    {
        public Vector2[] Points;
        public string[] Labels;
        public RectTransform Marker;
        private int shown = -1;

        public void OnPointerMove(PointerEventData e)
        {
            if (Points == null || Points.Length == 0 || Shell.I == null) return;
            var rt = (RectTransform)transform;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.enterEventCamera, out local)) return;
            var r = rt.rect;
            float x = (local.x - r.x) / r.width;
            int best = 0;
            for (int i = 1; i < Points.Length; i++) if (Mathf.Abs(Points[i].x - x) < Mathf.Abs(Points[best].x - x)) best = i;
            if (Marker != null)
            {
                Marker.gameObject.SetActive(true);
                Marker.anchoredPosition = new Vector2(Points[best].x * r.width, Points[best].y * r.height);
            }
            if (best != shown) { shown = best; Shell.I.ShowTip(Labels[best], e.position); }
            else Shell.I.MoveTip(e.position);
        }

        public void OnPointerExit(PointerEventData e)
        {
            shown = -1;
            if (Marker != null) Marker.gameObject.SetActive(false);
            if (Shell.I != null) Shell.I.HideTip();
        }
    }

    internal static class UI
    {
        public static TMP_FontAsset Font,HudFont;
        public static FontStyles Style = FontStyles.Bold | FontStyles.Italic;
        public static Sprite Round,RoundSmall,RoundRing,RoundSmallRing;
        // the menu and hud colors: the text (and accent) color and the background, everything else is mixed from
        // these two. Mint on dark olive unless a menu color is picked (visuals, menu and hud: Theme)
        public static readonly Color MintTxt = new Color32(0xb5, 0xf7, 0xb7, 0xff), MintBg = new Color32(0x15, 0x16, 0x10, 0xff),
            MintGlass = new Color32(0x0c, 0x0d, 0x09, 0xff);
        public static Color Txt = MintTxt;
        public static Color Bg = MintBg;

        // The menu and hud colors picked in visuals, menu and hud: the text and the background. The see-through
        // panels take a darker shade of the background.
        public static void SetColors(Color text, Color back)
        {
            text.a = back.a = 1f;
            Txt = text;
            Bg = back;
            bool mint = Mathf.Abs(back.r - MintBg.r) + Mathf.Abs(back.g - MintBg.g) + Mathf.Abs(back.b - MintBg.b) < 0.01f;
            GlassTint = mint ? MintGlass : new Color(back.r * 0.6f, back.g * 0.6f, back.b * 0.6f, 1f);
        }
        public static Color Mix(float k) { return Color.Lerp(Bg, Txt, k); }

        // The hud has its own two colors. Code that builds or updates a hud runs inside a Swap, so every color helper
        // (Txt, Dim, Tint, Glass...) gives the hud's colors there and the menu's again after. HudVersion goes up on
        // any color change, so a hud that is up can see it and rebuild.
        public static int HudVersion;
        public struct Swap : System.IDisposable
        {
            private readonly Color t, b, g;
            public Swap(Color text, Color back) { t = Txt; b = Bg; g = GlassTint; SetColors(text, back); }
            public void Dispose() { Txt = t; Bg = b; GlassTint = g; }
        }

        // the text on a filled button (filled in the text color): the background color, unless the two are too
        // close to tell apart (black on black, say), then white or black, whichever reads on the fill
        public static Color OnFill
        {
            get
            {
                if (Mathf.Abs(Txt.grayscale - Bg.grayscale) >= 0.35f) return Bg;
                return Txt.grayscale < 0.5f ? Color.white : Color.black;
            }
        }

        // the same hue, dark enough to fill a screen (a light color is darkened, a dark one stays)
        public static Color Deep(Color c)
        {
            float lum = c.grayscale;
            const float most = 0.07f;
            if (lum <= most) return A(c, 1f);
            return A(Color.Lerp(Color.black, c, most / lum), 1f);
        }

        // the same hue, light enough to read on a deep background (a dark color is lightened, a light one stays)
        public static Color LightOf(Color c)
        {
            float lum = c.grayscale;
            const float least = 0.6f;
            if (lum >= least) return A(c, 1f);
            return A(Color.Lerp(c, Color.white, (least - lum) / Mathf.Max(0.001f, 1f - lum)), 1f);
        }
        public static Color A(Color c, float a) { c.a = a; return c; }
        // Mix(k) for a fill drawn over the menu's see-through background: the same color over the dark, but the
        // game shows through it like through the background (mint at k strength)
        public static Color Tint(float k) { return A(Txt, k); }
        // see-through panels are a darker tint than the solid ones, so the game shows through more without washing
        // the text out
        public static Color GlassTint = MintGlass;
        // how solid every see-through panel is: the menu over a match, the scoreboards and the hud panels alike
        public const float MenuGlassAlpha = 0.66f;
        // the hud panels that are always up (no edge): the same tint as the menu but half opaque, and a lighter blur
        // (the sharp game shows through it), so they stay out of the way
        public const float HudGlassAlpha = 0.4f,HudBlur = 0.5f;
        // small text (captions, column names, values on the right): bright enough to read over a busy game
        public static Color Dim { get { return Mix(0.66f); } }
        // The color system: the glass (menu window, scoreboards, hud boxes) is the background color; everything on
        // it is the text color: text as is, dimmer text mixed toward the background (Mix, Dim), and every fill on
        // the glass (rows, tags, boxes, buttons) the text color see-through (Tint). So any pair of colors looks the
        // same way everywhere, light or dark.
        // a row: a light wash of the text color over the glass
        public static Color MenuRow { get { return Tint(0.06f); } }
        public static Color RowBack { get { return MenuRow; } }
        // text this size or smaller is spaced out a little; headers aren't
        public const float SmallText = 18f,SmallSpacing = 5f;

        // A thin rounded edge around a panel (small corners when small is true).
        public static Image Edge(Image host, Color c, bool small = true)
        {
            var e = Panel(host.transform, c, small ? RoundSmallRing : RoundRing);
            Fill(e.rectTransform);
            return e;
        }

        // The one accent: you, the selected row. A mint tint with a brighter mint edge.
        public static Image Accent(Transform parent)
        {
            var p = Panel(parent, Tint(0.15f), RoundSmall);
            Edge(p, Tint(0.5f));
            return p;
        }

        // A small outlined pill with a short fact in it ("6 players", "first to 10"). Its width fits the text.
        public static TextMeshProUGUI Pill(Transform parent, string text, float size = 15f)
        {
            // tinted from the text color like the rows and buttons, so it matches them on any background color
            var p = Panel(parent, Tint(0.1f), RoundSmall);
            Edge(p, Tint(0.28f));
            var t = Label(p.transform, text, size, Mix(0.85f), TextAlignmentOptions.Center);
            t.enableWordWrapping = false;
            Fill(t.rectTransform);
            return t;
        }

        // Sets a pill's text and width, and returns the width.
        public static float SetPill(TextMeshProUGUI t, string text)
        {
            if (t.text != text) t.text = text;
            var rt = (RectTransform)t.transform.parent;
            float w = string.IsNullOrEmpty(text) ? 0f : t.GetPreferredValues(text).x + 28f;
            rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
            rt.gameObject.SetActive(w > 0f);
            return w;
        }

        // A small caption over a value, the way the scoreboard and the result show a number.
        public static TextMeshProUGUI Stat(Transform parent, string caption, float x, float y, float w, float valueSize = 26f, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var c = Label(parent, caption, 14f, Dim, align);
            c.enableWordWrapping = false;
            At(c.rectTransform, x, y, w, 20f);
            var v = Label(parent, "", valueSize, Txt, align);
            v.enableWordWrapping = false;
            At(v.rectTransform, x, y + 20f, w, valueSize + 10f);
            return v;
        }

        // The stats box at the top of the screen in the aim trainer and on routes: three cells on see-through glass like
        // the tab scoreboard, the text stays solid.
        public const float HudStatsH = 68f, HudCellW = 140f;

        public static Image HudBox(RectTransform root)
        {
            var panel = Glass(root, HudGlassAlpha, edge: false);
            var rt = panel.rectTransform;
            Pin(rt, new Vector2(0.5f, 1f), 0f, -18f, HudCellW * 3f, HudStatsH, pivot: true);
            return panel;
        }

        // One cell of the stats box: a caption over its value, and a line to the cell on its left.
        public static TextMeshProUGUI HudCell(Transform box, int column, string caption)
        {
            float x = HudCellW * column;
            var c = Label(box, caption, 13f, Dim, TextAlignmentOptions.Center);
            At(c.rectTransform, x, 6f, HudCellW, 18f);
            var v = Label(box, "", 30f, Txt, TextAlignmentOptions.Center);
            At(v.rectTransform, x, 22f, HudCellW, 40f);
            if (column > 0) At(Panel(box, Tint(0.2f)).rectTransform, x, 12f, 1f, HudStatsH - 24f);
            return v;
        }

        // The big countdown number in the middle of the screen.
        public static TextMeshProUGUI HudCount(RectTransform root)
        {
            var count = Label(root, "", 150f, Txt, TextAlignmentOptions.Center);
            count.enableWordWrapping = false;
            count.richText = true;
            var rt = count.rectTransform;
            Pin(rt, new Vector2(0.5f, 0.5f), 0f, 140f, 400f, 220f);
            return count;
        }

        // A see-through rounded panel: the menu window and the scoreboards have a thin mint edge, the hud panels that
        // are always up (edge false) don't.
        public static Image Glass(Transform parent, float alpha, bool edge = true)
        {
            // a light tint over the game hides it like fog at the same opacity a dark one lets it through: the
            // lighter the background, the less of it is laid over, so every color looks as see-through
            Color tint = alpha < 1f ? GlassTint : Bg;
            if (alpha < 1f) alpha *= Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(tint.grayscale * 1.6f));
            var bg = Panel(parent, A(tint, alpha), Round);
            if (edge)
            {
                var ring = Panel(bg.transform, Tint(0.2f), RoundRing);
                Fill(ring.rectTransform);
            }
            if (alpha < 1f) Blur.Behind(bg, edge ? 1f : HudBlur);
            return bg;
        }

        public static void Prepare()
        {
            if (Round == null) Round = RoundSprite(10);
            if (RoundSmall == null) RoundSmall = RoundSprite(5);
            if (RoundRing == null) RoundRing = RoundSprite(10, 1.5f);
            if (RoundSmallRing == null) RoundSmallRing = RoundSprite(5, 1.25f);
            FindFonts();
        }

        // A Steam name as the menu font can draw it: color and size tags taken out, and letters the font has no shape
        // for left out (a borrowed symbol comes out far too big and pushes the name into "..."). A name of only those
        // reads "player".
        public static string Readable(string name)
        {
            if (string.IsNullOrEmpty(name)) return "player";
            name = System.Text.RegularExpressions.Regex.Replace(name, "<[^<>]{1,40}>", "");
            if (Font == null) return name.Trim().Length == 0 ? "player" : name;
            var sb = new System.Text.StringBuilder(name.Length);
            foreach (char c in name)
            {
                bool ok;
                try { ok = char.IsWhiteSpace(c) || Font.HasCharacter(c, false); } catch { ok = true; }
                if (ok) sb.Append(c);
            }
            string s = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "\\s+", " ").Trim();
            return s.Length == 0 ? "player" : s;
        }

        // The menu font has no ∞ (instagib's "no time limit"): a loaded font that has it is added as a fallback.
        private static void AddFallbackFor(TMP_FontAsset font, char c, TMP_FontAsset[] all)
        {
            try
            {
                if (font.HasCharacter(c, true)) return;
                foreach (var f in all)
                {
                    if (f == null || f == font || !f.HasCharacter(c)) continue;
                    if (font.fallbackFontAssetTable == null) font.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
                    font.fallbackFontAssetTable.Add(f);
                    return;
                }
            }
            catch (System.Exception fail) { Plugin.WarnOnce("UI.AddFallbackFor", fail); }
        }

        private static void FindFonts()
        {
            if (Font != null && HudFont != null)
            {
                return;
            }
            TMP_FontAsset[] fonts;
            try
            {
                fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            }
            catch
            {
                fonts = new TMP_FontAsset[0];
            }
            if (Font == null)
            {
                int best = 0;
                foreach (TMP_FontAsset f in fonts)
                {
                    if (!(f == null))
                    {
                        string name = f.name.ToLowerInvariant();
                        // how well it fits: 5 the bold italic gothic itself, 4 bold and italic, 3 one of the two, 2 the plain face
                        int fit = 0;
                        if (name.Contains("gothic") || name.Contains("century"))
                        {
                            fit = 2;
                        }
                        if (name.Contains("gothicbi"))
                        {
                            fit = 5;
                        }
                        else if (fit > 0 && name.Contains("bold") && name.Contains("italic"))
                        {
                            fit = 4;
                        }
                        else if (fit > 0 && (name.Contains("bold") || name.Contains("italic")))
                        {
                            fit = 3;
                        }
                        if (fit > best)
                        {
                            best = fit;
                            Font = f;
                        }
                    }
                }
                if (Font != null)
                {
                    string picked = Font.name.ToLowerInvariant();
                    Style = FontStyles.Normal;
                    if (!picked.Contains("gothicbi"))
                    {
                        if (!picked.Contains("italic"))
                        {
                            Style |= FontStyles.Italic;
                        }
                        if (!picked.Contains("bold"))
                        {
                            Style |= FontStyles.Bold;
                        }
                    }
                    AddFallbackFor(Font, '∞', fonts);
                }
            }
            if (HudFont == null)
            {
                try
                {
                    PauseManager pause = PauseManager.Instance;
                    if (pause != null && pause.minimalistUi != null)
                    {
                        TMP_Text label = pause.minimalistUi.GetComponentInChildren<TMP_Text>(includeInactive: true);
                        if (label != null)
                        {
                            HudFont = label.font;
                        }
                    }
                }
                catch (System.Exception fail) { Plugin.WarnOnce("UI.FindFonts", fail); }
            }
            if (Font == null)
            {
                try
                {
                    PauseManager pause2 = PauseManager.Instance;
                    TMP_Text anyLabel = ((pause2 != null) ? pause2.GetComponentInChildren<TMP_Text>(includeInactive: true) : null);
                    if (anyLabel != null)
                    {
                        Font = anyLabel.font;
                    }
                }
                catch (System.Exception fail) { Plugin.WarnOnce("UI.FindFonts", fail); }
            }
            if (Font == null)
            {
                Font = TMP_Settings.defaultFontAsset;
            }
        }

        // a rounded rectangle, or only its edge (ring: how thick the edge is, 0 for filled)
        // Rounded corners, a little uneven like they were shaped by hand (the same shape as the website's panels):
        // each corner its own width and height around r. The rings use the same shape so edges sit on their fills.
        private static readonly float[] CornerW = { 1.14f, 0.86f, 1.21f, 0.93f }; // top left, top right, bottom right, bottom left
        private static readonly float[] CornerH = { 0.93f, 1.14f, 0.86f, 1.07f };

        private static Sprite RoundSprite(int r, float ring = 0f)
        {
            float tlw = r * CornerW[0], trw = r * CornerW[1], brw = r * CornerW[2], blw = r * CornerW[3];
            float tlh = r * CornerH[0], trh = r * CornerH[1], brh = r * CornerH[2], blh = r * CornerH[3];
            int left = Mathf.CeilToInt(Mathf.Max(tlw, blw)), right = Mathf.CeilToInt(Mathf.Max(trw, brw));
            int top = Mathf.CeilToInt(Mathf.Max(tlh, trh)), bottom = Mathf.CeilToInt(Mathf.Max(blh, brh));
            int w = left + right + 4, h = top + bottom + 4;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    // how far inside the shape this pixel is (texture y runs up, so the top corners are at h)
                    float inside;
                    if (fx < tlw && fy > h - tlh) inside = InEllipse(fx - tlw, fy - (h - tlh), tlw, tlh);
                    else if (fx > w - trw && fy > h - trh) inside = InEllipse(fx - (w - trw), fy - (h - trh), trw, trh);
                    else if (fx > w - brw && fy < brh) inside = InEllipse(fx - (w - brw), fy - brh, brw, brh);
                    else if (fx < blw && fy < blh) inside = InEllipse(fx - blw, fy - blh, blw, blh);
                    else inside = Mathf.Min(Mathf.Min(fx, w - fx), Mathf.Min(fy, h - fy));
                    float a = Mathf.Clamp01(inside + 0.5f);
                    if (ring > 0f) a *= Mathf.Clamp01(ring - inside + 0.5f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            t.SetPixels32(px);
            t.Apply();
            Object.DontDestroyOnLoad(t);
            var s = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(left, bottom, right, top));
            Object.DontDestroyOnLoad(s);
            return s;
        }

        // Distance in pixels from a point (relative to the ellipse's center) to the ellipse's edge, positive inside.
        private static float InEllipse(float dx, float dy, float rx, float ry)
        {
            float u = dx / rx, v = dy / ry;
            float f = Mathf.Sqrt(u * u + v * v);
            if (f < 1e-4f) return Mathf.Min(rx, ry);
            float g = Mathf.Sqrt(u * u / (rx * rx) + v * v / (ry * ry)) / f;
            return (1f - f) / g;
        }

        public static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            // on its canvas's layer (the menu has a layer of its own, see Blur.MenuLayer)
            if (parent != null) go.layer = parent.gameObject.layer;
            return (RectTransform)go.transform;
        }

        // Places a rect from the parent's top-left corner.
        public static RectTransform At(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        // On one point of its parent (0 to 1 each way): w by h, x and y away from that point. With pivot, its own same
        // point is what sits there, not its middle.
        public static void Pin(RectTransform rt, Vector2 anchor, float x, float y, float w, float h, bool pivot = false)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            if (pivot) rt.pivot = anchor;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static RectTransform Fill(RectTransform rt, float pad = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
            return rt;
        }

        public static Image Panel(Transform parent, Color c, Sprite s = null)
        {
            var rt = Node("panel", parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            if (s != null) { img.sprite = s; img.type = Image.Type.Sliced; }
            return img;
        }

        public static TextMeshProUGUI Label(Transform parent, string text, float size, Color c, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, TMP_FontAsset font = null)
        {
            var rt = Node("text", parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            else if (Font != null) t.font = Font;
            // the game's font materials carry a soft outline and shadow for its own hud: ours are drawn plain
            var clean = CleanMaterial(t.font);
            if (clean != null) t.fontSharedMaterial = clean;
            t.extraPadding = false;
            // small text (captions, labels, values, pills) gets a little air between the letters
            if (size <= SmallText) t.characterSpacing = SmallSpacing;
            t.fontStyle = font != null ? FontStyles.Normal : Style;
            t.text = text;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.enableWordWrapping = true;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.raycastTarget = false;
            return t;
        }

        private static readonly Dictionary<TMP_FontAsset, Material> cleanMats = new Dictionary<TMP_FontAsset, Material>();

        // A copy of the font's material without outline, shadow (underlay), glow or thickening.
        private static Material CleanMaterial(TMP_FontAsset font)
        {
            if (font == null || font.material == null)
            {
                return null;
            }
            if (cleanMats.TryGetValue(font, out var mat) && mat != null)
            {
                return mat;
            }
            try
            {
                mat = new Material(font.material)
                {
                    name = font.material.name + " (strafth clean)"
                };
                mat.DisableKeyword("OUTLINE_ON");
                mat.DisableKeyword("UNDERLAY_ON");
                mat.DisableKeyword("UNDERLAY_INNER");
                mat.DisableKeyword("GLOW_ON");
                string[] props = new string[11]
                {
                    "_OutlineWidth", "_OutlineSoftness", "_FaceDilate", "_UnderlayOffsetX", "_UnderlayOffsetY", "_UnderlayDilate", "_UnderlaySoftness", "_GlowPower", "_GlowOuter", "_GlowInner",
                    "_GlowOffset"
                };
                foreach (string name in props)
                {
                    if (mat.HasProperty(name))
                    {
                        mat.SetFloat(name, 0f);
                    }
                }
                if (mat.HasProperty("_UnderlayColor"))
                {
                    mat.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0f));
                }
                if (mat.HasProperty("_OutlineColor"))
                {
                    mat.SetColor("_OutlineColor", new Color(0f, 0f, 0f, 0f));
                }
                if (mat.HasProperty("_Sharpness"))
                {
                    mat.SetFloat("_Sharpness", 0.35f);
                }
                ShaderUtilities.GetShaderPropertyIDs();
                ShaderUtilities.UpdateShaderRatios(mat);
                UnityEngine.Object.DontDestroyOnLoad(mat);
            }
            catch
            {
                mat = null;
            }
            cleanMats[font] = mat;
            return mat;
        }

        // Letter spacing by role: what you read first or act on (titles, headers, names, buttons, the main number)
        // is set tight; what explains or measures around it (captions, values, pills, tips, hints) is spaced out a
        // little. Labels pick by size (18 and under is spaced); these two set it where size alone gets it wrong.
        public static void MainFont(TextMeshProUGUI t) { t.characterSpacing = 0f; }

        public static void Secondary(TextMeshProUGUI t) { t.characterSpacing = SmallSpacing; }

        public static Button Btn(Transform parent, string text, float size, UnityAction onClick, bool filled = false)
        {
            var img = Panel(parent, filled ? Txt : Tint(0.14f), RoundSmall);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            var cb = b.colors;
            cb.normalColor = new Color(1f, 1f, 1f, filled ? 0.85f : 0f);
            cb.highlightedColor = Color.white;
            cb.pressedColor = new Color(1f, 1f, 1f, filled ? 0.65f : 0.6f);
            cb.selectedColor = cb.normalColor;
            cb.fadeDuration = 0.06f;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.targetGraphic = img;
            SetColors(b, cb);
            if (onClick != null) b.onClick.AddListener(onClick);
            img.gameObject.AddComponent<MenuSound>();
            if (text != null)
            {
                var t = Label(img.transform, text, size, filled ? OnFill : Txt, filled ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft);
                // a button says what it does: main font at any size
                MainFont(t);
                Fill(t.rectTransform);
                t.margin = filled ? Vector4.zero : new Vector4(16f, 0f, 16f, 0f);
            }
            return b;
        }

        // Assigning colors makes a selectable fade from its old tint, which flashes every new button. Snap instead.
        public static void SetColors(Selectable sel, ColorBlock cb)
        {
            sel.colors = cb;
            if (sel.targetGraphic != null) sel.targetGraphic.CrossFadeColor(cb.normalColor, 0f, true, true);
        }

        // Text buttons in a list (nav, actions, rows) read from the left like everything around them.
        public static void LeftAlign(Button b)
        {
            var t = b.GetComponentInChildren<TextMeshProUGUI>();
            if (t == null) return;
            t.alignment = TextAlignmentOptions.MidlineLeft;
            t.margin = new Vector4(16f, 0f, 16f, 0f);
        }

        public static void Center(Button b)
        {
            var t = b.GetComponentInChildren<TextMeshProUGUI>();
            if (t == null) return;
            t.alignment = TextAlignmentOptions.Center;
            t.margin = Vector4.zero;
        }

        public static Slider MakeSlider(Transform parent, float min, float max, float val, UnityAction<float> onChange)
        {
            var root = Node("slider", parent);
            var hit = root.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            var track = Panel(root, Tint(0.2f), RoundSmall);
            var trt = track.rectTransform;
            trt.anchorMin = new Vector2(0f, 0.5f);
            trt.anchorMax = new Vector2(1f, 0.5f);
            trt.sizeDelta = new Vector2(0f, 8f);
            var fillArea = Node("fill area", root);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.sizeDelta = new Vector2(0f, 8f);
            var fill = Panel(fillArea, A(Txt, 0.55f), RoundSmall);
            fill.rectTransform.sizeDelta = Vector2.zero;
            var handleArea = Node("handle area", root);
            Fill(handleArea);
            handleArea.offsetMin = new Vector2(9f, 0f);
            handleArea.offsetMax = new Vector2(-9f, 0f);
            var handle = Panel(handleArea, Txt, Round);
            handle.raycastTarget = true;
            var s = root.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.direction = Slider.Direction.LeftToRight;
            s.minValue = min;
            s.maxValue = max;
            s.value = val;
            s.navigation = new Navigation { mode = Navigation.Mode.None };
            var cb = s.colors;
            cb.normalColor = new Color(1f, 1f, 1f, 0.85f);
            cb.highlightedColor = Color.white;
            cb.pressedColor = Color.white;
            cb.selectedColor = cb.normalColor;
            SetColors(s, cb);
            var hrt = handle.rectTransform;
            hrt.anchorMin = new Vector2(hrt.anchorMin.x, 0.5f);
            hrt.anchorMax = new Vector2(hrt.anchorMax.x, 0.5f);
            hrt.sizeDelta = new Vector2(18f, 18f);
            if (onChange != null) s.onValueChanged.AddListener(onChange);
            root.gameObject.AddComponent<MenuSound>();
            return s;
        }

        // A canvas over the screen, 1080 high. With a camera (the menu's) it's drawn by that camera instead, and its
        // clicks come before anything else's.
        public static Canvas MakeCanvas(string name, int order, Camera cam = null)
        {
            var go = new GameObject(name);
            Object.DontDestroyOnLoad(go);
            if (cam != null) go.layer = Blur.MenuLayer;
            var c = go.AddComponent<Canvas>();
            if (cam != null)
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = 10f;
            }
            else c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var sc = go.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920f, 1080f);
            sc.matchWidthOrHeight = 1f;
            if (cam != null) go.AddComponent<TopRaycaster>();
            else go.AddComponent<GraphicRaycaster>();
            return c;
        }

        // the camera a piece of UI is drawn with, null when it's drawn flat over the screen (for screen positions)
        public static Camera CamOf(Component c)
        {
            var canvas = c != null ? c.GetComponentInParent<Canvas>() : null;
            if (canvas == null) return null;
            canvas = canvas.rootCanvas;
            return canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || Object.FindObjectOfType<EventSystem>() != null) return;
            var go = new GameObject("ST_EventSystem");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }

        // Graph of the last runs: a smooth line through them with the area under it filled half see-through, the
        // highscore as a dashed line. pts is where each run is, 0 to 1 across and up, for hovering.
        public static Texture2D Graph(List<float> scores, float high, int w, int h, out float highY, out Vector2[] pts)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            Color32 clear = new Color32(0, 0, 0, 0), grid = A(Txt, 0.07f), line = Txt, dash = A(Txt, 0.45f), dot = A(Txt, 0.8f);
            for (int i = 0; i < px.Length; i++) px[i] = clear;
            const int pad = 12;
            float max = Mathf.Max(1f, high);
            foreach (var s in scores) max = Mathf.Max(max, s);
            max *= 1.12f;
            int n = scores.Count;
            var p = new Vector2[n];
            for (int i = 0; i < n; i++)
                p[i] = new Vector2(pad + (w - 2 * pad) * (n == 1 ? 0.5f : i / 9f), pad + (h - 2 * pad) * (scores[i] / max));
            // the smooth line, one height per pixel column (a curve that never overshoots past the runs)
            var curve = new float[w];
            for (int x = 0; x < w; x++) curve[x] = -1f;
            if (n >= 2)
            {
                var m = Slopes(p);
                for (int i = 0; i < n - 1; i++)
                {
                    float x0 = p[i].x, x1 = p[i + 1].x, dx = x1 - x0;
                    for (int x = Mathf.CeilToInt(x0); x <= Mathf.FloorToInt(x1) && x < w; x++)
                    {
                        float u = (x - x0) / dx, u2 = u * u, u3 = u2 * u;
                        curve[x] = (2 * u3 - 3 * u2 + 1) * p[i].y + (u3 - 2 * u2 + u) * dx * m[i] + (-2 * u3 + 3 * u2) * p[i + 1].y + (u3 - u2) * dx * m[i + 1];
                    }
                }
            }
            // the area under it, half see-through
            Color32 fill = A(Txt, 0.5f);
            for (int x = 0; x < w; x++)
            {
                if (curve[x] < 0f) continue;
                int top = Mathf.Clamp(Mathf.RoundToInt(curve[x]), 0, h - 1);
                for (int y = pad; y <= top; y++) px[y * w + x] = fill;
            }
            for (int k = 1; k <= 3; k++)
            {
                int gy = pad + (h - 2 * pad) * k / 4;
                for (int x = 0; x < w; x++) if (px[gy * w + x].a == 0) px[gy * w + x] = grid;
            }
            highY = high > 0f ? pad + (h - 2 * pad) * (high / max) : -1f;
            if (high > 0f)
            {
                int hy = Mathf.RoundToInt(highY);
                for (int x = 0; x < w; x++)
                    if ((x / 8) % 2 == 0)
                        for (int dy = -1; dy <= 0; dy++) Put(px, w, h, x, hy + dy, dash);
            }
            int last = -1;
            for (int x = 0; x < w; x++)
            {
                if (curve[x] < 0f) continue;
                if (last >= 0) DrawLine(px, w, h, new Vector2(last, curve[last]), new Vector2(x, curve[x]), line, 2);
                last = x;
            }
            for (int i = 0; i < n; i++)
            {
                int r = i == n - 1 ? 5 : 3;
                for (int dx = -r; dx <= r; dx++)
                    for (int dy = -r; dy <= r; dy++)
                        if (dx * dx + dy * dy <= r * r) Put(px, w, h, Mathf.RoundToInt(p[i].x) + dx, Mathf.RoundToInt(p[i].y) + dy, i == n - 1 ? line : dot);
            }
            t.SetPixels32(px);
            t.Apply();
            pts = new Vector2[n];
            for (int i = 0; i < n; i++) pts[i] = new Vector2(p[i].x / w, p[i].y / h);
            return t;
        }

        // slopes for a smooth curve through the points that stays between neighbours (Fritsch-Carlson)
        private static float[] Slopes(Vector2[] p)
        {
            int n = p.Length;
            var d = new float[n - 1];
            for (int i = 0; i < n - 1; i++) d[i] = (p[i + 1].y - p[i].y) / Mathf.Max(0.001f, p[i + 1].x - p[i].x);
            var m = new float[n];
            m[0] = d[0];
            m[n - 1] = d[n - 2];
            for (int i = 1; i < n - 1; i++) m[i] = d[i - 1] * d[i] <= 0f ? 0f : (d[i - 1] + d[i]) * 0.5f;
            for (int i = 0; i < n - 1; i++)
            {
                if (d[i] == 0f) { m[i] = m[i + 1] = 0f; continue; }
                float a = m[i] / d[i], b = m[i + 1] / d[i], s = a * a + b * b;
                if (s > 9f) { float k = 3f / Mathf.Sqrt(s); m[i] = k * a * d[i]; m[i + 1] = k * b * d[i]; }
            }
            return m;
        }

        private static void Put(Color32[] px, int w, int h, int x, int y, Color32 c)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            px[y * w + x] = c;
        }

        private static void DrawLine(Color32[] px, int w, int h, Vector2 a, Vector2 b, Color32 c, int thick)
        {
            int steps = Mathf.CeilToInt((b - a).magnitude);
            for (int i = 0; i <= steps; i++)
            {
                var p = Vector2.Lerp(a, b, steps == 0 ? 0f : i / (float)steps);
                for (int dx = -thick + 1; dx < thick; dx++)
                    for (int dy = -thick + 1; dy < thick; dy++)
                        Put(px, w, h, Mathf.RoundToInt(p.x) + dx, Mathf.RoundToInt(p.y) + dy, c);
            }
        }

        // Text in the world (a sign, the arrow on a pad): the menu's font, centered, on one line.
        public static TextMeshPro WorldText(GameObject go, string text, float size, Color color, Vector2 box)
        {
            var t = go.AddComponent<TextMeshPro>();
            if (Font != null) t.font = Font;
            t.fontStyle = Style;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.enableWordWrapping = false;
            t.rectTransform.sizeDelta = box;
            return t;
        }

        // a Steam picture, or a soft square until Steam has it
        public static void Face(Transform parent, Texture2D face, float x, float y, float size)
        {
            if (face == null) { At(Panel(parent, Tint(0.1f), RoundSmall).rectTransform, x, y, size, size); return; }
            var img = Node("face", parent).gameObject.AddComponent<RawImage>();
            img.texture = face;
            img.raycastTarget = false;
            At(img.rectTransform, x, y, size, size);
        }

        public static Texture2D Avatar(out string name)
        {
            name = null;
            try { name = SteamFriends.GetPersonaName(); } catch (System.Exception fail) { Plugin.WarnOnce("UI.Avatar", fail); }
            return Avatar(Net.Me, true);
        }

        // A player's steam picture with rounded corners, null until steam has it.
        public static Texture2D Avatar(ulong steamId, bool large)
        {
            try
            {
                var id = new CSteamID(steamId);
                int handle = large ? SteamFriends.GetLargeFriendAvatar(id) : SteamFriends.GetMediumFriendAvatar(id);
                if (handle == 0) SteamFriends.RequestUserInformation(id, false);
                if (handle <= 0) return null;
                uint w, h;
                if (!SteamUtils.GetImageSize(handle, out w, out h) || w == 0 || h == 0) return null;
                var buf = new byte[w * h * 4];
                if (!SteamUtils.GetImageRGBA(handle, buf, buf.Length)) return null;
                var flipped = new byte[buf.Length];
                int row = (int)w * 4;
                for (int y = 0; y < h; y++) Buffer.BlockCopy(buf, y * row, flipped, ((int)h - 1 - y) * row, row);
                float r = w * 0.18f;
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float cx = Mathf.Clamp(x + 0.5f, r, w - r), cy = Mathf.Clamp(y + 0.5f, r, h - r);
                        float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                        int i = (y * (int)w + x) * 4 + 3;
                        flipped[i] = (byte)(flipped[i] * Mathf.Clamp01(r - d + 0.5f));
                    }
                }
                var t = new Texture2D((int)w, (int)h, TextureFormat.RGBA32, false);
                t.LoadRawTextureData(flipped);
                t.Apply();
                Object.DontDestroyOnLoad(t);
                return t;
            }
            catch { return null; }
        }
    }
}
