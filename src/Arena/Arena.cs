// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using UnityEngine;
using System;
using UnityEngine.Rendering;

namespace Strafth
{
    // A room built out of boxes far above the map. The trainer and duels each lay out their own,
    // everything else (materials, light, sky, the ground under you) works the same for both.
    internal sealed class Arena
    {
        public GameObject Root;
        public readonly Vector3 Origin;
        public Material Floor,Wall;
        private readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
        // boxes drawn darker than the wall look (a cover wall that shouldn't glare), and that darker copy of it
        private readonly HashSet<MeshRenderer> shaded = new HashSet<MeshRenderer>();
        private const float Shade = 0.6f;
        private Material shadedWall;
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly int layer;
        private readonly string tag;

        public Arena(Vector3 origin, int useLayer, string useTag)
        {
            Origin = origin;
            layer = useLayer;
            tag = useTag;
            live.Add(this);
        }

        // Every arena standing right now, so a change on the visuals tab shows up in all of them.
        private static readonly List<Arena> live = new List<Arena>();
        private static float lookDirtyAt = -1f;

        // Slider drags come in every frame, the materials are rebuilt once they settle.
        public static void LookChanged() { if (live.Count > 0) lookDirtyAt = Time.unscaledTime + 0.2f; }

        // Only arenas you play in change the sky, the STRAFTH box doesn't (it has a roof).
        public static void SkyChanged()
        {
            foreach (var a in live) if (a.UsesSky) { Skies.Apply(Cfg.Sky.Value); return; }
        }

        public bool UsesSky = true;
        // the layout has a ceiling: signs go on its walls instead of in the sky, spectators watch from inside
        public bool Roofed;
        // everything the layout is made of, in local coordinates (empty until something's built)
        public Bounds Extent;
        private bool hasExtent;

        // Called every frame by whoever owns an arena.
        public static void Tick()
        {
            if (lookDirtyAt < 0f || Time.unscaledTime < lookDirtyAt) return;
            lookDirtyAt = -1f;
            foreach (var a in live) a.ApplyLook();
        }

        // An empty spot high above the map, big enough for a room of this size (half extents, in meters).
        public static Vector3 FindSpace(Vector3 half) { return FindSpace(half, new Vector3(0f, 2000f, 0f)); }

        // Searching up from a start point. The same map gives the same spot on every player's side.
        public static Vector3 FindSpace(Vector3 half, Vector3 start)
        {
            Vector3 origin = start;
            for (int i = 0; i < 8; i++)
            {
                if (!Physics.CheckBox(origin + Vector3.up * half.y, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) break;
                origin += Vector3.up * 500f;
            }
            return origin;
        }

        // The layer and tag of the ground you stand on, so the arena's floor counts as ground to the game
        // (footsteps, sliding, wall jumps).
        public static void GroundStyle(FirstPersonController p, out int layer, out string tag)
        {
            layer = 0;
            tag = "Untagged";
            float bestD = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(p.transform.position + Vector3.up * 0.5f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.root == p.transform.root || hit.distance >= bestD) continue;
                bestD = hit.distance;
                layer = hit.collider.gameObject.layer;
                tag = hit.collider.tag;
            }
            if (layer == 11 || layer == 7 || layer == 8) { layer = 0; tag = "Untagged"; }
        }

        // Starts a new layout, the old one goes away.
        public void Begin()
        {
            Clear();
            Root = new GameObject("ST_Arena");
            Root.transform.position = Origin;
            Movers.Clear();
            Roofed = false;
            hasExtent = false;
            Extent = default(Bounds);
        }

        // Floor and four walls.
        public void Room(float halfW, float back, float front, float wallH)
        {
            float w = halfW, b = back, f = front, h = wallH;
            Box(new Vector3(-w - 1f, -1f, -b - 1f), new Vector3(w + 1f, 0f, f + 1f));
            Box(new Vector3(-w - 1f, 0f, f), new Vector3(w + 1f, h, f + 1f));
            Box(new Vector3(-w - 1f, 0f, -b - 1f), new Vector3(w + 1f, h, -b));
            Box(new Vector3(w, 0f, -b), new Vector3(w + 1f, h, f));
            Box(new Vector3(-w - 1f, 0f, -b), new Vector3(-w, h, f));
        }

        public void Box(Vector3 min, Vector3 max)
        {
            Vector3 size = max - min, center = (min + max) * 0.5f;
            Piece(center, Quaternion.identity, size, center);
        }

        private readonly List<Material> signMats = new List<Material>();

        // A flat picture on a wall (a sign), facing back toward the start (-z), lit like the room. Not part of the
        // floor and wall looks, and nothing to bump into.
        public void Sign(Vector3 center, Vector2 size, Texture2D tex)
        {
            if (tex == null || Root == null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            go.name = "ST_Sign";
            go.transform.SetParent(Root.transform, false);
            go.transform.localPosition = center;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.layer = layer;
            try { go.tag = tag; } catch { }
            var sh = Looks.Plain();
            var mat = sh != null ? new Material(sh) : new Material(Shader.Find("Sprites/Default"));
            mat.name = "ST_Sign";
            mat.mainTexture = tex;
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.08f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            signMats.Add(mat);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        // A round pillar, a little darker than the wall look like DarkBox: center on the floor, radius, from y0 up to
        // y1. Smooth all the way round (the side shares its points, each with a normal straight out from the middle,
        // so the light runs round it without steps).
        public void DarkColumn(Vector3 center, float r, float y0, float y1, int sides = 64)
        {
            if (Root == null) return;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var caps = new List<int>(); var side = new List<int>();
            float around = Mathf.PI * 2f * r;
            // the side: a ring of points at the bottom and the top, one more than the sides so the texture wraps
            for (int i = 0; i <= sides; i++)
            {
                float a = (float)i / sides * Mathf.PI * 2f, c = Mathf.Cos(a), sn = Mathf.Sin(a);
                var o = new Vector3(c, 0f, sn);
                v.Add(new Vector3(center.x + c * r, y0, center.z + sn * r)); n.Add(o); uv.Add(new Vector2(around * i / sides, y0));
                v.Add(new Vector3(center.x + c * r, y1, center.z + sn * r)); n.Add(o); uv.Add(new Vector2(around * i / sides, y1));
            }
            for (int i = 0; i < sides; i++)
            {
                int b0 = i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                side.Add(b0); side.Add(t0); side.Add(t1);
                side.Add(b0); side.Add(t1); side.Add(b1);
            }
            // the top and the bottom, flat
            foreach (bool top in new[] { true, false })
            {
                float y = top ? y1 : y0;
                int mid = v.Count;
                v.Add(new Vector3(center.x, y, center.z)); n.Add(top ? Vector3.up : Vector3.down); uv.Add(new Vector2(center.x, center.z));
                for (int i = 0; i < sides; i++)
                {
                    float a = (float)i / sides * Mathf.PI * 2f;
                    v.Add(new Vector3(center.x + Mathf.Cos(a) * r, y, center.z + Mathf.Sin(a) * r)); n.Add(top ? Vector3.up : Vector3.down);
                    uv.Add(new Vector2(center.x + Mathf.Cos(a) * r, center.z + Mathf.Sin(a) * r));
                }
                for (int i = 0; i < sides; i++)
                {
                    int p0 = mid + 1 + i, p1 = mid + 1 + (i + 1) % sides;
                    if (top) { caps.Add(mid); caps.Add(p1); caps.Add(p0); } else { caps.Add(mid); caps.Add(p0); caps.Add(p1); }
                }
            }
            var mesh = new Mesh { name = "ST_RoundColumn", subMeshCount = 2 };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
            mesh.SetTriangles(caps, 0); mesh.SetTriangles(side, 1);
            mesh.RecalculateBounds();
            meshes.Add(mesh);
            var go = new GameObject("ST_Column");
            go.transform.SetParent(Root.transform, false);
            go.layer = layer;
            try { go.tag = tag; } catch { }
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var col = go.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;
            col.convex = true;
            Grow(mesh.bounds.center, Quaternion.identity, mesh.bounds.size);
            var mr = go.AddComponent<MeshRenderer>();
            renderers.Add(mr);
            shaded.Add(mr);
        }

        // A box like Box, its sides a little darker than the wall look.
        public void DarkBox(Vector3 min, Vector3 max)
        {
            Vector3 size = max - min, center = (min + max) * 0.5f;
            var mr = Piece(center, Quaternion.identity, size, center).GetComponent<MeshRenderer>();
            if (mr != null) shaded.Add(mr);
        }

        // A sloped slab from one point to another (both on its top surface), for walking up a level.
        public void Ramp(Vector3 from, Vector3 to, float width, float thick = 0.6f)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.01f) return;
            var rot = Quaternion.LookRotation(d / len, Vector3.up);
            Vector3 center = (from + to) * 0.5f - rot * Vector3.up * (thick * 0.5f);
            Piece(center, rot, new Vector3(width, thick, len), Vector3.zero);
        }

        // A smooth low hill on the floor: round (an ellipse rx by rz), h high in the middle, easing down to the floor
        // all around with no edge, in the floor's look. Its outer rim sits a little under the floor so the two never
        // flicker where they meet. Players and the bots walk over it.
        public void Hill(Vector3 center, float rx, float rz, float h)
        {
            const int N = 28;
            const float Sink = 0.04f;
            var v = new Vector3[(N + 1) * (N + 1)];
            var uv = new Vector2[v.Length];
            for (int iz = 0; iz <= N; iz++)
                for (int ix = 0; ix <= N; ix++)
                {
                    float fx = ix / (float)N * 2f - 1f, fz = iz / (float)N * 2f - 1f;
                    float r = Mathf.Min(1f, Mathf.Sqrt(fx * fx + fz * fz));
                    float y = h * 0.5f * (1f + Mathf.Cos(r * Mathf.PI)) - Sink;
                    var p = new Vector3(fx * rx, y, fz * rz);
                    v[iz * (N + 1) + ix] = p;
                    uv[iz * (N + 1) + ix] = new Vector2(center.x + p.x, center.z + p.z);
                }
            var tris = new int[N * N * 6];
            int k = 0;
            for (int iz = 0; iz < N; iz++)
                for (int ix = 0; ix < N; ix++)
                {
                    int a = iz * (N + 1) + ix, b = a + 1, c = a + N + 1, d = c + 1;
                    tris[k++] = a; tris[k++] = c; tris[k++] = b;
                    tris[k++] = b; tris[k++] = c; tris[k++] = d;
                }
            var mesh = new Mesh { name = "ST_Hill" };
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(tris, 0);
            mesh.SetTriangles(new int[0], 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            meshes.Add(mesh);
            var go = new GameObject("ST_Hill");
            go.transform.SetParent(Root.transform, false);
            go.transform.localPosition = center;
            go.layer = layer;
            try { go.tag = tag; } catch { }
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderers.Add(go.AddComponent<MeshRenderer>());
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            Grow(center + new Vector3(0f, h * 0.5f, 0f), Quaternion.identity, new Vector3(rx * 2f, h, rz * 2f));
        }

        // A smooth ground over a rectangle (x0..x1, z0..z1) on top of the floor, its height at each point from
        // `height` (0 is the floor), one vertex every `step` metres. Built once when the room is made.
        public void Terrain(float x0, float x1, float z0, float z1, float step, Func<float, float, float> height)
        {
            int nx = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / step)), nz = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / step));
            var v = new Vector3[(nx + 1) * (nz + 1)];
            var uv = new Vector2[v.Length];
            float top = 0f;
            for (int iz = 0; iz <= nz; iz++)
                for (int ix = 0; ix <= nx; ix++)
                {
                    float x = Mathf.Lerp(x0, x1, ix / (float)nx), z = Mathf.Lerp(z0, z1, iz / (float)nz);
                    float y = height(x, z);
                    if (y > top) top = y;
                    v[iz * (nx + 1) + ix] = new Vector3(x, y, z);
                    uv[iz * (nx + 1) + ix] = new Vector2(x, z);
                }
            var tris = new int[nx * nz * 6];
            int k = 0;
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    int a = iz * (nx + 1) + ix, b = a + 1, c = a + nx + 1, d = c + 1;
                    tris[k++] = a; tris[k++] = c; tris[k++] = b;
                    tris[k++] = b; tris[k++] = c; tris[k++] = d;
                }
            var mesh = new Mesh { name = "ST_Terrain" };
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(tris, 0);
            mesh.SetTriangles(new int[0], 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            meshes.Add(mesh);
            var go = new GameObject("ST_Terrain");
            go.transform.SetParent(Root.transform, false);
            go.layer = layer;
            try { go.tag = tag; } catch { }
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderers.Add(go.AddComponent<MeshRenderer>());
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            Grow(new Vector3((x0 + x1) * 0.5f, top * 0.5f, (z0 + z1) * 0.5f), Quaternion.identity, new Vector3(x1 - x0, top, z1 - z0));
        }

        private GameObject Piece(Vector3 center, Quaternion rot, Vector3 size, Vector3 uvOffset)
        {
            var go = new GameObject("ST_Box");
            go.transform.SetParent(Root.transform, false);
            go.transform.localPosition = center;
            go.transform.localRotation = rot;
            go.layer = layer;
            try { go.tag = tag; } catch { }
            var mesh = BoxMesh(size, uvOffset);
            meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            renderers.Add(mr);
            go.AddComponent<BoxCollider>().size = size;
            Grow(center, rot, size);
            return go;
        }

        // A box that can be switched on and off (the screen between the islands during the countdown). Like Decor
        // it doesn't count toward the layout's size.
        public GameObject Panel(Vector3 min, Vector3 max)
        {
            return Loose(min, max, null);
        }

        private void Grow(Vector3 center, Quaternion rot, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            for (int i = 0; i < 8; i++)
            {
                var c = center + rot * new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z);
                if (!hasExtent) { Extent = new Bounds(c, Vector3.zero); hasExtent = true; }
                else Extent.Encapsulate(c);
            }
        }

        // A box you can stand on and bump into but can't see (the spectators' spot).
        public void Invisible(Vector3 min, Vector3 max)
        {
            var go = new GameObject("ST_Ghost");
            go.transform.SetParent(Root.transform, false);
            go.transform.localPosition = (min + max) * 0.5f;
            go.layer = layer;
            try { go.tag = tag; } catch { }
            go.AddComponent<BoxCollider>().size = max - min;
        }

        // One steady light, call it once the layout is done. Several point lights cost an extra render pass
        // per object each, and unity keeps swapping which ones light a moving object, so arms and players flickered.
        public void End(bool light = true)
        {
            if (!light)
            {
                if (Floor != null)
                {
                    SetMaterials(Floor, Wall);
                }
                return;
            }
            GameObject gameObject = new GameObject("ST_Light");
            gameObject.transform.SetParent(Root.transform, worldPositionStays: false);
            gameObject.transform.rotation = Quaternion.Euler(58f, 35f, 0f);
            Light fill = gameObject.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.75f;
            fill.color = new Color(1f, 0.98f, 0.94f);
            fill.shadows = LightShadows.None;
            // one light for the whole map, the same everywhere: no shadows, and none of the game map's own light
            // probes or reflections (they're baked for wherever the arena happens to stand, and made some parts much
            // darker than others). With the game map's suns off while it's up (Indoors), every surface facing the
            // same way gets the same shade.
            foreach (MeshRenderer r in renderers)
            {
                if (!(r == null))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
            }
            Indoors.Set(this, true);
            if (Floor != null)
            {
                SetMaterials(Floor, Wall);
            }
        }

        // Top faces use the floor material, the rest the wall material. UVs are in meters.
        private static Mesh BoxMesh(Vector3 size, Vector3 uvOffset)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var top = new List<int>();
            var side = new List<int>();
            Vector3 h = size * 0.5f;
            foreach (var nrm in new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                Vector3 a1, a2;
                if (Mathf.Abs(nrm.y) > 0.5f) { a1 = Vector3.right; a2 = Vector3.forward; }
                else if (Mathf.Abs(nrm.x) > 0.5f) { a1 = Vector3.forward; a2 = Vector3.up; }
                else { a1 = Vector3.right; a2 = Vector3.up; }
                Vector3 c = Vector3.Scale(nrm, h), u = Vector3.Scale(a1, h), w = Vector3.Scale(a2, h);
                Vector3[] q = { c - u - w, c - u + w, c + u + w, c + u - w };
                int i0 = v.Count;
                foreach (var p in q)
                {
                    v.Add(p);
                    n.Add(nrm);
                    Vector3 wp = p + uvOffset;
                    if (Mathf.Abs(nrm.y) > 0.5f) uv.Add(new Vector2(wp.x, wp.z));
                    else if (Mathf.Abs(nrm.x) > 0.5f) uv.Add(new Vector2(wp.z, wp.y));
                    else uv.Add(new Vector2(wp.x, wp.y));
                }
                var tris = nrm.y > 0.5f ? top : side;
                if (Vector3.Dot(Vector3.Cross(q[1] - q[0], q[2] - q[0]), nrm) > 0f) tris.AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 });
                else tris.AddRange(new[] { i0, i0 + 2, i0 + 1, i0, i0 + 3, i0 + 2 });
            }
            var mesh = new Mesh { name = "AT_Box" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(top, 0);
            mesh.SetTriangles(side, 1);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        public void SetMaterials(Material floor, Material wall)
        {
            if (Floor != null && Floor != floor) Looks.Free(Floor);
            if (Wall != null && Wall != wall) Looks.Free(Wall);
            Floor = floor;
            Wall = wall;
            var arr = new[] { floor, wall };
            if (shadedWall != null) { UnityEngine.Object.Destroy(shadedWall); shadedWall = null; }
            Material[] dark = null;
            if (shaded.Count > 0 && wall != null)
            {
                shadedWall = new Material(wall) { name = wall.name + " (shaded)" };
                if (shadedWall.HasProperty("_Color")) shadedWall.color = shadedWall.color * new Color(Shade, Shade, Shade, 1f);
                dark = new[] { floor, shadedWall };
            }
            foreach (var r in renderers) if (r != null) r.sharedMaterials = dark != null && shaded.Contains(r) ? dark : arr;
        }

        // The floor and wall looks from the visuals tab.
        public void ApplyLook()
        {
            try { SetMaterials(Looks.Make(Cfg.Floor), Looks.Make(Cfg.Wall)); }
            catch (System.Exception e) { Plugin.Log.LogWarning("Arena look failed: " + e.Message); }
        }

        public bool Owns(Collider c) { return c != null && Root != null && c.transform.IsChildOf(Root.transform); }
        public Vector3 World(Vector3 local) { return Origin + local; }
        public Vector3 Local(Vector3 world) { return world - Origin; }

        // The top of the arena floor (or whatever stands on it) at a spot.
        public Vector3 Ground(float lx, float lz)
        {
            Vector3 from = World(new Vector3(lx, 30f, lz));
            float bestD = float.MaxValue;
            Vector3 best = World(new Vector3(lx, 0f, lz));
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!Owns(hit.collider)) continue;
                if (hit.distance < bestD) { bestD = hit.distance; best = hit.point; }
            }
            return best;
        }

        private void Clear()
        {
            Indoors.Set(this, roofed: false);
            Movers.Clear();
            renderers.Clear();
            shaded.Clear();
            if (shadedWall != null) { UnityEngine.Object.Destroy(shadedWall); shadedWall = null; }
            foreach (var m in signMats) if (m != null) UnityEngine.Object.Destroy(m);
            signMats.Clear();
            foreach (Mesh mesh in meshes)
            {
                if (mesh != null)
                {
                    UnityEngine.Object.Destroy(mesh);
                }
            }
            meshes.Clear();
            if (Root != null)
            {
                UnityEngine.Object.Destroy(Root);
            }
            Root = null;
        }

        public void Destroy()
        {
            live.Remove(this);
            Clear();
            Looks.Free(Floor);
            Looks.Free(Wall);
            Floor = Wall = null;
        }

        public sealed class MovingPart
        {
            public Transform T;

            public Collider C;

            public Vector3 Home;

            public Func<double, Vector3> At;
        }


        public readonly List<MovingPart> Movers = new List<MovingPart>();


        public bool HasExtent => hasExtent;


        private GameObject Loose(Vector3 min, Vector3 max, string name)
        {
            bool had = hasExtent;
            Bounds extent = Extent;
            Vector3 center = (min + max) * 0.5f;
            GameObject gameObject = Piece(center, Quaternion.identity, max - min, center);
            Extent = extent;
            hasExtent = had;
            if (name != null)
            {
                gameObject.name = name;
            }
            return gameObject;
        }


        public void Mover(Vector3 min, Vector3 max, Func<double, Vector3> at)
        {
            GameObject gameObject = Loose(min, max, "ST_Mover");
            Movers.Add(new MovingPart
            {
                T = gameObject.transform,
                C = gameObject.GetComponent<Collider>(),
                Home = (min + max) * 0.5f,
                At = at
            });
        }


        public MeshRenderer Plate(Vector3 min, Vector3 max)
        {
            MeshRenderer mr = Loose(min, max, "ST_Plate").GetComponent<MeshRenderer>();
            renderers.Remove(mr);
            return mr;
        }


        // A box at any angle that keeps the materials it's given: the floor and wall looks leave it alone.
        public MeshRenderer Part(Vector3 center, Quaternion rot, Vector3 size)
        {
            var mr = Piece(center, rot, size, center).GetComponent<MeshRenderer>();
            renderers.Remove(mr);
            return mr;
        }

        // A solid triangle (the end of a gable roof): the triangle a, b, c pushed out along depth. Like Part, it
        // keeps its own material.
        public MeshRenderer Prism(Vector3 a, Vector3 b, Vector3 c, Vector3 depth)
        {
            Vector3 vector = a + depth;
            Vector3 vector2 = b + depth;
            Vector3 vector3 = c + depth;
            Vector3 mid = (a + b + c + vector + vector2 + vector3) / 6f;
            List<Vector3> v = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<int> tris = new List<int>();
            Face(new Vector3[3] { a, b, c });
            Face(new Vector3[3] { vector, vector2, vector3 });
            Face(new Vector3[4] { a, b, vector2, vector });
            Face(new Vector3[4] { b, c, vector3, vector2 });
            Face(new Vector3[4] { c, a, vector, vector3 });
            Mesh mesh = new Mesh
            {
                name = "AT_Prism"
            };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            meshes.Add(mesh);
            GameObject gameObject = new GameObject("ST_Prism");
            gameObject.transform.SetParent(Root.transform, worldPositionStays: false);
            gameObject.layer = layer;
            try
            {
                gameObject.tag = tag;
            }
            catch
            {
            }
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshCollider meshCollider = gameObject.AddComponent<MeshCollider>();
            meshCollider.sharedMesh = mesh;
            meshCollider.convex = true;
            return gameObject.AddComponent<MeshRenderer>();
            void Face(Vector3[] q)
            {
                int count = v.Count;
                v.AddRange(q);
                Vector3 lhs = Vector3.Cross(q[1] - q[0], q[2] - q[0]);
                Vector3 vector4 = new Vector3(Mathf.Abs(lhs.x), Mathf.Abs(lhs.y), Mathf.Abs(lhs.z));
                for (int i = 0; i < q.Length; i++)
                {
                    Vector3 vector5 = q[i];
                    if (vector4.y >= vector4.x && vector4.y >= vector4.z)
                    {
                        uv.Add(new Vector2(vector5.x, vector5.z));
                    }
                    else if (vector4.x >= vector4.z)
                    {
                        uv.Add(new Vector2(vector5.z, vector5.y));
                    }
                    else
                    {
                        uv.Add(new Vector2(vector5.x, vector5.y));
                    }
                }
                bool flag = Vector3.Dot(lhs, q[0] - mid) > 0f;
                for (int j = 1; j + 1 < q.Length; j++)
                {
                    if (flag)
                    {
                        tris.AddRange(new int[3]
                        {
                            count,
                            count + j,
                            count + j + 1
                        });
                    }
                    else
                    {
                        tris.AddRange(new int[3]
                        {
                            count,
                            count + j + 1,
                            count + j
                        });
                    }
                }
            }
        }

        // A mesh made for this arena elsewhere, removed along with it.
        public void Own(Mesh m) { if (m != null) meshes.Add(m); }

        public void HiddenRamp(Vector3 from, Vector3 to, float width, float thick = 0.3f)
        {
            Vector3 span = to - from;
            float magnitude = span.magnitude;
            if (!(magnitude < 0.01f))
            {
                Quaternion rot = Quaternion.LookRotation(span / magnitude, Vector3.up);
                GameObject gameObject = new GameObject("ST_Slope");
                gameObject.transform.SetParent(Root.transform, worldPositionStays: false);
                gameObject.transform.localPosition = (from + to) * 0.5f - rot * Vector3.up * (thick * 0.5f);
                gameObject.transform.localRotation = rot;
                gameObject.layer = layer;
                try
                {
                    gameObject.tag = tag;
                }
                catch
                {
                }
                gameObject.AddComponent<BoxCollider>().size = new Vector3(width, thick, magnitude);
            }
        }


        public MeshRenderer Column(Vector2[] ring, float y0, float y1)
        {
            List<Vector3> v = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<int> list = new List<int>();
            List<int> list2 = new List<int>();
            Vector3 mid = Vector3.zero;
            for (int i = 0; i < ring.Length; i++)
            {
                Vector2 vector = ring[i];
                mid += new Vector3(vector.x, (y0 + y1) * 0.5f, vector.y);
            }
            mid /= (float)ring.Length;
            int num = ring.Length;
            Vector3[] array = new Vector3[num];
            Vector3[] array2 = new Vector3[num];
            for (int j = 0; j < num; j++)
            {
                array[j] = new Vector3(ring[j].x, y1, ring[j].y);
                array2[j] = new Vector3(ring[j].x, y0, ring[j].y);
            }
            Face(list, array);
            Face(list, array2);
            for (int k = 0; k < num; k++)
            {
                int num2 = (k + 1) % num;
                Face(list2, new Vector3[4]
                {
                    array2[k],
                    array2[num2],
                    array[num2],
                    array[k]
                });
            }
            Mesh mesh = new Mesh
            {
                name = "AT_Column",
                subMeshCount = 2
            };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(list, 0);
            mesh.SetTriangles(list2, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            meshes.Add(mesh);
            GameObject gameObject = new GameObject("ST_Column");
            gameObject.transform.SetParent(Root.transform, worldPositionStays: false);
            gameObject.layer = layer;
            try
            {
                gameObject.tag = tag;
            }
            catch
            {
            }
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshCollider meshCollider = gameObject.AddComponent<MeshCollider>();
            meshCollider.sharedMesh = mesh;
            meshCollider.convex = true;
            Bounds bounds = mesh.bounds;
            Grow(bounds.center, Quaternion.identity, bounds.size);
            return gameObject.AddComponent<MeshRenderer>();
            void Face(List<int> tris, Vector3[] q)
            {
                int count = v.Count;
                v.AddRange(q);
                Vector3 lhs = Vector3.Cross(q[1] - q[0], q[2] - q[0]);
                Vector3 vector2 = new Vector3(Mathf.Abs(lhs.x), Mathf.Abs(lhs.y), Mathf.Abs(lhs.z));
                for (int l = 0; l < q.Length; l++)
                {
                    Vector3 vector3 = q[l];
                    if (vector2.y >= vector2.x && vector2.y >= vector2.z)
                    {
                        uv.Add(new Vector2(vector3.x, vector3.z));
                    }
                    else if (vector2.x >= vector2.z)
                    {
                        uv.Add(new Vector2(vector3.z, vector3.y));
                    }
                    else
                    {
                        uv.Add(new Vector2(vector3.x, vector3.y));
                    }
                }
                bool flag = Vector3.Dot(lhs, q[0] - mid) > 0f;
                for (int m = 1; m + 1 < q.Length; m++)
                {
                    if (flag)
                    {
                        tris.AddRange(new int[3]
                        {
                            count,
                            count + m,
                            count + m + 1
                        });
                    }
                    else
                    {
                        tris.AddRange(new int[3]
                        {
                            count,
                            count + m + 1,
                            count + m
                        });
                    }
                }
            }
        }
    }
}
