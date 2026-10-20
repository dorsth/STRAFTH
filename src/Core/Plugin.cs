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

[assembly: AssemblyTitle("STRAFTH")]
[assembly: AssemblyDescription("STRAFTH for STRAFTAT. Dorsth was here.")]
[assembly: AssemblyVersion("1.9.4.0")]
[assembly: StraftatMod(isVanillaCompatible: true)]

namespace Strafth
{
    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency(ModMenuBridge.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "dorsth.straftat.strafth";
        public const string Name = "STRAFTH";
        public const string Version = "1.9.4";

        // the mod used to be called AimTrainer, its settings and scores carry over
        internal const string OldGuid = "dorsth.straftat.aimtrainer";

        internal static ManualLogSource Log;
        internal static Harmony Harmony;
        internal static ConfigFile Settings;
        internal static Plugin I;

        private void Awake()
        {
            I = this;
            Log = base.Logger;
            Settings = Config;
            CarryOverOldConfig();
            QuietLog.Install();
            Config.SaveOnConfigSet = false;
            CoreConfig.Bind(Config);
            Harmony = new Harmony("dorsth.straftat.strafth");
            CorePatches.Apply();
            Lobby.Apply();
            gameObject.AddComponent<Shell>();
            gameObject.AddComponent<Net>();
            gameObject.AddComponent<Ban>();
            Features.Add(new ArenaFeature());
            foreach (Feature f in Features.All)
            {
                try
                {
                    f.Init(Config, gameObject);
                }
                catch (Exception ex)
                {
                    Log.LogError(f.Name + " failed to load: " + ex);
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
            Config.Save();
            Log.LogInfo("STRAFTH " + Version + " loaded. Dorsth was here.");
        }

        // When you close the game. Some players' games stay open after the window is gone (Steam stuck on "stopping");
        // the cause isn't known. A background timer ends the game if it's still closing 10 seconds later. It does
        // nothing when the game closes normally: it ends with the game.
        private void OnApplicationQuit()
        {
            Config.Save();
            try
            {
                var watchdog = new System.Threading.Thread(() =>
                {
                    System.Threading.Thread.Sleep(10000);
                    try { System.Diagnostics.Process.GetCurrentProcess().Kill(); } catch { }
                }) { IsBackground = true, Name = "STRAFTH close" };
                watchdog.Start();
            }
            catch { }
        }

        private void CarryOverOldConfig()
        {
            try
            {
                string old = Path.Combine(Paths.ConfigPath, OldGuid + ".cfg");
                if (File.Exists(Config.ConfigFilePath) || !File.Exists(old)) return;
                File.Copy(old, Config.ConfigFilePath);
                Config.Reload();
            }
            catch (Exception e) { Log.LogWarning("Could not carry over the old settings: " + e.Message); }
        }
    }

    // Settings that belong to the mod itself rather than one feature.
    internal static class CoreConfig
    {
        public static ConfigEntry<KeyCode> MenuKey;

        public static void Bind(ConfigFile c)
        {
            MenuKey = c.Bind("Keys", "Menu", KeyCode.F7, "Opens the STRAFTH menu.");
            CarryOver(c, new ConfigDefinition("Keys", "Open menu"), MenuKey);
            // rebinding it in another config menu is saved right away
            MenuKey.SettingChanged += (s, e) => c.Save();
        }

        // picks up a value saved under an older name
        private static void CarryOver(ConfigFile c, ConfigDefinition old, ConfigEntryBase now)
        {
            try
            {
                var orphans = HarmonyLib.AccessTools.Property(typeof(ConfigFile), "OrphanedEntries")?.GetValue(c, null) as Dictionary<ConfigDefinition, string>;
                string value;
                if (orphans == null || !orphans.TryGetValue(old, out value)) return;
                now.SetSerializedValue(value);
                orphans.Remove(old);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not carry over " + old.Key + ": " + e.Message); }
        }
    }

    internal static class CorePatches
    {
        public static void Apply()
        {
            Patcher.Pre(typeof(PauseManager), "Update", typeof(CorePatches), nameof(PauseUpdatePrefix));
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
