// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Strafth.Duels
{
    // Vamp lg 1v1 netcode (being tried out, only in that mode, "lg netcode" in its menu page).
    //
    // STRAFTAT moves other players with FishNet's network transform: their position goes to the lobby host and on to
    // you at the game's tick rate, and is shown from a buffer that keeps them a couple of ticks in the past, with no
    // real prediction (the developers say as much). For a lightning gun duel that means tracking a player who is
    // where they were a moment ago, and who stutters when a packet comes late.
    //
    // Here every STRAFTH player in the match also sends their own position, speed and facing straight to the
    // others, 64 times a second, as small unreliable Steam messages (a late one is dropped, never waited for).
    // The other side shows them from a buffer only as deep as the connection needs right now (about one message
    // plus the jitter it has seen), curves between messages with their speed, and guesses ahead a little when one
    // is missing. Your beam checks hits against exactly what you see, as before. If messages stop, the game's own
    // movement takes over again.
    internal sealed partial class DuelSession
    {
        private const float PoseInterval = 1f / 64f;
        private const float MaxAhead = 0.1f;
        private const float StaleAfter = 0.5f;

        private sealed class PoseSnap { public double T; public Vector3 Pos, Vel; public float Yaw; }

        private sealed class RemotePose
        {
            public readonly List<PoseSnap> Snaps = new List<PoseSnap>();
            public double Offset = double.MaxValue, LastRecv;
            public float Jitter = 0.01f;
            public int LastSeq = -1;
        }

        private readonly Dictionary<ulong, RemotePose> remotePoses = new Dictionary<ulong, RemotePose>();
        private double nextPose;
        private int poseSeq;

        private bool NetcodeMode { get { return arena != null && Mode.Id == DuelMode.VampLg1v1; } }

        private void NetcodeAwake() { Net.On("ps", OnPose); }

        // Your own position, speed and facing to everyone else in the match.
        private void SendPose(FirstPersonController p)
        {
            if (!NetcodeMode || Spectating || p == null) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < nextPose) return;
            nextPose = System.Math.Max(nextPose + PoseInterval, now - PoseInterval);
            Vector3 pos = arena.Local(p.transform.position);
            Vector3 vel = p.characterController != null ? p.characterController.velocity : Vector3.zero;
            CultureInfo ic = CultureInfo.InvariantCulture;
            string[] f =
            {
                (poseSeq++).ToString(ic), now.ToString("0.0000", ic),
                pos.x.ToString("0.###", ic), pos.y.ToString("0.###", ic), pos.z.ToString("0.###", ic),
                vel.x.ToString("0.##", ic), vel.y.ToString("0.##", ic), vel.z.ToString("0.##", ic),
                p.transform.eulerAngles.y.ToString("0.#", ic),
            };
            foreach (ulong id in Everyone)
            {
                if (id != Net.Me) Net.SendFast(id, "ps", f);
            }
        }

        private void OnPose(ulong from, string[] f)
        {
            if (!NetcodeMode || f.Length < 9 || from == Net.Me) return;
            int seq = Int(f[0]);
            if (!remotePoses.TryGetValue(from, out var r)) remotePoses[from] = r = new RemotePose();
            // late and out of order: a newer one is already in
            if (seq <= r.LastSeq && r.LastSeq - seq < 1000) return;
            r.LastSeq = seq;
            double sent = double.Parse(f[1], CultureInfo.InvariantCulture);
            double recv = Time.realtimeSinceStartupAsDouble;
            // the smallest gap between their clock and ours is the fastest a message ever came: the others
            // came that much later. It creeps up slowly so a clock drifting or a route getting slower is followed.
            double gap = recv - sent;
            if (r.Offset == double.MaxValue) r.Offset = gap;
            else r.Offset = System.Math.Min(r.Offset + (recv - r.LastRecv) * 0.002, gap);
            r.Jitter = Mathf.Max((float)(gap - r.Offset), r.Jitter - (float)(recv - r.LastRecv) * 0.02f);
            r.LastRecv = recv;
            var s = new PoseSnap
            {
                T = sent,
                Pos = new Vector3(Float(f[2]), Float(f[3]), Float(f[4])),
                Vel = new Vector3(Float(f[5]), Float(f[6]), Float(f[7])),
                Yaw = Float(f[8]),
            };
            int at = r.Snaps.Count;
            while (at > 0 && r.Snaps[at - 1].T > s.T) at--;
            r.Snaps.Insert(at, s);
            while (r.Snaps.Count > 2 && r.Snaps[0].T < sent - 1.0) r.Snaps.RemoveAt(0);
        }

        // Where a player is to be shown right now, false when there's nothing fresh to show.
        private static bool PoseNow(RemotePose r, out Vector3 pos, out float yaw)
        {
            pos = Vector3.zero;
            yaw = 0f;
            double now = Time.realtimeSinceStartupAsDouble;
            if (r.Snaps.Count == 0 || now - r.LastRecv > StaleAfter) return false;
            float delay = Mathf.Clamp(PoseInterval * 1.25f + r.Jitter, 0.012f, 0.12f);
            double t = now - r.Offset - delay;
            var list = r.Snaps;
            PoseSnap last = list[list.Count - 1];
            if (t >= last.T)
            {
                float ahead = Mathf.Min((float)(t - last.T), MaxAhead);
                pos = last.Pos + last.Vel * ahead;
                yaw = last.Yaw;
                return true;
            }
            if (t <= list[0].T)
            {
                pos = list[0].Pos;
                yaw = list[0].Yaw;
                return true;
            }
            int i = list.Count - 2;
            while (i > 0 && list[i].T > t) i--;
            PoseSnap a = list[i], b = list[i + 1];
            float span = (float)(b.T - a.T);
            float k = span > 1e-4f ? Mathf.Clamp01((float)(t - a.T) / span) : 1f;
            if ((b.Pos - a.Pos).sqrMagnitude > 25f)
            {
                // a respawn or a teleport: a jump, not a slide through the arena
                pos = k < 1f ? a.Pos : b.Pos;
                yaw = k < 1f ? a.Yaw : b.Yaw;
                return true;
            }
            // a curve through both positions that leaves and arrives with their speeds
            float k2 = k * k, k3 = k2 * k;
            pos = (2f * k3 - 3f * k2 + 1f) * a.Pos + (k3 - 2f * k2 + k) * span * a.Vel + (-2f * k3 + 3f * k2) * b.Pos + (k3 - k2) * span * b.Vel;
            yaw = Mathf.LerpAngle(a.Yaw, b.Yaw, k);
            return true;
        }

        // Puts the other players where the stream says, over the game's own movement for them. Runs before your beam
        // checks for hits and again just before the frame is drawn.
        private void ApplyPoses()
        {
            if (!NetcodeMode || !Cfg.LgNetcode.Value || remotePoses.Count == 0) return;
            bool moved = false;
            foreach (var kv in remotePoses)
            {
                if (kv.Key == Net.Me || !PoseNow(kv.Value, out var local, out var yaw)) continue;
                FirstPersonController fpc = Game.PlayerOf(kv.Key);
                if (fpc == null) continue;
                fpc.transform.SetPositionAndRotation(arena.World(local), Quaternion.Euler(0f, yaw, 0f));
                moved = true;
            }
            if (moved) Physics.SyncTransforms();
        }

        // after a respawn the old positions are of no use
        private void ForgetPoses(ulong id)
        {
            if (remotePoses.TryGetValue(id, out var r)) r.Snaps.Clear();
        }
    }
}
