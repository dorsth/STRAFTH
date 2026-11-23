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

        // While a run is paused your view doesn't move: the players stand still then, so aiming in the pause menu
        // and shooting right after it would be free aim.
        public static bool LookPrefix(FirstPersonController __instance, out Vector2 __state)
        {
            __state = default(Vector2);
            if (Trainer.RunPaused && __instance == Game.LocalPlayer) return false;
            if (!RunLog.On) return true;
            __state = new Vector2(__instance.transform.eulerAngles.y, __instance.rotationX);
            if (__instance == Game.LocalPlayer && !Trainer.RunPaused) FrameSpots.BeforeMouseLook();
            return true;
        }

        public static void LookPostfix(FirstPersonController __instance, Vector2 __state)
        {
            if (!RunLog.On || __instance != Game.LocalPlayer || Trainer.RunPaused) return;
            RunLog.MouseLook(Mathf.DeltaAngle(__state.x, __instance.transform.eulerAngles.y), __instance.rotationX - __state.y);
            FrameSpots.AfterMouseLook();
        }

        // No reload starts while a run is paused.
        public static bool ReloadPrefix(ref System.Collections.IEnumerator __result)
        {
            if (!Trainer.RunPaused) return true;
            __result = NoReload();
            return false;
        }

        private static System.Collections.IEnumerator NoReload() { yield break; }

        private static readonly FieldInfo WaitSeconds = AccessTools.Field(typeof(WaitForSeconds), "m_Seconds");

        // A trainer gun's reload pauses with the run and carries on where it was when the run goes on: its waits
        // count only unpaused time. The game's own reload code runs as it is, only its waits are stretched.
        public static void ReloadPostfix(Weapon __instance, ref System.Collections.IEnumerator __result)
        {
            if (__result == null || WaitSeconds == null || Trainer.I == null || !Trainer.I.IsTrainerWeapon(__instance)) return;
            // the smith reloads 50% faster in every scenario (its reload takes two thirds of the time), its reload
            // animation played 50% faster to match
            __result = Pausable(__instance, __result, Trainer.I.HeldKind == GunKind.Smith ? SmithReload : 1f);
        }

        public const float SmithReload = 1.5f;

        private static System.Collections.IEnumerator Pausable(Weapon w, System.Collections.IEnumerator inner, float speed)
        {
            bool fast = speed != 1f && w.animator != null;
            bool first = true;
            while (inner.MoveNext())
            {
                // (the game starts the reload animation before its first wait)
                if (first && fast) w.animator.speed = speed;
                first = false;
                var wait = inner.Current as WaitForSeconds;
                if (wait == null) { yield return inner.Current; continue; }
                float left = (float)WaitSeconds.GetValue(wait) / speed;
                while (left > 0f)
                {
                    if (!Trainer.RunPaused) left -= Time.deltaTime;
                    yield return null;
                }
            }
            if (fast && w != null && w.animator != null && w.animator.speed == speed) w.animator.speed = 1f;
        }

        public static void Apply()
        {
            Patcher.Pre(typeof(PlayerHealth), "Awake", T, nameof(HealthAwakePrefix), nameof(HealthAwakePostfix));
            // the run log: how far the game's own mouse look turned your view
            Patcher.Pre(typeof(FirstPersonController), "HandleMouseLook", T, nameof(LookPrefix), nameof(LookPostfix));
            // and when in the frame it turned without the mouse
            FrameSpots.Who = () => RunLog.On && !Trainer.RunPaused ? Game.LocalPlayer : null;
            if (Plugin.I != null) FrameSpots.Install(Plugin.I.gameObject);

            // Bot copies of these would hook the game's shared input actions. Skip them on bots only.
            foreach (var t in new[] { typeof(FirstPersonController), typeof(PlayerPickup), typeof(PlayerShoot), typeof(FPArms) })
            {
                Patcher.Pre(t, "OnEnable", T, nameof(SkipForBot));
                Patcher.Pre(t, "OnDisable", T, nameof(SkipForBot));
            }
            Patcher.Pre(typeof(FPArms), "Update", T, nameof(SkipBotUpdate));
            Patcher.Pre(typeof(PlayerHealth), "OnDisable", T, nameof(SkipForBot));
            Patcher.Pre(typeof(PlayerValues), "Update", T, nameof(SkipBotUpdate));

            // the game's hit sounds stay on "default", otherwise the trainer plays its own
            foreach (var m in Patcher.Find((t, m) => typeof(Weapon).IsAssignableFrom(t) && m.Name == "LocalSound" && Patcher.Takes(m, typeof(int)) && m.GetParameters().Length == 1))
                Patcher.Patch(m, T, nameof(LocalSoundPrefix), null, Priority.First);
            foreach (var m in Patcher.Find((t, m) => t == typeof(PlayerHealth) && m.Name.StartsWith("RpcLogic___ExplodeForAll", System.StringComparison.Ordinal)))
                Patcher.Patch(m, T, nameof(ExplodePrefix), nameof(ExplodePostfix));

            // no reloading while a run is paused (the game's own reload only stops for its own pause menu)
            foreach (var m in Patcher.Find((t, m) => typeof(Weapon).IsAssignableFrom(t) && m.Name == "Reload" && m.GetParameters().Length == 0
                && m.ReturnType == typeof(System.Collections.IEnumerator)))
                Patcher.Patch(m, T, nameof(ReloadPrefix), nameof(ReloadPostfix));

            Patcher.Pre(typeof(PauseManager), "WriteLog", T, nameof(WriteLogPrefix));
            Patcher.Pre(typeof(Weapon), "TriggerEnvironment", T, nameof(HatHitPrefix));
            // bots never take the stunned look (the game's own script on them turns the body white while it can't move)
            foreach (var m in Patcher.Find((t, m) => t == typeof(PlayerSetup) && m.Name.StartsWith("RpcLogic___StunMatObservers", System.StringComparison.Ordinal)))
                Patcher.Patch(m, T, nameof(StunLookPrefix), null);
            // the kill flash (screen desaturates and warps)
            Patcher.Pre(typeof(Weapon), "KillShockWave", T, nameof(SkipWhileTraining));
            Patcher.Pre(typeof(FirstPersonController), "KillShockWave", T, nameof(SkipWhileTraining));
            // locked in place: no jumping, crouching or sliding, no movement input
            Patcher.Pre(typeof(FirstPersonController), "Jump", T, nameof(SkipWhileLocked));
            Patcher.Pre(typeof(FirstPersonController), "HandleCrouch", T, nameof(CrouchPrefix));
            Patcher.Post(typeof(FirstPersonController), "HandleMovementInput", T, nameof(MovementPostfix));
            // standing straight through the countdown and locked runs, whatever is held (see PosePostfix)
            Patcher.Post(typeof(FirstPersonController), "Update", T, nameof(PosePostfix));
            // a paused run holds you where you are: no falling, sliding or pushes until it goes on
            Patcher.Patch(AccessTools.Method(typeof(FirstPersonController), "Update"), T, nameof(FreezePrefix), null, Priority.First);
            Patcher.Patch(AccessTools.Method(typeof(CustomAddForce), "Update"), T, nameof(FreezeForcePrefix), null, Priority.First);
        }

        private static bool FreezePrefix(FirstPersonController __instance)
        {
            return !Trainer.RunPaused || __instance != Game.LocalPlayer;
        }

        private static bool FreezeForcePrefix(CustomAddForce __instance)
        {
            if (!Trainer.RunPaused) return true;
            var p = Game.LocalPlayer;
            return p == null || __instance.gameObject != p.gameObject;
        }

        private static bool otherModsPatched;
        private static FieldInfo slotName;

        // Runs once every mod has loaded. The CombatSounds mod plays its own hit sounds. In the trainer a sound set
        // to "default" lets CombatSounds play its sound, any other choice plays the trainer's instead.
        public static void PatchOtherMods()
        {
            if (otherModsPatched) return;
            otherModsPatched = true;
            var slot = Sounds.ModType(Sounds.CombatSoundsId, "CombatSounds.SoundSlot");
            var play = slot != null ? AccessTools.Method(slot, "Play") : null;
            if (play == null) return;
            slotName = AccessTools.Field(slot, "_name");
            Patcher.Patch(play, T, nameof(CombatSoundsPrefix), null, Priority.First);
        }

        private static bool CombatSoundsPrefix(object __instance)
        {
            if (!Trainer.Active) return true;
            int kind = (slotName != null ? slotName.GetValue(__instance) as string : null) switch
            {
                "Kill Sound" => 2,
                "Head Hit Sound" => 1,
                "Hit Sound" => 0,
                _ => -1,
            };
            return kind >= 0 && Sounds.GameSound(kind);
        }

        private static bool savedRagdollCam,savedIsDead;
        // the frame a gun last played its head sound: the body sound it plays with it that frame is a head hit too
        private static int headLayerFrame = -1;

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

        // The gun's own sound: 0 head, 1 body, 2 kill. In the trainer it's kept when that sound is set to
        // "default". On an arena gun (in the trainer and the multiplayer modes) the game's clip plays at the
        // effects volume, not the gun volume, unless CombatSounds plays its own for it.
        private static bool LocalSoundPrefix(Weapon __instance, int __0)
        {
            int kind;
            switch (__0)
            {
                case 0: headLayerFrame = Time.frameCount; kind = 1; break;
                case 1: kind = headLayerFrame == Time.frameCount ? 1 : 0; break;
                case 2: kind = 2; break;
                default: return true;
            }
            bool arenaGun = __instance != null && __instance.GetComponent<Gear.ShotSound>() != null;
            if (!Trainer.Active && !arenaGun) return true;
            if (Trainer.Active && !Sounds.GameSound(kind)) return false;
            if (Sounds.CombatSoundsReplaces(kind)) return true;
            if (!arenaGun) return true;
            Sounds.PlayGameClip(__0 switch { 1 => __instance.bodyHitClip, 0 => __instance.headHitClip, _ => __instance.deathClip });
            return false;
        }

        private static readonly AccessTools.FieldRef<FirstPersonController, bool> LeanLeft = AccessTools.FieldRefAccess<FirstPersonController, bool>("isLeaningLeft");
        private static readonly AccessTools.FieldRef<FirstPersonController, bool> LeanRight = AccessTools.FieldRefAccess<FirstPersonController, bool>("isLeaningRight");
        private static readonly MethodInfo EndSlide = AccessTools.Method(typeof(FirstPersonController), "EndSlide");

        // Standing up straight: no slide, no crouch, no lean. At the start of every scenario (a new one or the same
        // again), so nothing carries over from the last one.
        private static readonly AccessTools.FieldRef<FirstPersonController, bool> CrouchPress = AccessTools.FieldRefAccess<FirstPersonController, bool>("crouchPress");
        private static readonly AccessTools.FieldRef<FirstPersonController, Transform> LeanCamera = AccessTools.FieldRefAccess<FirstPersonController, Transform>("leanCamera");

        // Standing up straight, right away: no slide, no crouch, no lean, full height, the camera back at eye height
        // and level. At the start and the end of every run, so nothing carries over from the last one (the flags
        // alone weren't enough: the game only raises you back up over the next frames, and not while you're locked).
        public static void ResetPose(FirstPersonController p)
        {
            if (p == null) return;
            // a lean key still held from before doesn't count until it's let go
            leanGate = true;
            try { if (p.isSliding && EndSlide != null) EndSlide.Invoke(p, null); }
            catch (System.Exception e) { Plugin.Log.LogWarning("Pose reset (slide) failed: " + e.Message); }
            try
            {
                p.isSliding = false;
                p.IsSliding = false;
                p.isCrouching = false;
                p.isLeaning = false;
                CrouchPress(p) = false;
                LeanLeft(p) = false;
                LeanRight(p) = false;
                var slope = p.slopeSlideScript;
                if (slope != null)
                {
                    slope.isCrouchSlopeSliding = false;
                    slope.slopeSlideTrigger = false;
                    slope.slopeSlideTrigger2 = false;
                    slope.sprintSlideTrigger = false;
                }
                var cc = p.characterController;
                if (cc != null)
                {
                    float h = StandHeight(p);
                    cc.height = h;
                    cc.center = new Vector3(0f, h / 2f, 0f);
                }
                var lean = LeanCamera(p);
                if (lean != null)
                {
                    lean.localRotation = Quaternion.identity;
                    if (p.camController && cc != null) lean.localPosition = cc.center + new Vector3(0f, cc.height / 2f - 2.5f, 0f);
                }
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Pose reset failed: " + e.Message); }
        }

        private static readonly AccessTools.FieldRef<FirstPersonController, float> StandHeight = AccessTools.FieldRefAccess<FirstPersonController, float>("standHeight");
        private static readonly MethodInfo AdjustHeight = AccessTools.Method(typeof(FirstPersonController), "AdjustHeight");
        private static readonly object[] heightArg = new object[1];

        // Locked in place: no crouching or sliding, and you stand back up the way the game does it (skipping its
        // crouch step outright kept a slide or crouch from before the lock for the whole run).
        private static bool CrouchPrefix(FirstPersonController __instance)
        {
            if (SkipWhileLocked()) return true;
            if (__instance != Game.LocalPlayer) return false;
            if (__instance.isSliding || __instance.isCrouching) ResetPose(__instance);
            try
            {
                float h = StandHeight(__instance);
                var cc = __instance.characterController;
                if (AdjustHeight != null && cc != null && Mathf.Abs(cc.height - h) > 0.001f) { heightArg[0] = h; AdjustHeight.Invoke(__instance, heightArg); }
            }
            catch (System.Exception fail) { Plugin.WarnOnce("TrainerPatches.CrouchPrefix", fail); }
            return false;
        }

        private static bool leanGate;

        // After the player's own update: the game is paused during the countdown, so it doesn't stand you up or
        // straighten the camera itself; whatever was held when the run started stayed frozen in. Held straight
        // here every frame of the countdown, and no lean while locked in place or until the lean key is let go.
        private static void PosePostfix(FirstPersonController __instance)
        {
            if (!Trainer.Active || __instance != Game.LocalPlayer) return;
            if (Trainer.Countdown) { ResetPose(__instance); return; }
            if (leanGate)
            {
                bool held = (__instance.leanLeft != null && __instance.leanLeft.ReadValue<float>() > 0.1f) || (__instance.leanRight != null && __instance.leanRight.ReadValue<float>() > 0.1f);
                if (!held) leanGate = false;
            }
            if (leanGate || Trainer.Locked)
            {
                __instance.isLeaning = false;
                LeanLeft(__instance) = false;
                LeanRight(__instance) = false;
            }
        }

        private static bool SkipWhileLocked()
        {
            // no jump saved up in a pause for when it goes on
            if (Trainer.RunPaused) return false;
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
                __instance.currentInput = Vector2.zero;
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
        private static bool stunToldOnce;
        private static void StunLookPrefix(PlayerSetup __instance, ref int __0)
        {
            if (__0 == 0 || !Game.IsBot(__instance)) return;
            if (!stunToldOnce) { stunToldOnce = true; Plugin.Log.LogInfo("A bot was about to turn white (the game's stunned look), kept it off"); }
            __0 = 0;
        }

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
