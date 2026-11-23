// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Steamworks;
using UnityEngine;

namespace Strafth.Social
{
    // Your Steam friends who are online, read from Steam when a page asks. Inviting and joining go the game's own
    // way (an invite to its lobby, which a vanilla player accepts like any other), so nothing here needs STRAFTH on
    // the other side.
    internal static class Friends
    {
        // the hidden status STRAFTH sets so friends' STRAFTH can tag you; vanilla shows nothing for it
        public const string PresenceKey = "strafth";

        public sealed class Friend
        {
            public ulong Id;
            public string Name;
            public bool InGame, HasStrafth, Joinable, InMyLobby;
            public ulong Lobby;
            // "in a match", "in a lobby", "in the menu", "online", "away"
            public string Status;
        }

        private static readonly HashSet<ulong> invited = new HashSet<ulong>();

        public static bool InLobby
        {
            get { var l = SteamLobby.Instance; return l != null && l.inSteamLobby && l.CurrentLobbyID != 0UL; }
        }

        // in STRAFTAT first (STRAFTH first among them), then online, by name; offline friends left out
        public static List<Friend> Online()
        {
            var list = new List<Friend>();
            try
            {
                uint app = SteamUtils.GetAppID().m_AppId;
                ulong mine = InLobby ? SteamLobby.Instance.CurrentLobbyID : 0UL;
                int n = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
                for (int i = 0; i < n; i++)
                {
                    var id = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
                    var state = SteamFriends.GetFriendPersonaState(id);
                    if (state == EPersonaState.k_EPersonaStateOffline) continue;
                    var f = new Friend { Id = id.m_SteamID, Name = SteamFriends.GetFriendPersonaName(id) };
                    FriendGameInfo_t game;
                    if (SteamFriends.GetFriendGamePlayed(id, out game) && game.m_gameID.AppID().m_AppId == app)
                    {
                        f.InGame = true;
                        f.Lobby = game.m_steamIDLobby.m_SteamID;
                        f.HasStrafth = !string.IsNullOrEmpty(SteamFriends.GetFriendRichPresence(id, PresenceKey));
                        f.Joinable = f.Lobby != 0UL && !string.IsNullOrEmpty(SteamFriends.GetFriendRichPresence(id, "connect"));
                        f.InMyLobby = mine != 0UL && f.Lobby == mine;
                        string raw = SteamFriends.GetFriendRichPresence(id, "raw_text") ?? "";
                        f.Status = f.InMyLobby ? "in your lobby"
                            : raw.StartsWith("In Match", StringComparison.Ordinal) ? "in a match"
                            : f.Lobby != 0UL ? "in a lobby" : "in the menu";
                    }
                    else f.Status = state == EPersonaState.k_EPersonaStateAway || state == EPersonaState.k_EPersonaStateSnooze ? "away" : "online";
                    list.Add(f);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Friends list: " + e.Message); }
            list.Sort((a, b) =>
            {
                if (a.InGame != b.InGame) return a.InGame ? -1 : 1;
                if (a.HasStrafth != b.HasStrafth) return a.HasStrafth ? -1 : 1;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        // what the friends page shows, as text: when it changes the page is built again
        public static string Signature(List<Friend> list)
        {
            var sb = new StringBuilder();
            sb.Append(InLobby ? 'L' : '-');
            foreach (var f in list)
                sb.Append(f.Id).Append(f.Name).Append(f.Status).Append(f.HasStrafth ? 'S' : '-').Append(f.Joinable ? 'J' : '-').Append(invited.Contains(f.Id) ? 'I' : '-').Append('|');
            return sb.ToString();
        }

        public static bool IsFriend(ulong id)
        {
            try { return SteamFriends.GetFriendRelationship(new CSteamID(id)) == EFriendRelationship.k_EFriendRelationshipFriend; }
            catch { return false; }
        }

        public static bool Invited(ulong id) { return invited.Contains(id); }

        // the invite the game's own friends list sends: the friend gets "join game" in Steam
        public static void Invite(ulong id)
        {
            if (!InLobby) return;
            try
            {
                SteamFriends.InviteUserToGame(new CSteamID(id), SteamLobby.Instance.CurrentLobbyID.ToString(CultureInfo.InvariantCulture));
                invited.Add(id);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Invite failed: " + e.Message); }
        }

        // join a friend's lobby the way the game does from its own friends list
        public static void Join(Friend f)
        {
            if (f == null || f.Lobby == 0UL || SteamLobby.Instance == null) return;
            try
            {
                if (Shell.I != null) Shell.I.Close(true);
                SteamLobby.Instance.JoinLobby(new CSteamID(f.Lobby));
            }
            catch (Exception e) { Plugin.Log.LogWarning("Join failed: " + e.Message); }
        }

        // Steam's own add friend window, over the game
        public static void AddFriend(ulong id)
        {
            try { SteamFriends.ActivateGameOverlayToUser("friendadd", new CSteamID(id)); }
            catch (Exception e) { Plugin.Log.LogWarning("Add friend failed: " + e.Message); }
        }

        public static string Name(ulong id)
        {
            try { return SteamFriends.GetFriendPersonaName(new CSteamID(id)); } catch { return null; }
        }

        // ---- Steam pictures, kept once Steam has them

        private static readonly Dictionary<ulong, Texture2D> faces = new Dictionary<ulong, Texture2D>();
        private static readonly Dictionary<ulong, float> faceRetry = new Dictionary<ulong, float>();

        public static Texture2D Face(ulong id, bool large)
        {
            ulong k = large ? id ^ 1UL << 63 : id;
            if (faces.TryGetValue(k, out var t) && t != null) return t;
            if (faceRetry.TryGetValue(k, out float next) && Time.unscaledTime < next) return null;
            faceRetry[k] = Time.unscaledTime + 1f;
            t = UI.Avatar(id, large);
            if (t != null) faces[k] = t;
            return t;
        }

        public static bool HasFace(ulong id, bool large) { return faces.ContainsKey(large ? id ^ 1UL << 63 : id); }

        // ---- telling friends' STRAFTH you have it: set once Steam is up

        private static bool presenceSet;
        private static float presenceNext;

        public static void Tick()
        {
            if (presenceSet || Time.unscaledTime < presenceNext) return;
            presenceNext = Time.unscaledTime + 2f;
            if (Net.Me == 0) return;
            try { SteamFriends.SetRichPresence(PresenceKey, Plugin.Version); presenceSet = true; }
            catch (System.Exception fail) { Plugin.WarnOnce("Friends.Tick", fail); }
        }
    }
}
