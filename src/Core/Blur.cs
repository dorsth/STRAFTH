// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Strafth
{
    // A soft blur of the game behind the see-through panels (the scoreboards, the hud boxes, the menu).
    // The game camera's picture is copied each frame, halved to a quarter (each halving averages 2x2 pixels), then
    // blurred properly: a Gaussian across and then down, twice, drawn with the game's own UI shader. A picture that
    // soft stays smooth however much it's stretched back up. Each panel shows it behind itself, cut to its rounded
    // shape. Only runs while a panel is on screen.
    internal static class Blur
    {
        // the game camera's picture blurred (hud panels in a match), and the whole finished screen blurred (the menu,
        // anywhere: home screen, lobby, pause menu, match)
        public static RenderTexture Result, ScreenResult;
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
        public static void Behind(Image panel, float strength = 1f, float lift = 0f)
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
            // dark text: the blurred game under it is lightened a little, so the text still reads over a dark scene
            // (a lobby, the home screen) and the menu keeps its colors over a light one
            if (lift > 0f)
            {
                var l = UI.Node("lift", holder).gameObject.AddComponent<Image>();
                l.color = new Color(1f, 1f, 1f, lift);
                l.raycastTarget = false;
                UI.Fill(l.rectTransform);
                f.Lift = l;
            }
        }

        private sealed class Follower : MonoBehaviour
        {
            public Image Panel;
            public RawImage Pic;
            public Image Lift;
            private readonly Vector3[] corners = new Vector3[4];
            private Camera cam;
            private bool checkedCam;

            private void LateUpdate()
            {
                if (Panel == null) { Destroy(gameObject); return; }
                bool on = Panel.isActiveAndEnabled;
                // on the menu (drawn by its own camera after the whole screen is copied) or on a hud panel
                if (cam == null && !checkedCam) { checkedCam = true; var c = Panel.canvas != null ? Panel.canvas.rootCanvas : null; if (c != null && c.renderMode != RenderMode.ScreenSpaceOverlay) cam = c.worldCamera; }
                var src = cam != null ? ScreenResult : Result;
                if (on && cam == null) Want();
                bool show = on && src != null && (cam != null || Usable);
                if (Pic.enabled != show) Pic.enabled = show;
                if (Lift != null && Lift.enabled != on) Lift.enabled = on;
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
                if (Pic.texture != src) Pic.texture = src;
                // the part of the picture right behind the panel, in screen pixels
                me.GetWorldCorners(corners);
                Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]), b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
                float w = Mathf.Max(1f, Screen.width), h = Mathf.Max(1f, Screen.height);
                var uv = new Rect(a.x / w, a.y / h, (b.x - a.x) / w, (b.y - a.y) / h);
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
                Process(src, ref Result, false);
            }
        }

        // The picture, halved to a quarter and blurred, into dst. flip: the picture is upside down (a copy of the
        // screen on DirectX).
        private static void Process(Texture src, ref RenderTexture dst, bool flip, int rounds = 2)
        {
            // a quarter of the screen, blurred across and down `rounds` times: 2 for the hud panels (light, the game
            // still reads through), 4 for the menu (frosted, smooth even over the home screen's sharp edges and text)
            int w = Mathf.Max(8, src.width / 4), h = Mathf.Max(8, src.height / 4);
            if (dst == null || dst.width != w || dst.height != h)
            {
                if (dst != null) { dst.Release(); Object.Destroy(dst); }
                dst = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "ST_Blur" };
                Object.DontDestroyOnLoad(dst);
            }
            var a = RenderTexture.GetTemporary(Mathf.Max(8, src.width / 2), Mathf.Max(8, src.height / 2), 0, RenderTextureFormat.ARGB32);
            var t = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var oldFilter = src.filterMode;
            src.filterMode = a.filterMode = t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            if (flip) Graphics.Blit(src, a, new Vector2(1f, -1f), new Vector2(0f, 1f));
            else Graphics.Blit(src, a);
            if (rounds > 2)
            {
                // the menu: down to a sixteenth and back up a step at a time first, so fine bright detail (text,
                // grilles, thin edges, all over the home screen) is spread out before the Gaussian rounds
                var e8 = RenderTexture.GetTemporary(Mathf.Max(8, w / 2), Mathf.Max(8, h / 2), 0, RenderTextureFormat.ARGB32);
                var e16 = RenderTexture.GetTemporary(Mathf.Max(8, w / 4), Mathf.Max(8, h / 4), 0, RenderTextureFormat.ARGB32);
                e8.filterMode = e16.filterMode = FilterMode.Bilinear;
                Graphics.Blit(a, dst);
                Graphics.Blit(dst, e8);
                Graphics.Blit(e8, e16);
                Graphics.Blit(e16, e8);
                Graphics.Blit(e8, dst);
                RenderTexture.ReleaseTemporary(e8);
                RenderTexture.ReleaseTemporary(e16);
            }
            else Graphics.Blit(a, dst);
            src.filterMode = oldFilter;
                        for (int i = 0; i < rounds; i++)
            {
                Pass(dst, t, true);
                Pass(t, dst, false);
            }
            RenderTexture.ReleaseTemporary(a);
            RenderTexture.ReleaseTemporary(t);
        }

        // ---- the menu: drawn by its own camera at the very end of each frame, after a copy of the finished screen
        // is blurred for it. So the blur is live everywhere (the home screen, a lobby, the game's pause menu and
        // settings are drawn flat over the cameras, a camera's picture never has them) and never has the menu in it.

        // a layer none of the game's cameras draw (its cameras use the others), for the menu and nothing else
        public const int MenuLayer = 31;

        private static ScreenGlass screenGlass;
        private static Material over, alphaOnly;

        // lays the menu's picture over the screen by its see-through-ness
        private static Material Over()
        {
            if (over == null) over = new Material(Shader.Find("UI/Default")) { hideFlags = HideFlags.HideAndDontSave };
            return over;
        }

        // For the last thing on the menu window: it makes the window fully solid in the menu's picture (only the
        // see-through-ness, not the color), so the screen under it doesn't show through when it's laid over.
        public static Material AlphaOnly()
        {
            if (alphaOnly == null)
            {
                alphaOnly = new Material(Shader.Find("UI/Default")) { hideFlags = HideFlags.HideAndDontSave };
                if (alphaOnly.HasProperty("_ColorMask")) alphaOnly.SetFloat("_ColorMask", 1f);
            }
            return alphaOnly;
        }

        // The camera a menu canvas goes on (made once).
        public static Camera MenuCamera()
        {
            if (screenGlass == null)
            {
                var go = new GameObject("ST_MenuCamera");
                Object.DontDestroyOnLoad(go);
                // on its own layer, so nothing of the world is in its picture. Close to the middle of the world: far out
                // (it used to be 50 km away) a float can't place the menu to a whole pixel, and the text wobbled when it moved
                go.transform.position = new Vector3(0f, -6000f, 0f);
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                // it draws into its own see-through picture, laid over the screen after
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                // only the menu's own layer: the game's interface is in the blurred copy already, never drawn again
                cam.cullingMask = 1 << MenuLayer;
                cam.orthographic = true;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 20f;
                cam.depth = 1000f;
                cam.useOcclusionCulling = false;
                cam.allowHDR = false;
                cam.allowMSAA = false;
                screenGlass = go.AddComponent<ScreenGlass>();
                screenGlass.Cam = cam;
            }
            return screenGlass.Cam;
        }

        // the canvas the camera draws: set while the menu is up, null when it closes
        public static void DrawMenu(Canvas c)
        {
            MenuCamera();
            screenGlass.Menu = c;
            screenGlass.enabled = c != null;
            // started here, not when it's switched on: the first time it's switched on there's no menu yet
            if (c != null) screenGlass.Run();
        }


        private sealed class ScreenGlass : MonoBehaviour
        {
            public Camera Cam;
            public Canvas Menu;
            private RenderTexture grab, menu;
            private readonly WaitForEndOfFrame endOfFrame = new WaitForEndOfFrame();
            private bool running;

            public void Run() { if (!running) StartCoroutine(Loop()); }

            private System.Collections.IEnumerator Loop()
            {
                running = true;
                yield return null;
                while (enabled && Menu != null)
                {
                    yield return endOfFrame;
                    if (Menu == null || !Menu.isActiveAndEnabled) continue;
                    try
                    {
                        int w = Screen.width, h = Screen.height;
                        if (grab == null || grab.width != w || grab.height != h)
                        {
                            if (grab != null) { grab.Release(); Destroy(grab); }
                            grab = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { name = "ST_ScreenCopy" };
                            DontDestroyOnLoad(grab);
                        }
                        ScreenCapture.CaptureScreenshotIntoRenderTexture(grab);
                        Process(grab, ref ScreenResult, SystemInfo.graphicsUVStartsAtTop, 5);
                        // the menu into its own picture (a camera drawing to the screen would have the game draw its
                        // flat interface again on top of it), then that laid over the finished frame
                        if (menu == null || menu.width != w || menu.height != h)
                        {
                            if (menu != null) { Cam.targetTexture = null; menu.Release(); Destroy(menu); }
                            menu = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "ST_MenuPicture" };
                            DontDestroyOnLoad(menu);
                        }
                        if (Cam.targetTexture != menu) Cam.targetTexture = menu;
                        Cam.Render();
                        Graphics.Blit(menu, (RenderTexture)null, Over());
                    }
                    catch (System.Exception e) { Plugin.Log.LogWarning("Menu blur: " + e.Message); }
                }
                running = false;
            }

        }
    }
}
