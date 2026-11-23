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
using BepInEx.Bootstrap;
using System.IO.Compression;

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
        public static string BoardUrl(ScenarioId id) { return Site + "/leaderboards/" + id; }

        // a player's page on strafth.com
        public static string PlayerUrl(ulong steam) { return Site + "/player/" + steam.ToString(CultureInfo.InvariantCulture); }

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

        // runs whose "new record!" already played when they ended
        private static readonly HashSet<ScenarioId> saidRecord = new HashSet<ScenarioId>();

        public static void Post(MonoBehaviour host, ScenarioDef d, float score, float acc, int kills, string log)
        {
            if (host == null || d == null || !Cfg.ShareScores.Value || Ban.Banned)
            {
                return;
            }
            if (RunLog.MinFov < 89.5f)
            {
                lines[d.Id] = "not posted: your fov was under 90, set it to 90 or more for the leaderboard";
                return;
            }
            ulong me = Net.Me;
            string token = Token();
            if (me != 0L && token != null)
            {
                // over the #1 on the board as last read: "new record!" now, not when strafth.com answers (that can take a while)
                var known = Boards.Known(d.Id);
                if (known != null && (known.Rows.Count == 0 || score > known.Rows[0].Score))
                {
                    Announcer.Say(Announcer.Line.NewRecord, 10, "record", 5f);
                    saidRecord.Add(d.Id);
                }
                else saidRecord.Remove(d.Id);
                string value = "";
                try
                {
                    value = SteamFriends.GetPersonaName();
                }
                catch (System.Exception fail) { Plugin.WarnOnce("Leaderboard.Post", fail); }
                StringBuilder json = new StringBuilder("{");
                Field(json, "steam", me.ToString(CultureInfo.InvariantCulture), quote: true);
                Field(json, "token", token, quote: true);
                Field(json, "name", value, quote: true);
                Field(json, "scenario", d.Id.ToString(), quote: true);
                Field(json, "rules", d.Rules.ToString(CultureInfo.InvariantCulture), quote: false);
                Field(json, "score", score.ToString("0.###", CultureInfo.InvariantCulture), quote: false);
                Field(json, "acc", Mathf.Clamp01(acc).ToString("0.#####", CultureInfo.InvariantCulture), quote: false);
                Field(json, "kills", kills.ToString(CultureInfo.InvariantCulture), quote: false);
                Field(json, "version", Plugin.Version, quote: true);
                float cmPer360 = TrueSensCm();
                if (cmPer360 > 0f)
                {
                    Field(json, "cm", cmPer360.ToString("0.##", CultureInfo.InvariantCulture), quote: false);
                }
                ((Plugin.I != null) ? Plugin.I : host).StartCoroutine(PostWhenReady(d, me, token, json.ToString(), score, acc, kills, log, RunLog.Ticket, ticketAt));
            }
        }

        // strafth.com takes a run at least a run's length after its ticket. A ticket that came late (the connection
        // dropped when the run started) or not at all (asked for again now) just means the post waits that long.
        private static IEnumerator PostWhenReady(ScenarioDef d, ulong me, string token, string head, float score, float acc, int kills, string log, string ticket, float gotAt)
        {
            if (string.IsNullOrEmpty(ticket))
            {
                lines[d.Id] = "waiting for strafth.com to post this run";
                string url = "https://strafth.com/api/ticket?steam=" + me.ToString(CultureInfo.InvariantCulture) + "&scenario=" + d.Id;
                float giveUp = Time.realtimeSinceStartup + 600f;
                int attempt = 0;
                while (ticket == null && Time.realtimeSinceStartup < giveUp)
                {
                    if (attempt > 0)
                    {
                        yield return new WaitForSecondsRealtime(Mathf.Min(5f * (float)attempt, 30f));
                    }
                    bool banned = false;
                    yield return AskTicket(url, delegate(string t, bool b)
                    {
                        ticket = t;
                        banned = b;
                    });
                    if (banned)
                    {
                        yield break;
                    }
                    attempt++;
                }
                if (ticket == null)
                {
                    lines[d.Id] = "not posted: strafth.com couldn't be reached";
                    if (Shell.IsOpen)
                    {
                        Shell.I.Rebuild();
                    }
                    yield break;
                }
                gotAt = Time.realtimeSinceStartup;
            }
            // a ticket has to be a run's length old before strafth.com takes the post
            float ticketWait = RunWait - (Time.realtimeSinceStartup - gotAt);
            if (ticketWait > 0f)
            {
                lines[d.Id] = "posting to strafth.com in " + Mathf.CeilToInt(ticketWait) + "s";
                if (Shell.IsOpen)
                {
                    Shell.I.Rebuild();
                }
                yield return new WaitForSecondsRealtime(ticketWait);
            }
            // and never two posts within 46.5 s of each other
            float postGap = MinGap - (Time.realtimeSinceStartup - lastPostAt);
            if (postGap > 0f)
            {
                lines[d.Id] = "posting to strafth.com in " + Mathf.CeilToInt(postGap) + "s";
                if (Shell.IsOpen)
                {
                    Shell.I.Rebuild();
                }
                yield return new WaitForSecondsRealtime(postGap);
            }
            string steamTicket = null;
            HAuthTicket steamHandle = HAuthTicket.Invalid;
            yield return SteamTicket(delegate(string t, HAuthTicket h)
            {
                steamTicket = t;
                steamHandle = h;
            });
            StringBuilder json = new StringBuilder(head);
            if (steamTicket != null)
            {
                Field(json, "steamticket", steamTicket, quote: true);
                uint appId = 0u;
                try
                {
                    appId = SteamUtils.GetAppID().m_AppId;
                }
                catch (System.Exception fail) { Plugin.WarnOnce("Leaderboard.PostWhenReady", fail); }
                Field(json, "appid", appId.ToString(CultureInfo.InvariantCulture), quote: false);
            }
            string scoreText = score.ToString("0.###", CultureInfo.InvariantCulture);
            string accText = Mathf.Clamp01(acc).ToString("0.#####", CultureInfo.InvariantCulture);
            string logHash = RunLog.Sha(log ?? "");
            Field(json, "ticket", ticket, quote: true);
            // the training time since the last post (restarted and quit runs too), taken off once strafth.com has it
            int trained = Trained.Unsent;
            Field(json, "trained", trained.ToString(CultureInfo.InvariantCulture), quote: false);
            string logZipped = Gzip(log ?? "");
            if (logZipped != null)
            {
                Field(json, "logz", logZipped, quote: true);
            }
            else
            {
                Field(json, "log", log ?? "", quote: true);
            }
            string what = string.Join("|", me.ToString(CultureInfo.InvariantCulture), d.Id.ToString(), d.Rules.ToString(CultureInfo.InvariantCulture), scoreText, accText, kills.ToString(CultureInfo.InvariantCulture), ticket, logHash);
            Field(json, "sig", RunLog.Sign(token, what), quote: true);
            json.Length--;
            json.Append('}');
            lines[d.Id] = "posting to strafth.com";
            if (Shell.IsOpen)
            {
                Shell.I.Rebuild();
            }
            yield return Send(d.Id, json.ToString(), token, trained);
            if (steamHandle != HAuthTicket.Invalid)
            {
                openTickets.Remove(steamHandle);
                try
                {
                    SteamUser.CancelAuthTicket(steamHandle);
                }
                catch (System.Exception fail) { Plugin.WarnOnce("Leaderboard.PostWhenReady", fail); }
            }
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
                if (webTicketReply == null)
                {
                    webTicketReply = Callback<GetTicketForWebApiResponse_t>.Create(OnWebTicket);
                }
                h = SteamUser.GetAuthTicketForWebApi("strafth.com");
                if (h != HAuthTicket.Invalid)
                {
                    openTickets.Add(h);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogInfo("Leaderboard: no Steam ticket (" + ex.Message + ")");
            }
            if (h == HAuthTicket.Invalid)
            {
                done(null, h);
                yield break;
            }
            float until = Time.realtimeSinceStartup + 5f;
            while (!webTicketsDone.Contains(h) && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }
            webTickets.TryGetValue(h, out var value);
            webTickets.Remove(h);
            webTicketsDone.Remove(h);
            done(value, h);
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
            catch (System.Exception fail) { Plugin.WarnOnce("Leaderboard.OnWebTicket", fail); }
            webTicketsDone.Add(r.m_hAuthTicket);
        }

        // a little over strafth.com's shortest time from ticket to post (58 seconds)
        private const float RunWait = 59.5f;
        // strafth.com takes one run a minute from a player (a run takes that long): the next post waits at least this
        // long after the last one went out, so a slow post doesn't make the next one come too soon
        private const float MinGap = 46.5f;
        private static float lastPostAt = -999f;

        // for the route trainer's posts (Routes/RoutePost.cs): the same install id, Steam ticket, gzip and JSON fields
        internal static string PcToken() { return Token(); }
        internal static string Zip(string text) { return Gzip(text); }
        internal static void JsonField(StringBuilder sb, string key, string value, bool quote) { Field(sb, key, value, quote); }
        internal static IEnumerator WebTicket(Action<string, HAuthTicket> done) { return SteamTicket(done); }
        internal static void DoneWithTicket(HAuthTicket h)
        {
            if (h == HAuthTicket.Invalid) return;
            openTickets.Remove(h);
            try { SteamUser.CancelAuthTicket(h); } catch (System.Exception fail) { Plugin.WarnOnce("Leaderboard.DoneWithTicket", fail); }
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

        private static IEnumerator Send(ScenarioId id, string body, string sentWith, int trained)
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
                Trained.Sent(trained);
                line = "strafth.com: held for a look before it goes on the leaderboard";
            }
            else if (Num(reply, "rank", out rank) && Num(reply, "total", out total))
            {
                Trained.Sent(trained);
                bool improved = reply.Contains("\"improved\":true");
                line = (improved ? "new best on strafth.com: #" : "strafth.com: still #") + rank + " of " + total;
                // a new first place score: "new record!", also when it beats your own
                bool wasFirst = HeldFirst(id);
                if (improved && rank == 1 && !saidRecord.Contains(id)) Announcer.Say(Announcer.Line.NewRecord, 10, "record", 5f);
                saidRecord.Remove(id);
                if ((rank == 1) != wasFirst) SetFirst(id, rank == 1);
                // the panel beside the menu shows the new place now, not when its copy of the board runs out
                if (improved) Boards.Stale(id);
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

        // This pc's id: what strafth.com knows your Steam account by (it's linked to the pc that posted first), and
        // what the stats file is signed with.
        public static string InstallId() { return Token(); }

        // Kept in the game's own saved settings, under a name every Dorsth mod shares (Straftat Tournaments logs a
        // one-way hash of it as the pc id). Those settings belong to the pc's user, not the game folder, so a reinstall
        // or a new mod manager profile keeps it. A new pc makes a new one, and strafth.com moves the account over when
        // Steam vouches for it.
        private const string Key = "dorsth.id";
        // where older versions kept it: a file next to the settings, and a copy in the saved settings
        private const string OldKey = "strafth.leaderboard.id";
        private const string OldIdsKey = "dorsth.id.before";

        // ids this pc used before (see Token), to read a stats file signed with one of them
        public static string[] OldIds()
        {
            try { return PlayerPrefs.GetString(OldIdsKey, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries); }
            catch { return new string[0]; }
        }
        private static string OldPath { get { return Path.Combine(Paths.ConfigPath, Plugin.Guid + ".leaderboard.id"); } }

        private static bool Valid(string t) { return t != null && Regex.IsMatch(t, "^[0-9a-f]{32,64}$"); }

        private static string Pref(string key)
        {
            try { string t = PlayerPrefs.GetString(key, "").Trim().ToLowerInvariant(); return Valid(t) ? t : null; }
            catch { return null; }
        }

        private static string Token()
        {
            if (token != null) return token;
            // an older version's file (what this install posted with and signed its stats with) wins, once
            string file = null;
            try { if (File.Exists(OldPath)) file = File.ReadAllText(OldPath).Trim().ToLowerInvariant(); } catch (System.Exception fail) { Plugin.WarnOnce("Leaderboard.Token", fail); }
            string id = Valid(file) ? file : Pref(Key) ?? Pref(OldKey);
            if (id == null || id != Pref(Key))
            {
                if (id == null) id = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
                // a second mod manager profile's file replacing the first one's id: the replaced one is remembered,
                // so a stats file signed with it is still read (and signed again)
                string was = Pref(Key);
                try
                {
                    if (was != null)
                    {
                        string list = PlayerPrefs.GetString(OldIdsKey, "");
                        if (!list.Contains(was)) PlayerPrefs.SetString(OldIdsKey, list.Length == 0 ? was : list + "," + was);
                    }
                    PlayerPrefs.SetString(Key, id);
                    PlayerPrefs.Save();
                }
                catch (Exception e) { Plugin.Log.LogWarning("Could not save this pc's id: " + e.Message); return token = id; }
            }
            // the old places aren't needed once it's saved
            try { if (File.Exists(OldPath)) File.Delete(OldPath); } catch (System.Exception fail) { Plugin.WarnOnce("Leaderboard.Token", fail); }
            try { if (File.Exists(OldPath + ".old")) File.Delete(OldPath + ".old"); } catch (System.Exception fail) { Plugin.WarnOnce("Leaderboard.Token", fail); }
            try { if (PlayerPrefs.HasKey(OldKey)) { PlayerPrefs.DeleteKey(OldKey); PlayerPrefs.Save(); } } catch (System.Exception fail) { Plugin.WarnOnce("Leaderboard.Token", fail); }
            return token = id;
        }

        private static readonly HashSet<HAuthTicket> openTickets = new HashSet<HAuthTicket>();

        public static void HandBackTickets()
        {
            foreach (HAuthTicket openTicket in openTickets)
            {
                try
                {
                    SteamUser.CancelAuthTicket(openTicket);
                }
                catch (System.Exception fail) { Plugin.WarnOnce("Leaderboard.HandBackTickets", fail); }
            }
            openTickets.Clear();
        }
    }
}
