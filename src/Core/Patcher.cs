// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Strafth
{
    // Small wrapper over Harmony: a missing method or a failed patch is logged and skipped, never fatal.
    // Prefix and postfix names refer to static methods on the given class.
    internal static class Patcher
    {
        public static void Pre(Type target, string method, Type host, string prefix, string postfix = null)
        {
            var m = AccessTools.Method(target, method);
            if (m == null) { Plugin.Log.LogWarning("Missing " + target.Name + "." + method + ", skipped that patch."); return; }
            Patch(m, host, prefix, postfix);
        }

        public static void Post(Type target, string method, Type host, string postfix) { Pre(target, method, host, null, postfix); }

        public static void Patch(MethodBase m, Type host, string prefix, string postfix, int priority = -1)
        {
            try
            {
                HarmonyMethod pre = null, post = null;
                if (prefix != null)
                {
                    pre = new HarmonyMethod(AccessTools.Method(host, prefix));
                    if (priority >= 0) pre.priority = priority;
                }
                if (postfix != null) post = new HarmonyMethod(AccessTools.Method(host, postfix));
                Plugin.Harmony.Patch(m, pre, post);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Patch failed on " + m.DeclaringType?.Name + "." + m.Name + ": " + e.Message); }
        }

        // A transpiler; a method that isn't there is left alone without a word, as these two patches always did.
        public static void Transpile(Type target, string method, Type host, string transpiler, string what)
        {
            var m = AccessTools.Method(target, method);
            if (m == null) return;
            try { Plugin.Harmony.Patch(m, null, null, new HarmonyMethod(AccessTools.Method(host, transpiler))); }
            catch (Exception e) { Plugin.Log.LogWarning(what + " patch failed: " + e.Message); }
        }

        // Every method declared on the game's types that matches, for the network methods the game's build tools
        // generate with a number on the end (RpcLogic___KillServer_1722911636) and repeat on every gun class.
        public static IEnumerable<MethodInfo> Find(Func<Type, MethodInfo, bool> match)
        {
            foreach (var m in GameMethods) if (match(m.DeclaringType, m)) yield return m;
        }

        // the same patch on every game method that matches
        public static void All(Func<Type, MethodInfo, bool> match, Type host, string prefix, string postfix = null, int priority = -1)
        {
            foreach (var m in Find(match)) Patch(m, host, prefix, postfix, priority);
        }

        // every method declared on the game's types, gathered once
        private static List<MethodInfo> gameMethods;

        private static List<MethodInfo> GameMethods
        {
            get
            {
                if (gameMethods != null) return gameMethods;
                gameMethods = new List<MethodInfo>();
                foreach (var t in typeof(Weapon).Assembly.GetTypes())
                {
                    try { gameMethods.AddRange(t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)); }
                    catch (System.Exception fail) { Plugin.WarnOnce("Patcher.Find", fail); }
                }
                return gameMethods;
            }
        }

        // Patching is done, the method list isn't needed anymore.
        public static void Done() { gameMethods = null; }

        public static bool Takes(MethodInfo m, params Type[] types)
        {
            var ps = m.GetParameters();
            if (ps.Length < types.Length) return false;
            for (int i = 0; i < types.Length; i++) if (ps[i].ParameterType != types[i]) return false;
            return true;
        }
    }
}
