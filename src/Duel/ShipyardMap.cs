// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using UnityEngine;

namespace Strafth.Duels
{

    internal static class ShipyardMap
    {
        public const float HalfX = 36f;

        public const float HalfZ = 26f;

        public const float WallH = 7f;

        public const float Ceiling = 18f;

        public const int Concrete = 0;

        public const int Asphalt = 1;

        public const int Line = 2;

        public const int Metal = 3;

        public const int Rust = 4;

        public const int Red = 5;

        public const int Blue = 6;

        public const int Green = 7;

        public const int Orange = 8;

        public const int White = 9;

        public const int Yellow = 10;

        public const int Wood = 11;

        public const int Dark = 12;

        public const int Glass = 13;

        public const int Shed = 14;

        public const int Roof = 15;

        public const int Floor = 16;

        public const int Tire = 17;

        public const int Cream = 18;

        public static readonly Color[][] Palette = new Color[19][]
        {
            MapDraw.P(0.64f, 0.63f, 0.6f, 0.56f, 0.55f, 0.52f),
            MapDraw.P(0.22f, 0.23f, 0.25f, 0.26f, 0.26f, 0.27f),
            MapDraw.P(0.9f, 0.76f, 0.24f, 0.9f, 0.76f, 0.24f),
            MapDraw.P(0.55f, 0.57f, 0.6f, 0.5f, 0.52f, 0.55f),
            MapDraw.P(0.52f, 0.3f, 0.2f, 0.48f, 0.27f, 0.18f),
            MapDraw.P(0.7f, 0.2f, 0.16f, 0.62f, 0.17f, 0.14f),
            MapDraw.P(0.22f, 0.4f, 0.66f, 0.19f, 0.35f, 0.58f),
            MapDraw.P(0.26f, 0.52f, 0.33f, 0.22f, 0.46f, 0.29f),
            MapDraw.P(0.9f, 0.5f, 0.16f, 0.82f, 0.45f, 0.14f),
            MapDraw.P(0.86f, 0.87f, 0.86f, 0.78f, 0.79f, 0.78f),
            MapDraw.P(0.93f, 0.74f, 0.16f, 0.88f, 0.69f, 0.14f),
            MapDraw.P(0.6f, 0.45f, 0.3f, 0.55f, 0.41f, 0.27f),
            MapDraw.P(0.2f, 0.2f, 0.22f, 0.18f, 0.18f, 0.2f),
            MapDraw.P(0.24f, 0.32f, 0.38f, 0.22f, 0.29f, 0.35f),
            MapDraw.P(0.42f, 0.5f, 0.56f, 0.38f, 0.46f, 0.52f),
            MapDraw.P(0.36f, 0.38f, 0.4f, 0.33f, 0.35f, 0.37f),
            MapDraw.P(0.48f, 0.48f, 0.47f, 0.44f, 0.44f, 0.43f),
            MapDraw.P(0.09f, 0.09f, 0.1f, 0.09f, 0.09f, 0.1f),
            MapDraw.P(0.9f, 0.86f, 0.74f, 0.86f, 0.82f, 0.7f)
        };

        public static readonly string[] Skins = new string[19]
        {
            "slabs|grain", "asphalt", "grain", "metal", "rust", "corrugated", "corrugated", "corrugated", "corrugated", "corrugated",
            "paint", "wood", "metal", "glass", "corrugated", "corrugated", "slabs", "tire", "siding"
        };

        public static readonly Vector3[] Spawns = new Vector3[16]
        {
            new Vector3(-19f, 0.05f, -18.2f),
            new Vector3(19f, 0.05f, 18.2f),
            new Vector3(30f, 0f, -18f),
            new Vector3(-30f, 0f, 18f),
            new Vector3(-31f, 0f, -3f),
            new Vector3(31f, 0f, 3f),
            new Vector3(-3f, 0f, -11f),
            new Vector3(3f, 0f, 11f),
            new Vector3(-34f, 0f, -24.8f),
            new Vector3(34f, 0f, 24.8f),
            new Vector3(14f, 0f, -11f),
            new Vector3(-14f, 0f, 11f),
            new Vector3(-7.5f, 0f, -22f),
            new Vector3(7.5f, 0f, 22f),
            new Vector3(22f, 0f, -4f),
            new Vector3(-22f, 0f, 4f)
        };

        private const float CL = 6.1f;

        private const float CW = 2.44f;

        private const float CH = 2.6f;

        private const float WX0 = -32f;

        private const float WX1 = -12f;

        private const float WZ0 = -24f;

        private const float WZ1 = -13f;

        private const float T = 0.3f;

        private const float WTop = 8f;

        private const float Mez = 3.6f;

        private const float MezTop = 3.9f;

        private const float MezZ = -19.5f;

        public static void Build(IMapSink sink)
        {
            MapDraw.S = sink;
            try
            {
                MapDraw.B(0, -36f, -1f, -26f, 36f, 0f, 26f, 0);
                MapDraw.Boundary(36f, 26f, 7f, 18f, 14);
                Track();
                for (int i = 0; i <= 2; i += 2)
                {
                    Warehouse(i);
                    Containers(i);
                    Crane(i);
                    Yard(i);
                    Boxcar(i);
                }
            }
            finally
            {
                MapDraw.S = null;
            }
        }

        private static void Track()
        {
            for (float x = -34.5f; x < 34.5f; x += 1.4f)
            {
                MapDraw.B(0, x, 0f, -1.2f, x + 0.35f, 0.1f, 1.2f, 11);
            }
            MapDraw.B(0, -35f, 0f, -0.8f, 35f, 0.18f, -0.7f, 3);
            MapDraw.B(0, -35f, 0f, 0.7f, 35f, 0.18f, 0.8f, 3);
            MapDraw.B(0, -3f, 0.18f, -1f, 3f, 0.85f, 1f, 12);
            MapDraw.B(0, -3.2f, 0.85f, -1.3f, 3.2f, 1.15f, 1.3f, 4);
            MapDraw.B(0, -2.6f, 1.15f, 0.05f, -1.2f, 2.35f, 1.2f, 11);
            MapDraw.B(0, 1.2f, 1.15f, -1.2f, 2.6f, 2.35f, -0.05f, 11);
        }

        private static void Boxcar(int k)
        {
            float[] xs = new float[2] { -14.6f, -5.9f };
            foreach (float x in xs)
            {
                MapDraw.B(k, x - 0.9f, 0.18f, -1.3f, x + 0.9f, 0.9f, 1.3f, 12);
            }
            MapDraw.B(k, -16f, 0.9f, -1.5f, -4.5f, 1.2f, 1.5f, 4);
            MapDraw.WallX(k, -16f, -4.5f, -1.5f, -1.35f, 1.2f, 3.8f, 4, -11.5f, -9f, 1.2f, 3.4f);
            MapDraw.WallX(k, -16f, -4.5f, 1.35f, 1.5f, 1.2f, 3.8f, 4, -11.5f, -9f, 1.2f, 3.4f);
            MapDraw.B(k, -16f, 1.2f, -1.35f, -15.85f, 3.8f, 1.35f, 4);
            MapDraw.B(k, -4.65f, 1.2f, -1.35f, -4.5f, 3.8f, 1.35f, 4);
            MapDraw.B(k, -16.1f, 3.8f, -1.6f, -4.4f, 4.05f, 1.6f, 4);
            MapDraw.B(k, -14.2f, 1.2f, -1.62f, -11.6f, 3.4f, -1.5f, 4);
            MapDraw.B(k, -8.9f, 1.2f, 1.5f, -6.3f, 3.4f, 1.62f, 4);
            MapDraw.B(k, -10.9f, 0f, -2.5f, -9.6f, 0.6f, -1.5f, 11);
            MapDraw.B(k, -10.9f, 0f, 1.5f, -9.6f, 0.6f, 2.5f, 11);
            MapDraw.B(k, -15.6f, 1.2f, -1.2f, -14.4f, 2.3000002f, 0f, 11);
            MapDraw.B(k, -6.2f, 1.2f, 0.1f, -5f, 2.3000002f, 1.3f, 11);
        }

        private static void Warehouse(int k)
        {
            MapDraw.B(k, -31.7f, 0f, -23.7f, -12.3f, 0.05f, -13.3f, 16);
            MapDraw.WallX(k, -32f, -12f, -13.3f, -13f, 0f, 8f, 14, -27f, -21f, 0f, 4.5f, -19f, -17.6f, 0f, 2.4f, -31f, -28f, 5f, 6.4f, -17f, -14f, 5f, 6.4f);
            MapDraw.B(k, -27.2f, 4.5f, -13.5f, -20.8f, 5.2f, -13.3f, 12);
            MapDraw.WallX(k, -32f, -12f, -24f, -23.7f, 0f, 8f, 14, -31f, -29.6f, 0f, 2.4f);
            MapDraw.WallZ(k, -23.7f, -13.3f, -32f, -31.7f, 0f, 8f, 14, -17f, -15.6f, 0f, 2.4f);
            MapDraw.WallZ(k, -23.7f, -13.3f, -12.3f, -12f, 0f, 8f, 14, -16.2f, -14.8f, 0f, 2.4f, -23.2f, -21.8f, 3.9f, 6.3f, -20.6f, -19.8f, 4.8f, 6.2f);
            MapDraw.B(k, -32.3f, 8f, -24.3f, -11.7f, 8.3f, -12.7f, 15);
            MapDraw.B(k, -31.7f, 3.6f, -23.7f, -12.3f, 3.9f, -19.5f, 16);
            float[] xs = new float[3] { -28f, -22f, -17f };
            foreach (float x in xs)
            {
                MapDraw.B(k, x - 0.15f, 0f, -19.8f, x + 0.15f, 3.6f, -19.5f, 3);
            }
            MapDraw.RailX(k, -24.6f, -15.6f, -19.55f, 3.9f, 3);
            MapDraw.Stairs(k, new Vector3(-14.7f, 0.05f, -14f), new Vector3(-14.7f, 3.9f, -19.5f), 1.4f, 3);
            MapDraw.WallZ(k, -23.7f, -19.5f, -25.15f, -24.85f, 3.9f, 8f, 14, -21.6f, -20.2f, 3.9f, 6.3f);
            MapDraw.B(k, -31.7f, 4.9f, -19.65f, -25.15f, 8f, -19.5f, 13);
            MapDraw.B(k, -31.7f, 3.9f, -19.65f, -25.15f, 4.9f, -19.5f, 14);
            MapDraw.B(k, -31f, 3.9f, -23.4f, -28.6f, 4.7000003f, -22.4f, 11);
            MapDraw.B(k, -27f, 3.9f, -23.5f, -25.6f, 5.8f, -23.1f, 3);
            MapDraw.B(k, -21f, 3.9f, -23.5f, -19.8f, 5.1000004f, -22.3f, 11);
            MapDraw.B(k, -18.4f, 3.9f, -21.6f, -17.2f, 5.1000004f, -20.4f, 11);
            Rack(k, -30.5f, -23.5f, -17.4f);
            MapDraw.B(k, -30.5f, 0.05f, -23.5f, -29.3f, 1.25f, -22.3f, 11);
            MapDraw.B(k, -29.2f, 0.05f, -23.5f, -28f, 1.25f, -22.3f, 11);
            MapDraw.B(k, -30f, 1.25f, -23.4f, -28.8f, 2.45f, -22.2f, 11);
            MapDraw.B(k, -21f, 0.05f, -22.8f, -19.4f, 1.6f, -21.2f, 11);
            MapDraw.B(k, -26.5f, 0.05f, -15.6f, -25.3f, 1.25f, -14.4f, 11);
            Forklift(k, -19.5f, -15.4f, alongX: true);
            MapDraw.B(k, -12f, 3.6f, -23.7f, -9f, 3.9f, -20.5f, 3);
            MapDraw.B(k, -9.3f, 0f, -23.6f, -9f, 3.6f, -23.3f, 3);
            MapDraw.B(k, -9.3f, 0f, -20.8f, -9f, 3.6f, -20.5f, 3);
            MapDraw.RailZ(k, -23.7f, -20.5f, -9.05f, 3.9f, 3);
            MapDraw.Stairs(k, new Vector3(-10.5f, 0f, -14.3f), new Vector3(-10.5f, 3.9f, -20.5f), 1.4f, 3);
        }

        private static void Rack(int k, float x0, float x1, float z)
        {
            for (float x = x0; x <= x1 + 0.01f; x += (x1 - x0) / 3f)
            {
                MapDraw.B(k, x - 0.06f, 0.05f, z - 0.5f, x + 0.06f, 3.4f, z - 0.5f + 0.12f, 8);
                MapDraw.B(k, x - 0.06f, 0.05f, z + 0.5f - 0.12f, x + 0.06f, 3.4f, z + 0.5f, 8);
            }
            float[] ys = new float[3] { 0.3f, 1.5f, 2.7f };
            foreach (float y in ys)
            {
                MapDraw.B(k, x0, y, z - 0.5f + 0.03f, x1, y + 0.1f, z + 0.5f - 0.03f, 3);
            }
            MapDraw.B(k, x0 + 0.3f, 0.4f, z - 0.4f, x0 + 2f, 1.3f, z + 0.4f, 11);
            MapDraw.B(k, x0 + 4.2f, 0.4f, z - 0.4f, x1 - 0.3f, 1.3f, z + 0.4f, 11);
            MapDraw.B(k, x0 + 1.5f, 1.6f, z - 0.4f, x0 + 3.8f, 2.5f, z + 0.4f, 11);
            MapDraw.B(k, x0 + 0.4f, 2.8f, z - 0.4f, x0 + 1.6f, 3.4f, z + 0.4f, 11);
            MapDraw.B(k, x1 - 2.2f, 2.8f, z - 0.4f, x1 - 0.4f, 3.4f, z + 0.4f, 11);
        }

        private static void Forklift(int k, float x, float z, bool alongX)
        {
            if (alongX)
            {
                MapDraw.B(k, x - 1.1f, 0.3f, z - 0.6f, x + 0.6f, 1.2f, z + 0.6f, 10);
                MapDraw.B(k, x - 1f, 1.2f, z - 0.55f, x - 0.9f, 2.3f, z - 0.45f, 12);
                MapDraw.B(k, x - 1f, 1.2f, z + 0.45f, x - 0.9f, 2.3f, z + 0.55f, 12);
                MapDraw.B(k, x - 1.1f, 2.3f, z - 0.6f, x + 0.3f, 2.4f, z + 0.6f, 12);
                MapDraw.B(k, x + 0.6f, 0.1f, z - 0.5f, x + 0.75f, 2f, z + 0.5f, 12);
                MapDraw.B(k, x + 0.75f, 0.1f, z - 0.45f, x + 1.9f, 0.18f, z - 0.25f, 3);
                MapDraw.B(k, x + 0.75f, 0.1f, z + 0.25f, x + 1.9f, 0.18f, z + 0.45f, 3);
                MapDraw.B(k, x - 0.9f, 0f, z - 0.68f, x - 0.3f, 0.6f, z + 0.68f, 17);
                MapDraw.B(k, x + 0f, 0f, z - 0.68f, x + 0.5f, 0.5f, z + 0.68f, 17);
            }
        }

        private static void Box(int k, float x, float z, int level, int paint)
        {
            float y = (float)level * 2.6f;
            MapDraw.B(k, x, y, z, x + 6.1f, y + 2.6f, z + 2.44f, paint);
            MapDraw.B(k, x + 6.1f, y + 0.1f, z + 0.1f, x + 6.1f + 0.04f, y + 2.6f - 0.1f, z + 2.44f - 0.1f, 12);
            for (float xi = x + 0.8f; xi < x + 6.1f - 0.5f; xi += 1.1f)
            {
                MapDraw.B(k, xi, y + 0.15f, z - 0.04f, xi + 0.12f, y + 2.6f - 0.15f, z, paint);
                MapDraw.B(k, xi, y + 0.15f, z + 2.44f, xi + 0.12f, y + 2.6f - 0.15f, z + 2.44f + 0.04f, paint);
            }
        }

        private static void Containers(int k)
        {
            Box(k, -6f, -23.2f, 0, 5);
            Box(k, -6f, -23.2f, 1, 6);
            Box(k, 2f, -23.2f, 0, 7);
            Box(k, 2f, -23.2f, 1, 5);
            Box(k, 10f, -23.2f, 0, 8);
            Box(k, 10f, -23.2f, 1, 9);
            Box(k, 19f, -23.2f, 0, 6);
            Box(k, 25.3f, -23.2f, 0, 5);
            Box(k, 25.3f, -23.2f, 1, 7);
            Box(k, -6f, -15.6f, 0, 9);
            Box(k, 4f, -15.6f, 0, 5);
            Box(k, 4f, -15.6f, 1, 8);
            Box(k, 10.1f, -15.6f, 0, 6);
            Box(k, 24f, -15.6f, 0, 7);
            MapDraw.Stairs(k, new Vector3(21.6f, 0f, -14.38f), new Vector3(16.2f, 2.6f, -14.38f), 2f, 11);
            MapDraw.Stairs(k, new Vector3(15.9f, 2.6f, -14.38f), new Vector3(10.1f, 5.2f, -14.38f), 2f, 11);
            MapDraw.B(k, 5.4f, 5.0499997f, -20.76f, 6.6f, 5.2f, -15.6f, 11);
            Box(k, 2f, -9.4f, 0, 8);
            MapDraw.Tn(k, 18f, 1.3f, -8.179999f, 15f, 6.1f, 2.6f, 2.44f, 6);
            Box(k, 26f, -9.4f, 0, 9);
            Box(k, 26f, -9.4f, 1, 5);
        }

        private static void Crane(int k)
        {
            float[] xs = new float[2] { 17.9f, 31.9f };
            foreach (float x in xs)
            {
                float[] zs = new float[2] { -25f, -11f };
                foreach (float z in zs)
                {
                    MapDraw.B(k, x - 0.4f, 0f, z - 0.4f, x + 0.4f, 12f, z + 0.4f, 10);
                }
                MapDraw.B(k, x - 0.45f, 12f, -25.45f, x + 0.45f, 13f, -10.55f, 10);
                zs = new float[2] { -25f, -11f };
                foreach (float z in zs)
                {
                    MapDraw.B(k, x - 0.6f, 0f, z - 0.6f, x + 0.6f, 0.2f, z + 0.6f, 10);
                }
            }
            MapDraw.B(k, 17.45f, 12.2f, -18.6f, 32.35f, 13.2f, -17.4f, 10);
            MapDraw.B(k, 24.5f, 11.4f, -18.8f, 27.5f, 12.2f, -17.2f, 12);
            xs = new float[2] { 24.9f, 27.1f };
            foreach (float x in xs)
            {
                MapDraw.B(k, x - 0.04f, 10.1f, -18.04f, x + 0.04f, 11.4f, -17.96f, 12);
            }
            MapDraw.B(k, 22.95f, 7.5f, -19.2f, 29.05f, 10.1f, -16.76f, 8);
        }

        private static void Yard(int k)
        {
            MapDraw.B(k, -33f, 0f, -4.6f, 33f, 0.01f, -4.45f, 2);
            float[] xs = new float[3] { -15f, 6.5f, 27f };
            foreach (float x in xs)
            {
                MapDraw.B(k, x, 0f, -5.2f, x + 2.8f, 0.35f, -4.6f, 0);
                MapDraw.B(k, x + 0.1f, 0.35f, -5.05f, x + 2.7f, 0.95f, -4.75f, 0);
            }
            MapDraw.B(k, -34.6f, 0.4f, -9.6f, -28.4f, 3.2f, -7f, 18);
            MapDraw.B(k, -34.8f, 3.2f, -9.8f, -28.2f, 3.4f, -6.8f, 3);
            xs = new float[2] { -34.2f, -28.8f };
            foreach (float x in xs)
            {
                float[] zs = new float[2] { -9.4f, -7.2f };
                foreach (float z in zs)
                {
                    MapDraw.B(k, x - 0.2f, 0f, z - 0.2f, x + 0.2f, 0.4f, z + 0.2f, 0);
                }
            }
            MapDraw.B(k, -33.6f, 1.4f, -7f, -31.4f, 2.6f, -6.96f, 13);
            MapDraw.B(k, -30.6f, 0.4f, -7f, -29.4f, 2.6f, -6.97f, 12);
            MapDraw.B(k, -30.8f, 0f, -6.96f, -29.2f, 0.4f, -6.2f, 3);
            MapDraw.B(k, -21.5f, 0f, -10f, -20.3f, 1.2f, -8.8f, 11);
            MapDraw.B(k, -20.2f, 0f, -10f, -19f, 1.2f, -8.8f, 11);
            MapDraw.B(k, -21f, 1.2f, -9.8f, -19.8f, 2.4f, -8.6f, 11);
            MapDraw.B(k, -9.2f, 0f, -18.2f, -7.8f, 1.2f, -16.8f, 11);
            MapDraw.B(k, -7.6f, 0f, -18.4f, -6.4f, 0.9f, -17.2f, 11);
            MapDraw.B(k, 32.6f, 0f, -14.5f, 34.2f, 1.2f, -12.9f, 11);
            for (int l = 0; l < 4; l++)
            {
                MapDraw.B(k, 12.4f, (float)l * 0.16f, -6.4f, 13.6f, (float)l * 0.16f + 0.13f, -5.4f, 11);
            }
            Forklift(k, -2f, -5.6f, alongX: true);
            MapDraw.B(k, -24.2f, 0f, -5.7f, -23.8f, 8f, -5.3f, 3);
            MapDraw.B(k, -24.6f, 8f, -6f, -23.4f, 8.3f, -5f, 12);
            MapDraw.B(k, 11.8f, 0f, -12.1f, 12.2f, 8f, -11.7f, 3);
            MapDraw.B(k, 11.4f, 8f, -12.4f, 12.6f, 8.3f, -11.4f, 12);
            Vector2[] spots = new Vector2[3]
            {
                new Vector2(-11.2f, -12.2f),
                new Vector2(-10.4f, -12.2f),
                new Vector2(-10.8f, -11.4f)
            };
            for (int i = 0; i < spots.Length; i++)
            {
                Vector2 spot = spots[i];
                MapDraw.B(k, spot.x - 0.3f, 0f, spot.y - 0.3f, spot.x + 0.3f, 0.9f, spot.y + 0.3f, 6);
            }
        }
    }
}
