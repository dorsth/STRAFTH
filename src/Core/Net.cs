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
        // players whose channel to us came in while a take was running: let in when it's over (see Quiet)
        private static readonly List<ulong> waiting = new List<ulong>();
        private static float nextCheck;

        // No take is running for you: in the main menu, in explore mode (every STRAFTH mode is), dead, not spawned yet,
        // or before the go. Opening a channel with a player makes Steam hold the game up for about 0.4 seconds
        // (measured: 447 ms in the middle of a take when a player with STRAFTH joined), so a channel is only opened
        // or let in at a moment like this. Players who are already connected are not affected.
        public static bool Quiet
        {
            get
            {
                if (Game.InMainMenu || Game.InExploration) return true;
                var p = Game.LocalPlayer;
                return p == null || !p.canMove;
            }
        }

        // Your own Steam id, 0 if Steam isn't up.
        public static ulong Me
        {
            get
            {
                if (me == 0) try { me = SteamUser.GetSteamID().m_SteamID; } catch (System.Exception fail) { Plugin.WarnOnce("Net.Me", fail); }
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
            catch (System.Exception fail) { Plugin.WarnOnce("Net.SendFast", fail); }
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
                    ulong from = id.GetSteamID64();
                    if (!Game.InGame(from)) return;
                    if (Quiet) SteamNetworkingMessages.AcceptSessionWithUser(ref id);
                    else if (!waiting.Contains(from)) waiting.Add(from);
                });
                // messages go through Steam's relays when a direct connection isn't possible
                try { SteamNetworkingUtils.InitRelayNetworkAccess(); } catch (System.Exception fail) { Plugin.WarnOnce("Net.Ready", fail); }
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
                KeyValuePair<ulong, string> mine = local.Dequeue();
                Dispatch(mine.Key, mine.Value);
            }
            if (!Ready())
            {
                return;
            }
            // the players who knocked during the take
            if (waiting.Count > 0 && Quiet)
            {
                foreach (ulong from in waiting)
                {
                    if (!Game.InGame(from)) continue;
                    try
                    {
                        var id = new SteamNetworkingIdentity();
                        id.SetSteamID64(from);
                        SteamNetworkingMessages.AcceptSessionWithUser(ref id);
                    }
                    catch (System.Exception fail) { Plugin.WarnOnce("Net.Update", fail); }
                }
                waiting.Clear();
            }
            // Steam is asked for messages every frame where they have to be quick (a STRAFTH mode, explore), and ten
            // times a second in a normal match, where the only messages are who has STRAFTH
            if (!(Duels.DuelSession.Active || Game.InExploration))
            {
                if (Time.unscaledTime < nextCheck) return;
                nextCheck = Time.unscaledTime + 0.1f;
            }
            long timestamp = Stopwatch.GetTimestamp();
            int count;
            try
            {
                count = SteamNetworkingMessages.ReceiveMessagesOnChannel(74711, inbox, inbox.Length);
            }
            catch
            {
                return;
            }
            Slow("Steam message check", null, timestamp);
            for (int i = 0; i < count; i++)
            {
                string message = null;
                ulong sender = 0uL;
                try
                {
                    SteamNetworkingMessage_t msg = SteamNetworkingMessage_t.FromIntPtr(inbox[i]);
                    sender = msg.m_identityPeer.GetSteamID64();
                    if (msg.m_cbSize > 0 && msg.m_cbSize < 4096)
                    {
                        Marshal.Copy(msg.m_pData, readBuf, 0, msg.m_cbSize);
                        message = Encoding.UTF8.GetString(readBuf, 0, msg.m_cbSize);
                    }
                }
                catch (System.Exception fail) { Plugin.WarnOnce("Net.Update", fail); }
                finally
                {
                    SteamNetworkingMessage_t.Release(inbox[i]);
                }
                if (message != null && Game.InGame(sender))
                {
                    Dispatch(sender, message);
                }
            }
        }

        private static void Dispatch(ulong from, string text)
        {
            string[] parts = text.Split('|');
            if (parts.Length >= 2 && !(parts[0] != "STRAFTH1") && handlers.TryGetValue(parts[1], out var handler))
            {
                string[] fields = new string[parts.Length - 2];
                Array.Copy(parts, 2, fields, 0, fields.Length);
                long timestamp = Stopwatch.GetTimestamp();
                try
                {
                    handler(from, fields);
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogError("Message " + parts[1] + " failed: " + ex);
                }
                Slow("Message ", parts[1], timestamp);
            }
        }

        private static float nextSlowNote;

        // a warning when something took 20 ms or more (at most every 5 s); the text is only put together then
        private static void Slow(string what, string kind, long since)
        {
            double ms = (double)(Stopwatch.GetTimestamp() - since) * 1000.0 / (double)Stopwatch.Frequency;
            if (!(ms < 20.0) && !(Time.unscaledTime < nextSlowNote))
            {
                nextSlowNote = Time.unscaledTime + 5f;
                Plugin.Log.LogWarning(what + kind + " took " + ms.ToString("0", CultureInfo.InvariantCulture) + " ms");
            }
        }
    }
}
