// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using UnityEngine;

namespace Strafth.Duels
{

    internal static class SubwayMap
    {
        public const float HalfX = 32f;

        public const float HalfZ = 14f;

        public const float WallH = 8f;

        public const float Ceiling = 18f;

        private const float Pit = -1.2f;

        private const float Hall = 4f;

        public const int Tile = 0;

        public const int Wall = 1;

        public const int Band = 2;

        public const int PitFloor = 3;

        public const int Rail = 4;

        public const int Wood = 5;

        public const int Train = 6;

        public const int Stripe = 7;

        public const int Glass = 8;

        public const int Dark = 9;

        public const int Edge = 10;

        public const int Light = 11;

        public const int Steel = 12;

        public const int Seat = 13;

        public const int Vending = 14;

        public const int Ceil = 15;

        public const int Kiosk = 16;

        public static readonly Color[][] Palette = new Color[17][]
        {
            MapDraw.P(0.7f, 0.68f, 0.64f, 0.62f, 0.6f, 0.57f),
            MapDraw.P(0.9f, 0.9f, 0.87f, 0.88f, 0.88f, 0.85f),
            MapDraw.P(0.2f, 0.42f, 0.6f, 0.18f, 0.38f, 0.55f),
            MapDraw.P(0.3f, 0.29f, 0.28f, 0.33f, 0.32f, 0.31f),
            MapDraw.P(0.55f, 0.56f, 0.58f, 0.4f, 0.4f, 0.42f),
            MapDraw.P(0.4f, 0.3f, 0.22f, 0.36f, 0.27f, 0.2f),
            MapDraw.P(0.82f, 0.83f, 0.84f, 0.76f, 0.77f, 0.78f),
            MapDraw.P(0.8f, 0.2f, 0.18f, 0.74f, 0.18f, 0.16f),
            MapDraw.P(0.26f, 0.34f, 0.42f, 0.24f, 0.31f, 0.38f),
            MapDraw.P(0.14f, 0.14f, 0.15f, 0.12f, 0.12f, 0.13f),
            MapDraw.P(0.92f, 0.76f, 0.2f, 0.3f, 0.3f, 0.3f),
            MapDraw.P(1f, 0.97f, 0.88f, 1f, 0.97f, 0.88f),
            MapDraw.P(0.58f, 0.6f, 0.63f, 0.52f, 0.54f, 0.57f),
            MapDraw.P(0.24f, 0.36f, 0.58f, 0.22f, 0.32f, 0.52f),
            MapDraw.P(0.7f, 0.2f, 0.22f, 0.64f, 0.18f, 0.2f),
            MapDraw.P(0.42f, 0.42f, 0.43f, 0.38f, 0.38f, 0.39f),
            MapDraw.P(0.24f, 0.46f, 0.36f, 0.22f, 0.42f, 0.33f)
        };

        public static readonly string[] Skins = new string[17]
        {
            "paving|grain", "bricks", "bricks", "rock", "metal", "wood", "paint", "paint", "glass", "metal",
            "hazard|metal", "plain+glow", "metal", "fabric", "paint", "slabs", "paint"
        };

        public static readonly Vector3[] Spawns = new Vector3[16]
        {
            new Vector3(-19f, 0f, -9.8f),
            new Vector3(19f, 0f, 9.8f),
            new Vector3(30f, 4f, -6f),
            new Vector3(-30f, 4f, 6f),
            new Vector3(-8f, 0f, -2f),
            new Vector3(8f, 0f, 2f),
            new Vector3(11f, 0f, -10.5f),
            new Vector3(-11f, 0f, 10.5f),
            new Vector3(-30f, -1.2f, -0.3f),
            new Vector3(30f, -1.2f, 0.3f),
            new Vector3(16f, 0f, -5.8f),
            new Vector3(-16f, 0f, 5.8f),
            new Vector3(-12f, 0f, -10.5f),
            new Vector3(12f, 0f, 10.5f),
            new Vector3(26.5f, 4f, 10.5f),
            new Vector3(-26.5f, 4f, -10.5f)
        };

        public static void Build(IMapSink sink)
        {
            MapDraw.S = sink;
            try
            {
                MapDraw.Boundary(32f, 14f, 8f, 18f, 1);
                MapDraw.B(0, -33f, 8f, -15f, 33f, 8.4f, 15f, 15);
                for (int i = 0; i <= 2; i += 2)
                {
                    Floor(i);
                    Track(i);
                    TrainCar(i);
                    Pillars(i);
                    TicketHall(i);
                    PlatformProps(i);
                    Walls(i);
                }
            }
            finally
            {
                MapDraw.S = null;
            }
        }

        private static void Floor(int k)
        {
            MapDraw.B(k, -32f, -1f, -14f, 32f, 0f, -4f, 0);
            MapDraw.B(k, -32f, -1f, -4.6f, 32f, 0.01f, -3.99f, 10);
            MapDraw.B(k, -32f, -1.6f, -4f, 32f, -1.2f, 0f, 3);
            MapDraw.Stairs(k, new Vector3(29.5f, -1.2f, -1.6f), new Vector3(29.5f, 0f, -3.9f), 2.5f, 0);
        }

        private static void Track(int k)
        {
            for (float num = -31.5f; num < 32f; num += 1.1f)
            {
                MapDraw.B(k, num, -1.2f, -3.1f, num + 0.25f, -1.12f, -0.9f, 5);
            }
            MapDraw.B(k, -32f, -1.2f, -2.8f, 32f, -1.0400001f, -2.7f, 4);
            MapDraw.B(k, -32f, -1.2f, -1.3f, 32f, -1.0400001f, -1.2f, 4);
        }

        private static void TrainCar(int k)
        {
            float[] array = new float[2] { -13.5f, -2f };
            foreach (float num in array)
            {
                MapDraw.B(k, num - 1.2f, -1.0400001f, -3.1000001f, num + 1.2f, -0.3f, -0.90000004f, 9);
            }
            MapDraw.B(k, -16f, -0.3f, -3.4f, 2f, 0f, -0.6f, 6);
            MapDraw.WallX(k, -16f, 2f, -3.4f, -3.2800002f, 0f, 2.6f, 6, -13.5f, -11.5f, 0f, 2.1f, -8f, -6f, 0f, 2.1f, -2.5f, -0.5f, 0f, 2.1f);
            MapDraw.WallX(k, -16f, 2f, -0.72f, -0.6f, 0f, 2.6f, 6);
            MapDraw.B(k, -16f, 0f, -3.2800002f, -15.88f, 2.6f, -0.72f, 6);
            MapDraw.B(k, 1.88f, 0f, -3.2800002f, 2f, 2.6f, -0.72f, 6);
            MapDraw.B(k, -16.05f, 2.6f, -3.45f, 2.05f, 2.8999999f, -0.55f, 6);
            Vector2[] array2 = new Vector2[4]
            {
                new Vector2(-15.6f, -13.6f),
                new Vector2(-11.4f, -8.1f),
                new Vector2(-5.9f, -2.6f),
                new Vector2(-0.4f, 1.6f)
            };
            for (int i = 0; i < array2.Length; i++)
            {
                Vector2 vector = array2[i];
                MapDraw.B(k, vector.x, 1f, -3.43f, vector.y, 1.9f, -3.4f, 8);
                MapDraw.B(k, vector.x, 1f, -0.6f, vector.y, 1.9f, -0.57000005f, 8);
            }
            MapDraw.B(k, -16f, 0.55f, -0.6f, 2f, 0.75f, -0.56f, 7);
            array2 = new Vector2[4]
            {
                new Vector2(-15.8f, -13.6f),
                new Vector2(-11.4f, -8.1f),
                new Vector2(-5.9f, -2.6f),
                new Vector2(-0.4f, 1.6f)
            };
            for (int i = 0; i < array2.Length; i++)
            {
                Vector2 vector2 = array2[i];
                MapDraw.B(k, vector2.x, 0.55f, -3.44f, vector2.y, 0.75f, -3.4f, 7);
            }
            MapDraw.B(k, -15.5f, 0f, -1.22f, 1.5f, 0.45f, -0.72f, 13);
            array = new float[3] { -12.5f, -7f, -1.5f };
            foreach (float num2 in array)
            {
                MapDraw.B(k, num2 - 0.04f, 0f, -2.24f, num2 + 0.04f, 2.6f, -2.16f, 12);
            }
        }

        private static void Pillars(int k)
        {
            for (float num = -28f; num <= 28f; num += 8f)
            {
                if (!(Mathf.Abs(num) > 23f))
                {
                    MapDraw.B(k, num - 0.35f, 0f, -7.35f, num + 0.35f, 8f, -6.65f, 1);
                    MapDraw.B(k, num - 0.4f, 0f, -7.4f, num + 0.4f, 1f, -6.6f, 2);
                }
            }
        }

        private static void PlatformProps(int k)
        {
            float[] array = new float[3] { -27f, -4f, 8f };
            foreach (float num in array)
            {
                MapDraw.B(k, num - 1.2f, 0f, -12.4f, num + 1.2f, 0.45f, -11.9f, 5);
                MapDraw.B(k, num - 1.2f, 0.45f, -12.4f, num + 1.2f, 0.95f, -12.3f, 5);
            }
            MapDraw.B(k, -12f, 0f, -14f, -10.8f, 2f, -13.2f, 14);
            MapDraw.B(k, -10.6f, 0f, -14f, -9.4f, 2f, -13.2f, 14);
            MapDraw.B(k, 2.6f, 0f, -13.6f, 3.2f, 1f, -13f, 12);
            MapDraw.B(k, -1.5f, 0f, -12f, 1.5f, 2.6f, -9.5f, 16);
            MapDraw.B(k, -1.7f, 2.6f, -12.2f, 1.7f, 2.8f, -9.3f, 1);
            array = new float[2] { -14f, 17f };
            foreach (float num2 in array)
            {
                MapDraw.B(k, num2 - 0.7f, 0f, -9.6f, num2 + 0.7f, 1.9f, -9.4f, 2);
                MapDraw.B(k, num2 - 0.75f, 0f, -9.7f, num2 - 0.65f, 1.95f, -9.3f, 12);
                MapDraw.B(k, num2 + 0.65f, 0f, -9.7f, num2 + 0.75f, 1.95f, -9.3f, 12);
            }
            for (float num3 = -28f; num3 < 24f; num3 += 6f)
            {
                MapDraw.B(k, num3, 7.85f, -10.2f, num3 + 3f, 8f, -9.8f, 11);
            }
            MapDraw.B(k, -8.05f, 3f, -7.05f, -7.95f, 8f, -6.95f, 12);
            MapDraw.B(k, -9.5f, 2.6f, -7.1f, -6.5f, 3.2f, -6.9f, 2);
        }

        private static void Walls(int k)
        {
            MapDraw.B(k, -32f, 1.2f, -14f, 32f, 1.6f, -13.95f, 2);
            MapDraw.B(k, 31.95f, -1.2f, -3.9f, 32f, 2.4f, 0f, 9);
            float[] array = new float[2] { -18f, 4f };
            foreach (float num in array)
            {
                MapDraw.B(k, num, 2.8f, -14f, num + 5f, 3.8f, -13.94f, 2);
            }
        }

        private static void TicketHall(int k)
        {
            MapDraw.B(k, 24f, 3.7f, -14f, 32f, 4f, 14f, 0);
            float[] array = new float[4] { -13f, -4.6f, 4.6f, 13f };
            foreach (float num in array)
            {
                MapDraw.B(k, 24.1f, 0f, num - 0.3f, 24.7f, 3.7f, num + 0.3f, 1);
            }
            MapDraw.Stairs(k, new Vector3(14f, 0f, -12.75f), new Vector3(24f, 4f, -12.75f), 2.5f, 0);
            MapDraw.Stairs(k, new Vector3(14f, 0f, 12.75f), new Vector3(24f, 4f, 12.75f), 2.5f, 0);
            MapDraw.RailZ(k, -11.4f, 11.4f, 24.05f, 4f, 12);
            for (float num2 = -14f; num2 < 13.5f; num2 += 2.4f)
            {
                MapDraw.B(k, 27.8f, 4f, num2, 28.2f, 5f, num2 + 1.1f, 12);
            }
            MapDraw.B(k, 29.6f, 4f, -2f, 31.6f, 5.1f, 2f, 16);
            MapDraw.B(k, 29.6f, 5.1f, -2f, 31.6f, 6.4f, 2f, 8);
            MapDraw.B(k, 29.5f, 6.4f, -2.1f, 31.7f, 6.6f, 2.1f, 16);
            MapDraw.B(k, 31.2f, 4f, -10f, 32f, 6f, -8.8f, 14);
            for (float num3 = -12f; num3 < 12f; num3 += 6f)
            {
                MapDraw.B(k, 27f, 7.85f, num3, 29f, 8f, num3 + 0.4f, 11);
            }
        }
    }
}
