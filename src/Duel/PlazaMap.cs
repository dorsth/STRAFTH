// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using UnityEngine;

namespace Strafth.Duels
{

    internal static class PlazaMap
    {
        public const float HalfX = 28f;

        public const float HalfZ = 28f;

        public const float WallH = 7.5f;

        public const float Ceiling = 18f;

        public const int Cobble = 0;

        public const int Paving = 1;

        public const int Plaster = 2;

        public const int Ochre = 3;

        public const int Terracotta = 4;

        public const int Stone = 5;

        public const int Wood = 6;

        public const int Shutter = 7;

        public const int Glass = 8;

        public const int Grass = 9;

        public const int Leaves = 10;

        public const int Bark = 11;

        public const int Water = 12;

        public const int Awning = 13;

        public const int Awning2 = 14;

        public const int Iron = 15;

        public const int Floor = 16;

        public const int Cloth = 17;

        public static readonly Color[][] Palette = new Color[18][]
        {
            MapDraw.P(0.55f, 0.52f, 0.48f, 0.47f, 0.44f, 0.41f),
            MapDraw.P(0.8f, 0.75f, 0.66f, 0.7f, 0.66f, 0.58f),
            MapDraw.P(0.93f, 0.89f, 0.8f, 0.91f, 0.87f, 0.78f),
            MapDraw.P(0.89f, 0.71f, 0.44f, 0.87f, 0.69f, 0.42f),
            MapDraw.P(0.7f, 0.36f, 0.24f, 0.64f, 0.32f, 0.21f),
            MapDraw.P(0.72f, 0.69f, 0.62f, 0.64f, 0.61f, 0.55f),
            MapDraw.P(0.5f, 0.34f, 0.22f, 0.46f, 0.31f, 0.2f),
            MapDraw.P(0.3f, 0.46f, 0.4f, 0.28f, 0.43f, 0.37f),
            MapDraw.P(0.24f, 0.32f, 0.38f, 0.22f, 0.29f, 0.35f),
            MapDraw.P(0.4f, 0.58f, 0.29f, 0.36f, 0.3f, 0.21f),
            MapDraw.P(0.3f, 0.5f, 0.24f, 0.27f, 0.45f, 0.21f),
            MapDraw.P(0.4f, 0.29f, 0.2f, 0.38f, 0.27f, 0.19f),
            MapDraw.P(0.35f, 0.62f, 0.72f, 0.33f, 0.58f, 0.68f),
            MapDraw.P(0.78f, 0.22f, 0.2f, 0.74f, 0.2f, 0.18f),
            MapDraw.P(0.92f, 0.9f, 0.84f, 0.88f, 0.86f, 0.8f),
            MapDraw.P(0.18f, 0.18f, 0.2f, 0.16f, 0.16f, 0.18f),
            MapDraw.P(0.62f, 0.46f, 0.32f, 0.58f, 0.43f, 0.3f),
            MapDraw.P(0.28f, 0.42f, 0.7f, 0.25f, 0.38f, 0.64f)
        };

        public static readonly string[] Skins = new string[18]
        {
            "cobble|stone", "paving|stone", "grain", "grain", "rooftiles", "stone", "wood", "planks", "glass", "grass|dirt",
            "leaves", "bark", "water", "awning", "awning", "metal", "planks", "fabric"
        };

        public static readonly Vector3[] Spawns = new Vector3[16]
        {
            new Vector3(-22.5f, 0.15f, -20.5f),
            new Vector3(22.5f, 0.15f, 20.5f),
            new Vector3(22f, 0f, -19.5f),
            new Vector3(-22f, 0f, 19.5f),
            new Vector3(-25f, 0f, -11f),
            new Vector3(25f, 0f, 11f),
            new Vector3(-10f, 0.02f, -2f),
            new Vector3(10f, 0.02f, 2f),
            new Vector3(9f, 0.2f, -21.5f),
            new Vector3(-9f, 0.2f, 21.5f),
            new Vector3(-6f, 1.8f, -23f),
            new Vector3(6f, 1.8f, 23f),
            new Vector3(14f, 0.02f, -11.5f),
            new Vector3(-14f, 0.02f, 11.5f),
            new Vector3(-18f, 0f, -27f),
            new Vector3(18f, 0f, 27f)
        };

        private const float CX0 = -26f;

        private const float CX1 = -10f;

        private const float CZ0 = -26f;

        private const float CZ1 = -16f;

        private const float T = 0.3f;

        private const float F1 = 0.15f;

        private const float C1 = 3.4f;

        private const float F2 = 3.7f;

        private const float Top = 7f;

        public static void Build(IMapSink sink)
        {
            MapDraw.S = sink;
            try
            {
                MapDraw.B(0, -28f, -1f, -28f, 28f, 0f, 28f, 0);
                MapDraw.B(0, -13f, 0f, -13f, 13f, 0.02f, 13f, 1);
                MapDraw.Boundary(28f, 28f, 7.5f, 18f, 3);
                Fountain();
                for (int i = 0; i <= 2; i += 2)
                {
                    Cafe(i);
                    MarketHall(i);
                    Terrace(i);
                    Garden(i);
                    Square(i);
                }
            }
            finally
            {
                MapDraw.S = null;
            }
        }

        private static void Fountain()
        {
            Octagon(4.2f, 0f, 0.8f, 5);
            Octagon(3.7f, 0.8f, 0.85f, 12);
            MapDraw.B(0, -0.6f, 0f, -0.6f, 0.6f, 2.2f, 0.6f, 5);
            Octagon(1.7f, 2.2f, 2.5f, 5);
            Octagon(1.4f, 2.5f, 2.55f, 12);
            MapDraw.B(0, -0.25f, 2.5f, -0.25f, 0.25f, 3.4f, 0.25f, 5);
        }

        private static void Octagon(float a, float y0, float y1, int m)
        {
            MapDraw.S.Octagon(Vector3.zero, a, y0, y1, m);
        }

        private static void Cafe(int k)
        {
            MapDraw.B(k, -26f, -0.5f, -26f, -10f, 0.15f, -16f, 16);
            MapDraw.WallX(k, -26f, -10f, -16.3f, -16f, 0.15f, 7f, 3, -24f, -21.5f, 0.15f, 2.8f, -19f, -16.5f, 0.15f, 2.8f, -14f, -11.5f, 1f, 2.6f, -18.6f, -17.2f, 3.7f, 6.1f, -24f, -22f, 4.5f, 6f, -14f, -12f, 4.5f, 6f);
            MapDraw.WallX(k, -26f, -10f, -26f, -25.7f, 0.15f, 7f, 3, -24f, -22.8f, 0.15f, 2.6f, -16f, -14f, 4.5f, 6f);
            MapDraw.WallZ(k, -25.7f, -16.3f, -26f, -25.7f, 0.15f, 7f, 3, -22f, -20f, 1f, 2.5f, -19f, -17.8f, 0.15f, 2.6f, -22f, -20f, 4.5f, 6f);
            MapDraw.WallZ(k, -25.7f, -16.3f, -10.3f, -10f, 0.15f, 7f, 3, -22.5f, -21.3f, 0.15f, 2.6f, -19.5f, -17.5f, 1f, 2.5f, -21f, -18.5f, 4.5f, 6f);
            Vector2[] array = new Vector2[2]
            {
                new Vector2(-24f, -22f),
                new Vector2(-14f, -12f)
            };
            for (int i = 0; i < array.Length; i++)
            {
                Vector2 vector = array[i];
                MapDraw.B(k, vector.x - 0.8f, 4.5f, -16f, vector.x - 0.05f, 6f, -15.94f, 7);
                MapDraw.B(k, vector.y + 0.05f, 4.5f, -16f, vector.y + 0.8f, 6f, -15.94f, 7);
            }
            MapDraw.Ramp(k, new Vector3(-20f, 3f, -16f), new Vector3(-20f, 2.6f, -14f), 9f, 0.08f, 13);
            MapDraw.WallZ(k, -25.7f, -16.3f, -19.65f, -19.35f, 0.15f, 3.4f, 2, -21f, -19.5f, 0.15f, 2.6f);
            MapDraw.Stairs(k, new Vector3(-11f, 0.15f, -24.7f), new Vector3(-17.2f, 3.7f, -24.7f), 1.4f, 6);
            MapDraw.B(k, -25.7f, 3.4f, -23.9f, -10.3f, 3.7f, -16.3f, 16);
            MapDraw.B(k, -25.7f, 3.4f, -25.7f, -17.2f, 3.7f, -23.9f, 16);
            MapDraw.RailX(k, -16.9f, -10.6f, -23.85f, 3.7f, 15);
            MapDraw.WallZ(k, -25.7f, -16.3f, -19.65f, -19.35f, 3.7f, 7f, 2, -21f, -19.6f, 3.7f, 6.1f, -25.4f, -24f, 3.7f, 6.1f);
            MapDraw.B(k, -21.1f, 3.4f, -16f, -14.9f, 3.7f, -14.6f, 5);
            MapDraw.RailX(k, -21.1f, -14.9f, -14.65f, 3.7f, 15);
            MapDraw.RailZ(k, -16f, -14.65f, -21.05f, 3.7f, 15);
            MapDraw.RailZ(k, -16f, -14.65f, -14.95f, 3.7f, 15);
            float[] array2 = new float[3] { -20.4f, -18f, -15.6f };
            foreach (float num in array2)
            {
                MapDraw.B(k, num - 0.08f, 2.8f, -16f, num + 0.08f, 3.4f, -14.8f, 15);
            }
            MapDraw.Ramp(k, new Vector3(-18f, 6.95f, -15.5f), new Vector3(-18f, 9.2f, -21f), 17.2f, 0.3f, 4);
            MapDraw.Ramp(k, new Vector3(-18f, 6.95f, -26.5f), new Vector3(-18f, 9.2f, -21f), 17.2f, 0.3f, 4);
            GableK(k, -26f, -25.7f, -26f, -16f, -21f, 7f, 9f, 3);
            GableK(k, -10.3f, -10f, -26f, -16f, -21f, 7f, 9f, 3);
            array = new Vector2[3]
            {
                new Vector2(-23.5f, -18.5f),
                new Vector2(-20.5f, -22.5f),
                new Vector2(-23.8f, -23.8f)
            };
            for (int i = 0; i < array.Length; i++)
            {
                Vector2 vector2 = array[i];
                MapDraw.B(k, vector2.x - 0.45f, 0.15f, vector2.y - 0.45f, vector2.x + 0.45f, 0.9f, vector2.y + 0.45f, 6);
            }
            MapDraw.B(k, -17.5f, 0.15f, -19.2f, -16.6f, 1.25f, -16.8f, 6);
            MapDraw.B(k, -14.8f, 0.15f, -19.4f, -12.6f, 1.25f, -18.6f, 6);
            MapDraw.B(k, -25.4f, 3.7f, -19.4f, -23.4f, 4.3f, -16.8f, 17);
            MapDraw.B(k, -14f, 3.7f, -23.5f, -11.6f, 4.3f, -21.5f, 17);
            MapDraw.B(k, -21.5f, 3.7f, -25.5f, -19.8f, 5.7f, -24.9f, 6);
        }

        private static void GableK(int k, float x0, float x1, float z0, float z1, float apexZ, float y0, float y1, int m)
        {
            Vector3 vector = MapDraw.Turn(new Vector3(x0, 0f, z0), k);
            Vector3 vector2 = MapDraw.Turn(new Vector3(x1, 0f, z1), k);
            Vector3 vector3 = MapDraw.Turn(new Vector3(0f, 0f, apexZ), k);
            MapDraw.S.Gable(Mathf.Min(vector.x, vector2.x), Mathf.Max(vector.x, vector2.x), Mathf.Min(vector.z, vector2.z), Mathf.Max(vector.z, vector2.z), vector3.z, y0, y1, m);
        }

        private static void MarketHall(int k)
        {
            MapDraw.B(k, 2f, -0.5f, -26f, 16f, 0.2f, -18f, 5);
            float[] array = new float[4] { 2.3f, 6.8f, 11.2f, 15.7f };
            foreach (float num in array)
            {
                float[] array2 = new float[2] { -25.7f, -18.3f };
                foreach (float num2 in array2)
                {
                    MapDraw.B(k, num - 0.3f, 0.2f, num2 - 0.3f, num + 0.3f, 4.4f, num2 + 0.3f, 5);
                }
            }
            MapDraw.B(k, 2f, 4.4f, -26f, 16f, 4.8f, -25.4f, 5);
            MapDraw.B(k, 2f, 4.4f, -18.6f, 16f, 4.8f, -18f, 5);
            MapDraw.Ramp(k, new Vector3(9f, 4.75f, -17.4f), new Vector3(9f, 6.4f, -22f), 15f, 0.25f, 4);
            MapDraw.Ramp(k, new Vector3(9f, 4.75f, -26.6f), new Vector3(9f, 6.4f, -22f), 15f, 0.25f, 4);
            GableK(k, 2f, 2.3f, -26f, -18f, -22f, 4.8f, 6.2f, 2);
            GableK(k, 15.7f, 16f, -26f, -18f, -22f, 4.8f, 6.2f, 2);
            Stall(k, 3.5f, -24.8f, 13);
            Stall(k, 11.5f, -24.8f, 17);
            Stall(k, 6.5f, -20.2f, 14);
            MapDraw.B(k, 13.2f, 0.2f, -20.6f, 14.4f, 1.4f, -19.4f, 6);
        }

        private static void Stall(int k, float x, float z, int cloth)
        {
            MapDraw.B(k, x, 0.2f, z - 0.5f, x + 3f, 1.1f, z + 0.5f, 6);
            MapDraw.B(k, x + 0.2f, 1.1f, z - 0.35f, x + 1.2f, 1.45f, z + 0.35f, 13);
            MapDraw.B(k, x + 1.6f, 1.1f, z - 0.35f, x + 2.6f, 1.45f, z + 0.35f, 10);
            MapDraw.B(k, x, 2.3f, z - 0.8f, x + 3f, 2.38f, z + 0.8f, cloth);
            float[] array = new float[2]
            {
                x + 0.05f,
                x + 2.85f
            };
            foreach (float num in array)
            {
                MapDraw.B(k, num, 1.1f, z - 0.05f, num + 0.1f, 2.3f, z + 0.05f, 6);
            }
        }

        private static void Terrace(int k)
        {
            MapDraw.B(k, -9f, -0.5f, -27f, 0f, 1.8f, -19f, 5);
            MapDraw.B(k, -9f, 1.8f, -19.3f, -6f, 2.6f, -19f, 5);
            MapDraw.B(k, -3f, 1.8f, -19.3f, 0f, 2.6f, -19f, 5);
            MapDraw.B(k, -0.3f, 1.8f, -27f, 0f, 2.6f, -19.3f, 5);
            MapDraw.Stairs(k, new Vector3(-4.5f, 0f, -15.4f), new Vector3(-4.5f, 1.8f, -19f), 3f, 5);
            MapDraw.B(k, -3f, 1.8f, -25.5f, -1f, 2.4f, -23.5f, 5);
            MapDraw.Tree(k, -2f, -24.5f, 2.4f, 3.4f, 2.2f, 11, 10);
            MapDraw.B(k, -8.4f, 1.8f, -22f, -7.8f, 2.25f, -20f, 6);
            MapDraw.B(k, -8.6f, 2.25f, -22f, -8.4f, 2.75f, -20f, 6);
        }

        private static void Garden(int k)
        {
            MapDraw.B(k, 17.01f, 0f, -27.99f, 27.99f, 0.05f, -16.01f, 9);
            MapDraw.B(k, 17f, 0f, -16.4f, 20f, 1.1f, -16f, 5);
            MapDraw.B(k, 23f, 0f, -16.4f, 28f, 1.1f, -16f, 5);
            MapDraw.B(k, 17f, 0f, -28f, 17.4f, 1.1f, -24f, 5);
            MapDraw.B(k, 17f, 0f, -21.5f, 17.4f, 1.1f, -16.4f, 5);
            MapDraw.B(k, 21f, 0f, -27.6f, 27.6f, 2.8f, -23f, 2);
            MapDraw.B(k, 23.5f, 0f, -23.02f, 24.7f, 2.2f, -22.98f, 7);
            MapDraw.B(k, 20.8f, 2.8f, -27.8f, 27.8f, 3.1f, -22.6f, 4);
            MapDraw.Tree(k, 19.2f, -19f, 0.05f, 3.6f, 2f, 11, 10);
            MapDraw.Tree(k, 26f, -19.5f, 0.05f, 3.2f, 1.8f, 11, 10);
            MapDraw.B(k, 18.2f, 0f, -26.6f, 19.8f, 0.9f, -25f, 5);
            MapDraw.B(k, 18.25f, 0.9f, -25.9f, 18.4f, 2.4f, -25.7f, 6);
            MapDraw.B(k, 19.6f, 0.9f, -25.9f, 19.75f, 2.4f, -25.7f, 6);
            MapDraw.B(k, 18.1f, 2.4f, -26.2f, 19.9f, 2.55f, -25.4f, 4);
        }

        private static void Square(int k)
        {
            MapDraw.B(k, -23.3f, 0f, -8.3f, -20.7f, 2.6f, -5.7f, 7);
            MapDraw.B(k, -23.5f, 2.6f, -8.5f, -20.5f, 2.8f, -5.5f, 14);
            MapDraw.B(k, -20.7f, 0.9f, -7.8f, -20.66f, 2.1f, -6.2f, 8);
            MapDraw.B(k, -18f, 0.6f, -12f, -14.5f, 0.8f, -10.4f, 6);
            MapDraw.B(k, -17.8f, 0.8f, -11.8f, -16.5f, 1.9f, -10.6f, 6);
            MapDraw.B(k, -16.3f, 0.8f, -11.8f, -15.1f, 1.6f, -10.6f, 6);
            MapDraw.B(k, -17.1f, 0f, -12.15f, -16.1f, 1f, -11.95f, 6);
            MapDraw.B(k, -17.1f, 0f, -10.45f, -16.1f, 1f, -10.25f, 6);
            MapDraw.B(k, -14.5f, 0.7f, -11.3f, -12.9f, 0.8f, -11.1f, 6);
            MapDraw.B(k, 17f, 0f, -10.2f, 20f, 0.6f, -8.8f, 5);
            MapDraw.Tree(k, 18.5f, -9.5f, 0.6f, 3f, 1.6f, 11, 10);
            MapDraw.B(k, 21f, 0f, -4.6f, 23f, 0.45f, -4f, 6);
            MapDraw.B(k, 21f, 0.45f, -4.6f, 23f, 0.95f, -4.45f, 6);
            MapDraw.B(k, -8f, 0f, -14.2f, -5f, 0.62f, -13f, 5);
            MapDraw.Tree(k, -6.5f, -13.6f, 0.62f, 2.4f, 1.2f, 11, 10);
            Vector2[] array = new Vector2[2]
            {
                new Vector2(-9f, -9f),
                new Vector2(13.5f, -14.5f)
            };
            for (int i = 0; i < array.Length; i++)
            {
                Vector2 vector = array[i];
                MapDraw.B(k, vector.x - 0.1f, 0f, vector.y - 0.1f, vector.x + 0.1f, 4.2f, vector.y + 0.1f, 15);
                MapDraw.B(k, vector.x - 0.3f, 4.2f, vector.y - 0.3f, vector.x + 0.3f, 4.8f, vector.y + 0.3f, 8);
            }
            array = new Vector2[2]
            {
                new Vector2(-11.5f, -11.5f),
                new Vector2(11.5f, -11.5f)
            };
            for (int i = 0; i < array.Length; i++)
            {
                Vector2 vector2 = array[i];
                MapDraw.B(k, vector2.x - 1.1f, 0.02f, vector2.y - 1.1f, vector2.x + 1.1f, 1f, vector2.y + 1.1f, 5);
                MapDraw.Tree(k, vector2.x, vector2.y, 1f, 2.2f, 1.3f, 11, 10);
            }
            MapDraw.B(k, -3.5f, 0.02f, -9.6f, 3.5f, 1.05f, -9f, 5);
            Stall(k, -6f, -6f, 17);
            Stall(k, 13.5f, -5f, 13);
            MapDraw.B(k, -24.2f, 0.45f, -3.4f, -19.4f, 2.6f, -1.2f, 2);
            MapDraw.B(k, -19.4f, 0.45f, -3.3f, -18.2f, 1.7f, -1.3f, 2);
            MapDraw.B(k, -19.4f, 1.7f, -3.25f, -19.3f, 2.4f, -1.35f, 8);
            float[] array2 = new float[2] { -23.2f, -19.4f };
            foreach (float num in array2)
            {
                MapDraw.B(k, num - 0.38f, 0f, -3.45f, num + 0.38f, 0.76f, -3.15f, 15);
                MapDraw.B(k, num - 0.38f, 0f, -1.45f, num + 0.38f, 0.76f, -1.15f, 15);
            }
            Umbrella(k, 6f, -9.5f, 13);
            Umbrella(k, -12f, -4f, 17);
            MapDraw.B(k, 23.5f, 0f, -14.5f, 24.7f, 1.2f, -13.3f, 6);
            MapDraw.B(k, 24.8f, 0f, -14.5f, 26f, 1.2f, -13.3f, 6);
            MapDraw.B(k, 24.1f, 1.2f, -14.3f, 25.3f, 2.4f, -13.1f, 6);
        }

        private static void Umbrella(int k, float x, float z, int cloth)
        {
            MapDraw.B(k, x - 0.06f, 0.02f, z - 0.06f, x + 0.06f, 2.5f, z + 0.06f, 6);
            MapDraw.B(k, x - 1.4f, 2.5f, z - 1.4f, x + 1.4f, 2.6f, z + 1.4f, cloth);
            MapDraw.B(k, x - 0.5f, 0.02f, z - 0.5f, x + 0.5f, 0.77f, z + 0.5f, 6);
        }
    }
}
