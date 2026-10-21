// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using UnityEngine;

namespace Strafth.Duels
{

    internal static class RooftopsMap
    {
        public const float HalfX = 30f;

        public const float HalfZ = 30f;

        public const float WallH = 12f;

        public const float Ceiling = 18f;

        public const int Asphalt = 0;

        public const int Sidewalk = 1;

        public const int Line = 2;

        public const int Brick = 3;

        public const int Plaster = 4;

        public const int Concrete = 5;

        public const int Glass = 6;

        public const int Roof = 7;

        public const int Metal = 8;

        public const int Wood = 9;

        public const int Red = 10;

        public const int Blue = 11;

        public const int Yellow = 12;

        public const int Tire = 13;

        public const int Dark = 14;

        public const int Green = 15;

        public const int Tank = 16;

        public const int Awning = 17;

        public static readonly Color[][] Palette = new Color[18][]
        {
            MapDraw.P(0.24f, 0.25f, 0.27f, 0.28f, 0.28f, 0.29f),
            MapDraw.P(0.66f, 0.65f, 0.62f, 0.58f, 0.57f, 0.54f),
            MapDraw.P(0.92f, 0.92f, 0.9f, 0.92f, 0.92f, 0.9f),
            MapDraw.P(0.62f, 0.34f, 0.27f, 0.58f, 0.31f, 0.25f),
            MapDraw.P(0.8f, 0.76f, 0.68f, 0.76f, 0.72f, 0.64f),
            MapDraw.P(0.62f, 0.62f, 0.61f, 0.56f, 0.56f, 0.55f),
            MapDraw.P(0.26f, 0.34f, 0.42f, 0.24f, 0.31f, 0.38f),
            MapDraw.P(0.36f, 0.36f, 0.37f, 0.4f, 0.4f, 0.41f),
            MapDraw.P(0.48f, 0.5f, 0.53f, 0.43f, 0.45f, 0.48f),
            MapDraw.P(0.58f, 0.43f, 0.28f, 0.53f, 0.39f, 0.25f),
            MapDraw.P(0.7f, 0.18f, 0.15f, 0.64f, 0.16f, 0.13f),
            MapDraw.P(0.22f, 0.36f, 0.62f, 0.2f, 0.32f, 0.56f),
            MapDraw.P(0.92f, 0.74f, 0.2f, 0.88f, 0.7f, 0.18f),
            MapDraw.P(0.09f, 0.09f, 0.1f, 0.09f, 0.09f, 0.1f),
            MapDraw.P(0.18f, 0.18f, 0.2f, 0.16f, 0.16f, 0.18f),
            MapDraw.P(0.24f, 0.44f, 0.3f, 0.21f, 0.39f, 0.27f),
            MapDraw.P(0.5f, 0.38f, 0.28f, 0.46f, 0.35f, 0.26f),
            MapDraw.P(0.2f, 0.42f, 0.36f, 0.18f, 0.38f, 0.33f)
        };

        public static readonly string[] Skins = new string[18]
        {
            "asphalt", "paving|grain", "grain", "bricks", "grain", "slabs|grain", "glass", "asphalt", "metal|metal", "planks",
            "paint", "paint", "paint", "tire", "metal", "paint", "planks", "awning"
        };

        public static readonly Vector3[] Spawns = new Vector3[16]
        {
            new Vector3(-22f, 0.15f, -11f),
            new Vector3(22f, 0.15f, 11f),
            new Vector3(25f, 4f, -22f),
            new Vector3(-25f, 4f, 22f),
            new Vector3(-21f, 10f, -24f),
            new Vector3(21f, 10f, 24f),
            new Vector3(3f, 4f, -20f),
            new Vector3(-3f, 4f, 20f),
            new Vector3(-27f, 0f, -2f),
            new Vector3(27f, 0f, 2f),
            new Vector3(-9f, 7f, -22f),
            new Vector3(9f, 7f, 22f),
            new Vector3(9f, 0.15f, -28f),
            new Vector3(-9f, 0.15f, 28f),
            new Vector3(16f, 0.15f, -11.5f),
            new Vector3(-16f, 0.15f, 11.5f)
        };

        private const float Walk = 6f;

        public static void Build(IMapSink sink)
        {
            MapDraw.S = sink;
            try
            {
                MapDraw.B(0, -30f, -1f, -30f, 30f, 0f, 30f, 0);
                MapDraw.Boundary(30f, 30f, 12f, 18f, 3);
                Street();
                Footbridge();
                for (int i = 0; i <= 2; i += 2)
                {
                    Sidewalks(i);
                    Buildings(i);
                    Climbs(i);
                    Props(i);
                }
            }
            finally
            {
                MapDraw.S = null;
            }
        }

        private static void Street()
        {
            for (float num = -28f; num < 28f; num += 4f)
            {
                MapDraw.B(0, num, 0f, -0.08f, num + 2f, 0.01f, 0.08f, 2);
            }
            float[] array = new float[2] { -24f, 24f };
            foreach (float num2 in array)
            {
                for (float num3 = -5.2f; num3 < 5.2f; num3 += 1.2f)
                {
                    MapDraw.B(0, num2 - 1.5f, 0f, num3, num2 + 1.5f, 0.01f, num3 + 0.6f, 2);
                }
            }
        }

        private static void Footbridge()
        {
            MapDraw.B(0, -1.5f, 3.7f, -14f, 1.5f, 4f, 14f, 8);
            MapDraw.RailZ(0, -14f, 14f, -1.45f, 4f, 8);
            MapDraw.RailZ(0, -14f, 14f, 1.45f, 4f, 8);
            float[] array = new float[2] { -6.5f, 6.5f };
            foreach (float num in array)
            {
                float[] array2 = new float[2] { -1.35f, 1.35f };
                foreach (float num2 in array2)
                {
                    MapDraw.B(0, num2 - 0.15f, 0f, num - 0.15f, num2 + 0.15f, 3.7f, num + 0.15f, 8);
                }
            }
        }

        private static void Sidewalks(int k)
        {
            MapDraw.B(k, -30f, 0f, -14f, 30f, 0.15f, -6f, 1);
            MapDraw.B(k, -30f, 0f, -30f, 30f, 0.15f, -26f, 1);
        }

        private static void Block(int k, float x0, float z0, float x1, float z1, float h, int walls)
        {
            MapDraw.B(k, x0, 0f, z0, x1, h, z1, walls);
            MapDraw.B(k, x0 + 0.01f, h, z0 + 0.01f, x1 - 0.01f, h + 0.02f, z1 - 0.01f, 7);
            MapDraw.B(k, x0, h, z0, x1, h + 0.25f, z0 + 0.2f, walls);
            MapDraw.B(k, x0, h, z1 - 0.2f, x1, h + 0.25f, z1, walls);
            MapDraw.B(k, x0, h, z0 + 0.2f, x0 + 0.2f, h + 0.25f, z1 - 0.2f, walls);
            MapDraw.B(k, x1 - 0.2f, h, z0 + 0.2f, x1, h + 0.25f, z1 - 0.2f, walls);
            for (float num = 1.2f; num + 1.4f < h - 0.3f; num += 3f)
            {
                for (float num2 = x0 + 1f; num2 + 1.2f <= x1 - 0.8f; num2 += 2.6f)
                {
                    MapDraw.B(k, num2, num, z1, num2 + 1.2f, num + 1.4f, z1 + 0.04f, 6);
                    MapDraw.B(k, num2, num, z0 - 0.04f, num2 + 1.2f, num + 1.4f, z0, 6);
                }
                for (float num3 = z0 + 1f; num3 + 1.2f <= z1 - 0.8f; num3 += 2.6f)
                {
                    MapDraw.B(k, x0 - 0.04f, num, num3, x0, num + 1.4f, num3 + 1.2f, 6);
                    MapDraw.B(k, x1, num, num3, x1 + 0.04f, num + 1.4f, num3 + 1.2f, 6);
                }
            }
        }

        private static void Buildings(int k)
        {
            Block(k, -27f, -26f, -16f, -14f, 10f, 3);
            Block(k, -14f, -26f, -4f, -16f, 7f, 4);
            Block(k, -2f, -26f, 8f, -14f, 4f, 5);
            Block(k, 10f, -26f, 20f, -18f, 7f, 3);
            Block(k, 22f, -26f, 28f, -10f, 4f, 4);
            float[] array = new float[2] { -25.2f, -22.8f };
            foreach (float num in array)
            {
                float[] array2 = new float[2] { -24.4f, -22f };
                foreach (float num2 in array2)
                {
                    MapDraw.B(k, num - 0.15f, 10f, num2 - 0.15f, num + 0.15f, 12.5f, num2 + 0.15f, 9);
                }
            }
            MapDraw.B(k, -25.6f, 12.5f, -24.8f, -22.4f, 12.7f, -21.6f, 9);
            MapDraw.B(k, -25.4f, 12.7f, -24.6f, -22.6f, 15.1f, -21.8f, 16);
            MapDraw.B(k, -20f, 10f, -19f, -18f, 11.2f, -17f, 14);
            MapDraw.B(k, -12.5f, 7f, -20f, -10.5f, 8.2f, -18f, 14);
            MapDraw.B(k, 14f, 7f, -25f, 18.5f, 9.4f, -22f, 5);
            MapDraw.B(k, 11f, 0f, -16f, 20f, 3.4f, -15.7f, 5);
            MapDraw.B(k, 11f, 0f, -15.7f, 11.3f, 3.4f, -10f, 5);
            MapDraw.B(k, 19.7f, 0f, -15.7f, 20f, 3.4f, -10f, 5);
            MapDraw.B(k, 11f, 3.4f, -16f, 20f, 3.7f, -10f, 7);
            MapDraw.B(k, 11.3f, 2.6f, -10.3f, 19.7f, 3.4f, -10f, 5);
            Car(k, 15.5f, -13.2f, alongX: true, 10);
            MapDraw.Ramp(k, new Vector3(-21.5f, 3.2f, -14f), new Vector3(-21.5f, 2.8f, -12.6f), 9f, 0.08f, 17);
        }

        private static void Climbs(int k)
        {
            MapDraw.Stairs(k, new Vector3(8f, 0.15f, -13.1f), new Vector3(1.5f, 4f, -13.1f), 1.6f, 8);
            MapDraw.B(k, -1.5f, 3.7f, -14f, 1.5f, 4f, -12.3f, 8);
            MapDraw.Stairs(k, new Vector3(5f, 4f, -23f), new Vector3(-1.9f, 7f, -23f), 1.6f, 8);
            MapDraw.B(k, -4f, 6.85f, -23.8f, -2f, 7f, -22.2f, 9);
            MapDraw.Stairs(k, new Vector3(-6f, 7f, -24f), new Vector3(-13.9f, 10f, -24f), 1.6f, 8);
            MapDraw.B(k, -16f, 9.85f, -24.8f, -14f, 10f, -23.2f, 9);
            MapDraw.Stairs(k, new Vector3(21f, 0f, -9f), new Vector3(21f, 4f, -16f), 2f, 8);
            MapDraw.Stairs(k, new Vector3(25f, 4f, -12f), new Vector3(25f, 7f, -19f), 1.6f, 8);
            MapDraw.B(k, 22.2f, 6.7f, -22f, 27.8f, 7f, -19f, 8);
            float[] array = new float[2] { 22.5f, 27.5f };
            foreach (float num in array)
            {
                float[] array2 = new float[2] { -21.7f, -19.3f };
                foreach (float num2 in array2)
                {
                    MapDraw.B(k, num - 0.12f, 4f, num2 - 0.12f, num + 0.12f, 6.7f, num2 + 0.12f, 8);
                }
            }
            MapDraw.B(k, 20f, 6.85f, -21.6f, 22.2f, 7f, -19.4f, 9);
            MapDraw.Stairs(k, new Vector3(-14.5f, 0.15f, -26.9f), new Vector3(-4.6f, 7f, -26.9f), 1.4f, 8);
        }

        private static void Car(int k, float cx, float cz, bool alongX, int paint)
        {
            if (alongX)
            {
                MapDraw.B(k, cx - 2.3f, 0.42f, cz - 0.95f, cx + 2.3f, 1.15f, cz + 0.95f, paint);
                MapDraw.B(k, cx - 1.1f, 1.15f, cz - 0.95f + 0.1f, cx + 1f, 1.8f, cz + 0.95f - 0.1f, 6);
                MapDraw.B(k, cx - 1.15f, 1.8f, cz - 0.95f + 0.06f, cx + 1.05f, 1.9f, cz + 0.95f - 0.06f, paint);
                float[] array = new float[2]
                {
                    cx - 1.5f,
                    cx + 1.5f
                };
                foreach (float num in array)
                {
                    MapDraw.B(k, num - 0.38f, 0f, cz - 0.95f - 0.04f, num + 0.38f, 0.76f, cz - 0.95f + 0.25f, 13);
                    MapDraw.B(k, num - 0.38f, 0f, cz + 0.95f - 0.25f, num + 0.38f, 0.76f, cz + 0.95f + 0.04f, 13);
                }
            }
        }

        private static void Props(int k)
        {
            Car(k, -18f, -4.5f, alongX: true, 11);
            Car(k, 6f, -4.5f, alongX: true, 12);
            Car(k, -6f, -1.6f, alongX: true, 10);
            MapDraw.B(k, -10.4f, 0.15f, -9.2f, -6.6f, 2.6f, -9f, 6);
            MapDraw.B(k, -10.6f, 2.6f, -9.4f, -6.4f, 2.75f, -7.4f, 8);
            MapDraw.B(k, -10.5f, 0.15f, -9.2f, -10.4f, 2.6f, -7.6f, 8);
            MapDraw.B(k, -6.6f, 0.15f, -9.2f, -6.5f, 2.6f, -7.6f, 8);
            MapDraw.B(k, -10f, 0.15f, -8.95f, -7f, 0.6f, -8.5f, 9);
            MapDraw.B(k, 23f, 0.15f, -8f, 25.5f, 2.5f, -6.5f, 15);
            MapDraw.B(k, 22.8f, 2.5f, -8.2f, 25.7f, 2.7f, -6.2f, 17);
            MapDraw.B(k, -15.6f, 0f, -21f, -14.4f, 1.3f, -18.6f, 15);
            MapDraw.B(k, 8.4f, 0f, -24f, 9.6f, 1.2f, -22.8f, 9);
            MapDraw.B(k, 3f, 0.15f, -29.4f, 5.4f, 1.4f, -28.2f, 15);
            MapDraw.B(k, -21f, 0.15f, -29.5f, -19.8f, 1.35f, -28.3f, 9);
            float[] array = new float[3] { -13f, 9f, 26.5f };
            foreach (float num in array)
            {
                MapDraw.B(k, num - 0.1f, 0.15f, -6.6f, num + 0.1f, 5f, -6.4f, 14);
                MapDraw.B(k, num - 0.1f, 5f, -6.6f, num + 0.1f, 5.1f, -5.6f, 14);
                MapDraw.B(k, num - 0.25f, 4.8f, -5.8f, num + 0.25f, 5f, -5.4f, 6);
            }
            MapDraw.B(k, -2.5f, 0.15f, -7f, -2.2f, 0.9f, -6.7f, 10);
        }
    }
}
