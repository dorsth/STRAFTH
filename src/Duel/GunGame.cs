// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using Strafth.AimTrainer;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using System;
using UnityEngine.Rendering;

namespace Strafth.Duels
{
    // Gun game: the ladder of guns, and the golden impetus at the top of it. The rules are in
    // DuelSession.GunGame.cs, the map in NuketownMap.cs.
    internal static class GunGame
    {

        public static int Count => names.Length;
        public static int Last { get { return Count - 1; } }

        public static string NameAt(int level)
        {
            return names[Mathf.Clamp(level, 0, Last)];
        }

        // The gun to make for a level: by the game's own name first, by the shown one if that's not there.
        public static GameObject Prefab(int level)
        {
            level = Mathf.Clamp(level, 0, Last);
            return Find(ids[level], names[level]);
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

        private static readonly string[] ColorProps = new string[4] { "_Color", "_BaseColor", "_MainColor", "_TintColor" };
        private static readonly string[] TexProps = new string[2] { "_MainTex", "_BaseMap" };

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

        internal sealed class GunSet
        {
            public string Name;

            public string Desc;

            public string[,] Guns;
        }


        public static readonly GunSet[] Sets = new GunSet[5]
        {
            new GunSet
            {
                Name = "classic",
                Desc = "a bit of everything",
                Guns = new string[32, 2]
                {
                    { "Kusma", "kusma" },
                    { "Silenzzio", "silenzzio" },
                    { "SmithCarbine", "smith carbine" },
                    { "Yangtse", "yangtse" },
                    { "FG42", "FG42" },
                    { "M2000", "M2000" },
                    { "SawedOff", "sawed off" },
                    { "Havoc", "havoc" },
                    { "Shotgun", "shotgun" },
                    { "Kanye", "kanye" },
                    { "Revolver", "revolver" },
                    { "Webley", "webley" },
                    { "Gust", "gust" },
                    { "Flamberge", "flamberge" },
                    { "SMG", "smg" },
                    { "Minigun", "minigun" },
                    { "QCW05", "QCW05" },
                    { "BeamLoad", "beam load" },
                    { "HandCanon", "hand canon" },
                    { "Glock", "glock" },
                    { "Gun", "pistol" },
                    { "AK-K", "ak" },
                    { "AR15", "ar" },
                    { "AAA12", "AAA12" },
                    { "Mac10", "mac10" },
                    { "HK_G11", "HK_G11" },
                    { "Katana", "katana" },
                    { "Warden", "warden" },
                    { "Keso", "keso" },
                    { "Elephant", "elephant" },
                    { "Bayshore", "bayshore" },
                    { "Impetus", "golden impetus" }
                }
            },
            new GunSet
            {
                Name = "sharpshooter",
                Desc = "rifles, revolvers and one shot guns",
                Guns = new string[24, 2]
                {
                    { "Kusma", "kusma" },
                    { "Silenzzio", "silenzzio" },
                    { "Glock", "glock" },
                    { "Gun", "pistol" },
                    { "Crisis", "crisis" },
                    { "FG42", "FG42" },
                    { "Webley", "webley" },
                    { "Revolver", "revolver" },
                    { "Bender", "bender" },
                    { "DF_Torrent", "torrent" },
                    { "Keso", "keso" },
                    { "QCW05", "QCW05" },
                    { "HK_G11", "HK_G11" },
                    { "Yangtse", "yangtse" },
                    { "GlaiveGun", "glaive gun" },
                    { "Gust", "gust" },
                    { "SmithCarbine", "smith carbine" },
                    { "BeamLoad", "beam load" },
                    { "Kanye", "kanye" },
                    { "M2000", "M2000" },
                    { "Elephant", "elephant" },
                    { "HandCanon", "hand canon" },
                    { "Bayshore", "bayshore" },
                    { "Impetus", "golden impetus" }
                }
            },
            new GunSet
            {
                Name = "spray and pray",
                Desc = "full autos and bursts",
                Guns = new string[24, 2]
                {
                    { "Minigun", "minigun" },
                    { "Warden", "warden" },
                    { "AK-K", "ak" },
                    { "AR15", "ar" },
                    { "Dispenser", "dispenser" },
                    { "Hill_H15", "hill H15" },
                    { "Gamma", "gamma" },
                    { "GammaGen2", "gamma gen 2" },
                    { "AAA12", "AAA12" },
                    { "Kanye", "kanye" },
                    { "SMG", "smg" },
                    { "Mac10", "mac10" },
                    { "QCW05", "QCW05" },
                    { "Bukanee", "bukanee" },
                    { "Keso", "keso" },
                    { "Silenzzio", "silenzzio" },
                    { "Yangtse", "yangtse" },
                    { "HK_G11", "HK_G11" },
                    { "GlaiveGun", "glaive gun" },
                    { "DF_Torrent", "torrent" },
                    { "Crisis", "crisis" },
                    { "Glock", "glock" },
                    { "Phoenix", "phoenix" },
                    { "Impetus", "golden impetus" }
                }
            },
            new GunSet
            {
                Name = "heavy",
                Desc = "shotguns, launchers and explosives",
                Guns = new string[24, 2]
                {
                    { "Minigun", "minigun" },
                    { "Kanye", "kanye" },
                    { "AAA12", "AAA12" },
                    { "HK_Caws", "HK caws" },
                    { "Mortini", "mortini" },
                    { "Tromblonj", "tromblonj" },
                    { "Serac", "serac" },
                    { "Shotgun", "shotgun" },
                    { "Havoc", "havoc" },
                    { "SawedOff", "sawed off" },
                    { "FG42", "FG42" },
                    { "Gust", "gust" },
                    { "SmithCarbine", "smith carbine" },
                    { "M2000", "M2000" },
                    { "DualLauncher", "dual launcher" },
                    { "RocketLauncher", "rocket launcher" },
                    { "Prophet", "prophet" },
                    { "BlankState", "blank state" },
                    { "Elephant", "elephant" },
                    { "HandCanon", "hand canon" },
                    { "BeamLoad", "beam load" },
                    { "Oklahoma", "oklahoma" },
                    { "Bayshore", "bayshore" },
                    { "Impetus", "golden impetus" }
                }
            },
            new GunSet
            {
                Name = "comp",
                Desc = "the guns of the community's competitive playlists",
                Guns = new string[24, 2]
                {
                    { "AR15", "ar" },
                    { "AK-K", "ak" },
                    { "SMG", "smg" },
                    { "Dispenser", "dispenser" },
                    { "Warden", "warden" },
                    { "Mac10", "mac10" },
                    { "HK_G11", "HK_G11" },
                    { "Yangtse", "yangtse" },
                    { "Silenzzio", "silenzzio" },
                    { "Kusma", "kusma" },
                    { "Havoc", "havoc" },
                    { "Shotgun", "shotgun" },
                    { "SawedOff", "sawed off" },
                    { "FG42", "FG42" },
                    { "SmithCarbine", "smith carbine" },
                    { "M2000", "M2000" },
                    { "Elephant", "elephant" },
                    { "Kanye", "kanye" },
                    { "Webley", "webley" },
                    { "Revolver", "revolver" },
                    { "Gun", "pistol" },
                    { "Glock", "glock" },
                    { "Flamberge", "flamberge" },
                    { "Impetus", "golden impetus" }
                }
            }
        };


        private static string[] ids = Column(Sets[0].Guns, 0);


        private static string[] names = Column(Sets[0].Guns, 1);


        public const string KnifeId = "Stylus";


        public const string KnifeName = "stylus";


        public static GunSet Picked()
        {
            string value = Cfg.GunGameGuns.Value;
            GunSet[] sets = Sets;
            foreach (GunSet gunSet in sets)
            {
                if (string.Equals(gunSet.Name, value, StringComparison.OrdinalIgnoreCase))
                {
                    return gunSet;
                }
            }
            return Sets[0];
        }


        private static string[] Column(string[,] a, int c)
        {
            string[] array = new string[a.GetLength(0)];
            for (int i = 0; i < array.Length; i++)
            {
                array[i] = a[i, c];
            }
            return array;
        }


        public static string Resolve(GunSet set)
        {
            List<string> list = new List<string>();
            int length = set.Guns.GetLength(0);
            for (int i = 0; i < length; i++)
            {
                string text = set.Guns[i, 0];
                string text2 = set.Guns[i, 1];
                if (i != length - 1 && Find(text, text2) == null)
                {
                    Plugin.Log.LogWarning("Gun game: no " + text2 + " (" + text + ") in this version of the game, left out of " + set.Name);
                }
                else
                {
                    list.Add(text + "=" + text2);
                }
            }
            return string.Join(";", list.ToArray());
        }


        public static void Load(string s)
        {
            List<string> list = new List<string>();
            List<string> list2 = new List<string>();
            if (!string.IsNullOrEmpty(s))
            {
                string[] array = s.Split(';');
                foreach (string text in array)
                {
                    int num = text.IndexOf('=');
                    if (num > 0 && num < text.Length - 1)
                    {
                        list.Add(text.Substring(0, num));
                        list2.Add(text.Substring(num + 1));
                    }
                }
            }
            if (list2.Count < 2)
            {
                ids = Column(Sets[0].Guns, 0);
                names = Column(Sets[0].Guns, 1);
            }
            else
            {
                ids = list.ToArray();
                names = list2.ToArray();
            }
        }


        private static GameObject Find(string id, string shown)
        {
            try
            {
                SpawnerManager.PopulateAllWeapons();
            }
            catch
            {
            }
            try
            {
                Dictionary<string, GameObject> nameToWeaponDict = SpawnerManager.NameToWeaponDict;
                if (nameToWeaponDict != null && nameToWeaponDict.TryGetValue(id, out var value) && value != null)
                {
                    return value;
                }
            }
            catch
            {
            }
            return Game.FindWeapon(shown);
        }


        public static GameObject KnifePrefab()
        {
            return Find("Stylus", "stylus");
        }


        public static bool IsLimited(Weapon w)
        {
            string text = NameOf(w).Replace(" ", "").ToLowerInvariant();
            if (!(text == "rocketlauncher") && !(text == "duallauncher"))
            {
                return text == "prophet";
            }
            return true;
        }
    }

    // The gun game mode and its map.
    internal static class GunGameMaps
    {
        public static readonly ModeDef Def = new ModeDef
        {
            Id = DuelMode.GunGame,
            Name = "gun game",
            GunGame = true,
            NormalHealth = true,
            TimeLimit = 900f,
            Desc = "every kill gives you the next gun. the first kill with the golden impetus wins. two assists count as a kill. with melee demotion on, a stylus kill sends them back a gun.",
            Tags = new string[5] { "free for all", "up to 8 players", "5 weapon sets", "9 maps", "15 minutes" },
            MapSetting = () => Cfg.GunGameMap,
            Stages = new Stage[9]
            {
                new Stage
                {
                    Name = "nuketown",
                    Rec = "large",
                    Gun = GunKind.None,
                    NoTune = true,
                    ShowGun = true,
                    Half = new Vector3(40f, 10f, 33f),
                    Spawns = NuketownMap.Spawns,
                    Build = delegate(Arena a)
                    {
                        Built(a, NuketownMap.Build, NuketownMap.Palette, NuketownMap.Skins);
                    }
                },
                new Stage
                {
                    Name = "shipyard",
                    Rec = "large",
                    Gun = GunKind.None,
                    NoTune = true,
                    ShowGun = true,
                    Half = new Vector3(38f, 10f, 28f),
                    Spawns = ShipyardMap.Spawns,
                    Build = delegate(Arena a)
                    {
                        Built(a, ShipyardMap.Build, ShipyardMap.Palette, ShipyardMap.Skins);
                    }
                },
                new Stage
                {
                    Name = "plaza",
                    Rec = "medium",
                    Gun = GunKind.None,
                    NoTune = true,
                    ShowGun = true,
                    Half = new Vector3(30f, 10f, 30f),
                    Spawns = PlazaMap.Spawns,
                    Build = delegate(Arena a)
                    {
                        Built(a, PlazaMap.Build, PlazaMap.Palette, PlazaMap.Skins);
                    }
                },
                new Stage
                {
                    Name = "foundry",
                    Rec = "medium",
                    Gun = GunKind.None,
                    NoTune = true,
                    ShowGun = true,
                    Half = new Vector3(32f, 10f, 24f),
                    Spawns = FoundryMap.Spawns,
                    Build = delegate(Arena a)
                    {
                        Built(a, FoundryMap.Build, FoundryMap.Palette, FoundryMap.Skins, roofed: true);
                    }
                },
                new Stage
                {
                    Name = "rooftops",
                    Rec = "medium",
                    Gun = GunKind.None,
                    NoTune = true,
                    ShowGun = true,
                    Half = new Vector3(32f, 10f, 32f),
                    Spawns = RooftopsMap.Spawns,
                    Build = delegate(Arena a)
                    {
                        Built(a, RooftopsMap.Build, RooftopsMap.Palette, RooftopsMap.Skins);
                    }
                },
                new Stage
                {
                    Name = "temple",
                    Rec = "medium",
                    Gun = GunKind.None,
                    NoTune = true,
                    ShowGun = true,
                    Half = new Vector3(32f, 10f, 28f),
                    Spawns = TempleMap.Spawns,
                    Build = delegate(Arena a)
                    {
                        Built(a, TempleMap.Build, TempleMap.Palette, TempleMap.Skins);
                    }
                },
                new Stage
                {
                    Name = "subway",
                    Rec = "medium",
                    Gun = GunKind.None,
                    NoTune = true,
                    ShowGun = true,
                    Half = new Vector3(34f, 10f, 16f),
                    Spawns = SubwayMap.Spawns,
                    Build = delegate(Arena a)
                    {
                        Built(a, SubwayMap.Build, SubwayMap.Palette, SubwayMap.Skins, roofed: true);
                    }
                },
                new Stage
                {
                    Name = "outpost",
                    Rec = "large",
                    Gun = GunKind.None,
                    NoTune = true,
                    ShowGun = true,
                    Half = new Vector3(34f, 10f, 30f),
                    Spawns = OutpostMap.Spawns,
                    Build = delegate(Arena a)
                    {
                        Built(a, OutpostMap.Build, OutpostMap.Palette, OutpostMap.Skins);
                    }
                },
                new Stage
                {
                    Name = "lodge",
                    Rec = "medium",
                    Gun = GunKind.None,
                    NoTune = true,
                    ShowGun = true,
                    Half = new Vector3(32f, 10f, 32f),
                    Spawns = LodgeMap.Spawns,
                    Build = delegate(Arena a)
                    {
                        Built(a, LodgeMap.Build, LodgeMap.Palette, LodgeMap.Skins);
                    }
                }
            }
        };

        // Where the next gun of each player waits until they level up: under the map, out of sight.
        public static Vector3 Locker(int index) { return new Vector3(-7f + (index % 8) * 2f, -3f, index / 8 * 2f); }


        private static void Built(Arena a, Action<IMapSink> layout, Color[][] palette, string[] skins, bool roofed = false)
        {
            a.Begin();
            NuketownSink nuketownSink = new NuketownSink(a, palette, skins);
            layout(nuketownSink);
            nuketownSink.Finish();
            a.Invisible(new Vector3(-9f, -3.8f, -2f), new Vector3(9f, -3.6f, 4f));
            if (roofed)
            {
                a.Roofed = true;
                MeshRenderer[] componentsInChildren = a.Root.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
                foreach (MeshRenderer obj in componentsInChildren)
                {
                    obj.shadowCastingMode = ShadowCastingMode.Off;
                    obj.receiveShadows = false;
                }
            }
            a.End();
        }
    }

    // Builds a map layout into an arena. Every piece gets its own colors and a collider; once it's all there, the
    // pieces of each color are drawn as one mesh (several hundred boxes would otherwise be several hundred draw calls).
    internal sealed class NuketownSink : IMapSink
    {
        private readonly Arena a;
        private readonly Dictionary<int, List<MeshFilter>> byMat = new Dictionary<int, List<MeshFilter>>();

        private Material[] Mat(int i)
        {
            if (!made.TryGetValue(palette, out var value))
            {
                value = (made[palette] = new Material[palette.Length][]);
            }
            Material[] array2 = value[i];
            if (array2 == null || array2[0] == null || array2[1] == null)
            {
                array2 = new Material[2];
                for (int j = 0; j < 2; j++)
                {
                    array2[j] = Looks.Solid(palette[i][j]);
                    array2[j].name = "ST_Map" + i + "_" + j;
                    if (skins != null && i < skins.Length)
                    {
                        MapTex.Dress(array2[j], skins[i], j, palette[i][j]);
                    }
                    array2[j].hideFlags = HideFlags.DontUnloadUnusedAsset;
                }
                value[i] = array2;
            }
            return array2;
        }

        private void Add(MeshRenderer mr, int mat)
        {
            mr.sharedMaterials = Mat(mat);
            if (!byMat.TryGetValue(mat, out var value))
            {
                value = (byMat[mat] = new List<MeshFilter>());
            }
            value.Add(mr.GetComponent<MeshFilter>());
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
            a.Prism(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, apexZ), new Vector3(x1 - x0, 0f, 0f)).sharedMaterials = new Material[1] { Mat(mat)[1] };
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
            Transform transform = a.Root.transform;
            foreach (KeyValuePair<int, List<MeshFilter>> item in byMat)
            {
                List<CombineInstance> list = new List<CombineInstance>();
                List<CombineInstance> list2 = new List<CombineInstance>();
                foreach (MeshFilter item2 in item.Value)
                {
                    if (!(item2 == null) && !(item2.sharedMesh == null))
                    {
                        Matrix4x4 transform2 = transform.worldToLocalMatrix * item2.transform.localToWorldMatrix;
                        list.Add(new CombineInstance
                        {
                            mesh = item2.sharedMesh,
                            subMeshIndex = 0,
                            transform = transform2
                        });
                        list2.Add(new CombineInstance
                        {
                            mesh = item2.sharedMesh,
                            subMeshIndex = 1,
                            transform = transform2
                        });
                    }
                }
                if (list.Count == 0)
                {
                    continue;
                }
                Mesh mesh = new Mesh();
                Mesh mesh2 = new Mesh();
                Mesh mesh3 = new Mesh
                {
                    name = "ST_MapMerged"
                };
                try
                {
                    IndexFormat indexFormat2 = (mesh3.indexFormat = IndexFormat.UInt32);
                    IndexFormat indexFormat4 = (mesh2.indexFormat = indexFormat2);
                    mesh.indexFormat = indexFormat4;
                    mesh.CombineMeshes(list.ToArray(), mergeSubMeshes: true, useMatrices: true);
                    mesh2.CombineMeshes(list2.ToArray(), mergeSubMeshes: true, useMatrices: true);
                    mesh3.CombineMeshes(new CombineInstance[2]
                    {
                        new CombineInstance
                        {
                            mesh = mesh,
                            transform = Matrix4x4.identity
                        },
                        new CombineInstance
                        {
                            mesh = mesh2,
                            transform = Matrix4x4.identity
                        }
                    }, mergeSubMeshes: false, useMatrices: false);
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogWarning("Map merge failed: " + ex.Message);
                    UnityEngine.Object.Destroy(mesh3);
                    continue;
                }
                finally
                {
                    UnityEngine.Object.Destroy(mesh);
                    UnityEngine.Object.Destroy(mesh2);
                }
                a.Own(mesh3);
                GameObject gameObject = new GameObject("ST_MapMerged");
                gameObject.transform.SetParent(transform, worldPositionStays: false);
                gameObject.AddComponent<MeshFilter>().sharedMesh = mesh3;
                gameObject.AddComponent<MeshRenderer>().sharedMaterials = Mat(item.Key);
                foreach (MeshFilter item3 in item.Value)
                {
                    MeshRenderer meshRenderer = ((item3 != null) ? item3.GetComponent<MeshRenderer>() : null);
                    if (meshRenderer != null)
                    {
                        meshRenderer.enabled = false;
                    }
                }
            }
            byMat.Clear();
        }


        private readonly Color[][] palette;


        private readonly string[] skins;


        private static readonly Dictionary<Color[][], Material[][]> made = new Dictionary<Color[][], Material[][]>();


        public NuketownSink(Arena arena, Color[][] colors, string[] textures)
        {
            a = arena;
            palette = colors;
            skins = textures;
        }


        public void Octagon(Vector3 center, float apothem, float y0, float y1, int mat)
        {
            float num = apothem / Mathf.Cos(MathF.PI / 8f);
            Vector2[] array = new Vector2[8];
            for (int i = 0; i < 8; i++)
            {
                float f = (22.5f + 45f * (float)i) * (MathF.PI / 180f);
                array[i] = new Vector2(center.x + num * Mathf.Cos(f), center.z + num * Mathf.Sin(f));
            }
            Add(a.Column(array, y0, y1), mat);
        }
    }
}
