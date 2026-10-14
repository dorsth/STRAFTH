// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Strafth.AimTrainer;
using Strafth.Duels;
using System;

namespace Strafth
{
    // A closed room with STRAFTH on the wall, away from the arenas. You land here when you leave an arena, instead
    // of back on the map. "leave" in the menu leaves the match from here, like the game's own leave match button.
    internal static class HomeBox
    {
        private const float Half = 6f,Height = 6f;
        private static Arena box;
        private static bool hooked;

        public static void Send(FirstPersonController p)
        {
            if (!(p == null))
            {
                Ensure(p);
                Hide(hide: false);
                Lobby.MakeRoom();
                if (box != null)
                {
                    Gear.Teleport(p, box.World(new Vector3(0f, 0f, -4f)), 0f);
                }
            }
        }

        // Something didn't start (not enough players, a failed join, it took too long): into the box instead of
        // being left on the game's map. If your player isn't in yet, as soon as it is.
        private static bool waiting;
        private static float waitUntil;

        public static void Fallback()
        {
            Cover.Hide();
            if (Game.InMainMenu) return;
            var p = Game.LocalPlayer;
            if (p != null) { Send(p); return; }
            waiting = true;
            waitUntil = Time.unscaledTime + 30f;
        }

        // called every frame by the arena patches while on a map
        public static void Tick()
        {
            TickSpawn();
            if (!waiting)
            {
                return;
            }
            if (Time.unscaledTime > waitUntil || Game.InMainMenu)
            {
                waiting = false;
                return;
            }
            FirstPersonController localPlayer = Game.LocalPlayer;
            if (!(localPlayer == null))
            {
                waiting = false;
                Send(localPlayer);
            }
        }

        public static bool InBox { get { var p = Game.LocalPlayer; return p != null && Inside(p.transform.position); } }

        // The same as the game's own leave match button.
        public static void Leave()
        {
            try { if (SteamLobby.Instance != null) SteamLobby.Instance.LeaveMatch(); }
            catch (System.Exception e) { Plugin.Log.LogWarning("Leaving failed: " + e.Message); }
        }

        // Is this spot inside the box.
        public static bool Inside(Vector3 world)
        {
            if (box == null) return false;
            Vector3 l = box.Local(world);
            return Mathf.Abs(l.x) < Half + 1f && Mathf.Abs(l.z) < Half + 1f && l.y > -2f && l.y < Height + 1f;
        }

        private static void Ensure(FirstPersonController p)
        {
            if (box != null) return;
            if (!hooked) { hooked = true; SceneManager.activeSceneChanged += (a, b) => Clear(); }
            int layer;
            string tag;
            Arena.GroundStyle(p, out layer, out tag);
            // its own spot, next to where the arenas go
            box = new Arena(Arena.FindSpace(new Vector3(Half + 2f, Height, Half + 2f), new Vector3(600f, 2000f, 0f)), layer, tag) { UsesSky = false };
            try
            {
                box.Begin();
                box.Room(Half, Half, Half, Height);
                box.Box(new Vector3(-Half - 1f, Height, -Half - 1f), new Vector3(Half + 1f, Height + 1f, Half + 1f));
                Sign();
                // a light that stays in the room: the box stands there the whole time you're on the map
                var lgo = new GameObject("ST_Light");
                lgo.transform.SetParent(box.Root.transform, false);
                lgo.transform.localPosition = new Vector3(0f, Height - 1f, -1f);
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 18f;
                l.intensity = 1.4f;
                l.color = new Color(1f, 0.98f, 0.94f);
                l.shadows = LightShadows.None;
                box.End(false);
                box.ApplyLook();
                Physics.SyncTransforms();
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning("The STRAFTH room failed to build: " + e.Message);
                Clear();
            }
        }

        // STRAFTH in big letters on the far wall, in the menu's font and color.
        private static void Sign()
        {
            UI.Prepare();
            var go = new GameObject("ST_Sign");
            go.transform.SetParent(box.Root.transform, false);
            go.transform.localPosition = new Vector3(0f, Height * 0.55f, Half - 0.02f);
            var t = go.AddComponent<TextMeshPro>();
            if (UI.Font != null) t.font = UI.Font;
            t.fontStyle = UI.Style;
            t.text = "STRAFTH";
            t.fontSize = 18f;
            t.color = UI.Txt;
            t.alignment = TextAlignmentOptions.Center;
            t.enableWordWrapping = false;
            t.rectTransform.sizeDelta = new Vector2(Half * 2f, 3f);
        }

        private static void Clear()
        {
            if (box != null) box.Destroy();
            box = null;
        }


        private static FirstPersonController lastPlayer;


        private static float spawnedAt;


        private static bool spawnHandled;


        public static void Hide(bool hide)
        {
            if (box != null && box.Root != null && box.Root.activeSelf == hide)
            {
                box.Root.SetActive(!hide);
            }
        }


        private static void TickSpawn()
        {
            FirstPersonController localPlayer = Game.LocalPlayer;
            if (localPlayer != lastPlayer)
            {
                lastPlayer = localPlayer;
                spawnedAt = Time.unscaledTime;
                spawnHandled = false;
            }
            if (!(localPlayer == null) && !spawnHandled && !(Time.unscaledTime - spawnedAt < 0.3f))
            {
                spawnHandled = true;
                if (Game.OnStrafthMap && !Trainer.Active && !DuelSession.Active && !Inside(localPlayer.transform.position))
                {
                    Send(localPlayer);
                }
            }
        }
    }
}
