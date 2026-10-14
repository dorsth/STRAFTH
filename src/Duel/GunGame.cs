// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using Strafth.AimTrainer;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Strafth.Duels
{
    // Gun game: the ladder of guns, and the golden impetus at the top of it. The rules are in
    // DuelSession.GunGame.cs, the map in NuketownMap.cs.
    internal static class GunGame
    {
        // the game's own name for each gun (how it knows them), then the name shown on screen
        private static readonly string[,] ladder =
        {
            { "Kusma", "kusma" }, { "Silenzzio", "silenzzio" }, { "SmithCarbine", "smith carbine" }, { "Yangtse", "yangtse" },
            { "FG42", "FG42" }, { "M2000", "M2000" }, { "SawedOff", "sawed off" }, { "Havoc", "havoc" },
            { "Shotgun", "shotgun" }, { "RocketLauncher", "rocket launcher" }, { "Revolver", "revolver" }, { "Webley", "webley" },
            { "Gust", "gust" }, { "Flamberge", "flamberge" }, { "SMG", "smg" }, { "Minigun", "minigun" },
            { "QCW05", "QCW05" }, { "BeamLoad", "beam load" }, { "HandCanon", "hand canon" }, { "Glock", "glock" },
            { "Gun", "pistol" }, { "AK-K", "ak" }, { "AR15", "ar" }, { "AAA12", "AAA12" },
            { "Mac10", "mac10" }, { "HK_G11", "HK_G11" }, { "Katana", "katana" }, { "Warden", "warden" },
            { "Keso", "keso" }, { "Elephant", "elephant" }, { "Bayshore", "bayshore" }, { "Impetus", "golden impetus" },
        };

        public static int Count { get { return ladder.GetLength(0); } }
        public static int Last { get { return Count - 1; } }

        public static string NameAt(int level) { return ladder[Mathf.Clamp(level, 0, Last), 1]; }

        // The gun to make for a level: by the game's own name first, by the shown one if that's not there.
        public static GameObject Prefab(int level)
        {
            level = Mathf.Clamp(level, 0, Last);
            try { SpawnerManager.PopulateAllWeapons(); } catch { }
            try
            {
                var dict = SpawnerManager.NameToWeaponDict;
                GameObject go;
                if (dict != null && dict.TryGetValue(ladder[level, 0], out go) && go != null) return go;
            }
            catch { }
            return Game.FindWeapon(ladder[level, 1]);
        }

        private static string NameOf(Weapon w)
        {
            if (w == null) return "";
            var ib = w.GetComponent<ItemBehaviour>();
            return ib != null && ib.weaponName != null ? ib.weaponName : "";
        }

        public static bool IsImpetus(Weapon w) { return string.Equals(NameOf(w), "Impetus", System.StringComparison.OrdinalIgnoreCase); }
        public static bool IsRocketLauncher(Weapon w) { return w is DualLauncher && string.Equals(NameOf(w), "rocket launcher", System.StringComparison.OrdinalIgnoreCase); }

        // ---------------------------------------------------------- the golden impetus

        private sealed class Gilded : MonoBehaviour { }

        private static readonly Dictionary<Material, Material> gold = new Dictionary<Material, Material>();
        private static readonly Color Gold = new Color(1f, 0.77f, 0.24f);

        // Every part of the gun in shiny gold, on this side. Done once per gun; the gold materials are made once
        // per material and shared.
        public static void Gild(GameObject go)
        {
            if (go == null || go.GetComponent<Gilded>() != null) return;
            go.AddComponent<Gilded>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer || r is SpriteRenderer) continue;
                var mats = r.sharedMaterials;
                bool any = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    mats[i] = GoldOf(mats[i]);
                    any = true;
                }
                if (any) r.sharedMaterials = mats;
            }
        }

        private static readonly string[] ColorProps = { "_Color", "_BaseColor", "_MainColor", "_TintColor" };
        private static readonly string[] TexProps = { "_MainTex", "_BaseMap" };

        private static Material GoldOf(Material src)
        {
            Material m;
            if (gold.TryGetValue(src, out m) && m != null) return m;
            m = new Material(src) { name = src.name + " (gold)", hideFlags = HideFlags.DontUnloadUnusedAsset };
            // a shader without a color to set (some unlit or special one): plain standard instead
            if (!Tint(m))
            {
                var st = Shader.Find("Standard");
                if (st != null) { m.shader = st; Tint(m); }
            }
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.85f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.72f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.72f);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Gold * 0.2f);
            }
            gold[src] = m;
            return m;
        }

        // gold color over a plain white texture, so the gun's own colors don't show through
        private static bool Tint(Material m)
        {
            bool any = false;
            foreach (var p in ColorProps) if (m.HasProperty(p)) { m.SetColor(p, Gold); any = true; }
            if (!any) return false;
            foreach (var p in TexProps) if (m.HasProperty(p)) m.SetTexture(p, Texture2D.whiteTexture);
            return true;
        }
    }

    // The gun game mode and its map.
    internal static class GunGameMaps
    {
        public static readonly ModeDef Def = new ModeDef
        {
            Id = DuelMode.GunGame, Name = "gun game", GunGame = true, NormalHealth = true, TimeLimit = 900f,
            Desc = "every kill gives you the next gun, 32 in all. the first kill with the golden impetus wins. two assists count as a kill.",
            Tags = new[] { "free for all", "up to 8 players", "32 guns", "15 minutes" },
            Stages = new[]
            {
                new Stage
                {
                    Name = "nuketown", Rec = "large", Gun = GunKind.None, NoTune = true, ShowGun = true,
                    Half = new Vector3(NuketownMap.HalfX + 2f, 10f, NuketownMap.HalfZ + 2f),
                    Spawns = NuketownMap.Spawns,
                    Build = Nuketown,
                },
            },
        };

        // Where the next gun of each player waits until they level up: under the map, out of sight.
        public static Vector3 Locker(int index) { return new Vector3(-7f + (index % 8) * 2f, -3f, index / 8 * 2f); }

        private static void Nuketown(Arena a)
        {
            a.Begin();
            var sink = new NuketownSink(a);
            NuketownMap.Build(sink);
            sink.Finish();
            // a floor under the gun locker
            a.Invisible(new Vector3(-9f, -3.8f, -2f), new Vector3(9f, -3.6f, 4f));
            a.End();
        }
    }

    // Builds a map layout into an arena. Every piece gets its own colors and a collider; once it's all there, the
    // pieces of each color are drawn as one mesh (several hundred boxes would otherwise be several hundred draw calls).
    internal sealed class NuketownSink : IMapSink
    {
        private readonly Arena a;
        private readonly Dictionary<int, List<MeshFilter>> byMat = new Dictionary<int, List<MeshFilter>>();
        private static Material[][] mats;

        public NuketownSink(Arena arena) { a = arena; }

        private static Material[] Mat(int i)
        {
            if (mats == null) mats = new Material[NuketownMap.Palette.Length][];
            var m = mats[i];
            if (m == null || m[0] == null || m[1] == null)
            {
                m = new Material[2];
                for (int j = 0; j < 2; j++)
                {
                    m[j] = Looks.Solid(NuketownMap.Palette[i][j]);
                    m[j].name = "ST_Map" + i + "_" + j;
                    m[j].hideFlags = HideFlags.DontUnloadUnusedAsset;
                }
                mats[i] = m;
            }
            return m;
        }

        private void Add(MeshRenderer mr, int mat)
        {
            mr.sharedMaterials = Mat(mat);
            List<MeshFilter> filters;
            if (!byMat.TryGetValue(mat, out filters)) byMat[mat] = filters = new List<MeshFilter>();
            filters.Add(mr.GetComponent<MeshFilter>());
        }

        public void Box(Vector3 min, Vector3 max, int mat)
        {
            Add(a.Part((min + max) * 0.5f, Quaternion.identity, max - min), mat);
        }

        public void Turned(Vector3 center, float yaw, Vector3 size, int mat)
        {
            Add(a.Part(center, Quaternion.Euler(0f, yaw, 0f), size), mat);
        }

        public void Tilt(Vector3 from, Vector3 to, float width, float thick, int mat)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.01f) return;
            var rot = Quaternion.LookRotation(d / len, Vector3.up);
            Vector3 center = (from + to) * 0.5f - rot * Vector3.up * (thick * 0.5f);
            Add(a.Part(center, rot, new Vector3(width, thick, len)), mat);
        }

        public void Gable(float x0, float x1, float z0, float z1, float apexZ, float y0, float y1, int mat)
        {
            var mr = a.Prism(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, apexZ), new Vector3(x1 - x0, 0f, 0f));
            mr.sharedMaterials = new[] { Mat(mat)[1] };
        }

        public void Slope(Vector3 from, Vector3 to, float width) { a.HiddenRamp(from, to, width); }

        public void Invisible(Vector3 min, Vector3 max) { a.Invisible(min, max); }

        public void Sign(Vector3 at, float yaw, string text, float size, Color color, Vector2 box)
        {
            var go = new GameObject("ST_Sign");
            go.transform.SetParent(a.Root.transform, false);
            go.transform.localPosition = at;
            // text reads from its back, so it faces the other way round from where it should be read
            go.transform.localRotation = Quaternion.Euler(0f, yaw + 180f, 0f);
            var t = go.AddComponent<TextMeshPro>();
            if (UI.Font != null) t.font = UI.Font;
            t.fontStyle = UI.Style;
            t.text = text;
            t.fontSize = size * 10f;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.enableWordWrapping = false;
            t.rectTransform.sizeDelta = box;
        }

        // One mesh per color: the tops of the pieces in one part, their sides in the other. The pieces keep their
        // colliders, only their own renderers are switched off.
        public void Finish()
        {
            var root = a.Root.transform;
            foreach (var kv in byMat)
            {
                var top = new List<CombineInstance>();
                var side = new List<CombineInstance>();
                foreach (var mf in kv.Value)
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    top.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = 0, transform = m });
                    side.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = 1, transform = m });
                }
                if (top.Count == 0) continue;
                var tm = new Mesh();
                var sm = new Mesh();
                var merged = new Mesh { name = "ST_MapMerged" };
                try
                {
                    tm.indexFormat = sm.indexFormat = merged.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    tm.CombineMeshes(top.ToArray(), true, true);
                    sm.CombineMeshes(side.ToArray(), true, true);
                    merged.CombineMeshes(new[]
                    {
                        new CombineInstance { mesh = tm, transform = Matrix4x4.identity },
                        new CombineInstance { mesh = sm, transform = Matrix4x4.identity },
                    }, false, false);
                }
                catch (System.Exception e)
                {
                    // not merged: the pieces just draw on their own
                    Plugin.Log.LogWarning("Map merge failed: " + e.Message);
                    Object.Destroy(merged);
                    continue;
                }
                finally
                {
                    Object.Destroy(tm);
                    Object.Destroy(sm);
                }
                a.Own(merged);
                var go = new GameObject("ST_MapMerged");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = merged;
                go.AddComponent<MeshRenderer>().sharedMaterials = Mat(kv.Key);
                foreach (var mf in kv.Value)
                {
                    var r = mf != null ? mf.GetComponent<MeshRenderer>() : null;
                    if (r != null) r.enabled = false;
                }
            }
            byMat.Clear();
        }
    }
}
