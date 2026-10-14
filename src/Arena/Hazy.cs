// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using UnityEngine;

namespace Strafth
{
    // The hazy and dark cloud skies: drawn in code into a sky cube, soft clouds over a sea of haze.
    internal static class Hazy
    {
        private const int Size = 384;

        private static readonly Color Top = new Color(0.5f, 0.51f, 0.52f);

        private static readonly Color Hor = new Color(0.74f, 0.71f, 0.66f);

        private static readonly Color SunCol = new Color(1f, 0.96f, 0.88f);

        private static readonly Vector3 Sun = new Vector3(0f, 0.13f, 1f).normalized;

        private static bool dark;

        public static void Fill(Material m, bool darkClouds)
        {
            dark = darkClouds;
            Cube(m, Sky, Size);
        }

        public static void Cube(Material m, Func<Vector3, Color> sky, int size)
        {
            m.SetTexture("_FrontTex", Face((float u, float v) => new Vector3(u, v, 1f), sky, size));
            m.SetTexture("_BackTex", Face((float u, float v) => new Vector3(0f - u, v, -1f), sky, size));
            m.SetTexture("_LeftTex", Face((float u, float v) => new Vector3(1f, v, 0f - u), sky, size));
            m.SetTexture("_RightTex", Face((float u, float v) => new Vector3(-1f, v, u), sky, size));
            m.SetTexture("_UpTex", Face((float u, float v) => new Vector3(u, 1f, 0f - v), sky, size));
            m.SetTexture("_DownTex", Face((float u, float v) => new Vector3(u, -1f, v), sky, size));
        }

        private static Texture2D Face(Func<float, float, Vector3> dir, Func<Vector3, Color> sky, int size)
        {
            Color[] pixels = new Color[size * size];
            float step = 2f / (float)(size - 1);
            for (int i = 0; i < size; i++)
            {
                for (int j = 0; j < size; j++)
                {
                    pixels[i * size + j] = sky(dir((float)j * step - 1f, (float)i * step - 1f).normalized);
                }
            }
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.name = "AT_Sky";
            tex.SetPixels(pixels);
            tex.Apply();
            UnityEngine.Object.DontDestroyOnLoad(tex);
            return tex;
        }

        private static Color Sky(Vector3 d)
        {
            if (dark)
            {
                return Dark(d);
            }
            if (d.y >= 0f)
            {
                return Upper(d.x, d.y, d.z);
            }
            float sunDot = Mathf.Max(0f, d.x * Sun.x - d.y * Sun.y + d.z * Sun.z);
            Color cloud = Color.Lerp(new Color(0.66f, 0.64f, 0.61f), new Color(0.88f, 0.85f, 0.8f), 0.4f + 0.6f * sunDot * sunDot);
            Color horizon = Upper(d.x, 0f, d.z);
            return Sea(d, horizon, new Color(0.47f, 0.46f, 0.45f), cloud, horizon, 5f);
        }

        private static Color Upper(float x, float y, float z)
        {
            Color col = Color.Lerp(Hor, Top, Mathf.Sqrt(y));
            float sunDot = Mathf.Max(0f, x * Sun.x + y * Sun.y + z * Sun.z);
            float lift = Mathf.Max(y, 0.035f);
            float noise = Fbm(x / lift * 0.45f * 0.5f + 3.1f, z / lift * 0.45f * 0.5f - 1.7f, 6);
            col = Color.Lerp(col, new Color(0.5f, 0.54f, 0.59f), Sm(0.5f, 0.25f, noise) * 0.55f * Sm(0.05f, 0.4f, y));
            float cover = Sm(0.36f, 0.62f, noise);
            float rim = Sm(0.36f, 0.46f, noise) - Sm(0.5f, 0.62f, noise);
            float thick = Sm(0.6f, 0.9f, noise);
            float lit = 0.45f + 0.55f * sunDot * sunDot;
            Color cloud = Color.Lerp(new Color(0.62f, 0.6f, 0.58f), new Color(0.88f, 0.85f, 0.8f), lit);
            cloud = Color.Lerp(cloud, new Color(0.55f, 0.54f, 0.54f), thick * 0.45f * (1f - sunDot * sunDot * sunDot));
            cloud = Color.Lerp(cloud, new Color(0.92f, 0.89f, 0.84f), Mathf.Max(0f, rim) * 0.35f * lit);
            col = Color.Lerp(col, cloud, cover * 0.8f * Sm(0f, 0.1f, y));
            float band = (y - 0.03f) / 0.045f;
            if (band * band < 9f)
            {
                float haze = Mathf.Exp((0f - band) * band) * Sm(0.35f, 0.65f, Fbm(Mathf.Atan2(x, z) * 3f, y * 20f, 4));
                col = Color.Lerp(col, Color.Lerp(new Color(0.7f, 0.67f, 0.63f), new Color(0.9f, 0.86f, 0.8f), Mathf.Pow(sunDot, 6f)), haze * 0.5f);
            }
            float glow = Mathf.Pow(sunDot, 10f) * 0.3f + Mathf.Pow(sunDot, 80f) * 0.45f + Mathf.Pow(sunDot, 600f) * 0.4f;
            col = Color.Lerp(col, SunCol, Mathf.Min(1f, glow));
            col.a = 1f;
            return col;
        }

        private static Color Dark(Vector3 d)
        {
            float shade = ((!(d.y < 0f)) ? DarkCloud(d.x, d.y, d.z) : (0.31f + (DarkCloud(d.x, 0f - d.y, d.z) * 0.78f - 0.31f) * Sm(0f, 0.3f, 0f - d.y)));
            return new Color(shade, shade, shade, 1f);
        }

        private static float DarkCloud(float x, float y, float z)
        {
            float lift = Mathf.Max(y, 0.03f);
            float u = x / lift * 0.7f;
            float v = z / lift * 0.7f;
            float broad = Fbm(u * 0.6f + 5.3f, v * 0.25f - 2.1f, 6);
            float fine = Fbm(u * 1.7f - 1.1f, v * 0.9f + 4.4f, 5);
            float shade = 0.3f + 0.24f * (broad - 0.5f) * 2.2f + 0.09f * (fine - 0.5f) * 2f + 0.05f * (1f - y);
            shade = 0.31f + (shade - 0.31f) * Sm(0f, 0.15f, y);
            return Mathf.Clamp(shade, 0.1f, 0.6f);
        }

        public static Color Sea(Vector3 d, Color nearTop, Color deep, Color cloud, Color haze, float seed)
        {
            float depth = Mathf.Max(0f - d.y, 0.03f);
            float u = d.x / depth * 0.9f;
            float v = d.z / depth * 0.9f;
            float noise = Fbm(u * 0.5f + 11.3f + seed, v * 0.5f - 7.7f, 6);
            float cover = Sm(0.36f, 0.7f, noise);
            float t = Sm(0.62f, 0.9f, noise);
            Color col = Color.Lerp(nearTop, deep, Mathf.Pow(0f - d.y, 0.55f));
            Color cloudCol = Color.Lerp(cloud, cloud * 0.88f, t);
            col = Color.Lerp(col, cloudCol, cover * 0.65f * Sm(0.06f, 0.5f, 0f - d.y));
            col = Color.Lerp(haze, col, Sm(0f, 0.3f, 0f - d.y));
            col.a = 1f;
            return col;
        }

        private static float Sm(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private static float H(int x, int y)
        {
            int h = x * 374761393 + y * 668265263 + 1013904223;
            uint m = ((uint)h ^ ((uint)h >> 13)) * 1274126177;
            return (float)((m ^ (m >> 16)) & 0xFFFFu) / 65535f;
        }

        private static float Vn(float x, float y)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - (float)ix;
            float fy = y - (float)iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float c00 = H(ix, iy);
            float c10 = H(ix + 1, iy);
            float c01 = H(ix, iy + 1);
            float c11 = H(ix + 1, iy + 1);
            float bottom = c00 + (c10 - c00) * fx;
            float top = c01 + (c11 - c01) * fx;
            return bottom + (top - bottom) * fy;
        }

        private static float Fbm(float x, float y, int octaves)
        {
            float sum = 0f;
            float amp = 0.5f;
            float freq = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Vn(x * freq + (float)i * 17.3f, y * freq - (float)i * 9.1f) * amp;
                amp *= 0.5f;
                freq *= 2.03f;
            }
            return sum;
        }
    }
}
