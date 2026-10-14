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
        private const string Version = "#scores v2";

        public static void Load(string path)
        {
            file = path;
            try
            {
                if (!File.Exists(file)) return;
                var lines = File.ReadAllLines(file);
                // tracking (and the old duel) used to score per second on target, now per hit. those old scores don't compare,
                // so they're left out (and kept in a backup file)
                bool perSecond = lines.Length > 0 && lines[0] != Version;
                if (perSecond) try { File.Copy(file, file + ".old", true); } catch { }
                foreach (var line in lines)
                {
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

        private static void Save()
        {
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
                File.WriteAllText(file, sb.ToString());
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not save stats: " + e.Message); }
        }
    }
}
