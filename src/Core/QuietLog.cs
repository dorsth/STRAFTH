// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using UnityEngine;

namespace Strafth
{
    // The game logs a few warnings each time a player character is made: its two sound sources have no sound list,
    // and the networking notes actions only the owner may do. They're harmless, and every aim trainer bot is a copy
    // of the player character, so they pile up into thousands of lines, each one written to the game's log and
    // BepInEx's. Unity's log goes through one handler; this one sits in front of it and drops only those messages,
    // everything else passes. In every game, not only STRAFTH's.
    internal sealed class QuietLog : ILogHandler
    {
        private static readonly string[] Dropped =
        {
            "NetworkAudioClips instance has not been assigned for this NetworkAudioSource",
            "Cannot complete action because you are not the owner of this object",
            "Cannot complete action because client is not active",
        };

        private readonly ILogHandler next;
        private QuietLog(ILogHandler next) { this.next = next; }

        public static void Install()
        {
            try
            {
                ILogHandler current = Debug.unityLogger.logHandler;
                if (current == null || current is QuietLog) return;
                Debug.unityLogger.logHandler = new QuietLog(current);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Quiet log: " + e.Message); }
        }

        public void LogFormat(LogType logType, UnityEngine.Object context, string format, params object[] args)
        {
            if (logType == LogType.Warning && IsDropped(format, args)) return;
            next.LogFormat(logType, context, format, args);
        }

        public void LogException(Exception exception, UnityEngine.Object context) { next.LogException(exception, context); }

        private static bool IsDropped(string format, object[] args)
        {
            string text = format == "{0}" && args != null && args.Length > 0 ? args[0] as string : format;
            if (text == null) return false;
            foreach (string d in Dropped)
                if (text.StartsWith(d, StringComparison.Ordinal)) return true;
            return false;
        }
    }
}
