// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using FishNet;
using FishNet.Component.Animating;
using FishNet.Component.Transforming;
using HarmonyLib;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Text.RegularExpressions;
using Strafth.Duels;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Strafth
{
    internal sealed class BotTag : MonoBehaviour { }

    internal static class Game
    {
        private static readonly FieldInfo CharacterPrefabField = AccessTools.Field(typeof(PlayerManager), "characterPrefab");
        private static readonly FieldInfo BodyAnimatorField = AccessTools.Field(typeof(FirstPersonController), "animator");
        private static readonly FieldInfo NtAuthority = AccessTools.Field(typeof(NetworkTransform), "_clientAuthoritative");
        private static readonly FieldInfo NaAuthority = AccessTools.Field(typeof(NetworkAnimator), "_clientAuthoritative");
        private static KillCam killCam;
        private static float nextKillCamFind;

        // Your own player. Your spawner and the game's Settings both point at it, but Settings can briefly point at
        // someone else's player (the game fills it in from any player when it's empty), so only an owned one counts.
        public static FirstPersonController LocalPlayer
        {
            get
            {
                var ci = ClientInstance.Instance;
                var p = ci != null && ci.PlayerSpawner != null ? ci.PlayerSpawner.player : null;
                if (p != null && p.IsOwner) return p;
                var s = Settings.Instance;
                if (s != null && s.localPlayer != null && s.localPlayer.IsOwner) return s.localPlayer;
                return null;
            }
        }

        // The Steam id of whoever hosts the game you're in: you if you're the server, otherwise the lobby owner.
        public static ulong HostSteamId
        {
            get
            {
                if (InstanceFinder.IsServer) return Net.Me;
                try
                {
                    var l = SteamLobby.Instance;
                    return l != null && l.CurrentLobbyID != 0 ? SteamMatchmaking.GetLobbyOwner(new CSteamID(l.CurrentLobbyID)).m_SteamID : 0;
                }
                catch { return 0; }
            }
        }

        public static bool InExploration { get { var l = SteamLobby.Instance; return l != null && l.isInExplorationMap; } }

        // ---- the players in your game

        public static IEnumerable<ClientInstance> Clients
        {
            get
            {
                if (ClientInstance.playerInstances == null) yield break;
                foreach (var c in ClientInstance.playerInstances.Values) if (c != null) yield return c;
            }
        }

        // called every frame, so a plain loop (the iterator above allocates)
        public static ClientInstance ClientOf(ulong steamId)
        {
            var all = ClientInstance.playerInstances;
            if (all == null) return null;
            foreach (var c in all.Values) if (c != null && c.PlayerSteamID == steamId) return c;
            return null;
        }

        public static bool InSession(ulong steamId) { return steamId != 0 && ClientOf(steamId) != null; }

        // In your game, or at least in your Steam lobby: a player who just joined is in the lobby before their
        // player shows up in the game.
        public static bool InGame(ulong steamId)
        {
            if (InSession(steamId)) return true;
            if (steamId == 0) return false;
            try
            {
                var l = SteamLobby.Instance;
                if (l == null || l.CurrentLobbyID == 0) return false;
                var lobby = new CSteamID(l.CurrentLobbyID);
                int n = SteamMatchmaking.GetNumLobbyMembers(lobby);
                for (int i = 0; i < n; i++) if (SteamMatchmaking.GetLobbyMemberByIndex(lobby, i).m_SteamID == steamId) return true;
            }
            catch { }
            return false;
        }

        // The player's body. The host's game knows everyone's (their spawner points at it); a client's game only
        // knows the bodies as objects in the scene, so on a client they're looked up by who they belong to.
        public static FirstPersonController PlayerOf(ulong steamId)
        {
            var c = ClientOf(steamId);
            if (c == null) return null;
            var p = c.PlayerSpawner != null ? c.PlayerSpawner.player : null;
            if (p != null) return p;
            FirstPersonController f;
            if (bodies.TryGetValue(steamId, out f) && f != null && SteamOf(f.GetComponent<PlayerHealth>()) == steamId) return f;
            if (Time.unscaledTime < nextBodyScan) return null;
            nextBodyScan = Time.unscaledTime + 0.3f;
            ScanBodies();
            return bodies.TryGetValue(steamId, out f) && f != null ? f : null;
        }

        private static readonly Dictionary<ulong, FirstPersonController> bodies = new Dictionary<ulong, FirstPersonController>();
        private static float nextBodyScan;
        private static readonly List<ulong> gone = new List<ulong>();

        // Every body in the scene, by owner. A body switched off for a moment isn't found, so the ones already
        // known are kept until they're gone.
        private static void ScanBodies()
        {
            gone.Clear();
            foreach (var kv in bodies) if (kv.Value == null) gone.Add(kv.Key);
            foreach (var k in gone) bodies.Remove(k);
            foreach (var f in UnityEngine.Object.FindObjectsOfType<FirstPersonController>())
            {
                if (f == null || IsBot(f)) continue;
                ulong id = SteamOf(f.GetComponent<PlayerHealth>());
                if (id != 0) bodies[id] = f;
            }
        }

        public static ulong SteamOf(PlayerHealth ph)
        {
            try
            {
                var pv = ph != null ? ph.sync___get_value_playerValues() : null;
                var c = pv != null ? pv.sync___get_value_playerClient() : null;
                return c != null ? c.PlayerSteamID : 0;
            }
            catch { return 0; }
        }

        public static string NameOf(ulong steamId)
        {
            // their own Steam name, never a nickname (RealNames)
            string real;
            if (RealNames.TryGet(steamId, out real)) return real;
            var c = ClientOf(steamId);
            if (c != null && !string.IsNullOrEmpty(c.PlayerName)) return c.PlayerName;
            try { return SteamFriends.GetFriendPersonaName(new CSteamID(steamId)); } catch { return "player"; }
        }
        public static bool OthersPresent { get { return ClientInstance.playerInstances != null && ClientInstance.playerInstances.Count > 1; } }

        // Whether a scenario can start, from the main menu (it opens a map first) or from explore mode.
        public static bool CanTrain(out string why)
        {
            why = null;
            if (OthersPresent) { why = "only works when you're alone in the lobby"; return false; }
            if (InMainMenu) return CanEnterExplore(out why);
            if (!InstanceFinder.IsServer || !InExploration) { why = "go back to the main menu or open a map in explore mode"; return false; }
            if (Duels.DuelSession.Active) { why = "end the duel first"; return false; }
            if (LocalPlayer == null) { why = "spawn in first"; return false; }
            return true;
        }

        // ---- getting into a map from the main menu

        // Typing in a text box (chat, a lobby code), so keys mean letters. The game's own chat flag can stay on in the
        // home screen where its chat box is always showing, so there only a focused text box counts.
        public static bool Typing
        {
            get
            {
                var es = UnityEngine.EventSystems.EventSystem.current;
                var go = es != null ? es.currentSelectedGameObject : null;
                if (go != null)
                {
                    var tmp = go.GetComponent<TMPro.TMP_InputField>();
                    if (tmp != null && tmp.isFocused) return true;
                    var ui = go.GetComponent<UnityEngine.UI.InputField>();
                    if (ui != null && ui.isFocused) return true;
                }
                var pm = PauseManager.Instance;
                return pm != null && pm.chatting && !InMainMenu;
            }
        }

        // asked many times a frame: a scene's name is a new string each time, so it's only read when the scene changes
        public static bool InMainMenu
        {
            get
            {
                var s = SceneManager.GetActiveScene();
                if (s.handle != menuCheckedFor) { menuCheckedFor = s.handle; inMainMenu = s.name == "MainMenu"; }
                return inMainMenu;
            }
        }
        private static int menuCheckedFor = int.MinValue;
        private static bool inMainMenu;
        private static float enteringUntil;

        public static bool CanEnterExplore(out string why)
        {
            why = null;
            if (SteamLobby.Instance == null || MapsManager.Instance == null) { why = "the game isn't ready yet"; return false; }
            if (!InstanceFinder.IsOffline && !InstanceFinder.IsServer) { why = "only the lobby host can start"; return false; }
            return true;
        }

        // Opens a map in explore mode, the way the map list does. The arena is far above it, so any map will do.
        // (the route trainer opens a map of the cup pool instead: map)
        public static bool EnterExplore(string map = null)
        {
            if (!CanEnterExplore(out var why))
            {
                Notify(why);
                return false;
            }
            if (Time.unscaledTime < enteringUntil)
            {
                Plugin.Log.LogInfo("Already opening a map (" + EnterState() + ")");
                return false;
            }
            if (MapsManager.Instance.allMaps == null)
            {
                Notify("the game isn't ready yet");
                return false;
            }
            string strafthMap = map ?? StrafthMap;
            if (strafthMap == null)
            {
                Notify("no map to open");
                return false;
            }
            enteringUntil = Time.unscaledTime + 20f;
            enterMap = map;
            EnteringMap = strafthMap;
            EnterSceneSent = false;
            if (!reopening) { enterStartedAt = Time.unscaledTime; reopened = false; }
            Lobby.MakeRoom();
            // (a route map is a visit of its own, not STRAFTH's box map, even when it's the same map)
            if (map == null)
            {
                HookVisit();
                visitAskedAt = Time.unscaledTime;
            }
            SteamLobby.Instance.EnterExplorationMap(strafthMap);
            return true;
        }

        // From one explore map straight to another (the host alone): the scene load the map list starts, without going
        // back to the main menu first. (Not through SceneMotor.EnterScene: that unloads the main menu first, which
        // isn't loaded on a map, and the error stops it.)
        public static bool SwitchExplore(string map)
        {
            if (SceneMotor.Instance == null || !InstanceFinder.IsServer) { Notify("go back to the main menu to open the map"); return false; }
            if (OthersPresent) { Notify("only works when you're alone in the lobby"); return false; }
            try
            {
                var owner = LobbyController.Instance != null && LobbyController.Instance.LocalPlayerController != null ? LobbyController.Instance.LocalPlayerController.Owner : null;
                if (owner == null) { Notify("go back to the main menu to open the map"); return false; }
                var data = new FishNet.Managing.Scened.SceneLoadData(map);
                data.PreferredActiveScene = new FishNet.Managing.Scened.SceneLookupData { Name = map };
                data.ReplaceScenes = FishNet.Managing.Scened.ReplaceOption.All;
                InstanceFinder.SceneManager.LoadConnectionScenes(owner, data);
                Plugin.Log.LogInfo("Switching to " + map);
                return true;
            }
            catch (Exception e) { Notify("couldn't open the map (" + e.Message + ")"); return false; }
        }

        // The same explore map loaded again from scratch (a new copy replacing the open one), everything on it as it was
        // when it was first opened.
        public static bool ReloadExplore(string map)
        {
            if (SceneMotor.Instance == null || !InstanceFinder.IsServer || OthersPresent) return false;
            try
            {
                var owner = LobbyController.Instance != null && LobbyController.Instance.LocalPlayerController != null ? LobbyController.Instance.LocalPlayerController.Owner : null;
                if (owner == null) return false;
                var data = new FishNet.Managing.Scened.SceneLoadData(map);
                data.PreferredActiveScene = new FishNet.Managing.Scened.SceneLookupData { Name = map };
                data.ReplaceScenes = FishNet.Managing.Scened.ReplaceOption.All;
                data.Options.AllowStacking = true;
                InstanceFinder.SceneManager.LoadConnectionScenes(owner, data);
                Plugin.Log.LogInfo("Reloading " + map);
                return true;
            }
            catch (Exception e) { Plugin.Log.LogInfo("Couldn't reload the map (" + e.Message + ")"); return false; }
        }

        public static GameObject CharacterPrefab()
        {
            var ci = ClientInstance.Instance;
            if (ci == null || ci.PlayerSpawner == null || CharacterPrefabField == null) return null;
            return CharacterPrefabField.GetValue(ci.PlayerSpawner) as GameObject;
        }

        public static Animator BodyAnimator(FirstPersonController c)
        {
            if (c == null || BodyAnimatorField == null) return null;
            return BodyAnimatorField.GetValue(c) as Animator;
        }

        public static KillCam KillCam
        {
            get
            {
                if (killCam == null && Time.unscaledTime >= nextKillCamFind)
                {
                    // a search of the whole scene: at most once a second while there isn't one
                    nextKillCamFind = Time.unscaledTime + 1f;
                    var go = GameObject.Find("Main Camera");
                    if (go != null) killCam = go.GetComponent<KillCam>();
                }
                return killCam;
            }
        }

        public static void MakeServerAuthoritative(GameObject go)
        {
            if (NtAuthority != null)
                foreach (var nt in go.GetComponentsInChildren<NetworkTransform>(true)) NtAuthority.SetValue(nt, false);
            if (NaAuthority != null)
                foreach (var na in go.GetComponentsInChildren<NetworkAnimator>(true)) NaAuthority.SetValue(na, false);
        }

        public static bool IsBot(Component c) { return c != null && c.transform.root.GetComponent<BotTag>() != null; }

        public static void Notify(string msg)
        {
            try { if (PauseManager.Instance != null) PauseManager.Instance.WriteOfflineLog("STRAFTH: " + msg); } catch { }
            Plugin.Log.LogInfo(msg);
        }

        // fields looked up by type and name, once each
        private static readonly Dictionary<Type, Dictionary<string, FieldInfo>> fields = new Dictionary<Type, Dictionary<string, FieldInfo>>();

        // Sets a field by name if the object has it, converting between int, float and bool. Called every second on the
        // arena's guns, so the lookups are cached and nothing is allocated after the first time.
        public static void SetField(object target, string name, object value)
        {
            if (target == null) return;
            var type = target.GetType();
            Dictionary<string, FieldInfo> byName;
            if (!fields.TryGetValue(type, out byName)) { byName = new Dictionary<string, FieldInfo>(); fields[type] = byName; }
            FieldInfo f;
            if (!byName.TryGetValue(name, out f)) { f = AccessTools.Field(type, name); byName[name] = f; }
            if (f == null) return;
            try
            {
                object v = value;
                if (f.FieldType != value.GetType())
                {
                    if (f.FieldType == typeof(int)) v = Convert.ToInt32(value, CultureInfo.InvariantCulture);
                    else if (f.FieldType == typeof(float)) v = Convert.ToSingle(value, CultureInfo.InvariantCulture);
                    else if (f.FieldType == typeof(bool)) v = Convert.ToBoolean(value, CultureInfo.InvariantCulture);
                    else return;
                }
                f.SetValue(target, v);
            }
            catch { }
        }

        private static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            foreach (char ch in s.ToLowerInvariant()) if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            return sb.ToString();
        }

        private static int Distance(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
                for (int j = 1; j <= b.Length; j++)
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            return d[a.Length, b.Length];
        }

        public static GameObject FindWeapon(string wanted)
        {
            try
            {
                SpawnerManager.PopulateAllWeapons();
            }
            catch
            {
            }
            string text = Norm(wanted);
            if (text.Length == 0)
            {
                return null;
            }
            GameObject result = null;
            int num = 0;
            foreach (KeyValuePair<string, GameObject> item in SpawnerManager.NameToWeaponDict)
            {
                if (!(item.Value == null))
                {
                    ItemBehaviour component = item.Value.GetComponent<ItemBehaviour>();
                    string text2 = Norm(item.Key);
                    string text3 = Norm((component != null) ? component.weaponName : null);
                    int num2 = 0;
                    if (text2 == text || text3 == text)
                    {
                        num2 = 4;
                    }
                    else if ((text3.Length > 0 && text3.StartsWith(text)) || text2.StartsWith(text))
                    {
                        num2 = 3;
                    }
                    else if ((text3.Length > 0 && text3.Contains(text)) || text2.Contains(text))
                    {
                        num2 = 2;
                    }
                    else if ((text3.Length > 2 && Distance(text3, text) <= 2) || Distance(text2, text) <= 2)
                    {
                        num2 = 1;
                    }
                    if (num2 > num)
                    {
                        num = num2;
                        result = item.Value;
                    }
                }
            }
            if (num < 2 && text == "revolver")
            {
                foreach (KeyValuePair<string, GameObject> item2 in SpawnerManager.NameToWeaponDict)
                {
                    Weapon weapon = ((item2.Value != null) ? item2.Value.GetComponent<Weapon>() : null);
                    if (weapon != null && weapon.revolverShake && !weapon.requireBothHands)
                    {
                        result = item2.Value;
                        break;
                    }
                }
            }
            if (num < 2 && text.Length < 5 && text != "revolver")
            {
                result = null;
            }
            return result;
        }


        private static readonly Regex Tags = new Regex("<[^<>]*>");


        public static string EnteringMap;


        public static bool EnterSceneSent;


        private static float enterReadyAt = -1f;


        private static float enterResendAt;


        private static int enterResends;


        // A map opened from the menu that never starts loading (the lobby is made, the map isn't): after a while the
        // lobby is left and the map opened once more, the same as hosting a lobby by hand and leaving it, which got
        // it going again. Once per opening.
        private static float enterStartedAt = -1f,reopenAt = -1f;
        private static bool reopened,reopening;
        private const float StuckAfter = 12f;

        // the map asked for last (null: STRAFTH's own), opened again when the first try got stuck
        private static string enterMap;

        private static void TickStuck()
        {
            if (!InMainMenu) { enterStartedAt = -1f; reopenAt = -1f; return; }
            if (enterStartedAt < 0f) return;
            if (reopenAt > 0f)
            {
                if (Time.unscaledTime < reopenAt) return;
                reopenAt = -1f;
                enteringUntil = 0f;
                reopening = true;
                try { if (!EnterExplore(enterMap)) enterStartedAt = -1f; }
                finally { reopening = false; }
                return;
            }
            var lobby = SteamLobby.Instance;
            // the map is loading (slow on some pcs): leave it be
            if (EnterSceneSent) { enterStartedAt = -1f; return; }
            if (reopened || Time.unscaledTime - enterStartedAt < StuckAfter || lobby == null || !lobby.inSteamLobby) return;
            if (Time.unscaledTime > enteringUntil + 40f) { enterStartedAt = -1f; return; }
            reopened = true;
            Plugin.Log.LogInfo("The map didn't start loading (" + EnterState() + "), leaving the lobby and opening it again");
            try { lobby.LeaveLobby(); }
            catch (Exception e) { Plugin.Log.LogWarning("Leaving the lobby failed: " + e.Message); }
            reopenAt = Time.unscaledTime + 2f;
        }

        // where opening a map from the menu is at, for the log
        public static string EnterState()
        {
            try
            {
                var lobby = SteamLobby.Instance;
                return "lobby " + (lobby != null && lobby.inSteamLobby) + ", server " + InstanceFinder.IsServer + ", client " + InstanceFinder.IsClient +
                    ", scene motor " + (SceneMotor.Instance != null) + ", map sent " + EnterSceneSent + ", menu " + InMainMenu +
                    ", players " + (ClientInstance.playerInstances != null ? ClientInstance.playerInstances.Count : -1);
            }
            catch (Exception e) { return "unknown: " + e.Message; }
        }

        public static bool CanResendEnter
        {
            get
            {
                SteamLobby lobby = SteamLobby.Instance;
                LobbyController controller = LobbyController.Instance;
                if (lobby != null && lobby.inSteamLobby && SceneMotor.Instance != null && InMainMenu && !EnterSceneSent && !string.IsNullOrEmpty(EnteringMap) && InstanceFinder.IsServer && InstanceFinder.IsClient && controller != null)
                {
                    return controller.LocalPlayerController != null;
                }
                return false;
            }
        }


        public static string StrafthMap
        {
            get
            {
                MapsManager maps = MapsManager.Instance;
                if (maps == null || maps.allMaps == null)
                {
                    return null;
                }
                Map[] allMaps = maps.allMaps;
                foreach (Map map in allMaps)
                {
                    if (map != null && map.isUnlocked && !map.isAltMap)
                    {
                        return map.mapName;
                    }
                }
                return null;
            }
        }


        // Whether this map visit is STRAFTH's: opened by STRAFTH (EnterExplore, the map loading within a minute of it),
        // or the host's visit was and told you so. A map opened through the game's own explore mode isn't, so
        // arena_00 can be explored like any other map. Back in the main menu it's forgotten.
        public static bool StrafthVisit;
        private static float visitAskedAt = -100f;
        private static bool visitHooked;

        private static void HookVisit()
        {
            if (visitHooked) return;
            visitHooked = true;
            SceneManager.activeSceneChanged += (a, b) =>
                StrafthVisit = b.name != "MainMenu" && Time.unscaledTime - visitAskedAt < 60f;
        }

        // From the host: their visit is STRAFTH's. True when that's news (so the caller can send you to the box).
        public static bool JoinVisit()
        {
            if (StrafthVisit || InMainMenu) return false;
            // a guest's visit ends with the next map like the host's (it used to stay on into normal matches)
            HookVisit();
            visitAskedAt = Time.unscaledTime;
            StrafthVisit = true;
            return true;
        }

        // On STRAFTH's map in explore mode, whoever's visit it is (for a guest told about the host's visit).
        public static bool OnStrafthMapScene
        {
            get
            {
                if (!InExploration || InMainMenu) return false;
                string m = StrafthMap;
                return m != null && SceneManager.GetActiveScene().name == m;
            }
        }

        public static bool OnStrafthMap { get { return StrafthVisit && OnStrafthMapScene; } }


        public static string PlainName(ulong steamId)
        {
            string name = Tags.Replace(NameOf(steamId) ?? "", "").Trim();
            if (name.Length <= 0)
            {
                return "player";
            }
            return name;
        }


        private static void EnterSceneRan()
        {
            EnterSceneSent = true;
        }


        public static void PatchEnterScene()
        {
            foreach (MethodInfo method in Patcher.Find((Type t, MethodInfo m) => t == typeof(SceneMotor) && m.Name.StartsWith("RpcLogic___EnterScene", StringComparison.Ordinal)))
            {
                Patcher.Patch(method, typeof(Game), null, "EnterSceneRan");
            }
        }


        public static void TickEnter()
        {
            TickStuck();
            if (Time.unscaledTime > enteringUntil + 10f || !CanResendEnter)
            {
                enterReadyAt = -1f;
            }
            else if (enterReadyAt < 0f)
            {
                enterReadyAt = Time.unscaledTime;
                enterResendAt = Time.unscaledTime + 1f;
                enterResends = 0;
            }
            else if (enterResends < 5 && !(Time.unscaledTime < enterResendAt))
            {
                enterResends++;
                enterResendAt = Time.unscaledTime + 3f;
                Plugin.Log.LogInfo("The map didn't start loading, asking again (" + enterResends + ")");
                try
                {
                    SceneMotor.Instance.EnterScene(EnteringMap);
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogWarning("Map load resend failed: " + ex.Message);
                }
            }
        }


        public static bool RetryLobby()
        {
            SteamLobby lobby = SteamLobby.Instance;
            if (lobby == null || lobby.inSteamLobby || !InMainMenu)
            {
                return false;
            }
            try
            {
                lobby.CreateLobbyDirect();
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Lobby retry failed: " + ex.Message);
                return false;
            }
        }


        private static void LobbyCreatedPrefix(LobbyCreated_t callback)
        {
            if (callback.m_eResult != EResult.k_EResultOK)
            {
                Plugin.Log.LogWarning("Steam couldn't make the lobby: " + callback.m_eResult);
            }
        }


        public static float GetFloat(object target, string name)
        {
            if (target == null)
            {
                return 0f;
            }
            Type type = target.GetType();
            if (!fields.TryGetValue(type, out var value))
            {
                value = new Dictionary<string, FieldInfo>();
                fields[type] = value;
            }
            if (!value.TryGetValue(name, out var value2))
            {
                value2 = (value[name] = AccessTools.Field(type, name));
            }
            if (value2 == null)
            {
                return 0f;
            }
            try
            {
                object value3 = value2.GetValue(target);
                if (value3 is float result)
                {
                    return result;
                }
                if (value3 is int)
                {
                    return (int)value3;
                }
            }
            catch
            {
            }
            return 0f;
        }
    }
}
