// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Reflection;
using FishNet;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Strafth.AimTrainer
{
    internal sealed partial class Trainer
    {
        // ---------------------------------------------------------- room

        public static readonly float[] TierZ = new float[4] { 13.5f, 16.5f, 19.5f, 22.5f };
        // revolver leap peeks: half the width of the wall straight ahead
        private const float LeapWallHalf = 2.5f;
        private const float TierStep = 2.6f;
        // kusma uneven strafes: the ground over the players' side of the room. A low rise (Rise high) starting a few
        // metres ahead of you, hills of different heights on it (x and z of the middle, how wide (x) and deep (z) they
        // reach, how high), and dips going down to the floor between them (x, z, how wide). The steepest slopes are
        // about 36 degrees, still run over at full speed
        private const float Rise = 0.6f, RiseFrom = 2.5f, RiseTo = 6f;
        private static readonly float[,] Hills =
        {
            { -9f, 6.5f, 5.2f, 4.4f, 1.3f }, { 5f, 7f, 5.2f, 4.4f, 1f }, { -3f, 13.5f, 5.8f, 4.8f, 1.8f },
            { 10f, 13.5f, 5.2f, 4.6f, 1.4f }, { -14f, 14.5f, 4.4f, 4.2f, 1f }, { 14f, 6.5f, 4.2f, 4f, 0.8f },
        };
        private static readonly Vector3[] Dips =
        {
            new Vector3(-1.5f, 6f, 1.8f), new Vector3(3f, 12.5f, 1.8f), new Vector3(-10f, 13f, 1.8f),
            new Vector3(9.5f, 8f, 1.8f), new Vector3(-13f, 10f, 1.8f),
        };
        // 1 in the middle, 0 at r = 1 and beyond, smooth both ends
        private static float Bump(float r) { return r >= 1f ? 0f : 0.5f * (1f + Mathf.Cos(r * Mathf.PI)); }
        private static float UnevenHeight(float x, float z)
        {
            float y = Rise * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RiseFrom, RiseTo, z));
            for (int i = 0; i < Hills.GetLength(0); i++)
            {
                float dx = (x - Hills[i, 0]) / Hills[i, 2], dz = (z - Hills[i, 1]) / Hills[i, 3];
                y += Hills[i, 4] * Bump(Mathf.Sqrt(dx * dx + dz * dz));
            }
            foreach (var d in Dips)
            {
                float dx = x - d.x, dz = z - d.y;
                y -= (Rise - 0.03f) * Bump(Mathf.Sqrt(dx * dx + dz * dz) / d.z);
            }
            return Mathf.Max(0.02f, y);
        }
        // kusma uneven far strafes: its own ground, far out. A low rise from about halfway to the players, many small
        // hills of different sizes and heights (0.35 to 0.8 m) scattered over it, and round holes down to the floor
        // between them. Slopes stay under about 36 degrees like kusma uneven strafes
        private const float FarRise = 0.6f, FarRiseFrom = 12f, FarRiseTo = 17f;
        private static readonly float[,] FarHills =
        {
            { 0.5f, 25.2f, 2.7f, 3.3f, 0.47f },
            { 17.5f, 27.1f, 2.0f, 3.2f, 0.61f },
            { 17.6f, 36.2f, 2.3f, 2.7f, 0.46f },
            { 2.1f, 17.8f, 2.8f, 2.7f, 0.71f },
            { -21.5f, 26.9f, 3.1f, 2.2f, 0.65f },
            { -13.3f, 28.3f, 1.9f, 3.4f, 0.74f },
            { -18.0f, 23.6f, 2.2f, 3.0f, 0.55f },
            { 8.9f, 27.9f, 2.9f, 2.7f, 0.6f },
            { -13.4f, 21.0f, 2.9f, 2.1f, 0.48f },
            { 11.1f, 34.2f, 2.5f, 2.9f, 0.39f },
            { 21.3f, 34.9f, 2.4f, 3.5f, 0.65f },
            { 5.6f, 33.6f, 3.2f, 1.7f, 0.57f },
            { 12.7f, 23.8f, 2.6f, 2.2f, 0.45f },
            { -19.9f, 17.9f, 2.1f, 2.8f, 0.79f },
            { -17.2f, 36.3f, 2.4f, 1.9f, 0.37f },
            { 18.0f, 20.7f, 2.2f, 2.1f, 0.73f },
            { -6.1f, 35.5f, 2.9f, 2.2f, 0.48f },
            { -3.7f, 29.9f, 2.9f, 2.5f, 0.52f },
            { 5.9f, 24.7f, 1.9f, 1.8f, 0.46f },
            { -13.4f, 36.5f, 2.6f, 2.7f, 0.72f },
            { 13.9f, 27.5f, 2.4f, 1.9f, 0.35f },
            { -9.5f, 36.1f, 2.0f, 1.8f, 0.74f },
            { -9.7f, 26.1f, 2.8f, 2.0f, 0.39f },
            { -7.2f, 32.5f, 2.4f, 2.2f, 0.42f },
            { -4.2f, 23.7f, 1.9f, 1.9f, 0.38f },
            { 7.3f, 21.3f, 2.1f, 3.5f, 0.57f },
            { -7.3f, 20.6f, 1.7f, 2.2f, 0.7f },
            { -18.7f, 33.8f, 1.8f, 1.9f, 0.46f },
        };
        private static readonly Vector3[] FarHoles =
        {
            new Vector3(-1.3f, 20.4f, 1.6f),
            new Vector3(0.8f, 32.4f, 2.1f),
            new Vector3(-21.4f, 30.8f, 1.7f),
            new Vector3(14.2f, 18.2f, 2.1f),
            new Vector3(17.3f, 31.9f, 1.8f),
            new Vector3(21.3f, 22.9f, 2.0f),
            new Vector3(-21.3f, 36.4f, 1.7f),
            new Vector3(21.3f, 29.2f, 1.8f),
            new Vector3(-16.5f, 30.2f, 1.7f),
            new Vector3(-10.4f, 17.9f, 2.1f),
            new Vector3(-11.3f, 32.3f, 1.7f),
            new Vector3(4.4f, 28.6f, 1.8f),
        };
        private static float UnevenFarHeight(float x, float z)
        {
            float y = FarRise * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FarRiseFrom, FarRiseTo, z));
            for (int i = 0; i < FarHills.GetLength(0); i++)
            {
                float dx = (x - FarHills[i, 0]) / FarHills[i, 2], dz = (z - FarHills[i, 1]) / FarHills[i, 3];
                y += FarHills[i, 4] * Bump(Mathf.Sqrt(dx * dx + dz * dz));
            }
            foreach (var h in FarHoles)
            {
                float dx = x - h.x, dz = z - h.y;
                y -= (FarRise - 0.03f) * Bump(Mathf.Sqrt(dx * dx + dz * dz) / h.z);
            }
            return Mathf.Max(0.02f, y);
        }
        // fg pillar flicks: three round pillars ahead (x across), at PillarRowZ, as tall as the room. The players run
        // along RunZ behind them, from behind the middle one to behind a side one
        private static readonly float[] ColumnX = { -7.5f, 0f, 7.5f };
        private const float ColumnR = 0.75f, PillarRowZ = 13f, RunZ = 15f;
        // where a player behind a pillar at x is hidden, on its run line (seen from where you stand)
        private float BehindColumn(float x) { return x * (RunZ - cur.Start.z) / (PillarRowZ - cur.Start.z); }
        // fg leap flicks: the two walls a player leaps out from behind
        private static readonly float[] LeapWallX = { -9f, 9f };

        // The room for a scenario: floor and four walls, the peek cover, or the steps for evolved tracking.
        // the scenario the arena's room is built for right now (none after a new arena)
        private ScenarioId? roomFor;

        private void BuildRoom(ScenarioDef d)
        {
            arena.Begin();
            float w = d.HalfW, f = d.Front, h = d.WallH;
            arena.Room(w, d.Back, f, h);
            if (d.Peek)
            {
                // cover wall with two gaps to peek through, and a divider splitting the front into two sections.
                // All as high as the room's walls.
                arena.Box(new Vector3(-w, 0f, 3f), new Vector3(-12f, h, 4f));
                arena.Box(new Vector3(-6f, 0f, 3f), new Vector3(6f, h, 4f));
                arena.Box(new Vector3(12f, 0f, 3f), new Vector3(w, h, 4f));
                arena.Box(new Vector3(-1f, 0f, 4f), new Vector3(1f, h, f));
            }
            if (d.Id == ScenarioId.RevolverLeap)
            {
                // the wall the player hides behind, straight ahead, a little darker than the room
                arena.DarkBox(new Vector3(-LeapWallHalf, 0f, 11f), new Vector3(LeapWallHalf, 3f, 12.5f));
                // a kid's warning sign taped on it
                arena.Sign(new Vector3(0f, 1.75f, 10.98f), new Vector2(3.4f, 1.7f), JumperSign.Texture());
            }
            if (d.Bumps)
            {
                // uneven ground over the players' side of the room, wall to wall, kept off the spot you stand on
                arena.Terrain(-d.HalfW, d.HalfW, RiseFrom, d.Front, 0.4f, UnevenHeight);
            }
            if (d.FarBumps)
            {
                arena.Terrain(-d.HalfW, d.HalfW, FarRiseFrom, d.Front, 0.4f, UnevenFarHeight);
            }
            if (d.Columns)
            {
                foreach (float cx in ColumnX) arena.DarkColumn(new Vector3(cx, 0f, PillarRowZ), ColumnR, 0f, h);
            }
            if (d.LeapWalls)
            {
                foreach (float wx in LeapWallX)
                    arena.DarkBox(new Vector3(wx - LeapWallHalf, 0f, 11f), new Vector3(wx + LeapWallHalf, 3f, 12.5f));
            }
            if (d.Ramp)
            {
                // the whole floor is one steep slope, climbing from the back wall behind you to the front one, so the
                // bot is always higher up than you
                arena.Ramp(new Vector3(0f, 0f, -d.Back - 0.5f), new Vector3(0f, Scenarios.RampRise, f + 0.5f), w * 2f + 1f, 1.2f);
            }
            if (d.Tiers)
            {
                arena.Box(new Vector3(-14f, 0f, 15f), new Vector3(14f, TierStep, f));
                arena.Box(new Vector3(-14f, TierStep, 18f), new Vector3(14f, TierStep * 2f, f));
                arena.Box(new Vector3(-14f, TierStep * 2f, 21f), new Vector3(14f, TierStep * 3f, f));
            }
            arena.End();
        }

        // ---------------------------------------------------------- hits

        private Bot BotFor(Transform root)
        {
            foreach (var b in bots) if (b.T == root) return b;
            return null;
        }

        private static readonly RaycastHit[] rayHits = new RaycastHit[64];
        private sealed class DistanceOrder : IComparer<RaycastHit> { public int Compare(RaycastHit a, RaycastHit b) { return a.distance.CompareTo(b.distance); } }
        private static readonly DistanceOrder ByDistance = new DistanceOrder();

        // wantHead false skips the head check (reading a collider's name makes a new string every time, and the
        // run log asks every frame)
        private bool RayBot(Vector3 origin, Vector3 dir, out Bot bot, out bool head, bool wantHead = true)
        {
            bot = null;
            head = false;
            int count = Physics.RaycastNonAlloc(origin, dir, rayHits, 600f, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(rayHits, 0, count, ByDistance);
            var p = Game.LocalPlayer;
            Transform me = p != null ? p.transform.root : null;
            for (int i = 0; i < count; i++)
            {
                var h = rayHits[i];
                var root = h.collider.transform.root;
                if (root == me) continue;
                var b = BotFor(root);
                if (h.collider.gameObject.layer == 11)
                {
                    if (b != null && !b.Dead)
                    {
                        bot = b;
                        if (wantHead)
                        {
                            string n = h.collider.gameObject.name;
                            head = n == "Head_Col" || n == "Neck_1_Col";
                        }
                        return true;
                    }
                    continue;
                }
                if (b != null) continue;
                if (arena != null && arena.Owns(h.collider)) return false;
            }
            return false;
        }

        // A shotgun fires all its pellets in the same frame: one hit sound and one hit's points if any pellet hits.
        // Accuracy counts each pellet on its own.
        private Weapon pelletGun;
        private int pelletFrame = -1;
        private bool pelletHit;

        // yangtse duo ts: the two players are never more than this many degrees apart from where you stand
        public const float DuoAngle = 40f;

        public bool Hurts(PlayerHealth h) { return true; }

        public void OnShot(Weapon w, Vector3 origin, Vector3 dir)
        {
            if (!IsTrainerWeapon(w))
            {
                return;
            }
            var lp = Game.LocalPlayer;
            Camera shotCam = lp != null ? lp.playerCamera : null;
            float view = shotCam != null ? Vector3.Angle(dir, shotCam.transform.forward) : -1f;
            Bot bot;
            bool head;
            bool onBot = RayBot(origin, dir, out bot, out head);
            bool samePellets = w is Shotgun && w == pelletGun && pelletFrame == Time.frameCount;
            if (!samePellets)
            {
                pelletGun = w;
                pelletFrame = Time.frameCount;
                pelletHit = false;
            }
            bool counts = onBot && (!samePellets || !pelletHit);
            if (onBot)
            {
                pelletHit = true;
            }
            if (counts)
            {
                if (head)
                {
                    Sounds.Head();
                }
                else
                {
                    Sounds.Body();
                }
            }
            if (state != RunState.Running)
            {
                return;
            }
            // accuracy counts every bullet, every pellet of a shotgun too: 5 of 10 pellets hitting is 50%
            stats.Shots++;
            if (!onBot)
            {
                RunLog.Shot(RunTime, 0, false, AimError(origin, dir), view);
                return;
            }
            bot.LastHead = head;
            stats.Hits++;
            if (head)
            {
                stats.HeadHits++;
            }
            if (counts && cur.Kind == ScoreKind.Track)
            {
                stats.Points += PerHit * (head ? cur.HeadMult : 1f);
            }
            RunLog.Shot(RunTime, head ? 2 : 1, counts, AimError(origin, dir), view);
        }

        // ---------------------------------------------------------- scenario logic

        private int AliveCount()
        {
            int n = 0;
            foreach (var b in bots) if (!b.Dead) n++;
            return n;
        }

        // bots of the starting set still to come (see SpawnInitial)
        private int initialLeft;

        // The first player right away, the others one a frame while the countdown runs, so a (re)start builds them over
        // a few frames instead of all in one. With the countdown off they all come at once, as before.
        private void SpawnInitial()
        {
            initialLeft = 0;
            // (reflex flicks and pillar flicks bring theirs once the run starts)
            if (cur.Id == ScenarioId.FgFlick || cur.Columns) return;
            SpawnFor(cur);
            initialLeft = cur.Count - 1;
            if (Cfg.CountdownSeconds <= 0) FinishInitial();
        }

        private void SpawnNextInitial()
        {
            if (initialLeft <= 0 || cur == null) return;
            initialLeft--;
            SpawnFor(cur);
        }

        // the rest of the starting set now (the run is about to start)
        private void FinishInitial()
        {
            while (initialLeft > 0 && cur != null)
            {
                initialLeft--;
                SpawnFor(cur);
            }
        }

        private void ScenarioTick(float t)
        {
            int alive = AliveCount();
            if (cur.Id == ScenarioId.FgFlick)
            {
                if (alive == 0 && t >= nextSpawnAt)
                {
                    Bot bot = SpawnFor(cur);
                    if (bot != null)
                    {
                        bot.Frozen = false;
                        bot.Expire = t + 2.2f;
                        // the way it will strafe once it sets off
                        bot.Sign = UnityEngine.Random.value < 0.5f ? -1 : 1;
                    }
                    nextSpawnAt = t + 0.3f;
                }
            }
            else if (cur.Columns)
            {
                // pillar flicks: the next one out from behind the middle pillar every half second or so, on a steady
                // beat. A beat with all of them still running is skipped, so killing fast never brings them sooner.
                // Each one is gone after a few seconds even if it never reaches its pillar (a stuck one can't stop
                // the spawns)
                if (t >= nextSpawnAt)
                {
                    if (alive < cur.Count)
                    {
                        Bot run = SpawnFor(cur);
                        if (run != null) { run.Frozen = false; run.Expire = t + 3f; }
                    }
                    nextSpawnAt = t + Random.Range(0.45f, 0.85f);
                }
            }
            else if (alive < cur.Count && t >= nextSpawnAt)
            {
                Bot bot2 = SpawnFor(cur);
                if (bot2 != null)
                {
                    bot2.Frozen = false;
                    if (cur.Stay > 0f) bot2.Expire = t + cur.Stay;
                }
                nextSpawnAt = t + ((bot2 != null) ? 0.05f : 1f);
            }
        }

        private void OnBotKilled(Bot b, float t)
        {
            if (state == RunState.Running)
            {
                stats.Kills++;
                if (cur.Id == ScenarioId.FgFlick)
                {
                    nextSpawnAt = t + 0.3f;
                }
                else if (!cur.Columns)
                {
                    nextSpawnAt = t + (cur.Peek ? 0.35f : 0.05f);
                }
                if (cur.Kind == ScoreKind.Kills)
                {
                    stats.Points += 100f * (b.LastHead ? cur.HeadMult : 1f);
                }
                RunLog.Kill(RunTime, b.LastHead, t - b.Born);
            }
        }

        private Vector3 PlayerLocal()
        {
            var p = Game.LocalPlayer;
            return p != null ? arena.Local(p.transform.position) : Vector3.zero;
        }

        private float CameraYaw()
        {
            var p = Game.LocalPlayer;
            return p != null && p.playerCamera != null ? p.playerCamera.transform.eulerAngles.y : 0f;
        }

        private static Vector3 Clamp(Vector3 l, Vector2 min, Vector2 max)
        {
            l.x = Mathf.Clamp(l.x, min.x, max.x);
            l.z = Mathf.Clamp(l.z, min.y, max.y);
            return l;
        }

        private Vector3 PickSpot(ScenarioDef d)
        {
            Vector3 me = PlayerLocal();
            Vector3 result = Clamp(new Vector3(0f, 0f, (d.ZoneMin.y + d.ZoneMax.y) * 0.5f), d.ZoneMin, d.ZoneMax);
            if (d.Centered) return result;
            // one player to track: when the run is set up it stands straight ahead, on your crosshair (you face
            // forward then), after that it moves on its own
            if (state != RunState.Running && d.Count == 1 && d.Group == "tracking")
            {
                if (d.Id == ScenarioId.EvolvedTracking) return new Vector3(Mathf.Clamp(me.x, -8f, 8f), 0f, TierZ[0]);
                return Clamp(new Vector3(me.x, 0f, me.z + Mathf.Lerp(d.MinDist, d.MaxDist, 0.5f)), d.ZoneMin, d.ZoneMax);
            }
            float yaw = CameraYaw();
            for (int i = 0; i < 24; i++)
            {
                Vector3 spot;
                if (d.Id == ScenarioId.FgFlick)
                {
                    // a flick of 30 to 100 degrees from where you aim, either side, at a distance in its range; a spot
                    // outside the arena is tried again rather than pushed in (that would change the flick)
                    float angle = yaw + (UnityEngine.Random.value < 0.5f ? -1f : 1f) * UnityEngine.Random.Range(30f, 100f);
                    Vector3 want = me + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * UnityEngine.Random.Range(d.MinDist, d.MaxDist);
                    spot = Clamp(want, d.ZoneMin, d.ZoneMax);
                    if (i < 20 && new Vector2(spot.x - want.x, spot.z - want.z).sqrMagnitude > 0.25f)
                    {
                        continue;
                    }
                }
                else if (d.FlickMax > 0f && state == RunState.Running)
                {
                    // off to one side of where you aim, at any distance in its range; outside the arena: tried again
                    float angle = yaw + (UnityEngine.Random.value < 0.5f ? -1f : 1f) * UnityEngine.Random.Range(d.FlickMin, d.FlickMax);
                    Vector3 want = me + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * UnityEngine.Random.Range(d.MinDist, d.MaxDist);
                    spot = Clamp(want, d.ZoneMin, d.ZoneMax);
                    if (i < 20 && new Vector2(spot.x - want.x, spot.z - want.z).sqrMagnitude > 0.25f) continue;
                }
                else if (d.Id == ScenarioId.KusmaSwitch)
                {
                    float angle = UnityEngine.Random.Range(-80f, 80f);
                    if (state == RunState.Running && i < 20 && Mathf.Abs(Mathf.DeltaAngle(angle, yaw)) < 50f)
                    {
                        continue;
                    }
                    spot = Clamp(me + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * UnityEngine.Random.Range(d.MinDist, d.MaxDist), d.ZoneMin, d.ZoneMax);
                }
                else if (d.Id == ScenarioId.EvolvedTracking)
                {
                    spot = new Vector3(UnityEngine.Random.Range(-8f, 8f), 0f, TierZ[0]);
                }
                else if (d.Count == 1)
                {
                    float y = yaw + UnityEngine.Random.Range(-30f, 30f);
                    float dist = UnityEngine.Random.Range(Mathf.Lerp(d.MinDist, d.MaxDist, 0.25f), Mathf.Lerp(d.MinDist, d.MaxDist, 0.75f));
                    spot = Clamp(me + Quaternion.Euler(0f, y, 0f) * Vector3.forward * dist, d.ZoneMin, d.ZoneMax);
                    Vector3 toSpot = spot - me;
                    if (i < 20 && toSpot.sqrMagnitude > 1f && Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(toSpot.x, toSpot.z) * 57.29578f, yaw)) > 45f)
                    {
                        continue;
                    }
                }
                else
                {
                    spot = new Vector3(UnityEngine.Random.Range(d.ZoneMin.x, d.ZoneMax.x), 0f, UnityEngine.Random.Range(d.ZoneMin.y, d.ZoneMax.y));
                    // switching: a new player never shows up where you're already aiming, so killing one and waiting
                    // for the next to appear in the same spot doesn't work, you have to turn to another one
                    Vector3 to = spot - me;
                    if (state == RunState.Running && d.Group == "switching" && i < 20 && to.sqrMagnitude > 1f
                        && Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, yaw)) < 30f)
                    {
                        continue;
                    }
                }
                float magnitude = new Vector2(spot.x - me.x, spot.z - me.z).magnitude;
                bool inRange = d.Id == ScenarioId.EvolvedTracking || (magnitude >= d.MinDist * 0.9f && magnitude <= d.MaxDist * 1.1f);
                foreach (Bot bot in bots)
                {
                    if (!bot.Dead && !(bot.T == null))
                    {
                        Vector3 other = arena.Local(bot.T.position);
                        if (new Vector2(other.x - spot.x, other.z - spot.z).magnitude < d.Spread)
                        {
                            inRange = false;
                            break;
                        }
                    }
                }
                // yangtse duo ts: the new player shows up near the other one (both on screen), not anywhere around you
                if (inRange && d.Id == ScenarioId.YangtseDuo && i < 30)
                {
                    foreach (Bot bot in bots)
                    {
                        if (bot.Dead || bot.T == null) continue;
                        Vector3 o = arena.Local(bot.T.position);
                        float a = Vector2.Angle(new Vector2(spot.x - me.x, spot.z - me.z), new Vector2(o.x - me.x, o.z - me.z));
                        if (a > DuoAngle * 0.8f || a < 10f) { inRange = false; break; }
                    }
                }
                result = spot;
                if (inRange)
                {
                    break;
                }
            }
            return result;
        }

        // Centered scenarios: a purple ring on the floor where the player shows up next, only while it's gone, getting
        // clearer as it comes back.
        private LineRenderer spawnMark;
        // its own copy of the line material, colored on the material itself: not every shader the game has takes a
        // line's own colors (the ring came out white)
        private static Material spawnMarkMat;

        private void SpawnMarkTick(float t)
        {
            bool want = cur != null && cur.Centered && arena != null && state == RunState.Running && AliveCount() == 0;
            if (!want)
            {
                if (spawnMark != null) spawnMark.enabled = false;
                return;
            }
            if (spawnMark == null)
            {
                Vector3 l = Clamp(new Vector3(0f, 0f, (cur.ZoneMin.y + cur.ZoneMax.y) * 0.5f), cur.ZoneMin, cur.ZoneMax);
                var go = new GameObject("ST_SpawnMark");
                go.transform.SetParent(arena.Root.transform, false);
                go.transform.position = arena.Ground(l.x, l.z) + Vector3.up * 0.03f;
                spawnMark = go.AddComponent<LineRenderer>();
                if (spawnMarkMat == null)
                {
                    spawnMarkMat = new Material(Strafth.Duels.Shields.LineMaterial());
                    Object.DontDestroyOnLoad(spawnMarkMat);
                }
                spawnMark.sharedMaterial = spawnMarkMat;
                spawnMark.useWorldSpace = false;
                spawnMark.loop = true;
                spawnMark.widthMultiplier = 0.07f;
                spawnMark.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                spawnMark.receiveShadows = false;
                const int n = 40;
                spawnMark.positionCount = n;
                for (int k = 0; k < n; k++)
                {
                    float a = k / (float)n * Mathf.PI * 2f;
                    spawnMark.SetPosition(k, new Vector3(Mathf.Cos(a) * 0.6f, 0f, Mathf.Sin(a) * 0.6f));
                }
            }
            float near = cur.Gap > 0f ? Mathf.Clamp01(1f - (nextSpawnAt - t) / cur.Gap) : 1f;
            // purple: stands out on any floor color and sky
            var c = new Color(0.72f, 0.3f, 1f, Mathf.Lerp(0.45f, 0.9f, near));
            spawnMarkMat.color = c;
            if (spawnMarkMat.HasProperty("_TintColor")) spawnMarkMat.SetColor("_TintColor", c);
            spawnMark.startColor = Color.white;
            spawnMark.endColor = Color.white;
            spawnMark.enabled = true;
        }

        // revolver ascended: a step for a new player, never one with two on it already, and a spot on it away from
        // the other player there
        private Vector3 StepSpot(ScenarioDef d, out int tier)
        {
            var count = new int[TierZ.Length];
            foreach (var o in bots) if (!o.Dead && o.Tier >= 0 && o.Tier < count.Length) count[o.Tier]++;
            var open = new List<int>();
            for (int i = 0; i < count.Length; i++) if (count[i] < 2) open.Add(i);
            tier = open.Count > 0 ? open[Random.Range(0, open.Count)] : Random.Range(0, TierZ.Length);
            float x = 0f;
            for (int i = 0; i < 12; i++)
            {
                x = Random.Range(d.ZoneMin.x + 1f, d.ZoneMax.x - 1f);
                bool near = false;
                foreach (var o in bots)
                    if (!o.Dead && o.Tier == tier && o.T != null && Mathf.Abs(arena.Local(o.T.position).x - x) < 5f) { near = true; break; }
                if (!near) break;
            }
            return new Vector3(x, 0f, TierZ[tier]);
        }

        private bool peekLeft;
        // leap flicks: a wall with nobody behind it (or about to leap from it), false when both are taken
        private bool WallFree(out float wx)
        {
            wx = 0f;
            var free = new List<float>();
            foreach (float x in LeapWallX)
            {
                bool taken = false;
                foreach (var o in bots)
                    if (!o.Dead && o.Leaper && !o.OutOfCover && o.T != null && Mathf.Abs(arena.Local(o.T.position).x - x) < 5f) taken = true;
                if (!taken) free.Add(x);
            }
            // about half the players start behind a wall
            if (free.Count == 0 || Random.value < 0.5f) return false;
            wx = free[Random.Range(0, free.Count)];
            return true;
        }

        // Peeks: one player at a time, switching sections after every kill.
        private void PeekZone(out Vector2 min, out Vector2 max)
        {
            peekLeft = !peekLeft;
            bool goLeft = peekLeft;
            min = goLeft ? new Vector2(cur.ZoneMin.x, cur.ZoneMin.y) : new Vector2(3f, cur.ZoneMin.y);
            max = goLeft ? new Vector2(-3f, cur.ZoneMax.y) : new Vector2(cur.ZoneMax.x, cur.ZoneMax.y);
        }

        private Bot SpawnFor(ScenarioDef d)
        {
            Vector2 zMin = d.ZoneMin, zMax = d.ZoneMax;
            if (d.Peek) PeekZone(out zMin, out zMax);
            bool fromWall = false;
            int tier = 0;
            Vector3 l;
            if (d.Peek) l = new Vector3(Random.Range(zMin.x, zMax.x), 0f, Random.Range(zMin.y, zMax.y));
            // hidden right behind the wall
            else if (d.Id == ScenarioId.RevolverLeap) l = new Vector3(Random.Range(-1.2f, 1.2f), 0f, Random.Range(14f, 15.5f));
            else if (d.Id == ScenarioId.RevolverAscended) l = StepSpot(d, out tier);
            // pillar flicks: behind the middle pillar
            else if (d.Columns) l = new Vector3(Random.Range(-0.25f, 0.25f), 0f, RunZ);
            else if (d.LeapWalls && WallFree(out float wx)) { float z = Random.Range(14f, 15f); l = new Vector3(wx * (z - d.Start.z) / (11f - d.Start.z) + Random.Range(-0.8f, 0.8f), 0f, z); fromWall = true; }
            else l = PickSpot(d);
            bool tracking = d.Kind == ScoreKind.Track;
            // (a player that jumps away instead of dying never really dies: lots of health, a kill is a body's
            // worth of damage, see UpdateBots)
            float health = tracking || d.Teleport ? 1000f : d.OneShot ? 0.01f : realHealth;
            Vector3 pos = arena.Ground(l.x, l.z) + Vector3.up * 0.05f;
            var b = SpawnBot(pos, health, tracking);
            if (b == null) return null;
            b.ZoneMin = zMin;
            b.ZoneMax = zMax;
            b.Sign = Random.value < 0.5f ? -1 : 1;
            b.Tier = b.TargetTier = tier;
            // leap peeks: waits behind its wall a moment before it leaps out
            if (d.Id == ScenarioId.RevolverLeap) b.NextAct = Clock + Random.Range(0.15f, 0.6f);
            // leap flicks: behind a wall it waits a moment, then leaps out; in the open it leaps right away
            if (d.LeapWalls) { b.OutOfCover = !fromWall; b.Leaper = fromWall; b.NextAct = Clock + (fromWall ? Random.Range(0.2f, 0.7f) : Random.Range(0.1f, 0.4f)); }
            // yangtse float track and air switching: only a head, a little bigger than a player's, looking at you
            if (d.Id == ScenarioId.YangtseFloat || d.Id == ScenarioId.YangtseAirSwitch) HeadOnly(b);
            // double jump: strafes a moment before its first double jump
            if (d.DoubleJump) b.NextAct = Clock + Random.Range(0.4f, 1.1f);
            // pillar flicks: off to the left or the right pillar in a moment
            if (d.Columns) { b.Sign = Random.value < 0.5f ? -1 : 1; b.LeapTravel = BehindColumn(ColumnX[b.Sign < 0 ? 0 : 2]); b.NextAct = Clock + Random.Range(0.05f, 0.2f); }
            // bounce house: two of them leap, the others strafe on the ground
            if (d.Id == ScenarioId.BounceHouse)
            {
                int leapers = 0;
                foreach (var o in bots) if (o != b && !o.Dead && o.Leaper) leapers++;
                b.Leaper = leapers < 2;
            }
            b.Gravity = d.Float ? 0f : 1f;
            // steering in the air. Jumps and slide jumps out of strafing: as a player does it, measured from a
            // recording (28 Oct 2026): a quarter of the ground's (AirAccel x 4.1, about 3.1), so switching from one
            // side to the other in the air takes it to a standstill sideways in about 0.2 s, and it can switch in the
            // air. Leaping players keep their leaps as they are (they barely steer); floating players a little
            // quicker than before (6, was 3.75), still floaty
            bool leaps = d.Id == ScenarioId.LeapTracking || d.Id == ScenarioId.FrogKilla || d.Id == ScenarioId.RevolverLeap || d.LeapWalls
                || (d.Id == ScenarioId.BounceHouse && b.Leaper);
            b.AirControl = d.Float ? 8f : leaps ? 1f : Bot.PlayerAir;
            b.BrakeUntil = 0f;
            b.EdgeAhead = Random.Range(1.5f, 3.2f);
            b.HoverFloor = b.T.position.y;
            if (d.Float) { b.LeapPhase = 0; b.NextAct = Clock + Random.Range(0.3f, 1f); }
            b.Frozen = state != RunState.Running;
            b.Born = Clock;
            if (state == RunState.Running)
            {
                bool seen = InSight(pos);
                // (fg pillar flicks: no sound, they come out from behind the pillar one after another)
                if (!seen && !d.Columns) SpawnSound(pos);
                RunLog.Spawn(RunTime, seen);
                if (seen)
                {
                    b.SeenAt = Clock;
                    var lp = Game.LocalPlayer;
                    Camera cam = lp != null ? lp.playerCamera : null;
                    b.SeenAngle = cam != null ? Vector3.Angle(cam.transform.forward, pos + Vector3.up * 1.2f - cam.transform.position) : -1f;
                }
            }
            return b;
        }

        // Whether you can see a spot: in front of you and nothing of the arena in the way.
        private bool InSight(Vector3 feet)
        {
            return InSightOf(arena, feet);
        }

        private static readonly FieldInfo SlideClipField = AccessTools.Field(typeof(FirstPersonController), "groundSlideClip");
        private static AudioClip slideClip;

        // A player you can't see coming in makes the game's slide sound where they show up, so you can hear where.
        internal static void SpawnSound(Vector3 at)
        {
            if (slideClip == null)
            {
                var prefab = Game.CharacterPrefab();
                var fpc = prefab != null ? prefab.GetComponent<FirstPersonController>() : null;
                slideClip = fpc != null && SlideClipField != null ? SlideClipField.GetValue(fpc) as AudioClip : null;
                if (slideClip == null) return;
            }
            var go = new GameObject("ST_SpawnSound");
            go.transform.position = at + Vector3.up;
            var a = go.AddComponent<AudioSource>();
            a.clip = slideClip;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 4f;
            a.maxDistance = 90f;
            a.dopplerLevel = 0f;
            // never the one Unity drops when a lot is playing at once (guns, hits): it used to go silent in busy moments
            a.priority = 0;
            a.ignoreListenerPause = true;
            var sm = SoundManager.Instance;
            a.volume = (sm != null && sm._effectsSource != null ? sm._effectsSource.volume : 1f) * 0.9f;
            a.Play();
            // the clip is a long slide: half a second of it, faded out at the end
            go.AddComponent<FadeOut>().Begin(a, 0.35f, 0.15f);
        }

        // Plays a sound for a while, then fades it out and removes it.
        private sealed class FadeOut : MonoBehaviour
        {
            private AudioSource src;
            private float holdUntil,fadeLen,startVol;

            public void Begin(AudioSource a, float hold, float fade)
            {
                src = a;
                startVol = a.volume;
                holdUntil = Time.time + hold;
                fadeLen = Mathf.Max(0.01f, fade);
            }

            private void Update()
            {
                if (src == null) { Destroy(gameObject); return; }
                float t = (Time.time - holdUntil) / fadeLen;
                if (t <= 0f) return;
                if (t >= 1f || !src.isPlaying) { Destroy(gameObject); return; }
                src.volume = startVol * (1f - t);
            }
        }

        private static readonly FieldInfo DeathBlood = AccessTools.Field(typeof(PlayerHealth), "bloodFX");
        private static readonly FieldInfo DeathGibs = AccessTools.Field(typeof(PlayerHealth), "bodyParts");
        private static readonly GameObject[] NoGibs = new GameObject[0];

        // Spawning is the costly part of a bot, so the lists it walks are kept and reused (no new ones every spawn), and
        // the animators' parameter names are read once per animator, not once per bot.
        private static readonly List<Component> spawnParts = new List<Component>(256);
        private static readonly Dictionary<RuntimeAnimatorController, HashSet<string>> paramNames = new Dictionary<RuntimeAnimatorController, HashSet<string>>();

        private static HashSet<string> ParamsOf(Animator a)
        {
            if (a == null) return Bot.NoParams;
            var ctrl = a.runtimeAnimatorController;
            HashSet<string> set;
            if (ctrl != null && paramNames.TryGetValue(ctrl, out set)) return set;
            set = new HashSet<string>();
            try { foreach (var prm in a.parameters) set.Add(prm.name); } catch { }
            // an animator that isn't set up yet lists nothing: not remembered, or every bot after it would get no
            // animation at all (stuck in the default pose for the whole game)
            if (ctrl != null && set.Count > 0) paramNames[ctrl] = set;
            return set;
        }

        // a fresh body's standing height and middle, for a reused one that was crouched or sliding when it died
        private float standHeight;
        private Vector3 standCenter;

        private Bot SpawnBot(Vector3 pos, float health, bool immortal)
        {
            var prefab = Game.CharacterPrefab();
            if (prefab == null) { Game.Notify("could not find the player prefab"); return null; }

            var p = Game.LocalPlayer;
            Vector3 face = p != null ? p.transform.position - pos : Vector3.forward;
            face.y = 0f;
            var rot = face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face) : Quaternion.identity;

            var savedInstance = FirstPersonController.instance;
            // a body kept from a bot that died: much cheaper than a new one
            GameObject go = TakePooled(pos, rot, health);
            if (go != null) return WireBot(go, health, immortal, true);
            TrainerPatches.Spawning = true;
            try { go = Object.Instantiate(prefab, pos, rot); }
            catch (Exception e) { Plugin.Log.LogError("Bot spawn failed: " + e); }
            finally
            {
                TrainerPatches.Spawning = false;
                FirstPersonController.instance = savedInstance;
            }
            if (go == null) return null;

            try
            {
                if (go.GetComponent<BotTag>() == null) go.AddComponent<BotTag>();
                var ph = go.GetComponent<PlayerHealth>();
                if (ph == null) { Destroy(go); return null; }
                // no blood or gibs when it dies, the ragdoll alone is enough
                if (DeathBlood != null) DeathBlood.SetValue(ph, Gear.NoFx);
                if (DeathGibs != null) DeathGibs.SetValue(ph, NoGibs);
                // one walk over the body: its camera, its post processing (it would tint your screen for a frame
                // whenever one spawns) and its audio listener off
                go.GetComponentsInChildren(true, spawnParts);
                foreach (var part in spawnParts)
                {
                    if (part is Camera cam) cam.enabled = false;
                    else if (part is UnityEngine.Rendering.PostProcessing.PostProcessVolume vol) vol.enabled = false;
                    else if (part is UnityEngine.Rendering.PostProcessing.PostProcessLayer layer) layer.enabled = false;
                    else if (part is AudioListener listener) listener.enabled = false;
                }
                spawnParts.Clear();
                Game.MakeServerAuthoritative(go);
                var pv = go.GetComponent<PlayerValues>();
                if (pv != null) pv.sync___set_value_playerClient(ClientInstance.Instance, true);
                ph.sync___set_value_health(health, true);
                ph.fullHealth = health;
                go.name = "AT_Bot";

                TrainerPatches.Spawning = true;
                try { InstanceFinder.ServerManager.Spawn(go); }
                finally { TrainerPatches.Spawning = false; FirstPersonController.instance = savedInstance; }
                return WireBot(go, health, immortal, false);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Bot setup failed: " + e);
                Gear.Despawn(go);
                return null;
            }
        }

        // A body, new or reused, made into a bot: animation, collisions, outfit (a reused one keeps its own), outline,
        // hidden until it has settled.
        private Bot WireBot(GameObject go, float health, bool immortal, bool reused)
        {
            try
            {
                var ph = go.GetComponent<PlayerHealth>();
                var fpc = go.GetComponent<FirstPersonController>();
                var b = new Bot
                {
                    Go = go, T = go.transform, Health = ph, CC = go.GetComponent<CharacterController>(),
                    Anim = Game.BodyAnimator(fpc), MaxHealth = health, Immortal = immortal, Setup = go.GetComponent<PlayerSetup>(),
                };
                if (fpc != null) fpc.enabled = false;
                if (b.Anim == null) b.Anim = go.GetComponentInChildren<Animator>();
                if (b.Anim != null)
                {
                    b.Anim.enabled = true;
                    // a kept body starts its animation over: one put aside crouched or sliding came back stuck that way
                    if (reused) b.Anim.Rebind();
                    b.Anim.applyRootMotion = false;
                    b.Anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    b.Params = ParamsOf(b.Anim);
                }
                var pk = go.GetComponent<PlayerPickup>();
                b.Pose = pk != null && pk.globalAnimator != null ? pk.globalAnimator : b.Anim;
                if (b.Pose != null) b.PoseParams = ParamsOf(b.Pose);
                if (reused && b.Pose != null && b.Pose != b.Anim) b.Pose.Rebind();
                // a body put aside while a run was paused kept its animation stopped (speed 0) and came back frozen
                // in its first pose, a crouch, for good: playing or stopped with the run, whatever it was before
                float animSpeed = halted ? 0f : 1f;
                if (b.Anim != null) b.Anim.speed = animSpeed;
                if (b.Pose != null) b.Pose.speed = animSpeed;
                if (b.CC != null)
                {
                    b.CC.enabled = true;
                    if (reused && standHeight > 0f)
                    {
                        b.CC.height = standHeight;
                        b.CC.center = standCenter;
                    }
                    else if (!reused)
                    {
                        standHeight = b.CC.height;
                        standCenter = b.CC.center;
                    }
                    b.StandHeight = b.CC.height;
                    b.StandCenter = b.CC.center;
                }
                var vi = go.GetComponentInChildren<VisualInfo>(true);
                if (vi != null)
                {
                    vi.cam = null;
                    if (vi.container != null) vi.container.SetActive(false);
                }
                foreach (var other in bots)
                    if (other.CC != null && b.CC != null) Physics.IgnoreCollision(other.CC, b.CC, true);
                // the game's own outfit index, before any outfit is put on (Restyle puts it back for "default")
                if (!reused && defaultMat < 0 && b.Setup != null) { try { defaultMat = b.Setup.sync___get_value_mat(); } catch { } }
                if (!reused) ApplyCosmetics(b);
                b.Suit = reused ? takenSuit : Cfg.BotSuit.Value;
                b.HatName = reused ? takenHat : Cfg.BotHat.Value;
                b.Hat = b.Setup != null ? b.Setup.hat : null;
                Bodies.Outline(b.Setup, Cfg.Outlines.Value);
                // a fresh body shows for a frame or two in its default pose, and catching up to its spot:
                // keep it from being drawn until it's settled (without touching what the game turns on or off)
                // one walk after the outfit is on (a hat brings its own parts): the arms' script off, every sound muted,
                // and the body kept from being drawn until it's settled
                b.Unseen = new List<Renderer>();
                go.GetComponentsInChildren(true, spawnParts);
                foreach (var part in spawnParts)
                {
                    if (part is FPArms arms) arms.enabled = false;
                    else if (part is AudioSource src) src.mute = true;
                    else if (part is Renderer r && !r.forceRenderingOff) { r.forceRenderingOff = true; b.Unseen.Add(r); }
                }
                spawnParts.Clear();
                b.ShowFrame = Time.frameCount + 3;
                b.ShowAt = Time.time + 0.06f;
                bots.Add(b);
                return b;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Bot setup failed: " + e);
                Gear.Despawn(go);
                return null;
            }
        }

        public void RefreshOutlines() { foreach (var b in bots) Bodies.Outline(b.Setup, Cfg.Outlines.Value); }
    }
}
