// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;

namespace Strafth
{
    // Who in your game runs STRAFTH, going by the game's own mod lists. The game already tells everyone which mods each
    // player runs when they join (the "Player X has the following mods" line in the log). As host you are there when
    // every other player's list comes in, so the host only asks players with STRAFTH on their list whether they have it
    // (see DuelSession.Hello), and sends nobody else anything.
    //
    // Why: the first message to a player makes Steam open a message session with them, and while that is set up the
    // game stands still for about 0.4 seconds (measured as host in public lobbies: the frozen frame right after someone
    // joined). In a full lobby the game's own network code also threw those sessions out again, every time STRAFTH asked.
    internal static class ModLists
    {
        private static readonly HashSet<ulong> strafth = new HashSet<ulong>();

        // false when the game's list could not be hooked (a game update moved it): the host then asks everyone, as before
        public static bool Works { get; private set; }

        public static void Patch()
        {
            try
            {
                var post = new HarmonyLib.HarmonyMethod(HarmonyLib.AccessTools.Method(typeof(ModLists), nameof(ListPostfix)));
                foreach (var m in Patcher.Find((t, m) => t == typeof(ClientInstance) && m.Name.StartsWith("RpcLogic___ReceiveModsFromServer", StringComparison.Ordinal) && Patcher.Takes(m, typeof(string[]))))
                {
                    Plugin.Harmony.Patch(m, null, post);
                    Works = true;
                }
            }
            catch (Exception e) { Works = false; Plugin.Log.LogWarning("Mod lists: " + e.Message); }
            if (!Works) Plugin.Log.LogInfo("The game's mod lists were not found, so as host STRAFTH asks every player whether they have it.");
        }

        public static bool HasStrafth(ulong id) { return strafth.Contains(id); }

        public static void Forget(Predicate<ulong> gone) { strafth.RemoveWhere(gone); }

        // a player's list, as it arrives
        private static void ListPostfix(ClientInstance __instance, string[] modNames)
        {
            try
            {
                ulong id = __instance != null ? __instance.PlayerSteamID : 0UL;
                if (id == 0UL) return;
                bool has = false;
                if (modNames != null)
                    foreach (string m in modNames)
                        if (string.Equals(m, Plugin.Name, StringComparison.OrdinalIgnoreCase)) { has = true; break; }
                if (has) strafth.Add(id); else strafth.Remove(id);
            }
            catch (System.Exception fail) { Plugin.WarnOnce("ModLists.ListPostfix", fail); }
        }
    }
}
