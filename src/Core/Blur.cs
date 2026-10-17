// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Strafth
{
    // A soft blur of the game behind the see-through panels (the scoreboards, the hud boxes, the menu in a match).
    // The game camera's picture is copied each frame, halved to a quarter (each halving averages 2x2 pixels), then
    // blurred properly: a Gaussian across and then down, twice, drawn with the game's own UI shader. A picture that
    // soft stays smooth however much it's stretched back up. Each panel shows it behind itself, cut to its rounded
    // shape. Only runs while a panel is on screen.
    internal static class Blur
    {
        public static RenderTexture Result;
        private static int wantedFrame = -10;
        private static Grabber grabber;
        private static Material mat;

        // A panel on screen asks for the blur this frame.
        public static void Want()
        {
            // every panel asks each frame: the camera is checked once
            if (wantedFrame == Time.frameCount) return;
            wantedFrame = Time.frameCount;
            EnsureGrabber();
        }

        // Only in a match: the main menu, the lobby and the game's pause menu are drawn flat over the cameras, so no
        // camera picture has them. The STRAFTH menu is solid there instead.
        public static bool Usable { get { return Result != null && !Game.InMainMenu; } }

        public static bool Wanted { get { return Time.frameCount - wantedFrame <= 2; } }

        private static void EnsureGrabber()
        {
            Camera cam = null;
            var p = Game.LocalPlayer;
            if (p != null) cam = p.playerCamera;
            // no player of our own (watching after dying): the last camera drawn to the screen
            if (cam == null || !cam.isActiveAndEnabled) cam = TopCamera();
            if (Game.InMainMenu) { if (grabber != null) grabber.enabled = false; return; }
            if (cam == null) return;
            if (grabber != null && grabber.gameObject == cam.gameObject) { if (!grabber.enabled) grabber.enabled = true; return; }
            if (grabber != null) Object.Destroy(grabber);
            grabber = cam.GetComponent<Grabber>();
            if (grabber == null) grabber = cam.gameObject.AddComponent<Grabber>();
            grabber.enabled = true;
        }

        private static Camera[] cams = new Camera[16];
        private static Camera TopCamera()
        {
            if (cams.Length < Camera.allCamerasCount) cams = new Camera[Camera.allCamerasCount + 8];
            int n = Camera.GetAllCameras(cams);
            Camera top = null;
            for (int i = 0; i < n; i++)
            {
                var c = cams[i];
                if (c == null || !c.isActiveAndEnabled || c.targetTexture != null) continue;
                if (top == null || c.depth > top.depth) top = c;
            }
            System.Array.Clear(cams, 0, n);
            return top != null ? top : Camera.main;
        }

        // Behind one panel: the blurred picture, cut to the panel's shape, kept on the panel's spot. Strength under 1
        // lets the sharp game show through the blur that much, so it looks less blurred.
        public static void Behind(Image panel, float strength = 1f)
        {
            if (panel == null) return;
            var holder = UI.Node("blur", panel.transform.parent);
            holder.SetSiblingIndex(panel.transform.GetSiblingIndex());
            var shape = holder.gameObject.AddComponent<Image>();
            shape.sprite = panel.sprite;
            shape.type = Image.Type.Sliced;
            shape.color = Color.white;
            shape.raycastTarget = false;
            holder.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var pic = UI.Node("picture", holder).gameObject.AddComponent<RawImage>();
            pic.raycastTarget = false;
            pic.color = new Color(1f, 1f, 1f, Mathf.Clamp01(strength));
            UI.Fill(pic.rectTransform);
            var f = holder.gameObject.AddComponent<Follower>();
            f.Panel = panel;
            f.Pic = pic;
        }

        private sealed class Follower : MonoBehaviour
        {
            public Image Panel;
            public RawImage Pic;
            private readonly Vector3[] corners = new Vector3[4];

            private void LateUpdate()
            {
                if (Panel == null) { Destroy(gameObject); return; }
                bool on = Panel.isActiveAndEnabled;
                if (on) Want();
                bool show = on && Usable;
                if (Pic.enabled != show) Pic.enabled = show;
                if (!show) return;
                var me = (RectTransform)transform;
                var pr = Panel.rectTransform;
                // only when the panel moved or changed size: setting them marks the canvas for a rebuild
                if (me.anchorMin != pr.anchorMin) me.anchorMin = pr.anchorMin;
                if (me.anchorMax != pr.anchorMax) me.anchorMax = pr.anchorMax;
                if (me.pivot != pr.pivot) me.pivot = pr.pivot;
                if (me.anchoredPosition != pr.anchoredPosition) me.anchoredPosition = pr.anchoredPosition;
                if (me.sizeDelta != pr.sizeDelta) me.sizeDelta = pr.sizeDelta;
                if (me.localScale != pr.localScale) me.localScale = pr.localScale;
                if (Pic.texture != Result) Pic.texture = Result;
                // overlay canvases are in screen pixels: the part of the picture right behind the panel
                me.GetWorldCorners(corners);
                float w = Mathf.Max(1f, Screen.width), h = Mathf.Max(1f, Screen.height);
                var uv = new Rect(corners[0].x / w, corners[0].y / h, (corners[2].x - corners[0].x) / w, (corners[2].y - corners[0].y) / h);
                if (Pic.uvRect != uv) Pic.uvRect = uv;
            }
        }

        // A 9 tap Gaussian (sigma about 2 pixels) in 5 smooth samples: the middle, then two either side at in-between
        // spots that blend two pixels each. Drawn one over the other, each at the share of the total it adds.
        private static readonly float[] TapAt = { 0f, 1.3846f, -1.3846f, 3.2308f, -3.2308f };
        private static readonly float[] TapAlpha = MakeAlphas(new[] { 0.2270f, 0.3162f, 0.3162f, 0.0703f, 0.0703f });
        private static float[] MakeAlphas(float[] weights)
        {
            var a = new float[weights.Length];
            float sum = 0f;
            for (int i = 0; i < weights.Length; i++) { sum += weights[i]; a[i] = weights[i] / sum; }
            return a;
        }

        private static bool Ready()
        {
            if (mat != null) return true;
            var sh = Shader.Find("UI/Default");
            if (sh == null) return false;
            mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            // colour only: the picture's alpha stays the solid copy underneath
            if (mat.HasProperty("_ColorMask")) mat.SetFloat("_ColorMask", 14f);
            return true;
        }

        // One direction of the Gaussian, from src into dst (the same size).
        private static void Pass(RenderTexture src, RenderTexture dst, bool across)
        {
            Graphics.Blit(src, dst);
            if (!Ready()) return;
            var prev = RenderTexture.active;
            RenderTexture.active = dst;
            mat.mainTexture = src;
            GL.PushMatrix();
            GL.LoadOrtho();
            mat.SetPass(0);
            float px = 1f / src.width, py = 1f / src.height;
            GL.Begin(GL.QUADS);
            for (int i = 1; i < TapAt.Length; i++)
            {
                float du = across ? TapAt[i] * px : 0f, dv = across ? 0f : TapAt[i] * py;
                GL.Color(new Color(1f, 1f, 1f, TapAlpha[i]));
                GL.TexCoord2(du, dv); GL.Vertex3(0f, 0f, 0f);
                GL.TexCoord2(du, 1f + dv); GL.Vertex3(0f, 1f, 0f);
                GL.TexCoord2(1f + du, 1f + dv); GL.Vertex3(1f, 1f, 0f);
                GL.TexCoord2(1f + du, dv); GL.Vertex3(1f, 0f, 0f);
            }
            GL.End();
            GL.PopMatrix();
            RenderTexture.active = prev;
        }

        // On the game camera: passes its picture on untouched, and makes the blurred copy while a panel wants one.
        private sealed class Grabber : MonoBehaviour
        {
            // nothing on screen wants it for a while: off, so the camera draws straight to the screen again
            private void Update() { if (Time.frameCount - wantedFrame > 30) enabled = false; }

            private void OnRenderImage(RenderTexture src, RenderTexture dst)
            {
                Graphics.Blit(src, dst);
                if (!Wanted || src == null || Game.InMainMenu) return;
                Process(src);
            }
        }

        // The picture, halved to a quarter and blurred, into Result.
        private static void Process(Texture src)
        {
            // a quarter of the screen: a light blur, the game still reads through it
            int w = Mathf.Max(8, src.width / 4), h = Mathf.Max(8, src.height / 4);
            if (Result == null || Result.width != w || Result.height != h)
            {
                if (Result != null) { Result.Release(); Object.Destroy(Result); }
                Result = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "ST_Blur" };
                Object.DontDestroyOnLoad(Result);
            }
            var a = RenderTexture.GetTemporary(Mathf.Max(8, src.width / 2), Mathf.Max(8, src.height / 2), 0, RenderTextureFormat.ARGB32);
            var t = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var oldFilter = src.filterMode;
            src.filterMode = a.filterMode = t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            Graphics.Blit(src, a);
            Graphics.Blit(a, Result);
            src.filterMode = oldFilter;
            // across, down, and once more: soft enough to stretch over the panel without any blocks
            Pass(Result, t, true);
            Pass(t, Result, false);
            Pass(Result, t, true);
            Pass(t, Result, false);
            RenderTexture.ReleaseTemporary(a);
            RenderTexture.ReleaseTemporary(t);
        }
    }
}
