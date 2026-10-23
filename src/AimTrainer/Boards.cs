using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace Strafth.AimTrainer
{
    // A scenario's board on strafth.com for the panel beside the menu: the top 200, asked for again when it's a minute
    // old. Your own place and your friends' are read from it (no board has more players than that yet).
    internal static class Boards
    {
        public sealed class Row
        {
            public int Rank, Kills, Plays;
            public ulong Steam;
            public string Name;
            public float Score, Acc, Cm;
            public long At;
        }

        public sealed class Board
        {
            public bool Loading = true, Failed;
            public int Total;
            public readonly List<Row> Rows = new List<Row>();
            public float At = -999f;
        }

        private const float Keep = 60f;
        private static readonly Dictionary<ScenarioId, Board> boards = new Dictionary<ScenarioId, Board>();
        private static readonly HashSet<ScenarioId> asking = new HashSet<ScenarioId>();

        // goes up when an answer comes in, so an open page builds again
        public static int Version { get; private set; }

        public static Board Get(ScenarioId id)
        {
            if (!boards.TryGetValue(id, out var b)) { b = new Board(); boards[id] = b; }
            if (!asking.Contains(id) && Time.unscaledTime - b.At > Keep && Plugin.I != null)
            {
                asking.Add(id);
                b.At = Time.unscaledTime;
                Plugin.I.StartCoroutine(Load(id, b));
            }
            return b;
        }

        private static IEnumerator Load(ScenarioId id, Board b)
        {
            string body = null;
            using (var req = UnityWebRequest.Get(Leaderboard.Site + "/api/board?scenario=" + id + "&limit=200"))
            {
                req.timeout = 10;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) body = req.downloadHandler.text;
            }
            asking.Remove(id);
            b.At = Time.unscaledTime;
            if (body == null) { if (b.Rows.Count == 0) b.Failed = true; }
            else
            {
                try
                {
                    var j = JObject.Parse(body);
                    b.Total = (int?)j["total"] ?? 0;
                    b.Rows.Clear();
                    if (j["rows"] is JArray rows)
                        foreach (var t in rows)
                        {
                            ulong.TryParse((string)t["steam"], NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong steam);
                            b.Rows.Add(new Row
                            {
                                Rank = (int?)t["rank"] ?? 0, Steam = steam, Name = (string)t["name"] ?? "",
                                Score = (float?)t["score"] ?? 0f, Acc = (float?)t["acc"] ?? 0f, Kills = (int?)t["kills"] ?? 0,
                                At = (long?)t["at"] ?? 0L, Plays = (int?)t["plays"] ?? 0, Cm = (float?)t["cm"] ?? 0f,
                            });
                        }
                    b.Failed = false;
                }
                catch (Exception e) { if (b.Rows.Count == 0) b.Failed = true; Plugin.Log.LogWarning("Board answer: " + e.Message); }
            }
            b.Loading = false;
            Version++;
        }

        // "today", "3 days ago", "2 months ago"
        public static string Ago(long at)
        {
            if (at <= 0) return "-";
            double days = (DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(at)).TotalDays;
            if (days < 1) return "today";
            if (days < 2) return "yesterday";
            if (days < 31) return (int)days + " days ago";
            if (days < 365) return (int)(days / 30.4) + (days < 61 ? " month ago" : " months ago");
            return (int)(days / 365) + (days < 730 ? " year ago" : " years ago");
        }
    }
}
