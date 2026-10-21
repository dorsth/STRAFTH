// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strafth.Duels
{

    internal static class MapTex
    {
        public const int N = 256;

        private static readonly Dictionary<string, Texture2D> made = new Dictionary<string, Texture2D>();

        private static readonly Dictionary<string, float> means = new Dictionary<string, float>();

        public static float Scale(string kind)
        {
            return kind switch
            {
                "paving" => 2f,
                "slabs" => 4f,
                "cobble" => 2f,
                "bricks" => 1.6f,
                "planks" => 1.6f,
                "siding" => 1.6f,
                "shingles" => 1.6f,
                "rooftiles" => 1.6f,
                "wood" => 1.2f,
                "bark" => 1.2f,
                "corrugated" => 2f,
                "metal" => 2f,
                "grate" => 1f,
                "stone" => 2.4f,
                "fabric" => 0.6f,
                "awning" => 1.6f,
                "tire" => 0.5f,
                "hazard" => 1f,
                "glass" => 3f,
                "water" => 3f,
                "rock" => 4f,
                _ => 3f,
            };
        }

        private static float Hash(int x, int y)
        {
            int num = x * 374761393 + y * 668265263;
            uint num2 = ((uint)num ^ ((uint)num >> 13)) * 1274126177;
            return (float)((num2 ^ (num2 >> 16)) & 0xFFFFu) / 65535f;
        }

        private static float Value(float x, float y, int period, int seed)
        {
            int num = Mathf.FloorToInt(x);
            int num2 = Mathf.FloorToInt(y);
            float num3 = x - (float)num;
            float num4 = y - (float)num2;
            num3 = num3 * num3 * (3f - 2f * num3);
            num4 = num4 * num4 * (3f - 2f * num4);
            int num5 = (num % period + period) % period;
            int num6 = (num5 + 1) % period;
            int num7 = (num2 % period + period) % period;
            int y2 = (num7 + 1) % period;
            int num8 = seed * 7919;
            float a = Hash(num5 + num8, num7);
            float b = Hash(num6 + num8, num7);
            float a2 = Hash(num5 + num8, y2);
            float b2 = Hash(num6 + num8, y2);
            return Mathf.Lerp(Mathf.Lerp(a, b, num3), Mathf.Lerp(a2, b2, num3), num4) - 0.5f;
        }

        private static float Fbm(int px, int py, int basePeriod, int octaves, int seed)
        {
            float num = 0f;
            float num2 = 1f;
            float num3 = 0f;
            int num4 = basePeriod;
            for (int i = 0; i < octaves; i++)
            {
                num += Value((float)(px * num4) / 256f, (float)(py * num4) / 256f, num4, seed + i) * num2;
                num3 += num2;
                num2 *= 0.5f;
                num4 *= 2;
            }
            return num / num3;
        }

        private static int Wrap(int v)
        {
            return (v % 256 + 256) % 256;
        }

        public static float[] Make(string kind)
        {
            float[] array = new float[65536];
            Func<int, int, float> func = Pick(kind);
            for (int i = 0; i < 256; i++)
            {
                for (int j = 0; j < 256; j++)
                {
                    array[i * 256 + j] = Mathf.Clamp01(func(j, i));
                }
            }
            return array;
        }

        private static Func<int, int, float> Pick(string kind)
        {
            return kind switch
            {
                "grain" => (int x, int y) => 0.9f + 0.1f * Fbm(x, y, 8, 5, 1) + 0.05f * (Hash(x, y + 999) - 0.5f),
                "dirt" => (int x, int y) => 0.82f + 0.2f * Fbm(x, y, 8, 5, 2) + 0.08f * (Hash(x + 5, y) - 0.5f),
                "rock" => Rock,
                "asphalt" => Asphalt,
                "paving" => (int x, int y) => Slabs(x, y, 4, 2, 0.05f),
                "slabs" => (int x, int y) => Slabs(x, y, 2, 3, 0.04f),
                "cobble" => Cobble,
                "bricks" => Bricks,
                "stone" => Stone,
                "planks" => Planks,
                "siding" => Siding,
                "wood" => Wood,
                "bark" => Bark,
                "shingles" => Shingles,
                "rooftiles" => RoofTiles,
                "corrugated" => Corrugated,
                "metal" => Metal,
                "grate" => Grate,
                "rust" => delegate(int x, int y)
                {
                    float num = Fbm(x, y, 4, 5, 31);
                    return 0.84f + 0.2f * num - ((num < -0.12f) ? 0.12f : 0f) + 0.05f * (Hash(x, y + 77) - 0.5f);
                },
                "grass" => Grass,
                "leaves" => Leaves,
                "fabric" => (int x, int y) => 0.9f + ((((x >> 1) + (y >> 1)) % 2 == 0) ? 0.04f : (-0.04f)) + 0.05f * Fbm(x, y, 8, 3, 41),
                "awning" => (int x, int y) => ((x / 32 % 2 == 0) ? 0.98f : 0.72f) + 0.03f * ((((x >> 1) + (y >> 1)) % 2 == 0) ? 1f : (-1f)) + 0.04f * Fbm(x, y, 8, 3, 42),
                "paint" => (int x, int y) => 0.94f + 0.03f * Fbm(x, y, 4, 4, 51),
                "tire" => (int x, int y) => ((y % 32 < 6) ? 0.55f : 0.95f) + 0.05f * Fbm(x, y, 16, 3, 61),
                "hazard" => (int x, int y) => (((x + y) / 32 % 2 == 0) ? 1f : 0.22f) + 0.04f * Fbm(x, y, 8, 3, 71),
                "glass" => Glass,
                "water" => (int x, int y) => 0.88f + 0.08f * Mathf.Sin(((float)x + 6f * Mathf.Sin((float)y * MathF.PI * 4f / 256f)) * MathF.PI * 8f / 256f) + 0.05f * Fbm(x, y, 4, 4, 81),
                _ => (int x, int y) => 1f,
            };
        }

        private static float Asphalt(int x, int y)
        {
            float num = Hash(x * 3 + 1, y * 5 + 2);
            float num2 = 0.88f + 0.08f * Fbm(x, y, 16, 4, 3);
            if (num > 0.93f)
            {
                num2 += 0.12f;
            }
            else if (num < 0.05f)
            {
                num2 -= 0.12f;
            }
            return num2;
        }

        private static float Rock(int x, int y)
        {
            float num = Fbm(x, y, 4, 6, 4);
            float num2 = Mathf.Abs(Fbm(x, y, 8, 4, 5));
            return 0.86f + 0.24f * num - ((num2 < 0.03f) ? 0.18f : 0f);
        }

        private static float Slabs(int x, int y, int per, int joint, float vary)
        {
            int num = 256 / per;
            int num2 = x / num;
            int num3 = y / num;
            int num4 = x % num;
            int num5 = y % num;
            if (num4 < joint || num5 < joint)
            {
                return 0.62f;
            }
            return 0.9f + vary * 2f * (Hash(num2 + 17, num3 + 31) - 0.5f) + 0.06f * Fbm(x, y, 16, 3, 6);
        }

        private static float Cobble(int x, int y)
        {
            float num = 32f;
            float num2 = 1E+09f;
            float num3 = 1E+09f;
            int x2 = 0;
            int num4 = (int)((float)x / num);
            int num5 = (int)((float)y / num);
            for (int i = -1; i <= 1; i++)
            {
                for (int j = -1; j <= 1; j++)
                {
                    int num6 = num4 + j;
                    int num7 = num5 + i;
                    int num8 = (num6 % 8 + 8) % 8;
                    int num9 = (num7 % 8 + 8) % 8;
                    float num10 = ((float)num6 + 0.2f + 0.6f * Hash(num8, num9 + 101)) * num;
                    float num11 = ((float)num7 + 0.2f + 0.6f * Hash(num8 + 55, num9)) * num;
                    float num12 = Mathf.Sqrt((num10 - (float)x) * (num10 - (float)x) + (num11 - (float)y) * (num11 - (float)y));
                    if (num12 < num2)
                    {
                        num3 = num2;
                        num2 = num12;
                        x2 = num8 * 31 + num9;
                    }
                    else if (num12 < num3)
                    {
                        num3 = num12;
                    }
                }
            }
            float num13 = num3 - num2;
            if (num13 < 2.5f)
            {
                return 0.55f;
            }
            float num14 = 0.8f + 0.16f * Hash(x2, 7);
            float num15 = Mathf.Clamp01(num13 / 10f) * 0.08f;
            return num14 + num15 + 0.05f * Fbm(x, y, 16, 3, 8);
        }

        private static float Bricks(int x, int y)
        {
            int num = y / 32;
            int num2 = Wrap(x + ((num % 2 != 0) ? 32 : 0));
            int num3 = num2 / 64;
            int num4 = num2 % 64;
            int num5 = y % 32;
            if (num4 < 3 || num5 < 3)
            {
                return 0.74f;
            }
            return 0.86f + 0.14f * (Hash(num3 + 3, num + 11) - 0.5f) + 0.07f * Fbm(x, y, 16, 3, 9);
        }

        private static float Stone(int x, int y)
        {
            int num = y / 64;
            int num2 = Wrap(x + ((num % 2 != 0) ? 64 : 0));
            int num3 = num2 / 128;
            int num4 = num2 % 128;
            int num5 = y % 64;
            if (num4 < 3 || num5 < 3)
            {
                return 0.64f;
            }
            float num6 = Mathf.Min(Mathf.Min(num4, 128 - num4), Mathf.Min(num5, 64 - num5));
            return 0.84f + 0.1f * (Hash(num3 + 13, num + 5) - 0.5f) + 0.1f * Fbm(x, y, 8, 5, 10) + ((num6 < 6f) ? 0.04f : 0f);
        }

        private static float Planks(int x, int y)
        {
            int num = x / 64;
            if (x % 64 < 2)
            {
                return 0.5f;
            }
            int num2 = (int)(Hash(num, 3) * 256f);
            if (Mathf.Abs(Wrap(y - num2)) < 2 || Mathf.Abs(Wrap(y - num2)) > 254)
            {
                return 0.55f;
            }
            float num3 = Value((float)x * 6f / 256f + (float)num * 3.7f, (float)y * 48f / 256f, 48, 13) * 0.6f + Value((float)x * 24f / 256f, (float)y * 3f / 256f, 3, 14) * 0.4f;
            return 0.86f + 0.12f * (Hash(num + 5, 1) - 0.5f) + num3 * 0.22f;
        }

        private static float Siding(int x, int y)
        {
            int num = y % 32;
            if (num < 3)
            {
                return 0.62f;
            }
            return 0.84f + 0.12f * ((float)num / 32f) + 0.04f * Fbm(x, y, 8, 4, 15);
        }

        private static float Wood(int x, int y)
        {
            float num = Value((float)x * 4f / 256f, (float)y * 40f / 256f, 40, 16) * 0.6f + Value((float)x * 16f / 256f, (float)y * 2f / 256f, 2, 17) * 0.4f;
            float num2 = ((x % 128 < 2) ? (-0.2f) : 0f);
            return 0.88f + num * 0.24f + num2;
        }

        private static float Bark(int x, int y)
        {
            float num = Mathf.Abs(Value((float)x * 16f / 256f, (float)y * 4f / 256f, 4, 18));
            return 0.76f + num * 0.5f + 0.08f * Fbm(x, y, 8, 4, 19);
        }

        private static float Shingles(int x, int y)
        {
            int num = y / 32;
            int num2 = Wrap(x + ((num % 2 != 0) ? 16 : 0));
            int num3 = num2 % 32;
            int num4 = y % 32;
            if (num3 < 2)
            {
                return 0.6f;
            }
            float num5 = 0.8f + 0.18f * ((float)num4 / 32f) + 0.1f * (Hash(num2 / 32 + 7, num) - 0.5f);
            if (num4 >= 3)
            {
                return num5 + 0.03f * Fbm(x, y, 16, 3, 20);
            }
            return 0.58f;
        }

        private static float RoofTiles(int x, int y)
        {
            int num = y / 32;
            int num2 = Wrap(x + ((num % 2 != 0) ? 16 : 0));
            int num3 = num2 % 32;
            int num4 = y % 32;
            float num5 = Mathf.Cos(((float)num3 / 32f - 0.5f) * MathF.PI);
            float num6 = 0.68f + 0.3f * num5;
            if (num4 < 4)
            {
                num6 -= 0.22f;
            }
            return num6 + 0.08f * (Hash(num2 / 32 + 3, num + 9) - 0.5f) + 0.04f * Fbm(x, y, 16, 3, 21);
        }

        private static float Corrugated(int x, int y)
        {
            float num = Mathf.Sin((float)x * MathF.PI * 2f * 8f / 256f);
            float num2 = Value((float)x * 32f / 256f, (float)y * 2f / 256f, 2, 22) * 0.08f;
            return 0.86f + 0.11f * num + num2 + 0.04f * Fbm(x, y, 8, 3, 23);
        }

        private static float Metal(int x, int y)
        {
            int num = x % 128;
            int num2 = y % 128;
            if (num < 2 || num2 < 2)
            {
                return 0.6f;
            }
            int num3 = Mathf.Min(num, 128 - num) - 8;
            int num4 = Mathf.Min(num2, 128 - num2) - 8;
            if (num3 * num3 + num4 * num4 < 10)
            {
                return 1f;
            }
            float num5 = Value((float)x * 2f / 256f, (float)y * 96f / 256f, 96, 24) * 0.08f;
            return 0.88f + num5 + 0.05f * Fbm(x, y, 4, 3, 25);
        }

        private static float Grate(int x, int y)
        {
            int num = x % 16;
            int num2 = y % 16;
            if (num < 3 || num2 < 3)
            {
                return 0.95f;
            }
            return 0.45f + 0.05f * Fbm(x, y, 8, 3, 26);
        }

        private static float Grass(int x, int y)
        {
            float num = Hash(x, y / 3 + 500) - 0.5f;
            return 0.88f + 0.14f * Fbm(x, y, 16, 4, 27) + 0.12f * num;
        }

        private static float Leaves(int x, int y)
        {
            float num = Fbm(x, y, 16, 4, 28);
            float num2 = Fbm(x, y, 32, 2, 29);
            return 0.86f + 0.24f * num - ((num2 < -0.15f) ? 0.22f : 0f);
        }

        private static float Glass(int x, int y)
        {
            float num = (float)Wrap(x + y) / 256f;
            float num2 = Mathf.Exp(0f - Mathf.Pow((num - 0.3f) * 14f, 2f)) * 0.25f + Mathf.Exp(0f - Mathf.Pow((num - 0.42f) * 30f, 2f)) * 0.15f;
            return 0.8f + num2 + 0.03f * Fbm(x, y, 4, 3, 30);
        }

        public static Texture2D Get(string kind)
        {
            if (string.IsNullOrEmpty(kind) || kind == "plain")
            {
                return null;
            }
            if (made.TryGetValue(kind, out var value) && value != null)
            {
                return value;
            }
            float[] array = Make(kind);
            Color32[] array2 = new Color32[array.Length];
            double num = 0.0;
            for (int i = 0; i < array.Length; i++)
            {
                byte b = (byte)(array[i] * 255f);
                array2[i] = new Color32(b, b, b, byte.MaxValue);
                num += (double)array[i];
            }
            means[kind] = Mathf.Clamp((float)(num / (double)array.Length), 0.5f, 1f);
            value = new Texture2D(256, 256, TextureFormat.RGBA32, mipChain: true)
            {
                name = "ST_MapTex_" + kind,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            value.SetPixels32(array2);
            value.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            value.hideFlags = HideFlags.DontUnloadUnusedAsset;
            UnityEngine.Object.DontDestroyOnLoad(value);
            made[kind] = value;
            return value;
        }

        public static float Mean(string kind)
        {
            if (string.IsNullOrEmpty(kind) || kind == "plain")
            {
                return 1f;
            }
            if (!means.TryGetValue(kind, out var value))
            {
                Get(kind);
                if (!means.TryGetValue(kind, out value))
                {
                    return 1f;
                }
            }
            return value;
        }

        public static void Dress(Material m, string skin, int part, Color color)
        {
            if (!(m == null) && !string.IsNullOrEmpty(skin))
            {
                string[] array = skin.Split('|');
                string text = array[Mathf.Min(part, array.Length - 1)];
                bool num = text.EndsWith("+glow", StringComparison.Ordinal);
                if (num)
                {
                    text = text.Substring(0, text.Length - 5);
                }
                Texture2D texture2D = Get(text);
                if (texture2D != null)
                {
                    m.mainTexture = texture2D;
                    float num2 = 1f / Scale(text);
                    m.mainTextureScale = new Vector2(num2, num2);
                    float num3 = 1f / Mean(text);
                    m.color = new Color(color.r * num3, color.g * num3, color.b * num3, 1f);
                }
                if (num && m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", color * 0.9f);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
            }
        }
    }
}
