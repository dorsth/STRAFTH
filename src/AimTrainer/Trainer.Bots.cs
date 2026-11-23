// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;
using Random = UnityEngine.Random;
using FishNet;
using FishNet.Object;
using Strafth.Duels;
using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Strafth.AimTrainer
{
    internal sealed partial class Trainer
    {
        // ---------------------------------------------------------- bot outfits

        public static List<string> SuitNames()
        {
            var l = new List<string> { "default", "random" };
            var cm = CosmeticsManager.Instance;
            if (cm != null && cm.mats != null) foreach (var m in cm.mats) if (m != null && !l.Contains(m.name)) l.Add(m.name);
            return l;
        }

        public static List<string> HatNames()
        {
            var l = new List<string> { "default", "random" };
            var cm = CosmeticsManager.Instance;
            if (cm != null && cm.hats != null) foreach (var h in cm.hats) if (h != null && !l.Contains(h.name)) l.Add(h.name);
            return l;
        }

        public static string Pretty(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return raw;
            string s = raw;
            foreach (var pre in new[] { "M_", "SM_", "P_", "Hat_", "Hat" }) if (s.StartsWith(pre) && s.Length > pre.Length) { s = s.Substring(pre.Length); break; }
            s = s.Replace('_', ' ').Trim();
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0 && char.IsUpper(s[i]) && char.IsLower(s[i - 1])) sb.Append(' ');
                sb.Append(s[i]);
            }
            return sb.ToString().ToLowerInvariant();
        }

        private static MethodInfo changeDress;

        // Outfit and hat, put on through the game's own dressing code, the same way other players get dressed on your screen.
        private static void ApplyCosmetics(Bot b)
        {
            var cm = CosmeticsManager.Instance;
            var setup = b.Setup;
            if (cm == null || setup == null) return;
            try
            {
                int suit = -1;
                string sv = Cfg.BotSuit.Value;
                if (sv == "random" && cm.mats != null && cm.mats.Length > 0) suit = Random.Range(0, cm.mats.Length);
                else if (sv != "default" && cm.mats != null)
                    for (int i = 0; i < cm.mats.Length; i++) if (cm.mats[i] != null && cm.mats[i].name == sv) { suit = i; break; }

                GameObject hat = null;
                string hv = Cfg.BotHat.Value;
                if (hv == "random" && cm.hats != null && cm.hats.Length > 0) hat = cm.hats[Random.Range(0, cm.hats.Length)];
                else if (hv != "default" && cm.hats != null) foreach (var h in cm.hats) if (h != null && h.name == hv) { hat = h; break; }

                if (suit < 0 && hat == null) return;
                if (suit >= 0) setup.sync___set_value_mat(suit, true);
                if (changeDress == null)
                    foreach (var m in typeof(PlayerSetup).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
                        if (m.Name.StartsWith("RpcLogic___ChangeDress", StringComparison.Ordinal)) { changeDress = m; break; }
                if (changeDress != null) changeDress.Invoke(setup, new object[] { b.Go, hat, b.T.forward });
                if (setup.hat != null) setup.hat.SetActive(true);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Bot outfit failed: " + (e.InnerException != null ? e.InnerException.Message : e.Message)); }
        }

        // The outfit or hat setting changed: the kept bodies go, and every player standing is dressed again right away
        // (once per player when the setting changes, nothing every frame).
        private void LookChanged(object sender, EventArgs e)
        {
            try
            {
                DrainPool();
                foreach (var b in bots) if (b != null && b.Go != null && !b.Dead) Restyle(b);
            }
            catch (Exception ex) { Plugin.Log.LogWarning("Bot outfit change failed: " + ex.Message); }
        }

        private static int defaultMat = -1;
        private static readonly List<Material> restyleMats = new List<Material>(8);

        // Back to the game's own look (the player's hat, cigarette and outfit copies off, the prefab's materials back
        // on), then dressed by the settings as a new player would be.
        private void Restyle(Bot b)
        {
            var setup = b.Setup;
            if (setup == null) return;
            // the game gives the hat and the cigarette a HatPosition
            if (setup.hatToWearPosition != null)
                foreach (var hp in setup.hatToWearPosition.GetComponentsInChildren<HatPosition>(true))
                    if (hp != null) { hp.gameObject.SetActive(false); Destroy(hp.gameObject); }
            setup.hat = null;
            b.Hat = null;
            var prefab = Game.CharacterPrefab();
            var def = prefab != null ? prefab.GetComponent<PlayerSetup>() : null;
            if (def != null)
            {
                RestoreParts(setup.meshesToChange, def.meshesToChange);
                RestoreParts(setup.fpArmsSuits, def.fpArmsSuits);
                setup.normalMat = def.normalMat;
            }
            if (defaultMat >= 0) { try { setup.sync___set_value_mat(defaultMat, true); } catch (System.Exception fail) { Plugin.WarnOnce("Trainer.Bots.Restyle", fail); } }
            ApplyCosmetics(b);
            b.Hat = setup.hat;
            b.Suit = Cfg.BotSuit.Value;
            b.HatName = Cfg.BotHat.Value;
            Bodies.Outline(setup, Cfg.Outlines.Value);
        }

        // Each body part gets the prefab's own materials back; the copies the game made for the old outfit are freed.
        private static void RestoreParts(GameObject[] parts, GameObject[] from)
        {
            if (parts == null || from == null) return;
            for (int i = 0; i < parts.Length && i < from.Length; i++)
            {
                var r = parts[i] != null ? parts[i].GetComponent<SkinnedMeshRenderer>() : null;
                var src = from[i] != null ? from[i].GetComponent<SkinnedMeshRenderer>() : null;
                if (r == null || src == null) continue;
                r.GetSharedMaterials(restyleMats);
                r.sharedMaterials = src.sharedMaterials;
                foreach (var m in restyleMats)
                    if (m != null && m.name.EndsWith(" (Instance)", StringComparison.Ordinal)) Destroy(m);
                restyleMats.Clear();
            }
        }

        private static void Reveal(Bot b)
        {
            Settle(b);
            foreach (var r in b.Unseen) if (r != null) r.forceRenderingOff = false;
            b.Unseen = null;
        }

        // A new body eases from its standing pose into holding its gun over a fraction of a second: that's played
        // through before it's first seen, so it shows up already holding it.
        private static void Settle(Bot b)
        {
            try
            {
                if (b.Pose != null)
                {
                    if (b.PoseParams.Count == 0) b.PoseParams = ParamsOf(b.Pose);
                    SetPose(b, "TwoHanded", true);
                    SetPose(b, "DoubleSingle", false);
                    SetPose(b, "SingleHanded", false);
                    SetPose(b, "LeftHanded", false);
                }
                for (int i = 0; i < 4; i++)
                {
                    if (b.Anim != null && b.Anim.speed > 0f) b.Anim.Update(0.15f);
                    if (b.Pose != null && b.Pose != b.Anim && b.Pose.speed > 0f) b.Pose.Update(0.15f);
                }
            }
            catch (System.Exception fail) { Plugin.WarnOnce("Trainer.Bots.Settle", fail); }
        }

        private static readonly List<Renderer> despawnRenderers = new List<Renderer>(64);
        private static readonly List<Material> despawnMats = new List<Material>(8);

        // The game's dressing code makes material copies for each body part. They aren't freed with the bot.
        private void Despawn(Bot b)
        {
            if (b == null) return;
            if (b.Go != null)
            {
                // hidden first: a body still drawn for a frame with its materials freed shows bright purple
                b.Go.SetActive(false);
                b.Go.GetComponentsInChildren(true, despawnRenderers);
                foreach (var r in despawnRenderers)
                {
                    r.GetSharedMaterials(despawnMats);
                    foreach (var m in despawnMats)
                        if (m != null && m.name.EndsWith(" (Instance)", StringComparison.Ordinal)) Destroy(m);
                }
                despawnRenderers.Clear();
                despawnMats.Clear();
            }
            Gear.Despawn(b.Go);
        }

        // Bots that die are put aside and their bodies used again. Not with a random outfit or hat, so every bot still
        // gets its own look then.
        private sealed class Pooled
        {
            public GameObject Go,Hat;
            public string Suit,HatName;
        }
        private readonly Stack<Pooled> pool = new Stack<Pooled>();
        private const int PoolMax = 12;
        private static readonly FieldInfo RagdollSpawned = AccessTools.Field(typeof(PlayerHealth), "spawnedRagdoll");

        private static bool SameLook(string suit, string hat) { return suit == Cfg.BotSuit.Value && hat == Cfg.BotHat.Value; }

        // the look the last body taken from the pool was dressed with (WireBot hands it to its bot)
        private string takenSuit,takenHat;

        private static bool Reusable() { return Cfg.BotSuit.Value != "random" && Cfg.BotHat.Value != "random"; }

        // A bot that's done: kept for later if it can be, otherwise gone.
        // fg random flicks: killed, the player jumps straight to a new spot with its health back, never gone
        // fg random flicks: how long the run to the next spot takes
        private const float DashTime = 0.1f;

        // fg random flicks, after a kill: a very quick run to a new spot, seen all the way but with its hitboxes off
        // (it can't be hit until it's there), health back to full
        private void Hop(Bot b, float t)
        {
            Vector3 l = PickSpot(cur);
            b.DashFrom = b.T.position;
            b.DashTo = arena.Ground(l.x, l.z) + Vector3.up * 0.05f;
            b.DashStart = t;
            b.DashUntil = t + DashTime;
            if (b.DashOff == null) b.DashOff = b.Go.GetComponentsInChildren<Collider>(true);
            foreach (var c in b.DashOff) if (c != null) c.enabled = false;
            b.Vel = Vector3.zero;
            b.Impact = Vector3.zero;
            b.VY = 0f;
            b.Wish = Vector3.zero;
            b.WishSpeed = 0f;
            b.Health.sync___set_value_health(b.MaxHealth, asServer: true);
        }

        private void Dash(Bot b, float t, Vector3 pp)
        {
            float k = Mathf.Clamp01((t - b.DashStart) / DashTime);
            b.T.position = Vector3.Lerp(b.DashFrom, b.DashTo, k);
            // still facing you on the way
            Vector3 dir = pp - b.T.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f) b.T.rotation = Quaternion.LookRotation(dir);
            if (b.Health.sync___get_value_health() < b.MaxHealth) b.Health.sync___set_value_health(b.MaxHealth, asServer: true);
            if (k < 1f) return;
            // there: hittable again, strafing from here
            b.DashUntil = 0f;
            foreach (var c in b.DashOff) if (c != null) c.enabled = true;
            b.SegEnd = t;
            b.Sign = UnityEngine.Random.value < 0.5f ? -1 : 1;
            b.HomeDist = 0f;
            b.Born = t;
        }

        private void Retire(Bot b)
        {
            if (b == null)
            {
                return;
            }
            Unsmooth(b);
            // (gone in the middle of a quick run: its hitboxes back on, it may be used again)
            if (b.DashUntil > 0f && b.DashOff != null) foreach (var c in b.DashOff) if (c != null) c.enabled = true;
            b.DashUntil = 0f;
            if (b.Go == null || b.Health == null || b.HeadOnly || pool.Count >= PoolMax || !Reusable() || !SameLook(b.Suit, b.HatName))
            {
                Despawn(b);
                return;
            }
            try
            {
                if (b.Anim != null)
                {
                    b.Anim.speed = 1f;
                }
                if (b.Pose != null)
                {
                    b.Pose.speed = 1f;
                }
                if (b.Unseen != null)
                {
                    Reveal(b);
                }
                StripEffects(b.Go, b.Setup);
                b.Go.SetActive(value: false);
                pool.Push(new Pooled
                {
                    Go = b.Go,
                    Hat = b.Hat,
                    Suit = b.Suit,
                    HatName = b.HatName
                });
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Bot body not kept: " + ex.Message);
                Despawn(b);
            }
        }

        // every kept body gone (leaving the arena)
        private void DrainPool()
        {
            while (pool.Count > 0)
            {
                var k = pool.Pop();
                if (k.Go != null) Despawn(new Bot { Go = k.Go });
            }
        }

        // A kept body back alive where the new bot goes, or null when there's none to use.
        private GameObject TakePooled(Vector3 pos, Quaternion rot, float health)
        {
            while (pool.Count > 0)
            {
                var k = pool.Pop();
                if (k.Go == null) continue;
                // the outfit or hat setting changed since: not this one
                if (!SameLook(k.Suit, k.HatName) || !Reusable()) { Despawn(new Bot { Go = k.Go }); continue; }
                try
                {
                    var go = k.Go;
                    var ph = go.GetComponent<PlayerHealth>();
                    if (ph == null) { Despawn(new Bot { Go = go }); continue; }
                    go.transform.SetPositionAndRotation(pos, rot);
                    if (RagdollSpawned != null) RagdollSpawned.SetValue(ph, false);
                    ph.sync___set_value_isKilled(false, true);
                    ph.sync___set_value_isShot(false, true);
                    ph.sync___set_value_killer(null, true);
                    ph.sync___set_value_health(health, true);
                    ph.fullHealth = health;
                    // the game hides a body when it's killed (its graphics off, the ragdoll in its place): back on
                    if (ph.graphics != null && !ph.graphics.activeSelf) ph.graphics.SetActive(true);
                    var setup = go.GetComponent<PlayerSetup>();
                    if (setup != null && k.Hat != null) { setup.hat = k.Hat; k.Hat.SetActive(true); }
                    go.SetActive(true);
                    takenSuit = k.Suit;
                    takenHat = k.HatName;
                    return go;
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("Bot body not reused: " + e.Message);
                    Despawn(new Bot { Go = k.Go });
                }
            }
            return null;
        }

        // ---------------------------------------------------------- bots

        private void UpdateBots(FirstPersonController p, float t)
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Vector3 position = p.transform.position;
            Vector3 eye = ((p.playerCamera != null) ? p.playerCamera.transform.position : (position + Vector3.up * 1.6f));
            for (int i = bots.Count - 1; i >= 0; i--)
            {
                Bot bot = bots[i];
                if (bot.Go == null || bot.Health == null)
                {
                    // Despawn frees the outfit's material copies too
                    Despawn(bot);
                    bots.RemoveAt(i);
                }
                else
                {
                    if (!bot.Dead)
                    {
                        float health = bot.Health.sync___get_value_health();
                        if (bot.DashUntil > 0f) { }
                        else if (cur != null && cur.Teleport && health > 0f && bot.MaxHealth - health >= realHealth)
                        {
                            OnBotKilled(bot, t);
                            Sounds.KillUnseen();
                            Hop(bot, t);
                        }
                        else if (health <= 0f)
                        {
                            bot.Dead = true;
                            bot.DeadAt = t;
                            OnBotKilled(bot, t);
                        }
                        else if (bot.Immortal && health < bot.MaxHealth * 0.9f)
                        {
                            bot.Health.sync___set_value_health(bot.MaxHealth, asServer: true);
                        }
                    }
                    if (bot.Dead)
                    {
                        if (t - bot.DeadAt >= 0f)
                        {
                            Retire(bot);
                            bots.RemoveAt(i);
                        }
                    }
                    else if (bot.Expire > 0f && t > bot.Expire && state == RunState.Running)
                    {
                        Retire(bot);
                        bots.RemoveAt(i);
                        if (!cur.Columns) nextSpawnAt = t + (cur.Gap > 0f ? cur.Gap : UnityEngine.Random.Range(0.2f, 0.4f));
                    }
                    else
                    {
                        if (bot.Setup != null && bot.Setup.hat != null && !bot.Setup.hat.activeSelf)
                        {
                            bot.Setup.hat.SetActive(value: true);
                        }
                        if (bot.Unseen != null && Time.frameCount >= bot.ShowFrame && Time.time >= bot.ShowAt)
                        {
                            Reveal(bot);
                        }
                        if (bot.DashUntil > 0f)
                        {
                            Dash(bot, t, position);
                        }
                        else if (bot.Frozen || state != RunState.Running)
                        {
                            bot.Wish = Vector3.zero;
                            bot.WishSpeed = 0f;
                            bot.Sliding = false;
                            bot.Crouch = false;
                            bot.FaceMove = false;
                        }
                        else
                        {
                            Think(bot, t, position);
                        }
                        Motor(bot, dt, eye);
                    }
                }
            }
        }

        // a jump: a player's (8, times its gun's jump factor) unless a force is given (leaps, climbing a step)
        private static void Jump(Bot b, float force = -1f)
        {
            if (!b.Grounded) return;
            b.VY = force < 0f ? 8f * b.JumpFactor : force;
            b.Grounded = false;
            b.AirSince = Clock;
            if (b.Anim != null && b.Params.Contains("Jump")) b.Anim.SetTrigger("Jump");
        }

        private void Think(Bot b, float t, Vector3 pp)
        {
            switch (cur.Id)
            {
            case ScenarioId.EvolvedTracking:
                Evolved(b, t);
                break;
            case ScenarioId.FgFlick:
                FlickMove(b, t, pp);
                break;
            case ScenarioId.RevolverLeap:
                LeapPeek(b, t, pp, 2.4f);
                break;
            case ScenarioId.RevolverAscended:
                StepStrafe(b, t);
                break;
            case ScenarioId.YangtseDuo:
                DodgeMove(b, t, pp, cur.Move);
                StayPaired(b, pp);
                break;
            case ScenarioId.FgPillars:
                PillarRun(b, t);
                break;
            case ScenarioId.LeapTracking:
            case ScenarioId.FrogKilla:
                Leap(b, t, pp);
                break;
            // all of them leap
            case ScenarioId.BounceHouse:
                if (b.Leaper) Leap(b, t, pp);
                else DodgeMove(b, t, pp, cur.Move);
                break;
            default:
                if (cur.Float) Hover(b, t, pp);
                else if (cur.LeapWalls) { if (b.OutOfCover) Leap(b, t, pp); else LeapPeek(b, t, pp, 3f); }
                else if (cur.DoubleJump) DoubleJumpMove(b, t, pp);
                else DodgeMove(b, t, pp, cur.Move);
                break;
            }
        }

        // revolver leap peeks: stands behind its wall, then one big leap straight out to the left or right (the side
        // with room), and from there on leaps like ar leaptrack's players. It's gone 2.4 s after it leapt out.
        private void LeapPeek(Bot b, float t, Vector3 pp, float stay)
        {
            if (b.OutOfCover) { Leap(b, t, pp); return; }
            b.Wish = Vector3.zero;
            b.WishSpeed = 0f;
            b.Crouch = false;
            b.Sliding = false;
            b.FaceMove = false;
            if (t < b.NextAct || !b.Grounded) return;
            Vector3 to = pp - b.T.position;
            to.y = 0f;
            Vector3 dir = to.sqrMagnitude > 0.0001f ? to.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            int s = Random.value < 0.5f ? -1 : 1;
            float want = Random.Range(11f, 16f);
            if (Room(b, right * s) < want * 0.7f && Room(b, right * -s) > Room(b, right * s)) s = -s;
            Vector3 ld = right * s;
            b.Sign = s;
            b.SegDir = ld;
            b.LeapTravel = Mathf.Max(8f, Mathf.Min(want, Room(b, ld) - 1.5f));
            b.LeapVY = Random.Range(10.5f, 12.5f);
            b.Impact = ld * 7f;
            b.SlideUntil = t + Random.Range(0.06f, 0.1f);
            b.LeapPhase = 1;
            b.OutOfCover = true;
            b.Expire = t + stay;
            Leap(b, t, pp);
        }

        // revolver ascended: strafes left and right on its own step, never jumping, sliding or crouching, and never
        // to another step
        private void StepStrafe(Bot b, float t)
        {
            Dodge move = cur.Move;
            Vector3 pos = arena.Local(b.T.position);
            if (t >= b.SegEnd && b.Grounded)
            {
                if (Random.value < 0.75f) b.Sign = -b.Sign;
                bool longOne = Random.value < move.Long;
                b.SegEnd = t + (longOne ? Random.Range(0.55f, 1f) : Random.Range(move.TapMin, move.TapMax));
                b.SegSpeed = Bot.GroundSpeed;
                b.EdgeAhead = Random.Range(1.5f, 3.2f);
            }
            if ((b.Sign > 0 && pos.x > b.ZoneMax.x - b.EdgeAhead) || (b.Sign < 0 && pos.x < b.ZoneMin.x + b.EdgeAhead)) b.Sign = -b.Sign;
            int tier = Mathf.Clamp(b.Tier, 0, TierZ.Length - 1);
            float zMove = Mathf.Clamp((TierZ[tier] - pos.z) * 1.2f, -1f, 1f);
            b.Crouch = false;
            b.Sliding = false;
            b.FaceMove = false;
            b.Wish = new Vector3(b.SegSpeed > 0f ? b.Sign : 0f, 0f, zMove);
            b.WishSpeed = Mathf.Max(b.SegSpeed, Mathf.Abs(zMove) > 0.1f ? 3f : 0f);
        }

        // fg reflex flicks: how long a new player stands still (you react to it there), then one steady strafe
        private const float FlickStill = 0.3f;

        // fg reflex flicks: still for a moment after it shows up, then one steady strafe to one side at the same
        // speed, turning back only at the edge of its zone. No stops, jumps, slides or crouches: you lose to your
        // flick, not to it ducking or turning as you land on it.
        private void FlickMove(Bot b, float t, Vector3 pp)
        {
            b.Sliding = false;
            b.Crouch = false;
            b.FaceMove = false;
            if (t - b.Born < FlickStill)
            {
                b.Wish = Vector3.zero;
                b.WishSpeed = 0f;
                b.Heading = Vector3.zero;
                return;
            }
            Vector3 to = pp - b.T.position;
            to.y = 0f;
            Vector3 dir = to.sqrMagnitude > 0.0001f ? to.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir) * b.Sign;
            if (b.Grounded && t - b.LastFlip > 0.5f && Outside(b, b.T.position + side * 2f, 0.3f))
            {
                b.Sign = -b.Sign;
                b.LastFlip = t;
                side = -side;
            }
            b.Wish = side;
            b.Heading = side;
            b.WishSpeed = cur.Move != null ? cur.Move.Speed : 5f;
        }

        private bool Outside(Bot b, Vector3 world, float margin)
        {
            Vector3 l = arena.Local(world);
            return l.x < b.ZoneMin.x + margin || l.x > b.ZoneMax.x - margin || l.z < b.ZoneMin.y + margin || l.z > b.ZoneMax.y - margin;
        }

        // Unpredictable dodging: line strafes of random length, circle strafes, pauses, slide jumps and jumps.
        private void DodgeMove(Bot b, float t, Vector3 pp, Dodge st)
        {
            Vector3 to = pp - b.T.position;
            to.y = 0f;
            float dist = to.magnitude;
            Vector3 dir = ((dist > 0.01f) ? (to / dist) : Vector3.forward);
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            // (one that steers in the air like a player can also switch side in the air)
            // (not in a slide jump: a player commits to it and doesn't turn back in the air)
            bool airSteer = b.AirControl == Bot.PlayerAir && !b.SlideAir;
            if (t >= b.SegEnd && (b.Grounded || airSteer || t > b.SegEnd + 2f))
            {
                if (b.HomeDist <= 0f) b.HomeDist = dist;
                // 0 at its closest allowed distance, 1 at its furthest
                float far = Mathf.Clamp01((dist - cur.MinDist) / Mathf.Max(1f, cur.MaxDist - cur.MinDist));
                NewSegment(b, t, dir, right, st, far);
                // a light pull back toward the distance it spawned at: without it the push away from you when it
                // gets too close slowly walks it to the back of its zone
                if (st.HoldRange) b.Radial += Mathf.Clamp((dist - b.HomeDist) / 6f, -1f, 1f) * 0.3f;
            }
            if (b.JumpAt > 0f && t >= b.JumpAt)
            {
                // a player jumps with momentum, running: not when slow or standing. Still slow, it waits a moment for
                // its speed, and lets the jump go if the strafe ends first
                float speed = new Vector2(b.Vel.x, b.Vel.z).magnitude;
                if (b.Grounded && speed < 7.2f * b.MoveFactor)
                {
                    b.JumpAt = t < b.SegEnd - 0.15f ? t + 0.04f : 0f;
                }
                else
                {
                    b.JumpAt = 0f;
                    if (!Outside(b, b.T.position + b.Vel * 0.8f, 0.2f))
                    {
                        Jump(b);
                    }
                }
            }
            // a held slide that's about to run out of room stops there instead of turning around mid slide
            if (b.Mode == MoveMode.Slide && t < b.SlideUntil && b.SlideJumped && Outside(b, b.T.position + b.SegDir * 2.5f, 0.3f))
            {
                b.SlideUntil = t;
                b.SegEnd = Mathf.Min(b.SegEnd, t + 0.05f);
            }
            // (only on the ground: once it has jumped out of it, it stands up in the air like a player)
            b.Sliding = b.Mode == MoveMode.Slide && t < b.SlideUntil && b.Grounded;
            if (b.Mode == MoveMode.Slide && !b.SlideJumped && t >= b.SlideJumpAt)
            {
                b.SlideJumped = true;
                Jump(b);
                b.Sliding = false;
                // off the slide into the air: about 15 just after, easing to about 13 by the landing, its way curving
                // 30 to 60 degrees to one side over the jump (measured from a player's slide jumps)
                b.Impact += b.SegDir * 1.6f;
                b.SlideAir = true;
                // it keeps facing where it's going, like a player, and looks back at you part way through the air
                b.FaceMoveUntil = t + UnityEngine.Random.Range(0.04f, 0.1f);
                b.SlideCurve = UnityEngine.Random.Range(55f, 110f) * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
            }
            b.Crouch = b.Sliding || t < b.CrouchUntil;
            // into a slide jump it looks where it's going, like a player does; the rest of the time at you
            b.FaceMove = (b.Mode == MoveMode.Slide && b.SlideJump && !b.SlideJumped) || t < b.FaceMoveUntil;
            Vector3 along = ((b.Mode == MoveMode.Circle) ? (right * b.Sign) : b.SegDir);
            float radial = b.Radial;
            // a side slide stays a side slide, it isn't pulled toward or away from you
            if (st.SideSlides && b.Mode == MoveMode.Slide) radial = 0f;
            // any other slide never comes toward you
            else if (b.Mode == MoveMode.Slide) radial = Mathf.Min(radial, 0f);
            else if (dist < cur.MinDist)
            {
                radial = -0.9f;
            }
            else if (dist > cur.MaxDist)
            {
                radial = 0.9f;
            }
            Vector3 wish = along + dir * radial;
            if (cur.Spread > 4f)
            {
                foreach (Bot bot in bots)
                {
                    if (bot != b && !bot.Dead && !(bot.T == null))
                    {
                        Vector3 away = b.T.position - bot.T.position;
                        away.y = 0f;
                        float gap = away.magnitude;
                        if (gap < cur.Spread * 0.75f && gap > 0.01f)
                        {
                            wish += away / gap * (1.6f * (1f - gap / (cur.Spread * 0.75f)) + 0.4f);
                        }
                    }
                }
            }
            // a smooth turn takes a moment, so it looks further ahead for the edge of its zone
            float ahead = b.EdgeAhead + ((st.Smooth || b.SmoothNow) ? 1f : 0f);
            // a slide keeps its way: its room was checked when it started, and one that still runs out of room
            // ends there (and doesn't jump) instead of turning around mid slide
            if (b.Mode == MoveMode.Slide)
            {
                if (b.Grounded && t < b.SegEnd && Outside(b, b.T.position + b.SegDir * 1.5f, 0.3f))
                {
                    b.SlideUntil = t;
                    b.SlideJumped = true;
                    b.Sliding = false;
                    b.SegEnd = t;
                }
            }
            else if ((b.Grounded || airSteer) && Outside(b, b.T.position + wish.normalized * ahead, 0.3f))
            {
                b.LastFlip = t;
                b.Sign = -b.Sign;
                b.SegDir = -b.SegDir;
                along = -along;
                wish = along + dir * radial;
                if (Outside(b, b.T.position + wish.normalized * ahead, 0.3f))
                {
                    Vector3 toCenter = arena.World(new Vector3((b.ZoneMin.x + b.ZoneMax.x) * 0.5f, 0f, (b.ZoneMin.y + b.ZoneMax.y) * 0.5f)) - b.T.position;
                    toCenter.y = 0f;
                    wish = toCenter.normalized;
                }
            }
            if ((st.Smooth || b.SmoothNow) && b.Mode != MoveMode.Slide) wish = Steer(b, wish, dir, Mathf.Min(Time.deltaTime, 0.05f));
            else b.Heading = wish;
            b.Wish = wish;
            b.WishSpeed = ((b.Crouch && !b.Sliding) ? 5f : b.SegSpeed);
        }

        // Turns the way the bot is heading toward where it wants to go at a player's pace instead of all at once.
        // Switching strafe side swings through a short step back or forward (a, s, d, then d, w, a: back and
        // forward take turns, so it stays at the same distance), so it keeps its full speed through the switch
        // instead of slowing to a stop and starting over.
        private static Vector3 Steer(Bot b, Vector3 want, Vector3 toPlayer, float dt)
        {
            want.y = 0f;
            if (want.sqrMagnitude < 0.0001f) return want;
            want.Normalize();
            if (b.Heading.sqrMagnitude < 0.0001f) { b.Heading = want; return want; }
            float ang = Vector3.SignedAngle(b.Heading, want, Vector3.up);
            float turn;
            if (Mathf.Abs(ang) > 150f)
            {
                // a switch of side: round through the back or the front, whichever's turn it is
                if (!b.Switching)
                {
                    b.Switching = true;
                    b.TurnRate = Random.Range(720f, 960f);
                }
                float toVia = Vector3.SignedAngle(b.Heading, toPlayer * -b.TurnVia, Vector3.up);
                turn = (toVia >= 0f ? 1f : -1f) * Mathf.Min(b.TurnRate * dt, Mathf.Abs(ang));
            }
            else
            {
                turn = Mathf.Sign(ang) * Mathf.Min(b.TurnRate * dt, Mathf.Abs(ang));
                if (b.Switching && Mathf.Abs(ang) < 30f)
                {
                    b.Switching = false;
                    b.TurnVia = -b.TurnVia;
                }
            }
            b.Heading = Quaternion.AngleAxis(turn, Vector3.up) * b.Heading;
            return b.Heading;
        }

        // Picks what a dodging bot does next: circle, slide or a strafe to one side. One roll, compared against the
        // style's chances added up one after the other.
        private void NewSegment(Bot b, float t, Vector3 dir, Vector3 right, Dodge st, float far)
        {
            float rangeScale = Mathf.Lerp(1f - st.ByRange, 1f + st.ByRange, far);
            float roll = UnityEngine.Random.value;
            float chance = 0f;
            b.JumpAt = 0f;
            b.Radial = UnityEngine.Random.Range(-0.25f, 0.25f);
            b.EdgeAhead = UnityEngine.Random.Range(1.5f, 3.2f);
            if (roll < (chance += st.Circle))
            {
                b.Mode = MoveMode.Circle;
                b.Sign = ((!(UnityEngine.Random.value < 0.5f)) ? 1 : (-1));
                b.SegEnd = t + UnityEngine.Random.Range(0.6f, 1.5f);
                b.SegSpeed = st.Speed;
                if (st.Jump > 0f && UnityEngine.Random.value < 0.3f)
                {
                    JumpSoon(b, t);
                }
                return;
            }
            if (b.Grounded && b.Mode == MoveMode.Strafe && b.SegSpeed > 7.5f && t - b.SegStart >= 0.15f
                && new Vector2(b.Vel.x, b.Vel.z).magnitude >= 7.2f * b.MoveFactor && roll < (chance += st.Slide)
                && SlideWay(b, dir, right, st))
            {
                b.Mode = MoveMode.Slide;
                // the slide's push: 11 to 13 on the ground, like a player's (measured; a held slide slows from there)
                b.Impact += b.SegDir * UnityEngine.Random.Range(2.8f, 4.5f);
                if (!st.SideSlides && (st.Jump <= 0f || UnityEngine.Random.value < st.LongSlide))
                {
                    float slideTime = UnityEngine.Random.Range(1f, 2f);
                    b.SlideUntil = t + slideTime;
                    b.SlideJumped = true;
                    b.SegEnd = t + slideTime + 0.05f;
                }
                else
                {
                    // a player's slide jump: the jump comes almost at once (measured 0.03 to 0.08 s into the slide; a
                    // touch slower here, 0.06 to 0.12, it looked hurried)
                    b.SlideUntil = t + 0.2f;
                    b.SlideJumpAt = t + UnityEngine.Random.Range(0.06f, 0.12f);
                    b.SlideJumped = false;
                    b.SegEnd = t + 0.45f;
                }
                b.SlideJump = !b.SlideJumped;
                b.SegSpeed = st.Speed;
                return;
            }
            b.Mode = MoveMode.Strafe;
            b.SegStart = t;
            if (UnityEngine.Random.value < 0.78f && t - b.LastFlip >= st.MinFlip * rangeScale)
            {
                b.Sign = -b.Sign;
                b.LastFlip = t;
                b.SmoothNow = UnityEngine.Random.value < st.SmoothChance;
            }
            float inOut = ((UnityEngine.Random.value < 0.35f) ? UnityEngine.Random.Range(-0.45f, 0.45f) : 0f);
            b.SegDir = (right * b.Sign + dir * inOut).normalized;
            bool longRun = UnityEngine.Random.value < st.Long;
            b.SegEnd = t + (longRun ? UnityEngine.Random.Range(0.55f, 1.1f) : UnityEngine.Random.Range(st.TapMin, st.TapMax)) * rangeScale;
            b.SegSpeed = ((UnityEngine.Random.value < st.Walk) ? 7f : st.Speed);
            if (UnityEngine.Random.value < st.Jump)
            {
                JumpSoon(b, t);
            }
            // (no random crouches: a player only crouches to slide)
        }

        // The way a slide goes, picked once before it starts: the side it's strafing to, or the other side when that
        // one has no room for the whole slide and its jump. False when neither has room: it strafes instead.
        private bool SlideWay(Bot b, Vector3 dir, Vector3 right, Dodge st)
        {
            bool any = UnityEngine.Random.value < st.SlideAny;
            float back = st.SideSlides ? 0f : UnityEngine.Random.Range(-0.3f, 0f), side = UnityEngine.Random.Range(0.15f, 0.5f);
            for (int i = 0; i < 2; i++)
            {
                int sign = i == 0 ? b.Sign : -b.Sign;
                Vector3 way = any ? (-dir + right * sign * side).normalized : (right * sign + dir * back).normalized;
                if (Outside(b, b.T.position + way * 6f, 0.3f)) continue;
                b.Sign = sign;
                b.SegDir = way;
                return true;
            }
            return false;
        }

        // Strafes along a tier and hops up or drops down a level every so often.
        private void Evolved(Bot b, float t)
        {
            Dodge move = cur.Move;
            Vector3 pos = arena.Local(b.T.position);
            if (b.Tier == b.TargetTier && t >= b.NextAct && b.Grounded)
            {
                if (b.Tier == 0)
                {
                    b.TargetTier = 1;
                }
                else if (b.Tier == 3)
                {
                    b.TargetTier = 2;
                }
                else
                {
                    b.TargetTier = b.Tier + ((!(UnityEngine.Random.value < 0.5f)) ? 1 : (-1));
                }
                if (b.TargetTier > b.Tier)
                {
                    Jump(b, 12.5f);
                    b.HoldZUntil = t + 0.3f;
                    b.Climb = true;
                }
                b.NextAct = t + UnityEngine.Random.Range(2.2f, 4.5f);
            }
            if (b.Grounded && t - b.AirSince > 0.05f)
            {
                b.Climb = false;
            }
            if (t >= b.SegEnd && b.Grounded)
            {
                if (UnityEngine.Random.value < 0.8f)
                {
                    b.Sign = -b.Sign;
                }
                bool longOne = UnityEngine.Random.value < move.Long;
                b.SegEnd = t + (longOne ? UnityEngine.Random.Range(0.55f, 1f) : UnityEngine.Random.Range(move.TapMin, move.TapMax));
                b.SegSpeed = 8.5f;
                b.EdgeAhead = UnityEngine.Random.Range(1.5f, 3.2f);
                // (only with momentum, like a player)
                if (b.Tier == b.TargetTier && UnityEngine.Random.value < move.Jump && new Vector2(b.Vel.x, b.Vel.z).magnitude >= 7.2f * b.MoveFactor)
                {
                    Jump(b);
                }
                b.CrouchUntil = 0f;
            }
            b.Crouch = t < b.CrouchUntil;
            if ((b.Sign > 0 && pos.x > b.ZoneMax.x - b.EdgeAhead) || (b.Sign < 0 && pos.x < b.ZoneMin.x + b.EdgeAhead))
            {
                b.Sign = -b.Sign;
            }
            float dz = TierZ[b.TargetTier] - pos.z;
            float zMove = ((t < b.HoldZUntil) ? 0f : Mathf.Clamp(dz * 1.2f, -1f, 1f));
            if (Mathf.Abs(dz) < 0.35f)
            {
                b.Tier = b.TargetTier;
            }
            b.Wish = new Vector3((b.SegSpeed > 0f) ? ((float)b.Sign) : 0f, 0f, zMove);
            b.WishSpeed = (b.Crouch ? 5f : Mathf.Max(b.SegSpeed, (Mathf.Abs(zMove) > 0.1f) ? 8.5f : 0f));
        }

        // Leaps almost nonstop: a short slide into the next leap right after landing. Only big leaps, mostly
        // straight to the side, sometimes diagonal.
        private void Leap(Bot b, float t, Vector3 pp)
        {
            Vector3 to = pp - b.T.position;
            to.y = 0f;
            float d = to.magnitude;
            Vector3 dir = d > 0.01f ? to / d : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, dir);

            // sliding into a leap and in the air it looks where it's leaping
            b.FaceMove = b.LeapPhase != 0;
            if (b.LeapPhase == 0)
            {
                b.Crouch = false;
                b.Sliding = false;
                if (t >= b.SegEnd)
                {
                    if (Random.value < 0.7f) b.Sign = -b.Sign;
                    b.SegEnd = t + Random.Range(0.2f, 0.5f);
                    b.SegSpeed = Random.value < 0.6f ? Bot.GroundSpeed : 7f;
                }
                b.Wish = right * b.Sign;
                b.WishSpeed = b.SegSpeed;
                if (t >= b.NextAct && b.Grounded)
                {
                    int s = Random.value < 0.75f ? -b.Sign : b.Sign;
                    // only big leaps: mostly straight to the side, sometimes diagonal. Whichever side has room.
                    bool diag = Random.value < 0.25f;
                    float fwd = diag ? (Random.value < 0.5f ? 0.6f : -0.6f) : Random.Range(-0.2f, 0.2f);
                    if (d > cur.MaxDist) fwd = Mathf.Abs(fwd) + 0.4f;
                    else if (d < cur.MinDist) fwd = -Mathf.Abs(fwd) - 0.4f;
                    float scale = cur.Move != null ? cur.Move.LeapScale : 1f;
                    float want = (diag ? Random.Range(10.8f, 16.2f) : Random.Range(11.7f, 19.8f)) * scale;
                    Vector3 ld = (right * s + dir * fwd).normalized;
                    var other = (right * -s + dir * fwd).normalized;
                    if (Room(b, ld) < want * 0.7f && Room(b, other) > Room(b, ld)) { ld = other; s = -s; }
                    b.Sign = s;
                    b.SegDir = ld;
                    b.LeapTravel = Mathf.Max(8.1f * scale, Mathf.Min(want, Room(b, ld) - 1.5f));
                    b.LeapVY = Random.Range(10.5f, 13.5f);
                    b.Impact = ld * 7f;
                    b.SlideUntil = t + Random.Range(0.08f, 0.16f);
                    b.LeapPhase = 1;
                }
            }
            else if (b.LeapPhase == 1)
            {
                // sliding into the leap
                b.Sliding = true;
                b.Crouch = true;
                b.Wish = b.SegDir;
                b.WishSpeed = Bot.GroundSpeed;
                if (t >= b.SlideUntil)
                {
                    b.Sliding = false;
                    b.Crouch = false;
                    // time in the air for this jump, then the push that covers the chosen distance in it
                    float vy = b.LeapVY, apex = vy * vy / 40f;
                    float air = vy / 20f + Mathf.Sqrt(2f * apex / 30f);
                    b.Impact = b.SegDir * Mathf.Min(28f, b.LeapTravel / (air * 0.75f));
                    b.Vel = Vector3.zero;
                    // (off the ground for a moment at the end of the slide, a plain jump didn't happen, and it went on
                    // sliding along the floor without ever leaving it: the leap always goes now)
                    b.VY = vy;
                    b.Grounded = false;
                    b.AirSince = Clock;
                    if (b.Anim != null && b.Params.Contains("Jump")) b.Anim.SetTrigger("Jump");
                    b.LeapPhase = 2;
                }
            }
            else
            {
                b.Wish = Vector3.zero;
                b.WishSpeed = 0f;
                if (b.Grounded && t - b.AirSince > 0.12f)
                {
                    b.LeapPhase = 0;
                    // straight into the next one, now and then a short strafe first
                    b.NextAct = t + (Random.value < 0.6f ? Random.Range(0.08f, 0.2f) : Random.Range(0.35f, 0.8f));
                }
            }
        }

        // yangtse duo ts: a player drifting more than DuoAngle away from the other one (seen from you) strafes back
        // toward it, so both stay on screen and it's a switch, not a turn around
        private void StayPaired(Bot b, Vector3 pp)
        {
            Bot other = null;
            foreach (var o in bots) if (o != b && !o.Dead && o.T != null) { other = o; break; }
            if (other == null) return;
            Vector3 me = b.T.position - pp, it = other.T.position - pp;
            me.y = it.y = 0f;
            if (me.sqrMagnitude < 0.01f || it.sqrMagnitude < 0.01f) return;
            float apart = Vector3.SignedAngle(it, me, Vector3.up);
            if (Mathf.Abs(apart) <= DuoAngle) return;
            // to the side, toward the other one
            Vector3 right = Vector3.Cross(Vector3.up, me.normalized);
            int s = apart > 0f ? -1 : 1;
            b.Sign = s;
            b.Wish = right * s;
            b.WishSpeed = Bot.GroundSpeed;
            b.Sliding = false;
        }

        // The side and the way to or from you a hopping bot goes: mostly to the side, a little in or out to stay in range.
        private Vector3 HopDir(Bot b, Vector3 pp)
        {
            Vector3 to = pp - b.T.position;
            to.y = 0f;
            float d = to.magnitude;
            Vector3 dir = d > 0.01f ? to / d : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            float fwd = 0f;
            if (d > cur.MaxDist) fwd = 0.45f;
            else if (d < cur.MinDist) fwd = -0.45f;
            if (Room(b, right * b.Sign) < 3f) b.Sign = -b.Sign;
            return (right * b.Sign + dir * fwd).normalized;
        }

        // fg pillar flicks: out from behind the middle pillar straight to the side at full speed, gone behind the side
        // pillar it runs to (it's done then)
        private void PillarRun(Bot b, float t)
        {
            b.Crouch = false;
            b.Sliding = false;
            b.FaceMove = false;
            b.WishSpeed = Bot.GroundSpeed;
            float x = arena.Local(b.T.position).x;
            if (t < b.NextAct) { b.Wish = Vector3.zero; return; }
            b.Wish = new Vector3(b.Sign, 0f, 0f);
            if ((x - b.LeapTravel) * b.Sign >= 0f) { b.Wish = Vector3.zero; b.Expire = t; }
        }

        // yangtse float track: always in the air. It drifts up and down between low and high over the floor and
        // strafes through the air, turning around often, at full speed. Never lands.
        private void Hover(Bot b, float t, Vector3 pp)
        {
            b.Crouch = false;
            b.Sliding = false;
            b.FaceMove = false;
            Dodge m = cur.Move;
            if (t >= b.SegEnd)
            {
                if (Random.value < 0.65f) b.Sign = -b.Sign;
                b.SegEnd = t + Random.Range(m.TapMin, m.TapMax);
            }
            if (t >= b.NextAct)
            {
                // a new height to drift to, and how quickly
                b.LeapTravel = Random.Range(1.5f, 6.5f);
                b.LeapVY = Random.Range(2.5f, 5.5f);
                b.NextAct = t + Random.Range(0.4f, 1.2f);
            }
            b.Wish = HopDir(b, pp);
            b.WishSpeed = Bot.GroundSpeed;
            float height = b.T.position.y - b.HoverFloor;
            b.VY = Mathf.Clamp((b.LeapTravel - height) * 3f, -b.LeapVY, b.LeapVY);
            b.Grounded = false;
        }

        // fg double jump: strafes on the ground like the others, and now and then does one of the recorded double
        // jumps, turned to fit in its zone (the way it's going if that fits) and mirrored half the time
        private void DoubleJumpMove(Bot b, float t, Vector3 pp)
        {
            if (b.Clip != null) return;
            DodgeMove(b, t, pp, cur.Move);
            if (!b.Grounded || t < b.NextAct || Clock - b.AirSince < 0.15f) return;
            float[] clip = DoubleJumps.Clips[Random.Range(0, DoubleJumps.Clips.Length)];
            int n = clip.Length / DoubleJumps.Stride;
            bool mirror = Random.value < 0.5f;
            var ways = new List<Vector3>();
            Vector3 v = new Vector3(b.Vel.x, 0f, b.Vel.z);
            if (v.magnitude > 2f) ways.Add(v.normalized);
            Vector3 side = arena.World(Vector3.right) - arena.World(Vector3.zero);
            side.y = 0f;
            side.Normalize();
            ways.Add(side); ways.Add(-side);
            for (int i = 0; i < 6; i++) { float a = Random.Range(0f, 360f) * Mathf.Deg2Rad; ways.Add(new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a))); }
            foreach (var h in ways)
                for (int m = 0; m < 2; m++)
                {
                    bool mir = m == 0 ? mirror : !mirror;
                    Vector3 s = Vector3.Cross(Vector3.up, h) * (mir ? -1f : 1f);
                    bool fits = true;
                    for (int i = 0; i < n && fits; i += 4)
                    {
                        int k = i * DoubleJumps.Stride;
                        if (Outside(b, b.T.position + h * clip[k] + s * clip[k + 2], 1f)) fits = false;
                    }
                    if (!fits) continue;
                    b.Clip = clip;
                    b.ClipStart = Clock;
                    b.ClipFrom = b.T.position;
                    b.ClipH = h;
                    b.ClipS = s;
                    b.ClipJumped = false;
                    b.Grounded = false;
                    b.Sliding = false;
                    b.FaceMove = false;
                    if (b.Anim != null && b.Params.Contains("Jump")) b.Anim.SetTrigger("Jump");
                    b.NextAct = t + n * DoubleJumps.Step + Random.Range(0.5f, 1.4f);
                    return;
                }
            b.NextAct = t + 0.3f;
        }

        // one frame of a recorded double jump: right onto where the recording was by now, its speed for the animation
        private bool ClipStep(Bot b, float dt)
        {
            float[] c = b.Clip;
            int n = c.Length / DoubleJumps.Stride;
            float f = (Clock - b.ClipStart) / DoubleJumps.Step;
            int i = Mathf.FloorToInt(f);
            if (i >= n - 1)
            {
                int k = (n - 1) * DoubleJumps.Stride;
                b.Vel = b.ClipH * c[k + 3] + b.ClipS * c[k + 5];
                b.VY = -6f;
                b.Clip = null;
                b.Crouch = false;
                return false;
            }
            float w = f - i;
            int a = i * DoubleJumps.Stride, z = a + DoubleJumps.Stride;
            float L(int o) => c[a + o] + (c[z + o] - c[a + o]) * w;
            Vector3 to = b.ClipFrom + b.ClipH * L(0) + Vector3.up * L(1) + b.ClipS * L(2);
            // the second jump: the jump animation again
            if (!b.ClipJumped && c[z + 4] - c[a + 4] > 5f && Clock - b.ClipStart > 0.1f)
            {
                b.ClipJumped = true;
                if (b.Anim != null && b.Params.Contains("Jump")) b.Anim.SetTrigger("Jump");
            }
            b.Vel = b.ClipH * L(3) + b.ClipS * L(5);
            b.VY = L(4);
            b.Crouch = c[a + 6] > 0.5f;
            Vector3 step = to - b.T.position;
            Vector3 l = Clamp(arena.Local(b.T.position + step), b.ZoneMin, b.ZoneMax);
            Vector3 clamped = arena.World(l) - b.T.position;
            step.x = clamped.x;
            step.z = clamped.z;
            b.CC.Move(step);
            b.Grounded = false;
            return true;
        }

        // How far a bot can go in a direction before leaving its zone.
        private float Room(Bot b, Vector3 dir)
        {
            for (float dist = 1f; dist <= 30f; dist += 1f)
                if (Outside(b, b.T.position + dir * dist, 0.5f)) return dist - 1f;
            return 30f;
        }

        // Moves a bot like the player controller: smoothed input, sprint speeds, the same gravity and jump.
        private void Motor(Bot b, float dt, Vector3 eye)
        {
            if (!(b.CC == null) && b.CC.enabled)
            {
                Simulate(b, dt);
                Animate(b, dt, eye);
            }
        }

        private void Simulate(Bot b, float dt)
        {
            if (b.Clip != null && ClipStep(b, dt)) return;
            Vector3 wish = b.Wish;
            wish.y = 0f;
            // (its gun's speed: an fg runs 7.4 where empty hands run 8.5)
            Vector3 target = ((wish.sqrMagnitude > 0.0001f) ? (wish.normalized * b.WishSpeed * b.MoveFactor) : Vector3.zero);
            float accel = (b.Grounded || b.Climb)
                ? (target == Vector3.zero ? (Clock < b.BrakeUntil ? Bot.Brake : Bot.Decel) : Bot.Accel)
                : Bot.AirAccel * b.AirControl;
            b.Vel = Vector3.Lerp(b.Vel, target, 1f - Mathf.Exp((0f - accel) * dt));
            b.Vel.y = 0f;
            // the last metre before the edge of its zone, still going out: it brakes hard (a counter tap) instead of
            // running into an invisible wall and stopping dead
            {
                Vector3 lp = arena.Local(b.T.position);
                Vector3 lv = arena.Local(b.T.position + b.Vel) - lp;
                float k = 1f - Mathf.Exp(-Bot.Brake * dt);
                bool hit = false;
                if ((lv.x > 0f && lp.x > b.ZoneMax.x - 1f) || (lv.x < 0f && lp.x < b.ZoneMin.x + 1f)) { lv.x -= lv.x * k; hit = true; }
                if ((lv.z > 0f && lp.z > b.ZoneMax.y - 1f) || (lv.z < 0f && lp.z < b.ZoneMin.y + 1f)) { lv.z -= lv.z * k; hit = true; }
                if (hit) { b.Vel = arena.World(lp + lv) - arena.World(lp); b.Vel.y = 0f; }
            }
            // on the ground (sliding too) never faster than a player runs, 8.5; only the air carries more
            // (a slide, and the moment after a slide jump lands, go faster: a player's slide is 11 to 13, and the
            // landing of a slide jump slows back to 8.5 over a few tenths of a second)
            float cap = (b.Sliding || Clock - b.SlideLandAt < 0.35f ? 13.5f : 8.5f) * b.MoveFactor;
            if (b.Grounded)
            {
                Vector3 flat = new Vector3(b.Vel.x, 0f, b.Vel.z);
                if (flat.magnitude > 8.5f * b.MoveFactor)
                {
                    b.Vel = flat.normalized * (8.5f * b.MoveFactor);
                }
            }
            // a slide jump's way curves in the air
            if (!b.Grounded && b.SlideAir && b.SlideCurve != 0f)
            {
                var turn = Quaternion.AngleAxis(b.SlideCurve * dt, Vector3.up);
                b.Vel = turn * b.Vel;
                b.Impact = turn * b.Impact;
            }
            if (b.Grounded && b.VY < 0f)
            {
                b.VY = -6f;
            }
            // a player's gravity is 30 up and down (measured: a jump goes 1.06 m up and lands 0.53 s later); leaps and
            // the jumps up a step (kusma ascended) keep the 20 going up they were made with
            b.VY -= ((b.VY > 0f && (b.LeapPhase != 0 || b.Climb)) ? 20f : 30f) * b.Gravity * dt;
            Vector3 move = b.Vel + new Vector3(b.Impact.x, 0f, b.Impact.z);
            if (b.Grounded && move.magnitude > cap)
            {
                move = move.normalized * cap;
            }
            Vector3 step = move * dt;
            step.y = b.VY * dt;
            Vector3 position = b.T.position;
            Vector3 l = arena.Local(position + step);
            if (l.x < b.ZoneMin.x || l.x > b.ZoneMax.x)
            {
                b.Vel.x = 0f;
                b.Impact.x = 0f;
            }
            if (l.z < b.ZoneMin.y || l.z > b.ZoneMax.y)
            {
                b.Vel.z = 0f;
                b.Impact.z = 0f;
            }
            l = Clamp(l, b.ZoneMin, b.ZoneMax);
            Vector3 clamped = arena.World(l) - position;
            step.x = clamped.x;
            step.z = clamped.z;
            CollisionFlags collisionFlags = b.CC.Move(step);
            bool grounded = b.CC.isGrounded || (collisionFlags & CollisionFlags.Below) != 0;
            if ((collisionFlags & CollisionFlags.Above) != 0 && b.VY > 0f)
            {
                b.VY = 0f;
            }
            if (grounded && !b.Grounded)
            {
                b.AirSince = Clock;
                if (b.SlideAir) { b.SlideAir = false; b.SlideLandAt = Clock; }
            }
            b.Grounded = grounded;
            if (grounded)
            {
                b.Impact.y = 0f;
            }
            b.Impact = Vector3.Lerp(b.Impact, Vector3.zero, ((!grounded) ? (b.SlideAir ? 0.75f : 0.5f) : (b.Sliding ? 2f : 5f)) * dt);
            if (b.Impact.magnitude < 0.2f)
            {
                b.Impact = Vector3.zero;
            }
        }

        // Facing, crouch height and animation, the same for both ways of moving.
        private void Animate(Bot b, float dt, Vector3 eye)
        {
            Vector3 face = eye - b.T.position;
            face.y = 0f;
            // in the air every bot looks right at you: facing where it's going, or with its aim tipped up from
            // running, its arms came up in front of its head and covered it
            bool air = !b.Grounded;
            // (a slide jump keeps facing where it's flying for the first part of the air, curve and all)
            if (b.FaceMove && (!air || b.SlideAir))
            {
                Vector3 go = air ? b.Vel + b.Impact : b.SegDir;
                go.y = 0f;
                if (go.sqrMagnitude > 0.01f) face = go;
            }
            if (face.sqrMagnitude > 0.01f)
            {
                var want = Quaternion.LookRotation(face);
                // out of a slide jump it turns back to you in one smooth, easing look (about a fifth of a second), not
                // a snap
                if (b.SlideAir && !b.FaceMove) b.T.rotation = Quaternion.Slerp(b.T.rotation, want, 1f - Mathf.Exp(-15f * dt));
                else b.T.rotation = Quaternion.RotateTowards(b.T.rotation, want, 900f * dt);
            }

            float targetH = b.Sliding ? b.StandHeight * 0.45f : b.Crouch ? b.StandHeight * 0.55f : b.StandHeight;
            if (b.StandHeight > 0f && !Mathf.Approximately(b.CC.height, targetH))
            {
                float nh = Mathf.MoveTowards(b.CC.height, targetH, 8f * dt);
                b.CC.height = nh;
                Vector3 c = b.StandCenter;
                c.y -= (b.StandHeight - nh) * 0.5f;
                b.CC.center = c;
            }

            if (b.Anim == null) return;
            // asked again until the animator lists its controls (see ParamsOf)
            if (b.Params.Count == 0) b.Params = ParamsOf(b.Anim);
            if (b.Pose != null && b.PoseParams.Count == 0) b.PoseParams = ParamsOf(b.Pose);
            float spd = new Vector2(b.Vel.x + b.Impact.x, b.Vel.z + b.Impact.z).magnitude;
            // (its gun's top speed is its full run: an fg's 7.4 is a full sprint too)
            spd /= Mathf.Max(0.5f, b.MoveFactor);
            // full sprint animation at full strafing speed (8.5), walking below 5.5
            float sp = spd < 0.1f ? 0f : spd <= 5.5f ? Mathf.Lerp(0f, 0.5f, spd / 5.5f) : Mathf.Lerp(0.5f, 1f, Mathf.Clamp01((spd - 5.5f) / (Bot.GroundSpeed - 5.5f)));
            b.AnimSpeed = Mathf.MoveTowards(b.AnimSpeed, sp, (sp > b.AnimSpeed ? 5f : 2.5f) * dt);
            // the floating players are always in the full sprint, bent forward, from the moment they show up: no
            // blend back to standing when they turn or slow down
            bool floater = cur != null && cur.Float;
            if (floater) b.AnimSpeed = 1f;
            // only a head showing (yangtse float track, yangtse air switching): no running, the body stands still
            // under it, so the head doesn't bob with a run
            if (b.HeadOnly) b.AnimSpeed = 0f;
            Vector3 look = eye - (b.T.position + Vector3.up * 1.6f);
            float pitchUp = look.sqrMagnitude > 0.01f ? Mathf.Asin(Mathf.Clamp(look.normalized.y, -1f, 1f)) * Mathf.Rad2Deg : 0f;
            // in the air a bit lower than straight at you (about 14 degrees), so the arms stay under the head
            // the floating players (yangtse float track, yangtse air switching) run in the air instead of hanging
            // upright: the animator is told they're on the ground, so it plays the running legs at their speed (their
            // aim stays the air one, so the arms stay under the head)
            bool runInAir = floater;
            float vertical = b.HeadOnly ? 0f : pitchUp / 90f + (air ? -0.15f : spd > 7f && !b.Crouch ? 0.3f : 0f);
            SetBool(b, "Grounded", b.Grounded || runInAir);
            SetBool(b, "Crouch", b.Crouch && !b.Sliding);
            SetBool(b, "Slide", b.Sliding);
            // crouchMove (a number in the game's animator) is left at its own value: set to 1 while moving, every
            // player shows crouching.
            SetBool(b, "LeanLeft", false);
            SetBool(b, "LeanRight", false);
            SetFloat(b, "MovementSpeed", b.AnimSpeed);
            SetFloat(b, "Vertical", vertical);

            // arms up like holding a rifle, the way players hold their gun in a match
            if (b.Pose != null)
            {
                SetPose(b, "TwoHanded", true);
                SetPose(b, "DoubleSingle", false);
                SetPose(b, "SingleHanded", false);
                SetPose(b, "LeftHanded", false);
            }
        }

        private static void SetPose(Bot b, string n, bool v) { if (b.PoseParams.Contains(n) && b.Pose.GetBool(n) != v) b.Pose.SetBool(n, v); }

        private static void SetBool(Bot b, string n, bool v) { if (b.Params.Contains(n)) b.Anim.SetBool(n, v); }
        private static void SetFloat(Bot b, string n, float v) { if (b.Params.Contains(n)) b.Anim.SetFloat(n, v); }
    }
}
