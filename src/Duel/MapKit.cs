// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using UnityEngine;

namespace Strafth.Duels
{
    // Helpers for building arenas that look the same from every side (each piece placed again turned 90, 180 and
    // 270 degrees) and for parts that move back and forth.
    internal static class MapKit
    {
        public static float PingPong(double t, double period, double dwell, double phase)
        {
            double at = ((t / period + phase) % 1.0 + 1.0) % 1.0 * period;
            double travel = period / 2.0 - dwell;
            double k = ((at < dwell) ? 0.0 : ((at < dwell + travel) ? Smooth((at - dwell) / travel) : ((!(at < 2.0 * dwell + travel)) ? (1.0 - Smooth((at - 2.0 * dwell - travel) / travel)) : 1.0)));
            return (float)k;
        }

        public static double Smooth(double x)
        {
            return x * x * (3.0 - 2.0 * x);
        }

        public static Mover TMover(int k, Vector3 min, Vector3 max, Func<double, Vector3> at)
        {
            Vector3 lhs = Turn(min, k);
            Vector3 rhs = Turn(max, k);
            return new Mover
            {
                Min = Vector3.Min(lhs, rhs),
                Max = Vector3.Max(lhs, rhs),
                At = (double t) => Turn(at(t), k)
            };
        }

        // A point turned around the middle of the map, k quarter turns.
        // each spot, then its twin turned around the middle (0f - x and not -x: a 0 stays +0)
        public static Vector3[] Twins(params Vector3[] half)
        {
            var all = new Vector3[half.Length * 2];
            for (int i = 0; i < half.Length; i++) { Vector3 p = half[i]; all[i * 2] = p; all[i * 2 + 1] = new Vector3(0f - p.x, p.y, 0f - p.z); }
            return all;
        }

        public static Vector3 Turn(Vector3 v, int k)
        {
            for (int i = 0; i < (k & 3); i++)
            {
                v = new Vector3(v.z, v.y, 0f - v.x);
            }
            return v;
        }

        public static void TBox(Arena a, int k, Vector3 min, Vector3 max)
        {
            Vector3 lhs = Turn(min, k);
            Vector3 rhs = Turn(max, k);
            a.Box(Vector3.Min(lhs, rhs), Vector3.Max(lhs, rhs));
        }

        public static void TSlab(Arena a, int k, float x0, float z0, float x1, float z1, float y, float thick)
        {
            TBox(a, k, new Vector3(Mathf.Min(x0, x1), y - thick, Mathf.Min(z0, z1)), new Vector3(Mathf.Max(x0, x1), y, Mathf.Max(z0, z1)));
        }

        public static void TRamp(Arena a, int k, Vector3 from, Vector3 to, float width)
        {
            a.Ramp(Turn(from, k), Turn(to, k), width);
        }

        public static void TStairs(Arena a, int k, Vector3 from, Vector3 to, float width)
        {
            Shapes.SolidStairs(a, Turn(from, k), Turn(to, k), width);
        }

        public static Pad TPad(int k, Vector3 center, float half, Vector3 launch)
        {
            return new Pad
            {
                Center = Turn(center, k),
                Half = new Vector2(half, half),
                Launch = Turn(launch, k)
            };
        }
    }
}
