// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using System.Globalization;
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
using System.Reflection;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Strafth.Duels
{
    // STRAFTH's own netcode, in every STRAFTH multiplayer mode. On by default; the host can turn it off for the whole
    // match in the mode's options, so everyone plays by the same rule (shots count where the shooter sees the target).
    //
    // STRAFTAT moves other players with FishNet's network transform: their position goes to the lobby host and on to
    // you at the game's tick rate, and is shown from a buffer that keeps them a couple of ticks in the past, with no
    // real prediction (the developers say as much). For a lightning gun duel that means tracking a player who is
    // where they were a moment ago: you can walk behind someone and on their screen you're not there yet, and a
    // shot that's on them on your screen can be off where they really are.
    //
    // Here every STRAFTH player in the match also sends their own position, speed, facing and turning straight to
    // the others, 64 times a second, as small unreliable Steam messages (a late one is dropped, never waited for),
    // and measures the ping to them. The other side doesn't show them where the last message says, it shows them
    // where they are now: the last message moved on by their speed for the time it took to arrive. When a new
    // message disagrees with the guess (they changed direction), the difference is eased out over a few frames
    // instead of jumping. Every shot (the game's guns and the lightning beam alike) checks its hit against exactly
    // what you see. If messages stop (a player without STRAFTH 1.7.3), the game's own movement takes over again.
    //
    // A guess never goes into walls: the player's body (above the height of a step) is swept from where they last were to the guess,
    // and stops at whatever is in the way, sliding along it. Without that, a player running into a wall was guessed
    // on into it for the time their message took, the further the higher the ping (half a body deep for players
    // across an ocean).
    internal sealed partial class DuelSession
    {
        private const float PoseInterval = 1f / 64f;
        // how far ahead a player is ever guessed, and how fast a wrong guess is eased out
        private const float MaxAhead = 0.2f;
        // and how far: a rocket jump or a bounce pad can be 40 m/s, which for a whole 0.15 s guess is 6 m of guessing
        private const float MaxLead = 2.5f;
        private const float EaseTime = 0.06f;
        private const float StaleAfter = 0.5f;

        private sealed class PoseSnap { public double T; public Vector3 Pos,Vel; public float Yaw,YawRate; }

        private sealed class RemotePose
        {
            public readonly List<PoseSnap> Snaps = new List<PoseSnap>();
            public double Offset = double.MaxValue,LastRecv;
            public int LastSeq = -1;
            // round trip in seconds, 0 until measured
            public float Rtt;
            // the eased-out difference between the old guess and the new one
            public Vector3 Ease;
            public float EaseYaw;


            public float EaseTime = 0.06f;


            public Vector3 Shown;


            public float ShownYaw;


            public double ShownAt = -1.0;
        }

        private readonly Dictionary<ulong, RemotePose> remotePoses = new Dictionary<ulong, RemotePose>();
        private double nextPose,nextPing;
        private int poseSeq;
        private float lastYaw,lastYawAt;
        private bool netcodeTold;

        // (off for now: every STRAFTH mode plays on the game's own netcode; the start message still says "0" for older
        // versions in the lobby)
        private bool NetcodeMode { get { return false; } }
        // the host's choice for this match, sent with the start
        private bool matchNetcode = false;

        private void NetcodeAwake()
        {
            Net.On("ps", OnPose);
            // ping: "pg" goes out with our clock, "pr" comes back with it
            Net.On("pg", delegate (ulong from, string[] f) { if (f.Length > 0) Net.SendFast(from, "pr", new[] { f[0] }); });
            Net.On("pr", delegate (ulong from, string[] f)
            {
                if (f.Length == 0 || !remotePoses.TryGetValue(from, out var r)) return;
                float rtt = (float)(Time.realtimeSinceStartupAsDouble - double.Parse(f[0], CultureInfo.InvariantCulture));
                if (rtt < 0f || rtt > 1f) return;
                // leans toward the lower readings, a single slow one doesn't push everyone ahead
                r.Rtt = r.Rtt <= 0f ? rtt : (rtt < r.Rtt ? Mathf.Lerp(r.Rtt, rtt, 0.5f) : Mathf.Lerp(r.Rtt, rtt, 0.1f));
            });
        }

        // Your own position, speed, facing and turning to everyone else in the match, and now and then a ping.
        private void SendPose(FirstPersonController p)
        {
            if (!NetcodeMode || p == null) return;
            TellNetcode();
            if (Spectating) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now >= nextPing)
            {
                nextPing = now + 0.5;
                string[] ping = { now.ToString("0.0000", CultureInfo.InvariantCulture) };
                foreach (ulong id in SendList())
                {
                    if (id != Net.Me) Net.SendFast(id, "pg", ping);
                }
            }
            if (now < nextPose) return;
            nextPose = System.Math.Max(nextPose + PoseInterval, now - PoseInterval);
            Vector3 pos = arena.Local(p.transform.position);
            Vector3 vel = p.characterController != null ? p.characterController.velocity : Vector3.zero;
            float yaw = p.transform.eulerAngles.y;
            float dt = Time.time - lastYawAt;
            float yawRate = dt > 0.001f && dt < 0.1f ? Mathf.DeltaAngle(lastYaw, yaw) / dt : 0f;
            lastYaw = yaw;
            lastYawAt = Time.time;
            CultureInfo ic = CultureInfo.InvariantCulture;
            string[] f =
            {
                (poseSeq++).ToString(ic), now.ToString("0.0000", ic),
                pos.x.ToString("0.###", ic), pos.y.ToString("0.###", ic), pos.z.ToString("0.###", ic),
                vel.x.ToString("0.##", ic), vel.y.ToString("0.##", ic), vel.z.ToString("0.##", ic),
                yaw.ToString("0.#", ic), Mathf.Clamp(yawRate, -2000f, 2000f).ToString("0", ic),
            };
            foreach (ulong id in SendList())
            {
                if (id != Net.Me) Net.SendFast(id, "ps", f);
            }
        }

        private void OnPose(ulong from, string[] f)
        {
            if (!NetcodeMode || f.Length < 9 || from == Net.Me || !roster.Contains(from))
            {
                return;
            }
            int num = Int(f[0]);
            if (!remotePoses.TryGetValue(from, out var value))
            {
                value = (remotePoses[from] = new RemotePose());
            }
            if (num <= value.LastSeq && value.LastSeq - num < 1000)
            {
                return;
            }
            value.LastSeq = num;
            double num2 = double.Parse(f[1], CultureInfo.InvariantCulture);
            double realtimeSinceStartupAsDouble = Time.realtimeSinceStartupAsDouble;
            double num3 = realtimeSinceStartupAsDouble - num2;
            if (value.Offset == double.MaxValue)
            {
                value.Offset = num3;
            }
            else
            {
                value.Offset = Math.Min(value.Offset + (realtimeSinceStartupAsDouble - value.LastRecv) * 0.002, num3);
            }
            value.LastRecv = realtimeSinceStartupAsDouble;
            PoseSnap item = new PoseSnap
            {
                T = num2,
                Pos = new Vector3(Float(f[2]), Float(f[3]), Float(f[4])),
                Vel = new Vector3(Float(f[5]), Float(f[6]), Float(f[7])),
                Yaw = Float(f[8]),
                YawRate = ((f.Length > 9) ? Float(f[9]) : 0f)
            };
            bool flag = value.ShownAt >= 0.0 && realtimeSinceStartupAsDouble - value.ShownAt < 0.25;
            Vector3 shown = value.Shown;
            float shownYaw = value.ShownYaw;
            value.Snaps.Add(item);
            value.Snaps.Sort((PoseSnap a, PoseSnap b) => a.T.CompareTo(b.T));
            while (value.Snaps.Count > 8)
            {
                value.Snaps.RemoveAt(0);
            }
            if (flag && Predict(value, out var pos, out var yaw))
            {
                Vector3 ease = shown - pos;
                float magnitude = ease.magnitude;
                if (magnitude > 10f)
                {
                    value.Ease = Vector3.zero;
                    value.EaseYaw = 0f;
                }
                else
                {
                    value.Ease = ease;
                    value.EaseYaw = Mathf.DeltaAngle(yaw, shownYaw);
                    value.EaseTime = Mathf.Lerp(0.06f, 0.16f, Mathf.Clamp01((magnitude - 0.5f) / 4f));
                }
            }
        }

        // Where a player is right now, by the newest message moved on for the time since they sent it.
        private static bool Predict(RemotePose r, out Vector3 pos, out float yaw)
        {
            return Predict(r, out pos, out yaw, out _);
        }

        private static bool Predict(RemotePose r, out Vector3 pos, out float yaw, out Vector3 from)
        {
            pos = (from = Vector3.zero);
            yaw = 0f;
            if (r.Snaps.Count == 0)
            {
                return false;
            }
            double realtimeSinceStartupAsDouble = Time.realtimeSinceStartupAsDouble;
            float num = ((r.Rtt > 0f) ? (r.Rtt * 0.5f) : 0.03f);
            double num2 = realtimeSinceStartupAsDouble - r.Offset + (double)num;
            PoseSnap poseSnap = r.Snaps[r.Snaps.Count - 1];
            from = poseSnap.Pos;
            float num3 = Mathf.Clamp((float)(num2 - poseSnap.T), 0f, 0.2f);
            float num4 = 0f;
            if (r.Snaps.Count >= 2 && Mathf.Abs(poseSnap.Vel.y) > 0.5f)
            {
                PoseSnap poseSnap2 = r.Snaps[r.Snaps.Count - 2];
                float num5 = (float)(poseSnap.T - poseSnap2.T);
                if (num5 > 0.005f && num5 < 0.1f)
                {
                    num4 = Mathf.Clamp((poseSnap.Vel.y - poseSnap2.Vel.y) / num5, -60f, 0f);
                }
            }
            Vector3 vector = poseSnap.Vel * num3 + Vector3.up * (0.5f * num4 * num3 * num3);
            if (vector.sqrMagnitude > 6.25f)
            {
                vector = vector.normalized * 2.5f;
            }
            pos = poseSnap.Pos + vector;
            yaw = poseSnap.Yaw + Mathf.Clamp(poseSnap.YawRate, -1500f, 1500f) * Mathf.Min(num3, 0.08f);
            return true;
        }

        // Puts the other players where they are now, over the game's own movement for them. Runs before your beam
        // checks for hits and again just before the frame is drawn.
        private int easedFrame = -1;

        private void ApplyPoses()
        {
            if (!NetcodeMode || remotePoses.Count == 0 || !matchNetcode)
            {
                return;
            }
            bool flag = false;
            bool flag2 = easedFrame != Time.frameCount;
            easedFrame = Time.frameCount;
            double realtimeSinceStartupAsDouble = Time.realtimeSinceStartupAsDouble;
            foreach (KeyValuePair<ulong, RemotePose> remotePose in remotePoses)
            {
                RemotePose value = remotePose.Value;
                if (flag2)
                {
                    float num = Mathf.Exp((0f - Time.unscaledDeltaTime) / Mathf.Max(0.01f, value.EaseTime));
                    value.Ease *= num;
                    value.EaseYaw *= num;
                }
                if (remotePose.Key == Net.Me)
                {
                    continue;
                }
                FirstPersonController firstPersonController = Game.PlayerOf(remotePose.Key);
                if (!(firstPersonController == null))
                {
                    if (realtimeSinceStartupAsDouble - value.LastRecv > 0.5 || !Predict(value, out var pos, out var yaw, out var from))
                    {
                        value.Shown = arena.Local(firstPersonController.transform.position);
                        value.ShownYaw = firstPersonController.transform.eulerAngles.y;
                        value.ShownAt = realtimeSinceStartupAsDouble;
                        continue;
                    }
                    Vector3 vector = Unblocked(firstPersonController, arena.World(from), arena.World(pos + value.Ease));
                    float num2 = yaw + value.EaseYaw;
                    firstPersonController.transform.SetPositionAndRotation(vector, Quaternion.Euler(0f, num2, 0f));
                    value.Shown = arena.Local(vector);
                    value.ShownYaw = num2;
                    value.ShownAt = realtimeSinceStartupAsDouble;
                    flag = true;
                }
            }
            if (flag)
            {
                Physics.SyncTransforms();
            }
        }

        // The player's body moved from `from` toward `to`, stopping at walls, ledges and ceilings and sliding along them
        // (twice at most). Other players don't stop it, nor does anything a shot passes through.
        private static readonly RaycastHit[] sweepHits = new RaycastHit[8];

        private static Vector3 Unblocked(FirstPersonController fpc, Vector3 from, Vector3 to)
        {
            Vector3 move = to - from;
            if (move.sqrMagnitude < 1e-6f) return to;
            CharacterController cc = fpc.characterController;
            float radius = cc != null ? cc.radius * Mathf.Abs(fpc.transform.lossyScale.x) : 0.5f;
            float height = cc != null ? cc.height * Mathf.Abs(fpc.transform.lossyScale.y) : 2f;
            Vector3 center = cc != null ? Vector3.Scale(cc.center, fpc.transform.lossyScale) : Vector3.up;
            radius = Mathf.Max(0.05f, radius * 0.9f);
            float half = Mathf.Max(0f, height * 0.5f - radius);
            // the feet are left out (the height a step can be): the floor under them and small steps never stop a
            // move, only walls, ledges and ceilings do
            // falling, the feet count too: a player landing from a rocket jump stops on the floor, not in it
            float lift = move.y < -0.1f ? 0f : Mathf.Min(cc != null ? cc.stepOffset + 0.05f : 0.35f, half * 2f);
            int mask = ~((1 << fpc.gameObject.layer) | (1 << 11) | (1 << 7) | (1 << 8) | (1 << 2));
            Vector3 pos = from;
            for (int pass = 0; pass < 2 && move.sqrMagnitude > 1e-6f; pass++)
            {
                float dist = move.magnitude;
                Vector3 dir = move / dist;
                Vector3 c = pos + center;
                int n = Physics.CapsuleCastNonAlloc(c + Vector3.up * half, c - Vector3.up * (half - lift), radius, dir, sweepHits, dist, mask, QueryTriggerInteraction.Ignore);
                float nearest = dist;
                Vector3 normal = Vector3.zero;
                for (int i = 0; i < n; i++)
                {
                    RaycastHit h = sweepHits[i];
                    // already touching at the start (distance 0): not in the way of this move
                    if (h.distance <= 0f || h.collider == null || h.collider.transform.IsChildOf(fpc.transform)) continue;
                    if (h.distance < nearest) { nearest = h.distance; normal = h.normal; }
                }
                if (normal == Vector3.zero) return pos + move;
                float go = Mathf.Max(0f, nearest - 0.02f);
                pos += dir * go;
                // what's left of the move, along the surface
                move = Vector3.ProjectOnPlane(dir * (dist - go), normal);
            }
            return pos;
        }

        // after a respawn the old positions are of no use
        private void ForgetPoses(ulong id)
        {
            if (remotePoses.TryGetValue(id, out var value))
            {
                value.Snaps.Clear();
                value.Ease = Vector3.zero;
                value.EaseYaw = 0f;
                value.ShownAt = -1.0;
            }
        }

        // A few seconds into a match, one line in the game's log saying whether it's running and at what ping, or
        // why not, so you know what you're feeling.
        private void TellNetcode()
        {
            if (netcodeTold || Time.time - startedAt < 4f) return;
            netcodeTold = true;
            if (!matchNetcode) { Game.Notify("netcode off for this match, the game's own movement"); return; }
            foreach (ulong id in roster)
            {
                if (id == Net.Me) continue;
                if (remotePoses.TryGetValue(id, out var r) && Time.realtimeSinceStartupAsDouble - r.LastRecv < 1.0)
                    Game.Notify("netcode on, " + Game.PlainName(id) + " at " + Mathf.RoundToInt(r.Rtt * 1000f) + " ms");
                else
                    Game.Notify("netcode: nothing from " + Game.PlainName(id) + " yet, the game's own movement for them");
            }
        }
    }
}
