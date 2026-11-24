// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
// Core of the mod: loads the features, owns the menu window and the shared config.
// A feature (like the aim trainer) plugs into the menu with its own tabs and settings, see Feature.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using ComputerysModdingUtilities;
using HarmonyLib;
using UnityEngine;
using FishNet.Connection;
using Strafth.AimTrainer;
using System.Collections;
using System.Diagnostics;
using System.Globalization;

[assembly: AssemblyTitle("STRAFTH")]
[assembly: AssemblyDescription("An aim trainer, a route trainer and five multiplayer modes for STRAFTAT.")]
[assembly: AssemblyVersion("2.2.2.0")]
[assembly: AssemblyFileVersion("2.2.0.0")]
[assembly: StraftatMod(isVanillaCompatible: true)]

namespace Strafth
{
    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency(ModMenuBridge.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "dorsth.straftat.strafth";
        public const string Name = "STRAFTH";
        public const string Version = "2.2.2";

        internal static ManualLogSource Log;
        internal static Harmony Harmony;
        internal static ConfigFile Settings;
        internal static Plugin I;

        private void Awake()
        {
            I = this;
            Log = base.Logger;
            Settings = base.Config;
            QuietLog.Install();
            base.Config.SaveOnConfigSet = false;
            CoreConfig.Bind(base.Config);
            // before anything reads them: the beta's scores moved aside, once
            FreshStart.Run();
            Harmony = new Harmony("dorsth.straftat.strafth");
            CorePatches.Apply();
            Lobby.Apply();
            base.gameObject.AddComponent<Shell>();
            base.gameObject.AddComponent<Net>();
            base.gameObject.AddComponent<Ban>();
            base.gameObject.AddComponent<ShareSync>();
            Features.Add(new ArenaFeature());
            Features.Add(new Social.SocialFeature());
            foreach (Feature item in Features.All)
            {
                try
                {
                    item.Init(base.Config, base.gameObject);
                }
                catch (Exception ex)
                {
                    Log.LogError(item.Name + " failed to load: " + ex);
                }
            }
            if (Chainloader.PluginInfos.ContainsKey("kestrel.straftat.modmenu"))
            {
                try
                {
                    ModMenuBridge.Register();
                }
                catch (Exception ex2)
                {
                    Log.LogWarning("Mod Menu page failed to register: " + ex2.Message);
                }
            }
            base.Config.Save();
            string built = "";
            try { built = " (build " + System.IO.File.GetLastWriteTime(typeof(Plugin).Assembly.Location).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) + ")"; } catch (System.Exception fail) { Plugin.WarnOnce("Plugin.Awake", fail); }
            Log.LogInfo("STRAFTH " + Version + built + " loaded. Dorsth was here.");
            // BepInEx's manager object (every plugin's home) is a plain object the game destroys on the way into a lobby, unless something hides it (Mod Menu does): hidden here too, so STRAFTH works without Mod Menu.
            gameObject.hideFlags = HideFlags.HideAndDontSave;
            try { Updates.Start(this); } catch (Exception e) { Log.LogInfo("Updates: " + e.Message); }
        }

        private static readonly System.Collections.Generic.HashSet<string> Said = new System.Collections.Generic.HashSet<string>();

        // A failure STRAFTH carries on from: one line per place, the first time it happens.
        internal static void WarnOnce(string where, Exception fail)
        {
            if (Said.Count < 64 && Said.Add(where)) Log.LogWarning(where + ": " + fail.Message);
        }

        private void OnApplicationQuit()
        {
            base.Config.Save();
            try { AimTrainer.Trained.Save(); } catch (System.Exception fail) { Plugin.WarnOnce("Plugin.OnApplicationQuit", fail); }
            try { Leaderboard.HandBackTickets(); }
            catch (System.Exception fail) { Plugin.WarnOnce("Plugin.OnApplicationQuit", fail); }
        }
    }

    // Settings that belong to the mod itself rather than one feature.
    internal static class CoreConfig
    {
        public static ConfigEntry<KeyboardShortcut> MenuKey;
        public static ConfigEntry<string> MenuSpot;

        public static void Bind(ConfigFile c)
        {
            MenuKey = c.Bind("Keys", "Menu", new KeyboardShortcut(KeyCode.F7), "Opens the STRAFTH menu.");
            MenuSpot = c.Bind("Menu", "Window", "0,0", "Where the menu window is, from the middle of the screen. Drag its top bar to move it, double-click the bar to center it.");
            // rebinding it in another config menu is saved right away
            MenuKey.SettingChanged += (s, e) => c.Save();
        }
    }

    internal static class CorePatches
    {
        public static void Apply()
        {
            Patcher.Pre(typeof(PauseManager), "Update", typeof(CorePatches), nameof(PauseUpdatePrefix));
            Patcher.Pre(typeof(PauseManager), "Menu", typeof(CorePatches), nameof(PauseMenuPrefix));
            // the home screen opens its own menu panel on escape, apart from the pause script
            Patcher.Pre(typeof(WindowPositionTween), "Update", typeof(CorePatches), nameof(PauseMenuPrefix));
            foreach (var m in Patcher.Find((t, m) => t == typeof(SceneMotor) && m.Name.StartsWith("RpcLogic___EnterScene_", StringComparison.Ordinal)
                                                     && Patcher.Takes(m, typeof(string), typeof(FishNet.Connection.NetworkConnection))))
            {
                enterScene = m;
                Patcher.Patch(m, typeof(CorePatches), nameof(EnterScenePrefix), null);
            }
        }

        // Opening a map with no lobby yet (the game makes one on the way) can get stuck on the loading screen.
        // The game drops the main menu, then loads the map for your player, but your player can still be on its
        // way in, so it errors halfway and nothing loads. This waits for your player first, then lets it go on.
        private static MethodInfo enterScene;
        private static bool waitingToEnter,entering;
        private static readonly FieldInfo LobbyInstance = AccessTools.Field(typeof(LobbyController), "Instance");
        private static readonly FieldInfo LocalController = AccessTools.Field(typeof(LobbyController), "LocalPlayerController");

        private static bool LocalPlayerReady
        {
            get
            {
                if (LobbyInstance == null || LocalController == null) return true;
                var lc = LobbyInstance.GetValue(null) as LobbyController;
                return lc != null && (LocalController.GetValue(lc) as UnityEngine.Object) != null;
            }
        }

        private static bool EnterScenePrefix(SceneMotor __instance, string __0, FishNet.Connection.NetworkConnection __1)
        {
            if (entering || __1 == null || !__1.IsHost || LocalPlayerReady) return true;
            if (!waitingToEnter && Plugin.I != null)
            {
                waitingToEnter = true;
                Plugin.I.StartCoroutine(EnterWhenReady(__instance, __0, __1));
            }
            return false;
        }

        private static System.Collections.IEnumerator EnterWhenReady(SceneMotor motor, string scene, FishNet.Connection.NetworkConnection conn)
        {
            float until = Time.unscaledTime + 15f;
            while (!LocalPlayerReady && Time.unscaledTime < until) yield return null;
            // a moment more for your player to finish setting up
            yield return new WaitForSecondsRealtime(0.2f);
            waitingToEnter = false;
            if (motor == null || enterScene == null) yield break;
            Plugin.Log.LogInfo("Waited for your player before loading " + scene + ".");
            // still not there after the wait: let the game try anyway, as it would have
            if (!LocalPlayerReady) Plugin.Log.LogWarning("Your player still wasn't ready after 15s, loading anyway.");
            entering = true;
            try { enterScene.Invoke(motor, new object[] { scene, conn }); }
            catch (Exception e) { Plugin.Log.LogError("Loading " + scene + " failed: " + (e.InnerException ?? e)); }
            finally { entering = false; }
        }

        // Menu open: the game's pause script would lock the cursor every frame and the menu would unlock it again,
        // which makes the mouse flicker. While the menu is open the script waits and the game stays paused.
        // Escape closes the STRAFTH menu: that press doesn't also open or close the game's pause menu (in a map) or
        // its menu panel (on the home screen) under it.
        private static bool PauseMenuPrefix()
        {
            return !Shell.IsOpen && !Shell.SwallowEscape;
        }

        private static bool PauseUpdatePrefix(PauseManager __instance)
        {
            if (!Shell.IsOpen) return true;
            __instance.pause = true;
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
            return false;
        }
    }
}
