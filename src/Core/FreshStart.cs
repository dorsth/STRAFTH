using System;
using System.IO;
using BepInEx;

namespace Strafth
{
    // Going public (2.0.6): everyone starts fresh. The scores, run history and time trained from the beta, and your
    // own route times and ghosts, are moved once into "<guid>.beta" in the config folder (not deleted), so the menu
    // shows nothing from before. strafth.com's boards were reset at the same time (its beta scores are archived there).
    internal static class FreshStart
    {
        private const string Season = "public";

        public static void Run()
        {
            try
            {
                string cfg = Paths.ConfigPath;
                string mark = Path.Combine(cfg, Plugin.Guid + ".season");
                if (File.Exists(mark) && File.ReadAllText(mark).Trim() == Season) return;
                string beta = Path.Combine(cfg, Plugin.Guid + ".beta");
                foreach (string name in new[] { ".aimtrainer.stats.txt", ".aimtrainer.stats.txt.edited", ".aimtrainer.stats.txt.old", ".aimtrainer.time.txt", ".routes.txt" })
                {
                    string from = Path.Combine(cfg, Plugin.Guid + name);
                    if (!File.Exists(from)) continue;
                    Directory.CreateDirectory(beta);
                    string to = Path.Combine(beta, Plugin.Guid + name);
                    if (File.Exists(to)) File.Delete(to);
                    File.Move(from, to);
                }
                string ghosts = Path.Combine(cfg, Plugin.Guid + ".ghosts");
                if (Directory.Exists(ghosts))
                {
                    Directory.CreateDirectory(beta);
                    string to = Path.Combine(beta, Plugin.Guid + ".ghosts");
                    if (Directory.Exists(to)) Directory.Delete(to, true);
                    Directory.Move(ghosts, to);
                }
                File.WriteAllText(mark, Season);
                Plugin.Log.LogInfo("Fresh start: your beta scores are kept in " + beta);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Fresh start: " + e.Message); }
        }
    }
}
