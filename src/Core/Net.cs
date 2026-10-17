// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Steamworks;
using UnityEngine;

namespace Strafth
{
    // Short text messages between players in your game who also run STRAFTH, sent over Steam on a channel of
    // our own, so the game's own networking never sees them. Only players in the current game are listened to.
    // A message is a kind plus a few fields: "spawn|2". Fields can't contain '|'.
    internal sealed class Net : MonoBehaviour
    {
        private const int Channel = 74711;
        private const string Tag = "STRAFTH1";
        private static readonly Dictionary<string, Action<ulong, string[]>> handlers = new Dictionary<string, Action<ulong, string[]>>();
        private static readonly Queue<KeyValuePair<ulong, string>> local = new Queue<KeyValuePair<ulong, string>>();
        private static readonly IntPtr[] inbox = new IntPtr[64];
        // kept so Steam keeps calling it (a callback nobody holds gets collected)
        private static Callback<SteamNetworkingMessagesSessionRequest_t> sessionRequest;
        private static ulong me;
        private static bool ready,failed;
        // one buffer for every message read, nothing new made per message
        private static readonly byte[] readBuf = new byte[4096];

        // Your own Steam id, 0 if Steam isn't up.
        public static ulong Me
        {
            get
            {
                if (me == 0) try { me = SteamUser.GetSteamID().m_SteamID; } catch { }
                return me;
            }
        }

        public static void On(string kind, Action<ulong, string[]> handler) { handlers[kind] = handler; }

        // Sends to one player. Sending to yourself is handled locally, on the next frame like any other message.
        public static void Send(ulong to, string kind, params object[] fields)
        {
            var sb = new StringBuilder(Tag).Append('|').Append(kind);
            foreach (var f in fields) sb.Append('|').Append(Convert.ToString(f, System.Globalization.CultureInfo.InvariantCulture));
            string msg = sb.ToString();
            if (to == Me) { local.Enqueue(new KeyValuePair<ulong, string>(to, msg)); return; }
            if (!Ready()) return;
            var data = Encoding.UTF8.GetBytes(msg);
            var handle = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                var id = new SteamNetworkingIdentity();
                id.SetSteamID64(to);
                var r = SteamNetworkingMessages.SendMessageToUser(ref id, handle.AddrOfPinnedObject(), (uint)data.Length, Constants.k_nSteamNetworkingSend_Reliable | Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession, Channel);
                if (r != EResult.k_EResultOK) Plugin.Log.LogWarning("Message " + kind + " to " + to + " not sent: " + r);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Message " + kind + " not sent: " + e.Message); }
            finally { handle.Free(); }
        }

        // Sends without waiting or resending: for a stream where a late message is worth nothing (positions).
        // Lost ones stay lost, and they can arrive out of order.
        public static void SendFast(ulong to, string kind, string[] fields)
        {
            if (to == Me || !Ready()) return;
            var sb = new StringBuilder(Tag).Append('|').Append(kind);
            foreach (var f in fields) sb.Append('|').Append(f);
            var data = Encoding.UTF8.GetBytes(sb.ToString());
            var handle = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                var id = new SteamNetworkingIdentity();
                id.SetSteamID64(to);
                SteamNetworkingMessages.SendMessageToUser(ref id, handle.AddrOfPinnedObject(), (uint)data.Length, Constants.k_nSteamNetworkingSend_UnreliableNoDelay | Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession, Channel);
            }
            catch { }
            finally { handle.Free(); }
        }

        public static void SendAll(IEnumerable<ulong> to, string kind, params object[] fields)
        {
            foreach (var id in to) Send(id, kind, fields);
        }

        private static bool Ready()
        {
            if (ready) return true;
            if (failed || Me == 0) return false;
            try
            {
                // someone in our game opening a channel to us is let in, anyone else is ignored
                sessionRequest = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(r =>
                {
                    var id = r.m_identityRemote;
                    if (Game.InGame(id.GetSteamID64())) SteamNetworkingMessages.AcceptSessionWithUser(ref id);
                });
                // messages go through Steam's relays when a direct connection isn't possible
                try { SteamNetworkingUtils.InitRelayNetworkAccess(); } catch { }
                ready = true;
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogWarning("Steam messages are unavailable, duels won't work: " + e.Message);
            }
            return ready;
        }

        private void Update()
        {
            while (local.Count > 0)
            {
                var m = local.Dequeue();
                Dispatch(m.Key, m.Value);
            }
            if (!Ready()) return;
            int n;
            try { n = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, inbox, inbox.Length); }
            catch { return; }
            for (int i = 0; i < n; i++)
            {
                string line = null;
                ulong from = 0;
                try
                {
                    var msg = SteamNetworkingMessage_t.FromIntPtr(inbox[i]);
                    from = msg.m_identityPeer.GetSteamID64();
                    if (msg.m_cbSize > 0 && msg.m_cbSize < 4096)
                    {
                        Marshal.Copy(msg.m_pData, readBuf, 0, msg.m_cbSize);
                        line = Encoding.UTF8.GetString(readBuf, 0, msg.m_cbSize);
                    }
                }
                catch { }
                finally { SteamNetworkingMessage_t.Release(inbox[i]); }
                if (line != null && Game.InGame(from)) Dispatch(from, line);
            }
        }

        private static void Dispatch(ulong from, string text)
        {
            var parts = text.Split('|');
            if (parts.Length < 2 || parts[0] != Tag) return;
            Action<ulong, string[]> h;
            if (!handlers.TryGetValue(parts[1], out h)) return;
            var fields = new string[parts.Length - 2];
            Array.Copy(parts, 2, fields, 0, fields.Length);
            try { h(from, fields); }
            catch (Exception e) { Plugin.Log.LogError("Message " + parts[1] + " failed: " + e); }
        }
    }
}
