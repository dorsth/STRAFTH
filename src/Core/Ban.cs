// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using BepInEx;
using UnityEngine;
using UnityEngine.Networking;

namespace Strafth
{
    // Players banned from STRAFTH (for cheating): the menu, the aim trainer, duels and the leaderboards are off for
    // them. The list is in here and on strafth.com (asked once when the game starts, so a ban works without an
    // update); a ban seen once is remembered in the config folder. The game itself and other mods keep working.
    internal sealed class Ban : MonoBehaviour
    {
        // Steam id, reason. Keep in step with src/bans.js on the site.
        private static readonly Dictionary<ulong, string> List = new Dictionary<ulong, string>
        {
            { 76561199177625612UL, "cheating" },
        };

        private static string reason;
        private static bool asked;

        public static bool Banned { get { return Reason != null; } }

        public static string Reason
        {
            get
            {
                if (reason != null) return reason;
                ulong me = Net.Me;
                if (me != 0 && List.TryGetValue(me, out var r)) reason = r;
                else if (me != 0 && File.Exists(Marker(me))) reason = "cheating";
                return reason;
            }
        }

        public static string Message { get { return "STRAFTH is off for you: banned for " + Reason; } }

        // Says so and returns true when banned, for anything that's off.
        public static bool Stop()
        {
            if (!Banned) return false;
            Game.Notify(Message);
            return true;
        }

        private static string Marker(ulong me) { return Path.Combine(Paths.ConfigPath, Plugin.Guid + ".b" + (me % 9973).ToString(CultureInfo.InvariantCulture)); }

        private void Update()
        {
            if (asked || Net.Me == 0) return;
            asked = true;
            // its one job is done, no more updates
            enabled = false;
            if (Banned) { Plugin.Log.LogWarning(Message); return; }
            StartCoroutine(Ask(Net.Me));
        }

        private static IEnumerator Ask(ulong me)
        {
            var req = UnityWebRequest.Get(AimTrainer.Leaderboard.Site + "/api/status?steam=" + me.ToString(CultureInfo.InvariantCulture));
            req.timeout = 10;
            yield return req.SendWebRequest();
            string reply = req.downloadHandler != null ? req.downloadHandler.text : null;
            req.Dispose();
            if (reply == null || !reply.Contains("\"banned\":true")) yield break;
            var m = Regex.Match(reply, "\"reason\":\"([^\"]{1,40})\"");
            reason = m.Success ? m.Groups[1].Value : "cheating";
            try { File.WriteAllText(Marker(me), "1"); } catch (System.Exception fail) { Plugin.WarnOnce("Ban.Ask", fail); }
            Plugin.Log.LogWarning(Message);
            if (Shell.IsOpen) Shell.I.Close(false);
        }
    }
}
