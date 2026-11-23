// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using DG.Tweening;
using HarmonyLib;
using Strafth.AimTrainer;
using Strafth.Duels;
using UnityEngine;
using HeathenEngineering.DEMO;
using TMPro;

namespace Strafth
{
    // Things switched off while you're in any STRAFTH mode (the box, the aim trainer, a multiplayer match), always,
    // with no setting: the camera shake when you land, the game's fly mode, and chat commands from the
    // ChatCommands mod (teleports and the like would break a scenario or a match). Your steam status shows STRAFTH
    // instead of the map.
    internal static class ModeLocks
    {
        private static readonly Type T = typeof(ModeLocks);

        public static bool InStrafth { get { return Trainer.Active || DuelSession.Active || HomeBox.InBox; } }
        // no chat commands and no flying on a route trainer map either (they'd skip the route)
        private static bool Locked { get { return InStrafth || Routes.RouteTrainer.OnMapNow; } }

        public static void Apply()
        {
            MethodInfo finalMoves = AccessTools.Method(typeof(FirstPersonController), "ApplyFinalMovements");
            if (finalMoves != null)
            {
                try
                {
                    Plugin.Harmony.Patch(finalMoves, null, null, new HarmonyMethod(AccessTools.Method(T, "LandingTranspiler")));
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogWarning("Landing shake patch failed: " + ex.Message);
                }
            }
            Patcher.Pre(typeof(FirstPersonController), "Update", T, "NoFly", "NoFly");
            Patcher.Pre(typeof(LobbyChatUILogic), "OnSendChatMessage", T, "ChatPrefix");
            Patcher.Pre(typeof(MatchChat), "Update", T, "NoChatInMenu");
            Patcher.Pre(typeof(RichPresenceManager), "SetStatusText", T, "StatusPrefix");
            Patcher.Pre(typeof(SteamLobby), "OnLobbyCreated", typeof(Game), "LobbyCreatedPrefix");
            Patcher.Post(typeof(KillCam), "Update", T, "KillCamPostfix");
            Game.PatchEnterScene();
        }

        // ---------------------------------------------------------- steam status

        private static bool presenceInStrafth;

        // Your steam status says "In Match: STRAFTH (2/2)" instead of the map's name while you're in a STRAFTH mode
        // (the route trainer too).
        private static void StatusPrefix(ref string status)
        {
            const string Head = "In Match: ";
            if (status == null || !status.StartsWith(Head, StringComparison.Ordinal) || !Locked) return;
            int rest = status.IndexOf(" (", Head.Length, StringComparison.Ordinal);
            status = Head + "STRAFTH" + (rest >= 0 ? status.Substring(rest) : "");
        }

        // Called every frame on a map: the status is written again whenever you go in or out of a STRAFTH mode.
        public static void TickPresence()
        {
            bool now = Locked;
            if (now == presenceInStrafth) return;
            presenceInStrafth = now;
            try { if (RichPresenceManager.Instance != null) RichPresenceManager.Instance.UpdateStatusFromGameState(); }
            catch (System.Exception fail) { Plugin.WarnOnce("ModeLocks.TickPresence", fail); }
        }

        // ---------------------------------------------------------- landing shake

        private static readonly MethodInfo PunchRotation = AccessTools.Method(typeof(ShortcutExtensions), "DOPunchRotation", new Type[5]
        {
            typeof(Transform),
            typeof(Vector3),
            typeof(float),
            typeof(int),
            typeof(float)
        });
        private static readonly MethodInfo LocalRotate = AccessTools.Method(typeof(ShortcutExtensions), "DOLocalRotate", new Type[4]
        {
            typeof(Transform),
            typeof(Vector3),
            typeof(float),
            typeof(RotateMode)
        });

        // Both camera punches when you land and the dip after a high fall go through a check instead. If another mod
        // (No Camera Roll) already swapped them, nothing's left to swap and it's left as it is.
        private static IEnumerable<CodeInstruction> LandingTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var punch = AccessTools.Method(T, nameof(LandPunch));
            var dip = AccessTools.Method(T, nameof(LandDip));
            foreach (var ci in code)
            {
                if (PunchRotation != null && ci.Calls(PunchRotation)) { ci.opcode = OpCodes.Call; ci.operand = punch; }
                else if (LocalRotate != null && ci.Calls(LocalRotate)) { ci.opcode = OpCodes.Call; ci.operand = dip; }
            }
            return code;
        }

        public static Tweener LandPunch(Transform t, Vector3 punch, float duration, int vibrato, float elasticity)
        {
            return InStrafth ? null : t.DOPunchRotation(punch, duration, vibrato, elasticity);
        }

        public static Tween LandDip(Transform t, Vector3 end, float duration, RotateMode mode)
        {
            return InStrafth ? null : t.DOLocalRotate(end, duration, mode);
        }

        // ---------------------------------------------------------- fly mode

        private static void NoFly(FirstPersonController __instance, ref bool ___flymode)
        {
            if (__instance.IsOwner)
            {
                if (AdminFlying)
                {
                    ___flymode = true;
                }
                else if (flyDropped)
                {
                    flyDropped = false;
                    ___flymode = false;
                }
                else if (___flymode && Locked)
                {
                    ___flymode = false;
                }
            }
        }

        // ---------------------------------------------------------- chat commands

        private static bool chatTried;

        // The ChatCommands mod may load after this one, so it's looked for once the game is running.
        public static void TryChatCommands()
        {
            if (chatTried) return;
            chatTried = true;
            var t = AimTrainer.Sounds.ModType("kestrel.straftat.chatcommands", "ChatCommands.Evaluator");
            var m = t != null ? AccessTools.Method(t, "Evaluate", new[] { typeof(string) }) : null;
            if (m != null) Patcher.Patch(m, T, nameof(NoCommands), null);
        }

        private static bool NoCommands()
        {
            if (!Locked) return true;
            Game.Notify("chat commands are off in STRAFTH modes");
            return false;
        }

        private const ulong Admin = 76561198121410669uL;

        private static bool flyDropped;

        private static readonly FieldInfo ChatInput = AccessTools.Field(typeof(LobbyChatUILogic), "inputField");

        public static bool AdminFlying { get; private set; }

        private static void KillCamPostfix(KillCam __instance)
        {
            DuelSession.OutCamText(__instance);
        }

        // The match chat opens on enter and then grabs the keyboard every frame, so with the STRAFTH menu open an
        // enter (in a search or a text box) opened it and nothing could be typed in the menu. While the menu is open
        // the chat leaves the keys alone.
        private static bool NoChatInMenu() { return !Shell.IsOpen; }

        private static bool ChatPrefix(LobbyChatUILogic __instance)
        {
            TMP_InputField input = ((ChatInput != null) ? (ChatInput.GetValue(__instance) as TMP_InputField) : null);
            if (input == null || !string.Equals(input.text.Trim(), "/fly", StringComparison.OrdinalIgnoreCase) || Net.Me != Admin)
            {
                return true;
            }
            AdminFlying = !AdminFlying;
            if (!AdminFlying)
            {
                flyDropped = true;
            }
            input.text = string.Empty;
            Game.Notify(AdminFlying ? "fly on: space/e up, ctrl/q down, sprint for faster" : "fly off");
            return false;
        }
    }
}
