// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strafth.Duels
{

    internal static class MapDraw
    {
        public static IMapSink S;

        public static Vector3 Turn(Vector3 v, int k)
        {
            return NuketownMap.Turn(v, k);
        }

        public static void B(int k, float x0, float y0, float z0, float x1, float y1, float z1, int m)
        {
            Vector3 lhs = Turn(new Vector3(x0, y0, z0), k);
            Vector3 rhs = Turn(new Vector3(x1, y1, z1), k);
            S.Box(Vector3.Min(lhs, rhs), Vector3.Max(lhs, rhs), m);
        }

        public static void Tn(int k, float cx, float cy, float cz, float yaw, float sx, float sy, float sz, int m)
        {
            S.Turned(Turn(new Vector3(cx, cy, cz), k), yaw + 90f * (float)k, new Vector3(sx, sy, sz), m);
        }

        public static void Ramp(int k, Vector3 from, Vector3 to, float width, float thick, int m)
        {
            S.Tilt(Turn(from, k), Turn(to, k), width, thick, m);
        }

        public static void Hidden(int k, float x0, float y0, float z0, float x1, float y1, float z1)
        {
            Vector3 lhs = Turn(new Vector3(x0, y0, z0), k);
            Vector3 rhs = Turn(new Vector3(x1, y1, z1), k);
            S.Invisible(Vector3.Min(lhs, rhs), Vector3.Max(lhs, rhs));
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

        private static void Cut(float a0, float a1, float y0, float y1, float[] h, Action<float, float, float, float> emit)
        {
            List<float> list = new List<float> { a0, a1 };
            for (int i = 0; i + 3 < h.Length; i += 4)
            {
                list.Add(Mathf.Clamp(h[i], a0, a1));
                list.Add(Mathf.Clamp(h[i + 1], a0, a1));
            }
            list.Sort();
            for (int j = 0; j + 1 < list.Count; j++)
            {
                float num = list[j];
                float num2 = list[j + 1];
                if (num2 - num < 0.001f)
                {
                    continue;
                }
                float num3 = (num + num2) * 0.5f;
                List<float> list2 = new List<float> { y0, y1 };
                for (int k = 0; k + 3 < h.Length; k += 4)
                {
                    if (num3 <= h[k] || num3 >= h[k + 1])
                    {
                        continue;
                    }
                    List<float> list3 = new List<float>();
                    for (int l = 0; l + 1 < list2.Count; l += 2)
                    {
                        float num4 = list2[l];
                        float num5 = list2[l + 1];
                        if (h[k + 2] > num4)
                        {
                            list3.Add(num4);
                            list3.Add(Mathf.Min(num5, h[k + 2]));
                        }
                        if (h[k + 3] < num5)
                        {
                            list3.Add(Mathf.Max(num4, h[k + 3]));
                            list3.Add(num5);
                        }
                    }
                    list2 = list3;
                }
                for (int m = 0; m + 1 < list2.Count; m += 2)
                {
                    if (list2[m + 1] - list2[m] > 0.001f)
                    {
                        emit(num, num2, list2[m], list2[m + 1]);
                    }
                }
            }
        }

        public static void Stairs(int k, Vector3 from, Vector3 to, float width, int m)
        {
            float num = to.y - from.y;
            int num2 = Mathf.Max(2, Mathf.CeilToInt(num / 0.3f));
            Vector3 vector = new Vector3(to.x - from.x, 0f, to.z - from.z);
            float magnitude = vector.magnitude;
            Vector3 vector2 = vector / magnitude;
            Vector3 vector3 = new Vector3(vector2.z, 0f, 0f - vector2.x) * (width * 0.5f);
            float num3 = magnitude / (float)num2;
            for (int i = 0; i < num2; i++)
            {
                Vector3 vector4 = from + vector2 * (num3 * (float)i);
                Vector3 vector5 = from + vector2 * (num3 * (float)(i + 1));
                Vector3 vector6 = Vector3.Min(Vector3.Min(vector4 - vector3, vector4 + vector3), Vector3.Min(vector5 - vector3, vector5 + vector3));
                Vector3 vector7 = Vector3.Max(Vector3.Max(vector4 - vector3, vector4 + vector3), Vector3.Max(vector5 - vector3, vector5 + vector3));
                B(k, vector6.x, from.y, vector6.z, vector7.x, from.y + num * (float)(i + 1) / (float)num2, vector7.z, m);
            }
            S.Slope(Turn(from - vector2 * num3, k), Turn(to - vector2 * num3, k), width);
        }

        public static void RailX(int k, float x0, float x1, float z, float y, int m)
        {
            for (float num = x0; num <= x1 + 0.01f; num += 1.5f)
            {
                B(k, num - 0.05f, y, z - 0.05f, num + 0.05f, y + 1f, z + 0.05f, m);
            }
            B(k, x0, y + 0.95f, z - 0.05f, x1, y + 1.05f, z + 0.05f, m);
        }

        public static void RailZ(int k, float z0, float z1, float x, float y, int m)
        {
            for (float num = z0; num <= z1 + 0.01f; num += 1.5f)
            {
                B(k, x - 0.05f, y, num - 0.05f, x + 0.05f, y + 1f, num + 0.05f, m);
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
