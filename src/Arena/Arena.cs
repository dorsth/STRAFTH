// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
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
            Light light2 = gameObject.AddComponent<Light>();
            light2.type = LightType.Directional;
            light2.intensity = 0.75f;
            light2.color = new Color(1f, 0.98f, 0.94f);
            light2.shadows = LightShadows.None;
            if (Roofed)
            {
                foreach (MeshRenderer renderer in renderers)
                {
                    if (!(renderer == null))
                    {
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        renderer.receiveShadows = false;
                        renderer.lightProbeUsage = LightProbeUsage.Off;
                        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    }
                }
            }
            Indoors.Set(this, Roofed);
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
            foreach (var r in renderers) if (r != null) r.sharedMaterials = arr;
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
            bool flag = hasExtent;
            Bounds extent = Extent;
            Vector3 vector = (min + max) * 0.5f;
            GameObject gameObject = Piece(vector, Quaternion.identity, max - min, vector);
            Extent = extent;
            hasExtent = flag;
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
            MeshRenderer component = Loose(min, max, "ST_Plate").GetComponent<MeshRenderer>();
            renderers.Remove(component);
            return component;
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
            Vector3 a2 = a + depth, b2 = b + depth, c2 = c + depth, mid = (a + b + c + a2 + b2 + c2) / 6f;
            var v = new List<Vector3>();
            var tris = new List<int>();
            // each face on its own vertices, so it shades flat, wound to face away from the middle
            void Face(params Vector3[] q)
            {
                int i0 = v.Count;
                v.AddRange(q);
                Vector3 n = Vector3.Cross(q[1] - q[0], q[2] - q[0]);
                bool outward = Vector3.Dot(n, q[0] - mid) > 0f;
                for (int i = 1; i + 1 < q.Length; i++)
                {
                    if (outward) tris.AddRange(new[] { i0, i0 + i, i0 + i + 1 });
                    else tris.AddRange(new[] { i0, i0 + i + 1, i0 + i });
                }
            }
            Face(a, b, c);
            Face(a2, b2, c2);
            Face(a, b, b2, a2);
            Face(b, c, c2, b2);
            Face(c, a, a2, c2);
            var mesh = new Mesh { name = "AT_Prism" };
            mesh.SetVertices(v);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            meshes.Add(mesh);
            var go = new GameObject("ST_Prism");
            go.transform.SetParent(Root.transform, false);
            go.layer = layer;
            try { go.tag = tag; } catch { }
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = true;
            return go.AddComponent<MeshRenderer>();
        }

        // A mesh made for this arena elsewhere, removed along with it.
        public void Own(Mesh m) { if (m != null) meshes.Add(m); }

        public void HiddenRamp(Vector3 from, Vector3 to, float width, float thick = 0.3f)
        {
            Vector3 vector = to - from;
            float magnitude = vector.magnitude;
            if (!(magnitude < 0.01f))
            {
                Quaternion quaternion = Quaternion.LookRotation(vector / magnitude, Vector3.up);
                GameObject gameObject = new GameObject("ST_Slope");
                gameObject.transform.SetParent(Root.transform, worldPositionStays: false);
                gameObject.transform.localPosition = (from + to) * 0.5f - quaternion * Vector3.up * (thick * 0.5f);
                gameObject.transform.localRotation = quaternion;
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
    }
}
