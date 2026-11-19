// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Strafth.AimTrainer;
using Strafth.Duels;
using UnityEngine;
using Object = UnityEngine.Object;
using UnityEngine.UI;

namespace Strafth
{
    // Patches both the trainer and duels go through: shots, damage and kills, the arena's guns, and a few things
    // the game does that don't belong in an arena. Each one checks whether an arena is up (or a bot or a duel
    // player is involved) and otherwise leaves the game alone.
    internal static class ArenaPatches
    {
        private static readonly Type T = typeof(ArenaPatches);

        public static void Apply()
        {
            foreach (MethodInfo target in Patcher.Find((Type t, MethodInfo m) => IsWeapon(t) && m.Name == "ShootServer" && Patcher.Takes(m, typeof(float), typeof(Vector3), typeof(Vector3))))
            {
                Patcher.Patch(target, T, "ShootPrefix", null);
            }
            foreach (MethodInfo target in Patcher.Find((Type t, MethodInfo m) => IsWeapon(t) && m.Name.StartsWith("RpcLogic___ShootObserversEffect", StringComparison.Ordinal)))
            {
                Patcher.Patch(target, T, "ShotEffectPrefix", null);
            }
            foreach (MethodInfo target in Patcher.Find((Type t, MethodInfo m) => m.Name == "KillServer" && Patcher.Takes(m, typeof(PlayerHealth))))
            {
                Patcher.Patch(target, T, "KillPrefix", null);
            }
            foreach (MethodInfo target in Patcher.Find((Type t, MethodInfo m) => m.Name.StartsWith("RpcLogic___KillServer", StringComparison.Ordinal) && Patcher.Takes(m, typeof(PlayerHealth))))
            {
                Patcher.Patch(target, T, "KillLogicPrefix", null);
            }
            foreach (MethodInfo target in Patcher.Find((Type t, MethodInfo m) => IsWeapon(t) && m.Name.StartsWith("RpcLogic___GiveDamage", StringComparison.Ordinal) && Patcher.Takes(m, typeof(float), typeof(PlayerHealth))))
            {
                Patcher.Patch(target, T, "DamagePrefix", null);
            }
            foreach (MethodInfo target in Patcher.Find((Type t, MethodInfo m) => t == typeof(PlayerHealth) && m.Name.StartsWith("RpcLogic___RemoveHealth", StringComparison.Ordinal) && Patcher.Takes(m, typeof(float))))
            {
                Patcher.Patch(target, T, "RemoveHealthPrefix", null);
            }
            foreach (MethodInfo sk in Patcher.Find((Type t, MethodInfo m) => t == typeof(PlayerHealth) && m.Name.StartsWith("RpcLogic___SetKiller", StringComparison.Ordinal) && Patcher.Takes(m, typeof(Transform))))
            {
                Patcher.Patch(sk, T, "SetKillerPrefix", null);
            }
            Patcher.Pre(typeof(PlayerHealth), "Explode", T, "ExplodePrefix");
            RealNames.Patch();
            ModLists.Patch();
            Patcher.Pre(typeof(PlayerHealth), "DisablePlayerObjectWhenKilled", T, "DisablePrefix");
            Patcher.Pre(typeof(Weapon), "FriendlyFireCheck", T, "FriendlyFirePrefix");
            foreach (MethodInfo target in Patcher.Find((Type t, MethodInfo m) => IsWeapon(t) && m.Name == "RemoveAmmo" && m.GetParameters().Length == 0))
            {
                Patcher.Patch(target, T, "SkipForArenaGun", null);
            }
            string[] cameraKicks = new string[3] { "CameraAnimation", "CameraRevolverAnimation", "AltCameraRevolverAnimation" };
            foreach (string method in cameraKicks)
            {
                Patcher.Pre(typeof(Weapon), method, T, "SkipForTunedGun");
            }
            Patcher.Pre(typeof(ItemBehaviour), "Start", T, "ItemStartPrefix", "ItemStartPostfix");
            cameraKicks = new string[5] { "IncreaseHeadshotsAmount", "IncreaseBodyshotsAmount", "IncreaseKillsAmount", "RecordAchievementKill", "RecordAchievementHat" };
            foreach (string method2 in cameraKicks)
            {
                Patcher.Pre(typeof(Settings), method2, T, "SkipInArena");
            }
            Patcher.Pre(typeof(PlayerPickup), "HandleDrop", T, "SkipInArena");
            Patcher.Pre(typeof(PlayerPickup), "HandleInteraction", T, "SkipInArena");
            Patcher.Pre(typeof(PlayerHealth), "Update", T, "HealthUpdatePrefix");
            foreach (MethodInfo target in Patcher.Find((Type t, MethodInfo m) => typeof(Shotgun).IsAssignableFrom(t) && m.Name == "ShootServer" && Patcher.Takes(m, typeof(float), typeof(Vector3), typeof(Vector3))))
            {
                Patcher.Patch(target, T, "PelletPrefix", null, 800);
            }
            foreach (MethodInfo target in Patcher.Find((Type t, MethodInfo m) => IsWeapon(t) && m.Name == "GiveDamage" && Patcher.Takes(m, typeof(float), typeof(PlayerHealth), typeof(string))))
            {
                Patcher.Patch(target, T, "GiveDamagePrefix", null, 800);
            }
            Patcher.Pre(typeof(PredictedProjectile), "HandleCollision", T, "ProjectilePrefix");
            Patcher.Post(typeof(PredictedProjectile), "Initialize", T, "ProjectileMadePostfix");
            Patcher.Pre(typeof(DualLauncher), "ServerFire", T, "LauncherFirePrefix");
            Patcher.Pre(typeof(DualLauncher), "Fire", T, "LauncherShotPrefix");
            foreach (MethodInfo target in Patcher.Find((Type t, MethodInfo m) => IsWeapon(t) && m.Name.StartsWith("RpcLogic___SpawnBulletTrail_", StringComparison.Ordinal)))
            {
                Patcher.Patch(target, typeof(Gear), "TrailPrefix", "TrailPostfix");
            }
            foreach (MethodInfo target in Patcher.Find((Type t, MethodInfo m) => IsWeapon(t) && m.Name.StartsWith("RpcLogic___SpawnVFX", StringComparison.Ordinal)))
            {
                Patcher.Patch(target, T, "ImpactPrefix", null);
            }
            Patcher.Pre(typeof(BulletSound), "Start", T, "BulletSoundPrefix");
            Patcher.Pre(typeof(Suppression), "SuppressionTrigger", T, "WhizPrefix");
            Patcher.Pre(typeof(FirstPersonController), "HandleTaunt", T, "SkipTaunt");
            Patcher.Pre(typeof(FirstPersonController), "SetZoom", typeof(DuelSession), "ZoomPrefix");
            Patcher.Pre(typeof(FirstPersonController), "SetZoomToggle", typeof(DuelSession), "ZoomPrefix");
            Patcher.Pre(typeof(FirstPersonController), "AboubiPlayServer", T, "SkipTaunt");
            foreach (MethodInfo target in Patcher.Find((Type t, MethodInfo m) => t == typeof(FirstPersonController) && m.Name.StartsWith("RpcLogic___AboubiPlay", StringComparison.Ordinal)))
            {
                Patcher.Patch(target, T, "SkipTaunt", null);
            }
            Patcher.Pre(typeof(EjectedCaseScript), "OnParticleCollision", T, "SkipInArena");
            Patcher.Post(typeof(EjectedCaseScript), "Awake", T, "CasingPostfix");
            Patcher.Post(typeof(SceneMotor), "Update", T, "SceneMotorPostfix");
            Patcher.Pre(typeof(PauseManager), "Update", T, "PausePrefix", "PausePostfix");
            Patcher.Pre(typeof(PauseManager), "WriteLog", T, "KillLogPrefix");
            ModeLocks.Apply();
            Patcher.Pre(typeof(PauseManager), "ChangeAmmoText", T, "AmmoTextPrefix");
            Patcher.Pre(typeof(ItemBehaviour), "OnFocus", T, "GrabPromptPrefix");
            static bool IsWeapon(Type t)
            {
                return typeof(Weapon).IsAssignableFrom(t);
            }
        }

        // No "gun name [e]" when you look at a gun in a match: there's nothing to pick up, everyone's guns are handed out.
        private static bool GrabPromptPrefix()
        {
            if (!DuelSession.Active) return true;
            var pm = PauseManager.Instance;
            if (pm != null && pm.grabPopup != null && pm.grabPopup.gameObject.activeSelf) pm.grabPopup.gameObject.SetActive(false);
            return false;
        }

        // No ammo count in the multiplayer modes, on the minimal hud or the full one (it copies the same text).
        private static void AmmoTextPrefix(ref string text, ref string reloadText)
        {
            if (!DuelSession.Active) return;
            text = "";
            reloadText = "";
        }

        // During a match the kill feed comes from the host, one line per kill that counted (DuelSession.Feed). The
        // game's own lines are written by the shooter whenever their gun thinks it killed someone: for hits the host
        // didn't count (spawn protection, a respawn on its way), several times for one kill, or not at all.
        private static bool KillLogPrefix(string text)
        {
            if (!DuelSession.Active || DuelSession.OwnFeedLine || string.IsNullOrEmpty(text)) return true;
            bool kill = (text.Contains(" with a") && text.Contains(" by ")) || text.Contains("fell into the void")
                        || text.Contains("commited suicide") || text.EndsWith(" died", System.StringComparison.Ordinal);
            return !kill;
        }

        private static bool InArena { get { return Trainer.Active || DuelSession.Active; } }

        // ---------------------------------------------------------- shots, damage, kills

        // On the shooter's side, before the gun works out what it hit.
        private static void ShootPrefix(Weapon __instance, Vector3 __1, Vector3 __2)
        {
            if (Trainer.I != null) Trainer.I.OnShot(__instance, __1, __2);
            if (DuelSession.I != null) DuelSession.I.OnShot(__instance, __1, __2);
        }

        // A shot's sound and flash, see Gear.ShotEffect. In the vamp modes the other players' guns are silent.
        private static bool ShotEffectPrefix(Weapon __instance)
        {
            if (DuelSession.I != null) DuelSession.I.MuteIfEnemy(__instance);
            if (!Gear.ShotEffect(__instance)) return false;
            // your own smash rocket launcher: just the sound, its big muzzle flash covered the screen for a moment
            if (DuelSession.SmashActive && __instance.IsOwner && __instance is DualLauncher && GunTags.KindOf(__instance) == GunKind.Rocket)
            {
                if (__instance.fireClip != null && __instance.audio != null) __instance.audio.PlayOneShot(__instance.fireClip);
                return false;
            }
            return true;
        }

        private static void PelletPrefix(Shotgun __instance, ref Vector3 __2)
        {
            float tight;
            if (GunTags.Pattern(__instance, out tight)) __2 = GunTags.PelletDirection(__instance, __2, tight);
        }

        private static void ImpactPrefix(Weapon __instance) { if (DuelSession.I != null) DuelSession.I.NoteImpact(__instance); }
        private static bool BulletSoundPrefix() { return !(DuelSession.I != null && DuelSession.I.MuteImpactNow); }
        private static bool WhizPrefix() { return !(DuelSession.Active && DuelSession.I.Mode.Vamp > 0f); }

        private static void LauncherFirePrefix(DualLauncher __instance, Vector3 __0, Vector3 __1)
        {
            if (DuelSession.I != null) DuelSession.I.SmashRocketFired(__instance, __0, __1);
        }

        private static void ProjectileMadePostfix(PredictedProjectile __instance, GameObject __4)
        {
            if (DuelSession.I != null) DuelSession.I.SmashRocketMade(__instance, __4);
        }

        private static bool ProjectilePrefix(PredictedProjectile __instance)
        {
            if (DuelSession.I == null)
            {
                return true;
            }
            if (DuelSession.I.SmashProjectile(__instance))
            {
                return false;
            }
            if (DuelSession.SmashActive && Time.unscaledTime >= nextRocketNote)
            {
                nextRocketNote = Time.unscaledTime + 10f;
                Plugin.Log.LogWarning("Smash: a rocket from outside the match went off the game's way");
            }
            return true;
        }

        // no taunts in smash: the number keys pick your gun, and nobody hears anyone else's either
        private static bool SkipTaunt()
        {
            if (!DuelSession.SmashActive)
            {
                return !DuelSession.GunGameMelee;
            }
            return false;
        }

        private static bool HealthUpdatePrefix(PlayerHealth __instance)
        {
            if (!InArena || !__instance.IsOwner) return true;
            __instance.shouldDropWeapon = false;
            if (DuelSession.Active) __instance.isDeadFromTargetRpc = false;
            return true;
        }

        // The shooter's side of a kill.
        private static bool KillPrefix(object __instance, PlayerHealth __0)
        {
            if (Game.IsBot(__0))
            {
                TrainerPatches.BotKillFrame = Time.frameCount;
                if (Trainer.Active) Sounds.Kill();
                return true;
            }
            return DuelSession.I == null || DuelSession.I.ShooterKill(__instance as Weapon, __0);
        }

        // The server's side of a kill.
        private static bool KillLogicPrefix(object __instance, PlayerHealth __0)
        {
            if (Game.IsBot(__0))
            {
                // the trainer counts bot deaths itself, the game's round logic must not see them
                __0.sync___set_value_isShot(true, true);
                __0.sync___set_value_health(-8f, true);
                return false;
            }
            return DuelSession.I == null || DuelSession.I.HostKill(__instance as Weapon, __0);
        }

        private static bool DamagePrefix(Weapon __instance, float __0, PlayerHealth __1)
        {
            return DuelSession.I == null || DuelSession.I.HostDamage(__instance, __0, __1);
        }

        // Who fired the rocket about to hurt someone (gun game credits rocket kills with it).
        private static void SetKillerPrefix(PlayerHealth __instance, Transform __0)
        {
            if (DuelSession.I != null) DuelSession.I.HostSetKiller(__instance, __0);
        }

        private static bool RemoveHealthPrefix(PlayerHealth __instance, float __0)
        {
            return DuelSession.I == null || DuelSession.I.HostRemoveHealth(__instance, __0);
        }

        private static bool ExplodePrefix(PlayerHealth __instance)
        {
            return DuelSession.I == null || !DuelSession.I.Spare(__instance);
        }

        private static bool DisablePrefix(PlayerHealth __instance)
        {
            return !(DuelSession.I != null && DuelSession.I.IsMember(__instance));
        }

        // Bots and the other duel players can always be shot, whatever the teams are.
        private static bool FriendlyFirePrefix(PlayerHealth __0, ref bool __result)
        {
            if (!Game.IsBot(__0) && !(DuelSession.I != null && DuelSession.I.IsMember(__0))) return true;
            __result = false;
            return false;
        }

        // ---------------------------------------------------------- the arena's guns

        private static bool SkipForArenaGun(Weapon __instance)
        {
            var g = Gear.Of(__instance);
            if (g != null) return !g.TunedFor(__instance);
            var d = DuelSession.I;
            return !(d != null && d.IsDuelGun(__instance) && d.TunedGun(__instance));
        }

        private static bool SkipForTunedGun(Weapon __instance, MethodBase __originalMethod)
        {
            if (GunTags.NoKick(__instance)) return false;
            // the ar in the air leaps keeps its kick, moving your aim itself (Trainer.KickInstead)
            if (Scenarios.KeepsRecoil(GunTags.KindOf(__instance)))
            {
                string n = __originalMethod != null ? __originalMethod.Name : "";
                if (n != "CameraAnimation" && Trainer.KickInstead(__instance, n == "AltCameraRevolverAnimation" ? 3f : 1f)) return false;
                return true;
            }
            var g = Gear.Of(__instance);
            return !(g != null && g.TunedFor(__instance));
        }

        // A gun spawned for a duel shows up on the other players' side without a parent, and the gun's Start needs one
        // (for its floating bob). Only guns that appear inside the duel arena are touched.
        private static void ItemStartPrefix(ItemBehaviour __instance)
        {
            var d = DuelSession.I;
            if (__instance.transform.parent != null || __instance.dispenserStart || !DuelSession.Active) return;
            if (!d.InArenaSpace(__instance.transform.position) || d.Shelf == null) return;
            __instance.transform.SetParent(d.Shelf, true);
        }

        // If someone grabbed the gun before its Start ran on this side, Start just gave it the big first person scale
        // and its floating bob, in their hand. Put it back the way the game holds a gun in another player's hand.
        private static void ItemStartPostfix(ItemBehaviour __instance)
        {
            if (!DuelSession.Active) return;
            var pk = __instance.playerPickup;
            if (pk == null || pk.IsOwner) return;
            __instance.KillTweens();
            __instance.transform.localScale = Vector3.one;
            var hold = pk.pickupPositionOnline;
            if (hold != null && hold.Length > 0 && hold[0] != null)
            {
                __instance.transform.position = hold[0].position;
                __instance.transform.rotation = hold[0].rotation;
            }
        }

        // ---------------------------------------------------------- the rest

        private static bool SkipInArena() { return !InArena; }

        // No bullet casings in the arena.
        private static void CasingPostfix(EjectedCaseScript __instance)
        {
            if (InArena && __instance != null) Object.Destroy(__instance.gameObject);
        }

        // No "explore mode" text in the arena, the STRAFTH box or on a route trainer map; it comes back on the map.
        // Its graphics are switched off rather than the object, since the game turns the object back on every frame.
        private static readonly FieldInfo ExploreText = AccessTools.Field(typeof(SceneMotor), "explorationText");
        private static readonly List<UnityEngine.UI.Graphic> exploreHidden = new List<UnityEngine.UI.Graphic>();
        private static bool boxHud,exploreDone;
        private static GameObject exploreGo;

        private static void SceneMotorPostfix(SceneMotor __instance)
        {
            ModeLocks.TryChatCommands();
            ModeLocks.TickPresence();
            var p = Game.LocalPlayer;
            bool inBox = p != null && HomeBox.Inside(p.transform.position);
            // no health in the box either; the arenas look after their own hud
            if (inBox) { HudLock.Force(p); boxHud = true; }
            // out of the box: the health back (an arena that hides it hides it again right away)
            else if (boxHud) { boxHud = false; HudLock.Restore(); }
            // no game speedometer anywhere in STRAFTH: the trainer, every multiplayer mode, the box and route maps (the
            // route hud has its own)
            if (inBox || InArena || Routes.RouteTrainer.OnMapNow) Speedo.Hide();
            else Speedo.Show();
            HomeBox.Tick();
            NoSway.Tick(DuelSession.Active && DuelSession.I.Mode.Id == DuelMode.VampLg1v1);
            // (and on a route trainer map, like the trainer)
            if (InArena || inBox || Routes.RouteTrainer.OnMapNow)
            {
                if (ExploreText == null) return;
                var go = ExploreText.GetValue(__instance) as GameObject;
                // once per text object: if nothing was on to switch off, it isn't looked through again every frame
                if (go == null || go == exploreGo) return;
                exploreGo = go;
                exploreDone = true;
                foreach (var g in go.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                    if (g.enabled) { g.enabled = false; exploreHidden.Add(g); }
            }
            else if (exploreDone)
            {
                exploreDone = false;
                exploreGo = null;
                foreach (var g in exploreHidden) if (g != null) g.enabled = true;
                exploreHidden.Clear();
            }
        }

        // The multiplayer modes have their own scoreboard on tab. The game switches its tab screen on every frame
        // tab is held; switching it back off afterwards made it rebuild its whole canvas every frame, which is what
        // dropped the fps. So during a match the game is handed a stand-in to switch instead, and its real tab
        // screen just stays off.
        private static GameObject tabStandIn,tabReal,tabSaved;

        private static void PausePrefix(PauseManager __instance)
        {
            // never leave the stand-in in place, even if something went wrong last frame
            if (tabStandIn != null && __instance.tabScreen == tabStandIn && tabSaved != null) __instance.tabScreen = tabSaved;
            tabReal = null;
            if (!DuelSession.Active || __instance.tabScreen == null) return;
            if (tabStandIn == null)
            {
                tabStandIn = new GameObject("ST_TabStandIn");
                tabStandIn.SetActive(false);
                Object.DontDestroyOnLoad(tabStandIn);
            }
            if (__instance.tabScreen == tabStandIn) return;
            tabReal = tabSaved = __instance.tabScreen;
            __instance.tabScreen = tabStandIn;
        }

        private static void PausePostfix(PauseManager __instance)
        {
            if (tabReal != null)
            {
                __instance.tabScreen = tabReal;
                if (tabReal.activeSelf) tabReal.SetActive(false);
                tabReal = null;
                if (tabStandIn != null && tabStandIn.activeSelf) tabStandIn.SetActive(false);
            }
            TrainerPatches.CountdownCursor(__instance);
            DuelSession.CountdownCursor(__instance);
            FrameCap();
        }

        // The game caps the main menu at 90 fps and goes back to your own fps setting once the main menu scene isn't
        // the active one. Starting the aim trainer from the main menu can leave the main menu scene active under the
        // map, so the cap stayed. In the arena the fps is always your own setting.
        private static bool capNoted;
        private static float arenaSince = -1f;
        private static int arenaFrames;
        private static bool fpsReported;

        internal static void FrameCap()
        {
            // in an arena, or anywhere you have a player in a map (a STRAFTH mode on a real map, started from the
            // home screen): the home screen's cap has no business there
            bool inMap = InArena || (Application.targetFrameRate == 90 && Game.LocalPlayer != null);
            if (!inMap) { arenaSince = -1f; return; }
            // once a game, 5 s into the arena: what decides the frame rate, to find a cap that isn't this one
            if (arenaSince < 0f) { arenaSince = Time.unscaledTime; arenaFrames = 0; }
            arenaFrames++;
            if (!fpsReported && Time.unscaledTime - arenaSince > 5f)
            {
                fpsReported = true;
                var st = Settings.Instance;
                Plugin.Log.LogInfo("fps: " + Mathf.RoundToInt(arenaFrames / (Time.unscaledTime - arenaSince)) + " in the arena, target " + Application.targetFrameRate
                    + ", vsync " + QualitySettings.vSyncCount + ", fps limit " + (st != null ? (st.targetFpsToggle ? "on " + st.targetFps : "off") : "?")
                    + ", active scene " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + ", screen " + Screen.currentResolution.refreshRate + " Hz");
            }
            var s = Settings.Instance;
            if (s == null) return;
            int want = s.targetFpsToggle && s.targetFps > 30 ? s.targetFps : -1;
            if (Application.targetFrameRate == want) return;
            if (!capNoted) { capNoted = true; Plugin.Log.LogInfo("fps: the arena was capped at " + Application.targetFrameRate + ", back to " + (want < 0 ? "uncapped" : want.ToString())); }
            Application.targetFrameRate = want;
        }


        private static bool GiveDamagePrefix(Weapon __instance, PlayerHealth __1, string __2)
        {
            if (Trainer.I != null && !Trainer.I.Hurts(__1)) return false;
            if (!(DuelSession.I == null))
            {
                return !DuelSession.I.SmashShooterHit(__instance, __1, __2);
            }
            return true;
        }


        private static bool LauncherShotPrefix(DualLauncher __instance)
        {
            return GunTags.KindOf(__instance) != GunKind.Lightning;
        }


        private static float nextRocketNote;
    }
}
