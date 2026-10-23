// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Strafth.AimTrainer
{
    internal sealed class Record
    {
        public float High = -1f;
        public readonly List<float> Scores = new List<float>();
        public readonly List<float> Acc = new List<float>();
        // when each run was played (unix seconds, 0 for runs from before this was kept)
        public readonly List<long> At = new List<long>();
    }

    internal static class Records
    {
        private static readonly Dictionary<ScenarioId, Record> map = new Dictionary<ScenarioId, Record>();
        private static string file;
        private const string Version = "#scores v3";
        private const string OldVersion = "#scores v2";
        // the last line of a v3 file: a signature over everything above it, so an edited file is noticed
        private const string SigTag = "#sig|";
        private const string TimeTag = "#time|";

        public static void Load(string path)
        {
            file = path;
            bool resign = false;
            try
            {
                if (!File.Exists(file)) return;
                string text = File.ReadAllText(file);
                var lines = text.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                // edited by hand: its scores aren't used (the file is kept next to it, ".edited")
                if (lines.Length > 0 && lines[0] == Version)
                {
                    int cut = text.LastIndexOf(SigTag, StringComparison.Ordinal);
                    string id = Leaderboard.InstallId();
                    bool ok = cut >= 0 && id != null && text.Substring(cut + SigTag.Length).Trim() == RunLog.Sign(id, text.Substring(0, cut));
                    // signed with an id this pc used before (another mod manager profile's): fine, signed again below
                    if (!ok && cut >= 0)
                        foreach (var old in Leaderboard.OldIds())
                            if (text.Substring(cut + SigTag.Length).Trim() == RunLog.Sign(old, text.Substring(0, cut))) { ok = true; resign = true; break; }
                    if (!ok)
                    {
                        Plugin.Log.LogWarning("Stats file was edited, its scores are left out");
                        try { File.Copy(file, file + ".edited", true); } catch { }
                        return;
                    }
                }
                // tracking (and the old duel) used to score per second on target, now per hit. those old scores don't compare,
                // so they're left out (and kept in a backup file)
                bool perSecond = lines.Length > 0 && lines[0] != Version && lines[0] != OldVersion;
                if (perSecond) try { File.Copy(file, file + ".old", true); } catch { }
                foreach (var line in lines)
                {
                    // the time trained, kept here so it's signed with the scores
                    if (line.StartsWith(TimeTag, StringComparison.Ordinal)) { Trained.Read(line.Substring(TimeTag.Length)); continue; }
                    var parts = line.Split('|');
                    if (parts.Length < 3) continue;
                    ScenarioId id;
                    try { id = (ScenarioId)Enum.Parse(typeof(ScenarioId), parts[0]); } catch { continue; }
                    var kind = Scenarios.Get(id).Kind;
                    if (perSecond && kind == ScoreKind.Track) continue;
                    var r = Get(id);
                    float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out r.High);
                    foreach (var run in parts[2].Split(','))
                    {
                        // score:accuracy, and :when for runs from 1.5.4 on
                        var sa = run.Split(':');
                        float s, a;
                        long at = 0;
                        if (sa.Length >= 2 && float.TryParse(sa[0], NumberStyles.Float, CultureInfo.InvariantCulture, out s) && float.TryParse(sa[1], NumberStyles.Float, CultureInfo.InvariantCulture, out a))
                        {
                            if (sa.Length >= 3) long.TryParse(sa[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out at);
                            r.Scores.Add(s);
                            r.Acc.Add(a);
                            r.At.Add(at);
                        }
                    }
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not read stats: " + e.Message); }
            if (resign) Save();
        }

        public static Record Get(ScenarioId id)
        {
            Record r;
            if (!map.TryGetValue(id, out r)) { r = new Record(); map[id] = r; }
            return r;
        }

        // Adds a run, keeps the last 10, returns true on a new highscore.
        public static bool Add(ScenarioId id, float score, float acc)
        {
            var r = Get(id);
            bool high = score > r.High;
            if (high) r.High = score;
            r.Scores.Add(score);
            r.Acc.Add(acc);
            r.At.Add(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            while (r.Scores.Count > 10) { r.Scores.RemoveAt(0); r.Acc.RemoveAt(0); r.At.RemoveAt(0); }
            Save();
            return high;
        }

        // signed again with the install id (after it changed, see Leaderboard.Token)
        internal static void Resign() { if (file != null) Save(); }

        internal static void Save()
        {
            if (file == null) return;
            try
            {
                var sb = new StringBuilder(Version).Append('\n');
                foreach (var kv in map)
                {
                    sb.Append(kv.Key).Append('|').Append(kv.Value.High.ToString("0.##", CultureInfo.InvariantCulture)).Append('|');
                    for (int i = 0; i < kv.Value.Scores.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        sb.Append(kv.Value.Scores[i].ToString("0.##", CultureInfo.InvariantCulture)).Append(':').Append(kv.Value.Acc[i].ToString("0.###", CultureInfo.InvariantCulture));
                        long at = i < kv.Value.At.Count ? kv.Value.At[i] : 0;
                        if (at > 0) sb.Append(':').Append(at.ToString(CultureInfo.InvariantCulture));
                    }
                    sb.Append('\n');
                }
                sb.Append(TimeTag).Append(Trained.Write()).Append('\n');
                string body = sb.ToString();
                string id = Leaderboard.InstallId();
                if (id != null) body += SigTag + RunLog.Sign(id, body) + "\n";
                File.WriteAllText(file, body);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not save stats: " + e.Message); }
        }
    }
}
