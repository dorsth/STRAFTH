// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Strafth
{
    // The game's minimal hud without the health and ammo readouts: in the trainer, and in instagib where one hit
    // kills anyway. Called every frame while it applies, the game puts its hud back on its own.
    internal static class HudLock
    {
        private static readonly FieldInfo SetupHud = AccessTools.Field(typeof(PlayerSetup), "hudObject");
        private static FirstPersonController cached;
        private static PlayerSetup setup;
        private static GameObject hud;
        private static bool forced;

        public static void Force(FirstPersonController p)
        {
            try
            {
                forced = true;
                var pm = PauseManager.Instance;
                if (pm == null) return;
                if (p != cached)
                {
                    cached = p;
                    setup = p != null ? p.GetComponent<PlayerSetup>() : null;
                    hud = setup != null && SetupHud != null ? SetupHud.GetValue(setup) as GameObject : null;
                }
                if (setup != null && pm.minimalistUi != null)
                {
                    if ((hud != null && hud.activeSelf) || !pm.minimalistUi.activeSelf) setup.HideHUD(true);
                }
                if (pm.minimalistHealthText != null && pm.minimalistHealthText.enabled) pm.minimalistHealthText.enabled = false;
                if (pm.rightGunAmmo != null && pm.rightGunAmmo.gameObject.activeSelf) pm.rightGunAmmo.gameObject.SetActive(false);
                if (pm.leftGunAmmo != null && pm.leftGunAmmo.gameObject.activeSelf) pm.leftGunAmmo.gameObject.SetActive(false);
            }
            catch (System.Exception fail) { Plugin.WarnOnce("HudLock.Force", fail); }
        }

        public static void Restore()
        {
            if (!forced) return;
            forced = false;
            try
            {
                var pm = PauseManager.Instance;
                if (pm != null && pm.minimalistHealthText != null) pm.minimalistHealthText.enabled = true;
                if (pm != null && pm.rightGunAmmo != null) pm.rightGunAmmo.gameObject.SetActive(true);
                if (pm != null && pm.leftGunAmmo != null) pm.leftGunAmmo.gameObject.SetActive(true);
                var p = Game.LocalPlayer;
                var s = p != null ? p.GetComponent<PlayerSetup>() : null;
                if (s != null && Settings.Instance != null) s.HideHUD(Settings.Instance.minimalistUi);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Hud restore failed: " + e.Message); }
        }
    }
}
