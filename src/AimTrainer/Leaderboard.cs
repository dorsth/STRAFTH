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

        // when this run's ticket came in (real time), so the post can wait out the rest of a run's length if it was late
        private static float ticketAt;

        private static IEnumerator GetTicket(int id, string url)
        {
            // keeps asking through the whole run: a short drop in the connection at the start no longer costs the post
            float giveUp = Time.realtimeSinceStartup + 75f;
            for (int attempt = 0; id == ticketFor && Time.realtimeSinceStartup < giveUp; attempt++)
            {
                if (attempt > 0) yield return new WaitForSecondsRealtime(Mathf.Min(2f * attempt, 5f));
                if (id != ticketFor) yield break;
                string ticket = null;
                bool banned = false;
                yield return AskTicket(url, (t, b) => { ticket = t; banned = b; });
                if (ticket != null)
                {
                    if (id == ticketFor) { RunLog.Ticket = ticket; ticketAt = Time.realtimeSinceStartup; }
                    yield break;
                }
                // turned down (a ban): no use asking again
                if (banned) yield break;
            }
            if (id == ticketFor) Plugin.Log.LogWarning("Leaderboard: no ticket from strafth.com while this run went, trying again when it ends");
        }

        private static IEnumerator AskTicket(string url, Action<string, bool> done)
        {
            var req = UnityWebRequest.Get(url);
            req.timeout = 10;
            yield return req.SendWebRequest();
            string reply = req.downloadHandler != null ? req.downloadHandler.text : null;
            req.Dispose();
            var m = reply != null ? Regex.Match(reply, "\"ticket\":\"([0-9a-f]{32,64})\"") : null;
            done(m != null && m.Success ? m.Groups[1].Value : null, reply != null && reply.Contains("\"banned\":true"));
        }

        // a lower field of view makes players bigger on screen, which makes some scenarios easier
        public const float MinFov = 90f;

        public static void Post(MonoBehaviour host, ScenarioDef d, float score, float acc, int kills, string log)
        {
            if (host == null || d == null || !Cfg.ShareScores.Value || Ban.Banned) return;
            if (RunLog.MinFov < MinFov - 0.5f)
            {
                lines[d.Id] = "not posted: your fov was under 90, set it to 90 or more for the leaderboard";
                return;
            }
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
            MonoBehaviour runner = Plugin.I != null ? (MonoBehaviour)Plugin.I : host;
            runner.StartCoroutine(PostWhenReady(d, me, token, sb.ToString(), score, acc, kills, log, RunLog.Ticket, ticketAt));
        }

        // strafth.com takes a run at least a run's length after its ticket. A ticket that came late (the connection
        // dropped when the run started) or not at all (asked for again now) just means the post waits that long.
        private static IEnumerator PostWhenReady(ScenarioDef d, ulong me, string token, string head, float score, float acc, int kills, string log, string ticket, float gotAt)
        {
            if (string.IsNullOrEmpty(ticket))
            {
                lines[d.Id] = "waiting for strafth.com to post this run";
                string url = Site + "/api/ticket?steam=" + me.ToString(CultureInfo.InvariantCulture) + "&scenario=" + d.Id;
                float giveUp = Time.realtimeSinceStartup + 600f;
                for (int attempt = 0; ticket == null && Time.realtimeSinceStartup < giveUp; attempt++)
                {
                    if (attempt > 0) yield return new WaitForSecondsRealtime(Mathf.Min(5f * attempt, 30f));
                    bool banned = false;
                    yield return AskTicket(url, (t, b) => { ticket = t; banned = b; });
                    if (banned) yield break;
                }
                if (ticket == null)
                {
                    lines[d.Id] = "not posted: strafth.com couldn't be reached";
                    if (Shell.IsOpen) Shell.I.Rebuild();
                    yield break;
                }
                gotAt = Time.realtimeSinceStartup;
            }
            float wait = RunWait - (Time.realtimeSinceStartup - gotAt);
            if (wait > 0f)
            {
                lines[d.Id] = "posting to strafth.com in " + Mathf.CeilToInt(wait) + "s";
                if (Shell.IsOpen) Shell.I.Rebuild();
                yield return new WaitForSecondsRealtime(wait);
            }
            float gap = MinGap - (Time.realtimeSinceStartup - lastPostAt);
            if (gap > 0f)
            {
                lines[d.Id] = "posting to strafth.com in " + Mathf.CeilToInt(gap) + "s";
                if (Shell.IsOpen) Shell.I.Rebuild();
                yield return new WaitForSecondsRealtime(gap);
            }
            // a Steam login ticket made for strafth.com: proves the Steam account is yours, so a new install (new pc,
            // reinstall, another profile) can take it over from the old one
            string steamTicket = null;
            HAuthTicket steamHandle = HAuthTicket.Invalid;
            yield return SteamTicket((t, h) => { steamTicket = t; steamHandle = h; });
            var sb = new StringBuilder(head);
            if (steamTicket != null)
            {
                Field(sb, "steamticket", steamTicket, true);
                uint app = 0;
                try { app = SteamUtils.GetAppID().m_AppId; } catch { }
                Field(sb, "appid", app.ToString(CultureInfo.InvariantCulture), false);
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
            if (Shell.IsOpen) Shell.I.Rebuild();
            // on the plugin, like the ticket: the trainer stops its coroutines on a scene change, which would cut
            // a post that's still on its way
            yield return Send(d.Id, sb.ToString(), token);
            if (steamHandle != HAuthTicket.Invalid) try { SteamUser.CancelAuthTicket(steamHandle); } catch { }
        }

        // ---------------------------------------------------------- Steam login ticket

        private static Callback<GetTicketForWebApiResponse_t> webTicketReply;
        private static readonly Dictionary<HAuthTicket, string> webTickets = new Dictionary<HAuthTicket, string>();
        private static readonly HashSet<HAuthTicket> webTicketsDone = new HashSet<HAuthTicket>();

        // Asks Steam for a ticket for strafth.com (hex), null when Steam doesn't give one within a few seconds.
        private static IEnumerator SteamTicket(Action<string, HAuthTicket> done)
        {
            HAuthTicket h = HAuthTicket.Invalid;
            try
            {
                if (webTicketReply == null) webTicketReply = Callback<GetTicketForWebApiResponse_t>.Create(OnWebTicket);
                h = SteamUser.GetAuthTicketForWebApi("strafth.com");
            }
            catch (Exception e) { Plugin.Log.LogInfo("Leaderboard: no Steam ticket (" + e.Message + ")"); }
            if (h == HAuthTicket.Invalid) { done(null, h); yield break; }
            float until = Time.realtimeSinceStartup + 5f;
            while (!webTicketsDone.Contains(h) && Time.realtimeSinceStartup < until) yield return null;
            string hex;
            webTickets.TryGetValue(h, out hex);
            webTickets.Remove(h);
            webTicketsDone.Remove(h);
            done(hex, h);
        }

        private static void OnWebTicket(GetTicketForWebApiResponse_t r)
        {
            // answers that came after the wait gave up are never picked up: don't let them pile up
            if (webTicketsDone.Count > 16) { webTicketsDone.Clear(); webTickets.Clear(); }
            try
            {
                if (r.m_eResult == EResult.k_EResultOK && r.m_cubTicket > 0 && r.m_rgubTicket != null)
                {
                    var sb = new StringBuilder(r.m_cubTicket * 2);
                    for (int i = 0; i < r.m_cubTicket && i < r.m_rgubTicket.Length; i++) sb.Append(r.m_rgubTicket[i].ToString("x2"));
                    webTickets[r.m_hAuthTicket] = sb.ToString();
                }
            }
            catch { }
            webTicketsDone.Add(r.m_hAuthTicket);
        }

        // a little over strafth.com's shortest time from ticket to post (58 seconds)
        private const float RunWait = 59.5f;
        // strafth.com takes one run a minute from a player (a run takes that long): the next post waits at least this
        // long after the last one went out, so a slow post doesn't make the next one come too soon
        private const float MinGap = 46.5f;
        private static float lastPostAt = -999f;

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

        private static IEnumerator Send(ScenarioId id, string body, string sentWith)
        {
            UnityWebRequest req = null;
            string reply = null;
            // turned away as too soon after the last run: waits as long as strafth.com says and posts it once more
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass > 0)
                {
                    if (reply == null || !reply.Contains("came too soon")) break;
                    if (!Num(reply, "wait", out int secs)) secs = 46;
                    lines[id] = "posting to strafth.com in " + Mathf.Clamp(secs, 1, 60) + "s";
                    if (Shell.IsOpen) Shell.I.Rebuild();
                    yield return new WaitForSecondsRealtime(Mathf.Clamp(secs, 1, 60) + 1f);
                    reply = null;
                }
                // no answer at all (the connection dropped): tries again a few times before giving up
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    if (attempt > 0)
                    {
                        lines[id] = "strafth.com didn't answer, trying again";
                        if (Shell.IsOpen) Shell.I.Rebuild();
                        yield return new WaitForSecondsRealtime(10f * attempt);
                    }
                    if (req != null) req.Dispose();
                    req = new UnityWebRequest(Site + "/api/submit", "POST");
                    req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                    req.downloadHandler = new DownloadHandlerBuffer();
                    req.SetRequestHeader("Content-Type", "application/json");
                    req.timeout = 15;
                    lastPostAt = Time.realtimeSinceStartup;
                    yield return req.SendWebRequest();
                    reply = req.downloadHandler != null ? req.downloadHandler.text : null;
                    if (!string.IsNullOrEmpty(reply)) break;
                }
            }
            string line;
            int rank, total;
            if (reply != null && reply.Contains("\"held\":true"))
            {
                Confirmed(sentWith);
                line = "strafth.com: held for a look before it goes on the board";
            }
            else if (Num(reply, "rank", out rank) && Num(reply, "total", out total))
            {
                Confirmed(sentWith);
                bool improved = reply.Contains("\"improved\":true");
                line = (improved ? "new best on strafth.com: #" : "strafth.com: still #") + rank + " of " + total;
                // took first place from someone: "new record!" (beating your own record while first doesn't)
                bool wasFirst = HeldFirst(id);
                if (improved && rank == 1 && !wasFirst) Announcer.Say(Announcer.Line.NewRecord, 10, "record", 5f);
                if ((rank == 1) != wasFirst) SetFirst(id, rank == 1);
            }
            else
            {
                var m = reply != null ? Regex.Match(reply, "\"error\":\"([^\"]*)\"") : Match.Empty;
                line = m.Success ? "not posted: " + m.Groups[1].Value : "strafth.com can't be reached";
                if (m.Success && m.Groups[1].Value.Contains("another install") && UseShared(sentWith))
                    line = "not posted: your account is linked to another STRAFTH on this pc, the next run uses that one";
                if (!m.Success) Plugin.Log.LogInfo("Leaderboard: " + (req.error ?? "no answer"));
            }
            req.Dispose();
            lines[id] = line;
            if (Shell.IsOpen) Shell.I.Rebuild();
        }

        // the scenarios you hold first place on, as far as this game has seen
        private static bool HeldFirst(ScenarioId id)
        {
            foreach (var part in (Cfg.FirstOn.Value ?? "").Split(','))
                if (part == id.ToString()) return true;
            return false;
        }

        private static void SetFirst(ScenarioId id, bool first)
        {
            var held = new List<string>();
            foreach (var part in (Cfg.FirstOn.Value ?? "").Split(','))
                if (part.Length > 0 && part != id.ToString()) held.Add(part);
            if (first) held.Add(id.ToString());
            Cfg.FirstOn.Value = string.Join(",", held);
        }

        private static bool Num(string json, string key, out int v)
        {
            v = 0;
            if (string.IsNullOrEmpty(json)) return false;
            var m = Regex.Match(json, "\"" + key + "\":(\\d+)");
            return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
        }

        private static string token;

        // This install's id: what strafth.com knows your Steam account by (it's linked to the install that posted
        // first), and what the stats file is signed with.
        public static string InstallId() { return Token(); }

        // The id is kept in two places: next to the settings (each install and each mod manager profile has its own) and
        // in the game's own saved settings on this pc, which every install shares. That second one is always the id
        // strafth.com last took a run from, so a new profile, a reinstall or a wiped config folder picks it up and posts
        // as before.
        private const string SharedKey = "strafth.leaderboard.id";

        private static string IdPath { get { return Path.Combine(Paths.ConfigPath, Plugin.Guid + ".leaderboard.id"); } }

        private static bool Valid(string t) { return t != null && Regex.IsMatch(t, "^[0-9a-f]{32,64}$"); }

        private static string Shared()
        {
            try { string t = PlayerPrefs.GetString(SharedKey, "").Trim().ToLowerInvariant(); return Valid(t) ? t : null; }
            catch { return null; }
        }

        private static void SetShared(string t)
        {
            try { PlayerPrefs.SetString(SharedKey, t); PlayerPrefs.Save(); }
            catch (Exception e) { Plugin.Log.LogWarning("Leaderboard id not shared: " + e.Message); }
        }

        // this install's own id first; without one the shared id; without either a new one
        private static string Token()
        {
            if (token != null) return token;
            try
            {
                string path = IdPath;
                if (File.Exists(path))
                {
                    string t = File.ReadAllText(path).Trim().ToLowerInvariant();
                    if (Valid(t)) return token = t;
                }
                string shared = Shared();
                string id = shared ?? Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
                File.WriteAllText(path, id);
                if (shared != null) Plugin.Log.LogInfo("Leaderboard: using this pc's leaderboard id");
                return token = id;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Leaderboard id: " + e.Message);
                return null;
            }
        }

        // strafth.com took a run posted with this id: it's the one to share
        private static void Confirmed(string id)
        {
            if (Valid(id) && Shared() != id) SetShared(id);
        }

        // strafth.com turned a run away, the account is linked to another install. When that install on this pc is the
        // shared one, this install switches to its id for the next run (the old one is kept in a ".old" file) and the
        // stats file is signed again with it.
        private static bool UseShared(string sentWith)
        {
            string shared = Shared();
            if (shared == null || shared == sentWith || token != sentWith) return false;
            try
            {
                string path = IdPath;
                try { File.Copy(path, path + ".old", true); } catch { }
                File.WriteAllText(path, shared);
                token = shared;
                Records.Resign();
                Plugin.Log.LogInfo("Leaderboard: switched to this pc's leaderboard id");
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Leaderboard id: " + e.Message);
                return false;
            }
        }
    }
}
