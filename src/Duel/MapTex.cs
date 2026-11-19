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

        // A repeatable "random" number from 0 to 1 for a point.
        private static float Hash(int x, int y)
        {
            int n = x * 374761393 + y * 668265263;
            uint h = ((uint)n ^ ((uint)n >> 13)) * 1274126177;
            return (float)((h ^ (h >> 16)) & 0xFFFFu) / 65535f;
        }

        // Smooth noise from -0.5 to 0.5 that repeats every "period" cells, so the texture tiles without a seam.
        private static float Value(float x, float y, int period, int seed)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - (float)ix;
            float fy = y - (float)iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int x0 = (ix % period + period) % period;
            int x1 = (x0 + 1) % period;
            int y0 = (iy % period + period) % period;
            int y1 = (y0 + 1) % period;
            int shift = seed * 7919;
            float c00 = Hash(x0 + shift, y0);
            float c10 = Hash(x1 + shift, y0);
            float c01 = Hash(x0 + shift, y1);
            float c11 = Hash(x1 + shift, y1);
            return Mathf.Lerp(Mathf.Lerp(c00, c10, fx), Mathf.Lerp(c01, c11, fx), fy) - 0.5f;
        }

        // Several layers of that noise on top of each other, each twice as fine and half as strong.
        private static float Fbm(int px, int py, int basePeriod, int octaves, int seed)
        {
            float sum = 0f;
            float weight = 1f;
            float total = 0f;
            int period = basePeriod;
            for (int i = 0; i < octaves; i++)
            {
                sum += Value((float)(px * period) / 256f, (float)(py * period) / 256f, period, seed + i) * weight;
                total += weight;
                weight *= 0.5f;
                period *= 2;
            }
            return sum / total;
        }

        private static int Wrap(int v)
        {
            return (v % 256 + 256) % 256;
        }

        // The 256 x 256 brightness picture of one kind of surface (0 dark, 1 bright); the colour comes from the material.
        public static float[] Make(string kind)
        {
            float[] px = new float[65536];
            Func<int, int, float> at = Pick(kind);
            for (int y = 0; y < 256; y++)
            {
                for (int x = 0; x < 256; x++)
                {
                    px[y * 256 + x] = Mathf.Clamp01(at(x, y));
                }
            }
            return px;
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
                    float n = Fbm(x, y, 4, 5, 31);
                    return 0.84f + 0.2f * n - ((n < -0.12f) ? 0.12f : 0f) + 0.05f * (Hash(x, y + 77) - 0.5f);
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
            float speck = Hash(x * 3 + 1, y * 5 + 2);
            float v = 0.88f + 0.08f * Fbm(x, y, 16, 4, 3);
            if (speck > 0.93f)
            {
                v += 0.12f;
            }
            else if (speck < 0.05f)
            {
                v -= 0.12f;
            }
            return v;
        }

        private static float Rock(int x, int y)
        {
            float rough = Fbm(x, y, 4, 6, 4);
            float crack = Mathf.Abs(Fbm(x, y, 8, 4, 5));
            return 0.86f + 0.24f * rough - ((crack < 0.03f) ? 0.18f : 0f);
        }

        private static float Slabs(int x, int y, int per, int joint, float vary)
        {
            int size = 256 / per;
            int col = x / size;
            int row = y / size;
            int inX = x % size;
            int inY = y % size;
            if (inX < joint || inY < joint)
            {
                return 0.62f;
            }
            return 0.9f + vary * 2f * (Hash(col + 17, row + 31) - 0.5f) + 0.06f * Fbm(x, y, 16, 3, 6);
        }

        // Round stones: every cell of 32 pixels has one stone centre; a pixel belongs to the nearest centre, and where the
        // nearest and the second nearest are about as far away it is the dark joint between two stones.
        private static float Cobble(int x, int y)
        {
            float cell = 32f;
            float nearest = 1E+09f;
            float second = 1E+09f;
            int stone = 0;
            int cx = (int)((float)x / cell);
            int cy = (int)((float)y / cell);
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int gx = cx + dx;
                    int gy = cy + dy;
                    int wx = (gx % 8 + 8) % 8;
                    int wy = (gy % 8 + 8) % 8;
                    float px = ((float)gx + 0.2f + 0.6f * Hash(wx, wy + 101)) * cell;
                    float py = ((float)gy + 0.2f + 0.6f * Hash(wx + 55, wy)) * cell;
                    float dist = Mathf.Sqrt((px - (float)x) * (px - (float)x) + (py - (float)y) * (py - (float)y));
                    if (dist < nearest)
                    {
                        second = nearest;
                        nearest = dist;
                        stone = wx * 31 + wy;
                    }
                    else if (dist < second)
                    {
                        second = dist;
                    }
                }
            }
            float edge = second - nearest;
            if (edge < 2.5f)
            {
                return 0.55f;
            }
            float tone = 0.8f + 0.16f * Hash(stone, 7);
            float dome = Mathf.Clamp01(edge / 10f) * 0.08f;
            return tone + dome + 0.05f * Fbm(x, y, 16, 3, 8);
        }

        private static float Bricks(int x, int y)
        {
            int row = y / 32;
            int sx = Wrap(x + ((row % 2 != 0) ? 32 : 0));
            int col = sx / 64;
            int inX = sx % 64;
            int inY = y % 32;
            if (inX < 3 || inY < 3)
            {
                return 0.74f;
            }
            return 0.86f + 0.14f * (Hash(col + 3, row + 11) - 0.5f) + 0.07f * Fbm(x, y, 16, 3, 9);
        }

        private static float Stone(int x, int y)
        {
            int row = y / 64;
            int sx = Wrap(x + ((row % 2 != 0) ? 64 : 0));
            int col = sx / 128;
            int inX = sx % 128;
            int inY = y % 64;
            if (inX < 3 || inY < 3)
            {
                return 0.64f;
            }
            float toEdge = Mathf.Min(Mathf.Min(inX, 128 - inX), Mathf.Min(inY, 64 - inY));
            return 0.84f + 0.1f * (Hash(col + 13, row + 5) - 0.5f) + 0.1f * Fbm(x, y, 8, 5, 10) + ((toEdge < 6f) ? 0.04f : 0f);
        }

        private static float Planks(int x, int y)
        {
            int plank = x / 64;
            if (x % 64 < 2)
            {
                return 0.5f;
            }
            int buttY = (int)(Hash(plank, 3) * 256f);
            if (Mathf.Abs(Wrap(y - buttY)) < 2 || Mathf.Abs(Wrap(y - buttY)) > 254)
            {
                return 0.55f;
            }
            float grain = Value((float)x * 6f / 256f + (float)plank * 3.7f, (float)y * 48f / 256f, 48, 13) * 0.6f + Value((float)x * 24f / 256f, (float)y * 3f / 256f, 3, 14) * 0.4f;
            return 0.86f + 0.12f * (Hash(plank + 5, 1) - 0.5f) + grain * 0.22f;
        }

        private static float Siding(int x, int y)
        {
            int inY = y % 32;
            if (inY < 3)
            {
                return 0.62f;
            }
            return 0.84f + 0.12f * ((float)inY / 32f) + 0.04f * Fbm(x, y, 8, 4, 15);
        }

        private static float Wood(int x, int y)
        {
            float grain = Value((float)x * 4f / 256f, (float)y * 40f / 256f, 40, 16) * 0.6f + Value((float)x * 16f / 256f, (float)y * 2f / 256f, 2, 17) * 0.4f;
            float seam = ((x % 128 < 2) ? (-0.2f) : 0f);
            return 0.88f + grain * 0.24f + seam;
        }

        private static float Bark(int x, int y)
        {
            float ridge = Mathf.Abs(Value((float)x * 16f / 256f, (float)y * 4f / 256f, 4, 18));
            return 0.76f + ridge * 0.5f + 0.08f * Fbm(x, y, 8, 4, 19);
        }

        private static float Shingles(int x, int y)
        {
            int row = y / 32;
            int sx = Wrap(x + ((row % 2 != 0) ? 16 : 0));
            int inX = sx % 32;
            int inY = y % 32;
            if (inX < 2)
            {
                return 0.6f;
            }
            float v = 0.8f + 0.18f * ((float)inY / 32f) + 0.1f * (Hash(sx / 32 + 7, row) - 0.5f);
            if (inY >= 3)
            {
                return v + 0.03f * Fbm(x, y, 16, 3, 20);
            }
            return 0.58f;
        }

        private static float RoofTiles(int x, int y)
        {
            int row = y / 32;
            int sx = Wrap(x + ((row % 2 != 0) ? 16 : 0));
            int inX = sx % 32;
            int inY = y % 32;
            float round = Mathf.Cos(((float)inX / 32f - 0.5f) * MathF.PI);
            float v = 0.68f + 0.3f * round;
            if (inY < 4)
            {
                v -= 0.22f;
            }
            return v + 0.08f * (Hash(sx / 32 + 3, row + 9) - 0.5f) + 0.04f * Fbm(x, y, 16, 3, 21);
        }

        private static float Corrugated(int x, int y)
        {
            float wave = Mathf.Sin((float)x * MathF.PI * 2f * 8f / 256f);
            float streak = Value((float)x * 32f / 256f, (float)y * 2f / 256f, 2, 22) * 0.08f;
            return 0.86f + 0.11f * wave + streak + 0.04f * Fbm(x, y, 8, 3, 23);
        }

        private static float Metal(int x, int y)
        {
            int inX = x % 128;
            int inY = y % 128;
            if (inX < 2 || inY < 2)
            {
                return 0.6f;
            }
            int rx = Mathf.Min(inX, 128 - inX) - 8;
            int ry = Mathf.Min(inY, 128 - inY) - 8;
            if (rx * rx + ry * ry < 10)
            {
                return 1f;
            }
            float brushed = Value((float)x * 2f / 256f, (float)y * 96f / 256f, 96, 24) * 0.08f;
            return 0.88f + brushed + 0.05f * Fbm(x, y, 4, 3, 25);
        }

        private static float Grate(int x, int y)
        {
            int inX = x % 16;
            int inY = y % 16;
            if (inX < 3 || inY < 3)
            {
                return 0.95f;
            }
            return 0.45f + 0.05f * Fbm(x, y, 8, 3, 26);
        }

        private static float Grass(int x, int y)
        {
            float blade = Hash(x, y / 3 + 500) - 0.5f;
            return 0.88f + 0.14f * Fbm(x, y, 16, 4, 27) + 0.12f * blade;
        }

        private static float Leaves(int x, int y)
        {
            float n = Fbm(x, y, 16, 4, 28);
            float gap = Fbm(x, y, 32, 2, 29);
            return 0.86f + 0.24f * n - ((gap < -0.15f) ? 0.22f : 0f);
        }

        private static float Glass(int x, int y)
        {
            float t = (float)Wrap(x + y) / 256f;
            float glint = Mathf.Exp(0f - Mathf.Pow((t - 0.3f) * 14f, 2f)) * 0.25f + Mathf.Exp(0f - Mathf.Pow((t - 0.42f) * 30f, 2f)) * 0.15f;
            return 0.8f + glint + 0.03f * Fbm(x, y, 4, 3, 30);
        }

        // The texture of one kind, made once and kept. Also notes its average brightness (see Mean).
        public static Texture2D Get(string kind)
        {
            if (string.IsNullOrEmpty(kind) || kind == "plain")
            {
                return null;
            }
            if (made.TryGetValue(kind, out var tex) && tex != null)
            {
                return tex;
            }
            float[] px = Make(kind);
            Color32[] colors = new Color32[px.Length];
            double sum = 0.0;
            for (int p = 0; p < px.Length; p++)
            {
                byte g = (byte)(px[p] * 255f);
                colors[p] = new Color32(g, g, g, byte.MaxValue);
                sum += (double)px[p];
            }
            means[kind] = Mathf.Clamp((float)(sum / (double)px.Length), 0.5f, 1f);
            tex = new Texture2D(256, 256, TextureFormat.RGBA32, mipChain: true)
            {
                name = "ST_MapTex_" + kind,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            tex.SetPixels32(colors);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            UnityEngine.Object.DontDestroyOnLoad(tex);
            made[kind] = tex;
            return tex;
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

        // Puts a kind's texture on a material. The colour is raised by the texture's average darkness, so the surface
        // keeps the palette's colour. "+glow" behind the kind also makes it shine in its own colour.
        public static void Dress(Material m, string skin, int part, Color color)
        {
            if (!(m == null) && !string.IsNullOrEmpty(skin))
            {
                string[] parts = skin.Split('|');
                string kind = parts[Mathf.Min(part, parts.Length - 1)];
                bool glow = kind.EndsWith("+glow", StringComparison.Ordinal);
                if (glow)
                {
                    kind = kind.Substring(0, kind.Length - 5);
                }
                Texture2D tex = Get(kind);
                if (tex != null)
                {
                    m.mainTexture = tex;
                    float tile = 1f / Scale(kind);
                    m.mainTextureScale = new Vector2(tile, tile);
                    float lift = 1f / Mean(kind);
                    m.color = new Color(color.r * lift, color.g * lift, color.b * lift, 1f);
                }
                if (glow && m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", color * 0.9f);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
            }
        }
    }
}
