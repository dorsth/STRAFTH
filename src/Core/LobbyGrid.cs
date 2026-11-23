// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using DG.Tweening;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace Strafth
{
    // The lobby screen with more than 4 players. The game has 4 places for players (a little 3D player on a stand,
    // and their name, ready and buttons under it), so players 5 to 8 would pile up on the last one. Here:
    //   5 players: one row of 5, 6 to 8: two rows (3+3, 4+3, 4+4), everyone smaller, the stands hidden.
    //   Every player gets their own 3D player (copies of the game's), in the same spot as their name.
    //   The player rows are made compact so 4 fit across: name, ready, team, kick/ban, mute buttons, stacked.
    //   In a match the tab screen does the same, with each player's score on their row.
    //   The end of match screen puts more than 4 players in two columns.
    //   Players 5 to 8 spawn a little to the side of the spawn they share with players 1 to 4.
    // With 4 or fewer players it's all the game's own screen.
    internal static class LobbyGrid
    {
        private static readonly Type T = typeof(LobbyGrid);
        private const int Max = 8;

        private static readonly AccessTools.FieldRef<LobbyController, Transform> HostSlot = AccessTools.FieldRefAccess<LobbyController, Transform>("hostPosition");
        private static readonly AccessTools.FieldRef<LobbyController, Transform> TabHostSlot = AccessTools.FieldRefAccess<LobbyController, Transform>("tabhostPosition");
        private static readonly AccessTools.FieldRef<LobbyController, Dictionary<int, PlayerListItems>> ItemsById = AccessTools.FieldRefAccess<LobbyController, Dictionary<int, PlayerListItems>>("PlayerIdToListItem");
        private static readonly AccessTools.FieldRef<AboubiPreviewLobby, Vector3> PreviewHome = AccessTools.FieldRefAccess<AboubiPreviewLobby, Vector3>("initialPosition");
        private static readonly AccessTools.FieldRef<AboubiPreviewLobby, Transform> HatSpot = AccessTools.FieldRefAccess<AboubiPreviewLobby, Transform>("hatToWearPosition");
        private static readonly AccessTools.FieldRef<SteamLobby, MenuHUDTween[]> Stands = AccessTools.FieldRefAccess<SteamLobby, MenuHUDTween[]>("lobby3D");
        private static readonly AccessTools.FieldRef<PlayerListItem, GameObject> Kick = AccessTools.FieldRefAccess<PlayerListItem, GameObject>("kickbutton");
        private static readonly AccessTools.FieldRef<PlayerListItem, GameObject> Ban = AccessTools.FieldRefAccess<PlayerListItem, GameObject>("banbutton");
        private static readonly AccessTools.FieldRef<PlayerListItem, GameObject> Cosmetics = AccessTools.FieldRefAccess<PlayerListItem, GameObject>("cosmeticbutton");
        private static readonly AccessTools.FieldRef<PlayerListItem, GameObject> Mute = AccessTools.FieldRefAccess<PlayerListItem, GameObject>("mutebutton");
        private static readonly AccessTools.FieldRef<PlayerListItem, GameObject> TextMute = AccessTools.FieldRefAccess<PlayerListItem, GameObject>("textmutebutton");
        private static readonly AccessTools.FieldRef<PlayerListItem, GameObject> AddFriend = AccessTools.FieldRefAccess<PlayerListItem, GameObject>("addButton");
        private static readonly AccessTools.FieldRef<PlayerListItem, TMP_Dropdown> Teams = AccessTools.FieldRefAccess<PlayerListItem, TMP_Dropdown>("teamIdDropdown");
        private static readonly AccessTools.FieldRef<PlayerListItem, PauseManager> ItemPause = AccessTools.FieldRefAccess<PlayerListItem, PauseManager>("pauseManager");
        private static readonly AccessTools.FieldRef<PlayerListItem, ulong> ItemLocalId = AccessTools.FieldRefAccess<PlayerListItem, ulong>("localSteamId");
        private static readonly AccessTools.FieldRef<TabScreen, TextMeshProUGUI>[] TabScores =
        {
            AccessTools.FieldRefAccess<TabScreen, TextMeshProUGUI>("scoreOne"), AccessTools.FieldRefAccess<TabScreen, TextMeshProUGUI>("scoreTwo"),
            AccessTools.FieldRefAccess<TabScreen, TextMeshProUGUI>("scoreThree"), AccessTools.FieldRefAccess<TabScreen, TextMeshProUGUI>("scoreFour"),
        };
        private static readonly AccessTools.FieldRef<VictoryMenuUI, GameObject> CellParent = AccessTools.FieldRefAccess<VictoryMenuUI, GameObject>("cellParent");
        private static readonly AccessTools.FieldRef<VictoryMenuUI, GameObject> CellTemplate = AccessTools.FieldRefAccess<VictoryMenuUI, GameObject>("positionCell");

        // who is in, in order, and where each one stands (by player id)
        private static readonly List<int> ids = new List<int>();
        private static readonly int[] slotOf = new int[32];
        private static int shownKey = -1;
        private static bool on,compact;
        // the game's 4 3D players, the copies made for 5 to 8, and where the 4 stood
        private static AboubiPreviewLobby[] originals;
        private static Vector3[] homes;
        private static bool standsHidden,tabScoresHidden;
        private static readonly HashSet<int> compacted = new HashSet<int>();
        private const string ScoreName = "strafth score";

        public static void Apply()
        {
            Patcher.Post(typeof(LobbyController), "UpdatePlayerList", T, "Refresh");
            Patcher.Post(typeof(LobbyController), "Start", T, "Reset");
            Patcher.Pre(typeof(SteamLobby), "LeaveLobby", T, "Reset");
            Patcher.Post(typeof(TabScreen), "Update", T, "TabPostfix");
            Patcher.Post(typeof(VictoryMenuUI), "Start", T, "VictoryPostfix");
            var spawn = AccessTools.Method(typeof(PlayerManager), "SpawnPlayer", new[] { typeof(int), typeof(int), typeof(Vector3), typeof(Quaternion) });
            if (spawn != null) Patcher.Patch(spawn, T, "SpawnPrefix", null);
        }

        // ---------------------------------------------------------- who's in

        private static int Key()
        {
            int mask = 0;
            foreach (var id in ClientInstance.playerInstances.Keys) if (id >= 0 && id < 31) mask |= 1 << id;
            return mask ^ (Screen.height << 8);
        }

        private static void Refresh(LobbyController __instance)
        {
            try
            {
                var lc = __instance;
                int key = Key();
                if (key == shownKey) return;
                shownKey = key;
                ids.Clear();
                foreach (var id in ClientInstance.playerInstances.Keys) ids.Add(id);
                ids.Sort();
                for (int i = 0; i < ids.Count; i++) if (ids[i] >= 0 && ids[i] < slotOf.Length) slotOf[ids[i]] = i;
                bool high = false;
                foreach (var id in ids) if (id >= 4) high = true;
                bool wasCompact = compact;
                on = ids.Count > 4 || high;
                compact = ids.Count > 4;
                // the rows change shape both ways: the game makes them again
                if (wasCompact && !compact) Remake(lc);
                if (!on)
                {
                    Restore(lc);
                    return;
                }
                Grow(lc);
                Place3D(lc);
                ShowStands(!compact);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Lobby layout: " + e.Message); }
        }

        // ---------------------------------------------------------- where things go

        // how many go on the top row, and how big everything is
        private static void Rows(int n, out int top, out int bottom)
        {
            if (n <= 5) { top = n; bottom = 0; }
            else { top = (n + 1) / 2; bottom = n / 2; }
        }

        private static void Cell(int i, int n, out int row, out int col, out int inRow)
        {
            int top, bottom;
            Rows(n, out top, out bottom);
            if (i < top) { row = 0; col = i; inRow = top; }
            else { row = 1; col = i - top; inRow = bottom; }
        }

        // x across the span the game's 4 places cover, centered per row
        private static float X(float min, float max, int col, int inRow, int n)
        {
            float step = (max - min) / (n <= 4 ? 3f : 4f);
            return (min + max) * 0.5f - (inRow - 1) * step * 0.5f + col * step;
        }

        private static void Place3D(LobbyController lc)
        {
            if (lc.previews == null || homes == null) return;
            int n = ids.Count;
            float min = float.MaxValue, max = float.MinValue;
            foreach (var h in homes) { min = Mathf.Min(min, h.x); max = Mathf.Max(max, h.x); }
            float y0 = homes[0].y, z0 = homes[0].z;
            int top, bottom;
            Rows(n, out top, out bottom);
            float scale = n <= 4 ? 1f : (bottom == 0 ? 0.5f : 0.35f);
            for (int i = 0; i < n; i++)
            {
                int id = ids[i];
                if (id < 0 || id >= lc.previews.Length || lc.previews[id] == null) continue;
                var p = lc.previews[id];
                int row, col, inRow;
                Cell(i, n, out row, out col, out inRow);
                Vector3 at = n <= 4 ? homes[Mathf.Min(i, homes.Length - 1)]
                    : new Vector3(X(min, max, col, inRow, n), bottom == 0 ? y0 : y0 + 1f - row * 1.5f, z0);
                p.transform.DOKill();
                p.transform.position = at;
                p.transform.localScale = Vector3.one * scale;
                PreviewHome(p) = at;
            }
        }

        // A player row in the lobby list or the tab screen: in its place in the grid. True when it's handled here.
        // Whether a player row sits in the tab screen (not the lobby). Its parent's name is read once per parent:
        // reading a name makes a new string, and this runs for every row every frame.
        private static Transform tabParent,lobbyParent;
        public static bool IsTabRow(Transform parent)
        {
            if (parent == null) return false;
            if (parent == tabParent) return true;
            if (parent == lobbyParent) return false;
            bool tab = parent.gameObject.name == "-- TAB SCREEN --";
            if (tab) tabParent = parent; else lobbyParent = parent;
            return tab;
        }

        public static bool Place(PlayerListItem item)
        {
            if (!on) return false;
            var lc = LobbyController.Instance;
            if (lc == null || item == null) return false;
            int id = item.PlayerIdNumber;
            if (id < 0 || id >= slotOf.Length || !ids.Contains(id)) return false;
            bool tab = IsTabRow(item.transform.parent);
            var host = tab ? TabHostSlot(lc) : HostSlot(lc);
            var clients = tab ? lc.tabclientPosition : lc.clientPosition;
            if (host == null || clients == null || clients.Length < 3) return false;
            int n = ids.Count, i = slotOf[id];
            if (n <= 4)
            {
                item.transform.position = i == 0 ? host.position : clients[Mathf.Min(i - 1, clients.Length - 1)].position;
            }
            else
            {
                float min = host.position.x, max = host.position.x;
                foreach (var c in clients) { min = Mathf.Min(min, c.position.x); max = Mathf.Max(max, c.position.x); }
                int top, bottom, row, col, inRow;
                Rows(n, out top, out bottom);
                Cell(i, n, out row, out col, out inRow);
                float s = Screen.height / 1080f;
                float y = bottom == 0 ? host.position.y - 60f * s : host.position.y + 60f * s - row * 250f * s;
                item.transform.position = new Vector3(X(min, max, col, inRow, n), y, host.position.z);
                Compact(item, bottom == 0 ? 0.7f : 0.55f);
            }
            // the rest of the game's own row update
            var pm = ItemPause(item);
            var cos = Cosmetics(item);
            if (cos != null && pm != null) cos.transform.localScale = pm.inMainMenu && !compact ? Vector3.one : Vector3.zero;
            var gm = GameManager.Instance;
            var dd = Teams(item);
            if (gm != null && dd != null)
            {
                dd.gameObject.SetActive(gm.sync___get_value_playingTeams());
                if (FishNet.InstanceFinder.IsServer || ItemLocalId(item) == item.PlayerSteamID) dd.interactable = !tab;
            }
            if (tab && compact) TabScore(item, pm != null && !pm.inMainMenu);
            return true;
        }

        private static void Center(Transform t, float x, float y, float w = -1f, float h = -1f)
        {
            var rt = t as RectTransform;
            if (rt == null) return;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            if (w > 0f) rt.sizeDelta = new Vector2(w, h);
        }

        // The row stacked into a narrow card: name, ready, team, kick and ban, then the mute and friend buttons.
        private static void Compact(PlayerListItem item, float scale)
        {
            if (item.transform.localScale.x != scale) item.transform.localScale = Vector3.one * scale;
            if (!compacted.Add(item.GetInstanceID())) return;
            if (item.PlayerIcon != null) item.PlayerIcon.gameObject.SetActive(false);
            if (item.PlayerNameText != null)
            {
                Center(item.PlayerNameText.transform, -110f, 60f, 200f, 30f);
                item.PlayerNameText.fontSize = 22f;
                item.PlayerNameText.alignment = TextAlignmentOptions.Center;
                item.PlayerNameText.enableWordWrapping = false;
                item.PlayerNameText.overflowMode = TextOverflowModes.Ellipsis;
            }
            if (item.PlayerReadyText != null)
            {
                Center(item.PlayerReadyText.transform, 0f, 34f, 200f, 25f);
                item.PlayerReadyText.fontSize = 16f;
                item.PlayerReadyText.alignment = TextAlignmentOptions.Center;
            }
            var dd = Teams(item);
            if (dd != null) Center(dd.transform, 0f, -10f);
            var k = Kick(item); if (k != null) Center(k.transform, -30f, -40f);
            var b = Ban(item); if (b != null) Center(b.transform, 30f, -40f);
            var m = Mute(item); if (m != null) Center(m.transform, -40f, -80f);
            var tm = TextMute(item); if (tm != null) Center(tm.transform, 0f, -80f);
            var a = AddFriend(item); if (a != null) Center(a.transform, 40f, -80f);
        }

        // in a match the tab rows show the score instead of ready
        private static void TabScore(PlayerListItem item, bool inMatch)
        {
            var t = item.transform.Find(ScoreName);
            if (!inMatch)
            {
                if (t != null) t.gameObject.SetActive(false);
                return;
            }
            var sm = ScoreManager.Instance;
            if (sm == null || item.PlayerReadyText == null) return;
            if (t == null)
            {
                var copy = UnityEngine.Object.Instantiate(item.PlayerReadyText.gameObject, item.transform);
                copy.name = ScoreName;
                t = copy.transform;
                var tx = copy.GetComponent<TextMeshProUGUI>();
                tx.fontSize = 30f;
                tx.color = Color.white;
                Center(t, 0f, 34f, 150f, 40f);
            }
            item.PlayerReadyText.gameObject.SetActive(false);
            t.gameObject.SetActive(true);
            var label = t.GetComponent<TextMeshProUGUI>();
            string s = sm.GetPoints(Lobby.SafeTeamId(sm, item.PlayerIdNumber)).ToString();
            if (label.text != s) label.text = s;
        }

        // The game's 4 score numbers sit in the 4 places, wrong with more players: hidden while the rows show scores.
        private static void TabPostfix(TabScreen __instance)
        {
            try
            {
                bool hide = compact && PauseManager.Instance != null && !PauseManager.Instance.inMainMenu;
                if (hide == tabScoresHidden) return;
                tabScoresHidden = hide;
                foreach (var f in TabScores)
                {
                    var t = f(__instance);
                    if (t != null) t.gameObject.SetActive(!hide);
                }
            }
            catch (System.Exception fail) { Plugin.WarnOnce("LobbyGrid.TabPostfix", fail); }
        }

        // ---------------------------------------------------------- 3D players for everyone

        public static void Ensure(LobbyController lc) { try { Grow(lc); } catch (Exception e) { Plugin.Log.LogWarning("Lobby previews: " + e.Message); } }

        private static void Grow(LobbyController lc)
        {
            var p = lc.previews;
            if (p == null || p.Length == 0 || p.Length >= Max) return;
            AboubiPreviewLobby template = null;
            foreach (var x in p) if (x != null) { template = x; break; }
            if (template == null) return;
            originals = (AboubiPreviewLobby[])p.Clone();
            homes = new Vector3[p.Length];
            for (int i = 0; i < p.Length; i++)
            {
                if (p[i] == null) { homes[i] = template.transform.position; continue; }
                Vector3 h = PreviewHome(p[i]);
                homes[i] = h != Vector3.zero ? h : p[i].transform.position;
            }
            var grown = new AboubiPreviewLobby[Max];
            for (int i = 0; i < Max; i++)
            {
                if (i < p.Length && p[i] != null) { grown[i] = p[i]; continue; }
                var go = UnityEngine.Object.Instantiate(template.gameObject, template.transform.parent);
                go.name = "STRAFTH preview " + i;
                var copy = go.GetComponent<AboubiPreviewLobby>();
                // a fresh one: nobody's, no hat or cig from the one it was copied from
                copy.parentObj = null;
                var spot = HatSpot(copy);
                if (spot != null) for (int c = spot.childCount - 1; c >= 0; c--) UnityEngine.Object.Destroy(spot.GetChild(c).gameObject);
                if (copy.previewObject != null) copy.previewObject.SetActive(false);
                go.transform.position = homes[0];
                PreviewHome(copy) = homes[0];
                grown[i] = copy;
            }
            lc.previews = grown;
        }

        // with 4 or fewer again: the game's 3D players where they were
        private static void Restore(LobbyController lc)
        {
            if (lc == null) return;
            if (lc.previews != null && homes != null)
            {
                for (int i = 0; i < lc.previews.Length; i++)
                {
                    var p = lc.previews[i];
                    if (p == null) continue;
                    p.transform.DOKill();
                    p.transform.localScale = Vector3.one;
                    var h = homes[Mathf.Min(i, homes.Length - 1)];
                    if (i < homes.Length) { p.transform.position = h; PreviewHome(p) = h; }
                }
            }
            ShowStands(true);
        }

        // the rows are made again by the game, in its own shape
        private static void Remake(LobbyController lc)
        {
            try
            {
                var map = ItemsById(lc);
                if (map == null) return;
                foreach (var v in map.Values)
                {
                    if (v == null) continue;
                    if (v.PlayerListItem != null) UnityEngine.Object.Destroy(v.PlayerListItem.gameObject);
                    if (v.PlayerListItemTab != null) UnityEngine.Object.Destroy(v.PlayerListItemTab.gameObject);
                }
                map.Clear();
                compacted.Clear();
            }
            catch (Exception e) { Plugin.Log.LogWarning("Lobby rows: " + e.Message); }
        }

        private static void ShowStands(bool show)
        {
            if (standsHidden == !show) return;
            try
            {
                var sl = SteamLobby.Instance;
                var stands = sl != null ? Stands(sl) : null;
                if (stands == null) return;
                foreach (var s in stands)
                {
                    if (s == null) continue;
                    for (int i = 0; i < s.transform.childCount; i++)
                    {
                        var c = s.transform.GetChild(i);
                        if (c.name != "PlayerSlot") continue;
                        var r = c.GetComponent<MeshRenderer>();
                        if (r != null) r.enabled = show;
                    }
                }
                standsHidden = !show;
            }
            catch (System.Exception fail) { Plugin.WarnOnce("LobbyGrid.ShowStands", fail); }
        }

        // Leaving the lobby: the game's 4 3D players back as they were, the copies gone.
        private static void Reset()
        {
            try
            {
                var lc = LobbyController.Instance;
                if (lc != null && originals != null)
                {
                    Restore(lc);
                    if (lc.previews != null)
                        for (int i = originals.Length; i < lc.previews.Length; i++)
                            if (lc.previews[i] != null) UnityEngine.Object.Destroy(lc.previews[i].gameObject);
                    lc.previews = originals;
                }
                ShowStands(true);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Lobby reset: " + e.Message); }
            originals = null;
            homes = null;
            on = compact = false;
            shownKey = -1;
            ids.Clear();
            compacted.Clear();
            tabScoresHidden = false;
        }

        // ---------------------------------------------------------- end of match, spawns

        // More than 4 players on the end of match screen: two columns instead of one long list off the bottom.
        private static void VictoryPostfix(VictoryMenuUI __instance)
        {
            try
            {
                var parent = CellParent(__instance);
                var template = CellTemplate(__instance);
                if (parent == null) return;
                var cells = new List<Transform>();
                for (int i = 0; i < parent.transform.childCount; i++)
                {
                    var c = parent.transform.GetChild(i);
                    if (template != null && c.gameObject == template) continue;
                    if (c.gameObject.activeSelf) cells.Add(c);
                }
                if (cells.Count <= 4) return;
                int half = (cells.Count + 1) / 2;
                for (int i = 0; i < cells.Count; i++)
                {
                    int col = i < half ? 0 : 1, row = i < half ? i : i - half;
                    cells[i].localPosition = new Vector3(col * 6f - 3f, row * -3f, 0f);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("End of match screen: " + e.Message); }
        }

        // Maps have 4 spawns: players 5 to 8 share one with 1 to 4, so they spawn a step to the side of it.
        private static void SpawnPrefix(PlayerManager __instance, ref Vector3 __2)
        {
            try
            {
                var ci = __instance.GetComponent<ClientInstance>();
                if (ci == null || ci.PlayerId < 4) return;
                float a = ci.PlayerId * 90f * Mathf.Deg2Rad;
                __2 += new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.8f;
            }
            catch (System.Exception fail) { Plugin.WarnOnce("LobbyGrid.SpawnPrefix", fail); }
        }
    }
}
