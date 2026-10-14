// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using Random = UnityEngine.Random;
using FishNet;
using FishNet.Object;
using HarmonyLib;
using Strafth.Duels;
using System.Collections;
using System.Globalization;
using TMPro;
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

        private static void Reveal(Bot b)
        {
            foreach (var r in b.Unseen) if (r != null) r.forceRenderingOff = false;
            b.Unseen = null;
        }

        // The game's dressing code makes material copies for each body part. They aren't freed with the bot.
        private void Despawn(Bot b)
        {
            if (b == null) return;
            if (b.Go != null)
            {
                foreach (var r in b.Go.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (m != null && m.name.EndsWith(" (Instance)", StringComparison.Ordinal)) Destroy(m);
            }
            Gear.Despawn(b.Go);
        }

        // ---------------------------------------------------------- bots

        private void UpdateBots(FirstPersonController p, float t)
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Vector3 position = p.transform.position;
            Vector3 eye = ((p.playerCamera != null) ? p.playerCamera.transform.position : (position + Vector3.up * 1.6f));
            for (int num = bots.Count - 1; num >= 0; num--)
            {
                Bot bot = bots[num];
                if (bot.Go == null || bot.Health == null)
                {
                    bots.RemoveAt(num);
                }
                else
                {
                    if (!bot.Dead)
                    {
                        float num2 = bot.Health.sync___get_value_health();
                        if (num2 <= 0f)
                        {
                            bot.Dead = true;
                            bot.DeadAt = t;
                            OnBotKilled(bot, t);
                        }
                        else if (bot.Immortal && num2 < bot.MaxHealth * 0.9f)
                        {
                            bot.Health.sync___set_value_health(bot.MaxHealth, asServer: true);
                        }
                    }
                    if (bot.Dead)
                    {
                        if (t - bot.DeadAt >= 0f)
                        {
                            Despawn(bot);
                            bots.RemoveAt(num);
                        }
                    }
                    else if (bot.Expire > 0f && t > bot.Expire && state == RunState.Running)
                    {
                        Despawn(bot);
                        bots.RemoveAt(num);
                        nextSpawnAt = t + UnityEngine.Random.Range(0.2f, 0.4f);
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
                        if (bot.Frozen || state != RunState.Running)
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

        private static void Jump(Bot b, float force = 8f)
        {
            if (!b.Grounded) return;
            b.VY = force;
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
            case ScenarioId.LeapTracking:
            case ScenarioId.FrogKilla:
                Leap(b, t, pp);
                break;
            // half of them leap, the other half strafe on the ground
            case ScenarioId.BounceHouse:
                if (b.Leaper) Leap(b, t, pp);
                else DodgeMove(b, t, pp, cur.Move);
                break;
            default:
                DodgeMove(b, t, pp, cur.Move);
                break;
            }
        }

        private bool Outside(Bot b, Vector3 world, float margin)
        {
            Vector3 l = arena.Local(world);
            return l.x < b.ZoneMin.x + margin || l.x > b.ZoneMax.x - margin || l.z < b.ZoneMin.y + margin || l.z > b.ZoneMax.y - margin;
        }

        // Unpredictable dodging: line strafes of random length, circle strafes, pauses, slide jumps, jumps and crouches.
        private void DodgeMove(Bot b, float t, Vector3 pp, Dodge st)
        {
            Vector3 vector = pp - b.T.position;
            vector.y = 0f;
            float magnitude = vector.magnitude;
            Vector3 vector2 = ((magnitude > 0.01f) ? (vector / magnitude) : Vector3.forward);
            Vector3 vector3 = Vector3.Cross(Vector3.up, vector2);
            if (t >= b.SegEnd && (b.Grounded || t > b.SegEnd + 2f))
            {
                NewSegment(b, t, vector2, vector3, st);
            }
            if (b.JumpAt > 0f && t >= b.JumpAt)
            {
                b.JumpAt = 0f;
                if (!Outside(b, b.T.position + b.Vel * 0.8f, 0.2f))
                {
                    Jump(b);
                }
            }
            // a held slide that's about to run out of room stops there instead of turning around mid slide
            if (b.Mode == MoveMode.Slide && t < b.SlideUntil && b.SlideJumped && Outside(b, b.T.position + b.SegDir * 2.5f, 0.3f))
            {
                b.SlideUntil = t;
                b.SegEnd = Mathf.Min(b.SegEnd, t + 0.05f);
            }
            b.Sliding = b.Mode == MoveMode.Slide && t < b.SlideUntil;
            if (b.Mode == MoveMode.Slide && !b.SlideJumped && t >= b.SlideJumpAt)
            {
                b.SlideJumped = true;
                Jump(b, 7.5f);
                b.Sliding = false;
            }
            b.Crouch = b.Sliding || t < b.CrouchUntil;
            // into a slide jump it looks where it's going, like a player does; the rest of the time at you
            b.FaceMove = b.Mode == MoveMode.Slide && b.SlideJump;
            if (b.Mode == MoveMode.Pause)
            {
                b.Wish = Vector3.zero;
                b.WishSpeed = 0f;
                // standing still it can set off any way at once
                b.Heading = Vector3.zero;
                return;
            }
            Vector3 vector4 = ((b.Mode == MoveMode.Circle) ? (vector3 * b.Sign) : b.SegDir);
            float num = b.Radial;
            if (magnitude < cur.MinDist)
            {
                num = -0.9f;
            }
            else if (magnitude > cur.MaxDist)
            {
                num = 0.9f;
            }
            Vector3 wish = vector4 + vector2 * num;
            if (cur.Spread > 4f)
            {
                foreach (Bot bot in bots)
                {
                    if (bot != b && !bot.Dead && !(bot.T == null))
                    {
                        Vector3 vector5 = b.T.position - bot.T.position;
                        vector5.y = 0f;
                        float magnitude2 = vector5.magnitude;
                        if (magnitude2 < cur.Spread * 0.75f && magnitude2 > 0.01f)
                        {
                            wish += vector5 / magnitude2 * (1.6f * (1f - magnitude2 / (cur.Spread * 0.75f)) + 0.4f);
                        }
                    }
                }
            }
            // a smooth turn takes a moment, so it looks further ahead for the edge of its zone
            float ahead = st.Smooth ? 3.2f : 2.2f;
            if (b.Grounded && Outside(b, b.T.position + wish.normalized * ahead, 0.3f))
            {
                b.Sign = -b.Sign;
                b.SegDir = -b.SegDir;
                vector4 = -vector4;
                wish = vector4 + vector2 * num;
                if (Outside(b, b.T.position + wish.normalized * ahead, 0.3f))
                {
                    Vector3 vector6 = arena.World(new Vector3((b.ZoneMin.x + b.ZoneMax.x) * 0.5f, 0f, (b.ZoneMin.y + b.ZoneMax.y) * 0.5f)) - b.T.position;
                    vector6.y = 0f;
                    wish = vector6.normalized;
                }
            }
            if (st.Smooth && b.Mode != MoveMode.Slide) wish = Steer(b, wish, vector2, Mathf.Min(Time.deltaTime, 0.05f));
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

        private static void NewSegment(Bot b, float t, Vector3 dir, Vector3 right, Dodge st)
        {
            float value = UnityEngine.Random.value;
            float num = 0f;
            b.JumpAt = 0f;
            b.Radial = UnityEngine.Random.Range(-0.25f, 0.25f);
            if (value < (num += st.Pause))
            {
                b.Mode = MoveMode.Pause;
                b.SegEnd = t + UnityEngine.Random.Range(0.08f, 0.22f);
                return;
            }
            if (value < (num += st.Circle))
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
            if (b.Grounded && value < (num += st.Slide))
            {
                b.Mode = MoveMode.Slide;
                b.SegDir = (right * (b.Sign = ((!(UnityEngine.Random.value < 0.5f)) ? 1 : (-1))) + dir * UnityEngine.Random.Range(-0.3f, 0.3f)).normalized;
                if (UnityEngine.Random.value < st.SlideAny)
                {
                    b.SegDir = (dir * ((UnityEngine.Random.value < 0.5f) ? 1f : (-1f)) + right * UnityEngine.Random.Range(-0.35f, 0.35f)).normalized;
                }
                b.Impact += b.SegDir * 6f;
                if (UnityEngine.Random.value < st.LongSlide)
                {
                    // held for a second or two, no jump at the end
                    float hold = UnityEngine.Random.Range(1f, 2f);
                    b.SlideUntil = t + hold;
                    b.SlideJumped = true;
                    b.SegEnd = t + hold + 0.05f;
                }
                else
                {
                    b.SlideUntil = t + 0.32f;
                    b.SlideJumpAt = t + UnityEngine.Random.Range(0.12f, 0.28f);
                    b.SlideJumped = st.Jump <= 0f || UnityEngine.Random.value > 0.75f;
                    b.SegEnd = t + 0.45f;
                }
                b.SlideJump = !b.SlideJumped;
                b.SegSpeed = st.Speed;
                return;
            }
            b.Mode = MoveMode.Strafe;
            b.Sign = ((UnityEngine.Random.value < 0.78f) ? (-b.Sign) : b.Sign);
            float num2 = ((UnityEngine.Random.value < 0.35f) ? UnityEngine.Random.Range(-0.45f, 0.45f) : 0f);
            b.SegDir = (right * b.Sign + dir * num2).normalized;
            bool flag = UnityEngine.Random.value < st.Long;
            b.SegEnd = t + (flag ? UnityEngine.Random.Range(0.55f, 1.1f) : UnityEngine.Random.Range(st.TapMin, st.TapMax));
            b.SegSpeed = ((UnityEngine.Random.value < st.Walk) ? 7f : st.Speed);
            if (UnityEngine.Random.value < st.Jump)
            {
                JumpSoon(b, t);
            }
            if (UnityEngine.Random.value < st.Crouch)
            {
                b.CrouchUntil = t + UnityEngine.Random.Range(0.2f, 0.5f);
            }
        }

        // Strafes along a tier and hops up or drops down a level every so often.
        private void Evolved(Bot b, float t)
        {
            Dodge move = cur.Move;
            Vector3 vector = arena.Local(b.T.position);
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
                bool flag = UnityEngine.Random.value < move.Long;
                b.SegEnd = t + (flag ? UnityEngine.Random.Range(0.55f, 1f) : UnityEngine.Random.Range(move.TapMin, move.TapMax));
                b.SegSpeed = ((UnityEngine.Random.value < move.Pause) ? 0f : 8.5f);
                if (b.Tier == b.TargetTier && UnityEngine.Random.value < move.Jump)
                {
                    Jump(b);
                }
                b.CrouchUntil = ((UnityEngine.Random.value < move.Crouch) ? (t + UnityEngine.Random.Range(0.2f, 0.4f)) : 0f);
            }
            b.Crouch = t < b.CrouchUntil;
            if ((b.Sign > 0 && vector.x > b.ZoneMax.x - 2f) || (b.Sign < 0 && vector.x < b.ZoneMin.x + 2f))
            {
                b.Sign = -b.Sign;
            }
            float num = TierZ[b.TargetTier] - vector.z;
            float num2 = ((t < b.HoldZUntil) ? 0f : Mathf.Clamp(num * 1.2f, -1f, 1f));
            if (Mathf.Abs(num) < 0.35f)
            {
                b.Tier = b.TargetTier;
            }
            b.Wish = new Vector3((b.SegSpeed > 0f) ? ((float)b.Sign) : 0f, 0f, num2);
            b.WishSpeed = (b.Crouch ? 5f : Mathf.Max(b.SegSpeed, (Mathf.Abs(num2) > 0.1f) ? 8.5f : 0f));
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
                    Jump(b, vy);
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
            Vector3 wish = b.Wish;
            wish.y = 0f;
            Vector3 b2 = ((wish.sqrMagnitude > 0.0001f) ? (wish.normalized * b.WishSpeed) : Vector3.zero);
            float num = ((b.Grounded || b.Climb) ? 26f : 0.75f);
            b.Vel = Vector3.Lerp(b.Vel, b2, 1f - Mathf.Exp((0f - num) * dt));
            b.Vel.y = 0f;
            if (b.Grounded && !b.Sliding)
            {
                Vector3 vector = new Vector3(b.Vel.x, 0f, b.Vel.z);
                if (vector.magnitude > 8.5f)
                {
                    b.Vel = vector.normalized * 8.5f;
                }
            }
            if (b.Grounded && b.VY < 0f)
            {
                b.VY = -6f;
            }
            b.VY -= ((b.VY > 0f) ? 20f : 30f) * dt;
            Vector3 vector2 = b.Vel + new Vector3(b.Impact.x, 0f, b.Impact.z);
            if (b.Grounded && !b.Sliding && vector2.magnitude > 8.5f)
            {
                vector2 = vector2.normalized * 8.5f;
            }
            Vector3 vector3 = vector2 * dt;
            vector3.y = b.VY * dt;
            Vector3 position = b.T.position;
            Vector3 l = arena.Local(position + vector3);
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
            Vector3 vector4 = arena.World(l) - position;
            vector3.x = vector4.x;
            vector3.z = vector4.z;
            CollisionFlags collisionFlags = b.CC.Move(vector3);
            bool flag = b.CC.isGrounded || (collisionFlags & CollisionFlags.Below) != 0;
            if ((collisionFlags & CollisionFlags.Above) != 0 && b.VY > 0f)
            {
                b.VY = 0f;
            }
            if (flag && !b.Grounded)
            {
                b.AirSince = Clock;
            }
            b.Grounded = flag;
            if (flag)
            {
                b.Impact.y = 0f;
            }
            b.Impact = Vector3.Lerp(b.Impact, Vector3.zero, ((!flag) ? 0.5f : (b.Sliding ? 2f : 5f)) * dt);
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
            if (b.FaceMove)
            {
                Vector3 go = b.SegDir;
                go.y = 0f;
                if (go.sqrMagnitude > 0.01f) face = go;
            }
            if (face.sqrMagnitude > 0.01f) b.T.rotation = Quaternion.RotateTowards(b.T.rotation, Quaternion.LookRotation(face), 900f * dt);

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
            float spd = new Vector2(b.Vel.x + b.Impact.x, b.Vel.z + b.Impact.z).magnitude;
            // full sprint animation at full strafing speed (8.5), walking below 5.5
            float sp = spd < 0.1f ? 0f : spd <= 5.5f ? Mathf.Lerp(0f, 0.5f, spd / 5.5f) : Mathf.Lerp(0.5f, 1f, Mathf.Clamp01((spd - 5.5f) / (Bot.GroundSpeed - 5.5f)));
            b.AnimSpeed = Mathf.MoveTowards(b.AnimSpeed, sp, (sp > b.AnimSpeed ? 5f : 2.5f) * dt);
            Vector3 look = eye - (b.T.position + Vector3.up * 1.6f);
            float pitchUp = look.sqrMagnitude > 0.01f ? Mathf.Asin(Mathf.Clamp(look.normalized.y, -1f, 1f)) * Mathf.Rad2Deg : 0f;
            float vertical = pitchUp / 90f + (spd > 7f && !b.Crouch ? 0.3f : 0f);
            SetBool(b, "Grounded", b.Grounded);
            SetBool(b, "Crouch", b.Crouch && !b.Sliding);
            SetBool(b, "Slide", b.Sliding);
            SetBool(b, "crouchMove", b.Crouch && !b.Sliding && spd > 0.5f);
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
