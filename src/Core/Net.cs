// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Steamworks;
using UnityEngine;
using System.Diagnostics;
using System.Globalization;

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
                KeyValuePair<ulong, string> keyValuePair = local.Dequeue();
                Dispatch(keyValuePair.Key, keyValuePair.Value);
            }
            if (!Ready())
            {
                return;
            }
            long timestamp = Stopwatch.GetTimestamp();
            int num;
            try
            {
                num = SteamNetworkingMessages.ReceiveMessagesOnChannel(74711, inbox, inbox.Length);
            }
            catch
            {
                return;
            }
            Slow("Steam message check", null, timestamp);
            for (int i = 0; i < num; i++)
            {
                string text = null;
                ulong num2 = 0uL;
                try
                {
                    SteamNetworkingMessage_t steamNetworkingMessage_t = SteamNetworkingMessage_t.FromIntPtr(inbox[i]);
                    num2 = steamNetworkingMessage_t.m_identityPeer.GetSteamID64();
                    if (steamNetworkingMessage_t.m_cbSize > 0 && steamNetworkingMessage_t.m_cbSize < 4096)
                    {
                        Marshal.Copy(steamNetworkingMessage_t.m_pData, readBuf, 0, steamNetworkingMessage_t.m_cbSize);
                        text = Encoding.UTF8.GetString(readBuf, 0, steamNetworkingMessage_t.m_cbSize);
                    }
                }
                catch
                {
                }
                finally
                {
                    SteamNetworkingMessage_t.Release(inbox[i]);
                }
                if (text != null && Game.InGame(num2))
                {
                    Dispatch(num2, text);
                }
            }
        }

        private static void Dispatch(ulong from, string text)
        {
            string[] array = text.Split('|');
            if (array.Length >= 2 && !(array[0] != "STRAFTH1") && handlers.TryGetValue(array[1], out var value))
            {
                string[] array2 = new string[array.Length - 2];
                Array.Copy(array, 2, array2, 0, array2.Length);
                long timestamp = Stopwatch.GetTimestamp();
                try
                {
                    value(from, array2);
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogError("Message " + array[1] + " failed: " + ex);
                }
                Slow("Message ", array[1], timestamp);
            }
        }


        private static float nextSlowNote;


        // a warning when something took 20 ms or more (at most every 5 s); the text is only put together then
        private static void Slow(string what, string kind, long since)
        {
            double num = (double)(Stopwatch.GetTimestamp() - since) * 1000.0 / (double)Stopwatch.Frequency;
            if (!(num < 20.0) && !(Time.unscaledTime < nextSlowNote))
            {
                nextSlowNote = Time.unscaledTime + 5f;
                Plugin.Log.LogWarning(what + kind + " took " + num.ToString("0", CultureInfo.InvariantCulture) + " ms");
            }
        }
    }
}
