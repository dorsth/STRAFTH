// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Text;
using Steamworks;

namespace Strafth
{
    // Everyone's own Steam name, never the nickname you gave them. Steam hands the game a friend's nickname when you
    // set one, and as host your nicknames then went into the kill feed and other lines everyone sees. So every player
    // with STRAFTH tells the others their own Steam name (with the "hey" every STRAFTH player answers), and for a player
    // you nicknamed that's the name used everywhere: STRAFTH's hud, scoreboards and kill feed, and the game's own name
    // for them (lobby list, tab, game's kill feed). Only for nicknamed players, so a made-up name can't stand in for a
    // real one. Players without STRAFTH keep the name Steam gives.
    internal static class RealNames
    {
        private static readonly Dictionary<ulong, string> told = new Dictionary<ulong, string>();

        // your own Steam name, as a message field ('|' splits fields, so it goes as base64)
        public static string MineField()
        {
            try { return Convert.ToBase64String(Encoding.UTF8.GetBytes(SteamFriends.GetPersonaName() ?? "")); }
            catch { return ""; }
        }

        public static void Told(ulong id, string field)
        {
            if (id == 0 || string.IsNullOrEmpty(field)) return;
            string name;
            try { name = Encoding.UTF8.GetString(Convert.FromBase64String(field)); }
            catch { return; }
            name = Clean(name);
            if (name.Length == 0) return;
            told[id] = name;
            FixGameName(id);
        }

        public static bool TryGet(ulong id, out string name)
        {
            if (id != 0 && id == Net.Me)
            {
                try { name = Clean(SteamFriends.GetPersonaName() ?? ""); if (name.Length > 0) return true; } catch (System.Exception fail) { Plugin.WarnOnce("RealNames.TryGet", fail); }
            }
            // only in place of a nickname: anyone else shows as Steam names them, so nobody can pass as someone else
            name = null;
            return Nicknamed(id) && told.TryGetValue(id, out name);
        }

        // you gave this player a nickname on Steam (asked again every few seconds: names are drawn every frame)
        private static readonly Dictionary<ulong, KeyValuePair<bool, float>> nicknamed = new Dictionary<ulong, KeyValuePair<bool, float>>();

        private static bool Nicknamed(ulong id)
        {
            KeyValuePair<bool, float> known;
            if (nicknamed.TryGetValue(id, out known) && UnityEngine.Time.unscaledTime < known.Value) return known.Key;
            bool has;
            try { has = !string.IsNullOrEmpty(SteamFriends.GetPlayerNickname(new CSteamID(id))); }
            catch { has = false; }
            nicknamed[id] = new KeyValuePair<bool, float>(has, UnityEngine.Time.unscaledTime + 5f);
            return has;
        }

        // no rich text tags from a name, and not overly long
        private static string Clean(string name)
        {
            name = (name ?? "").Replace("<", "").Replace(">", "").Trim();
            return name.Length > 32 ? name.Substring(0, 32) : name;
        }

        // The game's own name for this player: what Steam gave (the nickname, if you set one) swapped for their name.
        public static void FixGameName(ulong id)
        {
            string name;
            if (!told.TryGetValue(id, out name) || !Nicknamed(id)) return;
            try
            {
                if (ClientInstance.playerInstances == null) return;
                string steam = SteamFriends.GetFriendPersonaName(new CSteamID(id)) ?? "";
                if (steam.Length == 0 || steam == name) return;
                foreach (var c in ClientInstance.playerInstances.Values)
                {
                    if (c == null || c.PlayerSteamID != id || string.IsNullOrEmpty(c.PlayerName) || !c.PlayerName.Contains(steam)) continue;
                    c.PlayerName = c.PlayerName.Replace(steam, name);
                    c.gameObject.name = c.PlayerName;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Name: " + e.Message); }
        }

        // the game works out a player's name when they join and when they change their name's colors: fixed again after
        public static void Patch()
        {
            foreach (var m in Patcher.Find((t, m) => t == typeof(ClientInstance) &&
                (m.Name.StartsWith("RpcLogic___AddNewPlayer_", StringComparison.Ordinal) || m.Name.StartsWith("RpcLogic___UpdateNameGradientClient_", StringComparison.Ordinal))))
                Patcher.Patch(m, typeof(RealNames), null, nameof(NamedPostfix));
        }

        private static void NamedPostfix(ClientInstance __instance)
        {
            if (__instance != null) FixGameName(__instance.PlayerSteamID);
        }
    }
}
