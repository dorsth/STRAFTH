using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Strafth.AimTrainer
{
    // Time spent training: every second a scenario is running and not paused, restarted and quit runs too. Kept as a
    // line in the stats file (signed with the scores), written when a run stops, never while one is going. What
    // strafth.com hasn't heard of yet goes with the next posted run, so restarts add no posts of their own.
    internal static class Trained
    {
        private static double total, unsent;
        private static bool dirty, read;

        public static double Total { get { return total; } }
        public static int Unsent { get { return (int)unsent; } }

        // "total|unsent" in seconds, from the stats file
        public static void Read(string text)
        {
            var parts = text.Trim().Split('|');
            if (parts.Length < 2) return;
            double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out total);
            double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out unsent);
            if (total < 0) total = 0;
            if (unsent < 0 || unsent > total) unsent = Math.Max(0, Math.Min(unsent, total));
            read = true;
        }

        public static string Write()
        {
            return total.ToString("0", CultureInfo.InvariantCulture) + "|" + unsent.ToString("0", CultureInfo.InvariantCulture);
        }

        // a test build kept the time in a file of its own: taken over once when the stats file has none yet (the old
        // file can be deleted)
        public static void TakeOld(string path)
        {
            if (read) return;
            try
            {
                if (!File.Exists(path)) return;
                Read(File.ReadAllText(path));
                dirty = true;
                Save();
            }
            catch (System.Exception fail) { Plugin.WarnOnce("Trained.TakeOld", fail); }
        }

        // every frame from the aim trainer and the route trainer: counts while a run is going, saves once neither has one
        private static int lastRun = -10;
        public static void Tick(bool running)
        {
            if (running)
            {
                if (lastRun == Time.frameCount) return;
                lastRun = Time.frameCount;
                // a long hitch (alt-tab, loading) isn't counted past half a second
                double dt = Math.Min(Time.unscaledDeltaTime, 0.5f);
                total += dt;
                unsent += dt;
                dirty = true;
            }
            else if (dirty && Time.frameCount - lastRun > 2) Save();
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
            if (!dirty) return;
            dirty = false;
            Records.Save();
        }
    }
}
