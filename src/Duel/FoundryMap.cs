// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using UnityEngine;

namespace Strafth.Duels
{

    internal static class FoundryMap
    {
        public const float HalfX = 30f;

        public const float HalfZ = 22f;

        public const float WallH = 12f;

        public const float Ceiling = 18f;

        private const float Walk = 4.5f;

        public const int Floor = 0;

        public const int Wall = 1;

        public const int Steel = 2;

        public const int Dark = 3;

        public const int Molten = 4;

        public const int Brick = 5;

        public const int Yellow = 6;

        public const int Wood = 7;

        public const int Glass = 8;

        public const int Rust = 9;

        public const int Roof = 10;

        public const int Hazard = 11;

        public const int Plate = 12;

        public const int Belt = 13;

        public const int Office = 14;

        public const int Grating = 15;

        public static readonly Color[][] Palette = new Color[16][]
        {
            MapDraw.P(0.42f, 0.42f, 0.43f, 0.38f, 0.38f, 0.39f),
            MapDraw.P(0.47f, 0.43f, 0.38f, 0.44f, 0.4f, 0.35f),
            MapDraw.P(0.58f, 0.6f, 0.63f, 0.52f, 0.54f, 0.57f),
            MapDraw.P(0.17f, 0.17f, 0.19f, 0.15f, 0.15f, 0.17f),
            MapDraw.P(1f, 0.52f, 0.12f, 0.95f, 0.4f, 0.1f),
            MapDraw.P(0.56f, 0.28f, 0.22f, 0.5f, 0.25f, 0.2f),
            MapDraw.P(0.93f, 0.74f, 0.16f, 0.88f, 0.69f, 0.14f),
            MapDraw.P(0.6f, 0.45f, 0.3f, 0.55f, 0.41f, 0.27f),
            MapDraw.P(0.3f, 0.4f, 0.46f, 0.27f, 0.36f, 0.42f),
            MapDraw.P(0.5f, 0.32f, 0.22f, 0.46f, 0.29f, 0.2f),
            MapDraw.P(0.3f, 0.31f, 0.33f, 0.27f, 0.28f, 0.3f),
            MapDraw.P(0.9f, 0.72f, 0.18f, 0.16f, 0.16f, 0.17f),
            MapDraw.P(0.4f, 0.43f, 0.47f, 0.36f, 0.39f, 0.43f),
            MapDraw.P(0.14f, 0.14f, 0.15f, 0.48f, 0.5f, 0.52f),
            MapDraw.P(0.78f, 0.76f, 0.7f, 0.72f, 0.7f, 0.64f),
            MapDraw.P(0.58f, 0.6f, 0.63f, 0.52f, 0.54f, 0.57f)
        };

        public static readonly string[] Skins = new string[16]
        {
            "slabs", "corrugated", "metal", "metal", "plain+glow", "bricks", "paint", "wood", "glass", "rust",
            "corrugated", "hazard|metal", "metal", "tire|metal", "grain", "grate|metal"
        };

        public static readonly Vector3[] Spawns = new Vector3[16]
        {
            new Vector3(-26f, 0f, -8f),
            new Vector3(26f, 0f, 8f),
            new Vector3(25f, 0f, -12f),
            new Vector3(-25f, 0f, 12f),
            new Vector3(8f, 0f, -3.2f),
            new Vector3(-8f, 0f, 3.2f),
            new Vector3(-10f, 0f, -17f),
            new Vector3(10f, 0f, 17f),
            new Vector3(24f, 4.5f, -18f),
            new Vector3(-24f, 4.5f, 18f),
            new Vector3(-18f, 4.5f, -20.7f),
            new Vector3(18f, 4.5f, 20.7f),
            new Vector3(0f, 0f, -9f),
            new Vector3(0f, 0f, 9f),
            new Vector3(-28.5f, 0f, -15f),
            new Vector3(28.5f, 0f, 15f)
        };

        public static void Build(IMapSink sink)
        {
            MapDraw.S = sink;
            try
            {
                MapDraw.B(0, -30f, -1f, -22f, 30f, 0f, 22f, 0);
                MapDraw.Boundary(30f, 22f, 12f, 18f, 1);
                Furnace();
                for (int i = 0; i <= 2; i += 2)
                {
                    RoofHalf(i);
                    Catwalk(i);
                    Bridge(i);
                    OfficeRoom(i);
                    Machines(i);
                }
            }
            finally
            {
                MapDraw.S = null;
            }
        }

        private static void RoofHalf(int k)
        {
            MapDraw.B(k, -31f, 12f, -23f, 31f, 12.4f, 0f, 10);
            for (float num = -25f; num <= 25f; num += 10f)
            {
                MapDraw.B(k, num - 0.2f, 11.2f, -22f, num + 0.2f, 12f, 0f, 2);
                MapDraw.B(k, num - 0.3f, 0f, -13.3f, num + 0.3f, 11.2f, -12.7f, 2);
            }
            float[] array = new float[2] { -12f, -4f };
            foreach (float num2 in array)
            {
                MapDraw.B(k, -30f, 11.5f, num2 - 0.15f, 30f, 12f, num2 + 0.15f, 2);
            }
            for (float num3 = -26f; num3 < 26f; num3 += 8f)
            {
                MapDraw.B(k, num3, 8.5f, -22.02f, num3 + 5f, 10.5f, -21.97f, 8);
            }
        }

        private static void Furnace()
        {
            MapDraw.B(0, -4f, 0f, -3f, 4f, 6f, 3f, 5);
            MapDraw.B(0, -4.3f, 6f, -3.3f, 4.3f, 6.4f, 3.3f, 3);
            MapDraw.B(0, -1.5f, 6.4f, -1.5f, 1.5f, 15f, 1.5f, 5);
            for (int i = 0; i <= 2; i += 2)
            {
                MapDraw.B(i, 4f, 0.8f, -1f, 4.05f, 2.2f, 1f, 4);
                MapDraw.B(i, 4f, 0f, -0.9f, 12f, 0.2f, -0.6f, 11);
                MapDraw.B(i, 4f, 0f, 0.6f, 12f, 0.2f, 0.9f, 11);
                MapDraw.B(i, 4f, 0f, -0.6f, 12f, 0.08f, 0.6f, 4);
                MapDraw.B(i, 12f, 0f, -1.2f, 14.2f, 1.6f, 1.2f, 9);
                MapDraw.B(i, 12.1f, 1.6f, -1.1f, 14.1f, 1.62f, 1.1f, 4);
                MapDraw.B(i, 2.5f, 6.4f, -2.6f, 3.1f, 12f, -2f, 3);
            }
        }

        private static void Catwalk(int k)
        {
            MapDraw.B(k, -28f, 4.2f, -22f, 20f, 4.5f, -19.5f, 15);
            MapDraw.RailX(k, -26.5f, -14.2f, -19.45f, 4.5f, 6);
            MapDraw.RailX(k, -12.2f, 12.2f, -19.45f, 4.5f, 6);
            MapDraw.RailX(k, 14.2f, 20f, -19.45f, 4.5f, 6);
            for (float num = -27f; num <= 19f; num += 6f)
            {
                MapDraw.B(k, num - 0.12f, 0f, -19.82f, num + 0.12f, 4.2f, -19.58f, 2);
            }
            MapDraw.B(k, -30f, 4.2f, -19.5f, -27f, 4.5f, -17.6f, 15);
            MapDraw.B(k, -28f, 4.2f, -22f, -27f, 4.5f, -19.5f, 15);
            MapDraw.Stairs(k, new Vector3(-20f, 0f, -18.5f), new Vector3(-27f, 4.5f, -18.5f), 1.4f, 2);
            MapDraw.B(k, 12f, 4.2f, -19.5f, 13f, 4.5f, -17.6f, 15);
            MapDraw.Stairs(k, new Vector3(5f, 0f, -18.5f), new Vector3(12f, 4.5f, -18.5f), 1.4f, 2);
        }

        private static void Bridge(int k)
        {
            MapDraw.B(k, -14.2f, 4.2f, -19.5f, -12.2f, 4.5f, 19.5f, 15);
            MapDraw.RailZ(k, -19.5f, 19.5f, -14.15f, 4.5f, 6);
            MapDraw.RailZ(k, -19.5f, 19.5f, -12.25f, 4.5f, 6);
            float[] array = new float[4] { -12f, -4f, 4f, 12f };
            foreach (float num in array)
            {
                MapDraw.B(k, -14.3f, 4f, num - 0.15f, -12.099999f, 4.2f, num + 0.15f, 3);
                MapDraw.B(k, -14.3f, 4.2f, num - 0.03f, -14.24f, 12f, num + 0.03f, 3);
                MapDraw.B(k, -12.16f, 4.2f, num - 0.03f, -12.099999f, 12f, num + 0.03f, 3);
            }
        }

        private static void OfficeRoom(int k)
        {
            MapDraw.WallX(k, 20f, 30f, -15.25f, -15f, 0f, 4.2f, 14, 22f, 26.5f, 1.1f, 2.6f, 27.5f, 28.8f, 0f, 2.4f);
            MapDraw.WallZ(k, -22f, -15.25f, 20f, 20.25f, 0f, 4.2f, 14, -21f, -19.6f, 0f, 2.4f, -18.5f, -16f, 1.1f, 2.6f);
            MapDraw.B(k, 20f, 4.2f, -22f, 30f, 4.5f, -15f, 15);
            MapDraw.RailX(k, 20f, 30f, -14.95f, 4.5f, 6);
            MapDraw.RailZ(k, -19.5f, -15f, 19.95f, 4.5f, 6);
            MapDraw.B(k, 23f, 0f, -21.5f, 25.5f, 0.8f, -20.5f, 7);
            MapDraw.B(k, 28.6f, 0f, -21.6f, 29.6f, 2f, -19.6f, 2);
        }

        private static void Machines(int k)
        {
            Press(k, -22.5f, -10.5f);
            Press(k, -9.5f, -10.5f);
            MapDraw.B(k, 8f, 0.7f, -7.2f, 24f, 1f, -6f, 13);
            for (float num = 8.5f; num < 24f; num += 3f)
            {
                MapDraw.B(k, num, 0f, -7.1f, num + 0.2f, 0.7f, -6.1f, 2);
            }
            float[] array = new float[3] { 10f, 15f, 20.5f };
            foreach (float num2 in array)
            {
                MapDraw.B(k, num2, 1f, -7.1f, num2 + 1.1f, 1.9f, -6.1f, 7);
            }
            MapDraw.B(k, 24f, 0f, -7.6f, 26f, 2.4f, -5.6f, 3);
            for (int j = 0; j < 7; j++)
            {
                MapDraw.B(k, 18f, (float)j * 0.2f, -12f, 21f, (float)j * 0.2f + 0.18f, -10f, 12);
            }
            for (int l = 0; l < 4; l++)
            {
                MapDraw.B(k, -17f, (float)l * 0.2f, -5.5f, -14.5f, (float)l * 0.2f + 0.18f, -3.5f, 12);
            }
            MapDraw.B(k, -12.6f, 0f, -8.6f, -11.4f, 1.2f, -7.4f, 7);
            MapDraw.B(k, -11.3f, 0f, -8.6f, -10.1f, 1.2f, -7.4f, 7);
            MapDraw.B(k, -12f, 1.2f, -8.4f, -10.8f, 2.4f, -7.2f, 7);
            MapDraw.B(k, 26f, 0f, -4.5f, 27.2f, 1.2f, -3.3f, 7);
            MapDraw.B(k, 27.3f, 0f, -4.5f, 28.5f, 1.2f, -3.3f, 7);
            Vector2[] array2 = new Vector2[4]
            {
                new Vector2(-2.5f, -17f),
                new Vector2(-1.7f, -17f),
                new Vector2(-2.1f, -16.2f),
                new Vector2(15.5f, -16.5f)
            };
            for (int i = 0; i < array2.Length; i++)
            {
                Vector2 vector = array2[i];
                MapDraw.B(k, vector.x - 0.3f, 0f, vector.y - 0.3f, vector.x + 0.3f, 0.9f, vector.y + 0.3f, 9);
            }
            Drum(k, -25f, -1.8f, 0.95f, 1.5f);
            Drum(k, -22.8f, -2.4f, 0.8f, 1.2f);
            for (int m = 0; m < 3; m++)
            {
                MapDraw.B(k, 3.5f, (float)m * 0.35f, -11f, 6f, (float)m * 0.35f + 0.33f, -9.8f, 2);
            }
            MapDraw.B(k, 7f, 0f, -14.5f, 8.6f, 1.6f, -12.9f, 3);
            MapDraw.B(k, -6f, 0f, -5f, 6f, 0.01f, -4.6f, 11);
            Forklift(k, 15.6f, -10.9f);
        }

        private static void Forklift(int k, float cx, float cz)
        {
            float[] array = new float[2]
            {
                cz - 0.45f,
                cz + 0.5f
            };
            foreach (float num in array)
            {
                MapDraw.B(k, cx - 0.55f - 0.1f, 0f, num - 0.28f, cx - 0.55f + 0.12f, 0.56f, num + 0.28f, 3);
                MapDraw.B(k, cx + 0.55f - 0.12f, 0f, num - 0.28f, cx + 0.55f + 0.1f, 0.56f, num + 0.28f, 3);
            }
            MapDraw.B(k, cx - 0.55f, 0.22f, cz - 0.75f, cx + 0.55f, 0.95f, cz + 0.75f, 6);
            MapDraw.B(k, cx - 0.55f - 0.05f, 0.22f, cz + 0.75f, cx + 0.55f + 0.05f, 1.2f, cz + 1.05f, 3);
            MapDraw.B(k, cx - 0.25f, 0.95f, cz + 0.15f, cx + 0.25f, 1.35f, cz + 0.5f, 3);
            array = new float[2]
            {
                cx - 0.55f + 0.05f,
                cx + 0.55f - 0.05f
            };
            foreach (float num2 in array)
            {
                float[] array2 = new float[2]
                {
                    cz - 0.6f,
                    cz + 0.65f
                };
                foreach (float num3 in array2)
                {
                    MapDraw.B(k, num2 - 0.04f, 0.95f, num3 - 0.04f, num2 + 0.04f, 2.15f, num3 + 0.04f, 3);
                }
            }
            MapDraw.B(k, cx - 0.55f, 2.15f, cz - 0.66f, cx + 0.55f, 2.22f, cz + 0.71f, 3);
            array = new float[2]
            {
                cx - 0.4f,
                cx + 0.4f
            };
            foreach (float num4 in array)
            {
                MapDraw.B(k, num4 - 0.05f, 0.1f, cz - 0.9f, num4 + 0.05f, 2.6f, cz - 0.75f, 2);
            }
            MapDraw.B(k, cx - 0.45f, 2.5f, cz - 0.9f, cx + 0.45f, 2.6f, cz - 0.75f, 2);
            MapDraw.B(k, cx - 0.45f, 0.1f, cz - 1f, cx + 0.45f, 0.6f, cz - 0.9f, 3);
            array = new float[2]
            {
                cx - 0.25f,
                cx + 0.25f
            };
            foreach (float num5 in array)
            {
                MapDraw.B(k, num5 - 0.07f, 0.03f, cz - 1.75f, num5 + 0.07f, 0.1f, cz - 1f, 2);
            }
        }

        private static void Drum(int k, float x, float z, float a, float h)
        {
            MapDraw.S.Octagon(MapDraw.Turn(new Vector3(x, 0f, z), k), a, 0f, h, 7);
        }

        private static void Press(int k, float cx, float cz)
        {
            MapDraw.B(k, cx - 1.6f, 0f, cz - 1.6f, cx + 1.6f, 1.2f, cz + 1.6f, 3);
            MapDraw.B(k, cx - 1.5f, 1.2f, cz - 1.2f, cx - 0.9f, 3.4f, cz + 1.2f, 6);
            MapDraw.B(k, cx + 0.9f, 1.2f, cz - 1.2f, cx + 1.5f, 3.4f, cz + 1.2f, 6);
            MapDraw.B(k, cx - 1.6f, 3.4f, cz - 1.4f, cx + 1.6f, 4.4f, cz + 1.4f, 6);
            MapDraw.B(k, cx - 0.8f, 2.4f, cz - 0.9f, cx + 0.8f, 3.4f, cz + 0.9f, 2);
        }
    }
}
