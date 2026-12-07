// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strafth.Duels
{
    internal static class MapDraw
    {
        public static IMapSink S;

        public static void B(int k, float x0, float y0, float z0, float x1, float y1, float z1, int m)
        {
            Vector3 lhs = MapKit.Turn(new Vector3(x0, y0, z0), k);
            Vector3 rhs = MapKit.Turn(new Vector3(x1, y1, z1), k);
            S.Box(Vector3.Min(lhs, rhs), Vector3.Max(lhs, rhs), m);
        }

        // a box, r to each side, around every (x, z)
        public static void Posts(int k, float[] xs, float[] zs, float r, float y0, float y1, int m)
        {
            foreach (float x in xs) foreach (float z in zs) B(k, x - r, y0, z - r, x + r, y1, z + r, m);
        }

        // A gable end, turned k quarter turns like the rest of the map.
        public static void GableK(int k, float x0, float x1, float z0, float z1, float apexZ, float y0, float y1, int m)
        {
            Vector3 a = MapKit.Turn(new Vector3(x0, 0f, z0), k);
            Vector3 b = MapKit.Turn(new Vector3(x1, 0f, z1), k);
            Vector3 apex = MapKit.Turn(new Vector3(0f, 0f, apexZ), k);
            S.Gable(Mathf.Min(a.x, b.x), Mathf.Max(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.z, b.z), apex.z, y0, y1, m);
        }

        public static void Tn(int k, float cx, float cy, float cz, float yaw, float sx, float sy, float sz, int m)
        {
            S.Turned(MapKit.Turn(new Vector3(cx, cy, cz), k), yaw + 90f * (float)k, new Vector3(sx, sy, sz), m);
        }

        public static void Ramp(int k, Vector3 from, Vector3 to, float width, float thick, int m)
        {
            S.Tilt(MapKit.Turn(from, k), MapKit.Turn(to, k), width, thick, m);
        }

        public static void WallX(int k, float x0, float x1, float z0, float z1, float y0, float y1, int m, params float[] holes)
        {
            Cut(x0, x1, y0, y1, holes, delegate(float a0, float a1, float b0, float b1)
            {
                B(k, a0, b0, z0, a1, b1, z1, m);
            });
        }

        public static void WallZ(int k, float z0, float z1, float x0, float x1, float y0, float y1, int m, params float[] holes)
        {
            Cut(z0, z1, y0, y1, holes, delegate(float a0, float a1, float b0, float b1)
            {
                B(k, x0, b0, a0, x1, b1, a1, m);
            });
        }

        // A wall from a0 to a1 (along) and y0 to y1 (up) with holes cut out. h holds four numbers per hole: along from,
        // along to, bottom, top. Cuts the wall into strips at every hole's edge and emits the pieces that stay.
        private static void Cut(float a0, float a1, float y0, float y1, float[] h, Action<float, float, float, float> emit)
        {
            List<float> cuts = new List<float> { a0, a1 };
            for (int i = 0; i + 3 < h.Length; i += 4)
            {
                cuts.Add(Mathf.Clamp(h[i], a0, a1));
                cuts.Add(Mathf.Clamp(h[i + 1], a0, a1));
            }
            cuts.Sort();
            for (int j = 0; j + 1 < cuts.Count; j++)
            {
                float from = cuts[j];
                float to = cuts[j + 1];
                if (to - from < 0.001f)
                {
                    continue;
                }
                float mid = (from + to) * 0.5f;
                List<float> spans = new List<float> { y0, y1 };
                for (int k = 0; k + 3 < h.Length; k += 4)
                {
                    if (mid <= h[k] || mid >= h[k + 1])
                    {
                        continue;
                    }
                    List<float> left = new List<float>();
                    for (int l = 0; l + 1 < spans.Count; l += 2)
                    {
                        float lo = spans[l];
                        float hi = spans[l + 1];
                        if (h[k + 2] > lo)
                        {
                            left.Add(lo);
                            left.Add(Mathf.Min(hi, h[k + 2]));
                        }
                        if (h[k + 3] < hi)
                        {
                            left.Add(Mathf.Max(lo, h[k + 3]));
                            left.Add(hi);
                        }
                    }
                    spans = left;
                }
                for (int m = 0; m + 1 < spans.Count; m += 2)
                {
                    if (spans[m + 1] - spans[m] > 0.001f)
                    {
                        emit(from, to, spans[m], spans[m + 1]);
                    }
                }
            }
        }

        public static void Stairs(int k, Vector3 from, Vector3 to, float width, int m)
        {
            float rise = to.y - from.y;
            int steps = Mathf.Max(2, Mathf.CeilToInt(rise / 0.3f));
            Vector3 run = new Vector3(to.x - from.x, 0f, to.z - from.z);
            float length = run.magnitude;
            Vector3 dir = run / length;
            Vector3 half = new Vector3(dir.z, 0f, 0f - dir.x) * (width * 0.5f);
            float stepLen = length / (float)steps;
            for (int i = 0; i < steps; i++)
            {
                Vector3 p0 = from + dir * (stepLen * (float)i);
                Vector3 p1 = from + dir * (stepLen * (float)(i + 1));
                Vector3 lo = Vector3.Min(Vector3.Min(p0 - half, p0 + half), Vector3.Min(p1 - half, p1 + half));
                Vector3 hi = Vector3.Max(Vector3.Max(p0 - half, p0 + half), Vector3.Max(p1 - half, p1 + half));
                B(k, lo.x, from.y, lo.z, hi.x, from.y + rise * (float)(i + 1) / (float)steps, hi.z, m);
            }
            S.Slope(MapKit.Turn(from - dir * stepLen, k), MapKit.Turn(to - dir * stepLen, k), width);
        }

        public static void RailX(int k, float x0, float x1, float z, float y, int m)
        {
            for (float x = x0; x <= x1 + 0.01f; x += 1.5f)
            {
                B(k, x - 0.05f, y, z - 0.05f, x + 0.05f, y + 1f, z + 0.05f, m);
            }
            B(k, x0, y + 0.95f, z - 0.05f, x1, y + 1.05f, z + 0.05f, m);
        }

        public static void RailZ(int k, float z0, float z1, float x, float y, int m)
        {
            for (float z = z0; z <= z1 + 0.01f; z += 1.5f)
            {
                B(k, x - 0.05f, y, z - 0.05f, x + 0.05f, y + 1f, z + 0.05f, m);
            }
            B(k, x - 0.05f, y + 0.95f, z0, x + 0.05f, y + 1.05f, z1, m);
        }

        public static void Boundary(float hx, float hz, float h, float ceiling, int m)
        {
            S.Invisible(new Vector3(0f - hx - 1f, h, 0f - hz - 1f), new Vector3(hx + 1f, ceiling, 0f - hz));
            S.Invisible(new Vector3(0f - hx - 1f, h, hz), new Vector3(hx + 1f, ceiling, hz + 1f));
            S.Invisible(new Vector3(0f - hx - 1f, h, 0f - hz), new Vector3(0f - hx, ceiling, hz));
            S.Invisible(new Vector3(hx, h, 0f - hz), new Vector3(hx + 1f, ceiling, hz));
            B(0, 0f - hx - 1f, -1f, 0f - hz - 1f, hx + 1f, h, 0f - hz, m);
            B(0, 0f - hx - 1f, -1f, hz, hx + 1f, h, hz + 1f, m);
            B(0, 0f - hx - 1f, -1f, 0f - hz, 0f - hx, h, hz, m);
            B(0, hx, -1f, 0f - hz, hx + 1f, h, hz, m);
        }

        public static void Tree(int k, float x, float z, float y0, float h, float crown, int bark, int leaves)
        {
            B(k, x - 0.25f, y0, z - 0.25f, x + 0.25f, y0 + h, z + 0.25f, bark);
            B(k, x - crown, y0 + h - 0.6f, z - crown, x + crown, y0 + h + crown * 1.1f, z + crown, leaves);
        }

        public static Color[] P(float r, float g, float b, float r2, float g2, float b2)
        {
            return new Color[2]
            {
                new Color(r, g, b),
                new Color(r2, g2, b2)
            };
        }
    }
}
