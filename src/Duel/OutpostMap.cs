// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using UnityEngine;

namespace Strafth.Duels
{

    internal static class OutpostMap
    {
        public const float HalfX = 32f;

        public const float HalfZ = 28f;

        public const float WallH = 5f;

        public const float Ceiling = 18f;

        public const int Sand = 0;

        public const int Concrete = 1;

        public const int Line = 2;

        public const int Shed = 3;

        public const int Roof = 4;

        public const int Sandbag = 5;

        public const int Olive = 6;

        public const int Wood = 7;

        public const int Metal = 8;

        public const int Glass = 9;

        public const int Dark = 10;

        public const int Tire = 11;

        public const int Net = 12;

        public const int Drum = 13;

        public const int Floor = 14;

        public const int Bunk = 15;

        public const int Light = 16;

        public static readonly Color[][] Palette = new Color[17][]
        {
            MapDraw.P(0.8f, 0.69f, 0.5f, 0.7f, 0.6f, 0.43f),
            MapDraw.P(0.66f, 0.65f, 0.61f, 0.58f, 0.57f, 0.53f),
            MapDraw.P(0.92f, 0.88f, 0.76f, 0.92f, 0.88f, 0.76f),
            MapDraw.P(0.56f, 0.55f, 0.46f, 0.52f, 0.51f, 0.42f),
            MapDraw.P(0.44f, 0.45f, 0.4f, 0.4f, 0.41f, 0.36f),
            MapDraw.P(0.66f, 0.59f, 0.44f, 0.6f, 0.53f, 0.39f),
            MapDraw.P(0.38f, 0.42f, 0.27f, 0.34f, 0.38f, 0.24f),
            MapDraw.P(0.56f, 0.42f, 0.27f, 0.51f, 0.38f, 0.24f),
            MapDraw.P(0.52f, 0.54f, 0.56f, 0.47f, 0.49f, 0.51f),
            MapDraw.P(0.28f, 0.34f, 0.38f, 0.25f, 0.31f, 0.35f),
            MapDraw.P(0.18f, 0.18f, 0.18f, 0.16f, 0.16f, 0.16f),
            MapDraw.P(0.09f, 0.09f, 0.1f, 0.09f, 0.09f, 0.1f),
            MapDraw.P(0.36f, 0.4f, 0.26f, 0.33f, 0.37f, 0.24f),
            MapDraw.P(0.4f, 0.3f, 0.22f, 0.36f, 0.27f, 0.2f),
            MapDraw.P(0.48f, 0.47f, 0.44f, 0.44f, 0.43f, 0.4f),
            MapDraw.P(0.42f, 0.46f, 0.32f, 0.38f, 0.42f, 0.29f),
            MapDraw.P(1f, 0.55f, 0.2f, 1f, 0.45f, 0.15f)
        };

        public static readonly string[] Skins = new string[17]
        {
            "dirt", "slabs|grain", "grain", "corrugated", "corrugated", "fabric", "paint", "wood", "metal", "glass",
            "metal", "tire", "leaves", "rust", "slabs", "fabric", "plain+glow"
        };

        public static readonly Vector3[] Spawns = new Vector3[16]
        {
            new Vector3(12f, 0.05f, -20f),
            new Vector3(-12f, 0.05f, 20f),
            new Vector3(-13f, 0.1f, -22.5f),
            new Vector3(13f, 0.1f, 22.5f),
            new Vector3(-26f, 0f, -10f),
            new Vector3(26f, 0f, 10f),
            new Vector3(19f, 0f, -1f),
            new Vector3(-19f, 0f, 1f),
            new Vector3(0f, 0.15f, -4.2f),
            new Vector3(0f, 0.15f, 4.2f),
            new Vector3(6f, 3.8f, -24f),
            new Vector3(-6f, 3.8f, 24f),
            new Vector3(28f, 0f, -18f),
            new Vector3(-28f, 0f, 18f),
            new Vector3(-28.5f, 5f, -24.5f),
            new Vector3(28.5f, 5f, 24.5f)
        };

        private const float HX0 = 2f;

        private const float HX1 = 22f;

        private const float HZ0 = -26f;

        private const float HZ1 = -12f;

        private const float T = 0.3f;

        private const float HH = 6f;

        private const float Mez = 3.8f;

        public static void Build(IMapSink sink)
        {
            MapDraw.S = sink;
            try
            {
                MapDraw.B(0, -32f, -1f, -28f, 32f, 0f, 28f, 0);
                MapDraw.Boundary(32f, 28f, 5f, 18f, 1);
                Helipad();
                for (int i = 0; i <= 2; i += 2)
                {
                    Hangar(i);
                    Barracks(i);
                    Tower(i);
                    Bunker(i);
                    Yard(i);
                }
            }
            finally
            {
                MapDraw.S = null;
            }
        }

        private static void GableK(int k, float x0, float x1, float z0, float z1, float apexZ, float y0, float y1, int m)
        {
            Vector3 vector = MapDraw.Turn(new Vector3(x0, 0f, z0), k);
            Vector3 vector2 = MapDraw.Turn(new Vector3(x1, 0f, z1), k);
            Vector3 vector3 = MapDraw.Turn(new Vector3(0f, 0f, apexZ), k);
            MapDraw.S.Gable(Mathf.Min(vector.x, vector2.x), Mathf.Max(vector.x, vector2.x), Mathf.Min(vector.z, vector2.z), Mathf.Max(vector.z, vector2.z), vector3.z, y0, y1, m);
        }

        private static void Helipad()
        {
            MapDraw.S.Octagon(Vector3.zero, 6f, 0f, 0.15f, 1);
            MapDraw.B(0, -1.6f, 0.15f, -2f, -1f, 0.16f, 2f, 2);
            MapDraw.B(0, 1f, 0.15f, -2f, 1.6f, 0.16f, 2f, 2);
            MapDraw.B(0, -1f, 0.15f, -0.3f, 1f, 0.16f, 0.3f, 2);
            for (int i = 0; i < 8; i++)
            {
                float f = (22.5f + 45f * (float)i) * (MathF.PI / 180f);
                float num = Mathf.Sin(f) * 5.4f;
                float num2 = Mathf.Cos(f) * 5.4f;
                MapDraw.B(0, num - 0.15f, 0.15f, num2 - 0.15f, num + 0.15f, 0.3f, num2 + 0.15f, 16);
            }
        }

        private static void Hangar(int k)
        {
            MapDraw.B(k, 2.01f, 0f, -25.99f, 21.99f, 0.05f, -12.01f, 14);
            MapDraw.WallX(k, 2f, 22f, -12.3f, -12f, 0f, 6f, 3, 6f, 18f, 0f, 5.2f);
            MapDraw.WallX(k, 2f, 22f, -26f, -25.7f, 0f, 6f, 3, 19f, 20.4f, 0f, 2.4f);
            MapDraw.WallZ(k, -25.7f, -12.3f, 2f, 2.3f, 0f, 6f, 3, -16f, -14.6f, 0f, 2.4f, -21f, -18f, 3.6f, 4.8f);
            MapDraw.WallZ(k, -25.7f, -12.3f, 21.7f, 22f, 0f, 6f, 3, -22f, -20.6f, 0f, 2.4f, -17f, -14f, 3.6f, 4.8f);
            MapDraw.Ramp(k, new Vector3(12f, 5.95f, -11.6f), new Vector3(12f, 8.2f, -19f), 20.8f, 0.25f, 4);
            MapDraw.Ramp(k, new Vector3(12f, 5.95f, -26.4f), new Vector3(12f, 8.2f, -19f), 20.8f, 0.25f, 4);
            GableK(k, 2f, 2.3f, -26f, -12f, -19f, 6f, 8f, 3);
            GableK(k, 21.7f, 22f, -26f, -12f, -19f, 6f, 8f, 3);
            MapDraw.B(k, 5.8f, 5.2f, -12.6f, 18.2f, 5.9f, -12.3f, 10);
            MapDraw.B(k, 2.3f, 3.5f, -25.7f, 10f, 3.8f, -22.5f, 8);
            MapDraw.B(k, 9.7f, 0f, -22.8f, 10f, 3.5f, -22.5f, 8);
            MapDraw.B(k, 2.4f, 0f, -22.8f, 2.7f, 3.5f, -22.5f, 8);
            MapDraw.RailX(k, 2.3f, 9.9f, -22.55f, 3.8f, 8);
            MapDraw.Stairs(k, new Vector3(16f, 0.05f, -24.2f), new Vector3(10f, 3.8f, -24.2f), 1.4f, 8);
            MapDraw.B(k, 3f, 3.8f, -25.6f, 5.4f, 4.6f, -24.6f, 7);
            MapDraw.B(k, 7.2f, 3.8f, -25.6f, 8.4f, 5.6f, -25f, 6);
            MapDraw.B(k, 17f, 0.6f, -18f, 19.2f, 2.4f, -15.6f, 6);
            MapDraw.B(k, 17.6f, 1.6f, -18.02f, 18.8f, 2.2f, -18f, 9);
            MapDraw.B(k, 11.6f, 0.6f, -18f, 17f, 1.2f, -15.6f, 6);
            MapDraw.B(k, 11.6f, 1.2f, -18f, 17f, 2.9f, -15.6f, 12);
            float[] array = new float[3] { 12.6f, 15.6f, 18.3f };
            foreach (float num in array)
            {
                MapDraw.B(k, num - 0.45f, 0f, -18.05f, num + 0.45f, 0.9f, -17.7f, 11);
                MapDraw.B(k, num - 0.45f, 0f, -15.900001f, num + 0.45f, 0.9f, -15.55f, 11);
            }
            MapDraw.B(k, 3f, 0.05f, -20.5f, 4.4f, 1.45f, -19.1f, 7);
            MapDraw.B(k, 3f, 0.05f, -18.9f, 4.4f, 1.45f, -17.5f, 7);
            MapDraw.B(k, 3.1f, 1.45f, -20.3f, 4.3f, 2.65f, -19.1f, 7);
            MapDraw.B(k, 7.5f, 0.05f, -15.8f, 9f, 1.3f, -14.4f, 13);
            MapDraw.B(k, 2f, 0f, -12f, 22f, 0.04f, -9f, 1);
        }

        private static void Barracks(int k)
        {
            MapDraw.B(k, -24f, -0.5f, -26f, -10f, 0.1f, -19f, 14);
            MapDraw.WallX(k, -24f, -10f, -19.3f, -19f, 0.1f, 3.2f, 3, -18f, -16.6f, 0.1f, 2.4f, -22.5f, -21f, 1.1f, 2.2f, -14f, -12.5f, 1.1f, 2.2f);
            MapDraw.WallX(k, -24f, -10f, -26f, -25.7f, 0.1f, 3.2f, 3, -20f, -18.5f, 1.1f, 2.2f, -14f, -12.5f, 1.1f, 2.2f);
            MapDraw.WallZ(k, -25.7f, -19.3f, -24f, -23.7f, 0.1f, 3.2f, 3, -23.3f, -21.9f, 0.1f, 2.4f);
            MapDraw.WallZ(k, -25.7f, -19.3f, -10.3f, -10f, 0.1f, 3.2f, 3);
            MapDraw.B(k, -24.2f, 3.2f, -26.2f, -9.8f, 3.5f, -18.8f, 4);
            float[] array = new float[3] { -22.8f, -19f, -15.2f };
            foreach (float num in array)
            {
                MapDraw.B(k, num - 0.5f, 0.1f, -25.7f, num + 0.5f, 1.7f, -23.7f, 15);
            }
            MapDraw.B(k, -11.6f, 0.1f, -22.5f, -10.3f, 2.1f, -21.9f, 6);
            MapDraw.B(k, -11.6f, 0.1f, -21.7f, -10.3f, 2.1f, -21.1f, 6);
            MapDraw.B(k, -17f, 0.1f, -21.8f, -15.4f, 0.85f, -20.8f, 7);
            MapDraw.B(k, -17.5f, 3.5f, -19.2f, -13f, 4.4f, -18.6f, 5);
            MapDraw.B(k, -17.5f, 3.5f, -21.800001f, -16.9f, 4.4f, -19.2f, 5);
            MapDraw.B(k, -22.2f, 3.5f, -25.6f, -19.6f, 4.4f, -25f, 5);
            MapDraw.Stairs(k, new Vector3(-8.8f, 0f, -18.8f), new Vector3(-8.8f, 3.5f, -24.6f), 1.4f, 8);
        }

        private static void Tower(int k)
        {
            float[] array = new float[2] { -30.3f, -26.7f };
            foreach (float num in array)
            {
                float[] array2 = new float[2] { -26.3f, -22.7f };
                foreach (float num2 in array2)
                {
                    MapDraw.B(k, num - 0.15f, 0f, num2 - 0.15f, num + 0.15f, 7.4f, num2 + 0.15f, 7);
                }
            }
            MapDraw.B(k, -30.5f, 4.75f, -26.5f, -26.5f, 5f, -22.5f, 7);
            MapDraw.B(k, -30.8f, 7.4f, -26.8f, -26.2f, 7.6f, -22.2f, 4);
            MapDraw.B(k, -30.5f, 5f, -26.5f, -26.5f, 6f, -26.38f, 7);
            MapDraw.B(k, -30.5f, 5f, -26.38f, -30.38f, 6f, -22.5f, 7);
            MapDraw.B(k, -26.62f, 5f, -26.38f, -26.5f, 6f, -22.5f, 7);
            MapDraw.B(k, -30.38f, 5f, -22.62f, -29.3f, 6f, -22.5f, 7);
            MapDraw.B(k, -27.7f, 5f, -22.62f, -26.62f, 6f, -22.5f, 7);
            MapDraw.Stairs(k, new Vector3(-28.5f, 0f, -14f), new Vector3(-28.5f, 5f, -22.5f), 1.4f, 7);
            MapDraw.B(k, -29.9f, 5f, -26f, -29.1f, 5.6f, -25.2f, 8);
        }

        private static void Bunker(int k)
        {
            MapDraw.WallX(k, 14f, 24f, -3.8f, -3f, 0f, 2.4f, 1, 15f, 17.5f, 1.4f, 2f, 19.5f, 22.5f, 1.4f, 2f);
            MapDraw.WallX(k, 14f, 24f, -8f, -7.2f, 0f, 2.4f, 1);
            MapDraw.WallZ(k, -7.2f, -3.8f, 14f, 14.8f, 0f, 2.4f, 1, -6.4f, -4.6f, 0f, 2.2f);
            MapDraw.WallZ(k, -7.2f, -3.8f, 23.2f, 24f, 0f, 2.4f, 1);
            MapDraw.B(k, 13.7f, 2.4f, -8.3f, 24.3f, 3f, -2.7f, 1);
            MapDraw.Stairs(k, new Vector3(28f, 0f, -5.5f), new Vector3(24.3f, 3f, -5.5f), 1.6f, 5);
            MapDraw.B(k, 14f, 3f, -3.3f, 19f, 3.7f, -2.7f, 5);
            MapDraw.B(k, 20.5f, 3f, -3.3f, 24f, 3.7f, -2.7f, 5);
            MapDraw.B(k, 20f, 0f, -7f, 21.4f, 0.9f, -6.2f, 6);
            MapDraw.B(k, 16.4f, 0f, -6.6f, 17.6f, 0.8f, -5.4f, 7);
        }

        private static void Yard(int k)
        {
            MapDraw.B(k, -16f, 0f, -9f, -12f, 1.1f, -8.4f, 5);
            MapDraw.B(k, -16f, 0f, -8.4f, -15.4f, 1.1f, -6.4f, 5);
            MapDraw.B(k, -12.6f, 0f, -8.4f, -12f, 1.1f, -6.4f, 5);
            MapDraw.B(k, 5f, 0f, -6.3f, 9f, 1.1f, -5.7f, 5);
            MapDraw.B(k, 26f, 0f, -14.6f, 29.5f, 1.1f, -14f, 5);
            Vector2[] array = new Vector2[3]
            {
                new Vector2(-6f, -10.5f),
                new Vector2(-28f, -4f),
                new Vector2(24f, -11f)
            };
            for (int i = 0; i < array.Length; i++)
            {
                Vector2 vector = array[i];
                MapDraw.B(k, vector.x - 1.4f, 0f, vector.y - 0.3f, vector.x + 1.4f, 0.35f, vector.y + 0.3f, 1);
                MapDraw.B(k, vector.x - 1.3f, 0.35f, vector.y - 0.15f, vector.x + 1.3f, 0.95f, vector.y + 0.15f, 1);
            }
            MapDraw.B(k, -3.6f, 0.15f, -2.6f, -2.2f, 1.55f, -1.2f, 7);
            MapDraw.B(k, -2.2f, 0.15f, -2.6f, -0.8f, 1.15f, -1.4f, 6);
            float[] array2 = new float[2] { -23f, -18f };
            foreach (float num in array2)
            {
                float[] array3 = new float[2] { -16f, -12f };
                foreach (float num2 in array3)
                {
                    MapDraw.B(k, num - 0.06f, 0f, num2 - 0.06f, num + 0.06f, 2.7f, num2 + 0.06f, 7);
                }
            }
            MapDraw.B(k, -23.4f, 2.7f, -16.4f, -17.6f, 2.75f, -11.6f, 12);
            MapDraw.B(k, -22f, 0f, -15f, -20.6f, 1.4f, -13.6f, 7);
            MapDraw.B(k, -20.4f, 0f, -14.6f, -19.2f, 1.2f, -13.4f, 7);
            array = new Vector2[4]
            {
                new Vector2(25f, -24f),
                new Vector2(25.8f, -24f),
                new Vector2(25.4f, -23.2f),
                new Vector2(26.6f, -24f)
            };
            for (int i = 0; i < array.Length; i++)
            {
                Vector2 vector2 = array[i];
                MapDraw.B(k, vector2.x - 0.32f, 0f, vector2.y - 0.32f, vector2.x + 0.32f, 0.95f, vector2.y + 0.32f, 13);
            }
            MapDraw.B(k, -6.2f, 0.5f, -17f, -1.8f, 1.3f, -15.4f, 6);
            MapDraw.B(k, -4.4f, 1.3f, -17f, -1.8f, 1.5f, -15.4f, 6);
            MapDraw.B(k, -4.5f, 1.3f, -16.95f, -4.4f, 2f, -15.45f, 9);
            array2 = new float[2] { -5.4f, -2.6f };
            foreach (float num3 in array2)
            {
                MapDraw.B(k, num3 - 0.38f, 0f, -17.1f, num3 + 0.38f, 0.76f, -16.8f, 11);
                MapDraw.B(k, num3 - 0.38f, 0f, -15.6f, num3 + 0.38f, 0.76f, -15.3f, 11);
            }
            MapDraw.B(k, -30.6f, 0f, -12.5f, -28.2f, 2.6f, -6.4f, 6);
            MapDraw.B(k, -28.2f, 0.1f, -12.4f, -28.16f, 2.5f, -6.5f, 10);
            MapDraw.B(k, -8f, 0f, 5.4f, -4f, 1.1f, 6f, 5);
            MapDraw.B(k, -8f, 0f, 3.4f, -7.4f, 1.1f, 5.4f, 5);
            MapDraw.B(k, 30.6f, 0f, -26.4f, 30.9f, 11f, -26.1f, 8);
            MapDraw.B(k, 30f, 0f, -27f, 31.5f, 0.5f, -25.5f, 1);
        }
    }
}
