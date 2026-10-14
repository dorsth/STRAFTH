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
            Color[] array = new Color[size * size];
            float num = 2f / (float)(size - 1);
            for (int i = 0; i < size; i++)
            {
                for (int j = 0; j < size; j++)
                {
                    array[i * size + j] = sky(dir((float)j * num - 1f, (float)i * num - 1f).normalized);
                }
            }
            Texture2D texture2D = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            texture2D.wrapMode = TextureWrapMode.Clamp;
            texture2D.filterMode = FilterMode.Bilinear;
            texture2D.name = "AT_Sky";
            texture2D.SetPixels(array);
            texture2D.Apply();
            UnityEngine.Object.DontDestroyOnLoad(texture2D);
            return texture2D;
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
            float num = Mathf.Max(0f, d.x * Sun.x - d.y * Sun.y + d.z * Sun.z);
            Color cloud = Color.Lerp(new Color(0.66f, 0.64f, 0.61f), new Color(0.88f, 0.85f, 0.8f), 0.4f + 0.6f * num * num);
            Color color = Upper(d.x, 0f, d.z);
            return Sea(d, color, new Color(0.47f, 0.46f, 0.45f), cloud, color, 5f);
        }

        private static Color Upper(float x, float y, float z)
        {
            Color a = Color.Lerp(Hor, Top, Mathf.Sqrt(y));
            float num = Mathf.Max(0f, x * Sun.x + y * Sun.y + z * Sun.z);
            float num2 = Mathf.Max(y, 0.035f);
            float x2 = Fbm(x / num2 * 0.45f * 0.5f + 3.1f, z / num2 * 0.45f * 0.5f - 1.7f, 6);
            a = Color.Lerp(a, new Color(0.5f, 0.54f, 0.59f), Sm(0.5f, 0.25f, x2) * 0.55f * Sm(0.05f, 0.4f, y));
            float num3 = Sm(0.36f, 0.62f, x2);
            float b = Sm(0.36f, 0.46f, x2) - Sm(0.5f, 0.62f, x2);
            float num4 = Sm(0.6f, 0.9f, x2);
            float num5 = 0.45f + 0.55f * num * num;
            Color a2 = Color.Lerp(new Color(0.62f, 0.6f, 0.58f), new Color(0.88f, 0.85f, 0.8f), num5);
            a2 = Color.Lerp(a2, new Color(0.55f, 0.54f, 0.54f), num4 * 0.45f * (1f - num * num * num));
            a2 = Color.Lerp(a2, new Color(0.92f, 0.89f, 0.84f), Mathf.Max(0f, b) * 0.35f * num5);
            a = Color.Lerp(a, a2, num3 * 0.8f * Sm(0f, 0.1f, y));
            float num6 = (y - 0.03f) / 0.045f;
            if (num6 * num6 < 9f)
            {
                float num7 = Mathf.Exp((0f - num6) * num6) * Sm(0.35f, 0.65f, Fbm(Mathf.Atan2(x, z) * 3f, y * 20f, 4));
                a = Color.Lerp(a, Color.Lerp(new Color(0.7f, 0.67f, 0.63f), new Color(0.9f, 0.86f, 0.8f), Mathf.Pow(num, 6f)), num7 * 0.5f);
            }
            float b2 = Mathf.Pow(num, 10f) * 0.3f + Mathf.Pow(num, 80f) * 0.45f + Mathf.Pow(num, 600f) * 0.4f;
            a = Color.Lerp(a, SunCol, Mathf.Min(1f, b2));
            a.a = 1f;
            return a;
        }

        private static Color Dark(Vector3 d)
        {
            float num = ((!(d.y < 0f)) ? DarkCloud(d.x, d.y, d.z) : (0.31f + (DarkCloud(d.x, 0f - d.y, d.z) * 0.78f - 0.31f) * Sm(0f, 0.3f, 0f - d.y)));
            return new Color(num, num, num, 1f);
        }

        private static float DarkCloud(float x, float y, float z)
        {
            float num = Mathf.Max(y, 0.03f);
            float num2 = x / num * 0.7f;
            float num3 = z / num * 0.7f;
            float num4 = Fbm(num2 * 0.6f + 5.3f, num3 * 0.25f - 2.1f, 6);
            float num5 = Fbm(num2 * 1.7f - 1.1f, num3 * 0.9f + 4.4f, 5);
            float num6 = 0.3f + 0.24f * (num4 - 0.5f) * 2.2f + 0.09f * (num5 - 0.5f) * 2f + 0.05f * (1f - y);
            num6 = 0.31f + (num6 - 0.31f) * Sm(0f, 0.15f, y);
            return Mathf.Clamp(num6, 0.1f, 0.6f);
        }

        public static Color Sea(Vector3 d, Color nearTop, Color deep, Color cloud, Color haze, float seed)
        {
            float num = Mathf.Max(0f - d.y, 0.03f);
            float num2 = d.x / num * 0.9f;
            float num3 = d.z / num * 0.9f;
            float x = Fbm(num2 * 0.5f + 11.3f + seed, num3 * 0.5f - 7.7f, 6);
            float num4 = Sm(0.36f, 0.7f, x);
            float t = Sm(0.62f, 0.9f, x);
            Color a = Color.Lerp(nearTop, deep, Mathf.Pow(0f - d.y, 0.55f));
            Color b = Color.Lerp(cloud, cloud * 0.88f, t);
            a = Color.Lerp(a, b, num4 * 0.65f * Sm(0.06f, 0.5f, 0f - d.y));
            a = Color.Lerp(haze, a, Sm(0f, 0.3f, 0f - d.y));
            a.a = 1f;
            return a;
        }

        private static float Sm(float e0, float e1, float x)
        {
            float num = Mathf.Clamp01((x - e0) / (e1 - e0));
            return num * num * (3f - 2f * num);
        }

        private static float H(int x, int y)
        {
            int num = x * 374761393 + y * 668265263 + 1013904223;
            uint num2 = ((uint)num ^ ((uint)num >> 13)) * 1274126177;
            return (float)((num2 ^ (num2 >> 16)) & 0xFFFFu) / 65535f;
        }

        private static float Vn(float x, float y)
        {
            int num = Mathf.FloorToInt(x);
            int num2 = Mathf.FloorToInt(y);
            float num3 = x - (float)num;
            float num4 = y - (float)num2;
            num3 = num3 * num3 * (3f - 2f * num3);
            num4 = num4 * num4 * (3f - 2f * num4);
            float num5 = H(num, num2);
            float num6 = H(num + 1, num2);
            float num7 = H(num, num2 + 1);
            float num8 = H(num + 1, num2 + 1);
            float num9 = num5 + (num6 - num5) * num3;
            float num10 = num7 + (num8 - num7) * num3;
            return num9 + (num10 - num9) * num4;
        }

        private static float Fbm(float x, float y, int octaves)
        {
            float num = 0f;
            float num2 = 0.5f;
            float num3 = 1f;
            for (int i = 0; i < octaves; i++)
            {
                num += Vn(x * num3 + (float)i * 17.3f, y * num3 - (float)i * 9.1f) * num2;
                num2 *= 0.5f;
                num3 *= 2.03f;
            }
            return num;
        }
    }
}
