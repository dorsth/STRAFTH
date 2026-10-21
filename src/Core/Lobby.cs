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
using FishNet.Transporting;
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
            if (Chainloader.PluginInfos.ContainsKey(OtherMod))
            {
                Plugin.Log.LogInfo("More Strafts Players is installed, it handles the lobby size.");
                return;
            }
            LobbyGrid.Apply();
            Patcher.Post(typeof(SteamLobby), "Start", T, "LobbyStartPostfix");
            Patcher.Pre(typeof(SteamLobby), "OnLobbyCreated", T, "LobbyCreatedPrefix");
            foreach (MethodInfo method in Patcher.Find((Type t, MethodInfo m) => t == typeof(ClientInstance) && m.Name.StartsWith("RpcLogic___UpdateOnClients", StringComparison.Ordinal)))
            {
                Patcher.Patch(method, T, "UpdateOnClientsPrefix", null);
            }
            foreach (MethodInfo method in Patcher.Find((Type t, MethodInfo m) => t == typeof(ClientInstance) && (m.Name.StartsWith("RpcLogic___RunIntoLobby", StringComparison.Ordinal) || m.Name.StartsWith("RpcLogic___MenuAnimationObservers", StringComparison.Ordinal) || m.Name.StartsWith("RpcLogic___DressAboubiObservers", StringComparison.Ordinal))))
            {
                Patcher.Patch(method, T, "PreviewPrefix", null);
            }
            Patcher.Pre(typeof(PlayerListItem), "Update", T, "ListItemPrefix");
            Patcher.Post(typeof(PlayerListItem), "Start", T, "ListItemStartPostfix");
            MethodInfo updateVisuals = AccessTools.Method(typeof(MatchPoitnsHUD), "UpdateVisuals", new Type[2]
            {
                typeof(int),
                typeof(Dictionary<int, int>)
            });
            if (updateVisuals != null)
            {
                Patcher.Patch(updateVisuals, T, "PointsPrefix", null);
            }
            MethodInfo nextRound = AccessTools.Method(typeof(RoundManager), "NextRoundCall");
            if (!(nextRound != null))
            {
                return;
            }
            try
            {
                Plugin.Harmony.Patch(nextRound, null, null, new HarmonyMethod(AccessTools.Method(T, "RoundArraysTranspiler")));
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
                bool tab = LobbyGrid.IsTabRow(__instance.transform.parent);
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
                if (ScoreManager.Instance != null) dd.SetValueWithoutNotify(SafeTeamId(ScoreManager.Instance, __instance.PlayerIdNumber));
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
                ScoreManager sm = ScoreManager.Instance;
                if (sm == null || ClientInstance.playerInstances.Count <= 1)
                {
                    return true;
                }
                MeshRenderer[] array = SecondaryPoints(__instance);
                Material[] array2 = ActiveMaterials(__instance);
                int num = sm.TeamIdToPlayerIds.Keys.Count((int k) => sm.TeamIdToPlayerIds[k].Any((int p) => ClientInstance.playerInstances.ContainsKey(p)));
                int num2 = 2 + ((array != null) ? array.Length : 0);
                if (array2 != null)
                {
                    num2 = Mathf.Min(num2, array2.Length);
                }
                if (num <= num2 && sm.TeamIdToPlayerIds.Count <= num2)
                {
                    return true;
                }
                if (array != null)
                {
                    for (int i = 0; i < array.Length; i++)
                    {
                        array[i].gameObject.SetActive(i < num - 2);
                    }
                }
                if (pointsOne == null)
                {
                    pointsOne = AccessTools.Method(typeof(MatchPoitnsHUD), "UpdateVisuals", new Type[4]
                    {
                        typeof(int),
                        typeof(int),
                        typeof(bool),
                        typeof(Material[])
                    });
                }
                MeshRenderer meshRenderer = ((PrimaryMesh != null) ? (PrimaryMesh.GetValue(__instance) as MeshRenderer) : null);
                if (meshRenderer == null || pointsOne == null)
                {
                    return false;
                }
                Material[] materials = meshRenderer.materials;
                int[] array3 = sm.TeamIdToPlayerIds.Keys.ToArray();
                for (int j = 0; j < array3.Length && j < num2; j++)
                {
                    roundScores.TryGetValue(array3[j], out var value);
                    pointsOne.Invoke(__instance, new object[4]
                    {
                        j,
                        value,
                        array3[j] == winnerTeamId,
                        materials
                    });
                }
                meshRenderer.materials = materials;
                return false;
            }
            catch
            {
                return true;
            }
        }

        // A player's team without making one: the game's GetTeamId puts a player it doesn't know in a team of their
        // own. Asked for player places nobody is in (the end of round screen with 8 places), that made empty teams
        // on the host in every match, and the round points and the end of round scores could line up with the
        // wrong team (a winner's score is shown one lower before it ticks up, so a mixed up one showed as -1).
        public static int SafeTeamId(ScoreManager sm, int playerId)
        {
            int team;
            return sm != null && sm.PlayerIdToTeamId.TryGetValue(playerId, out team) ? team : playerId;
        }

        private static readonly MethodInfo GetTeamIdM = AccessTools.Method(typeof(ScoreManager), "GetTeamId");
        private static readonly MethodInfo SafeTeamIdM = AccessTools.Method(typeof(Lobby), "SafeTeamId");

        // The end of round screen keeps names and scores in arrays of 4, indexed by player id: made 8 long, and its
        // team lookups no longer make teams (see SafeTeamId).
        private static IEnumerable<CodeInstruction> RoundArraysTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            for (int i = 0; i < code.Count; i++)
                if (GetTeamIdM != null && SafeTeamIdM != null && code[i].Calls(GetTeamIdM))
                    code[i] = new CodeInstruction(OpCodes.Call, SafeTeamIdM).MoveLabelsFrom(code[i]);
            for (int i = 0; i + 1 < code.Count; i++)
            {
                if (code[i].opcode != OpCodes.Ldc_I4_4 || code[i + 1].opcode != OpCodes.Newarr) continue;
                var type = code[i + 1].operand as Type;
                if (type != typeof(string) && type != typeof(int)) continue;
                code[i] = new CodeInstruction(OpCodes.Ldc_I4_S, (sbyte)MaxPlayers).MoveLabelsFrom(code[i]);
            }
            return code;
        }


        private static void ServerStartPostfix(global::FishySteamworks.FishySteamworks __instance, bool server, bool __result)
        {
            if (!server || !__result)
            {
                return;
            }
            try
            {
                SteamLobby lobby = SteamLobby.Instance;
                if (!(lobby == null))
                {
                    __instance.SetMaximumClients(Mathf.Max(1, lobby.maxPlayers - 1));
                    Plugin.Log.LogInfo("Server open for " + lobby.maxPlayers + " players");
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
                ToDefault(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Lobby size: " + ex.Message);
            }
        }


        // Before a STRAFTH map opens: the network lets in as many players as the lobby size the host picked. The
        // size itself is the host's choice and is never raised here (it used to be pushed to 8 every time).
        public static void MakeRoom()
        {
            try
            {
                SteamLobby lobby = SteamLobby.Instance;
                if (lobby == null || !InstanceFinder.IsServer) return;
                var transport = InstanceFinder.TransportManager != null ? InstanceFinder.TransportManager.Transport : null;
                if (transport != null) transport.SetMaximumClients(Mathf.Max(1, lobby.maxPlayers - 1));
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Lobby size: " + ex.Message);
            }
        }


        // The size a lobby starts with when the game opens: 2 players. Lobbies of 4 or more don't show in the game's lobby
        // browser, so a bigger default hid normal lobbies until the host changed it. The game's own choice is logged.
        private const int DefaultPlayers = 2;

        private static bool ToDefault(SteamLobby sl)
        {
            TMP_Dropdown d = sl.MaxPlayersDropdown;
            if (d == null)
            {
                return false;
            }
            Plugin.Log.LogInfo("The game's own lobby size: " + (d.value + 2) + " players (" + sl.maxPlayers + " before a lobby), STRAFTH starts it at " + DefaultPlayers);
            Expand(d);
            int i = d.options.FindIndex((TMP_Dropdown.OptionData o) => o.text == DefaultPlayers + " Players");
            if (i < 0)
            {
                return false;
            }
            d.SetValueWithoutNotify(i);
            d.RefreshShownValue();
            sl.SetMaxPlayers(d);
            return true;
        }


        private static readonly FieldInfo PrimaryMesh = AccessTools.Field(typeof(MatchPoitnsHUD), "primaryPointMesh");
    }
}
