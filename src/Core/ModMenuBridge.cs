// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;

namespace Strafth
{
    // Optional page in Kestrel's Mod Menu. Only touched when that mod is installed.
    internal static class ModMenuBridge
    {
        public const string Guid = "kestrel.straftat.modmenu";

        // Everything is set in the STRAFTH menu, so Mod Menu only shows the key that opens it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Register()
        {
            var hide = new List<ConfigEntryBase>();
            foreach (var kv in Plugin.Settings) if (kv.Value != CoreConfig.MenuKey) hide.Add(kv.Value);
            ModMenu.Api.ModMenuCustomisation.HideEntries(hide);
        }
    }
}
