// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using UnityEngine;

namespace Strafth.Duels
{

    internal static class LodgeMap
    {
        public const float HalfX = 30f;

        public const float HalfZ = 30f;

        public const float WallH = 6f;

        public const float Ceiling = 18f;

        public const int Snow = 0;

        public const int Ice = 1;

        public const int Log = 2;

        public const int Stone = 3;

        public const int Roof = 4;

        public const int Pine = 5;

        public const int Bark = 6;

        public const int Red = 7;

        public const int Glass = 8;

        public const int Metal = 9;

        public const int Fire = 10;

        public const int Floor = 11;

        public const int Orange = 12;

        public const int Dark = 13;

        public const int Deck = 14;

        public const int Fabric = 15;

        public static readonly Color[][] Palette = new Color[16][]
        {
            MapDraw.P(0.92f, 0.94f, 0.97f, 0.84f, 0.87f, 0.91f),
            MapDraw.P(0.7f, 0.82f, 0.9f, 0.64f, 0.76f, 0.84f),
            MapDraw.P(0.52f, 0.36f, 0.24f, 0.48f, 0.33f, 0.22f),
            MapDraw.P(0.58f, 0.58f, 0.6f, 0.52f, 0.52f, 0.54f),
            MapDraw.P(0.9f, 0.92f, 0.95f, 0.4f, 0.28f, 0.2f),
            MapDraw.P(0.2f, 0.36f, 0.26f, 0.18f, 0.32f, 0.23f),
            MapDraw.P(0.38f, 0.28f, 0.2f, 0.35f, 0.26f, 0.18f),
            MapDraw.P(0.7f, 0.18f, 0.16f, 0.64f, 0.16f, 0.14f),
            MapDraw.P(0.32f, 0.4f, 0.48f, 0.29f, 0.36f, 0.44f),
            MapDraw.P(0.5f, 0.52f, 0.55f, 0.45f, 0.47f, 0.5f),
            MapDraw.P(1f, 0.55f, 0.18f, 1f, 0.45f, 0.12f),
            MapDraw.P(0.56f, 0.42f, 0.28f, 0.52f, 0.39f, 0.26f),
            MapDraw.P(0.95f, 0.55f, 0.15f, 0.95f, 0.55f, 0.15f),
            MapDraw.P(0.16f, 0.16f, 0.17f, 0.14f, 0.14f, 0.15f),
            MapDraw.P(0.48f, 0.36f, 0.25f, 0.44f, 0.33f, 0.23f),
            MapDraw.P(0.3f, 0.4f, 0.62f, 0.27f, 0.36f, 0.56f)
        };

        public static readonly string[] Skins = new string[16]
        {
            "grain", "glass", "siding", "stone", "grain|wood", "leaves", "bark", "paint", "glass", "metal",
            "plain+glow", "planks", "paint", "metal", "planks", "fabric"
        };

        public static readonly Vector3[] Spawns = new Vector3[16]
        {
            new Vector3(-19.5f, 0.2f, -20.5f),
            new Vector3(19.5f, 0.2f, 20.5f),
            new Vector3(12f, 2.6f, -23f),
            new Vector3(-12f, 2.6f, 23f),
            new Vector3(-27f, 0f, -6f),
            new Vector3(27f, 0f, 6f),
            new Vector3(8f, 0f, -9f),
            new Vector3(-8f, 0f, 9f),
            new Vector3(-12.5f, 3.7f, -18f),
            new Vector3(12.5f, 3.7f, 18f),
            new Vector3(23.5f, 0.1f, -9.5f),
            new Vector3(-23.5f, 0.1f, 9.5f),
            new Vector3(-20f, 0f, -28f),
            new Vector3(20f, 0f, 28f),
            new Vector3(3f, 0f, -18f),
            new Vector3(-3f, 0f, 18f)
        };

        private const float LX0 = -24f;

        private const float LX1 = -10f;

        private const float LZ0 = -26f;

        private const float LZ1 = -16f;

        private const float T = 0.35f;

        private const float F1 = 0.2f;

        private const float C1 = 3.4f;

        private const float F2 = 3.7f;

        private const float Top = 6.6f;

        public static void Build(IMapSink sink)
        {
            MapDraw.S = sink;
            try
            {
                MapDraw.B(0, -30f, -1f, -30f, 30f, 0f, 30f, 0);
                MapDraw.Boundary(30f, 30f, 6f, 18f, 3);
                Pond();
                for (int i = 0; i <= 2; i += 2)
                {
                    PondSide(i);
                    Lodge(i);
                    LiftStation(i);
                    Cabin(i);
                    Outside(i);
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

        private static void Pond()
        {
            MapDraw.S.Octagon(Vector3.zero, 6.5f, 0f, 0.05f, 1);
        }

        private static void PondSide(int k)
        {
            MapDraw.Tn(k, -6.8f, 0.5f, -3.2f, 25f, 1.8f, 1f, 1.4f, 3);
            MapDraw.Tn(k, 4.5f, 0.6f, -6f, -15f, 2.2f, 1.2f, 1.5f, 3);
            MapDraw.B(k, 1.8f, 0.05f, -3.6f, 3.4f, 2.2f, -2f, 2);
            MapDraw.B(k, 1.7f, 2.2f, -3.7f, 3.5f, 2.4f, -1.9f, 4);
            MapDraw.B(k, 2.2f, 0.05f, -2.02f, 3f, 1.9f, -1.98f, 13);
        }

        private static void Lodge(int k)
        {
            MapDraw.B(k, -24f, -0.5f, -26f, -10f, 0.2f, -16f, 11);
            MapDraw.WallX(k, -24f, -10f, -16.35f, -16f, 0.2f, 6.6f, 2, -18f, -16.4f, 0.2f, 2.6f, -22.5f, -20.5f, 1f, 2.3f, -13.5f, -11.5f, 1f, 2.3f, -15f, -13.6f, 3.7f, 6f, -22f, -20f, 4.4f, 5.7f);
            MapDraw.WallX(k, -24f, -10f, -26f, -25.65f, 0.2f, 6.6f, 2, -21f, -19.8f, 0.2f, 2.6f, -15f, -13f, 1f, 2.3f, -22f, -20f, 4.4f, 5.7f);
            MapDraw.WallZ(k, -25.65f, -16.35f, -24f, -23.65f, 0.2f, 6.6f, 2, -22f, -20f, 1f, 2.3f);
            MapDraw.WallZ(k, -25.65f, -16.35f, -10.35f, -10f, 0.2f, 6.6f, 2, -19.5f, -18.1f, 0.2f, 2.6f, -24f, -22f, 4.4f, 5.7f);
            MapDraw.B(k, -23.65f, 0.2f, -22.5f, -22.6f, 2f, -19.5f, 3);
            MapDraw.B(k, -22.62f, 0.5f, -21.6f, -22.58f, 1.2f, -20.4f, 10);
            MapDraw.B(k, -24.9f, 0f, -21.6f, -24f, 10f, -20.4f, 3);
            MapDraw.Stairs(k, new Vector3(-11f, 0.2f, -24.95f), new Vector3(-17.2f, 3.7f, -24.95f), 1.4f, 11);
            MapDraw.B(k, -23.65f, 3.4f, -24f, -10.35f, 3.7f, -16.35f, 11);
            MapDraw.B(k, -23.65f, 3.4f, -25.65f, -17.2f, 3.7f, -24f, 11);
            MapDraw.RailX(k, -16.9f, -10.6f, -23.95f, 3.7f, 2);
            MapDraw.B(k, -16.5f, 3.4f, -16f, -11.5f, 3.7f, -14.6f, 14);
            MapDraw.RailX(k, -16.5f, -11.5f, -14.65f, 3.7f, 2);
            MapDraw.RailZ(k, -16f, -14.65f, -16.45f, 3.7f, 2);
            float[] array = new float[2] { -16.3f, -11.7f };
            foreach (float num in array)
            {
                MapDraw.B(k, num - 0.12f, 0f, -14.9f, num + 0.12f, 3.4f, -14.66f, 2);
            }
            MapDraw.Stairs(k, new Vector3(-5.5f, 0f, -15.3f), new Vector3(-11.5f, 3.7f, -15.3f), 1.4f, 14);
            MapDraw.Ramp(k, new Vector3(-17f, 6.5499997f, -15.4f), new Vector3(-17f, 9f, -21f), 15.2f, 0.3f, 4);
            MapDraw.Ramp(k, new Vector3(-17f, 6.5499997f, -26.6f), new Vector3(-17f, 9f, -21f), 15.2f, 0.3f, 4);
            GableK(k, -24f, -23.65f, -26f, -16f, -21f, 6.6f, 8.8f, 2);
            GableK(k, -10.35f, -10f, -26f, -16f, -21f, 6.6f, 8.8f, 2);
            MapDraw.B(k, -21.8f, 0.2f, -18.6f, -19.4f, 1.0500001f, -17.8f, 15);
            MapDraw.B(k, -15.5f, 0.2f, -21.8f, -14f, 0.95f, -20.3f, 11);
            MapDraw.B(k, -22.8f, 3.7f, -20f, -20.8f, 4.3f, -16.8f, 15);
            MapDraw.B(k, -13f, 3.7f, -22.6f, -11.4f, 4.5f, -21.6f, 2);
        }

        private static void LiftStation(int k)
        {
            MapDraw.B(k, 8f, 2.35f, -26f, 20f, 2.6f, -20f, 14);
            float[] array = new float[3] { 8.2f, 14f, 19.8f };
            foreach (float num in array)
            {
                float[] array2 = new float[2] { -25.8f, -20.2f };
                foreach (float num2 in array2)
                {
                    MapDraw.B(k, num - 0.15f, 0f, num2 - 0.15f, num + 0.15f, 2.35f, num2 + 0.15f, 2);
                }
            }
            MapDraw.RailX(k, 8f, 9.9f, -20.05f, 2.6f, 2);
            MapDraw.RailX(k, 12.1f, 20f, -20.05f, 2.6f, 2);
            MapDraw.RailZ(k, -26f, -20f, 8.05f, 2.6f, 2);
            MapDraw.RailZ(k, -26f, -20f, 19.95f, 2.6f, 2);
            MapDraw.Stairs(k, new Vector3(11f, 0f, -16f), new Vector3(11f, 2.6f, -20f), 2f, 14);
            array = new float[2] { 8.6f, 13.4f };
            foreach (float num3 in array)
            {
                float[] array2 = new float[2] { -25.5f, -21.5f };
                foreach (float num4 in array2)
                {
                    MapDraw.B(k, num3 - 0.12f, 2.6f, num4 - 0.12f, num3 + 0.12f, 5f, num4 + 0.12f, 2);
                }
            }
            MapDraw.B(k, 8.2f, 5f, -26f, 13.8f, 5.25f, -21f, 4);
            MapDraw.B(k, 8.6f, 2.6f, -25.9f, 13.4f, 3.6999998f, -25.6f, 2);
            MapDraw.B(k, 16.6f, 2.6f, -24.2f, 17.4f, 7.2f, -23.4f, 9);
            MapDraw.B(k, 15f, 7.2f, -24f, 19f, 7.5f, -23.6f, 9);
            array = new float[2] { 15.2f, 18.8f };
            foreach (float num5 in array)
            {
                MapDraw.B(k, num5 - 0.03f, 6.9f, -29.9f, num5 + 0.03f, 6.96f, -23.6f, 13);
            }
            Vector2[] array3 = new Vector2[2]
            {
                new Vector2(15.2f, -27.5f),
                new Vector2(18.8f, -28.6f)
            };
            for (int i = 0; i < array3.Length; i++)
            {
                Vector2 vector = array3[i];
                MapDraw.B(k, vector.x - 0.03f, 4.9f, vector.y - 0.03f, vector.x + 0.03f, 6.9f, vector.y + 0.03f, 13);
                MapDraw.B(k, vector.x - 0.6f, 4.6f, vector.y - 0.3f, vector.x + 0.6f, 4.9f, vector.y + 0.3f, 7);
            }
            MapDraw.B(k, 15f, 0f, -24.4f, 16.2f, 1.2f, -23.2f, 2);
            MapDraw.B(k, 9f, 0f, -25.6f, 10.2f, 1.1f, -24.4f, 2);
        }

        private static void Cabin(int k)
        {
            MapDraw.B(k, 20f, -0.5f, -12f, 27f, 0.1f, -6f, 11);
            MapDraw.WallX(k, 20f, 27f, -6.3f, -6f, 0.1f, 3f, 2, 22f, 24.5f, 1.1f, 2.2f);
            MapDraw.WallX(k, 20f, 27f, -12f, -11.7f, 0.1f, 3f, 2, 23f, 25f, 1.1f, 2.2f);
            MapDraw.WallZ(k, -11.7f, -6.3f, 20f, 20.3f, 0.1f, 3f, 2, -9.7f, -8.3f, 0.1f, 2.4f);
            MapDraw.WallZ(k, -11.7f, -6.3f, 26.7f, 27f, 0.1f, 3f, 2);
            MapDraw.Ramp(k, new Vector3(23.5f, 2.95f, -5.6f), new Vector3(23.5f, 4.4f, -9f), 7.6f, 0.25f, 4);
            MapDraw.Ramp(k, new Vector3(23.5f, 2.95f, -12.4f), new Vector3(23.5f, 4.4f, -9f), 7.6f, 0.25f, 4);
            GableK(k, 20f, 20.3f, -12f, -6f, -9f, 3f, 4.3f, 2);
            GableK(k, 26.7f, 27f, -12f, -6f, -9f, 3f, 4.3f, 2);
            MapDraw.B(k, 25.8f, 0.1f, -11.6f, 26.6f, 1f, -10.6f, 13);
            MapDraw.B(k, 21f, 0.1f, -11.6f, 23f, 0.7f, -10.6f, 15);
        }

        private static void PineTree(int k, float x, float z, float h)
        {
            float num = Mathf.Max(2.4f, h * 0.3f);
            MapDraw.B(k, x - 0.2f, 0f, z - 0.2f, x + 0.2f, num, z + 0.2f, 6);
            MapDraw.B(k, x - 1.6f, num, z - 1.6f, x + 1.6f, h * 0.55f, z + 1.6f, 5);
            MapDraw.B(k, x - 1.1f, h * 0.55f, z - 1.1f, x + 1.1f, h * 0.8f, z + 1.1f, 5);
            MapDraw.B(k, x - 0.6f, h * 0.8f, z - 0.6f, x + 0.6f, h, z + 0.6f, 5);
            MapDraw.B(k, x - 0.6f, h, z - 0.6f, x + 0.6f, h + 0.08f, z + 0.6f, 0);
        }

        private static void Snowman(int k, float x, float z)
        {
            MapDraw.B(k, x - 0.5f, 0f, z - 0.5f, x + 0.5f, 0.9f, z + 0.5f, 0);
            MapDraw.B(k, x - 0.35f, 0.9f, z - 0.35f, x + 0.35f, 1.5f, z + 0.35f, 0);
            MapDraw.B(k, x - 0.25f, 1.5f, z - 0.25f, x + 0.25f, 1.95f, z + 0.25f, 0);
            MapDraw.B(k, x - 0.05f, 1.68f, z + 0.25f, x + 0.05f, 1.75f, z + 0.5f, 12);
            MapDraw.B(k, x - 0.3f, 1.95f, z - 0.3f, x + 0.3f, 2f, z + 0.3f, 13);
            MapDraw.B(k, x - 0.2f, 2f, z - 0.2f, x + 0.2f, 2.3f, z + 0.2f, 13);
        }

        private static void Fence(int k, float x0, float x1, float z)
        {
            for (float num = x0; num <= x1 + 0.01f; num += 2f)
            {
                MapDraw.B(k, num - 0.08f, 0f, z - 0.08f, num + 0.08f, 1.1f, z + 0.08f, 2);
            }
            MapDraw.B(k, x0, 0.45f, z - 0.05f, x1, 0.6f, z + 0.05f, 2);
            MapDraw.B(k, x0, 0.85f, z - 0.05f, x1, 1f, z + 0.05f, 2);
        }

        private static void Outside(int k)
        {
            PineTree(k, -6f, -12.5f, 7f);
            PineTree(k, 4f, -13.5f, 6f);
            PineTree(k, -28f, -13f, 8f);
            PineTree(k, 28f, -2.5f, 7.5f);
            PineTree(k, -2f, -27f, 6.5f);
            PineTree(k, 24f, -17f, 7f);
            Snowman(k, -4f, -7f);
            Snowman(k, 15f, -12f);
            MapDraw.B(k, -9.2f, 0f, -24f, -8f, 1.2f, -20.6f, 2);
            MapDraw.B(k, 27.3f, 0f, -11f, 28.5f, 1f, -8f, 2);
            Fence(k, -30f, -25f, -13.5f);
            Fence(k, 20f, 27f, -14.5f);
            MapDraw.B(k, -9.4f, 0f, -6.6f, -8.2f, 0.35f, -5.8f, 7);
            MapDraw.B(k, 7f, 0f, -3.5f, 9f, 0.45f, -3f, 2);
            MapDraw.B(k, 7f, 0.45f, -3.5f, 9f, 0.95f, -3.35f, 2);
            MapDraw.B(k, -14f, 0f, -9f, -10f, 1.3f, -8.4f, 0);
            MapDraw.B(k, -14f, 0f, -8.4f, -13.4f, 1.3f, -6.6f, 0);
            MapDraw.B(k, -10.6f, 0f, -8.4f, -10f, 1.3f, -6.6f, 0);
            MapDraw.B(k, 13f, 0f, -5f, 15.6f, 1.1f, -3.4f, 0);
            MapDraw.B(k, -1.5f, 0f, -21.5f, 1.5f, 1.2f, -20f, 0);
            MapDraw.B(k, -22f, 0f, 3.8f, -18f, 2.4f, 4.1f, 2);
            MapDraw.B(k, -22f, 0f, 1.2f, -21.7f, 2.4f, 3.8f, 2);
            MapDraw.B(k, -18.3f, 0f, 1.2f, -18f, 2.4f, 3.8f, 2);
            MapDraw.B(k, -22.2f, 2.4f, 1f, -17.8f, 2.6f, 4.3f, 4);
            MapDraw.B(k, -21.6f, 0f, 2.6f, -18.4f, 1.2f, 3.7f, 2);
            MapDraw.B(k, 16f, 0.2f, -7.9f, 18.2f, 1f, -7f, 7);
            MapDraw.B(k, 16.2f, 1f, -7.8f, 17f, 1.2f, -7.1f, 13);
            MapDraw.B(k, 15.8f, 0f, -8f, 18.4f, 0.2f, -7.8f, 9);
            MapDraw.B(k, 15.8f, 0f, -7.1f, 18.4f, 0.2f, -6.9f, 9);
            MapDraw.Ramp(k, new Vector3(-12f, 0f, -27.8f), new Vector3(-12f, 0.9f, -30f), 10f, 0.9f, 0);
            MapDraw.Ramp(k, new Vector3(27.8f, 0f, -20f), new Vector3(30f, 0.9f, -20f), 8f, 0.9f, 0);
            Vector2[] array = new Vector2[2]
            {
                new Vector2(-8f, -13.6f),
                new Vector2(6f, -19f)
            };
            for (int i = 0; i < array.Length; i++)
            {
                Vector2 vector = array[i];
                MapDraw.B(k, vector.x - 0.08f, 0f, vector.y - 0.08f, vector.x + 0.08f, 3.6f, vector.y + 0.08f, 13);
                MapDraw.B(k, vector.x - 0.25f, 3.6f, vector.y - 0.25f, vector.x + 0.25f, 4.1f, vector.y + 0.25f, 10);
            }
        }
    }
}
