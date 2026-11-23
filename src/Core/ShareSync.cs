// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections;
using System.Globalization;
using System.Text;
using Steamworks;
using UnityEngine;
using UnityEngine.Networking;

namespace Strafth
{
    // "share my aim scores" and "share my route times" on strafth.com: off also hides what's already there (kept, not
    // deleted), on again brings it back. strafth.com keeps the setting, so a reinstall can't turn it back on: it's
    // asked for once when the game starts, and sent only when the player flips a switch (tried again until it lands).
    internal sealed class ShareSync : MonoBehaviour
    {
        private static ShareSync me;
        private static bool asked, busy, pending;

        private void Awake() { me = this; }

        private void Update()
        {
            if (asked || Net.Me == 0) return;
            asked = true;
            if (Ban.Banned) return;
            StartCoroutine(Send(false));
        }

        // a switch was flipped: tell strafth.com
        public static void Changed()
        {
            if (me == null || Net.Me == 0) return;
            if (busy) { pending = true; return; }
            me.StartCoroutine(Send(true));
        }

        private static IEnumerator Send(bool set)
        {
            busy = true;
            for (int tries = 0; tries < 5; tries++)
            {
                if (tries > 0) yield return new WaitForSecondsRealtime(5f * tries);
                string token = AimTrainer.Leaderboard.PcToken();
                string ticket = null;
                HAuthTicket handle = HAuthTicket.Invalid;
                yield return AimTrainer.Leaderboard.WebTicket((t, h) => { ticket = t; handle = h; });
                var sb = new StringBuilder("{");
                AimTrainer.Leaderboard.JsonField(sb, "steam", Net.Me.ToString(CultureInfo.InvariantCulture), true);
                AimTrainer.Leaderboard.JsonField(sb, "token", token, true);
                if (set)
                {
                    AimTrainer.Leaderboard.JsonField(sb, "aim", Cfg.ShareScores.Value ? "false" : "true", false);
                    AimTrainer.Leaderboard.JsonField(sb, "routes", Routes.RouteTrainer.ShareTimes.Value ? "false" : "true", false);
                }
                if (ticket != null)
                {
                    AimTrainer.Leaderboard.JsonField(sb, "steamticket", ticket, true);
                    uint app = 0u;
                    try { app = SteamUtils.GetAppID().m_AppId; } catch (System.Exception fail) { Plugin.WarnOnce("ShareSync.Send", fail); }
                    AimTrainer.Leaderboard.JsonField(sb, "appid", app.ToString(CultureInfo.InvariantCulture), false);
                }
                sb.Length--;
                sb.Append('}');
                string reply = null;
                long code = 0;
                using (var req = new UnityWebRequest(AimTrainer.Leaderboard.Site + "/api/hide", "POST"))
                {
                    req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(sb.ToString()));
                    req.downloadHandler = new DownloadHandlerBuffer();
                    req.SetRequestHeader("Content-Type", "application/json");
                    req.timeout = 10;
                    yield return req.SendWebRequest();
                    code = req.responseCode;
                    reply = req.downloadHandler != null ? req.downloadHandler.text : null;
                }
                if (handle != HAuthTicket.Invalid) AimTrainer.Leaderboard.DoneWithTicket(handle);
                if (reply != null && reply.Contains("\"ok\":true"))
                {
                    // starting up: what strafth.com has wins (unless nothing was ever posted, or a switch was flipped meanwhile)
                    if (!set && !pending && !reply.Contains("\"none\":true"))
                    {
                        Cfg.ShareScores.Value = !reply.Contains("\"aim\":true");
                        Routes.RouteTrainer.ShareTimes.Value = !reply.Contains("\"routes\":true");
                        if (Shell.IsOpen) Shell.I.Rebuild();
                    }
                    break;
                }
                // turned away (another install, no account): trying again won't help
                if (code >= 400 && code < 500) { Plugin.Log.LogInfo("Share: strafth.com said no (" + reply + ")"); break; }
            }
            busy = false;
            if (pending) { pending = false; me.StartCoroutine(Send(true)); }
        }
    }
}
