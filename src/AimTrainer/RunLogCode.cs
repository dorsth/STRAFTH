// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace Strafth.AimTrainer
{
    // What else is in the game while a run is played, for the run's log (strafth.com, nothing of it on the site):
    //
    // - hooks: every mod that changes the game's aiming or shooting code through Harmony, with the code it changes
    //   (the player's look and movement, the guns' firing, the camera, raycasts, mouse input). An aim assist made as
    //   a BepInEx mod shows up here by its id, whatever its file is called. STRAFTH's own hooks are left out.
    // - code: every piece of code loaded into the game that isn't the game's, Unity's, .NET's or BepInEx's own: its
    //   name, version, a fingerprint of its file and where it was loaded from (the plugins folder, somewhere else, or
    //   no file at all). Code put into the game from outside BepInEx shows up here. No full paths, nothing else from
    //   the computer.
    //
    // - outside: for each piece of code from outside BepInEx (no file, or from somewhere else), what's in it: its
    //   classes (a file name can be made up, the names inside usually aren't), which of its scripts are running in
    //   the game and how many of each, and what of it Unity calls every frame. Looked up only when there's such code.
    //
    // Listed again for every run (cheap); each file's fingerprint is worked out once per game, in the background.
    internal static class RunLogCode
    {
        private static readonly string[] AimTypes = { "FirstPersonController", "Weapon", "Gun", "Shotgun", "Minigun", "ChargeGun", "BeamGun",
            "LargeRaycastGun", "Crosshair", "Camera", "Physics", "Input", "Transform", "PlayerPickup", "Settings" };
        private const int MaxHooks = 60,MaxCode = 60;

        // every loaded BepInEx plugin as "guid@version", for the logs of a run and of a route
        public static void AppendMods(StringBuilder sb, Action<StringBuilder, string> str)
        {
            bool first = true;
            try
            {
                foreach (var kv in BepInEx.Bootstrap.Chainloader.PluginInfos)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    str(sb, kv.Key + "@" + (kv.Value != null && kv.Value.Metadata != null ? kv.Value.Metadata.Version.ToString() : "?"));
                }
            }
            catch (Exception fail) { Plugin.WarnOnce("RunLogCode.AppendMods", fail); }
        }

        public static void AppendHooks(StringBuilder sb, Action<StringBuilder, string> str)
        {
            sb.Append(",\"hooks\":[");
            int n = 0;
            try
            {
                foreach (MethodBase m in Harmony.GetAllPatchedMethods())
                {
                    if (n >= MaxHooks) break;
                    Type t = m != null ? m.DeclaringType : null;
                    if (t == null || !IsAimType(t)) continue;
                    Patches info = Harmony.GetPatchInfo(m);
                    if (info == null) continue;
                    var owners = new SortedSet<string>(StringComparer.Ordinal);
                    Add(owners, info.Prefixes); Add(owners, info.Postfixes); Add(owners, info.Transpilers); Add(owners, info.Finalizers);
                    owners.Remove(Plugin.Guid);
                    if (owners.Count == 0) continue;
                    if (n++ > 0) sb.Append(',');
                    str(sb, t.Name + "." + m.Name + ":" + string.Join("|", owners));
                }
            }
            catch (Exception e) { if (n++ > 0) sb.Append(','); str(sb, "?" + e.GetType().Name); }
            sb.Append(']');
        }

        private static bool IsAimType(Type t)
        {
            for (Type x = t; x != null && x != typeof(object); x = x.BaseType)
                if (Array.IndexOf(AimTypes, x.Name) >= 0) return true;
            return false;
        }

        private static void Add(SortedSet<string> owners, IEnumerable<Patch> patches)
        {
            if (patches == null) return;
            foreach (Patch p in patches) if (p != null && !string.IsNullOrEmpty(p.owner)) owners.Add(p.owner);
        }

        // ---------------------------------------------------------- code

        // a file's fingerprint is worked out once per game, in the background when the game starts (Warm), so the
        // end of the first run doesn't read every mod file at once
        private static readonly Dictionary<string, string> prints = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static bool warmed;

        public static void Warm()
        {
            if (warmed) return;
            warmed = true;
            var paths = new List<string>();
            try
            {
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try { if (!a.IsDynamic && !string.IsNullOrEmpty(a.Location)) paths.Add(a.Location); } catch (System.Exception fail) { Plugin.WarnOnce("RunLogCode.Warm", fail); }
                }
            }
            catch { return; }
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                foreach (string path in paths)
                {
                    lock (prints) { if (prints.ContainsKey(path)) continue; }
                    string h = Hash(path);
                    lock (prints) { if (!prints.ContainsKey(path)) prints[path] = h; }
                }
            });
        }

        public static void AppendCode(StringBuilder sb, Action<StringBuilder, string> str)
        {
            sb.Append(",\"code\":[");
            int start = sb.Length;
            try { Code(sb, str); }
            catch (Exception e) { if (sb.Length > start) sb.Append(','); str(sb, "?" + e.GetType().Name); }
            sb.Append(']');
        }

        private static void Code(StringBuilder sb, Action<StringBuilder, string> str)
        {
            string managed = Norm(Paths.ManagedPath), core = Norm(Paths.BepInExAssemblyDirectory), plugins = Norm(Paths.PluginPath),
                patchers = Norm(Paths.PatcherPluginPath), game = Norm(Paths.GameRootPath);
            int n = 0, dynamicCount = 0;
            var lines = new List<string>();
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name;
                try { name = a.GetName().Name; } catch { continue; }
                if (name == null) continue;
                bool isDynamic = false;
                string loc = "";
                try { isDynamic = a.IsDynamic; if (!isDynamic) loc = a.Location ?? ""; } catch (System.Exception fail) { Plugin.WarnOnce("RunLogCode.Code", fail); }
                // Harmony and MonoMod make code on the fly for every hook: that's expected, only counted
                if (isDynamic || name.StartsWith("DMD", StringComparison.Ordinal) || name.StartsWith("HarmonySharedState", StringComparison.Ordinal)
                    || name.StartsWith("MonoMod.", StringComparison.Ordinal) && loc.Length == 0)
                {
                    dynamicCount++;
                    continue;
                }
                string l = Norm(loc);
                string where;
                if (l.Length == 0) where = "nofile";
                else if (l.StartsWith(managed, StringComparison.OrdinalIgnoreCase) || l.StartsWith(core, StringComparison.OrdinalIgnoreCase)) continue;
                else if (l.StartsWith(plugins, StringComparison.OrdinalIgnoreCase)) where = "plugins/" + l.Substring(plugins.Length).TrimStart('/');
                else if (l.StartsWith(patchers, StringComparison.OrdinalIgnoreCase)) where = "patchers/" + l.Substring(patchers.Length).TrimStart('/');
                else if (l.StartsWith(game, StringComparison.OrdinalIgnoreCase)) where = "game/" + l.Substring(game.Length).TrimStart('/');
                else if (IsSystem(name)) continue;
                else where = "elsewhere/" + Path.GetFileName(l);
                string ver = "?";
                try { ver = a.GetName().Version.ToString(); } catch (System.Exception fail) { Plugin.WarnOnce("RunLogCode.Code", fail); }
                lines.Add(name + "@" + ver + " " + where + " " + Fingerprint(loc));
            }
            lines.Sort(StringComparer.Ordinal);
            foreach (string line in lines)
            {
                if (n >= MaxCode) break;
                if (n++ > 0) sb.Append(',');
                str(sb, line);
            }
            if (n > 0) sb.Append(',');
            str(sb, "made on the fly: " + dynamicCount);
        }

        // ---------------------------------------------------------- what's in code from outside BepInEx

        public static void AppendOutside(StringBuilder sb, Action<StringBuilder, string> str)
        {
            sb.Append(",\"outside\":[");
            try { Outside(sb, str); }
            catch (Exception e) { str(sb, "?" + e.GetType().Name); }
            sb.Append(']');
        }

        private sealed class Found
        {
            public string Name, From;
            public int Classes;
            public readonly List<string> Names = new List<string>(), Frame = new List<string>();
            public readonly Dictionary<string, int> Running = new Dictionary<string, int>();
        }

        private static void Outside(StringBuilder sb, Action<StringBuilder, string> str)
        {
            string managed = Norm(Paths.ManagedPath), core = Norm(Paths.BepInExAssemblyDirectory), plugins = Norm(Paths.PluginPath),
                patchers = Norm(Paths.PatcherPluginPath);
            var found = new Dictionary<Assembly, Found>();
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (found.Count >= 10) break;
                string name;
                try { name = a.GetName().Name; } catch { continue; }
                if (name == null) continue;
                bool isDynamic = false;
                string loc = "";
                try { isDynamic = a.IsDynamic; if (!isDynamic) loc = a.Location ?? ""; } catch (System.Exception fail) { Plugin.WarnOnce("RunLogCode.Outside", fail); }
                if (isDynamic || name.StartsWith("DMD", StringComparison.Ordinal) || name.StartsWith("HarmonySharedState", StringComparison.Ordinal)
                    || name.StartsWith("HarmonyDTFAssembly", StringComparison.Ordinal) || name.StartsWith("MonoMod.", StringComparison.Ordinal) && loc.Length == 0) continue;
                string l = Norm(loc), where;
                if (l.Length == 0) where = "nofile";
                else if (l.StartsWith(managed, StringComparison.OrdinalIgnoreCase) || l.StartsWith(core, StringComparison.OrdinalIgnoreCase)
                    || l.StartsWith(plugins, StringComparison.OrdinalIgnoreCase) || l.StartsWith(patchers, StringComparison.OrdinalIgnoreCase) || IsSystem(name)) continue;
                else where = "elsewhere/" + Path.GetFileName(l);
                var f = new Found { Name = name, From = where };
                Type[] types;
                try { types = a.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                catch { types = new Type[0]; }
                foreach (Type t in types)
                {
                    if (t == null || t.Name.IndexOf('<') >= 0) continue;
                    f.Classes++;
                    if (f.Names.Count < 60) f.Names.Add(t.FullName);
                }
                found[a] = f;
            }
            if (found.Count == 0) return;

            // its scripts that are on something in the game, hidden ones too
            foreach (MonoBehaviour b in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
            {
                if (b == null) continue;
                Type t = b.GetType();
                if (!found.TryGetValue(t.Assembly, out Found f)) continue;
                f.Running.TryGetValue(t.FullName, out int n);
                f.Running[t.FullName] = n + 1;
            }
            // what of it Unity calls every frame without a script: the frame loop and the camera's callbacks
            void Called(Delegate d, string by)
            {
                if (d == null) return;
                foreach (Delegate one in d.GetInvocationList())
                {
                    MethodInfo m = one.Method;
                    if (m == null || m.DeclaringType == null || !found.TryGetValue(m.DeclaringType.Assembly, out Found f)) continue;
                    if (f.Frame.Count < 20) f.Frame.Add(by + ": " + m.DeclaringType.FullName + "." + m.Name);
                }
            }
            void Walk(UnityEngine.LowLevel.PlayerLoopSystem s, string path)
            {
                string here = path.Length == 0 ? (s.type != null ? s.type.Name : "") : path + "/" + (s.type != null ? s.type.Name : "?");
                Called(s.updateDelegate, "frame loop " + here);
                if (s.subSystemList != null) foreach (var c in s.subSystemList) Walk(c, here);
            }
            try { Walk(UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop(), ""); } catch (System.Exception fail) { Plugin.WarnOnce("RunLogCode.Outside", fail); }
            try { Called(Camera.onPreCull, "camera before culling"); Called(Camera.onPreRender, "camera before drawing"); Called(Camera.onPostRender, "camera after drawing"); } catch (System.Exception fail) { Plugin.WarnOnce("RunLogCode.Outside", fail); }

            bool first = true;
            foreach (Found f in found.Values)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append("{\"name\":"); str(sb, f.Name);
                sb.Append(",\"from\":"); str(sb, f.From);
                sb.Append(",\"classes\":").Append(f.Classes);
                sb.Append(",\"names\":["); List(sb, str, f.Names);
                sb.Append("],\"running\":[");
                var running = new List<string>();
                foreach (var kv in f.Running) running.Add(kv.Key + " x" + kv.Value);
                List(sb, str, running);
                sb.Append("],\"frame\":["); List(sb, str, f.Frame);
                sb.Append("]}");
            }
        }

        private static void List(StringBuilder sb, Action<StringBuilder, string> str, List<string> items)
        {
            for (int i = 0; i < items.Count; i++) { if (i > 0) sb.Append(','); str(sb, items[i]); }
        }

        private static bool IsSystem(string name)
        {
            return name == "mscorlib" || name == "netstandard" || name.StartsWith("System", StringComparison.Ordinal) || name.StartsWith("Mono.", StringComparison.Ordinal)
                || name.StartsWith("Microsoft.", StringComparison.Ordinal);
        }

        private static string Fingerprint(string path)
        {
            string known;
            if (string.IsNullOrEmpty(path)) return "-";
            lock (prints) { if (prints.TryGetValue(path, out known)) return known; }
            known = Hash(path);
            lock (prints) { prints[path] = known; }
            return known;
        }

        private static string Hash(string path)
        {
            try
            {
                if (!File.Exists(path)) return "-";
                using (var h = SHA256.Create())
                using (var f = File.OpenRead(path))
                {
                    byte[] d = h.ComputeHash(f);
                    var sb = new StringBuilder(16);
                    for (int i = 0; i < 8; i++) sb.Append(d[i].ToString("x2"));
                    return sb.ToString();
                }
            }
            catch { return "-"; }
        }

        private static string Norm(string p) { return string.IsNullOrEmpty(p) ? "" : p.Replace('\\', '/').TrimEnd('/'); }
    }
}
