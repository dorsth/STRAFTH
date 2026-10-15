// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;
using Strafth.Duels;

namespace Strafth.AimTrainer
{
    // Patches only the trainer needs: bots that are player copies, its own hit sounds, and holding you in place.
    // Everything here does nothing unless the trainer's arena is up or a bot is involved.
    internal static class TrainerPatches
    {
        public static bool Spawning;
        public static int BotKillFrame = -1;
        private static readonly System.Type T = typeof(TrainerPatches);
        private static readonly FieldInfo CurrentInput = AccessTools.Field(typeof(FirstPersonController), "currentInput");

        public static void LookPrefix(FirstPersonController __instance, out Vector2 __state)
        {
            __state = new Vector2(__instance.transform.eulerAngles.y, __instance.rotationX);
        }

        public static void LookPostfix(FirstPersonController __instance, Vector2 __state)
        {
            if (!RunLog.On || __instance != Game.LocalPlayer) return;
            RunLog.MouseLook(Mathf.DeltaAngle(__state.x, __instance.transform.eulerAngles.y), __instance.rotationX - __state.y);
        }

        public static bool ReloadPrefix(ref System.Collections.IEnumerator __result)
        {
            if (!Trainer.RunPaused) return true;
            __result = NoReload();
            return false;
        }

        private static System.Collections.IEnumerator NoReload() { yield break; }

        public static void Apply()
        {
            Patcher.Pre(typeof(PlayerHealth), "Awake", T, nameof(HealthAwakePrefix), nameof(HealthAwakePostfix));
            // the run log: how far the game's own mouse look turned your view
            Patcher.Pre(typeof(FirstPersonController), "HandleMouseLook", T, nameof(LookPrefix), nameof(LookPostfix));

            // Bot copies of these would hook the game's shared input actions. Skip them on bots only.
            foreach (var t in new[] { typeof(FirstPersonController), typeof(PlayerPickup), typeof(PlayerShoot), typeof(FPArms) })
            {
                Patcher.Pre(t, "OnEnable", T, nameof(SkipForBot));
                Patcher.Pre(t, "OnDisable", T, nameof(SkipForBot));
            }
            Patcher.Pre(typeof(FPArms), "Update", T, nameof(SkipBotUpdate));
            Patcher.Pre(typeof(PlayerHealth), "OnDisable", T, nameof(SkipForBot));
            Patcher.Pre(typeof(PlayerValues), "Update", T, nameof(SkipBotUpdate));

            // shots are silent, the trainer plays its own hit sounds
            foreach (var m in Patcher.Find((t, m) => typeof(Weapon).IsAssignableFrom(t) && m.Name == "LocalSound" && Patcher.Takes(m, typeof(int)) && m.GetParameters().Length == 1))
                Patcher.Patch(m, T, nameof(SkipWhileTraining), null, Priority.First);
            foreach (var m in Patcher.Find((t, m) => t == typeof(PlayerHealth) && m.Name.StartsWith("RpcLogic___ExplodeForAll", System.StringComparison.Ordinal)))
                Patcher.Patch(m, T, nameof(ExplodePrefix), nameof(ExplodePostfix));

            // no reloading while a run is paused (the game's own reload only stops for its own pause menu)
            foreach (var m in Patcher.Find((t, m) => typeof(Weapon).IsAssignableFrom(t) && m.Name == "Reload" && m.GetParameters().Length == 0
                && m.ReturnType == typeof(System.Collections.IEnumerator)))
                Patcher.Patch(m, T, nameof(ReloadPrefix), null);

            Patcher.Pre(typeof(PauseManager), "WriteLog", T, nameof(WriteLogPrefix));
            Patcher.Pre(typeof(Weapon), "TriggerEnvironment", T, nameof(HatHitPrefix));
            // the kill flash (screen desaturates and warps)
            Patcher.Pre(typeof(Weapon), "KillShockWave", T, nameof(SkipWhileTraining));
            Patcher.Pre(typeof(FirstPersonController), "KillShockWave", T, nameof(SkipWhileTraining));
            // locked in place: no jumping, crouching or sliding, no movement input
            Patcher.Pre(typeof(FirstPersonController), "Jump", T, nameof(SkipWhileLocked));
            Patcher.Pre(typeof(FirstPersonController), "HandleCrouch", T, nameof(SkipWhileLocked));
            Patcher.Post(typeof(FirstPersonController), "HandleMovementInput", T, nameof(MovementPostfix));
        }

        private static bool otherModsPatched;

        // Runs once every mod has loaded. The CombatSounds mod plays its own hit sounds; the trainer has its own while you're in it.
        public static void PatchOtherMods()
        {
            if (otherModsPatched) return;
            otherModsPatched = true;
            var slot = AccessTools.TypeByName("CombatSounds.SoundSlot");
            var play = slot != null ? AccessTools.Method(slot, "Play") : null;
            if (play != null) Patcher.Patch(play, T, nameof(SkipWhileTraining), null, Priority.First);
        }

        private static bool savedRagdollCam,savedIsDead;

        private static void HealthAwakePrefix(PlayerHealth __instance)
        {
            if (!Spawning) return;
            if (__instance.GetComponent<BotTag>() == null) __instance.gameObject.AddComponent<BotTag>();
            var kc = Game.KillCam;
            if (kc != null) { savedRagdollCam = kc.ragdollCam; savedIsDead = kc.isDead; }
        }

        private static void HealthAwakePostfix()
        {
            if (!Spawning) return;
            var kc = Game.KillCam;
            if (kc != null) { kc.ragdollCam = savedRagdollCam; kc.isDead = savedIsDead; }
        }

        private static bool SkipForBot(Component __instance) { return !(Spawning || Game.IsBot(__instance)); }

        // These run every frame for every player, so the bot check only happens while there are bots.
        private static bool SkipBotUpdate(Component __instance) { return !Trainer.HasBots || !Game.IsBot(__instance); }

        private static bool SkipWhileTraining() { return !Trainer.Active; }

        private static bool SkipWhileLocked()
        {
            if (!Trainer.Locked && !DuelSession.Frozen)
            {
                return !DuelSession.WatchLocked;
            }
            return false;
        }

        private static void MovementPostfix(FirstPersonController __instance)
        {
            if (Trainer.Locked || DuelSession.Frozen || DuelSession.WatchLocked)
            {
                if (CurrentInput != null)
                {
                    CurrentInput.SetValue(__instance, Vector2.zero);
                }
                Vector3 moveDirection = __instance.moveDirection;
                __instance.moveDirection = new Vector3(0f, moveDirection.y, 0f);
            }
        }

        // A bot dying writes nothing in the kill feed.
        private static bool WriteLogPrefix() { return Time.frameCount != BotKillFrame; }

        // Bots never throw their hat when they die, it goes with them. Ragdoll off: no body, hat or blood at all.
        private static bool ExplodePrefix(PlayerHealth __instance)
        {
            if (!Trainer.Active || !Game.IsBot(__instance))
            {
                return true;
            }
            PlayerSetup setup = __instance.GetComponent<PlayerSetup>();
            if (setup != null)
            {
                setup.hat = null;
            }
            return false;
        }

        private static void ExplodePostfix(PlayerHealth __instance, bool __runOriginal)
        {
            if (!__runOriginal) return;
            if (!Game.IsBot(__instance) || Trainer.I == null) return;
            var kc = Game.KillCam;
            if (kc != null && kc.ragdoll != null)
            {
                Trainer.I.AddDebris(kc.ragdoll.root.gameObject);
                kc.ragdoll = null;
                kc.triggerLookAtBody = false;
            }
            var ch = Crosshair.Instance;
            if (ch != null && ch.hatObj != null)
            {
                Object.Destroy(ch.hatObj);
                ch.hatObj = null;
            }
        }

        // Hats stay on when shot in the arena instead of flying off and lying around.
        private static bool HatHitPrefix(GameObject __0) { return !(Trainer.Active && __0 != null && __0.CompareTag("Hat")); }

        private static readonly FieldInfo PauseMenuField = AccessTools.Field(typeof(PauseManager), "pauseMenu");
        private static PauseManager pauseOwner;
        private static GameObject pauseMenu;

        public static bool PauseMenuOpen(PauseManager pm)
        {
            if (pm == null || PauseMenuField == null) return false;
            if (pm != pauseOwner) { pauseOwner = pm; pauseMenu = PauseMenuField.GetValue(pm) as GameObject; }
            return pauseMenu != null && pauseMenu.activeSelf;
        }

        // Countdown: game paused, cursor stays locked, unless a menu is up.
        public static void CountdownCursor(PauseManager pm)
        {
            if (!Trainer.Countdown || Shell.IsOpen || PauseMenuOpen(pm)) return;
            pm.pause = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}
