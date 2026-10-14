// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strafth.Duels
{
    // What a map layout is built with. The game builds it into an arena (NuketownSink), the preview tool into a
    // picture, from the same layout code.
    internal interface IMapSink
    {
        // a box lined up with the axes
        void Box(Vector3 min, Vector3 max, int mat);
        // a box turned around its middle (degrees, around the up axis)
        void Turned(Vector3 center, float yaw, Vector3 size, int mat);
        // a sloped slab from one point to another, both on its top surface (roofs)
        void Tilt(Vector3 from, Vector3 to, float width, float thick, int mat);
        // the triangle at the end of a roof: x0 to x1 thick, its base from z0 to z1 at y0, its top at (apexZ, y1)
        void Gable(float x0, float x1, float z0, float z1, float apexZ, float y0, float y1, int mat);
        // a slope you can't see, laid over steps so walking up them is smooth
        void Slope(Vector3 from, Vector3 to, float width);
        // a sign: text on a board, facing yaw
        void Sign(Vector3 at, float yaw, string text, float size, Color color, Vector2 box);
        // a wall you can't see
        void Invisible(Vector3 min, Vector3 max);
    }

    // Nuketown: two houses facing each other across a street, a bus in the middle, a cul-de-sac at one end and a
    // dead end at the other, fenced backyards behind the houses. The two houses (with their garages, yards and
    // everything in them) are the same layout turned around the middle of the map, so neither side has the better
    // one. About 76 by 62 meters, for up to 8 players.
    //
    // x runs along the street (the cul-de-sac is at +x), z across it, the yellow house is on the -z side. All sizes
    // in meters, the ground is at 0.
    internal static class NuketownMap
    {
        // the walls round the map are low enough to see the sky over, and carry on up unseen
        public const float HalfX = 38f, HalfZ = 31f, WallH = 7f, Ceiling = 18f;

        // ---------------------------------------------------------- colors (top, sides)

        public const int Grass = 0, Asphalt = 1, Concrete = 2, Wood = 3, Yellow = 4, Green = 5, RoofRed = 6, RoofSlate = 7,
            White = 8, Cream = 9, Fence = 10, Sand = 11, Rock = 12, Brick = 13, Dark = 14, Tire = 15, Teal = 16, Red = 17,
            Blue = 18, Pink = 19, Mint = 20, Leaves = 21, Bark = 22, Line = 23, Metal = 24, Glass = 25, Island = 26,
            GarageRoof = 27, Floor = 28, Sofa = 29, Bed = 30;

        public static readonly Color[][] Palette =
        {
            P(0.38f, 0.56f, 0.27f, 0.40f, 0.31f, 0.22f), // grass, dirt sides
            P(0.22f, 0.23f, 0.25f, 0.26f, 0.26f, 0.27f), // asphalt
            P(0.74f, 0.73f, 0.70f, 0.64f, 0.63f, 0.60f), // concrete
            P(0.56f, 0.39f, 0.25f, 0.62f, 0.61f, 0.58f), // wooden floor, concrete foundation
            P(0.95f, 0.82f, 0.42f, 0.95f, 0.82f, 0.42f), // yellow house
            P(0.52f, 0.72f, 0.55f, 0.52f, 0.72f, 0.55f), // green house
            P(0.50f, 0.24f, 0.20f, 0.42f, 0.20f, 0.17f), // red roof
            P(0.28f, 0.31f, 0.36f, 0.24f, 0.26f, 0.30f), // slate roof
            P(0.95f, 0.95f, 0.92f, 0.92f, 0.92f, 0.89f), // white trim and fences
            P(0.92f, 0.88f, 0.78f, 0.90f, 0.86f, 0.76f), // cream inside walls
            P(0.60f, 0.44f, 0.30f, 0.55f, 0.40f, 0.27f), // wooden fence
            P(0.84f, 0.74f, 0.56f, 0.82f, 0.71f, 0.53f), // desert sand
            P(0.58f, 0.48f, 0.39f, 0.52f, 0.43f, 0.35f), // rock
            P(0.66f, 0.33f, 0.26f, 0.62f, 0.30f, 0.24f), // brick
            P(0.20f, 0.20f, 0.22f, 0.18f, 0.18f, 0.20f), // dark (grill, tv)
            P(0.09f, 0.09f, 0.10f, 0.09f, 0.09f, 0.10f), // tires
            P(0.27f, 0.58f, 0.60f, 0.25f, 0.55f, 0.57f), // teal bus
            P(0.74f, 0.17f, 0.14f, 0.70f, 0.15f, 0.12f), // red truck
            P(0.46f, 0.66f, 0.86f, 0.43f, 0.62f, 0.82f), // blue car
            P(0.92f, 0.62f, 0.68f, 0.88f, 0.58f, 0.64f), // pink car
            P(0.55f, 0.84f, 0.72f, 0.52f, 0.80f, 0.68f), // mint car
            P(0.30f, 0.50f, 0.24f, 0.27f, 0.45f, 0.21f), // leaves
            P(0.40f, 0.29f, 0.20f, 0.38f, 0.27f, 0.19f), // bark
            P(0.90f, 0.76f, 0.24f, 0.90f, 0.76f, 0.24f), // road line
            P(0.55f, 0.57f, 0.60f, 0.50f, 0.52f, 0.55f), // metal
            P(0.24f, 0.32f, 0.38f, 0.22f, 0.29f, 0.35f), // car windows
            P(0.40f, 0.58f, 0.29f, 0.70f, 0.69f, 0.66f), // planter: grass top, concrete curb
            P(0.46f, 0.46f, 0.48f, 0.60f, 0.59f, 0.56f), // flat garage roof
            P(0.52f, 0.37f, 0.24f, 0.52f, 0.37f, 0.24f), // upstairs floor
            P(0.52f, 0.36f, 0.42f, 0.48f, 0.33f, 0.39f), // sofa
            P(0.62f, 0.70f, 0.82f, 0.58f, 0.66f, 0.78f), // bed
        };

        private static Color[] P(float r, float g, float b, float r2, float g2, float b2)
        {
            return new[] { new Color(r, g, b), new Color(r2, g2, b2) };
        }

        // ---------------------------------------------------------- spawns

        // The first eight spread over the whole map, for the start. Then the rest. Every spot has its twin turned
        // around the middle right after it.
        public static readonly Vector3[] Spawns =
        {
            new Vector3(-20f, 0f, -28f), new Vector3(20f, 0f, 28f),      // behind the houses
            new Vector3(30f, 0f, -14f), new Vector3(-30f, 0f, 14f),      // the far yards
            new Vector3(-30f, 0.03f, -3f), new Vector3(30f, 0.03f, 3f),  // the dead end, the cul-de-sac
            new Vector3(-24f, 0f, -11f), new Vector3(24f, 0f, 11f),      // front yards
            new Vector3(24f, 0f, -28f), new Vector3(-24f, 0f, 28f),
            new Vector3(11f, 0f, -18f), new Vector3(-11f, 0f, 18f),      // beside the garages
            new Vector3(-29f, 0f, -27f), new Vector3(29f, 0f, 27f),
            new Vector3(-22f, 0.03f, -3f), new Vector3(22f, 0.03f, 3f),  // the street
        };

        // ---------------------------------------------------------- building

        private static IMapSink s;

        public static void Build(IMapSink sink)
        {
            s = sink;
            try
            {
                Ground();
                Boundary();
                Street();
                CulDeSac();
                DeadEnd();
                // the yellow house side as it is, the green house side turned around the middle
                Side(0, Yellow, RoofRed, Pink);
                Side(2, Green, RoofSlate, Mint);
            }
            finally { s = null; }
        }

        // A point turned around the middle of the map, k quarter turns (0 or 2 here).
        public static Vector3 Turn(Vector3 v, int k)
        {
            for (int i = 0; i < (k & 3); i++) v = new Vector3(v.z, v.y, -v.x);
            return v;
        }

        private static void B(int k, float x0, float y0, float z0, float x1, float y1, float z1, int m)
        {
            Vector3 a = Turn(new Vector3(x0, y0, z0), k), b = Turn(new Vector3(x1, y1, z1), k);
            s.Box(Vector3.Min(a, b), Vector3.Max(a, b), m);
        }

        private static void Tn(int k, float cx, float cy, float cz, float yaw, float sx, float sy, float sz, int m)
        {
            s.Turned(Turn(new Vector3(cx, cy, cz), k), yaw + 90f * k, new Vector3(sx, sy, sz), m);
        }

        // A wall along x (from x0 to x1, z0 to z1 thick, y0 to y1 high) with openings cut out of it: each one is
        // four numbers, from x, to x, from y, to y.
        private static void WallX(int k, float x0, float x1, float z0, float z1, float y0, float y1, int m, params float[] holes)
        {
            Cut(x0, x1, y0, y1, holes, (a0, a1, b0, b1) => B(k, a0, b0, z0, a1, b1, z1, m));
        }

        // The same along z: each opening is from z, to z, from y, to y.
        private static void WallZ(int k, float z0, float z1, float x0, float x1, float y0, float y1, int m, params float[] holes)
        {
            Cut(z0, z1, y0, y1, holes, (a0, a1, b0, b1) => B(k, x0, b0, a0, x1, b1, a1, m));
        }

        // Splits a wall with openings into as few boxes as it takes: columns between the openings' edges, each
        // column's solid parts, and next to each other columns with the same solid parts made into one.
        private static void Cut(float a0, float a1, float y0, float y1, float[] h, Action<float, float, float, float> emit)
        {
            var cuts = new List<float> { a0, a1 };
            for (int i = 0; i + 3 < h.Length; i += 4)
            {
                cuts.Add(Mathf.Clamp(h[i], a0, a1));
                cuts.Add(Mathf.Clamp(h[i + 1], a0, a1));
            }
            cuts.Sort();
            List<float> run = null;
            float runFrom = a0;
            for (int c = 0; c + 1 < cuts.Count; c++)
            {
                float c0 = cuts[c], c1 = cuts[c + 1];
                if (c1 - c0 < 0.001f) continue;
                float mid = (c0 + c1) * 0.5f;
                var solid = new List<float> { y0, y1 };
                for (int i = 0; i + 3 < h.Length; i += 4)
                {
                    if (mid <= h[i] || mid >= h[i + 1]) continue;
                    var next = new List<float>();
                    for (int j = 0; j + 1 < solid.Count; j += 2)
                    {
                        float s0 = solid[j], s1 = solid[j + 1];
                        if (h[i + 2] > s0) { next.Add(s0); next.Add(Mathf.Min(s1, h[i + 2])); }
                        if (h[i + 3] < s1) { next.Add(Mathf.Max(s0, h[i + 3])); next.Add(s1); }
                    }
                    solid = next;
                }
                for (int j = solid.Count - 2; j >= 0; j -= 2) if (solid[j + 1] - solid[j] < 0.001f) solid.RemoveRange(j, 2);
                if (run != null && Same(run, solid)) continue;
                if (run != null) Emit(run, runFrom, c0, emit);
                run = solid;
                runFrom = c0;
            }
            if (run != null) Emit(run, runFrom, a1, emit);
        }

        private static bool Same(List<float> a, List<float> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (Mathf.Abs(a[i] - b[i]) > 0.001f) return false;
            return true;
        }

        private static void Emit(List<float> solid, float from, float to, Action<float, float, float, float> emit)
        {
            for (int j = 0; j + 1 < solid.Count; j += 2) emit(from, to, solid[j], solid[j + 1]);
        }

        // ---------------------------------------------------------- the ground, the walls round it

        private static void Ground()
        {
            // grass everywhere, the street and the rest sit on top of it
            B(0, -HalfX, -1f, -HalfZ, HalfX, 0f, HalfZ, Grass);
        }

        // Desert walls all round, with a wooden fence along their foot and a few rocks in front of them.
        private static void Boundary()
        {
            s.Invisible(new Vector3(-HalfX - 1f, WallH, -HalfZ - 1f), new Vector3(HalfX + 1f, Ceiling, -HalfZ));
            s.Invisible(new Vector3(-HalfX - 1f, WallH, HalfZ), new Vector3(HalfX + 1f, Ceiling, HalfZ + 1f));
            s.Invisible(new Vector3(-HalfX - 1f, WallH, -HalfZ), new Vector3(-HalfX, Ceiling, HalfZ));
            s.Invisible(new Vector3(HalfX, WallH, -HalfZ), new Vector3(HalfX + 1f, Ceiling, HalfZ));
            B(0, -HalfX - 1f, -1f, -HalfZ - 1f, HalfX + 1f, WallH, -HalfZ, Sand);
            B(0, -HalfX - 1f, -1f, HalfZ, HalfX + 1f, WallH, HalfZ + 1f, Sand);
            B(0, -HalfX - 1f, -1f, -HalfZ, -HalfX, WallH, HalfZ, Sand);
            B(0, HalfX, -1f, -HalfZ, HalfX + 1f, WallH, HalfZ, Sand);
            // the fence: boards along the foot of the long walls (the ends have rocks instead)
            B(0, -HalfX, 0f, -HalfZ, HalfX, 2.2f, -HalfZ + 0.12f, Fence);
            B(0, -HalfX, 0f, HalfZ - 0.12f, HalfX, 2.2f, HalfZ, Fence);
            // rocks heaped against the far corners
            Tn(0, -35.5f, 1.4f, -28.5f, 20f, 4.5f, 2.8f, 3.5f, Rock);
            Tn(0, 35.5f, 1.4f, 28.5f, 20f, 4.5f, 2.8f, 3.5f, Rock);
            Tn(0, 35.8f, 1.1f, -28.8f, -15f, 3.5f, 2.2f, 3f, Rock);
            Tn(0, -35.8f, 1.1f, 28.8f, -15f, 3.5f, 2.2f, 3f, Rock);
        }

        // ---------------------------------------------------------- the street

        private const float StreetZ = 6f, WalkZ = 8f, StreetTop = 0.03f, WalkTop = 0.12f;

        private static void Street()
        {
            B(0, -34f, -0.5f, -StreetZ, 26f, StreetTop, StreetZ, Asphalt);
            // sidewalks on both sides, up to where the cul-de-sac opens out
            B(0, -34f, -0.5f, -WalkZ, 16.5f, WalkTop, -StreetZ, Concrete);
            B(0, -34f, -0.5f, StreetZ, 16.5f, WalkTop, WalkZ, Concrete);
            // dashes down the middle, none under the bus
            for (float x = -31f; x < 15f; x += 4.5f)
            {
                if (x + 2f > -7f && x < 7f) continue;
                B(0, x, StreetTop, -0.08f, x + 2f, StreetTop + 0.02f, 0.08f, Line);
            }
            Bus();
            // a red pickup on one side of the bus, a blue car on the other
            Pickup(0, 12f, -3.2f, Red);
            Sedan(0, -12f, 3.2f, 0f, Blue);
        }

        // The bus in the middle of the street, along it. Its wheels stand on the street, the body is up off it, so
        // you can see (and shoot) feet underneath.
        private static void Bus()
        {
            const float L = 5.6f, W = 1.35f;
            B(0, -L, 0.6f, -W, L, 2.0f, W, Teal);
            B(0, -L, 2.0f, -W, L, 2.85f, W, Glass);
            B(0, -L - 0.05f, 2.85f, -W - 0.05f, L + 0.05f, 3.35f, W + 0.05f, Cream);
            // the window posts, so the window band reads as windows
            for (float x = -L + 1.4f; x < L - 0.5f; x += 1.6f)
            {
                B(0, x, 2.0f, -W - 0.04f, x + 0.18f, 2.85f, -W, Cream);
                B(0, x, 2.0f, W, x + 0.18f, 2.85f, W + 0.04f, Cream);
            }
            // the engine in front
            B(0, L, 0.6f, -W + 0.1f, L + 1.3f, 1.75f, W - 0.1f, Teal);
            B(0, L + 1.3f, 0.7f, -W + 0.1f, L + 1.45f, 1.0f, W - 0.1f, Metal);
            foreach (float x in new[] { -3.8f, 4.6f })
            {
                B(0, x - 0.55f, 0f, -W - 0.05f, x + 0.55f, 1.1f, -W + 0.35f, Tire);
                B(0, x - 0.55f, 0f, W - 0.35f, x + 0.55f, 1.1f, W + 0.05f, Tire);
            }
        }

        private static void Pickup(int k, float cx, float cz, int paint)
        {
            const float W = 1.0f;
            // hood, cab and the bed behind it, along x, nose to -x
            B(k, cx - 2.7f, 0.5f, cz - W, cx - 1.3f, 1.45f, cz + W, paint);
            B(k, cx - 1.3f, 0.5f, cz - W, cx + 0.3f, 1.45f, cz + W, paint);
            B(k, cx - 1.2f, 1.45f, cz - W + 0.08f, cx + 0.2f, 2.25f, cz + W - 0.08f, Glass);
            B(k, cx - 1.25f, 2.25f, cz - W + 0.05f, cx + 0.25f, 2.4f, cz + W - 0.05f, paint);
            B(k, cx + 0.3f, 0.5f, cz - W, cx + 3.0f, 0.75f, cz + W, paint);
            B(k, cx + 0.3f, 0.75f, cz - W, cx + 3.0f, 1.35f, cz - W + 0.12f, paint);
            B(k, cx + 0.3f, 0.75f, cz + W - 0.12f, cx + 3.0f, 1.35f, cz + W, paint);
            B(k, cx + 2.88f, 0.75f, cz - W + 0.12f, cx + 3.0f, 1.35f, cz + W - 0.12f, paint);
            Wheels(k, cx - 1.9f, cx + 2.0f, cz, W, 0.85f);
        }

        // A car along x, or along z when yaw is 90.
        private static void Sedan(int k, float cx, float cz, float yaw, int paint)
        {
            bool alongZ = Mathf.Abs(Mathf.DeltaAngle(yaw, 90f)) < 1f;
            const float L = 2.3f, W = 0.95f;
            if (!alongZ)
            {
                B(k, cx - L, 0.42f, cz - W, cx + L, 1.15f, cz + W, paint);
                B(k, cx - 1.1f, 1.15f, cz - W + 0.1f, cx + 1.0f, 1.8f, cz + W - 0.1f, Glass);
                B(k, cx - 1.15f, 1.8f, cz - W + 0.06f, cx + 1.05f, 1.9f, cz + W - 0.06f, paint);
                Wheels(k, cx - 1.5f, cx + 1.5f, cz, W, 0.75f);
            }
            else
            {
                B(k, cx - W, 0.42f, cz - L, cx + W, 1.15f, cz + L, paint);
                B(k, cx - W + 0.1f, 1.15f, cz - 1.1f, cx + W - 0.1f, 1.8f, cz + 1.0f, Glass);
                B(k, cx - W + 0.06f, 1.8f, cz - 1.15f, cx + W - 0.06f, 1.9f, cz + 1.05f, paint);
                foreach (float z in new[] { cz - 1.5f, cz + 1.5f })
                {
                    B(k, cx - W - 0.04f, 0f, z - 0.38f, cx - W + 0.25f, 0.76f, z + 0.38f, Tire);
                    B(k, cx + W - 0.25f, 0f, z - 0.38f, cx + W + 0.04f, 0.76f, z + 0.38f, Tire);
                }
            }
        }

        private static void Wheels(int k, float xa, float xb, float cz, float w, float d)
        {
            foreach (float x in new[] { xa, xb })
            {
                B(k, x - d * 0.5f, 0f, cz - w - 0.04f, x + d * 0.5f, d, cz - w + 0.25f, Tire);
                B(k, x - d * 0.5f, 0f, cz + w - 0.25f, x + d * 0.5f, d, cz + w + 0.04f, Tire);
            }
        }

        // The round end of the street: an eight sided turning circle with a planter and a tree in the middle, and a
        // car parked on the side.
        private static void CulDeSac()
        {
            const float cx = 26f;
            Octagon(new Vector3(cx, 0f, 0f), 9.24f, -0.5f, StreetTop, Asphalt);
            Octagon(new Vector3(cx, 0f, 0f), 2.8f, 0f, 0.4f, Island);
            Tree(0, cx, 0f, 0.4f, 4.2f, 2.6f);
            Sedan(0, 27.5f, -6.6f, 0f, Mint);
            // a fire hydrant at the corner
            B(0, 15.6f, 0f, -8.9f, 15.9f, 0.75f, -8.6f, Red);
        }

        // The other end: concrete barriers across the street, rocks behind them, and the sign.
        private static void DeadEnd()
        {
            foreach (var z in new[] { new Vector2(-6f, -3.2f), new Vector2(-1.4f, 1.4f), new Vector2(3.2f, 6f) })
            {
                B(0, -33.6f, 0f, z.x, -32.8f, 0.45f, z.y, Concrete);
                B(0, -33.45f, 0.45f, z.x, -32.95f, 1.05f, z.y, Concrete);
            }
            Tn(0, -36.2f, 1.6f, -3.5f, 12f, 3.2f, 3.2f, 4.5f, Rock);
            Tn(0, -36.4f, 1.2f, 4.2f, -18f, 3.0f, 2.4f, 4f, Rock);
            Tn(0, -36.6f, 2.6f, 0.4f, 30f, 2.4f, 2.2f, 2.6f, Rock);
            // the billboard, facing down the street
            B(0, -37.4f, 0f, -4.6f, -37.1f, 4.2f, -4.3f, Wood);
            B(0, -37.4f, 0f, 4.3f, -37.1f, 4.2f, 4.6f, Wood);
            B(0, -37.4f, 4.2f, -5.2f, -37.1f, 7.4f, 5.2f, White);
            s.Sign(new Vector3(-37.05f, 5.8f, 0f), 90f, "STRAFTH\n<size=60%>test site</size>", 1.8f, new Color(0.62f, 0.2f, 0.16f), new Vector2(10f, 3f));
        }

        // A flat eight sided shape, as four bars across it at 0, 45, 90 and 135 degrees (together they're exactly
        // the shape). a is the distance from the middle to the middle of a side.
        private static void Octagon(Vector3 c, float a, float y0, float y1, int m)
        {
            float side = 2f * a * Mathf.Tan(22.5f * Mathf.Deg2Rad);
            for (int i = 0; i < 4; i++)
                s.Turned(new Vector3(c.x, (y0 + y1) * 0.5f, c.z), 45f * i, new Vector3(a * 2f, y1 - y0, side), m);
        }

        // A tree: a trunk and a block of leaves, both solid.
        private static void Tree(int k, float x, float z, float y0, float h, float crown)
        {
            B(k, x - 0.25f, y0, z - 0.25f, x + 0.25f, y0 + h, z + 0.25f, Bark);
            B(k, x - crown, y0 + h - 0.6f, z - crown, x + crown, y0 + h + crown * 1.1f, z + crown, Leaves);
        }

        // ---------------------------------------------------------- one side of the street

        // the house: x from -17 to 1, z from -25 (its back) to -14 (its front, facing the street)
        private const float HX0 = -17f, HX1 = 1f, HZ0 = -25f, HZ1 = -14f, T = 0.3f;
        // ground floor, the upstairs floor, the top of the walls and the top of the roof
        private const float F1 = 0.3f, C1 = 3.3f, F2 = 3.6f, W2 = 6.6f, Ridge = 9.0f;
        private const float RidgeZ = (HZ0 + HZ1) * 0.5f;
        // the garage, on the house's side
        private const float GX0 = 1f, GX1 = 9f, GZ0 = -24f, GZ1 = -14f, GTop = 3.4f;

        private static void Side(int k, int walls, int roof, int car)
        {
            House(k, walls, roof);
            Garage(k, walls, car);
            FrontYard(k);
            BackYard(k);
            FarYards(k);
        }

        private static void House(int k, int walls, int roof)
        {
            // floor on a low foundation
            B(k, HX0, -1f, HZ0, HX1, F1, HZ1, Wood);

            // outside walls, both floors in one go
            WallX(k, HX0, HX1, HZ1 - T, HZ1, F1, W2, walls,
                -4.2f, -2.6f, F1, 2.7f,      // front door
                -14f, -10.5f, 1.3f, 2.6f,    // living room window
                -1.6f, 0.2f, 1.3f, 2.6f,     // kitchen window
                -13f, -9.5f, 4.5f, 5.9f,     // the big window upstairs, over the street
                -2.8f, -0.4f, 4.5f, 5.9f);   // the small one upstairs
            WallX(k, HX0, HX1, HZ0, HZ0 + T, F1, W2, walls,
                -14f, -12.4f, F1, 2.7f,      // back door
                -3.2f, -0.8f, 1.3f, 2.6f,
                -11f, -9f, 4.5f, 5.9f,
                -3.2f, -0.8f, 4.5f, 5.9f);
            WallZ(k, HZ0 + T, HZ1 - T, HX0, HX0 + T, F1, W2, walls,
                -19f, -16f, 1.3f, 2.6f,
                -24f, -22.5f, 1.3f, 2.6f,
                -19f, -16f, 4.5f, 5.9f);
            WallZ(k, HZ0 + T, HZ1 - T, HX1 - T, HX1, F1, W2, walls,
                -17.6f, -16f, F1, 2.7f,      // into the garage
                -21f, -18.5f, 3.75f, 5.9f);  // out onto the garage roof

            // white sills under the windows outside
            foreach (var w in new[] { new Vector3(-14f, -10.5f, 1.3f), new Vector3(-1.6f, 0.2f, 1.3f), new Vector3(-13f, -9.5f, 4.5f), new Vector3(-2.8f, -0.4f, 4.5f) })
                B(k, w.x - 0.1f, w.z - 0.12f, HZ1, w.y + 0.1f, w.z, HZ1 + 0.12f, White);
            foreach (var w in new[] { new Vector3(-3.2f, -0.8f, 1.3f), new Vector3(-11f, -9f, 4.5f), new Vector3(-3.2f, -0.8f, 4.5f) })
                B(k, w.x - 0.1f, w.z - 0.12f, HZ0 - 0.12f, w.y + 0.1f, w.z, HZ0, White);

            // ground floor rooms: living room at the front, a back room with the stairs, the kitchen along the side
            WallX(k, HX0 + T, -5f, -20.15f, -19.85f, F1, C1, Cream, -16.4f, -14.8f, F1, 2.6f);
            WallZ(k, HZ0 + T, HZ1 - T, -5.15f, -4.85f, F1, C1, Cream, -19.5f, -15.5f, F1, 2.7f, -23.6f, -22.1f, F1, 2.6f);

            // the stairs, up from the kitchen side of the back room to the upstairs landing
            Stairs(k, new Vector3(-6.2f, F1, -20.95f), new Vector3(-12.4f, F2, -20.95f), 1.4f, Wood);

            // upstairs floor, with the hole over the stairs
            const float holeX0 = -12.4f, holeX1 = -7.2f, holeZ0 = -21.7f, holeZ1 = -20.2f;
            B(k, HX0 + T, C1, holeZ1, HX1 - T, F2, HZ1 - T, Floor);
            B(k, HX0 + T, C1, HZ0 + T, HX1 - T, F2, holeZ0, Floor);
            B(k, HX0 + T, C1, holeZ0, holeX0, F2, holeZ1, Floor);
            B(k, holeX1, C1, holeZ0, HX1 - T, F2, holeZ1, Floor);
            // a railing round the open side of the hole
            B(k, holeX0, F2, holeZ0 - 0.12f, holeX1, F2 + 1.0f, holeZ0, White);
            B(k, holeX1, F2, holeZ0, holeX1 + 0.12f, F2 + 1.0f, holeZ1, White);

            // upstairs rooms: the front bedroom over the living room, a hall at the back, a second bedroom over the kitchen
            WallX(k, HX0 + T, -5f, -20.15f, -19.85f, F2, W2, Cream, -16.4f, -14.8f, F2, 5.9f);
            WallZ(k, HZ0 + T, HZ1 - T, -5.15f, -4.85f, F2, W2, Cream, -24.4f, -22.8f, F2, 5.9f, -18.6f, -17f, F2, 5.9f);

            // the roof: two slopes meeting over the middle, the ridge along the house, a triangle closing each end
            float xm = (HX0 + HX1) * 0.5f, wide = HX1 - HX0 + 1.2f;
            TiltK(k, new Vector3(xm, 6.69f, HZ1 + 0.6f), new Vector3(xm, 9.35f, RidgeZ), wide, 0.3f, roof);
            TiltK(k, new Vector3(xm, 6.69f, HZ0 - 0.6f), new Vector3(xm, 9.35f, RidgeZ), wide, 0.3f, roof);
            B(k, HX0 - 0.6f, 9.15f, RidgeZ - 0.22f, HX1 + 0.6f, 9.45f, RidgeZ + 0.22f, roof);
            GableK(k, HX0, HX0 + T, HZ0, HZ1, RidgeZ, W2, Ridge, walls);
            GableK(k, HX1 - T, HX1, HZ0, HZ1, RidgeZ, W2, Ridge, walls);

            // the front porch: a step up, a little roof on two posts
            B(k, -5.4f, -1f, HZ1, -1.4f, F1, HZ1 + 2f, Concrete);
            B(k, -5.6f, 3.0f, HZ1, -1.2f, 3.2f, HZ1 + 2.3f, White);
            B(k, -5.3f, F1, HZ1 + 1.85f, -5.05f, 3.0f, HZ1 + 2.1f, White);
            B(k, -1.75f, F1, HZ1 + 1.85f, -1.5f, 3.0f, HZ1 + 2.1f, White);

            // furniture: something to hide behind in every room
            B(k, -14f, F1, -19.4f, -10.2f, 1.15f, -18.5f, Sofa);             // sofa, back to the stairs room
            B(k, -12.8f, F1, -17.2f, -11.4f, 0.75f, -16.2f, Wood);           // coffee table
            B(k, -16.6f, F1, -14.9f, -15f, 1.6f, HZ1 - T, Dark);              // tv cabinet
            B(k, -0.6f, F1, -24.5f, HX1 - T, 1.25f, -18.6f, White);          // kitchen counter along the wall
            B(k, -3.6f, F1, -22f, -1.8f, 1.25f, -20f, White);                // kitchen island
            B(k, -0.6f, F1, -18.4f, HX1 - T, 2.4f, -17.6f, Metal);           // fridge
            B(k, -3.2f, F1, -17.4f, -1.2f, 1.05f, -16f, Wood);               // dining table
            B(k, -16.6f, F1, -24.6f, -15f, 1.2f, -23.3f, White);             // washer in the back room
            B(k, -16.6f, F2, -17.8f, -14.6f, F2 + 0.75f, -14.8f, Bed);       // front bedroom bed
            B(k, -8f, F2, -15.5f, -5.4f, F2 + 1.4f, -14.4f, Wood);           // dresser
            B(k, -2.4f, F2, -24.6f, 0.3f, F2 + 0.75f, -22.2f, Bed);          // second bedroom bed
            B(k, -16.6f, F2, -24.6f, -15.2f, F2 + 1.8f, -23f, Wood);         // a cupboard in the hall
        }

        private static void TiltK(int k, Vector3 from, Vector3 to, float width, float thick, int m)
        {
            s.Tilt(Turn(from, k), Turn(to, k), width, thick, m);
        }

        private static void GableK(int k, float x0, float x1, float z0, float z1, float apexZ, float y0, float y1, int m)
        {
            Vector3 a = Turn(new Vector3(x0, 0f, z0), k), b = Turn(new Vector3(x1, 0f, z1), k), c = Turn(new Vector3(0f, 0f, apexZ), k);
            s.Gable(Mathf.Min(a.x, b.x), Mathf.Max(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.z, b.z), c.z, y0, y1, m);
        }

        // Solid steps along x or z from one point to another (from is the bottom), with a hidden slope over them.
        private static void Stairs(int k, Vector3 from, Vector3 to, float width, int m)
        {
            float rise = to.y - from.y;
            int n = Mathf.Max(2, Mathf.CeilToInt(rise / 0.3f));
            Vector3 d = new Vector3(to.x - from.x, 0f, to.z - from.z);
            float len = d.magnitude;
            Vector3 dir = d / len, side = new Vector3(dir.z, 0f, -dir.x) * (width * 0.5f);
            float step = len / n;
            for (int i = 0; i < n; i++)
            {
                Vector3 p0 = from + dir * (step * i), p1 = from + dir * (step * (i + 1));
                Vector3 lo = Vector3.Min(Vector3.Min(p0 - side, p0 + side), Vector3.Min(p1 - side, p1 + side));
                Vector3 hi = Vector3.Max(Vector3.Max(p0 - side, p0 + side), Vector3.Max(p1 - side, p1 + side));
                B(k, lo.x, from.y, lo.z, hi.x, from.y + rise * (i + 1) / n, hi.z, m);
            }
            s.Slope(Turn(from - dir * step, k), Turn(new Vector3(to.x, to.y, to.z) - dir * step, k), width);
        }

        private static void Garage(int k, int walls, int car)
        {
            B(k, GX0, -1f, GZ0, GX1, 0.15f, GZ1, Concrete);
            // the door stands half open: a gap under it to walk through
            WallX(k, GX0, GX1, GZ1 - T, GZ1, 0.15f, GTop, walls, 2f, 8f, 0.15f, 2.45f);
            B(k, 2f, 2.45f, GZ1 - 0.2f, 8f, 3.1f, GZ1 - 0.06f, White);
            WallX(k, GX0, GX1, GZ0, GZ0 + T, 0.15f, GTop, walls, 5.5f, 7f, 0.15f, 2.5f);
            WallZ(k, GZ0 + T, GZ1 - T, GX1 - T, GX1, 0.15f, GTop, walls, -20f, -17f, 1.2f, 2.3f);
            // the flat roof, which you can get onto from the window upstairs
            B(k, GX0 - 0.15f, GTop, GZ0 - 0.2f, GX1 + 0.2f, GTop + 0.3f, GZ1 + 0.2f, GarageRoof);
            B(k, GX1, GTop + 0.3f, GZ0 - 0.2f, GX1 + 0.2f, GTop + 0.8f, GZ1 + 0.2f, walls);
            // a car inside, a workbench at the back
            Sedan(k, 5f, -19.5f, 90f, car);
            B(k, 1.4f, 0.15f, GZ0 + T, 3.8f, 1.05f, GZ0 + 1f, Wood);
            // the driveway out to the street
            B(k, 2.2f, -0.5f, GZ1, 7.8f, WalkTop, -WalkZ, Concrete);
        }

        private static void FrontYard(int k)
        {
            // the path from the sidewalk to the porch
            B(k, -4.1f, -0.5f, HZ1 + 2f, -2.7f, WalkTop, -WalkZ, Concrete);
            // a low white fence along the sidewalk, easy to jump, with gaps at the path and the driveway
            Picket(k, -19f, -4.4f, -8.7f);
            Picket(k, -2.4f, 1.6f, -8.7f);
            // a mailbox by the path
            B(k, -5.15f, 0f, -9.25f, -5.0f, 1.1f, -9.1f, Wood);
            B(k, -5.35f, 1.1f, -9.5f, -4.8f, 1.45f, -8.85f, Metal);
            // a tree in the corner of the yard
            Tree(k, -28f, -12f, 0f, 3.2f, 2f);
        }

        // posts every 1.5 m, two rails between them
        private static void Picket(int k, float x0, float x1, float z)
        {
            for (float x = x0; x <= x1 + 0.01f; x += 1.5f)
                B(k, x - 0.06f, 0f, z - 0.06f, x + 0.06f, 1.0f, z + 0.06f, White);
            B(k, x0, 0.35f, z - 0.03f, x1, 0.45f, z + 0.03f, White);
            B(k, x0, 0.78f, z - 0.03f, x1, 0.88f, z + 0.03f, White);
        }

        private static void BackYard(int k)
        {
            // a patio behind the back door with a table and a grill
            B(k, -14f, -0.5f, -28.5f, -6f, WalkTop, HZ0, Concrete);
            B(k, -10.6f, WalkTop, -27.6f, -9.4f, 0.9f, -26.4f, White);
            B(k, -7.2f, WalkTop, -27.3f, -6.4f, 1.1f, -26.6f, Dark);
            // a low brick wall to crouch behind
            B(k, -4f, 0f, -28.4f, 2f, 1.0f, -27.8f, Brick);
            // a shed at the back corner
            B(k, 4.5f, 0f, -30.4f, 8.5f, 2.6f, -27.6f, Fence);
            B(k, 4.3f, 2.6f, -30.6f, 8.7f, 2.8f, -27.3f, GarageRoof);
            // tall wooden fences on both sides of the backyard, each with a gap
            B(k, -24.08f, 0f, -HalfZ, -23.92f, 2.2f, -26.5f, Fence);
            B(k, -24.08f, 0f, -24.5f, -23.92f, 2.2f, -20f, Fence);
            B(k, 12.92f, 0f, -HalfZ, 13.08f, 2.2f, -27f, Fence);
            B(k, 12.92f, 0f, -25f, 13.08f, 2.2f, -22f, Fence);
        }

        // The yards at both ends of this side: a camper on the dead end side, a swing set and a dog house on the
        // cul-de-sac side, a tree, bins by the garage.
        private static void FarYards(int k)
        {
            // camper trailer on its wheels
            B(k, -35f, 0.55f, -24f, -31f, 3.0f, -16f, Cream);
            B(k, -35.03f, 1.6f, -24f, -30.97f, 1.95f, -16f, Teal);
            B(k, -35.03f, 2.1f, -22f, -34.98f, 2.7f, -19f, Glass);
            B(k, -31.02f, 2.1f, -22.5f, -30.97f, 2.7f, -20.5f, Glass);
            B(k, -35.1f, 0f, -21.4f, -34.75f, 0.9f, -20.2f, Tire);
            B(k, -31.25f, 0f, -21.4f, -30.9f, 0.9f, -20.2f, Tire);
            B(k, -33.15f, 0.4f, -16f, -32.85f, 0.6f, -14.6f, Metal);
            // swing set
            foreach (float x in new[] { 18f, 22f })
                foreach (float z in new[] { -26f, -24f })
                    B(k, x - 0.07f, 0f, z - 0.07f, x + 0.07f, 2.4f, z + 0.07f, Metal);
            B(k, 17.9f, 2.4f, -25.08f, 22.1f, 2.55f, -24.92f, Metal);
            B(k, 19.2f, 0.5f, -25.25f, 20f, 0.58f, -24.75f, Wood);
            // dog house and bins
            B(k, 24f, 0f, -20f, 26f, 1.3f, -18.5f, Red);
            B(k, 23.8f, 1.3f, -20.2f, 26.2f, 1.5f, -18.3f, Wood);
            B(k, 9.5f, 0f, -16.1f, 10.3f, 1.1f, -15.3f, Metal);
            B(k, 9.5f, 0f, -15.1f, 10.3f, 1.1f, -14.3f, Metal);
            Tree(k, 32f, -24f, 0f, 3.6f, 2.2f);
        }
    }
}
