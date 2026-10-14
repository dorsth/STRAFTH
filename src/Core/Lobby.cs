// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Bootstrap;
using FishNet;
using HarmonyLib;
using TMPro;
using UnityEngine;
using FishySteamworks;

namespace Strafth
{
    // Lobbies for up to 8 players. The game's max players dropdown stops at 4 and a few of its screens have room for
    // 4, so: the dropdown goes to 8, the network transport lets them in, and the screens that would break with more
    // than 4 (lobby previews, the player list slots, the end of round screen, the round points) skip or stack what
    // doesn't fit. Only the host needs it to host 8, everyone needs it for the screens to hold.
    // If More Strafts Players is installed it already does this, and this stays out of its way.
    internal static class Lobby
    {
        public const int MaxPlayers = 8;
        private const string OtherMod = "com.nitrogenia.morestrafts";
        private static readonly Type T = typeof(Lobby);

        public static void Apply()
        {
            Patcher.Post(typeof(SteamLobby), "Start", T, "RoomPostfix");
            Patcher.Post(typeof(global::FishySteamworks.FishySteamworks), "StartConnection", T, "ServerStartPostfix");
            if (Chainloader.PluginInfos.ContainsKey("com.nitrogenia.morestrafts"))
            {
                Plugin.Log.LogInfo("More Strafts Players is installed, it handles the lobby size.");
                return;
            }
            LobbyGrid.Apply();
            Patcher.Post(typeof(SteamLobby), "Start", T, "LobbyStartPostfix");
            Patcher.Pre(typeof(SteamLobby), "OnLobbyCreated", T, "LobbyCreatedPrefix");
            foreach (MethodInfo item in Patcher.Find((Type t, MethodInfo m) => t == typeof(ClientInstance) && m.Name.StartsWith("RpcLogic___UpdateOnClients", StringComparison.Ordinal)))
            {
                Patcher.Patch(item, T, "UpdateOnClientsPrefix", null);
            }
            foreach (MethodInfo item2 in Patcher.Find((Type t, MethodInfo m) => t == typeof(ClientInstance) && (m.Name.StartsWith("RpcLogic___RunIntoLobby", StringComparison.Ordinal) || m.Name.StartsWith("RpcLogic___MenuAnimationObservers", StringComparison.Ordinal) || m.Name.StartsWith("RpcLogic___DressAboubiObservers", StringComparison.Ordinal))))
            {
                Patcher.Patch(item2, T, "PreviewPrefix", null);
            }
            Patcher.Pre(typeof(PlayerListItem), "Update", T, "ListItemPrefix");
            Patcher.Post(typeof(PlayerListItem), "Start", T, "ListItemStartPostfix");
            MethodInfo methodInfo = AccessTools.Method(typeof(MatchPoitnsHUD), "UpdateVisuals", new Type[2]
            {
                typeof(int),
                typeof(Dictionary<int, int>)
            });
            if (methodInfo != null)
            {
                Patcher.Patch(methodInfo, T, "PointsPrefix", null);
            }
            MethodInfo methodInfo2 = AccessTools.Method(typeof(RoundManager), "NextRoundCall");
            if (!(methodInfo2 != null))
            {
                return;
            }
            try
            {
                Plugin.Harmony.Patch(methodInfo2, null, null, new HarmonyMethod(AccessTools.Method(T, "RoundArraysTranspiler")));
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("End of round screen patch failed: " + ex.Message);
            }
        }

        // ---------------------------------------------------------- the dropdown and the transport

        private static void Expand(TMP_Dropdown d)
        {
            if (d == null || d.options.Count >= MaxPlayers - 1) return;
            int v = d.value;
            d.options.Clear();
            for (int i = 2; i <= MaxPlayers; i++) d.options.Add(new TMP_Dropdown.OptionData(i + " Players"));
            d.value = Mathf.Clamp(v, 0, MaxPlayers - 2);
            d.RefreshShownValue();
        }

        private static void LobbyStartPostfix(SteamLobby __instance)
        {
            try { Expand(__instance.MaxPlayersDropdown); }
            catch (Exception e) { Plugin.Log.LogWarning("Lobby size dropdown: " + e.Message); }
        }

        private static void LobbyCreatedPrefix(SteamLobby __instance)
        {
            try
            {
                Expand(__instance.MaxPlayersDropdown);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Lobby size dropdown: " + ex.Message);
            }
        }

        private static void UpdateOnClientsPrefix(ref int __0) { __0 = Mathf.Clamp(__0, 2, MaxPlayers); }

        // ---------------------------------------------------------- screens with room for 4

        // The lobby has 4 little 3D players: LobbyGrid makes more, until then players 5 to 8 skip theirs.
        private static bool PreviewPrefix(MethodBase __originalMethod, object[] __args)
        {
            int id = -1;
            var ps = __originalMethod.GetParameters();
            for (int i = ps.Length - 1; i >= 0; i--) if (ps[i].ParameterType == typeof(int) && ps[i].Name == "id") { id = (int)__args[i]; break; }
            if (id < 0) return true;
            var lc = LobbyController.Instance;
            if (lc != null && lc.previews != null && id >= lc.previews.Length) LobbyGrid.Ensure(lc);
            return lc != null && lc.previews != null && id < lc.previews.Length && lc.previews[id] != null;
        }

        private static readonly AccessTools.FieldRef<PlayerListItem, LobbyController> ItemLobby = AccessTools.FieldRefAccess<PlayerListItem, LobbyController>("lobbyController");
        private static readonly AccessTools.FieldRef<PlayerListItem, TMP_Dropdown> ItemTeams = AccessTools.FieldRefAccess<PlayerListItem, TMP_Dropdown>("teamIdDropdown");

        // The player list has a slot for players 2 to 4. The ones after that stack under the last slot.
        private static bool ListItemPrefix(PlayerListItem __instance)
        {
            try { if (LobbyGrid.Place(__instance)) return false; } catch { }
            if (__instance.PlayerIdNumber < 4) return true;
            try
            {
                var lc = ItemLobby(__instance);
                if (lc == null) return true;
                bool tab = __instance.transform.parent != null && __instance.transform.parent.gameObject.name == "-- TAB SCREEN --";
                var slots = tab ? lc.tabclientPosition : lc.clientPosition;
                if (slots == null || slots.Length == 0 || __instance.PlayerIdNumber - 1 < slots.Length) return true;
                // the rest of Update is the same for every row, run it with the row parked in the last slot first
                var last = slots[slots.Length - 1].position;
                int over = __instance.PlayerIdNumber - slots.Length;
                float step = slots.Length > 1 ? Mathf.Abs(slots[slots.Length - 1].position.y - slots[slots.Length - 2].position.y) : 0.5f;
                if (step < 0.01f) step = 0.5f;
                __instance.transform.position = new Vector3(last.x, last.y - over * step, last.z);
                var gm = GameManager.Instance;
                var dd = ItemTeams(__instance);
                if (gm != null && dd != null) dd.gameObject.SetActive(gm.sync___get_value_playingTeams());
                return false;
            }
            catch { return true; }
        }

        // Team picks for up to 8 teams.
        private static void ListItemStartPostfix(PlayerListItem __instance)
        {
            try
            {
                var sl = SteamLobby.Instance;
                if (sl == null || sl.maxPlayers <= 4) return;
                var dd = ItemTeams(__instance);
                if (dd == null || dd.options.Count >= sl.maxPlayers) return;
                var names = new List<string>();
                for (int i = 1; i <= sl.maxPlayers; i++) names.Add("Team " + i);
                dd.ClearOptions();
                dd.AddOptions(names);
                if (ScoreManager.Instance != null) dd.SetValueWithoutNotify(ScoreManager.Instance.GetTeamId(__instance.PlayerIdNumber));
            }
            catch (Exception e) { Plugin.Log.LogWarning("Team dropdown: " + e.Message); }
        }

        private static readonly AccessTools.FieldRef<MatchPoitnsHUD, MeshRenderer[]> SecondaryPoints = AccessTools.FieldRefAccess<MatchPoitnsHUD, MeshRenderer[]>("secondaryPointObjects");
        private static readonly AccessTools.FieldRef<MatchPoitnsHUD, Material[]> ActiveMaterials = AccessTools.FieldRefAccess<MatchPoitnsHUD, Material[]>("activeMaterials");
        private static MethodInfo pointsOne;

        // The round points show 4 teams: with more, only the first 4 are drawn instead of the screen erroring.
        private static bool PointsPrefix(MatchPoitnsHUD __instance, int winnerTeamId, Dictionary<int, int> roundScores)
        {
            try
            {
                var sm = ScoreManager.Instance;
                if (sm == null || ClientInstance.playerInstances.Count <= 1) return true;
                var secondary = SecondaryPoints(__instance);
                var active = ActiveMaterials(__instance);
                int teams = sm.TeamIdToPlayerIds.Keys.Count(k => sm.TeamIdToPlayerIds[k].Any(p => ClientInstance.playerInstances.ContainsKey(p)));
                int room = 2 + (secondary != null ? secondary.Length : 0);
                if (active != null) room = Mathf.Min(room, active.Length);
                if (teams <= room && sm.TeamIdToPlayerIds.Count <= room) return true;
                if (secondary != null) for (int i = 0; i < secondary.Length; i++) secondary[i].gameObject.SetActive(i < teams - 2);
                if (pointsOne == null) pointsOne = AccessTools.Method(typeof(MatchPoitnsHUD), "UpdateVisuals", new[] { typeof(int), typeof(int), typeof(bool), typeof(Material[]) });
                var mesh = AccessTools.Field(typeof(MatchPoitnsHUD), "primaryPointMesh").GetValue(__instance) as MeshRenderer;
                if (mesh == null || pointsOne == null) return false;
                var mats = mesh.materials;
                var keys = sm.TeamIdToPlayerIds.Keys.ToArray();
                for (int k = 0; k < keys.Length && k < room; k++)
                {
                    int score;
                    roundScores.TryGetValue(keys[k], out score);
                    pointsOne.Invoke(__instance, new object[] { k, score, keys[k] == winnerTeamId, mats });
                }
                mesh.materials = mats;
                return false;
            }
            catch { return true; }
        }

        // The end of round screen keeps names and scores in arrays of 4, indexed by player id: made 8 long.
        private static IEnumerable<CodeInstruction> RoundArraysTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = new List<CodeInstruction>(instructions);
            for (int i = 0; i + 1 < list.Count; i++)
            {
                if (list[i].opcode != OpCodes.Ldc_I4_4 || list[i + 1].opcode != OpCodes.Newarr) continue;
                var type = list[i + 1].operand as Type;
                if (type != typeof(string) && type != typeof(int)) continue;
                list[i] = new CodeInstruction(OpCodes.Ldc_I4_S, (sbyte)MaxPlayers).MoveLabelsFrom(list[i]);
            }
            return list;
        }


        private static void ServerStartPostfix(global::FishySteamworks.FishySteamworks __instance, bool server, bool __result)
        {
            if (!server || !__result)
            {
                return;
            }
            try
            {
                SteamLobby instance = SteamLobby.Instance;
                if (!(instance == null))
                {
                    __instance.SetMaximumClients(Mathf.Max(1, instance.maxPlayers - 1));
                    Plugin.Log.LogInfo("Server open for " + instance.maxPlayers + " players");
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Server player limit: " + ex.Message);
            }
        }


        private static void RoomPostfix(SteamLobby __instance)
        {
            try
            {
                ToMax(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Lobby size: " + ex.Message);
            }
        }


        public static void MakeRoom()
        {
            try
            {
                SteamLobby instance = SteamLobby.Instance;
                if (instance == null || (!InstanceFinder.IsOffline && !InstanceFinder.IsServer))
                {
                    return;
                }
                if (instance.maxPlayers < 8)
                {
                    if (ToMax(instance))
                    {
                        Plugin.Log.LogInfo("Lobby room for " + instance.maxPlayers + " players");
                    }
                }
                else if (InstanceFinder.IsServer && InstanceFinder.TransportManager != null && InstanceFinder.TransportManager.Transport != null)
                {
                    InstanceFinder.TransportManager.Transport.SetMaximumClients(instance.maxPlayers - 1);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Lobby size: " + ex.Message);
            }
        }


        private static bool ToMax(SteamLobby sl)
        {
            TMP_Dropdown maxPlayersDropdown = sl.MaxPlayersDropdown;
            if (maxPlayersDropdown == null)
            {
                return false;
            }
            Expand(maxPlayersDropdown);
            int num = maxPlayersDropdown.options.FindIndex((TMP_Dropdown.OptionData o) => o.text == 8 + " Players");
            if (num < 0)
            {
                return false;
            }
            maxPlayersDropdown.SetValueWithoutNotify(num);
            maxPlayersDropdown.RefreshShownValue();
            sl.SetMaxPlayers(maxPlayersDropdown);
            return true;
        }
    }
}
