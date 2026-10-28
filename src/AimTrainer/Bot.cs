// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using UnityEngine;

namespace Strafth.AimTrainer
{
    internal enum MoveMode { Strafe, Circle, Slide }

    internal sealed class Bot
    {
        // A player strafing on the ground at full speed moves 8.5m a second. Bots never go faster on the ground.
        public const float GroundSpeed = 8.5f;
        // How fast a bot gets to the speed it wants on the ground, the same as a player (measured from a recording of
        // the game's speedometer, and the game's own input ramp): turning around, 8.4 to nearly 0 in about 0.05 s,
        // then 90% of full speed the other way after 0.2 s. Letting go, the speed dies off slower (Decel).
        public const float Accel = 15f, Decel = 9f;
        // a stop the way players do it, a tap of the other key: 8.5 to nearly 0 in about 0.05 s (BrakeUntil)
        public const float Brake = 60f;
        public float BrakeUntil;
        // how far ahead of the edge of its zone it turns around: a new distance every strafe, so it doesn't turn
        // at the same invisible line every time
        public float EdgeAhead = 2.2f;
        public GameObject Go;
        public Transform T;
        public PlayerSetup Setup;
        public PlayerHealth Health;
        // its hat, kept so a reused bot keeps the same one
        public GameObject Hat;
        // the outfit and hat settings it was dressed with, so a body only comes back for the same look
        public string Suit,HatName;
        public CharacterController CC;
        public Animator Anim;
        // the animator's parameter names, shared by every bot with the same animator (Trainer.ParamsOf)
        public HashSet<string> Params = NoParams;
        // the animator that picks the arm pose for what's in the hands (PlayerPickup.globalAnimator)
        public Animator Pose;
        public HashSet<string> PoseParams = NoParams;
        public static readonly HashSet<string> NoParams = new HashSet<string>();
        public float MaxHealth;
        public bool Immortal,Dead;
        // hidden for the first few frames after spawning, until the body has its pose and place (see Trainer.Reveal)
        public List<Renderer> Unseen;
        public int ShowFrame;
        public float ShowAt;
        // when it appeared (trainer clock), for the run log
        public float Born;
        // the run log's reaction time: when it came into sight (spawned in view during the run, -1 otherwise), how far
        // from your crosshair it was then, and whether your crosshair has been on it since
        public float SeenAt = -1f,SeenAngle;
        public bool Acquired;
        public float DeadAt,Expire = -1f;
        public Vector2 ZoneMin,ZoneMax;

        public Vector3 Vel,Impact,Wish;
        public float WishSpeed,VY,AnimSpeed,StandHeight;
        public Vector3 StandCenter;
        public bool Grounded = true,Crouch,Sliding,Frozen = true;
        public float CrouchUntil,AirSince;

        public MoveMode Mode;
        public int Sign = 1;
        public Vector3 SegDir;
        public float SegEnd,SegSpeed,Radial,SlideUntil,SlideJumpAt;
        // when it last turned around, for Dodge.MinFlip
        public float LastFlip = -10f;
        public bool SlideJumped,LastHead;
        public int Tier,TargetTier,LeapPhase;
        public float NextAct,HoldZUntil,LeapTravel,LeapVY;
        // revolver leap peeks: it has leapt out from behind its wall
        public bool OutOfCover;


        public const float AirAccel = 0.75f;
        // AirControl for players that jump or slide jump out of their strafing: a player's steering in the air,
        // measured (AirAccel x 4.1 = about 3.1, a quarter of the ground's 15). These can also switch side in the air
        public const float PlayerAir = 4.1f;


        public float JumpAt;


        public bool Climb;

        // smooth strafing (Dodge.Smooth): the way it's heading now, how fast that turns, and whether the next switch
        // of side goes through a step back (1) or forward (-1)
        public Vector3 Heading;
        public float TurnRate = 840f;
        public int TurnVia = 1;
        public bool Switching;
        // this switch of side goes through a short step back or forward (Dodge.SmoothChance)
        public bool SmoothNow;
        // how far from you it spawned (Dodge.HoldRange), 0 until it's known
        public float HomeDist;
        // when its current line strafe started (Dodge.SideSlides only slides out of a running strafe)
        public float SegStart;

        // facing where it's going (into a slide jump) instead of at you
        public bool FaceMove;
        // this slide ends in a jump
        public bool SlideJump;
        // bounce house: one of the two that leap
        public bool Leaper;
        // yangtse float track: gravity and steering in the air against a player's (1 is normal)
        public float Gravity = 1f,AirControl = 1f;
        // yangtse float track: the floor's height where it spawned, to float over
        public float HoverFloor;
        // fg random flicks: the quick run to its next spot after a kill (from, to, when it started and ends), and its
        // hitboxes, off while it runs
        public Vector3 DashFrom,DashTo;
        public float DashStart,DashUntil;
        public Collider[] DashOff;
        // fg double jump: the recorded double jump it's in the middle of (null on the ground), when it started, where
        // from, and the way it goes and its right (the right flipped for a mirrored one)
        public float[] Clip;
        public float ClipStart;
        public Vector3 ClipFrom,ClipH,ClipS;
        // yangtse float track: only its head is drawn and can be hit (HeadOnly.cs); never kept for reuse
        public bool HeadOnly;
        // how the gun it'd carry changes its movement, like a player's: its speed (running, slides, the caps) and its
        // jump (Trainer.MoveOf)
        public float MoveFactor = 1f, JumpFactor = 1f;
        // eased body (Smooth.cs): where the body sits on its root normally, and where it's drawn now
        public Vector3? GraphicsHome;
        public Vector3 SmoothPos;
        // its head bone, and what turns "looking along z" into that bone's rotation (so the head can look at you)
        public Transform HeadBone;
        // the body parts hidden for it (kept hidden every frame)
        public readonly List<Renderer> HiddenParts = new List<Renderer>();
        public Quaternion HeadFix = Quaternion.identity;
        // a slide jump in the air (its speed eases off and its way curves like a player's), when the last one landed,
        // and how fast its way turns in the air (degrees a second, + or -)
        public bool SlideAir;
        // a slide jump faces where it's going until this time (part way through the air), then turns back to you
        public float FaceMoveUntil;
        public float SlideLandAt = -10f, SlideCurve;
        // its second jump has started (for the jump animation)
        public bool ClipJumped;
    }
}
