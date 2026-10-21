// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using UnityEngine;

namespace Strafth.Duels
{

    internal static class TempleMap
    {
        public const float HalfX = 30f;

        public const float HalfZ = 26f;

        public const float WallH = 6f;

        public const float Ceiling = 18f;

        public const int Grass = 0;

        public const int Dirt = 1;

        public const int Stone = 2;

        public const int Mossy = 3;

        public const int Dark = 4;

        public const int Leaves = 5;

        public const int Bark = 6;

        public const int Water = 7;

        public const int Gold = 8;

        public const int Fire = 9;

        public const int Bush = 10;

        public static readonly Color[][] Palette = new Color[11][]
        {
            MapDraw.P(0.33f, 0.5f, 0.24f, 0.36f, 0.29f, 0.2f),
            MapDraw.P(0.52f, 0.42f, 0.3f, 0.46f, 0.37f, 0.26f),
            MapDraw.P(0.66f, 0.63f, 0.55f, 0.6f, 0.57f, 0.5f),
            MapDraw.P(0.5f, 0.56f, 0.42f, 0.48f, 0.53f, 0.4f),
            MapDraw.P(0.2f, 0.19f, 0.18f, 0.18f, 0.17f, 0.16f),
            MapDraw.P(0.24f, 0.44f, 0.2f, 0.21f, 0.39f, 0.18f),
            MapDraw.P(0.38f, 0.28f, 0.19f, 0.35f, 0.26f, 0.18f),
            MapDraw.P(0.24f, 0.46f, 0.44f, 0.22f, 0.42f, 0.4f),
            MapDraw.P(0.86f, 0.68f, 0.26f, 0.8f, 0.62f, 0.22f),
            MapDraw.P(1f, 0.6f, 0.2f, 1f, 0.5f, 0.15f),
            MapDraw.P(0.3f, 0.48f, 0.22f, 0.27f, 0.43f, 0.2f)
        };

        public static readonly string[] Skins = new string[11]
        {
            "grass|dirt", "dirt", "stone", "stone", "rock", "leaves", "bark", "water", "metal", "plain+glow",
            "leaves"
        };

        public static readonly Vector3[] Spawns = new Vector3[16]
        {
            new Vector3(-23.8f, 0.2f, -19f),
            new Vector3(23.8f, 0.2f, 19f),
            new Vector3(14.2f, 0f, -22f),
            new Vector3(-14.2f, 0f, 22f),
            new Vector3(-28f, 0f, -8f),
            new Vector3(28f, 0f, 8f),
            new Vector3(5f, 0.02f, -10.5f),
            new Vector3(-5f, 0.02f, 10.5f),
            new Vector3(-15.5f, 4.4f, -22.5f),
            new Vector3(15.5f, 4.4f, 22.5f),
            new Vector3(-20f, 0.02f, -25f),
            new Vector3(20f, 0.02f, 25f),
            new Vector3(24f, 0f, -12f),
            new Vector3(-24f, 0f, 12f),
            new Vector3(-8.5f, 0f, -24f),
            new Vector3(8.5f, 0f, 24f)
        };

        private const float T1 = 7f;

        private const float T2 = 5.5f;

        private const float T3 = 4f;

        private const float Step = 1.2f;

        private const float Top = 3.6f;

        private const float Tun = 1.2f;

        private const float TunH = 2.4f;

        public static void Build(IMapSink sink)
        {
            MapDraw.S = sink;
            try
            {
                MapDraw.B(0, -30f, -1f, -26f, 30f, 0f, 26f, 0);
                MapDraw.Boundary(30f, 26f, 6f, 18f, 3);
                Pyramid();
                for (int i = 0; i <= 2; i += 2)
                {
                    PyramidSide(i);
                    Paths(i);
                    Ruin(i);
                    Colonnade(i);
                    Pool(i);
                    Cover(i);
                    Trees(i);
                }
            }
            finally
            {
                MapDraw.S = null;
            }
        }

        private static void Pyramid()
        {
            MapDraw.B(0, -4f, 2.4f, -4f, 4f, 3.6f, 4f, 2);
            float[] array = new float[2] { -2.2f, 2.2f };
            foreach (float num in array)
            {
                float[] array2 = new float[2] { -2.2f, 2.2f };
                foreach (float num2 in array2)
                {
                    MapDraw.B(0, num - 0.35f, 3.6f, num2 - 0.35f, num + 0.35f, 6.2f, num2 + 0.35f, 2);
                }
            }
            MapDraw.B(0, -2.8f, 6.2f, -2.8f, 2.8f, 6.6f, 2.8f, 2);
            MapDraw.B(0, -3f, 6.6f, -3f, 3f, 6.75f, 3f, 3);
            MapDraw.B(0, -0.7f, 3.6f, -0.5f, 0.7f, 4.6f, 0.5f, 4);
            MapDraw.B(0, -0.2f, 4.6f, -0.2f, 0.2f, 5.1f, 0.2f, 8);
        }

        private static void PyramidSide(int k)
        {
            MapDraw.B(k, -7f, 0f, -7f, 7f, 1.2f, -1.2f, 2);
            MapDraw.B(k, -5.5f, 1.2f, -5.5f, 5.5f, 2.4f, -1.2f, 2);
            float[] array = new float[2] { -1.8000001f, 1.2f };
            foreach (float num in array)
            {
                MapDraw.B(k, 4f, 1.2f, num, 7.6f, 2.4f, num + 0.6f, 2);
                MapDraw.B(k, 5.5f, 0f, num, 7.6f, 1.2f, num + 0.6f, 2);
            }
            MapDraw.B(k, 4f, 2.4f, -1.8000001f, 7.6f, 2.8000002f, 1.8000001f, 2);
            MapDraw.B(k, 7.6f, 1.6f, -1.7f, 7.8f, 1.9f, -1.5f, 4);
            MapDraw.B(k, 7.62f, 1.9f, -1.6800001f, 7.7799997f, 2.15f, -1.52f, 9);
            MapDraw.Stairs(k, new Vector3(0f, 0f, -10f), new Vector3(0f, 3.6f, -4f), 3f, 2);
            MapDraw.B(k, -2f, 1.5f, -1.2f, -1.8f, 1.8f, -1f, 4);
            MapDraw.B(k, -1.98f, 1.8f, -1.1800001f, -1.82f, 2.05f, -1.02f, 9);
        }

        private static void Paths(int k)
        {
            MapDraw.B(k, -12f, 0f, -12f, 12f, 0.02f, -9f, 1);
            MapDraw.B(k, 9f, 0f, -12f, 12f, 0.02f, 9f, 1);
            MapDraw.B(k, -20.5f, 0f, -14f, -18.5f, 0.02f, -12f, 1);
            MapDraw.B(k, -30f, 0f, -26f, 30f, 0.02f, -24f, 1);
        }

        private static void Ruin(int k)
        {
            MapDraw.B(k, -26f, -0.5f, -24f, -14f, 0.2f, -14f, 2);
            MapDraw.WallX(k, -26f, -14f, -14.6f, -14f, 0.2f, 4f, 2, -21.5f, -18.5f, 0.2f, 3f, -25f, -23.5f, 1.5f, 2.6f, -16.5f, -15f, 1.5f, 2.6f);
            MapDraw.WallX(k, -26f, -14f, -24f, -23.4f, 0.2f, 4f, 2, -21f, -19.5f, 0.2f, 2.8f);
            MapDraw.WallZ(k, -23.4f, -14.6f, -26f, -25.4f, 0.2f, 4f, 2);
            MapDraw.WallZ(k, -23.4f, -14.6f, -14.6f, -14f, 0.2f, 4f, 2, -21f, -19f, 0.2f, 3f);
            float[] array = new float[2] { -23f, -17f };
            foreach (float num in array)
            {
                float[] array2 = new float[2] { -21.5f, -16.5f };
                foreach (float num2 in array2)
                {
                    MapDraw.B(k, num - 0.3f, 0.2f, num2 - 0.3f, num + 0.3f, 4f, num2 + 0.3f, 3);
                }
            }
            MapDraw.B(k, -26f, 4f, -24f, -14f, 4.4f, -21f, 2);
            MapDraw.B(k, -26f, 4f, -17f, -14f, 4.4f, -14f, 2);
            MapDraw.B(k, -26f, 4f, -21f, -22f, 4.4f, -17f, 2);
            MapDraw.B(k, -18f, 4f, -21f, -14f, 4.4f, -17f, 2);
            MapDraw.Tn(k, -21f, 0.45f, -20.2f, 20f, 2.2f, 0.5f, 1.4f, 3);
            MapDraw.B(k, -26f, 4.4f, -14.6f, -24.8f, 5.2000003f, -14f, 2);
            MapDraw.B(k, -15.2f, 4.4f, -14.6f, -14f, 5.2000003f, -14f, 2);
            MapDraw.B(k, -26f, 4.4f, -24f, -25.4f, 5.2000003f, -22.6f, 2);
            MapDraw.B(k, -19f, 4.4f, -24f, -17.6f, 5.2000003f, -23.4f, 2);
            MapDraw.Stairs(k, new Vector3(-27.2f, 0f, -14.2f), new Vector3(-27.2f, 4.4f, -22.4f), 1.6f, 2);
        }

        private static void Colonnade(int k)
        {
            float[] array = new float[4] { 9f, 12.5f, 16f, 19.5f };
            foreach (float num in array)
            {
                float[] array2 = new float[2] { -23.6f, -20.4f };
                foreach (float num2 in array2)
                {
                    bool flag = num == 16f && num2 == -20.4f;
                    MapDraw.B(k, num - 0.45f, 0f, num2 - 0.45f, num + 0.45f, 0.4f, num2 + 0.45f, 2);
                    MapDraw.B(k, num - 0.35f, 0.4f, num2 - 0.35f, num + 0.35f, flag ? 2.1f : 4.4f, num2 + 0.35f, 2);
                }
            }
            MapDraw.B(k, 8.4f, 4.4f, -24.1f, 20.1f, 5f, -23.1f, 2);
            MapDraw.B(k, 8.4f, 4.4f, -20.9f, 13.1f, 5f, -19.9f, 2);
            MapDraw.Tn(k, 17.6f, 0.35f, -17.2f, 75f, 0.7f, 0.7f, 4.2f, 3);
        }

        private static void Pool(int k)
        {
            MapDraw.B(k, -6f, 0f, -22f, 2f, 0.6f, -21.5f, 2);
            MapDraw.B(k, -6f, 0f, -16.5f, 2f, 0.6f, -16f, 2);
            MapDraw.B(k, -6f, 0f, -21.5f, -5.5f, 0.6f, -16.5f, 2);
            MapDraw.B(k, 1.5f, 0f, -21.5f, 2f, 0.6f, -16.5f, 2);
            MapDraw.B(k, -5.5f, 0f, -21.5f, 1.5f, 0.1f, -16.5f, 7);
            MapDraw.B(k, 0.39999998f, 0.1f, -21.1f, 1.4f, 0.9f, -20.1f, 2);
            MapDraw.B(k, 0.6f, 0.9f, -20.9f, 1.2f, 2.4f, -20.3f, 3);
        }

        private static void Cover(int k)
        {
            MapDraw.B(k, -13f, 0f, -11f, -9f, 2.2f, -10.4f, 3);
            MapDraw.B(k, -13f, 0f, -10.4f, -12.4f, 2.2f, -7.5f, 3);
            MapDraw.B(k, 13f, 0f, -11.4f, 17.5f, 1.1f, -10.7f, 3);
            MapDraw.B(k, 21f, 0f, -16f, 21.7f, 2.6f, -12.5f, 3);
            MapDraw.B(k, 21.7f, 0f, -16f, 24f, 1.4f, -15.3f, 3);
            MapDraw.Tn(k, -23.5f, 0.5f, -5.5f, 30f, 1.6f, 1f, 1.2f, 2);
            MapDraw.Tn(k, -21.8f, 0.4f, -4.2f, -10f, 1.1f, 0.8f, 1.1f, 2);
            MapDraw.B(k, 25.5f, 0f, -5f, 27f, 1f, -3f, 2);
            Vector3[] array = new Vector3[4]
            {
                new Vector3(-17f, 0f, -9f),
                new Vector3(4f, 0f, -14.5f),
                new Vector3(26f, 0f, -20f),
                new Vector3(-9f, 0f, -18.5f)
            };
            for (int i = 0; i < array.Length; i++)
            {
                Vector3 vector = array[i];
                MapDraw.B(k, vector.x - 0.9f, 0f, vector.z - 0.7f, vector.x + 0.9f, 1.25f, vector.z + 0.7f, 10);
            }
            MapDraw.B(k, -21f, 0f, 1.5f, -17f, 1.6f, 2.2f, 3);
            MapDraw.B(k, -17f, 0f, 1.5f, -16.3f, 1f, 3.6f, 3);
            MapDraw.B(k, 15.1f, 0f, 2.3f, 16.9f, 1.25f, 3.7f, 10);
            MapDraw.B(k, -9.5f, 0f, -4.5f, -8.5f, 0.6f, -3.5f, 2);
            MapDraw.B(k, -9.3f, 0.6f, -4.3f, -8.7f, 3.4f, -3.7f, 4);
        }

        private static void Trees(int k)
        {
            MapDraw.Tree(k, -9f, -14f, 0f, 5.5f, 2.2f, 6, 5);
            MapDraw.Tree(k, 24f, -9f, 0f, 6f, 2.6f, 6, 5);
            MapDraw.Tree(k, 5f, -24.8f, 0f, 5f, 2f, 6, 5);
            MapDraw.Tree(k, -28f, -2.5f, 0f, 6.5f, 2.4f, 6, 5);
            float[] array = new float[4] { -22f, -3f, 11f, 26f };
            foreach (float num in array)
            {
                MapDraw.B(k, num, 1.5f, -26f, num + 1.4f, 6f, -25.92f, 5);
            }
        }
    }
}
