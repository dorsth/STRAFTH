// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
using Steamworks;
using UnityEngine;
using UnityEngine.Networking;

namespace Strafth.AimTrainer
{
    // The public leaderboards on strafth.com. A finished trainer run is posted in the background (setting on by
    // default, in settings / general), under your Steam name. Only finished 60 second runs, never anything else.
    //
    // Your Steam account is claimed on the board by a random id this install makes once and keeps in the config
    // folder, so nobody else can post under your name once you have.
    internal static class Leaderboard
    {
        public const string Site = "https://strafth.com";

        // the line under a run's result: where it placed, or why it wasn't posted
        private static readonly Dictionary<ScenarioId, string> lines = new Dictionary<ScenarioId, string>();

        public static string LineFor(ScenarioId id)
        {
            string s;
            return lines.TryGetValue(id, out s) ? s : null;
        }

        // The scenario's board on the website.
        public static string BoardUrl(ScenarioId id) { return Site + "/#/scenario/" + id; }

        public static string ProfileUrl()
        {
            ulong me = Net.Me;
            return me != 0 ? Site + "/#/player/" + me.ToString(CultureInfo.InvariantCulture) : Site;
        }

        // Asks strafth.com for a ticket when a run starts: the post at the end has to bring it back, at least a run's
        // length later, so a score can't be posted without playing for it.
        //
        // It runs on the plugin's own object (the trainer stops its coroutines when the scene changes, which could cut
        // it off), only the answer for the latest run counts (starting another scenario quickly could let an older
        // answer land last), and it tries again a few times when strafth.com doesn't answer.
        private static int ticketFor;

        public static void RequestTicket(MonoBehaviour host, ScenarioDef d)
        {
            if (d == null || !Cfg.ShareScores.Value || Net.Me == 0 || Ban.Banned) return;
            MonoBehaviour runner = Plugin.I != null ? (MonoBehaviour)Plugin.I : host;
            if (runner == null) return;
            int id = ++ticketFor;
            runner.StartCoroutine(GetTicket(id, Site + "/api/ticket?steam=" + Net.Me.ToString(CultureInfo.InvariantCulture) + "&scenario=" + d.Id));
        }

        private static IEnumerator GetTicket(int id, string url)
        {
            for (int attempt = 0; attempt < 4 && id == ticketFor; attempt++)
            {
                if (attempt > 0) yield return new WaitForSecondsRealtime(2f * attempt);
                var req = UnityWebRequest.Get(url);
                req.timeout = 10;
                yield return req.SendWebRequest();
                string reply = req.downloadHandler != null ? req.downloadHandler.text : null;
                req.Dispose();
                var m = reply != null ? Regex.Match(reply, "\"ticket\":\"([0-9a-f]{32,64})\"") : null;
                if (m != null && m.Success)
                {
                    if (id == ticketFor) RunLog.Ticket = m.Groups[1].Value;
                    yield break;
                }
                // turned down (a ban): no use asking again
                if (reply != null && reply.Contains("\"banned\":true")) yield break;
            }
            if (id == ticketFor) Plugin.Log.LogWarning("Leaderboard: no ticket from strafth.com for this run, it won't be posted");
        }

        public static void Post(MonoBehaviour host, ScenarioDef d, float score, float acc, int kills, string log)
        {
            if (host == null || d == null || !Cfg.ShareScores.Value || Ban.Banned) return;
            ulong me = Net.Me;
            string token = Token();
            if (me == 0 || token == null) return;
            string name = "";
            try { name = SteamFriends.GetPersonaName(); } catch { }
            var sb = new StringBuilder("{");
            Field(sb, "steam", me.ToString(CultureInfo.InvariantCulture), true);
            Field(sb, "token", token, true);
            Field(sb, "name", name, true);
            Field(sb, "scenario", d.Id.ToString(), true);
            Field(sb, "rules", d.Rules.ToString(CultureInfo.InvariantCulture), false);
            Field(sb, "score", score.ToString("0.###", CultureInfo.InvariantCulture), false);
            Field(sb, "acc", Mathf.Clamp01(acc).ToString("0.#####", CultureInfo.InvariantCulture), false);
            Field(sb, "kills", kills.ToString(CultureInfo.InvariantCulture), false);
            Field(sb, "version", Plugin.Version, true);
            float cm = TrueSensCm();
            if (cm > 0f) Field(sb, "cm", cm.ToString("0.##", CultureInfo.InvariantCulture), false);
            // the ticket from the start of the run, the full run log and the signature over all of it
            string ticket = RunLog.Ticket ?? "";
            if (ticket.Length == 0)
            {
                // without one it would only be turned away
                lines[d.Id] = "not posted: strafth.com didn't answer when this run started, play it again";
                return;
            }
            string scoreText = score.ToString("0.###", CultureInfo.InvariantCulture);
            string accText = Mathf.Clamp01(acc).ToString("0.#####", CultureInfo.InvariantCulture);
            string logHash = RunLog.Sha(log ?? "");
            Field(sb, "ticket", ticket, true);
            // the log goes gzip-compressed (a fraction of the size, and strafth.com keeps it that way); plain if that fails
            string packed = Gzip(log ?? "");
            if (packed != null) Field(sb, "logz", packed, true);
            else Field(sb, "log", log ?? "", true);
            string signed = string.Join("|", new[] { me.ToString(CultureInfo.InvariantCulture), d.Id.ToString(), d.Rules.ToString(CultureInfo.InvariantCulture),
                scoreText, accText, kills.ToString(CultureInfo.InvariantCulture), ticket, logHash });
            Field(sb, "sig", RunLog.Sign(token, signed), true);
            sb.Length--;
            sb.Append('}');
            lines[d.Id] = "posting to strafth.com";
            host.StartCoroutine(Send(d.Id, sb.ToString()));
        }

        private static string Gzip(string text)
        {
            try
            {
                using (var ms = new MemoryStream())
                {
                    using (var gz = new System.IO.Compression.GZipStream(ms, System.IO.Compression.CompressionMode.Compress, true))
                    {
                        byte[] raw = Encoding.UTF8.GetBytes(text);
                        gz.Write(raw, 0, raw.Length);
                    }
                    return Convert.ToBase64String(ms.ToArray());
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Leaderboard: log not compressed (" + e.Message + ")");
                return null;
            }
        }

        // cm/360 from Dorsth's TrueSens mod, when it's installed and on: 0 otherwise
        private const string TrueSensGuid = "dorsth.straftat.truesens";

        private static float TrueSensCm()
        {
            try
            {
                PluginInfo info;
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(TrueSensGuid, out info) || info.Instance == null) return 0f;
                var cfg = info.Instance.Config;
                ConfigEntry<bool> on;
                ConfigEntry<float> cm;
                if (!cfg.TryGetEntry(new ConfigDefinition("Sensitivity", "Enabled"), out on) || !on.Value) return 0f;
                if (!cfg.TryGetEntry(new ConfigDefinition("Sensitivity", "cm/360"), out cm)) return 0f;
                return cm.Value;
            }
            catch { return 0f; }
        }

        private static void Field(StringBuilder sb, string key, string value, bool quote)
        {
            sb.Append('"').Append(key).Append("\":");
            if (!quote) { sb.Append(value).Append(','); return; }
            sb.Append('"');
            foreach (char c in value ?? "")
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            sb.Append("\",");
        }

        private static IEnumerator Send(ScenarioId id, string body)
        {
            var req = new UnityWebRequest(Site + "/api/submit", "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 15;
            yield return req.SendWebRequest();
            string reply = req.downloadHandler != null ? req.downloadHandler.text : null;
            string line;
            int rank, total;
            if (reply != null && reply.Contains("\"held\":true"))
            {
                line = "strafth.com: held for a look before it goes on the board";
            }
            else if (Num(reply, "rank", out rank) && Num(reply, "total", out total))
            {
                bool improved = reply.Contains("\"improved\":true");
                line = (improved ? "new best on strafth.com: #" : "strafth.com: still #") + rank + " of " + total;
            }
            else
            {
                var m = reply != null ? Regex.Match(reply, "\"error\":\"([^\"]*)\"") : Match.Empty;
                line = m.Success ? "not posted: " + m.Groups[1].Value : "strafth.com can't be reached";
                if (!m.Success) Plugin.Log.LogInfo("Leaderboard: " + (req.error ?? "no answer"));
            }
            req.Dispose();
            lines[id] = line;
            if (Shell.IsOpen) Shell.I.Rebuild();
        }

        private static bool Num(string json, string key, out int v)
        {
            v = 0;
            if (string.IsNullOrEmpty(json)) return false;
            var m = Regex.Match(json, "\"" + key + "\":(\\d+)");
            return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
        }

        private static string token;

        // made once, kept next to the settings
        // This install's id, also what the stats file is signed with.
        public static string InstallId() { return Token(); }

        private static string Token()
        {
            if (token != null) return token;
            string path = Path.Combine(Paths.ConfigPath, Plugin.Guid + ".leaderboard.id");
            try
            {
                if (File.Exists(path))
                {
                    string t = File.ReadAllText(path).Trim().ToLowerInvariant();
                    if (Regex.IsMatch(t, "^[0-9a-f]{32,64}$")) return token = t;
                }
                string fresh = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
                File.WriteAllText(path, fresh);
                return token = fresh;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Leaderboard id: " + e.Message);
                return null;
            }
        }
    }
}
