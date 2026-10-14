// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Strafth
{
    // A fixed set of textures drawn in code, so the arena looks the same for everyone on every map.
    internal static class Looks
    {
        internal sealed class Entry
        {
            public string Name;
            public Func<Texture2D> Build;
            public Texture2D Source; // readable, built the first time it's used
        }

        public static readonly List<Entry> List = new List<Entry>();
        private static Shader shader;
        private static bool loggedShader;
        private const int N = 256;

        public static void Init()
        {
            Add("Solid", () => Fill((int x, int y) => Color.white));
            Add("Grid Dark", () => Grid(new Color(0.16f, 0.17f, 0.19f), new Color(0.27f, 0.29f, 0.33f), new Color(0.36f, 0.39f, 0.44f)));
            Add("Grid Light", () => Grid(new Color(0.58f, 0.6f, 0.63f), new Color(0.47f, 0.49f, 0.53f), new Color(0.38f, 0.4f, 0.44f)));
            Add("Grid Green", () => Grid(new Color(0.08f, 0.09f, 0.06f), new Color(0.2f, 0.3f, 0.2f), new Color(0.42f, 0.6f, 0.43f)));
            Add("Concrete", () => Fill((int x, int y) => Shade(new Color(0.56f, 0.55f, 0.52f), 0.16f * Fbm(x, y, 8, 5, 1) + 0.06f * Hash(x * 7 + 3, y * 13 + 1))));
            Add("Dark Concrete", () => Fill((int x, int y) => Shade(new Color(0.24f, 0.24f, 0.25f), 0.14f * Fbm(x, y, 8, 5, 2) + 0.05f * Hash(x * 5 + 9, y * 11 + 4))));
            Add("Sand", () => Fill((int x, int y) => Shade(new Color(0.76f, 0.66f, 0.48f), 0.1f * Fbm(x, y, 4, 4, 3) + 0.08f * Hash(x * 3 + 5, y * 17 + 2))));
            Add("Tiles", () => Tiles());
            Add("Bricks", () => Bricks());
            Add("Planks", () => Planks());
            Add("Metal", () => Metal());
            Add("Marble Tiles", () => MarbleTiles());
            Add("Checker", () => Fill((int x, int y) => ((x / 128 + y / 128) % 2 != 0) ? new Color(0.42f, 0.43f, 0.46f) : new Color(0.3f, 0.31f, 0.33f)));
        }

        private static void Add(string name, Func<Texture2D> build) { List.Add(new Entry { Name = name, Build = build }); }

        public static int IndexOf(string name)
        {
            for (int i = 0; i < List.Count; i++) if (List[i].Name == name) return i;
            return -1;
        }

        // ---- tileable noise
        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f - 0.5f;
            }
        }

        private static float Value(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int ax = ((x0 % period) + period) % period, bx = (ax + 1) % period;
            int ay = ((y0 % period) + period) % period, by = (ay + 1) % period;
            float v00 = Hash(ax + seed * 101, ay), v10 = Hash(bx + seed * 101, ay), v01 = Hash(ax + seed * 101, by), v11 = Hash(bx + seed * 101, by);
            return Mathf.Lerp(Mathf.Lerp(v00, v10, fx), Mathf.Lerp(v01, v11, fx), fy);
        }

        // Fractal noise that tiles across the texture edges.
        private static float Fbm(int px, int py, int basePeriod, int octaves, int seed)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            int period = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += Value(px * period / (float)N, py * period / (float)N, period, seed + o) * amp;
                norm += amp;
                amp *= 0.5f;
                period *= 2;
            }
            return sum / norm * 2f;
        }

        private static Color Shade(Color c, float k) { return new Color(Mathf.Clamp01(c.r + k), Mathf.Clamp01(c.g + k), Mathf.Clamp01(c.b + k)); }

        private static Texture2D Fill(Func<int, int, Color> f)
        {
            var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) px[y * N + x] = f(x, y);
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "AT_Tex", wrapMode = TextureWrapMode.Repeat };
            t.SetPixels(px);
            t.Apply(true);
            Object.DontDestroyOnLoad(t);
            return t;
        }

        private static Texture2D Grid(Color baseColor, Color minor, Color major)
        {
            return Fill((x, y) => (x < 3 || y < 3) ? major : ((x % 64) < 2 || (y % 64) < 2) ? minor : baseColor);
        }

        private static Texture2D Tiles()
        {
            const int cell = N / 4;
            return Fill((x, y) =>
            {
                int cx = x / cell, cy = y / cell, lx = x % cell, ly = y % cell;
                if (lx < 3 || ly < 3) return new Color(0.33f, 0.33f, 0.32f);
                var c = Shade(new Color(0.7f, 0.69f, 0.66f), 0.06f * Hash(cx + 17, cy + 31) * 2f);
                return Shade(c, 0.04f * Fbm(x, y, 16, 3, 7));
            });
        }

        private static Texture2D Bricks()
        {
            const int bw = N / 4, bh = N / 8;
            return Fill((x, y) =>
            {
                int row = y / bh;
                int sx = x + (row % 2 == 0 ? 0 : bw / 2);
                int col = (sx / bw) % 4;
                int lx = sx % bw, ly = y % bh;
                if (lx < 3 || ly < 3) return new Color(0.55f, 0.53f, 0.5f);
                var c = Shade(new Color(0.55f, 0.3f, 0.24f), 0.07f * Hash(col + 3, row + 11) * 2f);
                return Shade(c, 0.06f * Fbm(x, y, 16, 3, 9));
            });
        }

        private static Texture2D Planks()
        {
            const int pw = N / 4;
            return Fill((x, y) =>
            {
                int plank = x / pw, lx = x % pw;
                if (lx < 2) return new Color(0.2f, 0.13f, 0.08f);
                float grain = Value(x * 8f / N + plank * 3.1f, y * 64f / N, 64, 13) * 0.5f + Value(x * 32f / N, y * 4f / N, 4, 14) * 0.4f;
                var c = Shade(new Color(0.5f, 0.34f, 0.2f), 0.06f * Hash(plank + 5, 1) * 2f);
                return Shade(c, grain * 0.18f);
            });
        }

        private static Texture2D Metal()
        {
            const int panel = N / 2;
            return Fill((x, y) =>
            {
                int lx = x % panel, ly = y % panel;
                if (lx < 2 || ly < 2) return new Color(0.2f, 0.21f, 0.22f);
                int rx = lx - 10, ry = ly - 10, rx2 = panel - lx - 10, ry2 = panel - ly - 10;
                foreach (var d in new[] { rx * rx + ry * ry, rx2 * rx2 + ry * ry, rx * rx + ry2 * ry2, rx2 * rx2 + ry2 * ry2 })
                    if (d < 16) return new Color(0.62f, 0.63f, 0.65f);
                float brushed = Value(x * 2f / N, y * 128f / N, 128, 21) * 0.08f;
                return Shade(new Color(0.45f, 0.46f, 0.48f), brushed + 0.03f * Fbm(x, y, 4, 3, 22));
            });
        }

        private static Shader Plain()
        {
            if (shader != null) return shader;
            foreach (var n in new[] { "Standard", "Legacy Shaders/Diffuse", "Unlit/Texture" })
            {
                var sh = Shader.Find(n);
                if (sh != null && sh.isSupported) { shader = sh; break; }
            }
            if (!loggedShader) { loggedShader = true; Plugin.Log.LogInfo("Arena shader: " + (shader != null ? shader.name : "none")); }
            return shader;
        }

        // Applies saturation, color and brightness to a copy of the texture.
        private static Texture2D Bake(Texture2D src, float bright, float sat, Color tint)
        {
            var px = src.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                float r = px[i].r / 255f, g = px[i].g / 255f, b = px[i].b / 255f;
                float lum = 0.299f * r + 0.587f * g + 0.114f * b;
                r = (lum + (r - lum) * sat) * tint.r;
                g = (lum + (g - lum) * sat) * tint.g;
                b = (lum + (b - lum) * sat) * tint.b;
                px[i] = new Color32((byte)(Mathf.Clamp01(r * bright) * 255f), (byte)(Mathf.Clamp01(g * bright) * 255f), (byte)(Mathf.Clamp01(b * bright) * 255f), 255);
            }
            var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true) { name = "AT_Baked" };
            t.SetPixels32(px);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
            t.Apply(true, true);
            return t;
        }

        public static Material Make(Surface sf)
        {
            int i = IndexOf(sf.Texture.Value);
            if (i < 0) i = IndexOf(sf.Fallback);
            if (i < 0) i = 0;
            var e = List[i];
            if (e.Source == null) e.Source = e.Build();
            var tex = Bake(e.Source, sf.Brightness.Value, sf.Saturation.Value, sf.Tint);
            var sh = Plain();
            var m = sh != null ? new Material(sh) : new Material(Shader.Find("Sprites/Default"));
            m.name = "AT_" + e.Name;
            m.mainTexture = tex;
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.05f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            float k = 1f / Mathf.Max(0.25f, sf.Scale.Value);
            m.mainTextureScale = new Vector2(k, k);
            return m;
        }

        public static void Free(Material m)
        {
            if (m == null) return;
            var t = m.mainTexture;
            Object.Destroy(m);
            if (t != null && t.name == "AT_Baked") Object.Destroy(t);
        }


        private static Texture2D MarbleTiles()
        {
            return Fill(delegate(int x, int y)
            {
                int num = x % 128;
                int num2 = y % 128;
                int num3 = x / 128 * 2 + y / 128;
                if (num == 0 || num2 == 0)
                {
                    return Grey(0.8f);
                }
                float num4 = 0.935f + 0.025f * Hash(num3 * 7 + 1, 3) - 0.035f * Mathf.Max(0f, Fbm(x, y, 4, 5, 50 + num3));
                float f = (Hash(num3 * 13 + 5, 9) + 0.5f) * MathF.PI;
                float num5 = Mathf.Cos(f);
                float num6 = Mathf.Sin(f);
                float num7 = Mathf.Abs(Mathf.Sin(((float)num * num5 + (float)num2 * num6) / 128f * MathF.PI * 2f * (1.5f + Hash(num3, 4)) + 3f * Fbm(x, y, 4, 5, 60 + num3)));
                float num8 = Mathf.Abs(Mathf.Sin(((float)num * num6 - (float)num2 * num5) / 128f * MathF.PI * 3f + 2.5f * Fbm(x, y, 8, 4, 70 + num3)));
                int px = ((int)(((float)num * num5 + (float)num2 * num6) * 0.5f) % 256 + 256) % 256;
                int py = ((int)(((float)num * num6 - (float)num2 * num5) * 5f) % 256 + 256) % 256;
                float num9 = ((Hash(num3, 11) > -0.1f) ? (Mathf.Max(0f, Fbm(px, py, 8, 4, 80 + num3)) * 0.07f) : 0f);
                num4 -= Mathf.Pow(1f - num7, 40f) * 0.16f + Mathf.Pow(1f - num8, 80f) * 0.1f + num9;
                if (num == 1 || num2 == 1)
                {
                    num4 -= 0.03f;
                }
                return Grey(num4);
            });
        }


        private static Color Grey(float v)
        {
            v = Mathf.Clamp01(v);
            return new Color(v, v, Mathf.Clamp01(v + 0.008f));
        }


        public static Material Solid(Color c)
        {
            Shader shader = Plain();
            Material material = ((shader != null) ? new Material(shader) : new Material(Shader.Find("Sprites/Default")));
            material.name = "AT_Solid";
            material.color = c;
            if (material.HasProperty("_Glossiness"))
            {
                material.SetFloat("_Glossiness", 0.15f);
            }
            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", 0f);
            }
            return material;
        }
    }
}
