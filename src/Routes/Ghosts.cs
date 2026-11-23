// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using Strafth.AimTrainer;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

namespace Strafth.Routes
{
    // Ghosts on a route: a see-through body running a best run beside you, from the same spawn, on the same clock.
    // Two at most: your own best (kept on this pc with its path when you set it, else read from strafth.com) and another
    // player's (none by default; a name on the route's leaderboard in the menu picks theirs, again: none). Only on your
    // screen, nothing in the game is touched: no collision, nobody else sees them.
    internal static class Ghosts
    {
        // (no setting: there's no ghost until you click someone on the route's leaderboard, and a second click takes it away)
        public static void BindConfig(BepInEx.Configuration.ConfigFile c) { }

        // a run: its time, and where it was every few hundredths (metres). Runs from 2.0.5 on also have which way the
        // body faced and what its animations were doing (the same values the game sends other players), so the ghost
        // moves like the player did; older runs only have the path, and the ghost guesses the rest from it.
        internal sealed class Run
        {
            public int Ms;
            public string Name;
            public bool Full;
            public readonly List<float> T = new List<float>();
            public readonly List<Vector3> P = new List<Vector3>();
            public readonly List<float> Yaw = new List<float>();
            public readonly List<int> Flags = new List<int>();
            public readonly List<float> Speed = new List<float>(), Vert = new List<float>(), Crouch = new List<float>();

            public static Run Parse(string path, int ms, string name)
            {
                var r = new Run { Ms = ms, Name = name, Full = true };
                foreach (string s in (path ?? "").Split(';'))
                {
                    var f = s.Split(',');
                    int t, x, y, z;
                    if (f.Length < 4 || !int.TryParse(f[0], out t) || !int.TryParse(f[1], out x) || !int.TryParse(f[2], out y) || !int.TryParse(f[3], out z)) continue;
                    if (r.T.Count > 0 && t / 1000f <= r.T[r.T.Count - 1]) continue;
                    int yaw = 0, fl = 0, sp = 0, vt = 0, cm = 0;
                    bool full = f.Length >= 9 && int.TryParse(f[4], out yaw) && int.TryParse(f[5], out fl) && int.TryParse(f[6], out sp) && int.TryParse(f[7], out vt) && int.TryParse(f[8], out cm);
                    if (!full) r.Full = false;
                    r.T.Add(t / 1000f);
                    r.P.Add(new Vector3(x / 100f, y / 100f, z / 100f));
                    r.Yaw.Add(yaw); r.Flags.Add(fl); r.Speed.Add(sp / 100f); r.Vert.Add(vt / 100f); r.Crouch.Add(cm / 100f);
                }
                if (r.T.Count < 2) return null;
                if (!r.Full) r.Guess();
                return r;
            }

            // an older run's look and animations, from its path: facing where it went, on the ground when it isn't
            // going up or down, sprinting when fast
            private void Guess()
            {
                int n = T.Count;
                float lastYaw = 0f;
                for (int i = 0; i < n; i++)
                {
                    int a = Mathf.Max(0, i - 1), b = Mathf.Min(n - 1, i + 1);
                    float dt = Mathf.Max(0.001f, T[b] - T[a]);
                    Vector3 v = (P[b] - P[a]) / dt;
                    float flat = new Vector2(v.x, v.z).magnitude;
                    if (flat > 0.5f) lastYaw = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
                    Yaw[i] = lastYaw;
                    Flags[i] = Mathf.Abs(v.y) < 0.8f ? 2 : 0;
                    Speed[i] = flat > 8.5f ? 1f : flat > 0.5f ? 0.5f : 0f;
                    Vert[i] = 0f;
                    Crouch[i] = 0f;
                }
            }

            // the sample just before t, and how far on to the next one
            public int Find(float t, out float f)
            {
                int n = T.Count;
                f = 0f;
                if (t <= T[0]) return 0;
                if (t >= T[n - 1]) { f = 1f; return n - 2; }
                int lo = 0, hi = n - 1;
                while (hi - lo > 1) { int m = (lo + hi) / 2; if (T[m] <= t) lo = m; else hi = m; }
                f = (t - T[lo]) / Mathf.Max(0.0001f, T[hi] - T[lo]);
                return lo;
            }

            // where it was at t: a smooth curve through the samples (a straight line between them cuts the corners)
            public Vector3 At(float t)
            {
                float f;
                int i = Find(t, out f);
                int n = T.Count;
                Vector3 p0 = P[Mathf.Max(0, i - 1)], p1 = P[i], p2 = P[Mathf.Min(n - 1, i + 1)], p3 = P[Mathf.Min(n - 1, i + 2)];
                float f2 = f * f, f3 = f2 * f;
                return 0.5f * (2f * p1 + (p2 - p0) * f + (2f * p0 - 5f * p1 + 4f * p2 - p3) * f2 + (3f * p1 - p0 - 3f * p2 + p3) * f3);
            }

            public float YawAt(float t) { float f; int i = Find(t, out f); return Mathf.LerpAngle(Yaw[i], Yaw[Mathf.Min(T.Count - 1, i + 1)], f); }

            public float End { get { return T[T.Count - 1]; } }
        }

        // ---------------------------------------------------------- recording (RouteTrainer's path)

        // what goes after a sample's position: the body's facing, then the animator's own values, as the game sets them
        // for other players to see: "yaw,flags,speed,vertical,crouchMove" (flags: 1 crouch, 2 grounded, 4 slide,
        // 8 lean right, 16 lean left; the rest times 100)
        private static readonly System.Reflection.FieldInfo AnimField = HarmonyLib.AccessTools.Field(typeof(FirstPersonController), "animator");
        private static readonly System.Reflection.FieldInfo GraphicsField = HarmonyLib.AccessTools.Field(typeof(PlayerSetup), "graphics");
        private static readonly System.Reflection.FieldInfo ForMeField = HarmonyLib.AccessTools.Field(typeof(PlayerSetup), "gameObjectsToDisableForMe");

        public static void AppendState(System.Text.StringBuilder sb, FirstPersonController p)
        {
            int yaw = 0, fl = 0, sp = 0, vt = 0, cm = 0;
            try
            {
                yaw = Mathf.RoundToInt(p.transform.eulerAngles.y);
                var a = AnimField != null ? AnimField.GetValue(p) as Animator : null;
                if (a != null && a.isActiveAndEnabled && a.runtimeAnimatorController != null)
                {
                    if (Has(a, "Crouch") && a.GetBool("Crouch")) fl |= 1;
                    if (Has(a, "Grounded") && a.GetBool("Grounded")) fl |= 2;
                    if (Has(a, "Slide") && a.GetBool("Slide")) fl |= 4;
                    if (Has(a, "LeanRight") && a.GetBool("LeanRight")) fl |= 8;
                    if (Has(a, "LeanLeft") && a.GetBool("LeanLeft")) fl |= 16;
                    if (Has(a, "MovementSpeed")) sp = Mathf.RoundToInt(a.GetFloat("MovementSpeed") * 100f);
                    if (Has(a, "Vertical")) vt = Mathf.RoundToInt(a.GetFloat("Vertical") * 100f);
                    if (Has(a, "crouchMove")) cm = Mathf.RoundToInt(a.GetFloat("crouchMove") * 100f);
                }
            }
            catch (System.Exception fail) { Plugin.WarnOnce("Ghosts.AppendState", fail); }
            var ci = CultureInfo.InvariantCulture;
            sb.Append(',').Append(yaw.ToString(ci)).Append(',').Append(fl.ToString(ci)).Append(',').Append(sp.ToString(ci))
              .Append(',').Append(vt.ToString(ci)).Append(',').Append(cm.ToString(ci));
        }

        private static readonly Dictionary<int, HashSet<string>> paramsOf = new Dictionary<int, HashSet<string>>();
        private static bool Has(Animator a, string name)
        {
            HashSet<string> set;
            int id = a.GetInstanceID();
            if (!paramsOf.TryGetValue(id, out set))
            {
                set = new HashSet<string>();
                try { foreach (var pr in a.parameters) set.Add(pr.name); } catch (System.Exception fail) { Plugin.WarnOnce("Ghosts.Has", fail); }
                paramsOf[id] = set;
            }
            return set.Contains(name);
        }

        // ---------------------------------------------------------- your own, on this pc

        private static string Dir() { return Path.Combine(Paths.ConfigPath, Plugin.Guid + ".ghosts"); }
        private static string FileOf(string pool, string map, int spawn, string weapon)
        {
            string k = pool + "_" + map + "_" + spawn + "_" + weapon;
            foreach (char c in Path.GetInvalidFileNameChars()) k = k.Replace(c, '-');
            return Path.Combine(Dir(), k + ".txt");
        }

        public static void SaveMine(string pool, string map, int spawn, string weapon, int ms, string path)
        {
            try
            {
                Directory.CreateDirectory(Dir());
                File.WriteAllText(FileOf(pool, map, spawn, weapon), ms.ToString(CultureInfo.InvariantCulture) + "\n" + path);
            }
            catch (Exception e) { Plugin.Log.LogInfo("Routes: couldn't keep your ghost (" + e.Message + ")"); }
            mineRun = null;
            mineKey = null;
        }

        private static Run LoadMine(string pool, string map, int spawn, string weapon)
        {
            try
            {
                string f = FileOf(pool, map, spawn, weapon);
                if (!File.Exists(f)) return null;
                string[] parts = File.ReadAllText(f).Split(new[] { '\n' }, 2);
                int ms;
                if (parts.Length < 2 || !int.TryParse(parts[0].Trim(), out ms)) return null;
                return Run.Parse(parts[1], ms, "you");
            }
            catch { return null; }
        }

        // ---------------------------------------------------------- from strafth.com

        // the player picked on each route's leaderboard (none: no ghost)
        private static readonly Dictionary<string, ulong> picked = new Dictionary<string, ulong>();
        private static readonly Dictionary<string, Run> fetched = new Dictionary<string, Run>();
        private static readonly HashSet<string> asking = new HashSet<string>();

        public static ulong Picked(string pool, string map, int spawn, string weapon)
        {
            ulong s;
            return picked.TryGetValue(RouteBoards.Key(pool, map, spawn, weapon), out s) ? s : 0UL;
        }

        // a name clicked on the leaderboard: their ghost (the one already running, clicked again: no ghost). Their run is
        // asked for right away, so it's there for the next run (not only the one after)
        public static void Pick(string pool, string map, int spawn, string weapon, ulong steam)
        {
            string k = RouteBoards.Key(pool, map, spawn, weapon);
            bool off = Other(pool, map, spawn, weapon) == steam;
            if (off) picked.Remove(k); else picked[k] = steam;
            if (!off)
            {
                // (a run that wasn't there before is asked for again)
                string fk = k + "|" + steam;
                Run had;
                if (fetched.TryGetValue(fk, out had) && had == null) fetched.Remove(fk);
                if (steam != Net.Me || LoadMine(pool, map, spawn, weapon) == null) Fetched(pool, map, spawn, weapon, steam);
            }
            if (RouteTrainer.Map == map && RouteTrainer.Spawn == spawn && RouteTrainer.Weapon == weapon) Refresh();
        }

        // the player whose ghost runs: the one picked (you too: your best), or nobody
        public static ulong Other(string pool, string map, int spawn, string weapon)
        {
            return Picked(pool, map, spawn, weapon);
        }

        private static Run Fetched(string pool, string map, int spawn, string weapon, ulong steam)
        {
            if (steam == 0 || Plugin.I == null) return null;
            string k = RouteBoards.Key(pool, map, spawn, weapon) + "|" + steam;
            Run r;
            if (fetched.TryGetValue(k, out r)) return r;
            if (asking.Add(k))
            {
                string url = Leaderboard.Site + "/api/routes/ghost?pool=" + pool + "&map=" + Uri.EscapeDataString(map) + "&spawn=" + spawn + "&weapon=" + Uri.EscapeDataString(weapon) + "&steam=" + steam.ToString(CultureInfo.InvariantCulture);
                Plugin.I.StartCoroutine(Fetch(url, text =>
                {
                    asking.Remove(k);
                    Run got = null;
                    if (text != null)
                    {
                        string[] parts = text.Split(new[] { '\n' }, 2);
                        var head = parts[0].Split('|');
                        int ms;
                        if (parts.Length == 2 && head.Length >= 2 && int.TryParse(head[0], out ms)) got = Run.Parse(parts[1].Trim(), ms, head[1]);
                    }
                    // (kept even when there's none, so it isn't asked for every run; a new pick asks again)
                    fetched[k] = got;
                    Refresh();
                }));
            }
            return null;
        }

        private static IEnumerator Fetch(string url, Action<string> done)
        {
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = 15;
                yield return req.SendWebRequest();
                done(req.result == UnityWebRequest.Result.Success ? req.downloadHandler.text : null);
            }
        }

        // ---------------------------------------------------------- on the map

        private static Run mineRun, otherRun;
        private static bool mineShown;
        private static string mineKey;
        private static string pool, map, weapon;
        private static int spawn = -1;
        private static Body mineBody, otherBody;
        private static float height = 1.8f, radius = 0.35f;
        private static Vector3 offset = new Vector3(0f, 0.9f, 0f);
        // your player's body, as other players see it, copied once per player: the ghosts are made from it
        private static GameObject template;
        private static int templateOf;

        // a run is about to start: the ghosts for its route, at the spawn, sized like you
        public static void Ready(string pl, string mp, int sp, string wp, FirstPersonController p)
        {
            pool = pl; map = mp; spawn = sp; weapon = wp;
            try
            {
                var cc = p != null ? (p.characterController != null ? p.characterController : p.GetComponent<CharacterController>()) : null;
                if (cc != null)
                {
                    float s = Mathf.Abs(p.transform.lossyScale.y);
                    height = Mathf.Max(0.5f, cc.height * s);
                    radius = Mathf.Clamp(cc.radius * Mathf.Abs(p.transform.lossyScale.x), 0.15f, 0.6f);
                    offset = Vector3.Scale(cc.center, p.transform.lossyScale);
                }
            }
            catch (System.Exception fail) { Plugin.WarnOnce("Ghosts.Ready", fail); }
            if (p != null && (template == null || templateOf != p.GetInstanceID()))
            {
                if (template != null) UnityEngine.Object.Destroy(template);
                template = Model.Copy(p);
                templateOf = p.GetInstanceID();
                // (bodies made from an older copy are made again)
                if (mineBody != null) { mineBody.Destroy(); mineBody = null; }
                if (otherBody != null) { otherBody.Destroy(); otherBody = null; }
            }
            Refresh();
        }

        // the runs for the route, again (a new best, a pick, a download in)
        public static void Refresh()
        {
            if (map == null) return;
            string key = RouteBoards.Key(pool, map, spawn, weapon);
            if (mineKey != key) { mineKey = key; mineRun = LoadMine(pool, map, spawn, weapon); }
            ulong vs = Other(pool, map, spawn, weapon);
            bool self = vs != 0 && vs == Net.Me;
            // your own best: the one kept on this pc (it has your newest path), else strafth.com's
            Run mineAny = self ? (mineRun ?? Fetched(pool, map, spawn, weapon, Net.Me)) : null;
            if (mineAny != null && mineRun == null) mineRun = mineAny;
            // racing yourself: the raced ghost is your best, and your own ghost doesn't run twice
            Run other = self ? mineAny : vs != 0 ? Fetched(pool, map, spawn, weapon, vs) : null;
            otherRun = other;
            // one ghost at a time: the one picked (you, someone else); yours doesn't run beside it
            Run mine = null;
            mineShown = false;
            Show(ref mineBody, mine, false);
            Show(ref otherBody, other, true);
        }

        private static void Show(ref Body b, Run r, bool other)
        {
            if (r == null) { if (b != null) b.Hide(); return; }
            if (b == null || !b.Alive) b = new Body(other);
            b.Set(r, height, radius);
        }

        // every frame on the route: where the ghosts are at the run's time (0 through the countdown, at the spawn), or gone
        public static void Frame(bool on, float t)
        {
            Run mine = mineShown ? mineRun : null;
            Run other = otherRun;
            if (mineBody != null) mineBody.Place(on && mine != null ? mine : null, t, offset);
            if (otherBody != null) otherBody.Place(on && other != null ? other : null, t, offset);
        }

        public static void Clear()
        {
            if (mineBody != null) mineBody.Hide();
            if (otherBody != null) otherBody.Hide();
        }

        // ---------------------------------------------------------- the body

        // aboubi as other players see you: your player's third-person body copied, with only its meshes, bones and
        // animator kept (no scripts, no colliders, nothing networked, nothing held), drawn see-through
        private static class Model
        {
            public static GameObject Copy(FirstPersonController p)
            {
                try
                {
                    var setup = p.GetComponent<PlayerSetup>();
                    var gfx = setup != null && GraphicsField != null ? GraphicsField.GetValue(setup) as GameObject : null;
                    if (gfx == null) { Plugin.Log.LogInfo("Routes: no body to make ghosts from, they're plain"); return null; }
                    // copied under a switched-off holder, so none of its scripts wake up before they're taken off
                    var holder = new GameObject("ST_GhostTemplate");
                    holder.SetActive(false);
                    UnityEngine.Object.DontDestroyOnLoad(holder);
                    var copy = UnityEngine.Object.Instantiate(gfx, holder.transform, false);
                    Bake(gfx, copy);
                    copy.name = "body";
                    var root = p.transform;
                    copy.transform.localPosition = root.InverseTransformPoint(gfx.transform.position);
                    copy.transform.localRotation = Quaternion.Inverse(root.rotation) * gfx.transform.rotation;
                    var ls = gfx.transform.lossyScale; var rs = root.lossyScale;
                    copy.transform.localScale = new Vector3(ls.x / Mathf.Max(0.0001f, rs.x), ls.y / Mathf.Max(0.0001f, rs.y), ls.z / Mathf.Max(0.0001f, rs.z));
                    // anything in its hands goes
                    foreach (var ib in copy.GetComponentsInChildren<ItemBehaviour>(true)) if (ib != null) UnityEngine.Object.DestroyImmediate(ib.gameObject);
                    // the parts the game hides from you (the body in first person) are shown on the ghost
                    var mine = new List<string>();
                    var forMe = ForMeField != null && setup != null ? ForMeField.GetValue(setup) as GameObject[] : null;
                    if (forMe != null) foreach (var g in forMe) { string path = PathUnder(gfx.transform, g != null ? g.transform : null); if (path != null) mine.Add(path); }
                    foreach (string n in new[] { "torso", "legLeft", "legRight" })
                    {
                        var f = HarmonyLib.AccessTools.Field(typeof(FirstPersonController), n);
                        var g = f != null ? f.GetValue(p) as GameObject : null;
                        string path = PathUnder(gfx.transform, g != null ? g.transform : null);
                        if (path != null) mine.Add(path);
                    }
                    foreach (string path in mine) { var t = path.Length == 0 ? copy.transform : copy.transform.Find(path); if (t != null) t.gameObject.SetActive(true); }
                    Strip(copy);
                    int layer = VisibleLayer();
                    foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                    var anim = copy.GetComponentInChildren<Animator>(true);
                    if (anim == null || copy.GetComponentsInChildren<Renderer>(true).Length == 0) { UnityEngine.Object.Destroy(holder); return null; }
                    anim.applyRootMotion = false;
                    anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    return holder;
                }
                catch (Exception e) { Plugin.Log.LogInfo("Routes: couldn't make the ghost's body (" + e.Message + "), it's plain"); return null; }
            }

            // The skin's pictures: on the material, or set on the renderer apart from it (a property block, which a copy
            // doesn't get). Baked into copies of the materials, so the ghost has aboubi's textures and not a plain white.
            private static void Bake(GameObject from, GameObject to)
            {
                var a = from.GetComponentsInChildren<Renderer>(true);
                var b = to.GetComponentsInChildren<Renderer>(true);
                var block = new MaterialPropertyBlock();
                bool told = false;
                for (int i = 0; i < a.Length && i < b.Length; i++)
                {
                    try
                    {
                        block.Clear();
                        if (a[i].HasPropertyBlock()) a[i].GetPropertyBlock(block);
                        var mats = b[i].sharedMaterials;
                        for (int k = 0; k < mats.Length; k++)
                        {
                            if (mats[k] == null) continue;
                            var tex = Tex(mats[k], block);
                            if (!told) { told = true; Plugin.Log.LogInfo("Routes: ghost body shader " + mats[k].shader.name + ", texture " + (tex != null ? tex.name : "none")); }
                            if (tex == null) continue;
                            mats[k] = new Material(mats[k]);
                            if (mats[k].HasProperty("_MainTex")) mats[k].mainTexture = tex;
                            baked[mats[k]] = tex;
                        }
                        b[i].sharedMaterials = mats;
                    }
                    catch (System.Exception fail) { Plugin.WarnOnce("Ghosts.Bake", fail); }
                }
            }
            private static readonly Dictionary<Material, Texture> baked = new Dictionary<Material, Texture>();

            // A ghost's copy of a picture: grey and lightened toward white, so aboubi is white with his details still
            // there. Read through the graphics card (the game's own pictures can't be read directly), at most 512 px.
            private static readonly Dictionary<Texture, Texture2D> pale = new Dictionary<Texture, Texture2D>();
            private static Texture Pale(Texture src)
            {
                if (src == null) return null;
                Texture2D got;
                if (pale.TryGetValue(src, out got)) return got != null ? got : src;
                got = null;
                RenderTexture rt = null, was = RenderTexture.active;
                try
                {
                    int w = src.width, h = src.height;
                    while (w > 512 || h > 512) { w = Mathf.Max(1, w / 2); h = Mathf.Max(1, h / 2); }
                    rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    Graphics.Blit(src, rt);
                    RenderTexture.active = rt;
                    got = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "ST_GhostPale", wrapMode = src.wrapMode, filterMode = FilterMode.Bilinear };
                    got.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    var px = got.GetPixels32();
                    for (int i = 0; i < px.Length; i++)
                    {
                        var c = px[i];
                        // its brightness, lifted most of the way to white (the dark parts stay a little darker)
                        float g = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
                        byte v = (byte)Mathf.RoundToInt(Mathf.Lerp(0.62f, 1f, g) * 255f);
                        px[i] = new Color32(v, v, v, 255);
                    }
                    got.SetPixels32(px);
                    got.Apply(true, true);
                    UnityEngine.Object.DontDestroyOnLoad(got);
                }
                catch (Exception e) { Plugin.Log.LogInfo("Routes: couldn't make the ghost's picture pale (" + e.Message + ")"); got = null; }
                finally
                {
                    RenderTexture.active = was;
                    if (rt != null) RenderTexture.ReleaseTemporary(rt);
                }
                pale[src] = got;
                return got != null ? got : src;
            }

            // the main picture of a material: the usual names first, then any picture it has (the block's over the material's)
            private static Texture Tex(Material m, MaterialPropertyBlock block)
            {
                Texture t;
                if (baked.TryGetValue(m, out t) && t != null) return t;
                var names = new List<string> { "_MainTex", "_BaseMap", "_Albedo", "_AlbedoMap", "_BaseColorMap", "_Diffuse", "_Texture" };
                try { foreach (string n in m.GetTexturePropertyNames()) if (!names.Contains(n)) names.Add(n); } catch (System.Exception fail) { Plugin.WarnOnce("Ghosts.Tex", fail); }
                foreach (string n in names)
                {
                    if (n.IndexOf("Normal", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Bump", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Mask", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    try
                    {
                        if (block != null && !block.isEmpty) { t = block.GetTexture(n); if (t != null) return t; }
                        if (m.HasProperty(n)) { t = m.GetTexture(n); if (t != null) return t; }
                    }
                    catch (System.Exception fail) { Plugin.WarnOnce("Ghosts.Tex", fail); }
                }
                return null;
            }

            private static string PathUnder(Transform top, Transform t)
            {
                if (t == null) return null;
                var parts = new List<string>();
                for (var c = t; c != null; c = c.parent)
                {
                    if (c == top) { parts.Reverse(); return string.Join("/", parts.ToArray()); }
                    parts.Add(c.name);
                }
                return null;
            }

            // everything but the bones, meshes and the animator comes off (joints before bodies, bodies before the rest)
            private static void Strip(GameObject go)
            {
                foreach (var j in go.GetComponentsInChildren<Joint>(true)) UnityEngine.Object.DestroyImmediate(j);
                foreach (var c in go.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || c is Transform || c is Animator || c is SkinnedMeshRenderer || c is MeshRenderer || c is MeshFilter) continue;
                    if (c is Rigidbody || c is ParticleSystemRenderer || c is ParticleSystem) continue;
                    try { UnityEngine.Object.DestroyImmediate(c); } catch (System.Exception fail) { Plugin.WarnOnce("Ghosts.Strip", fail); }
                }
                foreach (var c in go.GetComponentsInChildren<ParticleSystemRenderer>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (var c in go.GetComponentsInChildren<ParticleSystem>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (var c in go.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(c);
                // anything that couldn't come off yet (one component another needs): once more
                foreach (var c in go.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || c is Transform || c is Animator || c is SkinnedMeshRenderer || c is MeshRenderer || c is MeshFilter) continue;
                    try { UnityEngine.Object.DestroyImmediate(c); } catch (System.Exception fail) { Plugin.WarnOnce("Ghosts.Strip", fail); }
                }
            }

            // a layer your camera draws (the game moves your own body to one it doesn't)
            private static int VisibleLayer()
            {
                var cam = Camera.main;
                int mask = cam != null ? cam.cullingMask : ~0;
                if ((mask & 1) != 0) return 0;
                for (int i = 0; i < 32; i++) if (i != 16 && (mask & (1 << i)) != 0) return i;
                return 0;
            }

            // a see-through body made from the template, its own pictures kept, tinted
            public static GameObject Make(Color tint, out Animator anim)
            {
                anim = null;
                if (template == null) return null;
                var body = UnityEngine.Object.Instantiate(template.transform.GetChild(0).gameObject);
                body.name = "body";
                anim = body.GetComponentInChildren<Animator>(true);
                Shader sh = null;
                foreach (var n in new[] { "Sprites/Default", "Unlit/Transparent", "Legacy Shaders/Particles/Alpha Blended" })
                    if ((sh = Shader.Find(n)) != null) break;
                foreach (var r in body.GetComponentsInChildren<Renderer>(true))
                {
                    var src = r.sharedMaterials;
                    var mats = new Material[src.Length];
                    for (int i = 0; i < src.Length; i++)
                    {
                        Texture tex = null;
                        if (src[i] != null) tex = Pale(Tex(src[i], null));
                        mats[i] = sh != null ? new Material(sh) { mainTexture = tex, color = tint, renderQueue = 3100 } : new Material(Duels.Shields.LineMaterial()) { color = tint, renderQueue = 3100 };
                    }
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    var sk = r as SkinnedMeshRenderer;
                    if (sk != null) sk.updateWhenOffscreen = true;
                }
                return body;
            }
        }

        // one ghost: aboubi (a plain see-through capsule if he couldn't be made), with the name and time over it
        private sealed class Body
        {
            private readonly GameObject root, capsule, model;
            private readonly Animator anim;
            private readonly TextMeshPro label;
            private readonly Color color;
            private Run run;
            private bool wasGrounded = true;
            private float lastT = -1f;
            public bool Alive { get { return root != null; } }

            public Body(bool other)
            {
                color = other ? new Color(1f, 0.82f, 0.35f, 0.32f) : new Color(1f, 1f, 1f, 0.26f);
                root = new GameObject("ST_RouteGhost");
                UnityEngine.Object.DontDestroyOnLoad(root);
                // (both white and faint; the name over it says whose it is)
                model = Model.Make(new Color(1f, 1f, 1f, 0.22f), out anim);
                if (model != null)
                {
                    model.transform.SetParent(root.transform, false);
                    var src = template.transform.GetChild(0);
                    model.transform.localPosition = src.localPosition;
                    model.transform.localRotation = src.localRotation;
                    model.transform.localScale = src.localScale;
                }
                else
                {
                    capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    var col = capsule.GetComponent<Collider>();
                    if (col != null) UnityEngine.Object.Destroy(col);
                    capsule.transform.SetParent(root.transform, false);
                    var mr = capsule.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = new Material(Duels.Shields.LineMaterial()) { color = new Color(1f, 1f, 1f, 0.12f), renderQueue = 3100 };
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
                var lg = new GameObject("name");
                lg.transform.SetParent(root.transform, false);
                label = lg.AddComponent<TextMeshPro>();
                label.alignment = TextAlignmentOptions.Center;
                label.fontSize = 2.2f;
                label.color = new Color(color.r, color.g, color.b, 0.8f);
                label.enableWordWrapping = false;
                root.SetActive(false);
            }

            public void Set(Run r, float height, float radius)
            {
                run = r;
                if (capsule != null)
                {
                    capsule.transform.localScale = new Vector3(radius * 2f, height / 2f, radius * 2f);
                    capsule.transform.localPosition = offset;
                }
                // (the capsule stands on its middle, aboubi on his feet: the root is where the player is)
                label.transform.localPosition = new Vector3(0f, height + 0.35f, 0f);
                label.text = (r.Name ?? "") + "  " + RouteTrainer.Secs(r.Ms);
                lastT = -1f;
            }

            public void Place(Run r, float t, Vector3 offset)
            {
                if (r == null || r != run) { if (root.activeSelf) root.SetActive(false); return; }
                // a moment at the end, holding the weapon where it was picked up, then gone
                if (t > r.End + 1.5f) { if (root.activeSelf) root.SetActive(false); return; }
                t = Mathf.Max(0f, t);
                root.transform.position = r.At(t);
                root.transform.rotation = Quaternion.Euler(0f, r.YawAt(t), 0f);
                // your view inside it (the first moments of a run, from the same spawn): not drawn, else it's a white fog
                var eye = Camera.main;
                if (eye != null)
                {
                    Vector3 d = eye.transform.position - root.transform.position;
                    if (new Vector2(d.x, d.z).sqrMagnitude < 0.9f * 0.9f && d.y > -0.3f && d.y < 2.3f) { if (root.activeSelf) root.SetActive(false); return; }
                }
                if (!root.activeSelf) { root.SetActive(true); wasGrounded = true; }
                Animate(r, t);
                var cam = Camera.main;
                if (cam != null) label.transform.rotation = Quaternion.LookRotation(label.transform.position - cam.transform.position);
            }

            // the animator gets what the player's own got at that moment (a jump: when it leaves the ground going up)
            private void Animate(Run r, float t)
            {
                if (anim == null) return;
                float f;
                int i = r.Find(t, out f);
                int k = f < 0.5f ? i : Mathf.Min(r.T.Count - 1, i + 1);
                int fl = r.Flags[k];
                bool grounded = (fl & 2) != 0;
                bool done = t >= r.End;
                try
                {
                    if (Has(anim, "Crouch")) anim.SetBool("Crouch", (fl & 1) != 0);
                    if (Has(anim, "Grounded")) anim.SetBool("Grounded", grounded || done);
                    if (Has(anim, "Slide")) anim.SetBool("Slide", (fl & 4) != 0 && !done);
                    if (Has(anim, "LeanRight")) anim.SetBool("LeanRight", (fl & 8) != 0);
                    if (Has(anim, "LeanLeft")) anim.SetBool("LeanLeft", (fl & 16) != 0);
                    if (Has(anim, "MovementSpeed")) anim.SetFloat("MovementSpeed", done ? 0f : Mathf.Lerp(r.Speed[i], r.Speed[Mathf.Min(r.T.Count - 1, i + 1)], f));
                    if (Has(anim, "Vertical")) anim.SetFloat("Vertical", Mathf.Lerp(r.Vert[i], r.Vert[Mathf.Min(r.T.Count - 1, i + 1)], f));
                    if (Has(anim, "crouchMove")) anim.SetFloat("crouchMove", done ? 0f : r.Crouch[k]);
                    if (wasGrounded && !grounded && lastT >= 0f && t > lastT)
                    {
                        Vector3 a = r.At(Mathf.Max(0f, t - 0.05f)), b = r.At(t);
                        if ((b.y - a.y) / 0.05f > 1.5f && Has(anim, "Jump")) anim.SetTrigger("Jump");
                    }
                }
                catch (System.Exception fail) { Plugin.WarnOnce("Ghosts.Animate", fail); }
                wasGrounded = grounded;
                lastT = t;
            }

            public void Hide() { if (root != null && root.activeSelf) root.SetActive(false); }
            public void Destroy() { if (root != null) UnityEngine.Object.Destroy(root); }
        }
    }
}
