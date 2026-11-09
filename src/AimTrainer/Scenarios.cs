// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using UnityEngine;
using System.Globalization;

namespace Strafth.AimTrainer
{
    // Saved in the config and the scores file by name. Ids of retired scenarios (CircleClicking, Flick, FarStrafes, Duel,
    // KusmaBounce, AirFlick) stay so old files still read.
    internal enum ScenarioId { 	GroundClicking,
        PasuClicking,
        SmithClicking,
        CloseStrafes,
        Tracking,
        EvolvedTracking,
        LeapTracking,
        Switching,
        SniperMoving,
        Quickscopes,
        Switch360,
        SmithPeek,
        RevolverPeek,
        FgTargets,
        KusmaStrafes,
        KusmaSwitch,
        FgFlick,
        SawedFlat,
        SawedRamp,
        GroundPlaza,
        FrogKilla,
        TwoTargets,
        BounceHouse,
        RevolverLeap,
        RevolverAscended,
        KusmaBounce,
        YangtseFloat,
        AirFlick,
        YangtseDuo,
        KusmaUneven,
        YangtseAirSwitch,
        SmithShortPeek, // removed (2.0.0), kept so a saved pick still reads
        FgLeap, // removed (2.0.1, fg double jump took its place), kept so a saved pick still reads
        SilenzzioLeap, // removed (2.0.0), kept so a saved pick still reads
        FgPillars,
        FgRandom,
        YangtseSuperClose,
        FgDoubleJump,
        KusmaUnevenFar
}
    // Duel is retired, kept so old scores still read
    internal enum ScoreKind { 	Kills,
        Clear,
        Track
}
    internal enum GunKind { 	None,
        Click,
        Track,
        Sniper,
        Smith,
        Revolver,
        FG,
        Kusma,
        Yangtse,
        SawedOff,
        Havoc,
        Shotgun,
        Rocket,
        Flamberge,
        Webley,
        Lightning,
        AR
}

    // How a bot dodges. Chances are rolled at each new movement segment.
    internal sealed class Dodge
    {
        // a player strafing on the ground at full speed covers 8.5m a second, bots never go faster than that
        public float Speed = Bot.GroundSpeed,TapMin = 0.14f,TapMax = 0.5f;
        public float Long,Circle,Slide,Jump,Crouch,Walk;
        // part of the slides that go toward or away from you instead of to the side
        public float SlideAny;
        // part of the slides held for a second or two, no jump at the end
        public float LongSlide;
        // leaping bots (leaptrack, frog killa, bounce house): how far their leaps go, 1 is ar leaptrack's
        public float LeapScale = 1f;
        // switching strafe side the way players do it: a short step back or forward in between (a, s, d, then
        // d, w, a), so the speed never drops instead of turning around on the spot
        public bool Smooth;
        // seconds it keeps going the same way after turning around before it turns again, so it can't flick
        // left and right in a burst of short taps
        public float MinFlip;
        // far players move a little easier and close ones a little harder: strafes and the wait before turning
        // again stretch by up to this much at the far edge and shrink by it up close (0.2 is 20%)
        public float ByRange;
        // part of the side switches that go through a short step back or forward, like Smooth does for all of them.
        // Every ground strafing bot does it now and then, it looks more like a player
        public float SmoothChance = 0.4f;
        // stays around the distance it spawned at instead of slowly wandering to the back of its zone
        public bool HoldRange;
        // slides go straight to the side and always end in a jump, never toward you, and only out of a strafe it
        // has been running for a moment, carrying on the same way: no slide from a standstill or turning around
        public bool SideSlides;
    }

    internal sealed class ScenarioDef
    {
        public ScenarioId Id;
        public string Title,Group;
        public ScoreKind Kind;
        public GunKind Gun;
        public float HalfW,Back,Front,WallH = 8f;
        public Vector2 ZoneMin,ZoneMax;
        public float MinDist,MaxDist;
        public int Count = 1;
        public Vector3 Start;
        public bool Tiers,Peek,Free,OneShot,Dual,Ramp;
        // uneven ground: hills of different heights with dips between them (kusma uneven strafes)
        public bool Bumps;
        // uneven ground further out, with its own long ridges and holes (kusma uneven far strafes)
        public bool FarBumps;
        // never lands: drifts up and down in the air (yangtse float track, yangtse air switching)
        public bool Float;
        // two walls ahead: some players leap out from behind one, the rest leap around in the open (fg and silenzzio
        // leap flicks)
        public bool LeapWalls;
        // players strafe on the ground and now and then do one of the recorded double jumps (fg double jump)
        public bool DoubleJump;
        // a field of tall pillars between you and the players, who strafe behind and between them (fg pillar flicks)
        public bool Columns;
        // where a new player shows up: this many degrees to either side of where you aim, at a distance in its range
        // (fg random flicks)
        public float FlickMin,FlickMax;
        // a kill doesn't take the player away: it jumps straight to a new spot (fg random flicks)
        public bool Teleport;
        public float HeadMult = 1f;
        // the players take this many times a player's health: with two guns (Dual) at 2, each gun does half damage
        public float HealthMult = 1f;
        // goes up when the scenario changes enough that old scores don't compare: the leaderboard starts a new
        // board for it (keep in step with the site's scenarios.js)
        public int Rules = 1;
        public float Spread = 4f;
        public Dodge Move;
        // the player shows up straight ahead in the middle of the zone, stays this many seconds, is gone for Gap
        // seconds, then shows up there again
        public bool Centered;
        public float Stay,Gap;
    }

    internal static class Scenarios
    {
        public static readonly string[] Groups = new string[3] { "clicking", "tracking", "switching" };

        // the scenarios in strafth.com's benchmark (src/scenarios.js on the site, the ones with "bench")
        public static readonly HashSet<ScenarioId> Benchmark = new HashSet<ScenarioId>
        {
            ScenarioId.GroundClicking, ScenarioId.PasuClicking, ScenarioId.FgTargets, ScenarioId.SmithClicking, ScenarioId.SmithPeek, ScenarioId.FgRandom,
            ScenarioId.CloseStrafes, ScenarioId.Tracking, ScenarioId.KusmaStrafes, ScenarioId.EvolvedTracking, ScenarioId.LeapTracking, ScenarioId.GroundPlaza,
            ScenarioId.Switching, ScenarioId.FrogKilla, ScenarioId.KusmaSwitch, ScenarioId.Switch360, ScenarioId.TwoTargets, ScenarioId.BounceHouse,
        };

        // Speeds are capped at real ground strafing speed (Bot.GroundSpeed), so the movement tuning here is about
        // how often they change direction, jump and slide. Taps got longer and jumps rarer across the board, the
        // clicking, peek and tracking ones the most: they were too hard.
        public static readonly ScenarioDef[] All = new ScenarioDef[]
        {
            new ScenarioDef
            {
                Id = ScenarioId.GroundClicking,
                Title = "silenzzio ground strafes",
                Group = "clicking",
                Kind = ScoreKind.Kills,
                Gun = GunKind.Click,
                // two silenzzios, each at half damage (2.0.5)
                Dual = true,
                HealthMult = 2f,
                Rules = 2,
                HalfW = 22f,
                Back = 6f,
                Front = 34f,
                ZoneMin = new Vector2(-18f, 10f),
                ZoneMax = new Vector2(18f, 30f),
                MinDist = 12f,
                MaxDist = 30f,
                Count = 3,
                Move = new Dodge
                {
                    TapMin = 0.24f,
                    TapMax = 0.75f,
                    Long = 0.22f,
                    Circle = 0.1f,
                    Walk = 0.18f,
                    MinFlip = 0.35f,
                    ByRange = 0.2f,
                    HoldRange = true
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.PasuClicking,
                Title = "silenzzio jump strafes",
                Group = "clicking",
                Kind = ScoreKind.Kills,
                Gun = GunKind.Click,
                // two silenzzios, each at half damage (2.0.5)
                Dual = true,
                HealthMult = 2f,
                HalfW = 17f,
                Back = 6f,
                Front = 25f,
                ZoneMin = new Vector2(-13f, 6f),
                ZoneMax = new Vector2(13f, 21f),
                MinDist = 7f,
                MaxDist = 20f,
                Count = 2,
                Move = new Dodge
                {
                    TapMin = 0.2f,
                    TapMax = 0.6f,
                    Long = 0.14f,
                    Circle = 0.14f,
                    Slide = 0.07f,
                    Jump = 0.4f,
                    Crouch = 0.02f,
                    Walk = 0.08f,
                    SideSlides = true
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.FgTargets,
                Title = "fg circle strafes",
                Group = "clicking",
                Kind = ScoreKind.Kills,
                Gun = GunKind.FG,
                HalfW = 26f,
                Back = 6f,
                Front = 30f,
                ZoneMin = new Vector2(-22f, 2f),
                ZoneMax = new Vector2(22f, 26f),
                MinDist = 9f,
                MaxDist = 20f,
                Count = 2,
                Move = new Dodge
                {
                    TapMin = 0.35f,
                    TapMax = 0.8f,
                    Long = 0.22f,
                    Circle = 0.5f,
                    Jump = 0.14f,
                    Crouch = 0.03f
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.FgFlick,
                Title = "fg reflex flicks",
                Group = "clicking",
                Kind = ScoreKind.Kills,
                Gun = GunKind.FG,
                // 2: steady flicks of 30 to 100 degrees, a still moment, then one steady strafe (1.9.8)
                Rules = 2,
                HalfW = 26f,
                Back = 6f,
                Front = 26f,
                ZoneMin = new Vector2(-23f, 1f),
                ZoneMax = new Vector2(23f, 23f),
                MinDist = 10f,
                MaxDist = 18f,
                // still for a moment, then one steady strafe at this speed (Trainer.FlickMove)
                Move = new Dodge { Speed = 5f }
            },
            new ScenarioDef
            {
                Id = ScenarioId.SmithClicking,
                Title = "smith ground strafes",
                Group = "clicking",
                Kind = ScoreKind.Kills,
                Gun = GunKind.Smith,
                HalfW = 22f,
                Back = 6f,
                Front = 28f,
                ZoneMin = new Vector2(-18f, 8f),
                ZoneMax = new Vector2(18f, 24f),
                MinDist = 9f,
                MaxDist = 24f,
                Count = 3,
                Move = new Dodge
                {
                    TapMin = 0.25f,
                    TapMax = 0.8f,
                    Long = 0.28f,
                    Circle = 0.1f,
                    Slide = 0.02f,
                    Jump = 0.05f,
                    Crouch = 0.04f,
                    Walk = 0.22f
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.SmithPeek,
                Title = "smith peeks",
                Group = "clicking",
                Kind = ScoreKind.Kills,
                Gun = GunKind.Smith,
                HalfW = 20f,
                Back = 8f,
                Front = 28f,
                ZoneMin = new Vector2(-17f, 8f),
                ZoneMax = new Vector2(17f, 26f),
                MinDist = 4f,
                MaxDist = 30f,
                Count = 1,
                Start = new Vector3(0f, 0f, -3f),
                Peek = true,
                Free = true,
                OneShot = true,
                HeadMult = 1.5f,
                Move = new Dodge
                {
                    TapMin = 0.4f,
                    TapMax = 0.95f,
                    Long = 0.3f,
                    Circle = 0.28f,
                    Slide = 0.02f,
                    Jump = 0.06f,
                    Crouch = 0.04f,
                    Walk = 0.25f
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.RevolverPeek,
                Title = "revolver peeks",
                Group = "clicking",
                Kind = ScoreKind.Kills,
                Gun = GunKind.Revolver,
                Dual = true,
                OneShot = true,
                HalfW = 20f,
                Back = 8f,
                Front = 28f,
                ZoneMin = new Vector2(-17f, 8f),
                ZoneMax = new Vector2(17f, 26f),
                MinDist = 4f,
                MaxDist = 30f,
                Count = 1,
                Start = new Vector3(0f, 0f, -3f),
                Peek = true,
                Free = true,
                Move = new Dodge
                {
                    TapMin = 0.4f,
                    TapMax = 0.95f,
                    Long = 0.3f,
                    Circle = 0.28f,
                    Slide = 0.02f,
                    Jump = 0.06f,
                    Crouch = 0.04f,
                    Walk = 0.25f
                }
            },
            new ScenarioDef
            {
                // one player at a time hides behind a wall straight ahead, then leaps out to the left or right like
                // ar leaptrack's players and keeps leaping: flick to it and kill it, one hit kills
                Id = ScenarioId.RevolverLeap,
                Title = "revolver leap flicks",
                Group = "clicking",
                Kind = ScoreKind.Kills,
                Gun = GunKind.Revolver,
                Dual = true,
                OneShot = true,
                HalfW = 22f,
                Back = 6f,
                Front = 24f,
                ZoneMin = new Vector2(-19f, 13f),
                ZoneMax = new Vector2(19f, 21f),
                MinDist = 7f,
                MaxDist = 17f,
                Count = 1,
                // a little in front of the middle: 9 m from the wall
                Start = new Vector3(0f, 0f, 2f),
                Move = new Dodge()
            },
            new ScenarioDef
            {
                // kusma ascended's steps with three players, each staying on its own step, strafing left and right on
                // the ground; never three on one step
                Id = ScenarioId.RevolverAscended,
                Title = "revolver ascended",
                Group = "clicking",
                Kind = ScoreKind.Kills,
                Gun = GunKind.Revolver,
                Dual = true,
                HalfW = 16f,
                Back = 6f,
                Front = 28f,
                WallH = 13f,
                ZoneMin = new Vector2(-13f, 12.5f),
                ZoneMax = new Vector2(13f, 23.4f),
                MinDist = 0f,
                MaxDist = 999f,
                Tiers = true,
                Count = 3,
                Move = new Dodge
                {
                    TapMin = 0.25f,
                    TapMax = 0.7f,
                    Long = 0.2f,
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.SawedFlat,
                Title = "double sawed off flat",
                Group = "clicking",
                Kind = ScoreKind.Track,
                Gun = GunKind.SawedOff,
                Dual = true,
                HalfW = 12.6f,
                Back = 5.4f,
                Front = 14.4f,
                ZoneMin = new Vector2(-9.9f, 2.7f),
                ZoneMax = new Vector2(9.9f, 11.7f),
                MinDist = 3.6f,
                MaxDist = 8.1f,
                Move = new Dodge
                {
                    TapMin = 0.12f,
                    TapMax = 0.32f,
                    Long = 0.03f,
                    Circle = 0.06f,
                    Slide = 0.45f,
                    SlideAny = 0.45f,
                    Jump = 0.25f,
                    Crouch = 0.02f
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.SawedRamp,
                Title = "double sawed off ramp",
                Group = "clicking",
                Kind = ScoreKind.Track,
                Gun = GunKind.SawedOff,
                Dual = true,
                Ramp = true,
                HalfW = 12.6f,
                Back = 5.4f,
                Front = 14.4f,
                WallH = 15f,
                ZoneMin = new Vector2(-9.9f, 2.7f),
                ZoneMax = new Vector2(9.9f, 11.7f),
                MinDist = 3.6f,
                MaxDist = 8.1f,
                Start = new Vector3(0f, RampHeight(0f) + 0.05f, 0f),
                Move = new Dodge
                {
                    TapMin = 0.12f,
                    TapMax = 0.35f,
                    Long = 0.05f,
                    Circle = 0.15f,
                    Slide = 0.2f,
                    SlideAny = 0.3f,
                    Jump = 0.06f,
                    Crouch = 0.03f,
                    Walk = 0.06f
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.CloseStrafes,
                Title = "yangtse close strafes",
                Group = "tracking",
                Kind = ScoreKind.Track,
                Gun = GunKind.Yangtse,
                HeadMult = 2f,
                HalfW = 14f,
                Back = 6f,
                Front = 16f,
                ZoneMin = new Vector2(-11f, 3f),
                ZoneMax = new Vector2(11f, 13f),
                MinDist = 5f,
                MaxDist = 8f,
                Move = new Dodge
                {
                    TapMin = 0.18f,
                    TapMax = 0.55f,
                    Long = 0.05f,
                    Circle = 0.16f,
                    Slide = 0.05f,
                    Jump = 0.08f,
                    Walk = 0.08f,
                    Smooth = true,
                    SideSlides = true
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.Tracking,
                Title = "yangtse mid strafes",
                Group = "tracking",
                Kind = ScoreKind.Track,
                Gun = GunKind.Yangtse,
                HeadMult = 2f,
                HalfW = 18f,
                Back = 6f,
                Front = 24f,
                ZoneMin = new Vector2(-15f, 7f),
                ZoneMax = new Vector2(15f, 21f),
                MinDist = 9f,
                MaxDist = 16f,
                Move = new Dodge
                {
                    TapMin = 0.22f,
                    TapMax = 0.65f,
                    Long = 0.07f,
                    Circle = 0.18f,
                    Slide = 0.05f,
                    Jump = 0.12f,
                    Crouch = 0.06f,
                    SideSlides = true
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.KusmaStrafes,
                Title = "kusma far strafes",
                Group = "tracking",
                Kind = ScoreKind.Track,
                Gun = GunKind.Kusma,
                HeadMult = 2f,
                HalfW = 24f,
                Back = 6f,
                Front = 38f,
                ZoneMin = new Vector2(-20f, 18f),
                ZoneMax = new Vector2(20f, 35f),
                MinDist = 20f,
                MaxDist = 32f,
                Move = new Dodge
                {
                    TapMin = 0.22f,
                    TapMax = 0.7f,
                    Long = 0.08f,
                    Circle = 0.12f,
                    Jump = 0.1f,
                    Crouch = 0.05f,
                    Walk = 0.08f
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.EvolvedTracking,
                Title = "kusma ascended",
                Group = "tracking",
                Kind = ScoreKind.Track,
                Gun = GunKind.Kusma,
                HeadMult = 2f,
                HalfW = 16f,
                Back = 6f,
                Front = 28f,
                WallH = 13f,
                ZoneMin = new Vector2(-13f, 12.5f),
                ZoneMax = new Vector2(13f, 23.4f),
                MinDist = 0f,
                MaxDist = 999f,
                Tiers = true,
                Move = new Dodge
                {
                    TapMin = 0.2f,
                    TapMax = 0.65f,
                    Long = 0.2f,
                    Crouch = 0.04f
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.LeapTracking,
                Title = "ar leaptrack",
                Group = "tracking",
                Kind = ScoreKind.Track,
                Gun = GunKind.AR,
                HalfW = 23.4f,
                Back = 14.4f,
                Front = 27f,
                WallH = 13f,
                ZoneMin = new Vector2(-20.7f, -11.7f),
                ZoneMax = new Vector2(20.7f, 24.3f),
                MinDist = 5.4f,
                MaxDist = 19.8f,
                Move = new Dodge
                {
                    TapMin = 0.18f,
                    TapMax = 0.5f,
                    Jump = 0.08f
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.GroundPlaza,
                Title = "ar ground plaza",
                Group = "tracking",
                Kind = ScoreKind.Track,
                Gun = GunKind.AR,
                HeadMult = 2f,
                Rules = 2,
                HalfW = 26f,
                Back = 6f,
                Front = 30f,
                ZoneMin = new Vector2(-22f, 8f),
                ZoneMax = new Vector2(22f, 26f),
                MinDist = 10f,
                MaxDist = 19f,
                Centered = true,
                Stay = 12.75f,
                Gap = 3f,
                Move = new Dodge
                {
                    Speed = 8f,
                    TapMin = 0.2f,
                    TapMax = 0.55f,
                    Long = 0.1f,
                    Circle = 0.06f,
                    Smooth = true
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.YangtseFloat,
                Title = "yangtse float track",
                // 2: only the head, bigger (2.0.1)
                Rules = 2,
                Float = true,
                Group = "tracking",
                Kind = ScoreKind.Track,
                Gun = GunKind.Yangtse,
                Dual = true,
                HeadMult = 2f,
                HalfW = 20f,
                Back = 6f,
                Front = 22f,
                WallH = 14f,
                ZoneMin = new Vector2(-17f, 6f),
                ZoneMax = new Vector2(17f, 19f),
                MinDist = 7f,
                MaxDist = 16f,
                Move = new Dodge { TapMin = 0.22f, TapMax = 0.7f }
            },
            new ScenarioDef
            {
                Id = ScenarioId.Switching,
                Title = "smg speed switching",
                Group = "switching",
                Kind = ScoreKind.Clear,
                Gun = GunKind.Track,
                HalfW = 19.8f,
                Back = 5.4f,
                Front = 20.7f,
                ZoneMin = new Vector2(-17.1f, 5.4f),
                ZoneMax = new Vector2(17.1f, 18f),
                MinDist = 6.3f,
                MaxDist = 17.1f,
                Count = 3,
                Dual = true,
                Spread = 10.8f,
                Move = new Dodge
                {
                    TapMin = 0.2f,
                    TapMax = 0.65f,
                    Long = 0.18f,
                    Circle = 0.14f,
                    Slide = 0.05f,
                    Jump = 0.1f,
                    Crouch = 0.05f,
                    Walk = 0.12f,
                    SideSlides = true
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.FrogKilla,
                Title = "smg frog killa",
                Group = "switching",
                Kind = ScoreKind.Clear,
                Gun = GunKind.Track,
                Dual = true,
                HalfW = 19.8f,
                Back = 5.4f,
                Front = 19.8f,
                WallH = 13f,
                ZoneMin = new Vector2(-17f, 2.5f),
                ZoneMax = new Vector2(17f, 17f),
                MinDist = 4f,
                MaxDist = 13f,
                Count = 4,
                Spread = 6f,
                Move = new Dodge
                {
                    TapMin = 0.18f,
                    TapMax = 0.5f,
                    Jump = 0.08f,
                    LeapScale = 0.6f
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.KusmaSwitch,
                Title = "kusma reactive switching",
                Group = "switching",
                Kind = ScoreKind.Clear,
                Gun = GunKind.Kusma,
                HalfW = 20f,
                Back = 6f,
                Front = 18f,
                ZoneMin = new Vector2(-17f, 1f),
                ZoneMax = new Vector2(17f, 15f),
                MinDist = 5f,
                MaxDist = 14f,
                Count = 3,
                Spread = 7f,
                Move = new Dodge
                {
                    TapMin = 0.16f,
                    TapMax = 0.5f,
                    Long = 0.14f,
                    Circle = 0.2f,
                    Slide = 0.08f,
                    Jump = 0.14f,
                    Crouch = 0.06f,
                    Walk = 0.08f
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.Switch360,
                Title = "kusma 360 switching",
                Group = "switching",
                Kind = ScoreKind.Clear,
                Gun = GunKind.Kusma,
                HalfW = 18f,
                Back = 18f,
                Front = 18f,
                ZoneMin = new Vector2(-15f, -15f),
                ZoneMax = new Vector2(15f, 15f),
                MinDist = 5f,
                MaxDist = 13f,
                Count = 5,
                Move = new Dodge
                {
                    TapMin = 0.18f,
                    TapMax = 0.55f,
                    Long = 0.16f,
                    Circle = 0.18f,
                    Slide = 0.05f,
                    Jump = 0.12f,
                    Crouch = 0.05f,
                    Walk = 0.12f
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.TwoTargets,
                Title = "ar two targets",
                Group = "switching",
                Kind = ScoreKind.Clear,
                Gun = GunKind.AR,
                HalfW = 22f,
                Back = 6f,
                Front = 26f,
                ZoneMin = new Vector2(-18f, 7f),
                ZoneMax = new Vector2(18f, 22f),
                MinDist = 8f,
                MaxDist = 20f,
                Count = 2,
                Spread = 8f,
                Move = new Dodge
                {
                    TapMin = 0.18f,
                    TapMax = 0.9f,
                    Long = 0.25f,
                    Circle = 0.12f,
                    Slide = 0.12f,
                    SlideAny = 0.15f,
                    LongSlide = 0.6f,
                    Crouch = 0.03f,
                    Smooth = true
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.BounceHouse,
                Title = "ar bounce house",
                Group = "switching",
                Kind = ScoreKind.Clear,
                Gun = GunKind.AR,
                HalfW = 22f,
                Back = 6f,
                Front = 26f,
                WallH = 13f,
                ZoneMin = new Vector2(-19f, 4f),
                ZoneMax = new Vector2(19f, 23f),
                MinDist = 6f,
                MaxDist = 19f,
                Count = 4,
                Spread = 6f,
                Move = new Dodge
                {
                    TapMin = 0.2f,
                    TapMax = 0.65f,
                    Long = 0.18f,
                    Circle = 0.14f,
                    Slide = 0.06f,
                    Crouch = 0.04f,
                    LeapScale = 0.8f,
                    Smooth = true
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.YangtseDuo,
                Title = "yangtse duo ts",
                Group = "switching",
                Kind = ScoreKind.Clear,
                Gun = GunKind.Yangtse,
                Dual = true,
                HalfW = 20f,
                Back = 6f,
                Front = 20f,
                ZoneMin = new Vector2(-15f, 6f),
                ZoneMax = new Vector2(15f, 17f),
                MinDist = 7f,
                MaxDist = 15f,
                Count = 2,
                Spread = 9f,
                Move = new Dodge
                {
                    TapMin = 0.16f,
                    TapMax = 0.55f,
                    Long = 0.15f,
                    Circle = 0.15f,
                    Slide = 0.08f,
                    Jump = 0.12f,
                    Crouch = 0.05f,
                    Smooth = true
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.SniperMoving,
                Title = "m2000 far strafes",
                Group = "clicking",
                Kind = ScoreKind.Kills,
                Gun = GunKind.Sniper,
                HalfW = 26f,
                Back = 6f,
                Front = 70f,
                WallH = 10f,
                ZoneMin = new Vector2(-22f, 28f),
                ZoneMax = new Vector2(22f, 66f),
                MinDist = 28f,
                MaxDist = 68f,
                Count = 2,
                Move = new Dodge
                {
                    TapMin = 0.25f,
                    TapMax = 0.9f,
                    Long = 0.25f,
                    Circle = 0.1f,
                    Slide = 0.04f,
                    Jump = 0.1f,
                    Crouch = 0.1f,
                    Walk = 0.25f
                }
            },
            new ScenarioDef
            {
                Id = ScenarioId.Quickscopes,
                Title = "m2000 close quickscopes",
                Group = "clicking",
                Kind = ScoreKind.Kills,
                Gun = GunKind.Sniper,
                HalfW = 18f,
                Back = 18f,
                Front = 18f,
                ZoneMin = new Vector2(-15f, -15f),
                ZoneMax = new Vector2(15f, 15f),
                MinDist = 6f,
                MaxDist = 15f,
                Count = 4,
                Move = new Dodge
                {
                    TapMin = 0.2f,
                    TapMax = 0.7f,
                    Long = 0.2f,
                    Circle = 0.15f,
                    Slide = 0.05f,
                    Jump = 0.12f,
                    Crouch = 0.08f,
                    Walk = 0.15f
                }
            },
            new ScenarioDef
            {
                // kusma at close range over hills and dips: the player strafes fast over them, so it bobs up and
                // down as it goes
                Id = ScenarioId.KusmaUneven,
                Title = "kusma uneven strafes",
                Group = "tracking",
                Kind = ScoreKind.Track,
                Gun = GunKind.Kusma,
                HeadMult = 2f,
                Bumps = true,
                HalfW = 17f,
                Back = 6f,
                Front = 19f,
                ZoneMin = new Vector2(-14f, 4f),
                ZoneMax = new Vector2(14f, 15f),
                MinDist = 5f,
                MaxDist = 10f,
                Move = new Dodge
                {
                    TapMin = 0.16f,
                    TapMax = 0.45f,
                    Long = 0.06f,
                    Circle = 0.14f,
                    Slide = 0.04f,
                    Jump = 0.06f,
                    Crouch = 0.03f,
                    Smooth = true,
                    SideSlides = true
                }
            },
            new ScenarioDef
            {
                // kusma uneven strafes far away, on its own ground: many small hills with holes between them, and
                // a simpler strafe (side to side, now and then a long one, no circles, slides or jumps)
                Id = ScenarioId.KusmaUnevenFar,
                Title = "kusma uneven far strafes",
                Group = "tracking",
                Kind = ScoreKind.Track,
                Gun = GunKind.Kusma,
                HeadMult = 2f,
                FarBumps = true,
                HalfW = 24f,
                Back = 6f,
                Front = 38f,
                ZoneMin = new Vector2(-20f, 18f),
                ZoneMax = new Vector2(20f, 35f),
                MinDist = 20f,
                MaxDist = 32f,
                Move = new Dodge
                {
                    TapMin = 0.28f,
                    TapMax = 0.8f,
                    Long = 0.1f,
                    MinFlip = 0.22f,
                    SmoothChance = 0.2f
                }
            },
            new ScenarioDef
            {
                // three players drifting up and down in the air like yangtse float track, each kill a switch
                Id = ScenarioId.YangtseAirSwitch,
                Title = "yangtse air switching",
                // 2: only the heads, bigger (2.0.1)
                Rules = 2,
                Group = "switching",
                Kind = ScoreKind.Clear,
                Gun = GunKind.Yangtse,
                Dual = true,
                Float = true,
                HalfW = 20f,
                Back = 6f,
                Front = 22f,
                WallH = 14f,
                ZoneMin = new Vector2(-17f, 6f),
                ZoneMax = new Vector2(17f, 19f),
                MinDist = 7f,
                MaxDist = 16f,
                Count = 3,
                Spread = 7f,
                Move = new Dodge { TapMin = 0.22f, TapMax = 0.7f }
            },
            new ScenarioDef
            {
                // fg against two players that strafe on the ground and double jump: real double jumps, recorded
                // and played back as they were (DoubleJumps.cs)
                Id = ScenarioId.FgDoubleJump,
                Title = "fg double jump",
                Group = "clicking",
                Kind = ScoreKind.Kills,
                Gun = GunKind.FG,
                DoubleJump = true,
                HalfW = 24f,
                Back = 6f,
                Front = 26f,
                WallH = 13f,
                ZoneMin = new Vector2(-21f, 5f),
                ZoneMax = new Vector2(21f, 22f),
                MinDist = 8f,
                MaxDist = 20f,
                Count = 2,
                Spread = 7f,
                Move = new Dodge { TapMin = 0.18f, TapMax = 0.5f }
            },
            new ScenarioDef
            {
                // like fireworks flick horizontal: three round pillars ahead. Players come out from behind the middle
                // one one after another, fast, a few at a time, each running straight at full speed to the left or the
                // right pillar and gone behind it. Kill them on the way
                Id = ScenarioId.FgPillars,
                Title = "fg pillar flicks",
                Group = "clicking",
                Kind = ScoreKind.Kills,
                Gun = GunKind.FG,
                Columns = true,
                HalfW = 16f,
                Back = 6f,
                Front = 22f,
                WallH = 9f,
                ZoneMin = new Vector2(-12f, 14f),
                ZoneMax = new Vector2(12f, 17f),
                MinDist = 0f,
                MaxDist = 999f,
                Count = 3,
                Spread = 0f,
                Move = new Dodge()
            },
            new ScenarioDef
            {
                // one player, off to the side of where you aim, close by to mid range, strafing. Killed, it doesn't
                // go away: it runs to another spot in a tenth of a second, unhittable on the way (flick to it again)
                Id = ScenarioId.FgRandom,
                Title = "fg random flicks",
                Group = "clicking",
                Kind = ScoreKind.Kills,
                Gun = GunKind.FG,
                HalfW = 26f,
                Back = 6f,
                Front = 26f,
                ZoneMin = new Vector2(-23f, 1f),
                ZoneMax = new Vector2(23f, 23f),
                MinDist = 5f,
                MaxDist = 15f,
                FlickMin = 15f,
                FlickMax = 70f,
                Teleport = true,
                Move = new Dodge
                {
                    TapMin = 0.25f,
                    TapMax = 0.7f,
                    Long = 0.1f,
                    Walk = 0.05f
                }
            },
            new ScenarioDef
            {
                // one player strafing on the ground right in front of you, closer than yangtse close strafes. Never
                // jumps or slides
                Id = ScenarioId.YangtseSuperClose,
                Title = "yangtse super close strafes",
                Group = "tracking",
                Kind = ScoreKind.Track,
                Gun = GunKind.Yangtse,
                HeadMult = 2f,
                HalfW = 12f,
                Back = 6f,
                Front = 12f,
                ZoneMin = new Vector2(-9f, 1.5f),
                ZoneMax = new Vector2(9f, 8f),
                MinDist = 2.5f,
                MaxDist = 4.5f,
                Move = new Dodge
                {
                    TapMin = 0.2f,
                    TapMax = 0.6f,
                    Long = 0.06f,
                    Circle = 0.1f,
                    Walk = 0.06f,
                    Smooth = true,
                    HoldRange = true
                }
            }
        };

        // the ramp room: the floor climbs this much from the back wall (where you stand) to the front one, where the
        // bot is, so it's always above you
        public const float RampRise = 7.5f;
        public const float RampBack = 5.4f,RampFront = 14.4f;

        // the height of the ramp's floor at a distance in front of the middle of the room
        public static float RampHeight(float z) { return RampRise * (z + RampBack + 0.5f) / (RampBack + RampFront + 1f); }

        // out of the menu and the search for now (the m2000 and sawed off ones); they still play from a saved pick
        public static readonly HashSet<ScenarioId> Unlisted = new HashSet<ScenarioId>
        {
            ScenarioId.SniperMoving, ScenarioId.Quickscopes, ScenarioId.SawedFlat, ScenarioId.SawedRamp,
        };

        public static IEnumerable<ScenarioDef> Listed { get { foreach (var d in All) if (!Unlisted.Contains(d.Id)) yield return d; } }

        public static ScenarioDef Get(ScenarioId id)
        {
            foreach (var d in All) if (d.Id == id) return d;
            return All[0];
        }

        public static List<ScenarioDef> InGroup(string g)
        {
            var l = new List<ScenarioDef>();
            foreach (var d in All) if (d.Group == g) l.Add(d);
            return l;
        }

        // How a scenario is scored, in short tags shown on its page. Matches Trainer.ScoreNow.
        public static List<string> Scoring(ScenarioDef d)
        {
            List<string> lines = new List<string>();
            switch (d.Kind)
            {
            case ScoreKind.Kills:
                lines.Add("100 per kill");
                lines.Add("accuracy penalty");
                break;
            case ScoreKind.Clear:
                lines.Add("100 per kill");
                lines.Add("small accuracy penalty");
                break;
            case ScoreKind.Track:
                lines.Add(Fmt(10f) + " per hit");
                lines.Add("no accuracy penalty");
                break;
            }
            if (Headshots(d))
            {
                lines.Add("headshot multiplier");
            }
            return lines;
        }

        private static string Fmt(float v) { return Mathf.RoundToInt(v).ToString(System.Globalization.CultureInfo.InvariantCulture); }

        private static readonly Dictionary<GunKind, float> headDamage = new Dictionary<GunKind, float>();

        // Headshots do more damage with this gun, so they kill faster. Only matters where players can take more than one hit.
        private static bool HeadDamage(ScenarioDef d)
        {
            if (d.OneShot || (d.Kind != ScoreKind.Kills && d.Kind != ScoreKind.Clear)) return false;
            float m;
            if (!headDamage.TryGetValue(d.Gun, out m))
            {
                var prefab = Game.FindWeapon(WeaponName(d.Gun));
                var w = prefab != null ? prefab.GetComponent<Weapon>() : null;
                if (w == null) return false;
                m = w.headMultiplier;
                headDamage[d.Gun] = m;
            }
            return m > 1f;
        }

        public static string WeaponName(GunKind g)
        {
            return g switch
            {
                GunKind.Click => "Silenzzio",
                GunKind.Sniper => "M2000",
                GunKind.Smith => "Smith Carbine",
                GunKind.Revolver => "Revolver",
                GunKind.FG => "FG4",
                GunKind.Kusma => "Kusma",
                GunKind.Yangtse => "Yangtse",
                GunKind.SawedOff => "Sawed Off",
                GunKind.Havoc => "Havoc",
                GunKind.Shotgun => "Shotgun",
                GunKind.Rocket => "Rocket Launcher",
                GunKind.Flamberge => "Flamberge",
                GunKind.Webley => "Webley",
                GunKind.Lightning => "Prophet",
                GunKind.AR => "AR15",
                _ => "SMG",
            };
        }

        // These play exactly like in a match: normal recoil, spread, fire rate and reloads. They just never run out.
        // The shotguns too, reloads stay on them, they only get a steadier spread.
        public static bool Vanilla(GunKind g)
        {
            return g == GunKind.Sniper || g == GunKind.Smith || g == GunKind.Revolver || g == GunKind.FG || g == GunKind.SawedOff
                   || g == GunKind.Havoc || g == GunKind.Shotgun || g == GunKind.Flamberge || g == GunKind.Webley;
        }

        // Always shown, you need to see the scope and the reloads.
        public static bool AlwaysVisible(GunKind g)
        {
            if (g != GunKind.Sniper && g != GunKind.Smith && g != GunKind.SawedOff && g != GunKind.Havoc)
            {
                return g == GunKind.Lightning;
            }
            return true;
        }

        // The training shotguns and the switching smg: no headshot multiplier, in damage or in score.
        public static bool NoHeadshots(GunKind g) { return g == GunKind.SawedOff || g == GunKind.Havoc || g == GunKind.Shotgun || g == GunKind.Track || g == GunKind.AR; }

        // Tuned (no spread, no reloads, never runs out) but the gun still kicks like it does in a match.
        public static bool KeepsRecoil(GunKind g) { return g == GunKind.AR; }


        // Whether a headshot is worth more here, for the "headshot multiplier" tag and the headshots stat: it scores
        // more (the scenario's own multiplier), or it does more damage so the kill comes quicker.
        public static bool Headshots(ScenarioDef d)
        {
            if (d.HeadMult > 1f && (d.Kind == ScoreKind.Track || d.Kind == ScoreKind.Kills)) return true;
            if (d.Gun == GunKind.Sniper || d.Id == ScenarioId.RevolverPeek || NoHeadshots(d.Gun)) return false;
            return HeadDamage(d);
        }
    }
}
