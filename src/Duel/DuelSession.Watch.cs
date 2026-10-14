// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using UnityEngine;
using FishNet;
using FishNet.Component.Transforming;
using FishNet.Managing.Client;
using FishNet.Managing.Timing;
using FishNet.Object;
using HarmonyLib;
using Strafth.AimTrainer;
using System;
using System.Collections;
using System.Globalization;
using System.Reflection;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Strafth.Duels
{
    // Who you can see in a match, and who you can't.
    //
    // Spectators (and smash players who are knocked out or out of lives) are ghosts on everyone else's side:
    // no body, no gun, no colliders, so they can't be seen, hit or bumped into. They watch from an invisible spot
    // of their own over the arena.
    //
    // Everyone still playing is kept visible. A gun hides the player it kills on the killer's side (body, arms,
    // collider) and the game tells the victim to switch their player off; in a match nobody really dies, so all of
    // that is put back. Missing some of it is what left a respawned player invisible, or holding their gun down
    // by their side as if they had nothing in their hands (their arms were still switched off on your side).
    internal sealed partial class DuelSession
    {
        private sealed class Hidden
        {
            public readonly List<Collider> Colliders = new List<Collider>();
            public readonly List<Renderer> Renderers = new List<Renderer>();
        }

        private readonly Dictionary<PlayerHealth, Hidden> ghosts = new Dictionary<PlayerHealth, Hidden>();
        // whether a player's arms are normally on, on your side (seen while they were alive)
        private readonly Dictionary<ulong, bool> armsDefault = new Dictionary<ulong, bool>();

        // ---------------------------------------------------------- watching

        private void GoWatch(FirstPersonController p)
        {
            if (p == null || arena == null) return;
            Place(p, arena.World(specSpot), 0f);
        }

        // On your spot, and back on it if you somehow left it.
        private void KeepWatching(FirstPersonController p)
        {
            Vector3 l = arena.Local(p.transform.position);
            if (l.y < specSpot.y - 3f || new Vector2(l.x - specSpot.x, l.z - specSpot.z).sqrMagnitude > 16f) GoWatch(p);
        }

        // ---------------------------------------------------------- the others, a few times a second

        private void Guard()
        {
            if (arena == null) return;
            held.Clear();
            foreach (var w in tended)
            {
                if (w == null) continue;
                var ib = w.GetComponent<ItemBehaviour>();
                if (ib != null && ib.playerPickup != null && !held.ContainsKey(ib.playerPickup)) held[ib.playerPickup] = w;
            }
            foreach (var id in new List<ulong>(Everyone))
            {
                if (id == Net.Me) continue;
                var ph = HealthOf(id);
                if (ph == null) continue;
                Snap(ph.gameObject);
                bool ghost = !roster.Contains(id) || (Mode.Smash && LineOf(id).State != 0);
                if (ghost) Ghost(ph);
                else
                {
                    if (ghosts.ContainsKey(ph)) Unghost(ph);
                    KeepVisible(ph, id);
                }
            }
            foreach (var ph in new List<PlayerHealth>(ghosts.Keys)) if (ph == null) ghosts.Remove(ph);
        }

        // what each player holds on your side, refreshed every Guard
        private readonly Dictionary<PlayerPickup, Weapon> held = new Dictionary<PlayerPickup, Weapon>();
        private readonly Dictionary<Animator, HashSet<string>> animParams = new Dictionary<Animator, HashSet<string>>();

        // How a player holds their gun is a few switches on their body's animator that their own game sets and
        // sends over. Hiding a body for a moment (a gun does that on a kill) resets those switches on your side,
        // and their game doesn't send them again since nothing changed for them, so they stood there with their
        // arms down holding nothing. The pose is set here from what they hold, on your side.
        private void KeepPose(PlayerHealth ph, ulong id)
        {
            var pk = ph.GetComponent<PlayerPickup>();
            var anim = pk != null ? pk.globalAnimator : null;
            if (anim == null || !anim.isActiveAndEnabled) return;
            Weapon w = null;
            int[] ids;
            int slot;
            if (Mode.Smash && kits.TryGetValue(id, out ids) && wielding.TryGetValue(id, out slot) && slot >= 0 && slot < ids.Length)
            {
                var go = Spawned(ids[slot]);
                w = go != null ? go.GetComponent<Weapon>() : null;
            }
            if (w == null) held.TryGetValue(pk, out w);
            if (w == null) return;
            bool two = w.requireBothHands;
            Pose(anim, "TwoHanded", two);
            Pose(anim, "SingleHanded", !two);
            Pose(anim, "DoubleSingle", false);
            Pose(anim, "LeftHanded", false);
        }

        private void Pose(Animator anim, string name, bool value)
        {
            HashSet<string> names;
            if (!animParams.TryGetValue(anim, out names))
            {
                names = new HashSet<string>();
                try { foreach (var p in anim.parameters) names.Add(p.name); } catch { }
                animParams[anim] = names;
            }
            if (names.Contains(name) && anim.GetBool(name) != value) anim.SetBool(name, value);
        }

        // in teams, the name over a player's head in their team's color (put back when the match ends)
        private readonly Dictionary<TMPro.TextMeshProUGUI, Color> tagColors = new Dictionary<TextMeshProUGUI, Color>();

        private void TeamTag(PlayerHealth ph, ulong id)
        {
            if (!TeamsOn)
            {
                return;
            }
            VisualInfo componentInChildren = ph.GetComponentInChildren<VisualInfo>(includeInactive: true);
            TextMeshProUGUI textMeshProUGUI = ((componentInChildren != null) ? componentInChildren.name : null);
            if (textMeshProUGUI == null)
            {
                return;
            }
            if (!tagColors.ContainsKey(textMeshProUGUI))
            {
                tagColors[textMeshProUGUI] = textMeshProUGUI.color;
            }
            Color color = TeamColor(TeamOf(id));
            if (textMeshProUGUI.color != color)
            {
                textMeshProUGUI.color = color;
            }
            string text = Game.PlainName(id);
            if (textMeshProUGUI.text != text)
            {
                if (!tagTexts.ContainsKey(textMeshProUGUI))
                {
                    tagTexts[textMeshProUGUI] = textMeshProUGUI.text;
                }
                textMeshProUGUI.text = text;
            }
        }

        private void ClearTeamTags()
        {
            foreach (KeyValuePair<TextMeshProUGUI, Color> tagColor in tagColors)
            {
                if (tagColor.Key != null)
                {
                    tagColor.Key.color = tagColor.Value;
                }
            }
            tagColors.Clear();
            foreach (KeyValuePair<TextMeshProUGUI, string> tagText in tagTexts)
            {
                if (tagText.Key != null)
                {
                    tagText.Key.text = tagText.Value;
                }
            }
            tagTexts.Clear();
        }

        private void KeepVisible(PlayerHealth ph, ulong id)
        {
            Untouchable(ph, id);
            KeepPose(ph, id);
            TeamTag(ph, id);
            if (!ph.gameObject.activeSelf)
            {
                ph.gameObject.SetActive(value: true);
            }
            if (ph.graphics != null && !ph.graphics.activeSelf)
            {
                ph.graphics.SetActive(value: true);
            }
            CharacterController component = ph.GetComponent<CharacterController>();
            if (component != null && !component.enabled)
            {
                component.enabled = true;
            }
            GameObject gameObject = Arms(ph);
            if (gameObject == null)
            {
                return;
            }
            if (armsDefault.TryGetValue(id, out var value))
            {
                if (gameObject.activeSelf != value)
                {
                    gameObject.SetActive(value);
                }
            }
            else if (Time.time - startedAt > 0.5f && Time.time < countdownEnd)
            {
                armsDefault[id] = gameObject.activeSelf;
            }
        }

        // Puts back what a gun hid on a kill, right away (Guard catches the rest a moment later).
        private void Unhide(PlayerHealth ph)
        {
            if (ph == null || ghosts.ContainsKey(ph)) return;
            if (ph.graphics != null) ph.graphics.SetActive(true);
            var cc = ph.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = true;
            var arms = Arms(ph);
            bool known;
            if (arms != null) arms.SetActive(!armsDefault.TryGetValue(Game.SteamOf(ph), out known) || known);
        }

        private void Ghost(PlayerHealth ph)
        {
            Hidden h;
            if (!ghosts.TryGetValue(ph, out h)) { h = new Hidden(); ghosts[ph] = h; }
            if (ph.graphics != null && ph.graphics.activeSelf) ph.graphics.SetActive(false);
            var arms = Arms(ph);
            if (arms != null && arms.activeSelf) arms.SetActive(false);
            ph.GetComponentsInChildren(true, colBuf);
            foreach (var c in colBuf)
                if (c.enabled) { c.enabled = false; h.Colliders.Add(c); }
            colBuf.Clear();
            // whatever they hold, and their hat
            var pk = ph.GetComponent<PlayerPickup>();
            if (pk != null)
            {
                HideHeld(pk.sync___get_value_objInHand(), h);
                HideHeld(pk.sync___get_value_objInLeftHand(), h);
            }
            var setup = ph.GetComponent<PlayerSetup>();
            if (setup != null && setup.hat != null) HideHeld(setup.hat, h);
        }

        // reused for the lookups a ghost gets a few times a second
        private static readonly List<Collider> colBuf = new List<Collider>();
        private static readonly List<Renderer> rendBuf = new List<Renderer>();

        private static void HideHeld(GameObject go, Hidden h)
        {
            if (go == null) return;
            go.GetComponentsInChildren(true, rendBuf);
            foreach (var r in rendBuf) Hide(r, h);
            rendBuf.Clear();
        }

        private static void Hide(Renderer r, Hidden h)
        {
            if (r == null || r.forceRenderingOff) return;
            r.forceRenderingOff = true;
            h.Renderers.Add(r);
        }

        private void Unghost(PlayerHealth ph)
        {
            Hidden h;
            if (!ghosts.TryGetValue(ph, out h)) return;
            ghosts.Remove(ph);
            foreach (var c in h.Colliders) if (c != null) c.enabled = true;
            foreach (var r in h.Renderers) if (r != null) r.forceRenderingOff = false;
            if (ph == null) return;
            if (ph.graphics != null) ph.graphics.SetActive(true);
            var arms = Arms(ph);
            bool known;
            if (arms != null) arms.SetActive(!armsDefault.TryGetValue(Game.SteamOf(ph), out known) || known);
        }

        private void UnghostAll()
        {
            ClearTeamTags();
            TouchableAll();
            foreach (PlayerHealth item in new List<PlayerHealth>(ghosts.Keys))
            {
                Unghost(item);
            }
            ghosts.Clear();
        }
    }
}
