// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using DG.Tweening;
using HarmonyLib;
using Steamworks;
using TMPro;
using UnityEngine;

namespace Strafth
{
    // The lobby screen with more than 4 players. The game has 4 places for players (a little 3D player on a stand,
    // with their name, ready and buttons around it), so players 5 to 8 would pile up on the last one. Here:
    //   5 to 8 players stand in one row, each with the game's own row, 3D player and stand. They are the game's own
    //   size while they fit, and all smaller together when they don't (8 players: about 70%).
    //   In a match the tab screen does the same, with each player's score in place of ready.
    //   The end of match screen puts more than 4 players in two columns.
    //   Players 5 to 8 spawn a little to the side of the spawn they share with players 1 to 4.
    // With 4 or fewer players it's all the game's own screen. The spectators of Straftat Tournaments aren't players
    // here: they sit in its spectator box.
    internal static class LobbyGrid
    {
        private static readonly Type T = typeof(LobbyGrid);

        private static readonly AccessTools.FieldRef<LobbyController, Transform> HostSlot = AccessTools.FieldRefAccess<LobbyController, Transform>("hostPosition");
        private static readonly AccessTools.FieldRef<LobbyController, Transform> TabHostSlot = AccessTools.FieldRefAccess<LobbyController, Transform>("tabhostPosition");
        private static readonly AccessTools.FieldRef<LobbyController, Dictionary<int, PlayerListItems>> ItemsById = AccessTools.FieldRefAccess<LobbyController, Dictionary<int, PlayerListItems>>("PlayerIdToListItem");
        private static readonly AccessTools.FieldRef<AboubiPreviewLobby, Vector3> PreviewHome = AccessTools.FieldRefAccess<AboubiPreviewLobby, Vector3>("initialPosition");
        private static readonly AccessTools.FieldRef<AboubiPreviewLobby, Transform> HatSpot = AccessTools.FieldRefAccess<AboubiPreviewLobby, Transform>("hatToWearPosition");
        private static readonly AccessTools.FieldRef<SteamLobby, MenuHUDTween[]> Stands = AccessTools.FieldRefAccess<SteamLobby, MenuHUDTween[]>("lobby3D");
        private static readonly AccessTools.FieldRef<MenuHUDTween, Transform> TweenShown = AccessTools.FieldRefAccess<MenuHUDTween, Transform>("displayedPosition");
        private static readonly AccessTools.FieldRef<PlayerListItem, GameObject> Cosmetics = AccessTools.FieldRefAccess<PlayerListItem, GameObject>("cosmeticbutton");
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

        // who plays, in order, and where each one stands (by player id)
        private static readonly List<int> ids = new List<int>();
        private static readonly int[] slotOf = new int[32];
        private static int shownKey = -1;
        // on: the places are set here. wide: more than 4 players, in one row
        private static bool on,wide;
        // the game's 4 3D players, the copies made for 5 to 8, and where the 4 stood
        private static AboubiPreviewLobby[] originals;
        private static Vector3[] homes;
        private static bool standsHidden,tabScoresHidden;
        private const string ScoreName = "strafth score";

        // The row: how big everything is, and for each place how far along the game's 4 it is (0 the leftmost, 3 the
        // rightmost) and the screen x of its row.
        private static float size = 1f;
        // in a match the 3D players are seen in the tab screen, under its rows
        private static bool shownInMatch;
        // There every player's place (the 3D player and its row) is this much smaller, closer to the middle of the
        // screen by as much, and the whole row this part of the screen's height higher, so the outer ones stay inside
        // the tab screen's frame.
        private const float TabShrink = 0.9f, TabLift = 0.1f;
        private static float[] spotPart,spotX;
        // one of the game's stands (bowl and ready bar), and a copy of it for every place. The copies sit next to it, so
        // they slide in and out with the lobby screen like the game's own.
        private static Transform standModel;
        private static readonly List<GameObject> standCopies = new List<GameObject>();
        // the copies wait to be placed until the stands are in view: the game slides them in, shrunk to nothing on the way
        private static bool standsWaiting;
        // the middles of the game's 4 bowls, from left to right on screen, as last read
        private static Vector3[] bowls;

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

        // Straftat Tournaments keeps its spectators in the lobby data, as Steam ids
        private const string SpectatorsKey = "dorsth_t_spec";
        private static readonly HashSet<ulong> spectators = new HashSet<ulong>();
        private static string spectatorsRaw = "";
        private static float spectatorsLook;

        // 4 times a second: each read of Steam's lobby data makes garbage
        private static void ReadSpectators()
        {
            if (Time.unscaledTime < spectatorsLook) return;
            spectatorsLook = Time.unscaledTime + 0.25f;
            var sl = SteamLobby.Instance;
            string raw = sl != null && sl.CurrentLobbyID != 0 ? SteamMatchmaking.GetLobbyData(new CSteamID(sl.CurrentLobbyID), SpectatorsKey) ?? "" : "";
            if (raw == spectatorsRaw) return;
            spectatorsRaw = raw;
            spectators.Clear();
            foreach (var s in raw.Split(',')) if (ulong.TryParse(s, out ulong id)) spectators.Add(id);
        }

        private static bool Plays(ClientInstance c) { return c == null || !spectators.Contains(c.PlayerSteamID); }

        private static int Key()
        {
            int mask = 0;
            foreach (var kv in ClientInstance.playerInstances) if (kv.Key >= 0 && kv.Key < 31 && Plays(kv.Value)) mask |= 1 << kv.Key;
            return mask ^ (Screen.height << 8) ^ (Screen.width << 19);
        }

        private static void Refresh(LobbyController __instance)
        {
            try
            {
                var lc = __instance;
                // (after leaving, the players that go one by one still update the list: nothing is placed for them)
                var sl = SteamLobby.Instance;
                if (sl != null && !sl.inSteamLobby)
                {
                    if (on) Reset();
                    return;
                }
                ReadSpectators();
                int key = Key();
                var pm = PauseManager.Instance;
                bool inMatch = pm != null && !pm.inMainMenu;
                if (key == shownKey && inMatch == shownInMatch)
                {
                    // the menu slides and scales the game's places in and out: placed again once they moved
                    if (wide && Moved(lc)) Spread(lc);
                    else if (wide && tabMissed && Time.unscaledTime >= tabRetryAt) Spread(lc);
                    else if (wide && standsWaiting) PlaceStands();
                    return;
                }
                shownKey = key;
                shownInMatch = inMatch;
                ids.Clear();
                foreach (var kv in ClientInstance.playerInstances) if (Plays(kv.Value)) ids.Add(kv.Key);
                ids.Sort();
                for (int i = 0; i < ids.Count; i++) if (ids[i] >= 0 && ids[i] < slotOf.Length) slotOf[ids[i]] = i;
                bool high = false;
                foreach (var id in ids) if (id >= 4) high = true;
                bool wasWide = wide;
                on = ids.Count > 4 || high;
                wide = ids.Count > 4;
                // the rows go back to the game's own size: the game makes them again
                if (wasWide && !wide) Remake(lc);
                if (!on)
                {
                    Restore(lc);
                    return;
                }
                Grow(lc);
                if (wide) Spread(lc);
                else
                {
                    DropStands();
                    Place3D(lc);
                }
                ShowStands(!wide);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Lobby layout: " + e.Message); }
        }

        // ---------------------------------------------------------- where things go

        // 4 or fewer, with a player id past the game's 4: in the game's own places, in order
        private static void Place3D(LobbyController lc)
        {
            if (lc.previews == null || homes == null) return;
            for (int i = 0; i < ids.Count; i++)
            {
                int id = ids[i];
                if (id >= 0 && id < lc.previews.Length && lc.previews[id] != null) Put(lc.previews[id], homes[Mathf.Min(i, homes.Length - 1)], 1f);
            }
        }

        private static void Put(AboubiPreviewLobby p, Vector3 at, float scale)
        {
            p.transform.DOKill();
            p.transform.position = at;
            p.transform.localScale = Vector3.one * scale;
            PreviewHome(p) = at;
        }

        // More than 4: one row. The game has 4 places, each a 3D player and a row on screen. A new place is found
        // between two of them (or past the last), with the 3D player and the stand under the row as in the game's
        // own 4, so every player keeps the game's own look. All are scaled by one size so the row fits between the chat
        // box and the lobby settings. Menu sizes are in the menu's own units: 1920 across, whatever the screen.
        private static void Spread(LobbyController lc)
        {
            spotPart = spotX = null;
            var host = HostSlot(lc);
            var clients = lc.clientPosition;
            if (lc.previews == null || homes == null || homes.Length < 4 || host == null || clients == null || clients.Length < 3) return;
            for (int k = 0; k < 4; k++) order[k] = k;
            Array.Sort(order, (x, y) => Anchor(host, clients, x).x.CompareTo(Anchor(host, clients, y).x));
            float min = Anchor(host, clients, order[0]).x, max = Anchor(host, clients, order[3]).x;
            float gap = (max - min) / 3f;
            usedMin = min;
            usedGap = gap;
            if (gap < 1f) return;
            float u = MenuScale(host);
            // the first and last place may stand this far from the middle of the screen
            float left = Screen.width * 0.5f - 445f * u, right = Screen.width * 0.5f + 415f * u;
            int n = ids.Count;
            float step = Mathf.Min(gap, (right - left) / (n - 1));
            size = step / gap;
            float half = step * (n - 1) * 0.5f;
            // at full size the names stand as high as the ping line: then the row starts right of it
            float from = size > 0.9f ? Mathf.Max(left, Screen.width * 0.5f - 310f * u) : left;
            if (from + half > right - half) from = left;
            float middle = Mathf.Clamp((min + max) * 0.5f, from + half, right - half);
            spotPart = new float[n];
            spotX = new float[n];
            for (int k = 0; k < 4; k++) anchorX[k] = Anchor(host, clients, order[k]).x;
            Shot models = Fit(homes, gap);
            // in a match the 3D players are seen in the tab screen, by its own camera, under its own rows
            Shot tabShot = shownInMatch ? TabFit(lc) : new Shot();
            // (the tab screen's camera may not be there yet: looked for again twice a second)
            tabMissed = shownInMatch && tabShot.cam == null;
            tabRetryAt = Time.unscaledTime + 0.5f;
            var sortedHomes = new Vector3[4];
            for (int k = 0; k < 4; k++) sortedHomes[k] = homes[order[k]];
            for (int i = 0; i < n; i++)
            {
                spotX[i] = middle + (i - (n - 1) * 0.5f) * step;
                spotPart[i] = PartAt(spotX[i]);
                int id = ids[i];
                if (id >= 0 && id < lc.previews.Length && lc.previews[id] != null)
                {
                    var p = lc.previews[id];
                    if (!shownInMatch) { Put(p, models.cam != null ? models.At(spotX[i]) : Along(sortedHomes, spotPart[i]), size); continue; }
                    // under its row in the tab screen, as much smaller and higher as the row
                    if (tabShot.cam == null) { Put(p, models.cam != null ? models.At(spotX[i]) : Along(sortedHomes, spotPart[i]), size); continue; }
                    Vector3 at = tabShot.At(TabX(Along(Rows(TabHostSlot(lc), lc.tabclientPosition), spotPart[i]).x));
                    Vector3 sp = tabShot.cam.WorldToScreenPoint(at);
                    sp.y += TabLift * Screen.height / tabShot.scale;
                    Put(p, tabShot.cam.ScreenToWorldPoint(sp), size * TabShrink);
                }
            }
            PlaceStands();
        }

        // a tab screen place's x, moved in towards the middle of the screen as its size goes down
        private static float TabX(float x) { return Screen.width * 0.5f + (x - Screen.width * 0.5f) * TabShrink; }

        // The camera that shows the game's own 4 3D players under the tab screen's 4 rows (none when no camera does).
        // The lobby's rows are put back after, for the stands.
        private static readonly float[] lobbyX = new float[4];
        private static bool tabMissed;
        private static float tabRetryAt;
        private static Shot TabFit(LobbyController lc)
        {
            var tabHost = TabHostSlot(lc);
            var tabClients = lc.tabclientPosition;
            if (tabHost == null || tabClients == null || tabClients.Length < 3) return new Shot();
            Array.Copy(anchorX, lobbyX, 4);
            for (int k = 0; k < 4; k++) anchorX[k] = Anchor(tabHost, tabClients, k).x;
            Array.Sort(anchorX);
            var shot = anchorX[3] - anchorX[0] >= 3f ? Fit(homes, (anchorX[3] - anchorX[0]) / 3f) : new Shot();
            Array.Copy(lobbyX, anchorX, 4);
            return shot;
        }

        // The 3D players and the bowls are each shown by their own camera, lined up with the rows on screen. A spot
        // found the same part of the way along both is only right at the game's own 4 places: the cameras see the
        // distances between them differently. So each is placed where its camera shows it under its row: the camera
        // is the one that shows the game's own 4 under the game's 4 rows. Without one, the part of the way is used.
        private struct Shot
        {
            public Camera cam;
            public Vector3 a,b;
            // the screen x of a row over what this camera shows at x: x * scale + off. The menu can be drawn at one
            // size and shown at another (4:3 shows the menu drawn at 1920 across smaller).
            public float scale,off;

            // the point on the line of the 4 that this camera shows under a row this far across the screen
            public Vector3 At(float x)
            {
                x = (x - off) / scale;
                float lo = -3f, hi = 4f;
                for (int k = 0; k < 40; k++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (cam.WorldToScreenPoint(Vector3.LerpUnclamped(a, b, mid)).x < x) lo = mid;
                    else hi = mid;
                }
                return Vector3.LerpUnclamped(a, b, (lo + hi) * 0.5f);
            }
        }

        // the screen x of the game's 4 rows, left to right
        private static readonly float[] anchorX = new float[4];
        private static readonly float[] seen = new float[4];
        private static readonly int[] seenOrder = new int[4];
        private static readonly float[] offs = new float[4];

        private static Shot Fit(Vector3[] places, float gap)
        {
            var best = new Shot();
            float bestErr = gap * 0.15f;
            if (places == null || places.Length != 4) return best;
            foreach (var cam in Camera.allCameras)
            {
                bool front = true;
                for (int k = 0; k < 4; k++)
                {
                    Vector3 p = cam.WorldToScreenPoint(places[k]);
                    seen[k] = p.x;
                    seenOrder[k] = k;
                    if (p.z <= 0f) front = false;
                }
                if (!front) continue;
                Array.Sort(seen, seenOrder);
                // A camera can draw at another size than the screen's, shown stretched to it. The game's own leftmost
                // row stands further right over its place than the others: the other three set the size, and the
                // middle two the shift.
                if (seen[3] - seen[1] < 1f) continue;
                float scale = (anchorX[3] - anchorX[1]) / (seen[3] - seen[1]);
                if (scale < 0.25f || scale > 4f) continue;
                for (int k = 0; k < 4; k++) offs[k] = anchorX[k] - seen[k] * scale;
                Array.Sort(offs);
                float off = (offs[1] + offs[2]) * 0.5f;
                float err = 0f;
                for (int k = 0; k < 4; k++) err = Mathf.Max(err, Mathf.Abs(seen[k] * scale + off - anchorX[k]));
                if (err >= bestErr) continue;
                bestErr = err;
                best.cam = cam;
                best.scale = scale;
                best.off = off;
                best.a = places[seenOrder[0]];
                best.b = places[seenOrder[3]];
            }
            return best;
        }

        // the game's 4 places as they were measured, to see when the menu moved them
        private static float usedMin,usedGap;

        private static bool Moved(LobbyController lc)
        {
            var host = HostSlot(lc);
            var clients = lc.clientPosition;
            if (host == null || clients == null || clients.Length < 3) return false;
            float min = float.MaxValue, max = float.MinValue;
            for (int k = 0; k < 4; k++) { float x = Anchor(host, clients, k).x; min = Mathf.Min(min, x); max = Mathf.Max(max, x); }
            return Mathf.Abs(min - usedMin) > 1f || Mathf.Abs((max - min) / 3f - usedGap) > 1f;
        }

        // screen pixels per menu unit
        private static float MenuScale(Transform t)
        {
            var c = t.GetComponentInParent<Canvas>();
            return c != null ? c.rootCanvas.scaleFactor : Screen.height / 1080f;
        }

        // the same for the rows, read once a frame for the lobby's and once for the tab screen's
        private static readonly int[] rowScaleFrame = { -1, -1 };
        private static readonly float[] rowScale = new float[2];
        private static float RowScale(Transform row, bool tab)
        {
            int k = tab ? 1 : 0;
            if (rowScaleFrame[k] != Time.frameCount)
            {
                rowScaleFrame[k] = Time.frameCount;
                rowScale[k] = MenuScale(row);
            }
            return rowScale[k];
        }

        // A player row's pivot sits this many menu units above the rim of its bowl, which the bowl is scaled around:
        // the row is scaled around the same point, so ready stays on its bar.
        private const float RowAboveRim = 345f;

        // the game's 4 places, from left to right on screen
        private static readonly int[] order = new int[4];

        private static Vector3 Anchor(Transform host, Transform[] clients, int k) { return k == 0 ? host.position : clients[k - 1].position; }

        // the point this far along places given from left to right, carried on past the ends
        private static Vector3 Along(Vector3[] places, float part)
        {
            int k = Mathf.Clamp(Mathf.FloorToInt(part), 0, places.Length - 2);
            return Vector3.LerpUnclamped(places[k], places[k + 1], part - k);
        }

        // how far along the game's 4 rows this x on screen is
        private static float PartAt(float x)
        {
            for (int k = 0; k < 3; k++)
            {
                float a = anchorX[k], b = anchorX[k + 1];
                if ((x <= b || k == 2) && b - a > 0.01f) return k + (x - a) / (b - a);
            }
            return 1.5f;
        }

        // the game's 4 rows of a screen, from left to right
        private static readonly Vector3[] rowsBuffer = new Vector3[4];
        private static Vector3[] Rows(Transform host, Transform[] clients)
        {
            for (int k = 0; k < 4; k++) rowsBuffer[k] = Anchor(host, clients, order[k]);
            return rowsBuffer;
        }

        // a stand under every player, at the size of their 3D player
        private static void PlaceStands()
        {
            // (while they wait, only the stand already found is looked at, every frame)
            if (standsWaiting && standModel != null && Sliding(standModel)) return;
            standsWaiting = false;
            // the bowls stand on the menu, which moves with the screen size: read where they are every time
            FindBowls();
            if (standModel == null || bowls == null || spotPart == null || spotX == null)
            {
                DropStands();
                return;
            }
            if (Sliding(standModel))
            {
                standsWaiting = true;
                return;
            }
            standCopies.RemoveAll(g => g == null);
            while (standCopies.Count > spotX.Length)
            {
                UnityEngine.Object.Destroy(standCopies[standCopies.Count - 1]);
                standCopies.RemoveAt(standCopies.Count - 1);
            }
            while (standCopies.Count < spotX.Length)
            {
                var go = UnityEngine.Object.Instantiate(standModel.gameObject, standModel.parent);
                go.name = "STRAFTH stand";
                // the game's slot script would set it back to full size every frame
                foreach (var b in go.GetComponentsInChildren<MonoBehaviour>(true)) { b.enabled = false; UnityEngine.Object.Destroy(b); }
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
                standCopies.Add(go);
            }
            // The bowls stand in the lobby room, away from the 3D players, which another camera shows on top of it.
            // So each bowl is placed under its row by its own camera, and made smaller from its top, where the feet stand.
            Shot shot = Fit(bowls, usedGap);
            Vector3 pivotOff = Centre(standModel) - standModel.position;
            var f = standModel.GetComponent<MeshFilter>();
            float half = f != null && f.sharedMesh != null ? f.sharedMesh.bounds.extents.y * standModel.lossyScale.y : 0f;
            for (int i = 0; i < spotX.Length; i++)
            {
                var t = standCopies[i].transform;
                t.rotation = standModel.rotation;
                t.localScale = standModel.localScale * size;
                Vector3 c = shot.cam != null ? shot.At(spotX[i]) : Along(bowls, spotPart[i]);
                c.y += half * (1f - size);
                t.position = c - pivotOff * size;
            }
        }

        // the stands are still sliding in, or not in view
        private static bool Sliding(Transform stand)
        {
            var tween = stand.GetComponentInParent<MenuHUDTween>();
            if (tween == null) return false;
            var shown = TweenShown(tween);
            return tween.transform.localScale.x == 0f || (shown != null && tween.transform.position != shown.position);
        }

        // the middle of a stand's bowl: its pivot can be far from it. Read from the mesh, as the bowl may be hidden.
        private static Vector3 Centre(Transform t)
        {
            var f = t.GetComponent<MeshFilter>();
            return f != null && f.sharedMesh != null ? t.TransformPoint(f.sharedMesh.bounds.center) : t.position;
        }

        // the game's 4 bowls, ordered as the camera that shows them sees them
        private static void FindBowls()
        {
            bowls = null;
            var found = GameStands();
            found.RemoveAll(c => c.GetComponent<MeshFilter>() == null);
            if (found.Count < 2) return;
            Camera cam = null;
            int layer = found[0].gameObject.layer;
            foreach (var c in Camera.allCameras)
                if ((c.cullingMask & (1 << layer)) != 0 && (cam == null || c.depth > cam.depth)) cam = c;
            found.Sort((a, b) => (cam != null ? cam.WorldToScreenPoint(Centre(a)).x : Centre(a).x).CompareTo(cam != null ? cam.WorldToScreenPoint(Centre(b)).x : Centre(b).x));
            standModel = found[0];
            bowls = new Vector3[found.Count];
            for (int i = 0; i < found.Count; i++) bowls[i] = Centre(found[i]);
        }

        // the game's stands: the children named PlayerSlot of its lobby's 3D parts
        private static List<Transform> GameStands()
        {
            var found = new List<Transform>();
            var sl = SteamLobby.Instance;
            var stands = sl != null ? Stands(sl) : null;
            if (stands == null) return found;
            foreach (var s in stands)
            {
                if (s == null) continue;
                for (int i = 0; i < s.transform.childCount; i++)
                {
                    var c = s.transform.GetChild(i);
                    if (c.name == "PlayerSlot") found.Add(c);
                }
            }
            return found;
        }

        private static void DropStands()
        {
            standsWaiting = false;
            foreach (var go in standCopies) if (go != null) UnityEngine.Object.Destroy(go);
            standCopies.Clear();
        }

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

        // A player row in the lobby list or the tab screen: in its place. True when it's handled here.
        public static bool Place(PlayerListItem item)
        {
            if (!on) return false;
            var lc = LobbyController.Instance;
            if (lc == null || item == null) return false;
            int id = item.PlayerIdNumber;
            if (id < 0 || id >= slotOf.Length || !ids.Contains(id)) return false;
            bool tab = IsTabRow(item.transform.parent);
            var host = HostSlot(lc);
            var tabHost = TabHostSlot(lc);
            var clients = lc.clientPosition;
            var tabClients = lc.tabclientPosition;
            if (host == null || tabHost == null || clients == null || tabClients == null || clients.Length < 3 || tabClients.Length < 3) return false;
            int i = slotOf[id];
            Vector3 at;
            float scale = 1f;
            if (!wide)
            {
                var h = tab ? tabHost : host;
                var cs = tab ? tabClients : clients;
                at = i == 0 ? h.position : cs[Mathf.Min(i - 1, cs.Length - 1)].position;
            }
            else
            {
                if (spotPart == null || i >= spotPart.Length) return false;
                at = Along(tab ? Rows(tabHost, tabClients) : Rows(host, clients), spotPart[i]);
                scale = size;
                if (tab)
                {
                    // smaller, closer to the middle and higher, with its 3D player (see TabShrink)
                    scale = size * TabShrink;
                    at.x = TabX(at.x);
                    at.y += TabLift * Screen.height;
                }
                at.y -= RowAboveRim * RowScale(item.transform, tab) * (1f - scale);
            }
            item.transform.position = at;
            if (item.transform.localScale.x != scale) item.transform.localScale = Vector3.one * scale;
            // the rest of the game's own row update
            var pm = ItemPause(item);
            var cos = Cosmetics(item);
            if (cos != null && pm != null) cos.transform.localScale = pm.inMainMenu ? Vector3.one : Vector3.zero;
            var gm = GameManager.Instance;
            var dd = Teams(item);
            if (gm != null && dd != null)
            {
                dd.gameObject.SetActive(gm.sync___get_value_playingTeams());
                if (FishNet.InstanceFinder.IsServer || ItemLocalId(item) == item.PlayerSteamID) dd.interactable = !tab;
            }
            if (tab && wide) TabScore(item, pm != null && !pm.inMainMenu);
            return true;
        }


        // each tab row's score text and the score it shows
        private class ScoreLabel { public TextMeshProUGUI text; public int shown = int.MinValue; }
        private static readonly Dictionary<PlayerListItem, ScoreLabel> scoreLabels = new Dictionary<PlayerListItem, ScoreLabel>();

        // in a match the tab rows show the score in place of ready
        private static void TabScore(PlayerListItem item, bool inMatch)
        {
            scoreLabels.TryGetValue(item, out var sl);
            if (sl != null && sl.text == null) { scoreLabels.Remove(item); sl = null; }
            if (!inMatch)
            {
                if (sl != null && sl.text.gameObject.activeSelf) sl.text.gameObject.SetActive(false);
                if (item.PlayerReadyText != null && !item.PlayerReadyText.gameObject.activeSelf) item.PlayerReadyText.gameObject.SetActive(true);
                return;
            }
            var sm = ScoreManager.Instance;
            if (sm == null || item.PlayerReadyText == null) return;
            if (sl == null)
            {
                var t = item.transform.Find(ScoreName);
                if (t == null)
                {
                    var copy = UnityEngine.Object.Instantiate(item.PlayerReadyText.gameObject, item.PlayerReadyText.transform.parent);
                    copy.name = ScoreName;
                    t = copy.transform;
                    var tx = copy.GetComponent<TextMeshProUGUI>();
                    tx.fontSize = 30f;
                    tx.color = Color.white;
                    tx.enableWordWrapping = false;
                }
                scoreLabels[item] = sl = new ScoreLabel { text = t.GetComponent<TextMeshProUGUI>() };
            }
            if (item.PlayerReadyText.gameObject.activeSelf) item.PlayerReadyText.gameObject.SetActive(false);
            if (!sl.text.gameObject.activeSelf) sl.text.gameObject.SetActive(true);
            int points = sm.GetPoints(Lobby.SafeTeamId(sm, item.PlayerIdNumber));
            if (points == sl.shown) return;
            sl.shown = points;
            sl.text.text = points.ToString();
        }

        // The game's 4 score numbers sit in the 4 places, wrong with more players: hidden while the rows show scores.
        private static void TabPostfix(TabScreen __instance)
        {
            try
            {
                bool hide = wide && PauseManager.Instance != null && !PauseManager.Instance.inMainMenu;
                if (hide != tabScoresHidden) ShowTabScores(__instance, !hide);
            }
            catch (System.Exception fail) { Plugin.WarnOnce("LobbyGrid.TabPostfix", fail); }
        }

        private static void ShowTabScores(TabScreen tab, bool show)
        {
            tabScoresHidden = !show;
            if (tab == null) return;
            foreach (var f in TabScores)
            {
                var t = f(tab);
                if (t != null) t.gameObject.SetActive(show);
            }
        }

        // ---------------------------------------------------------- 3D players for everyone

        public static void Ensure(LobbyController lc) { try { Grow(lc); } catch (Exception e) { Plugin.Log.LogWarning("Lobby previews: " + e.Message); } }

        private static void Grow(LobbyController lc)
        {
            var p = lc.previews;
            if (p == null || p.Length == 0) return;
            AboubiPreviewLobby template = null;
            foreach (var x in p) if (x != null) { template = x; break; }
            if (template == null) return;
            // The game's own 4 and where they stand, read once a lobby. Straftat Tournaments may have added copies past
            // them already, for a player id past the 4.
            if (homes == null)
            {
                int own = Mathf.Min(4, p.Length);
                originals = new AboubiPreviewLobby[own];
                Array.Copy(p, originals, own);
                homes = new Vector3[own];
                for (int i = 0; i < own; i++)
                {
                    if (p[i] == null) { homes[i] = template.transform.position; continue; }
                    Vector3 h = PreviewHome(p[i]);
                    homes[i] = h != Vector3.zero ? h : p[i].transform.position;
                }
            }
            if (p.Length >= Lobby.MaxPlayers) return;
            var grown = new AboubiPreviewLobby[Lobby.MaxPlayers];
            for (int i = 0; i < Lobby.MaxPlayers; i++)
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

        // with 4 or fewer again: the game's 3D players and stands where they were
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
            DropStands();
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
            }
            catch (Exception e) { Plugin.Log.LogWarning("Lobby rows: " + e.Message); }
        }

        // the game's own stands, hidden while the copies stand in the row
        private static void ShowStands(bool show)
        {
            if (standsHidden == !show) return;
            try
            {
                var sl = SteamLobby.Instance;
                if (sl == null || Stands(sl) == null) return;
                foreach (var c in GameStands())
                {
                    var r = c.GetComponent<MeshRenderer>();
                    if (r != null) r.enabled = show;
                }
                standsHidden = !show;
            }
            catch (System.Exception fail) { Plugin.WarnOnce("LobbyGrid.ShowStands", fail); }
        }

        // Leaving the lobby: the game's 4 3D players back as they were, the copies gone, and the rows and the tab
        // screen's 4 scores in the game's own shape for the next lobby.
        private static void Reset()
        {
            try
            {
                var lc = LobbyController.Instance;
                if (lc != null && wide) Remake(lc);
                if (tabScoresHidden) ShowTabScores(TabScreen.Instance, true);
                if (lc != null && originals != null)
                {
                    Restore(lc);
                    if (lc.previews != null)
                        for (int i = originals.Length; i < lc.previews.Length; i++)
                        {
                            if (lc.previews[i] == null) continue;
                            // (the game's run into the lobby tweens them)
                            lc.previews[i].transform.DOKill();
                            UnityEngine.Object.Destroy(lc.previews[i].gameObject);
                        }
                    lc.previews = originals;
                }
                DropStands();
                ShowStands(true);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Lobby reset: " + e.Message); }
            originals = null;
            homes = null;
            on = wide = false;
            tabMissed = false;
            shownKey = -1;
            ids.Clear();
            spotPart = spotX = null;
            standModel = null;
            bowls = null;
            scoreLabels.Clear();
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
