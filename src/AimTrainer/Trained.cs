using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Strafth.AimTrainer
{
    // Time spent training: every second a scenario is running and not paused, restarted and quit runs too. Kept in a
    // small file next to the stats, written when a run stops (never while one is going). What strafth.com hasn't
    // heard of yet goes with the next posted run, so restarts add no posts of their own.
    internal static class Trained
    {
        private static string file;
        private static double total, unsent;
        private static bool dirty;

        public static double Total { get { return total; } }
        public static int Unsent { get { return (int)unsent; } }

        public static void Load(string path)
        {
            file = path;
            try
            {
                if (!File.Exists(file)) return;
                var parts = File.ReadAllText(file).Trim().Split('|');
                if (parts.Length >= 2)
                {
                    double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out total);
                    double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out unsent);
                    if (total < 0) total = 0;
                    if (unsent < 0) unsent = 0;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not read the training time: " + e.Message); }
        }

        // every frame from the trainer: counts while a run is going, saves once it stops
        public static void Tick(bool running)
        {
            if (running)
            {
                // a long hitch (alt-tab, loading) isn't counted past half a second
                double dt = Math.Min(Time.unscaledDeltaTime, 0.5f);
                total += dt;
                unsent += dt;
                dirty = true;
            }
            else if (dirty) Save();
        }

        // strafth.com took this many seconds with a run
        public static void Sent(int seconds)
        {
            if (seconds <= 0) return;
            unsent = Math.Max(0, unsent - seconds);
            dirty = true;
        }

        public static void Save()
        {
            if (!dirty || file == null) return;
            dirty = false;
            try { File.WriteAllText(file, total.ToString("0", CultureInfo.InvariantCulture) + "|" + unsent.ToString("0", CultureInfo.InvariantCulture)); }
            catch (Exception e) { Plugin.Log.LogWarning("Could not save the training time: " + e.Message); }
        }
    }
}
