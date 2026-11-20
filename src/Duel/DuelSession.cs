// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using FishNet;
using FishNet.Object;
using HarmonyLib;
using Strafth.AimTrainer;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using TMPro;
using FishNet.Component.Transforming;
using FishNet.Managing.Timing;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using FishNet.Managing.Client;

namespace Strafth.Duels
{
    // The multiplayer modes (vamp playground, vamp 1v1, instagib, smash) for the players in your game who have
    // STRAFTH. The host (whoever hosts explore mode) runs it: picks the spot, hands out the guns, keeps score,
    // decides kills and when the match is over. Every player builds the arena on their own side, the same way the
    // trainer does, with their own visuals settings.
    //
    // Nobody actually dies. A hit that would kill is turned into a respawn: the victim gets full health back on the
    // spawn point furthest from the others, the killer heals to full. In the vamp modes every hit also heals the
    // shooter, in instagib every hit kills. In vamp 1v1 a kill ends the round instead, and both start over on the
    // next event after a 3 second countdown. Smash has no health at all, see DuelSession.Smash.cs.
    //
    // Players with STRAFTH who aren't playing (vamp 1v1 is for two, the host picks them) spectate: they're in the
    // arena on a spot of their own, nobody sees or hits them. See DuelSession.Watch.cs.
    internal sealed partial class DuelSession : MonoBehaviour
    {
        public static DuelSession I;
        // bumped when the messages change, so players on different versions don't end up in a game together
        private static readonly string Protocol = "6-" + typeof(DuelSession).Assembly.ManifestModule.ModuleVersionId.ToString("N").Substring(0, 8);
        // how long the scores stay up after a match, before everyone goes home
        private const float ResultsTime = 10f;
        // the 3, 2, 1 before a match and between vamp 1v1 rounds
        private const float CountdownTime = 3f;
        // the game counts health in quarters: 4 is 100
        public const float FullHealth = 8f;

        public static bool Active { get { return I != null && I.arena != null; } }
        public bool IsHost { get { return arena != null && host == Net.Me; } }
        public IList<ulong> Roster { get { return roster; } }
        public IList<ulong> Watchers { get { return specs; } }
        // you're watching, not playing
        public bool Spectating { get; private set; }
        // where a duel gun that shows up without a parent is put (see ArenaPatches.ItemStartPrefix)
        public Transform Shelf { get { return arena != null && arena.Root != null ? arena.Root.transform : null; } }
        public bool InArenaSpace(Vector3 world)
        {
            if (arena == null) return false;
            Vector3 l = arena.Local(world);
            Vector3 half = Mode.Space;
            // open arenas: anything flying around over the void counts too
            float pad = Stage.Open ? 30f : 0f;
            return Mathf.Abs(l.x) < half.x + pad && Mathf.Abs(l.z) < half.z + pad
                   && l.y > (Stage.Open ? Stage.KillY - 10f : -5f) && l.y < half.y * 2f + pad;
        }
        // the mode being played (or last played), and the arena and gun of this round
        public ModeDef Mode { get; private set; } = VampMap.Def;
        public Stage Stage { get { return Mode.Stages[Mathf.Clamp(stageIndex, 0, Mode.Stages.Length - 1)]; } }
        private int stageIndex;
        // this match's time limit (seconds) and kills to win, from the host (instagib's are picked in the menu)
        private float timeLimit;
        private int killLimit;

        public static void Limits(ModeDef def, out float time, out int kills)
        {
            time = def.TimeLimit;
            kills = def.KillLimit;
            if (def.Rounds)
            {
                kills = (def.Beam ? Mathf.Clamp(def.RoundsSetting().Value / 5 * 5, 5, 20) : Mathf.Clamp(def.RoundsSetting().Value / 5 * 5, 10, 30));
            }
            if (def.Instagib)
            {
                int value = Cfg.InstagibMinutes.Value;
                time = ((value <= 0) ? 0f : ((float)Mathf.Clamp(value, 5, 30) * 60f));
                kills = Mathf.Clamp(Cfg.InstagibFrags.Value, 20, 50);
            }
        }
        // the match is decided, the scores are showing
        public bool Over { get { return overAt >= 0f; } }
        private float overAt = -1f;
        // host only: the event picked for the whole match, or -1 for random ones
        private int fixedStage = -1;

        // A player's line on the scoreboard. In smash kills are knockouts and deaths are falls.
        internal sealed class Line
        {
            public int Kills,Deaths,Shots,Hits,Lives;
            // gun game: the gun you're on (0 is the first) and assists toward the next one
            public int Level,Assists;
            public float Pct;
            // 0 playing, 1 knocked out and coming back, 2 out of lives
            public int State;


            public readonly int[] GunShots = new int[4];


            public readonly int[] GunHits = new int[4];


            public readonly int[] GunKos = new int[4];


            public readonly float[] GunDealt = new float[4];
        }
        public readonly Dictionary<ulong, Line> Board = new Dictionary<ulong, Line>();

        // the countdown everyone stands still for, while it runs
        public static bool Frozen { get { return I != null && I.arena != null && Time.time < I.countdownEnd; } }
        public float CountdownLeft { get { return countdownEnd - Time.time; } }
        private float countdownEnd = -1f;
        private int countdownTick = -1;

        private Arena arena;
        private ulong host;
        private readonly List<ulong> roster = new List<ulong>();
        private readonly List<ulong> specs = new List<ulong>();
        private readonly Gear gear = new Gear();
        private float nextTend;
        private DuelHud hud;
        private Vector3 specSpot;

        // host: the two players picked for vamp 1v1 in the menu (the rest of the lobby watches)
        public readonly List<ulong> Picks = new List<ulong>();

        // the gun the host spawned for us, waiting to show up on our side
        private int pendingGun = -1;
        private float pendingSince,pendingSeen = -1f,nextGunCheck,lastAskedGun;

        // your own shots, reported to the host for the accuracy column
        private int shots,hits,sentShots = -1,sentHits = -1;
        private float nextReport;

        // host only
        private readonly HashSet<ulong> modded = new HashSet<ulong>();
        private readonly Dictionary<ulong, GameObject> guns = new Dictionary<ulong, GameObject>();
        private readonly List<Weapon> gunWeapons = new List<Weapon>();

        private void RefreshGunList()
        {
            gunWeapons.Clear();
            foreach (var go in guns.Values) { var w = go != null ? go.GetComponent<Weapon>() : null; if (w != null) gunWeapons.Add(w); }
            foreach (var kit in hostKits.Values)
                foreach (var go in kit) { var w = go != null ? go.GetComponent<Weapon>() : null; if (w != null) gunWeapons.Add(w); }
        }
        private readonly Dictionary<ulong, KeyValuePair<ulong, float>> lastHit = new Dictionary<ulong, KeyValuePair<ulong, float>>();
        private readonly Dictionary<ulong, float> fragAt = new Dictionary<ulong, float>();
        private readonly HashSet<ulong> giving = new HashSet<ulong>();
        private float normalHealth = 4f,boardDirtyAt = -1f,nextPrune,lastHello = -10f;
        // right after a duel ends, hits still on their way to the host shouldn't turn into real deaths
        private readonly List<ulong> lastRoster = new List<ulong>();
        private float endedAt = -10f;

        private void Awake()
        {
            I = this;
            SceneManager.activeSceneChanged += OnSceneChanged;
            Net.On("hi", delegate(ulong from, string[] f)
            {
                Net.Send(from, "hey", Protocol, Plugin.Version, RealNames.MineField());
            });
            Net.On("hey", OnHey);
            Net.On("start", OnStart);
            Net.On("gun", delegate(ulong from, string[] f)
            {
                if (FromHost(from) && f.Length != 0)
                {
                    pendingGun = Int(f[0]);
                    pendingSince = Time.time;
                    pendingSeen = -1f;
                }
            });
            Net.On("at", delegate(ulong from, string[] f)
            {
                if (FromHost(from) && Active && f.Length > 1)
                {
                    PlaceRemote(ULong(f[0]), Int(f[1]), (f.Length > 2) ? Int(f[2]) : 0);
                }
            });
            Net.On("spawn", delegate(ulong from, string[] f)
            {
                if (FromHost(from) && f.Length > 1)
                {
                    Respawn(Int(f[0]), ULong(f[1]), (f.Length > 2) ? Float(f[2]) : 0f, (f.Length > 3) ? Int(f[3]) : 0);
                }
            });
            Net.On("frag", delegate(ulong from, string[] f)
            {
                if (FromHost(from) && f.Length != 0 && hud != null)
                {
                    hud.Say("you killed " + Game.NameOf(ULong(f[0])));
                }
            });
            Net.On("board", OnBoard);
            Net.On("end", delegate(ulong from, string[] f)
            {
                if (FromHost(from))
                {
                    Leave(teleportBack: true);
                }
            });
            Net.On("stage", OnStage);
            Net.On("over", delegate(ulong from, string[] f)
            {
                if (FromHost(from) && f.Length != 0)
                {
                    OnOver(ULong(f[0]), (f.Length > 1) ? Int(f[1]) : 0);
                }
            });
            Net.On("home", delegate(ulong from, string[] f)
            {
                if (from == Game.HostSteamId && !Active)
                {
                    Game.JoinVisit();
                    Cover.Show(40f);
                }
            });
            Net.On("box", delegate(ulong from, string[] f)
            {
                if (from == Game.HostSteamId && !InstanceFinder.IsServer && Game.OnStrafthMapScene && Game.JoinVisit())
                {
                    FirstPersonController localPlayer = Game.LocalPlayer;
                    if (localPlayer != null && !Active && !Trainer.Active && !HomeBox.InBox)
                    {
                        HomeBox.Send(localPlayer);
                    }
                }
            });
            Net.On("nostart", delegate(ulong from, string[] f)
            {
                if (from == Game.HostSteamId && !Active)
                {
                    HomeBox.Fallback();
                }
            });
            Net.On("acc", OnAccuracy);
            Net.On("bye", delegate(ulong from, string[] f)
            {
                if (IsHost)
                {
                    RemoveMember(from);
                }
            });
            Net.On("needgun", delegate(ulong from, string[] f)
            {
                if (IsHost && roster.Contains(from) && !Mode.Smash)
                {
                    StartCoroutine(GiveGun(from));
                }
            });
            Net.On("fell", delegate(ulong from, string[] f)
            {
                if (IsHost && roster.Contains(from))
                {
                    HostFell(from);
                }
            });
            Net.On("specs", delegate(ulong from, string[] f)
            {
                if (FromHost(from))
                {
                    ReadSpecs((f.Length != 0) ? f[0] : "");
                }
            });
            SmashAwake();
            BeamAwake();
            NetcodeAwake();
            GunGameAwake();
            MeleeAwake();
        }

        private void OnDestroy()
        {
            SceneManager.activeSceneChanged -= OnSceneChanged;
            if (I == this) I = null;
        }

        private bool FromHost(ulong from) { return arena != null && from == host; }

        private static int Int(string s) { int v; int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v); return v; }
        private static ulong ULong(string s) { ulong v; ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v); return v; }
        // a number from a message: never NaN or infinite, never past a million (a broken or tampered message can't
        // put anyone or anything out of reach)
        private static float Float(string s)
        {
            float v;
            if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || float.IsNaN(v) || float.IsInfinity(v)) return 0f;
            return Mathf.Clamp(v, -1000000f, 1000000f);
        }

        // How many reports of hits a player can send the host: refilled over time, up to a small burst. Hits are
        // worked out on the shooter's side, so this caps what an edited game could claim (more often than the gun
        // can fire, or more beam damage than the beam does).
        private sealed class Budget { public float Left,At; }
        private readonly Dictionary<ulong, Budget> budgets = new Dictionary<ulong, Budget>();

        private float Spend(ulong from, float want, float perSecond, float burst)
        {
            Budget b;
            if (!budgets.TryGetValue(from, out b)) budgets[from] = b = new Budget { Left = burst, At = Time.time };
            b.Left = Mathf.Min(burst, b.Left + (Time.time - b.At) * perSecond);
            b.At = Time.time;
            float got = Mathf.Clamp(want, 0f, b.Left);
            b.Left -= got;
            return got;
        }

        // everyone in the match, players and spectators
        private IEnumerable<ulong> Everyone
        {
            get
            {
                foreach (var id in roster) yield return id;
                foreach (var id in specs) if (!roster.Contains(id)) yield return id;
            }
        }

        // Everyone, put in one list kept for it, for loops that only send (nothing in them may call this again)
        private readonly List<ulong> sendTo = new List<ulong>();
        private List<ulong> SendList()
        {
            sendTo.Clear();
            sendTo.AddRange(roster);
            foreach (var id in specs) if (!roster.Contains(id)) sendTo.Add(id);
            return sendTo;
        }

        private void SendEveryone(string kind, params object[] fields)
        {
            foreach (var id in SendList()) Net.Send(id, kind, fields);
        }

        // ---------------------------------------------------------- lobby

        // Asks everyone in the game whether they have STRAFTH. The answers come back as "hey".
        public void Hello()
        {
            if (Time.unscaledTime - lastHello < 3f) return;
            lastHello = Time.unscaledTime;
            modded.RemoveWhere(id => !Game.InGame(id));
            otherVersion.RemoveWhere(id => !Game.InGame(id));
            foreach (var id in new List<ulong>(asked.Keys)) if (!Game.InGame(id)) asked.Remove(id);
            ModLists.Forget(id => !Game.InGame(id));
            modded.Add(Net.Me);
            foreach (var c in Game.Clients) if (c.PlayerSteamID != Net.Me && Ask(c.PlayerSteamID)) Net.Send(c.PlayerSteamID, "hi");
        }

        // As host, only players whose mod list (the one the game hands out) has STRAFTH on it are asked: a message to
        // anyone else makes Steam set up a connection with them for nothing, and the game freezes for a moment while
        // it does (see ModLists). A player with STRAFTH also tells the host themselves ("hey"), so nobody is missed.
        private static bool Ask(ulong id)
        {
            return !ModLists.Works || !InstanceFinder.IsServer || ModLists.HasStrafth(id);
        }

        public bool HasMod(ulong id) { return id == Net.Me || modded.Contains(id); }

        // Has STRAFTH but another version, so can't play with you.
        public bool OtherVersion(ulong id) { return !HasMod(id) && otherVersion.Contains(id); }

        // only players on the same version can play together
        private void OnHey(ulong from, string[] f)
        {
            if (f.Length > 2) RealNames.Told(from, f[2]);
            // a STRAFTH player in your STRAFTH visit goes to the box too (in your own explore mode they stay put)
            if (InstanceFinder.IsServer && Game.OnStrafthMap && from != Net.Me) Net.Send(from, "box");
            bool sameProtocol = f.Length != 0 && f[0] == Protocol;
            if (sameProtocol ? (modded.Add(from) | otherVersion.Remove(from)) : (otherVersion.Add(from) | modded.Remove(from)))
            {
                Plugin.Log.LogInfo(Game.NameOf(from) + " has STRAFTH" + ((f.Length > 1) ? (" " + f[1]) : "") + (sameProtocol ? "" : ", another version"));
                if (Shell.IsOpen)
                {
                    Shell.I.Rebuild();
                }
            }
        }

        private readonly HashSet<ulong> otherVersion = new HashSet<ulong>();
        private readonly Dictionary<ulong, int> asked = new Dictionary<ulong, int>();
        private float nextAsk;

        // Keeps asking the players in your game who haven't answered yet, so nobody is missed when a message gets
        // lost or they were still joining: every 2 seconds at first, then every 15. On the other side, a player
        // with STRAFTH tells the host they have it every few seconds after joining.
        private void TickHello()
        {
            if (Time.unscaledTime < nextAsk)
            {
                return;
            }
            nextAsk = Time.unscaledTime + 2f;
            if (InstanceFinder.IsServer)
            {
                // the first message to a player opens a channel, which holds the game up for a moment: not during a take
                if (!Net.Quiet) return;
                foreach (ClientInstance client in Game.Clients)
                {
                    ulong playerSteamID = client.PlayerSteamID;
                    if (playerSteamID != Net.Me && playerSteamID != 0L && !modded.Contains(playerSteamID) && !otherVersion.Contains(playerSteamID) && Ask(playerSteamID))
                    {
                        asked.TryGetValue(playerSteamID, out var tries);
                        asked[playerSteamID] = tries + 1;
                        if (tries < 10 || tries % 8 == 0)
                        {
                            Net.Send(playerSteamID, "hi");
                        }
                        if (tries == 10)
                        {
                            Plugin.Log.LogInfo("No answer from " + Game.NameOf(playerSteamID) + ", they probably don't have STRAFTH.");
                        }
                    }
                }
                return;
            }
            ulong hostSteamId = Game.HostSteamId;
            if (hostSteamId != 0L && hostSteamId != Net.Me && Game.InGame(hostSteamId))
            {
                asked.TryGetValue(hostSteamId, out var tries);
                // not during a take either (see Net.Quiet): right after joining you aren't in one yet
                if (tries < 6 && Net.Quiet)
                {
                    asked[hostSteamId] = tries + 1;
                    Net.Send(hostSteamId, "hey", Protocol, Plugin.Version, RealNames.MineField());
                }
            }
        }

        // Whether you can start one: from the main menu (it opens a map first, your lobby comes along) or in explore mode.
        public static bool CanHost(out string why)
        {
            why = null;
            if (Game.InMainMenu) return Game.CanEnterExplore(out why);
            if (!InstanceFinder.IsServer || !Game.InExploration) { why = "go back to the main menu, or host a map in explore mode"; return false; }
            if (Game.LocalPlayer == null) { why = "spawn in first"; return false; }
            return true;
        }

        // Who would play and who would watch if the host started this mode now, for the menu and for the start.
        public void Split(ModeDef def, List<ulong> players, List<ulong> watchers)
        {
            players.Clear();
            watchers.Clear();
            var ready = new List<ulong> { Net.Me };
            foreach (var c in Game.Clients)
                if (c.PlayerSteamID != Net.Me && modded.Contains(c.PlayerSteamID) && !ready.Contains(c.PlayerSteamID)) ready.Add(c.PlayerSteamID);
            if (def.Spectators)
            {
                // the host's picks first, the rest of the lobby fills in
                Picks.RemoveAll(id => !ready.Contains(id));
                foreach (var id in Picks) if (players.Count < def.MaxPlayers) players.Add(id);
            }
            foreach (var id in ready)
            {
                if (players.Contains(id)) continue;
                if (players.Count < def.MaxPlayers) players.Add(id);
                else watchers.Add(id);
            }
        }

        // The host picks who plays vamp 1v1: a click on a watcher swaps them in for the player picked longest ago.
        public void TogglePick(ulong id)
        {
            var players = new List<ulong>();
            var watchers = new List<ulong>();
            Split(Vamp1v1Maps.Def, players, watchers);
            if (players.Contains(id))
            {
                // taking someone out only makes sense when someone else is waiting
                if (watchers.Count == 0) return;
                Picks.Clear();
                foreach (var p in players) if (p != id) Picks.Add(p);
                Picks.Add(watchers[0]);
                return;
            }
            Picks.Clear();
            Picks.AddRange(players);
            if (Picks.Count >= 2) Picks.RemoveAt(0);
            Picks.Add(id);
        }

        // ---------------------------------------------------------- starting

        private string[] lateStart;
        private ulong lateFrom;
        private float lateUntil;
        private DuelMode? pendingMode;
        private bool pendingLeftMenu;
        private float pendingUntil,pendingStartAt = -1f;
        // the players already told to put the cover up
        private readonly HashSet<ulong> homed = new HashSet<ulong>();

        public void HostStart(DuelMode mode)
        {
            if (Ban.Stop()) return;
            if (!CanHost(out var why))
            {
                Game.Notify(why);
                return;
            }
            Lobby.MakeRoom();
            if (Shell.IsOpen)
            {
                Shell.I.Close(byUser: false);
            }
            if (Game.InMainMenu)
            {
                if (!Game.EnterExplore())
                {
                    return;
                }
                pendingMode = mode;
                pendingUntil = Time.unscaledTime + 90f;
                pendingStartAt = -1f;
                pendingLeftMenu = false;
                homed.Clear();
                homed.Add(Net.Me);
                foreach (ClientInstance client in Game.Clients)
                {
                    if (client.PlayerSteamID != Net.Me && modded.Contains(client.PlayerSteamID) && homed.Add(client.PlayerSteamID))
                    {
                        Net.Send(client.PlayerSteamID, "home");
                    }
                }
                Cover.Show(95f);
            }
            else
            {
                StartNow(mode);
            }
        }

        private void TickPending()
        {
            if (lateStart != null)
            {
                if (Time.unscaledTime > lateUntil) { Net.Send(lateFrom, "bye"); lateStart = null; HomeBox.Fallback(); }
                else if (Game.LocalPlayer != null) { var f = lateStart; lateStart = null; OnStart(lateFrom, f); }
            }
            if (pendingMode == null) return;
            string why;
            if (!Game.InMainMenu) pendingLeftMenu = true;
            // back in the menu after the map, or taking too long: forget it
            if (Time.unscaledTime > pendingUntil || (Game.InMainMenu && pendingLeftMenu))
            {
                if (!Game.InMainMenu) Game.Notify("it didn't start");
                pendingMode = null;
                NoStart();
                return;
            }
            if (Game.InMainMenu || !CanHost(out why)) { pendingStartAt = -1f; return; }
            if (pendingStartAt < 0f)
            {
                // the others need to load in and answer: at least 3 seconds, at most 15
                pendingStartAt = Time.unscaledTime;
                lastHello = -10f;
                Hello();
                return;
            }
            float waited = Time.unscaledTime - pendingStartAt;
            // anyone with the mod we didn't know about in the menu gets the cover once they're in
            foreach (var c in Game.Clients)
                if (c.PlayerSteamID != Net.Me && HasMod(c.PlayerSteamID) && Game.PlayerOf(c.PlayerSteamID) != null && homed.Add(c.PlayerSteamID))
                    Net.Send(c.PlayerSteamID, "home");
            if (waited < 3f) return;
            if (waited < 15f)
            {
                if (waited - Mathf.Floor(waited) < Time.unscaledDeltaTime) { lastHello = -10f; Hello(); }
                foreach (var c in Game.Clients)
                    if (c.PlayerSteamID != Net.Me && (!HasMod(c.PlayerSteamID) || Game.PlayerOf(c.PlayerSteamID) == null)) return;
            }
            var mode = pendingMode.Value;
            pendingMode = null;
            StartNow(mode);
        }

        // It didn't start: you and everyone told to wait for it go to the box.
        private void NoStart()
        {
            foreach (var id in homed) if (id != Net.Me) Net.Send(id, "nostart");
            homed.Clear();
            HomeBox.Fallback();
        }

        private void StartNow(DuelMode mode)
        {
            ModeDef modeDef = ModeDef.Get(mode);
            // instagib with its "bounce" option: the bounce mode (sent as its own mode, so older versions play it too)
            if (modeDef == InstagibMaps.Def && Cfg.InstagibBounce.Value) modeDef = InstagibMaps.BounceDef;
            if (Active)
            {
                Leave(teleportBack: false);
            }
            if (Trainer.I != null && Trainer.I.InArena)
            {
                Trainer.I.LeaveArena(teleportBack: true);
            }
            List<ulong> players = new List<ulong>();
            List<ulong> watchers = new List<ulong>();
            Split(modeDef, players, watchers);
            if (players.Count < 2 && ((modeDef.Rounds && !modeDef.Beam) || modeDef.Smash))
            {
                Game.Notify(modeDef.Name + " needs a second player with strafth");
                NoStart();
                return;
            }
            fixedStage = -1;
            int stage;
            if (modeDef.Rounds)
            {
                string wanted = Vamp1v1Maps.Renamed(Cfg.Event.Value);
                for (int i = 0; i < modeDef.Stages.Length; i++)
                {
                    if (string.Equals(modeDef.Stages[i].Name, wanted, StringComparison.OrdinalIgnoreCase))
                    {
                        fixedStage = i;
                    }
                }
                if (modeDef.Stages.Length == 1)
                {
                    fixedStage = 0;
                }
                eventBag.Clear();
                stage = ((fixedStage >= 0) ? fixedStage : UnityEngine.Random.Range(0, modeDef.Stages.Length));
                if (fixedStage < 0)
                {
                    RefillEvents(modeDef.Stages.Length, stage, withCurrent: false);
                }
            }
            else
            {
                stage = modeDef.PickedStage();
            }
            GameObject prefab = Game.CharacterPrefab();
            PlayerHealth prefabHealth = ((prefab != null) ? prefab.GetComponent<PlayerHealth>() : null);
            if (prefabHealth != null && prefabHealth.health > 0f)
            {
                normalHealth = prefabHealth.health;
            }
            Arena.GroundStyle(Game.LocalPlayer, out var layer, out var tag);
            Vector3 at = Arena.FindSpace(modeDef.Space);
            List<ulong> everyone = new List<ulong>(players);
            everyone.AddRange(watchers);
            Limits(modeDef, out var time, out var kills);
            matchNetcode = false;
            string gunList = (modeDef.GunGame ? GunGame.Resolve(GunGame.Picked()) : "");
            int demotion = ((modeDef.GunGame && Cfg.GunGameDemotion.Value) ? 1 : 0);
            Net.SendAll(everyone, "start", at.x, at.y, at.z, layer, tag, string.Join(",", players), (int)modeDef.Id, stage, string.Join(",", watchers), PickVariants(), time, kills, TeamsFor(modeDef, players), 0, gunList, demotion);
            StartCoroutine(HostSetup());
        }

        private void OnStart(ulong from, string[] f)
        {
            if (Ban.Banned || f.Length < 6 || from != Game.HostSteamId)
            {
                return;
            }
            List<ulong> players = new List<ulong>();
            string[] ids = f[5].Split(',');
            for (int i = 0; i < ids.Length; i++)
            {
                ulong id = ULong(ids[i]);
                if (id != 0L)
                {
                    players.Add(id);
                }
            }
            List<ulong> watchers = new List<ulong>();
            if (f.Length > 8)
            {
                ids = f[8].Split(',');
                for (int j = 0; j < ids.Length; j++)
                {
                    ulong id = ULong(ids[j]);
                    if (id != 0L)
                    {
                        watchers.Add(id);
                    }
                }
            }
            int mySlot = players.IndexOf(Net.Me);
            if (mySlot < 0 && !watchers.Contains(Net.Me))
            {
                HomeBox.Fallback();
                return;
            }
            FirstPersonController localPlayer = Game.LocalPlayer;
            if (localPlayer == null)
            {
                lateStart = f;
                lateFrom = from;
                lateUntil = Time.unscaledTime + 20f;
                return;
            }
            lateStart = null;
            if (Active)
            {
                Leave(teleportBack: false);
            }
            if (Trainer.I != null && Trainer.I.InArena)
            {
                Trainer.I.LeaveArena(teleportBack: true);
            }
            host = from;
            Mode = ModeDef.Get((f.Length > 6) ? ((DuelMode)Int(f[6])) : DuelMode.Vamp);
            stageIndex = ((f.Length > 7) ? Mathf.Clamp(Int(f[7]), 0, Mode.Stages.Length - 1) : 0);
            gear.Tuned = Stage.Tuned;
            gear.ShowAlways = Stage.ShowAlways;
            overAt = -1f;
            roster.Clear();
            roster.AddRange(players);
            specs.Clear();
            specs.AddRange(watchers);
            Spectating = mySlot < 0;
            Board.Clear();
            foreach (ulong item in players)
            {
                Board[item] = new Line
                {
                    Lives = Mode.Lives
                };
            }
            shots = (hits = 0);
            sentShots = (sentHits = -1);
            for (int k = 0; k < 4; k++)
            {
                gunShots[k] = (gunHits[k] = 0);
            }
            pendingGun = -1;
            nextGunCheck = Time.time + 5f;
            startedAt = Time.time;
            nextScan = 0f;
            graceUntil = -1f;
            fellSent = false;
            SmashReset();
            ResetCallouts();
            ResetBoost(Mode.Bounce);
            Gear.DropHeld(localPlayer);
            ReadVariants((f.Length > 9) ? f[9] : null);
            timeLimit = ((f.Length > 10) ? Float(f[10]) : Mode.TimeLimit);
            killLimit = ((f.Length > 11) ? Int(f[11]) : Mode.KillLimit);
            ReadTeams((f.Length > 12) ? f[12] : null);
            matchNetcode = false;
            if (Mode.GunGame)
            {
                GunGame.Load((f.Length > 14) ? f[14] : null);
            }
            MeleeReset();
            LauncherReset();
            ggMelee = Mode.GunGame && f.Length > 15 && f[15] == "1";
            arena = new Arena(new Vector3(Float(f[0]), Float(f[1]), Float(f[2])), Int(f[3]), f[4]);
            if (!BuildStage())
            {
                return;
            }
            try
            {
                Skies.Apply(Cfg.Sky.Value);
                if (Spectating)
                {
                    GoWatch(localPlayer);
                }
                else
                {
                    SpawnAt(localPlayer, StartSpawn(Net.Me));
                }
                PlaceOthers();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("Duel start failed: " + ex);
                Game.Notify("the match failed to start, check the log");
                Leave(teleportBack: true);
                return;
            }
            Cover.Hide();
            gear.ApplyViewmodel(localPlayer);
            if (hud == null)
            {
                hud = new DuelHud(this);
            }
            hud.Show(on: true);
            if (Spectating)
            {
                hud.Say("you're spectating");
            }
            else if (ggMelee)
            {
                hud.Say(PageUI.KeyLabel(Cfg.GunGameKeys[1].Value.MainKey) + " for your stylus, a stylus kill sends them back a gun");
            }
            StartCountdown();
            if (Shell.IsOpen)
            {
                Shell.I.Close(byUser: false);
            }
        }

        private bool BuildStage()
        {
            try
            {
                Stage.Build(arena);
                if (Stage.Movers != null)
                {
                    Mover[] movers = Stage.Movers;
                    foreach (Mover mover in movers)
                    {
                        arena.Mover(mover.Min, mover.Max, mover.At);
                    }
                }
                if (BoostOn && !Stage.Open && !arena.Roofed && arena.HasExtent)
                {
                    Bounds extent = arena.Extent;
                    arena.Invisible(new Vector3(extent.min.x, extent.max.y, extent.min.z), new Vector3(extent.max.x, extent.max.y + 1f, extent.max.z));
                }
                screen = null;
                if (Mode.Rounds)
                {
                    float edge = Stage.Half.x + (Stage.Open ? 6f : 1f);
                    float y = (Stage.Open ? (Stage.KillY + 2f) : (-0.5f));
                    float y2 = (Stage.Open ? 14f : (Stage.Half.y * 2f));
                    screen = arena.Panel(new Vector3(0f - edge, y, -0.3f), new Vector3(edge, y2, 0.3f));
                    screen.SetActive(value: false);
                }
                // the floor and wall materials are made once per match, a new stage reuses them
                if (arena.Floor == null) arena.ApplyLook();
                else arena.SetMaterials(arena.Floor, arena.Wall);
                Dressing.Pads(arena, Stage.Pads);
                specSpot = Dressing.SpectatorSpot(arena, !arena.Roofed || Spectating);
                Physics.SyncTransforms();
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("Duel arena failed: " + ex);
                Game.Notify("the arena failed to load, check the log");
                Cover.Hide();
                Leave(teleportBack: true);
                HomeBox.Fallback();
                return false;
            }
        }

        // 3, 2, 1: nobody moves or shoots until it's done (see Frozen), and the host counts no hits.
        private void StartCountdown()
        {
            // after the loading screen has faded out, when there is one
            countdownEnd = Time.time + Cover.Left + CountdownTime;
            countdownTick = 4;
            if (screen != null) screen.SetActive(true);
            var p = Game.LocalPlayer;
            if (p != null) Gear.StopPush(p.GetComponent<CustomAddForce>());
        }

        private void TickCountdown()
        {
            if (countdownTick < 0)
            {
                return;
            }
            float left = countdownEnd - Time.time;
            int whole = Mathf.CeilToInt(left);
            if (left > 0f)
            {
                if (whole >= 1 && whole < countdownTick)
                {
                    countdownTick = whole;
                    Sounds.Tick();
                }
                return;
            }
            countdownTick = -1;
            if (screen != null)
            {
                screen.SetActive(value: false);
            }
            Sounds.Go();
            CallFight();
        }

        // During the countdown: the game counts as paused (no shooting), the cursor stays locked.
        public static void CountdownCursor(PauseManager pm)
        {
            if (!Frozen || Shell.IsOpen || TrainerPatches.PauseMenuOpen(pm)) return;
            pm.pause = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Once the host's own arena is up: a gun for everyone and full duel health.
        private IEnumerator HostSetup()
        {
            float until = Time.time + 3f;
            while (arena == null && Time.time < until)
            {
                yield return null;
            }
            graceUntil = Time.time + 3f + 0.2f;
            yield return new WaitForSeconds(0.5f);
            if (!IsHost)
            {
                yield break;
            }
            if (Mode.Smash)
            {
                StartCoroutine(HostKits());
            }
            else
            {
                ulong[] players = roster.ToArray();
                foreach (ulong id in players)
                {
                    yield return GiveGun(id);
                }
            }
            if (ggMelee)
            {
                StartCoroutine(HostKnives());
            }
            foreach (ulong item in roster)
            {
                SetHealth(item, Mode.Smash ? 4000f : MaxHealth);
            }
            foreach (ulong spec in specs)
            {
                SetHealth(spec, MaxHealth);
            }
            SendBoard();
            if (Mode.GunGame)
            {
                ulong[] players2 = roster.ToArray();
                foreach (ulong id in players2)
                {
                    PrepareNext(id);
                }
            }
        }

        private IEnumerator GiveGun(ulong id)
        {
            if (regearing || !giving.Add(id)) yield break;
            try { yield return SpawnGun(id); }
            finally { giving.Remove(id); }
        }

        private IEnumerator SpawnGun(ulong id)
        {
            GameObject old;
            if (guns.TryGetValue(id, out old)) { guns.Remove(id); Gear.Despawn(old); }
            string weapon = Stage.Weapon;
            int level = LevelOf(id);
            GameObject prefab;
            if (Mode.GunGame) { weapon = GunGame.NameAt(level); prefab = GunGame.Prefab(level); }
            else prefab = Game.FindWeapon(weapon);
            if (prefab == null || arena == null) { Game.Notify("could not find the " + weapon.ToLowerInvariant()); yield break; }
            int idx = roster.IndexOf(id);
            Vector3 at = arena.World(Stage.Spawns[Mathf.Max(0, idx) % Stage.Spawns.Length]) + Vector3.up;
            GameObject go;
            try
            {
                go = Object.Instantiate(prefab, at, Quaternion.identity, arena.Root.transform);
                InstanceFinder.ServerManager.Spawn(go);
            }
            catch (Exception e) { Plugin.Log.LogError("Duel gun spawn failed: " + e); yield break; }
            var nob = go.GetComponent<NetworkObject>();
            for (int i = 0; i < 90 && go != null && nob != null && !nob.IsSpawned; i++) yield return null;
            if (go == null || nob == null || !IsHost) yield break;
            guns[id] = go;
            RefreshGunList();
            Gear.SetVolume(go.GetComponent<Weapon>());
            // everyone's copy of the gun should be set up before it's picked up, or it ends up hanging off the hand
            yield return new WaitForSeconds(0.5f);
            if (go == null || !IsHost) yield break;
            // the round moved on to another gun meanwhile: the new round hands out its own
            if (Mode.GunGame ? LevelOf(id) != level : Stage.Weapon != weapon) { if (guns.TryGetValue(id, out old) && old == go) guns.Remove(id); Gear.Despawn(go); RefreshGunList(); yield break; }
            Net.Send(id, "gun", nob.ObjectId);
        }

        private bool regearing;

        // A round on another gun: the new guns are made for everyone at once and handed out in the same frame,
        // the old ones go a moment after, once they've been put down.
        private IEnumerator RegearAll(int next)
        {
            regearing = true;
            var old = new List<GameObject>();
            try
            {
                // a gun handed out right now finishes first, and the host's own rebuild lands next frame
                float wait = Time.time + 3f;
                while (giving.Count > 0 && Time.time < wait) yield return null;
                yield return new WaitForSeconds(0.1f);
                if (!IsHost || arena == null || stageIndex != next) yield break;
                var st = Mode.Stages[next];
                var prefab = Game.FindWeapon(st.Weapon);
                if (prefab == null) { Game.Notify("could not find the " + st.Weapon.ToLowerInvariant()); yield break; }
                old.AddRange(guns.Values);
                guns.Clear();
                var made = new Dictionary<ulong, NetworkObject>();
                foreach (var id in roster)
                {
                    int idx = roster.IndexOf(id);
                    try
                    {
                        var go = Object.Instantiate(prefab, arena.World(st.Spawns[idx % st.Spawns.Length]) + Vector3.up, Quaternion.identity, arena.Root.transform);
                        InstanceFinder.ServerManager.Spawn(go);
                        var nob = go.GetComponent<NetworkObject>();
                        if (nob != null) { made[id] = nob; guns[id] = go; }
                    }
                    catch (Exception e) { Plugin.Log.LogError("Duel gun spawn failed: " + e); }
                }
                for (int i = 0; i < 90; i++)
                {
                    bool all = true;
                    foreach (var nob in made.Values) if (nob != null && !nob.IsSpawned) all = false;
                    if (all) break;
                    yield return null;
                }
                RefreshGunList();
                foreach (var go in guns.Values) if (go != null) Gear.SetVolume(go.GetComponent<Weapon>());
                yield return new WaitForSeconds(0.5f);
                if (!IsHost || stageIndex != next) yield break;
                foreach (var kv in made) if (kv.Value != null) Net.Send(kv.Key, "gun", kv.Value.ObjectId);
            }
            finally { regearing = false; }
            yield return new WaitForSeconds(1f);
            foreach (var go in old) Gear.Despawn(go);
        }

        // ---------------------------------------------------------- every frame

        private void Update()
        {
            TickHello();
            if (arena == null)
            {
                TickPending();
                return;
            }
            Arena.Tick();
            FarView.Limit();
            FirstPersonController localPlayer = Game.LocalPlayer;
            if (localPlayer == null && IsHost)
            {
                HostEnd();
                return;
            }
            if (localPlayer == null || !Game.InSession(host))
            {
                Leave(teleportBack: false);
                return;
            }
            if (PauseManager.BetweenRounds)
            {
                PauseManager.BetweenRounds = false;
            }
            TickCountdown();
            TickCallouts();
            TickMovers(localPlayer);
            // playing: in the match and not knocked out in smash; everyone else watches
            bool playing = !Spectating && !SmashDown;
            if (playing)
            {
                CheckFall(localPlayer);
            }
            else
            {
                KeepWatching(localPlayer);
            }
            SendPose(localPlayer);
            if (playing)
            {
                gear.Maintain(localPlayer);
                TakePendingGun(localPlayer);
                CheckGun(localPlayer);
                TickPads(localPlayer);
            }
            if (Mode.OneShot || Spectating)
            {
                HudLock.Force(localPlayer);
            }
            if (Mode.Smash)
            {
                SmashTick(localPlayer);
            }
            // instagib: the smith reloads by itself once its shot is fired
            if (Mode.Instagib && !Spectating)
            {
                ReloadIfEmpty(gear != null ? gear.RightW : null);
            }
            if (Mode.GunGame)
            {
                MeleeTick(localPlayer);
                LauncherTick(localPlayer);
            }
            else
            {
                TickOutCam(localPlayer);
            }
            TickBoost(localPlayer);
            TickBeam(localPlayer);
            shields.Tick();
            if (Time.time >= nextReport)
            {
                nextReport = Time.time + 0.5f;
                if (shots != sentShots || hits != sentHits)
                {
                    sentShots = shots;
                    sentHits = hits;
                    Net.Send(host, "acc", shots, hits, string.Join("_", gunShots), string.Join("_", gunHits));
                }
            }
            if (IsHost)
            {
                HostTick();
            }
            if (Time.time >= nextGuard)
            {
                nextGuard = Time.time + 0.2f;
                Guard();
            }
            if (Time.time >= nextTend)
            {
                nextTend = Time.time + 0.5f;
                TendOthers();
                Bodies.SweepHats(arena);
            }
            if (hud != null)
            {
                hud.Update();
            }
        }

        private void LateUpdate()
        {
            // after every Update: the arena never keeps the home screen's 90 fps cap
            ArenaPatches.FrameCap();
            if (arena != null)
            {
                KeepPlaced();
                if (Mode.Smash)
                {
                    SmashLateUpdate();
                }
                else
                {
                    KeepOutCam();
                }
                ApplyPoses();
                DrawBeams();
                if (hud != null)
                {
                    hud.TickHitNumbers();
                }
            }
        }

        private float nextGuard;
        private bool fellSent;

        // Out over the walls or through the floor. A closed room just puts you back on a spawn. Off an open arena
        // it's a death: the round in vamp 1v1 (the host decides), a lost life in smash.
        private void CheckFall(FirstPersonController p)
        {
            if (ModeLocks.AdminFlying)
            {
                return;
            }
            Vector3 l = arena.Local(p.transform.position);
            if (Mode.Smash)
            {
                SmashBlastCheck(p, l);
            }
            else if (!Stage.Open)
            {
                if (l.y < -10f)
                {
                    SpawnAt(p, Mathf.Max(0, roster.IndexOf(Net.Me)) % Stage.Spawns.Length);
                }
            }
            else if (l.y > Stage.KillY)
            {
                fellSent = false;
            }
            else if (fellSent && l.y < Stage.KillY - 40f)
            {
                fellSent = false;
                SpawnAt(p, Mathf.Max(0, roster.IndexOf(Net.Me)) % Stage.Spawns.Length);
            }
            else if (!fellSent && !Over)
            {
                fellSent = true;
                if (Mode.Rounds)
                {
                    Net.Send(host, "fell");
                }
                else
                {
                    SpawnAt(p, Mathf.Max(0, roster.IndexOf(Net.Me)) % Stage.Spawns.Length);
                }
            }
        }

        // A jump pad under you launches you, once per landing on it.
        private float padReadyAt;

        private void TickPads(FirstPersonController p)
        {
            var pads = Stage.Pads;
            if (pads == null || Frozen || Time.time < padReadyAt) return;
            Vector3 l = arena.Local(p.transform.position);
            foreach (var pad in pads)
            {
                if (Mathf.Abs(l.x - pad.Center.x) > pad.Half.x || Mathf.Abs(l.z - pad.Center.z) > pad.Half.y) continue;
                if (l.y < pad.Center.y - 0.3f || l.y > pad.Center.y + 1.2f) continue;
                Knock.Launch(p, pad.Launch, true);
                padReadyAt = Time.time + 0.6f;
                Sounds.Tick();
                return;
            }
        }

        // The host spawned our gun, it shows up here a moment later. Once it's here and set up, it goes in our hand.
        private void TakePendingGun(FirstPersonController p)
        {
            if (pendingGun < 0)
            {
                return;
            }
            if (Time.time - pendingSince > 10f)
            {
                pendingGun = -1;
                return;
            }
            ClientManager clientManager = InstanceFinder.ClientManager;
            if (clientManager == null || !clientManager.Objects.Spawned.TryGetValue(pendingGun, out var value) || value == null)
            {
                return;
            }
            if (pendingSeen < 0f)
            {
                pendingSeen = Time.time;
            }
            if (Time.time - pendingSeen < 0.15f)
            {
                return;
            }
            PlayerPickup component = p.GetComponent<PlayerPickup>();
            GameObject gameObject = value.gameObject;
            if (component == null || gameObject.GetComponent<Weapon>() == null)
            {
                pendingGun = -1;
                return;
            }
            pendingGun = -1;
            if (ggMelee)
            {
                PutKnifeAway(component);
            }
            Gear.DropHeld(p);
            gear.Forget();
            gear.HideNew(gameObject);
            if (!Mode.GunGame)
            {
                Trainer.SetUpWeapon(gameObject.GetComponent<Weapon>(), Stage.Gun);
            }
            else if (GunGame.IsImpetus(gameObject.GetComponent<Weapon>()))
            {
                GunGame.Gild(gameObject);
            }
            gear.Set(gameObject, right: true);
            if (!Gear.Equip(component, gameObject, right: true))
            {
                Game.Notify("could not put the gun in your hand, check the log");
            }
            gear.ApplyViewmodel(p);
            GunTaken(gameObject);
        }

        // If the gun is gone from your hand, ask the host for a new one.
        private void CheckGun(FirstPersonController p)
        {
            if (Mode.Smash || Time.time < nextGunCheck || pendingGun >= 0) return;
            nextGunCheck = Time.time + 1f;
            var pickup = p.GetComponent<PlayerPickup>();
            if (pickup == null) return;
            if (gear.Right != null && pickup.sync___get_value_objInHand() == gear.Right) return;
            if (Time.time - lastAskedGun < 4f) return;
            lastAskedGun = Time.time;
            Net.Send(host, "needgun");
        }

        private void HostTick()
        {
            foreach (var w in gunWeapons)
                if (w != null && w.sync___get_value_currentAmmo() < 500) w.sync___set_value_currentAmmo(1000, true);
            if (Time.time >= nextPrune)
            {
                nextPrune = Time.time + 1f;
                foreach (var id in roster.ToArray()) if (!Game.InSession(id)) RemoveMember(id);
                foreach (var id in specs.ToArray()) if (!Game.InSession(id)) RemoveMember(id);
            }
            if (Mode.Smash) HostSmashTick();
            if (boardDirtyAt >= 0f && Time.time >= boardDirtyAt) SendBoard();
            if (Over)
            {
                if (Time.time - overAt > ResultsTime) HostEnd();
            }
            else if (timeLimit > 0f && Time.time - startedAt >= timeLimit + CountdownTime) EndMatch(Leader());
        }

        // The other players on your side: their guns play at your gun volume (or not at all in the vamp modes) and
        // leave no blood, and they get the outline from your visuals settings.
        private readonly List<PlayerSetup> outlined = new List<PlayerSetup>();
        private readonly HashSet<Weapon> tended = new HashSet<Weapon>();
        private float nextScan,startedAt;
        private bool lastOutline;

        // Looking through every gun and player is the expensive part: often in the first seconds while guns are
        // handed out, then every few seconds for a gun that was handed out again. Each one is set up only once.
        private void TendOthers()
        {
            bool outlines = Cfg.Outlines.Value || TeamsOn;
            if (outlines != lastOutline)
            {
                lastOutline = outlines;
                if (!outlines)
                {
                    ClearOutlines();
                }
                nextScan = 0f;
            }
            if (Time.time < nextScan)
            {
                return;
            }
            nextScan = Time.time + ((Time.time - startedAt < 10f) ? 0.5f : 3f);
            Weapon[] weapons = UnityEngine.Object.FindObjectsOfType<Weapon>();
            foreach (Weapon weapon in weapons)
            {
                if (!tended.Contains(weapon))
                {
                    PlayerHealth holder = HolderOf(weapon);
                    if (!((holder != null) ? (!IsMember(holder)) : (!InArenaSpace(weapon.transform.position))))
                    {
                        tended.Add(weapon);
                        Gear.SetVolume(weapon);
                        Gear.Bloodless(weapon);
                        MuteIfEnemy(weapon);
                        if (Mode.GunGame && GunGame.IsImpetus(weapon)) GunGame.Gild(weapon.gameObject);
                    }
                }
            }
            if (!outlines)
            {
                return;
            }
            PlayerPickup[] pickups = UnityEngine.Object.FindObjectsOfType<PlayerPickup>();
            foreach (PlayerPickup playerPickup in pickups)
            {
                PlayerSetup setup = playerPickup.GetComponent<PlayerSetup>();
                if (!(setup == null) && !outlined.Contains(setup))
                {
                    PlayerHealth ph = playerPickup.GetComponent<PlayerHealth>();
                    if (IsMember(ph) && Game.SteamOf(ph) != Net.Me)
                    {
                        Bodies.Outline(setup, on: true, clear: false, TeamsOn ? TeamOutline(TeamOf(Game.SteamOf(ph))) : OutlineHandler.EnemyColor);
                        outlined.Add(setup);
                    }
                }
            }
        }

        private void ClearOutlines()
        {
            foreach (var s in outlined) if (s != null) Bodies.Outline(s, false, true);
            outlined.Clear();
        }

        // In the vamp modes the other players' guns are quieter than yours: you still hear that someone is shooting
        // and from where, but your own shots and hits stand out. Their bullets flying past or hitting the walls
        // stay silent (see NoteImpact).
        private const float EnemyShotVolume = 0.6f;
        public void MuteIfEnemy(Weapon w)
        {
            if (w == null || !Active)
            {
                return;
            }
            AudioSource audioSource = ((w.audio != null) ? w.audio : w.GetComponent<AudioSource>());
            if (audioSource == null)
            {
                return;
            }
            if (audioSource.mute)
            {
                audioSource.mute = false;
            }
            if (!(Mode.Vamp <= 0f) && !Mine(w))
            {
                float vol = Gear.GunVolumeNow() * EnemyShotVolume;
                if (Mathf.Abs(audioSource.volume - vol) > 0.001f)
                {
                    audioSource.volume = vol;
                }
            }
        }

        // ---------------------------------------------------------- shots

        // Bullet impacts from your own gun, so the vamp modes can tell them from the others': an impact spawned
        // within a frame or two of your own gun spawning one is yours, the rest are silent.
        private int ownImpactFrame = -10;
        public void NoteImpact(Weapon w) { if (Active && gear.Holds(w)) ownImpactFrame = Time.frameCount; }
        public bool MuteImpactNow { get { return Active && Mode.Vamp > 0f && Time.frameCount - ownImpactFrame > 2; } }

        // Your own shot, before the gun works out the hit. Counts it for accuracy, and remembers how the player it's
        // about to hit looks, since a killing hit hides them on your side right after (see Spare).
        public void OnShot(Weapon w, Vector3 origin, Vector3 dir)
        {
            // the game checks this shot's hit right after: the other players where you see them
            if (arena != null && gear.Holds(w)) ApplyPoses();
            if (arena == null || !gear.Holds(w))
            {
                return;
            }
            if (!Mode.Smash && Time.time < myImmuneUntil)
            {
                myImmuneUntil = 0f;
                Net.Send(host, "unshield");
            }
            bool samePellets = w is Shotgun && w == pelletGun && pelletFrame == Time.frameCount;
            int gun = (Mode.Smash ? GunIndex(GunTags.KindOf(w)) : (-1));
            if (!samePellets)
            {
                pelletGun = w;
                pelletFrame = Time.frameCount;
                pelletHit = false;
                shots++;
                if (gun >= 0)
                {
                    gunShots[gun]++;
                }
            }
            if (!Physics.Raycast(origin, dir, out var hitInfo, float.PositiveInfinity, w.playerLayer) || hitInfo.transform.gameObject.layer != HitboxLayer)
            {
                return;
            }
            PlayerHealth componentInParent = hitInfo.transform.GetComponentInParent<PlayerHealth>();
            if (!(componentInParent == null) && IsMember(componentInParent) && !(componentInParent.gameObject == w.rootObject) && (!samePellets || !pelletHit))
            {
                pelletHit = true;
                hits++;
                if (gun >= 0)
                {
                    gunHits[gun]++;
                }
            }
        }

        private Weapon pelletGun;
        private int pelletFrame = -1;
        private bool pelletHit;

        private static GameObject Arms(PlayerHealth ph)
        {
            try { return ph.controller.playerPickupScript.fpArms.gameObject; } catch { return null; }
        }

        // The gun is about to blow up a player it just killed on your side. In a duel they respawn instead, so skip
        // the ragdoll and put back what the gun hid.
        public bool Spare(PlayerHealth ph)
        {
            if (!IsMember(ph)) return false;
            Unhide(ph);
            return true;
        }

        // In the duel you're in (on your side, the roster comes from the host).
        public bool IsMember(PlayerHealth ph)
        {
            if (!Active || ph == null || Game.IsBot(ph)) return false;
            return roster.Contains(Game.SteamOf(ph));
        }

        public bool IsWatcher(PlayerHealth ph)
        {
            if (!Active || ph == null || Game.IsBot(ph)) return false;
            ulong id = Game.SteamOf(ph);
            return specs.Contains(id) && !roster.Contains(id);
        }

        // ---------------------------------------------------------- the kill feed

        // set while the host writes a kill feed line, so it isn't held back with the game's own (see
        // ArenaPatches.KillLogPrefix)
        public static bool OwnFeedLine;

        private static void Feed(string line)
        {
            var pm = PauseManager.Instance;
            if (pm == null) return;
            try { OwnFeedLine = true; pm.WriteLog(line); }
            catch (Exception e) { Plugin.Log.LogWarning("Kill feed: " + e.Message); }
            finally { OwnFeedLine = false; }
        }

        // a name in the kill feed's colors: the one who died in one, whoever did it in the other
        private string FeedName(ulong id, bool victim)
        {
            if (TeamsOn)
            {
                return "<b><color=#" + ColorUtility.ToHtmlStringRGB(TeamColor(TeamOf(id))) + ">" + Game.PlainName(id) + "</color></b>";
            }
            PauseManager pm = PauseManager.Instance;
            string hex = ((pm == null) ? "ffffff" : (victim ? pm.selfNameLogColor : pm.enemyNameLogColor));
            return "<b><color=#" + hex + ">" + Game.NameOf(id) + "</color></b>";
        }

        private static readonly Dictionary<Type, MethodInfo> giveDamage = new Dictionary<Type, MethodInfo>();

        // The shooter's side of a kill: instead of killing them here, send the host a hit that's surely lethal.
        // The host turns it into a respawn.
        public bool ShooterKill(Weapon w, PlayerHealth victim)
        {
            if (IsWatcher(victim)) return false;
            if (!IsMember(victim)) return true;
            Unhide(victim);
            if (Mode.Smash) return false;
            // spawn protection: the host won't count it, so the kill feed doesn't either
            if (shields.Has(Game.SteamOf(victim))) return false;
            MethodInfo gd = null;
            if (w != null && !giveDamage.TryGetValue(w.GetType(), out gd))
            {
                gd = AccessTools.Method(w.GetType(), "GiveDamage", new[] { typeof(float), typeof(PlayerHealth), typeof(string) });
                giveDamage[w.GetType()] = gd;
            }
            try
            {
                if (gd != null) gd.Invoke(w, new object[] { 999f, victim, "Body_Col" });
                else victim.RemoveHealth(999f);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Duel kill failed: " + e.Message); }
            return false;
        }

        // ---------------------------------------------------------- the host decides hits and kills

        private bool Running { get { return IsHost && InstanceFinder.IsServer; } }

        private ulong Member(PlayerHealth ph)
        {
            if (ph == null || Game.IsBot(ph)) return 0;
            ulong id = Game.SteamOf(ph);
            return roster.Contains(id) ? id : 0;
        }

        // Just after a respawn, hits still coming in for the old spot don't count (the shooter's side may not have
        // the new health yet and keeps sending killing hits).
        private bool JustFragged(ulong id)
        {
            float t;
            if (Over || Time.time < graceUntil) return true;
            if (immuneUntil.TryGetValue(id, out t) && Time.time < t) return true;
            return fragAt.TryGetValue(id, out t) && Time.time - t < 0.4f;
        }

        // the start of a round, see NextRound
        private float graceUntil = -1f;

        // The duel just ended and a killing hit was still on its way: no real death, just back to normal health.
        private bool AfterEnd(PlayerHealth victim, float damage)
        {
            if (!InstanceFinder.IsServer || Time.time - endedAt > 2f || victim == null || Game.IsBot(victim)) return false;
            if (!lastRoster.Contains(Game.SteamOf(victim)) || victim.sync___get_value_health() - damage > 0f) return false;
            victim.sync___set_value_health(normalHealth, true);
            return true;
        }

        // A hit from a gun. Heals the shooter for part of it, and turns a killing hit into a respawn.
        public bool HostDamage(Weapon w, float damage, PlayerHealth victim)
        {
            // On a player's own side their hit would lower their copy of the other player's health right away. The
            // host never sends a value it didn't change, so that copy could stay below zero after a respawn, and
            // every later hit from that player then looked like a kill and one-shot whoever they hit. Only the
            // host's health counts.
            if (!Running) return !(Active && !InstanceFinder.IsServer && IsMember(victim)) && !AfterEnd(victim, damage);
            if (IsWatcher(victim)) return false;
            ulong vid = Member(victim);
            if (vid == 0) return true;
            // smash has no damage, hits come in as knockback (DuelSession.Smash)
            if (Mode.Smash || JustFragged(vid)) return false;
            var shooter = w != null && w.rootObject != null ? w.rootObject.GetComponent<PlayerHealth>() : null;
            ulong sid = Member(shooter);
            float hp = victim.sync___get_value_health();
            if (Mode.OneShot && sid != 0 && sid != vid) { Frag(vid, sid); return false; }
            // gun game: the golden impetus does no damage of its own, any hit with it kills
            if (Mode.GunGame && sid != 0 && sid != vid && GunGame.IsImpetus(w) && LevelOf(sid) >= GunGame.Last)
            {
                ggKillWeapon = w;
                Frag(vid, sid);
                return false;
            }
            if (sid != 0 && sid != vid)
            {
                float dealt = Mathf.Clamp(damage, 0f, Mathf.Max(0f, hp));
                if (Mode.Vamp > 0f) shooter.sync___set_value_health(Mathf.Min(FullHealth, shooter.sync___get_value_health() + dealt * Mode.Vamp), true);
                lastHit[vid] = new KeyValuePair<ulong, float>(sid, Time.time);
                NoteDealt(vid, sid, dealt);
            }
            if (hp - damage > 0f) return true;
            ggKillWeapon = w;
            Frag(vid, sid);
            return false;
        }

        // The game's own kill, if one gets through.
        public bool HostKill(Weapon w, PlayerHealth victim)
        {
            if (!Running) return !AfterEnd(victim, 999f);
            if (IsWatcher(victim)) return false;
            ulong vid = Member(victim);
            if (vid == 0) return true;
            if (Mode.Smash || JustFragged(vid)) return false;
            var shooter = w != null && w.rootObject != null ? w.rootObject.GetComponent<PlayerHealth>() : null;
            ggKillWeapon = w;
            Frag(vid, Member(shooter));
            return false;
        }

        // Damage from anything else. If it kills, whoever hit them last in the past few seconds gets the kill.
        public bool HostRemoveHealth(PlayerHealth victim, float damage)
        {
            if (!Running)
            {
                if (!Active || (!Mode.GunGame && !Mode.Smash) || !IsMember(victim))
                {
                    return !AfterEnd(victim, damage);
                }
                return false;
            }
            if (IsWatcher(victim))
            {
                return false;
            }
            ulong id = Member(victim);
            if (id == 0L)
            {
                return true;
            }
            if (Mode.Smash || JustFragged(id))
            {
                return false;
            }
            KeyValuePair<ulong, float> last;
            bool recentHit = lastHit.TryGetValue(id, out last) && Time.time - last.Value < 5f;
            float health = victim.sync___get_value_health();
            if (recentHit && Time.time - last.Value < 0.5f)
            {
                NoteDealt(id, last.Key, Mathf.Clamp(damage, 0f, Mathf.Max(0f, health)));
            }
            if (health - damage > 0f)
            {
                return true;
            }
            Frag(id, recentHit ? last.Key : 0);
            return false;
        }

        // Fell off an open arena: a death, credited to whoever hit them last.
        private void HostFell(ulong id)
        {
            if (Over || Time.time < graceUntil || Mode.Smash) return;
            KeyValuePair<ulong, float> lh;
            ulong killer = lastHit.TryGetValue(id, out lh) && Time.time - lh.Value < 5f ? lh.Key : 0;
            Frag(id, killer, true);
        }

        private void Frag(ulong victim, ulong killer, bool fell = false)
        {
            if (Mode.GunGame)
            {
                GgFrag(victim, killer, fell);
                return;
            }
            FeedKill(victim, killer, fell);
            bool won = false;
            if (Board.TryGetValue(victim, out var victimRow))
            {
                victimRow.Deaths++;
            }
            if (killer != 0L && killer != victim && Board.TryGetValue(killer, out var row))
            {
                row.Kills++;
                won = killLimit > 0 && row.Kills >= killLimit;
                SetHealth(killer, MaxHealth);
                if (!Mode.Rounds)
                {
                    Net.Send(killer, "frag", victim);
                }
            }
            if (won)
            {
                EndMatch(killer);
            }
            else if (Mode.Rounds)
            {
                if (killer == 0L || killer == victim)
                {
                    foreach (ulong item in roster)
                    {
                        if (item != victim && Board.TryGetValue(item, out row))
                        {
                            killer = item;
                            row.Kills++;
                            if (killLimit > 0 && row.Kills >= killLimit)
                            {
                                EndMatch(item);
                                return;
                            }
                            break;
                        }
                    }
                }
                NextRound(killer, victim);
            }
            else
            {
                RespawnVictim(victim, killer);
            }
        }

        // Back to full health on the spawn furthest from everyone, with a moment of spawn protection.
        private void RespawnVictim(ulong victim, ulong killer)
        {
            lastHit.Remove(victim);
            fragAt[victim] = Time.time;
            SetHealth(victim, MaxHealth);
            var ph = HealthOf(victim);
            if (ph != null)
            {
                ph.sync___set_value_isShot(false, true);
                // a rocket marks whoever it's about to kill as killed, which would make the next real hit fatal for real
                if (Mode.GunGame) ph.sync___set_value_isKilled(false, true);
            }
            // a moment of spawn protection, shown as rings around them; it ends early if they shoot
            immuneUntil[victim] = Time.time + SpawnShield;
            int at = FarSpawn(victim), spot = UnityEngine.Random.Range(0, 3);
            Net.Send(victim, "spawn", at, killer, SpawnShield, spot);
            SendEveryone("at", victim, at, spot);
            SendEveryone("shield", victim, SpawnShield);
            boardDirtyAt = Time.time;
        }

        // ---------------------------------------------------------- rounds and the end of a match

        // Everyone back to their own spawn on the next event (or the same one, if the host picked one), full health,
        // and a 3 second countdown before it goes.
        // Random events, dealt like cards: every event comes up once in a shuffled order before any comes up again,
        // and never the same one twice in a row (pure random kept landing on the same two or three).
        private readonly List<int> eventBag = new List<int>();

        private void RefillEvents(int count, int current, bool withCurrent)
        {
            eventBag.Clear();
            for (int i = 0; i < count; i++) if (i != current) eventBag.Add(i);
            for (int i = eventBag.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                int t = eventBag[i]; eventBag[i] = eventBag[j]; eventBag[j] = t;
            }
            // the one just played goes back in somewhere after the first pick (at the start of a match it's
            // already had its turn in this round of events)
            if (withCurrent && count > 1) eventBag.Insert(UnityEngine.Random.Range(1, eventBag.Count + 1), current);
        }

        private void NextRound(ulong winner, ulong loser)
        {
            int next = stageIndex;
            if (fixedStage >= 0) next = fixedStage;
            else if (Mode.Stages.Length > 1)
            {
                if (eventBag.Count == 0) RefillEvents(Mode.Stages.Length, stageIndex, true);
                next = eventBag[0];
                eventBag.RemoveAt(0);
            }
            lastHit.Clear();
            budgets.Clear();
            foreach (var id in roster)
            {
                fragAt[id] = Time.time;
                SetHealth(id, FullHealth);
                var ph = HealthOf(id);
                if (ph != null) ph.sync___set_value_isShot(false, true);
            }
            bool newGun = Mode.Stages[next].Weapon != Stage.Weapon;
            // nobody takes damage until the countdown is done (the new guns are handed out during it)
            graceUntil = Time.time + CountdownTime + 0.2f;
            SendBoard();
            SendEveryone("stage", next, winner, loser, PickVariants());
            if (newGun) StartCoroutine(RegearAll(next));
        }

        private void OnStage(ulong from, string[] f)
        {
            if (!FromHost(from) || f.Length < 3 || Over) return;
            int next = Mathf.Clamp(Int(f[0]), 0, Mode.Stages.Length - 1);
            ulong winner = ULong(f[1]), loser = ULong(f[2]);
            bool newGun = Mode.Stages[next].Weapon != Stage.Weapon;
            stageIndex = next;
            gear.Tuned = Stage.Tuned;
            gear.ShowAlways = Stage.ShowAlways;
            fellSent = false;
            ReadVariants(f.Length > 3 ? f[3] : null);

            KeepNetworkObjects();
            // the old layout goes at the end of the frame, its walls shouldn't push us around until then
            if (arena.Root != null) arena.Root.SetActive(false);
            if (!BuildStage()) return;
            var p = Game.LocalPlayer;
            if (p == null) return;
            if (Spectating) GoWatch(p);
            else
            {
                SpawnAt(p, Mathf.Max(0, roster.IndexOf(Net.Me)) % Stage.Spawns.Length);
                if (newGun) nextGunCheck = Time.time + 5f;
                else { gear.ReloadHeld(); StartCoroutine(Regrab()); }
                gear.ApplyViewmodel(p);
            }
            PlaceOthers();
            StartCountdown();
            if (hud != null)
            {
                string who = winner == Net.Me ? "you won the round" : loser == Net.Me ? "you lost the round" : Game.NameOf(winner) + " won the round";
                hud.Say(who + ", next up " + Stage.Name);
                hud.BoardChanged();
            }
        }

        // A gun lying in the arena is the host's network object: it's taken out before the arena goes, so it's
        // despawned the normal way instead of destroyed with the walls. Only the outer one, not ones inside a gun.
        private void KeepNetworkObjects()
        {
            if (arena == null || arena.Root == null) return;
            foreach (var nob in arena.Root.GetComponentsInChildren<NetworkObject>(true))
            {
                var up = nob.transform.parent;
                if (up != null && up.GetComponentInParent<NetworkObject>() == null) nob.transform.SetParent(null, true);
            }
        }

        // Most kills, or nobody on a tie.
        private ulong Leader()
        {
            if (Mode.GunGame) return GgLeader();
            ulong best = 0;
            int most = -1;
            bool tie = false;
            foreach (var id in roster)
            {
                Line l;
                if (!Board.TryGetValue(id, out l)) continue;
                if (l.Kills > most) { most = l.Kills; best = id; tie = false; }
                else if (l.Kills == most) tie = true;
            }
            return tie ? 0 : best;
        }

        // The host calls the match: final scores and the winner go out, everyone gets the results.
        // team: the winning team in a team match, 0 otherwise
        private void EndMatch(ulong winner, int team = 0)
        {
            if (Over) return;
            overAt = Time.time;
            foreach (var id in roster) SetHealth(id, Mode.Smash ? SmashHealth : MaxHealth);
            SendBoard();
            SendEveryone("over", winner, team);
        }

        private void OnOver(ulong winner, int team)
        {
            if (overAt < 0f || !IsHost)
            {
                overAt = Time.time;
            }
            bool won = ((team > 0) ? (TeamOf(Net.Me) == team) : (winner == Net.Me));
            string msg = ((team <= 0) ? ((winner == 0L) ? "draw" : ((winner == Net.Me) ? "you win" : (Game.NameOf(winner) + " wins"))) : (won ? "your team wins" : (TeamName(team) + " team wins")));
            if (hud != null)
            {
                hud.Results(msg, winner, team);
            }
            if ((winner != 0L || team > 0) && roster.Contains(Net.Me))
            {
                Sounds.MatchEnd(won);
                CallEnd(won);
            }
        }

        // ---------------------------------------------------------- teams (smash)

        // the host's picks in the menu, before a match: team 1 to 4 per player
        private readonly Dictionary<ulong, int> teamPicks = new Dictionary<ulong, int>();
        // this match's teams, empty in free for all
        private readonly Dictionary<ulong, int> teams = new Dictionary<ulong, int>();
        public const int MaxTeams = 4;

        public bool TeamsOn { get { return teams.Count > 0; } }
        public int TeamOf(ulong id) { int t; return teams.TryGetValue(id, out t) ? t : 0; }
        public bool SameTeam(ulong a, ulong b) { return TeamsOn && a != b && TeamOf(a) != 0 && TeamOf(a) == TeamOf(b); }

        // The host's pick for a player, or, without one, alternating 1, 2, 1, 2 in lobby order.
        public int TeamPick(ulong id)
        {
            int t;
            if (teamPicks.TryGetValue(id, out t)) return t;
            int i = 0;
            foreach (var c in Game.Clients) { if (c.PlayerSteamID == id) break; i++; }
            return i % 2 + 1;
        }

        public void CycleTeam(ulong id) { teamPicks[id] = TeamPick(id) % MaxTeams + 1; }

        private string TeamsFor(ModeDef def, List<ulong> ids)
        {
            if (!def.Smash || !Cfg.SmashTeams.Value) return "";
            var parts = new List<string>();
            foreach (var id in ids) parts.Add(id.ToString(CultureInfo.InvariantCulture) + ":" + TeamPick(id).ToString(CultureInfo.InvariantCulture));
            return string.Join(",", parts);
        }

        private void ReadTeams(string s)
        {
            teams.Clear();
            if (string.IsNullOrEmpty(s)) return;
            foreach (var part in s.Split(','))
            {
                var kv = part.Split(':');
                if (kv.Length == 2) teams[ULong(kv[0])] = Mathf.Clamp(Int(kv[1]), 1, MaxTeams);
            }
            // everyone on one team isn't a team match
            var distinct = new HashSet<int>(teams.Values);
            if (distinct.Count < 2) teams.Clear();
        }

        public static Color TeamColor(int team)
        {
            return team switch
            {
                1 => new Color(0.38f, 0.62f, 1f),
                2 => new Color(1f, 0.82f, 0.32f),
                3 => new Color(0.95f, 0.38f, 0.35f),
                4 => new Color(0.42f, 0.86f, 0.48f),
                _ => UI.Txt,
            };
        }

        // The line at the top: time left and the kill limit, the score and the event in vamp 1v1, or who's left in
        // smash.
        public string TopLine()
        {
            if (Over) return "";
            if (Mode.Rounds)
            {
                if (roster.Count >= 2 && Spectating)
                {
                    var a = LineOf(roster[0]);
                    var b = LineOf(roster[1]);
                    return Game.NameOf(roster[0]) + "  " + a.Kills + " - " + b.Kills + "  " + Game.NameOf(roster[1]) + "   " + Stage.Name;
                }
                int mine = 0, theirs = 0;
                foreach (var kv in Board) { if (kv.Key == Net.Me) mine = kv.Value.Kills; else theirs = Mathf.Max(theirs, kv.Value.Kills); }
                return mine + " - " + theirs + "   " + Stage.Name + "   first to " + killLimit;
            }
            if (Mode.Smash) return Stage.Name + "   " + AliveCount() + " left";
            if (Mode.GunGame) return GgTopLine();
            string s = "";
            if (timeLimit > 0f)
            {
                float elapsed = Mathf.Max(0f, Time.time - startedAt - CountdownTime);
                int left = Mathf.Max(0, Mathf.CeilToInt(timeLimit - elapsed));
                s = (left / 60) + ":" + (left % 60).ToString("00", CultureInfo.InvariantCulture);
            }
            if (killLimit > 0) s += (s.Length > 0 ? "   " : "") + "first to " + killLimit;
            return s;
        }

        // For the scoreboard: the time left ("" with no time limit), and the match's limit in a few words.
        public string ClockText()
        {
            if (Over || timeLimit <= 0f) return "";
            float elapsed = Mathf.Max(0f, Time.time - startedAt - CountdownTime);
            int left = Mathf.Max(0, Mathf.CeilToInt(timeLimit - elapsed));
            return (left / 60) + ":" + (left % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        public string LimitText()
        {
            if (Mode.Smash) return Mode.Lives + (Mode.Lives == 1 ? " life" : " lives");
            if (Mode.GunGame) return GunGame.Count + " guns";
            return killLimit > 0 ? "first to " + killLimit : "";
        }

        public Line LineOf(ulong id)
        {
            Line l;
            return Board.TryGetValue(id, out l) ? l : new Line();
        }

        // Where to respawn: out of sight of everyone still playing if any spawn is, and far from them. Not always the
        // single best one, a random pick among the few best, so nobody can stand and wait on the spawn they know
        // comes next.
        private int FarSpawn(ulong who)
        {
            var others = new List<Vector3>();
            foreach (var id in roster)
            {
                if (id == who) continue;
                Line l;
                if (Board.TryGetValue(id, out l) && l.State != 0) continue;
                var p = Game.PlayerOf(id);
                if (p != null) others.Add(p.transform.position);
            }
            int n = Stage.Spawns.Length;
            var score = new float[n];
            var order = new List<int>();
            for (int i = 0; i < n; i++)
            {
                Vector3 s = arena.World(Stage.Spawns[i]);
                float near = 999f;
                bool seen = false;
                foreach (var o in others)
                {
                    near = Mathf.Min(near, Vector3.Distance(o, s));
                    if (!seen && Sees(o + Vector3.up * 1.6f, s + Vector3.up * 1.2f)) seen = true;
                }
                // a hidden spawn always beats a seen one, then the further the better
                score[i] = near - (seen ? 1000f : 0f);
                order.Add(i);
            }
            order.Sort((x, y) => score[y].CompareTo(score[x]));
            float top = score[order[0]];
            int pool = 1;
            while (pool < order.Count && pool < 3 && score[order[pool]] > top - Mathf.Max(6f, Mathf.Abs(top) * 0.35f) && (score[order[pool]] < -500f) == (top < -500f)) pool++;
            return order[UnityEngine.Random.Range(0, pool)];
        }

        // Nothing of the arena between two points.
        private bool Sees(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.01f) return true;
            foreach (var h in Physics.RaycastAll(from, d / len, len, ~0, QueryTriggerInteraction.Ignore))
                if (arena.Owns(h.collider)) return false;
            return true;
        }

        private static PlayerHealth HealthOf(ulong id)
        {
            var p = Game.PlayerOf(id);
            return p != null ? p.GetComponent<PlayerHealth>() : null;
        }

        private static void SetHealth(ulong id, float hp)
        {
            var ph = HealthOf(id);
            if (ph == null) return;
            // always goes out, even when it's the value it already had, so a copy that got out of step on
            // someone's side is put right at every start and respawn
            if (ph.sync___get_value_health() == hp) ph.sync___set_value_health(hp - 0.001f, true);
            ph.sync___set_value_health(hp, true);
            ph.fullHealth = hp;
        }

        public void ApplyViewmodelSetting() { if (Active) gear.ApplyViewmodel(Game.LocalPlayer); }

        public void RetuneWeapons()
        {
            gear.Retune();
            tended.RemoveWhere(w => w == null);
            foreach (var w in tended) { Gear.Bloodless(w); Gear.SetVolume(w); MuteIfEnemy(w); }
        }

        public bool IsDuelGun(Weapon w)
        {
            if (w == null || arena == null) return false;
            if (gear.Holds(w)) return true;
            foreach (var go in guns.Values) if (go != null && go == w.gameObject) return true;
            foreach (var kit in hostKits.Values) foreach (var go in kit) if (go != null && go == w.gameObject) return true;
            return false;
        }

        // Whether this duel gun gets the trainer's tuning (no reloads): by its kind when it has one.
        public bool TunedGun(Weapon w)
        {
            GunKind k;
            if (GunTags.TryKind(w, out k)) return !Scenarios.Vanilla(k);
            if (Mode.Smash) { GunKind hk; return hostKinds.TryGetValue(w.gameObject, out hk) && !Scenarios.Vanilla(hk); }
            return Stage.Tuned;
        }

        // ---------------------------------------------------------- scores

        private void OnAccuracy(ulong from, string[] f)
        {
            if (!IsHost || f.Length < 2 || !Board.TryGetValue(from, out var value))
            {
                return;
            }
            value.Shots = Mathf.Max(0, Int(f[0]));
            value.Hits = Mathf.Clamp(Int(f[1]), 0, value.Shots);
            if (f.Length > 3)
            {
                string[] shotParts = f[2].Split('_');
                string[] hitParts = f[3].Split('_');
                for (int i = 0; i < 4 && i < shotParts.Length && i < hitParts.Length; i++)
                {
                    value.GunShots[i] = Mathf.Max(0, Int(shotParts[i]));
                    value.GunHits[i] = Mathf.Clamp(Int(hitParts[i]), 0, value.GunShots[i]);
                }
            }
            if (boardDirtyAt < 0f)
            {
                boardDirtyAt = Time.time + 0.5f;
            }
        }

        // Everyone's line, sent to everyone: "id:kills:deaths:shots:hits:pct:lives:state" joined by commas.
        private void SendBoard()
        {
            boardDirtyAt = -1f;
            List<string> rows = new List<string>();
            CultureInfo invariantCulture = CultureInfo.InvariantCulture;
            foreach (ulong id in roster)
            {
                if (Board.TryGetValue(id, out var value))
                {
                    string[] parts = new string[4];
                    for (int i = 0; i < 4; i++)
                    {
                        parts[i] = value.GunShots[i] + "/" + value.GunHits[i] + "/" + value.GunKos[i] + "/" + value.GunDealt[i].ToString("0.#", invariantCulture);
                    }
                    rows.Add(id + ":" + value.Kills + ":" + value.Deaths + ":" + value.Shots + ":" + value.Hits + ":" + value.Pct.ToString("0.#", invariantCulture) + ":" + value.Lives + ":" + value.State + ":" + string.Join("_", parts) + ":" + value.Level + ":" + value.Assists);
                }
            }
            string msg = string.Join(",", rows);
            foreach (ulong to in SendList())
            {
                if (to != Net.Me)
                {
                    Net.Send(to, "board", msg);
                }
            }
            if (hud != null)
            {
                hud.BoardChanged();
            }
        }

        private void OnBoard(ulong from, string[] f)
        {
            if (!FromHost(from) || IsHost || f.Length < 1)
            {
                return;
            }
            float pct = LineOf(Net.Me).Pct;
            Board.Clear();
            roster.Clear();
            string[] rows = f[0].Split(',');
            for (int i = 0; i < rows.Length; i++)
            {
                string[] cols = rows[i].Split(':');
                if (cols.Length < 5)
                {
                    continue;
                }
                ulong id = ULong(cols[0]);
                if (id == 0L)
                {
                    continue;
                }
                roster.Add(id);
                Line line = new Line
                {
                    Kills = Int(cols[1]),
                    Deaths = Int(cols[2]),
                    Shots = Int(cols[3]),
                    Hits = Int(cols[4])
                };
                if (cols.Length >= 8)
                {
                    line.Pct = Float(cols[5]);
                    line.Lives = Int(cols[6]);
                    line.State = Int(cols[7]);
                }
                if (cols.Length >= 9)
                {
                    string[] gunParts = cols[8].Split('_');
                    for (int j = 0; j < 4 && j < gunParts.Length; j++)
                    {
                        string[] nums = gunParts[j].Split('/');
                        if (nums.Length >= 4)
                        {
                            line.GunShots[j] = Int(nums[0]);
                            line.GunHits[j] = Int(nums[1]);
                            line.GunKos[j] = Int(nums[2]);
                            line.GunDealt[j] = Float(nums[3]);
                        }
                    }
                }
                if (cols.Length >= 11)
                {
                    line.Level = Mathf.Clamp(Int(cols[9]), 0, GunGame.Last);
                    line.Assists = Int(cols[10]);
                }
                Board[id] = line;
            }
            if (Mode.Smash && Board.ContainsKey(Net.Me) && Time.time - lastKbAt < 0.5f)
            {
                Board[Net.Me].Pct = pct;
            }
            if (hud != null)
            {
                hud.BoardChanged();
            }
        }

        private void ReadSpecs(string list)
        {
            specs.Clear();
            foreach (var s in list.Split(',')) { ulong id = ULong(s); if (id != 0) specs.Add(id); }
            if (hud != null) hud.BoardChanged();
        }

        // ---------------------------------------------------------- respawning

        // seconds of spawn protection after a respawn in vamp and instagib
        private const float SpawnShield = 2f;

        private void Respawn(int index, ulong killer, float immune, int variant)
        {
            FirstPersonController localPlayer = Game.LocalPlayer;
            if (localPlayer == null || arena == null || Spectating)
            {
                return;
            }
            if (Mode.Smash)
            {
                SmashRespawn(localPlayer, index, immune, variant);
                return;
            }
            myImmuneUntil = Time.time + Mathf.Max(0f, immune);
            SpawnAt(localPlayer, index, variant);
            gear.ReloadHeld();
            if (hud != null && Time.time - knifedAt > 1f)
            {
                hud.Say((killer != 0L && killer != Net.Me) ? ("killed by " + Game.NameOf(killer)) : "respawned");
            }
            if (ggMelee && knifeOut && myGun != null)
            {
                GgWield(knife: false);
            }
            else
            {
                StartCoroutine(Regrab());
            }
        }

        // A respawn picks the gun up again, the way the game does, so everyone sees it held right in the new spot.
        private IEnumerator Regrab()
        {
            yield return null;
            var p = Game.LocalPlayer;
            var pickup = p != null ? p.GetComponent<PlayerPickup>() : null;
            if (pickup == null || gear.Right == null || pickup.sync___get_value_objInHand() != gear.Right) yield break;
            Gear.Equip(pickup, gear.Right, true);
            gear.ApplyViewmodel(p);
        }

        // ---------------------------------------------------------- spawn spots

        // the wall between the islands, up during the countdown
        private GameObject screen;
        // which of a spawn's spots each spawn uses this round (stages with SpawnOffsets), from the host
        private readonly int[] variants = new int[32];

        // Host: new spots for this round. The two sides never get the same one, so they don't line up.
        private string PickVariants()
        {
            var v = new int[Lobby.MaxPlayers];
            for (int i = 0; i < v.Length; i++) v[i] = UnityEngine.Random.Range(0, 3);
            if (v[1] == v[0]) v[1] = (v[0] + UnityEngine.Random.Range(1, 3)) % 3;
            return string.Join(",", Array.ConvertAll(v, x => x.ToString(CultureInfo.InvariantCulture)));
        }

        private void ReadVariants(string s)
        {
            for (int i = 0; i < variants.Length; i++) variants[i] = 0;
            if (string.IsNullOrEmpty(s)) return;
            var parts = s.Split(',');
            for (int i = 0; i < parts.Length && i < variants.Length; i++) variants[i] = Mathf.Max(0, Int(parts[i]));
        }

        // a little to the left and back, the spot itself, a little to the right and forward
        private static readonly Vector3[] SmallOffsets = new Vector3[3]
        {
            new Vector3(-1.5f, 0f, 0.5f),
            Vector3.zero,
            new Vector3(1.5f, 0f, -0.5f)
        };

        // A spawn and one of the spots around it. A spot that would put you inside something is skipped for the
        // next one, the spawn itself if none fit; every side works it out the same way from the same layout.
        private Vector3 SpawnPos(int index, int variant)
        {
            var s = Stage.Spawns[index];
            var offs = Stage.SpawnOffsets ?? SmallOffsets;
            for (int k = 0; k < offs.Length; k++)
            {
                var c = s + offs[(Mathf.Max(0, variant) + k) % offs.Length];
                if (Clear(c)) return c;
            }
            return s;
        }

        private int VariantOf(int index) { return index >= 0 && index < variants.Length ? variants[index] : 0; }

        private static readonly Collider[] clearHits = new Collider[16];

        private bool Clear(Vector3 local)
        {
            Vector3 w = arena.World(local);
            int n = Physics.OverlapCapsuleNonAlloc(w + Vector3.up * 0.55f, w + Vector3.up * 1.6f, 0.4f, clearHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (arena.Owns(clearHits[i])) return false;
            // and something to stand on
            return Physics.Raycast(w + Vector3.up * 0.5f, Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore);
        }

        // Everyone else in the match on their spot, on your side (see PlaceRemote).
        private void PlaceOthers()
        {
            foreach (ulong id in roster)
            {
                if (id != Net.Me)
                {
                    int index = StartSpawn(id);
                    PlaceRemote(id, index, VariantOf(index));
                }
            }
        }

        private static readonly FieldInfo NtGoalQueue = AccessTools.Field(typeof(NetworkTransform), "_goalDataQueue");
        private static readonly FieldInfo NtQueueReady = AccessTools.Field(typeof(NetworkTransform), "_queueReady");
        private static readonly FieldInfo NtCurrentGoal = AccessTools.Field(typeof(NetworkTransform), "_currentGoalData");
        private static readonly FieldInfo NtLastFromServer = AccessTools.Field(typeof(NetworkTransform), "_lastReceivedServerTransformData");
        private static readonly FieldInfo NtLastFromClient = AccessTools.Field(typeof(NetworkTransform), "_lastReceivedClientTransformData");

        // Someone else just spawned: their body goes to the spot on your side right away, and their network movement
        // starts over from there. Waiting for their own update could leave them where they were, or somewhere their
        // movement had guessed, until they moved or turned (an "invisible" player who showed up on their first input).
        private void PlaceRemote(ulong id, int index, int variant)
        {
            if (id == Net.Me || arena == null || !roster.Contains(id) || Stage.Spawns.Length == 0)
            {
                return;
            }
            FirstPersonController fpc = Game.PlayerOf(id);
            if (fpc == null)
            {
                return;
            }
            index = Mathf.Clamp(index, 0, Stage.Spawns.Length - 1);
            Vector3 spot = arena.World(SpawnPos(index, variant));
            Quaternion rotation = Quaternion.Euler(0f, ModeDef.Yaw(Stage.Spawns[index]), 0f);
            try
            {
                Transform transform = fpc.transform;
                CharacterController cc = fpc.GetComponent<CharacterController>();
                int wasOn;
                if (cc != null)
                {
                    wasOn = (cc.enabled ? 1 : 0);
                    if (wasOn != 0)
                    {
                        cc.enabled = false;
                    }
                }
                else
                {
                    wasOn = 0;
                }
                transform.SetPositionAndRotation(spot, rotation);
                if (wasOn != 0)
                {
                    cc.enabled = true;
                }
                NetworkTransform[] componentsInChildren = fpc.GetComponentsInChildren<NetworkTransform>(includeInactive: true);
                foreach (NetworkTransform networkTransform in componentsInChildren)
                {
                    if (!(networkTransform.transform != transform))
                    {
                        object queue = ((NtGoalQueue != null) ? NtGoalQueue.GetValue(networkTransform) : null);
                        queue?.GetType().GetMethod("Clear").Invoke(queue, null);
                        if (NtQueueReady != null)
                        {
                            NtQueueReady.SetValue(networkTransform, false);
                        }
                        SetTdPosition((NtLastFromServer != null) ? NtLastFromServer.GetValue(networkTransform) : null, transform.localPosition, transform.localRotation);
                        SetTdPosition((NtLastFromClient != null) ? NtLastFromClient.GetValue(networkTransform) : null, transform.localPosition, transform.localRotation);
                        object goal = ((NtCurrentGoal != null) ? NtCurrentGoal.GetValue(networkTransform) : null);
                        FieldInfo transformsField = goal?.GetType().GetField("Transforms");
                        SetTdPosition((transformsField != null) ? transformsField.GetValue(goal) : null, transform.localPosition, transform.localRotation);
                    }
                }
                Physics.SyncTransforms();
                if (Mode.Instagib && !Spectating && !Trainer.InSightOf(arena, spot))
                {
                    Trainer.SpawnSound(spot);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Placing " + id + " failed: " + ex.Message);
            }
            ForgetPoses(id);
            Unhide(fpc.GetComponent<PlayerHealth>());
        }

        private static void SetTdPosition(object td, Vector3 pos, Quaternion rot)
        {
            if (td == null) return;
            var tt = td.GetType();
            var fp = tt.GetField("Position");
            if (fp != null) fp.SetValue(td, pos);
            var fe = tt.GetField("ExtrapolatedPosition");
            if (fe != null) fe.SetValue(td, pos);
            var fr = tt.GetField("Rotation");
            if (fr != null) fr.SetValue(td, rot);
            var fs = tt.GetField("ExtrapolationState");
            if (fs != null) fs.SetValue(td, Enum.ToObject(fs.FieldType, 0));
        }

        private void SpawnAt(FirstPersonController p, int index) { SpawnAt(p, index, VariantOf(index)); }

        private void SpawnAt(FirstPersonController p, int index, int variant)
        {
            index = Mathf.Clamp(index, 0, Stage.Spawns.Length - 1);
            Place(p, arena.World(SpawnPos(index, variant)), SpawnYaw(Stage.Spawns[index]));
        }

        // A teleport that sticks: everyone sees you jump there instead of sliding through the walls on the way
        // (Snap), and for a moment after, anything that pulls you off the spot puts you back on it.
        private Vector3 placedAt;
        private float placedYaw,placedUntil = -1f;

        private void Place(FirstPersonController p, Vector3 at, float yaw)
        {
            Snap(p.gameObject);
            Gear.Teleport(p, at, yaw);
            foreach (var nt in p.GetComponentsInChildren<FishNet.Component.Transforming.NetworkTransform>(true)) nt.ForceSend();
            StartCoroutine(Resend(p));
            placedAt = at;
            placedYaw = yaw;
            placedUntil = Time.time + 0.35f;
        }

        private void KeepPlaced()
        {
            if (placedUntil < 0f) return;
            if (Time.time > placedUntil) { placedUntil = -1f; return; }
            var p = Game.LocalPlayer;
            if (p == null) return;
            Vector3 d = p.transform.position - placedAt;
            // only a real jump away, never your own running in the first moment
            if (new Vector2(d.x, d.z).magnitude > 6f || Mathf.Abs(d.y) > 4f) Gear.Teleport(p, placedAt, placedYaw);
        }

        // Players' network movement smooths every change of position, a teleport too: a respawn across the arena
        // slid through walls on everyone else's screen, with the body and its hitboxes in the wrong place on the
        // way. During a match a jump of more than a few meters is shown as a jump, on every player.
        //
        // It also guesses ahead (extrapolation): from the last two positions it keeps moving a player the same way
        // until the next update. After a respawn those two positions are the old spot and the new one, so the guess
        // put them twice that distance further on, inside a wall or outside the arena, and there they stayed,
        // invisible, until they moved or turned enough to send another update (a slide, a shot). No guessing on
        // anyone during a match.
        private static readonly FieldInfo NtTeleport = AccessTools.Field(typeof(NetworkTransform), "_enableTeleport");
        private static readonly FieldInfo NtThreshold = AccessTools.Field(typeof(NetworkTransform), "_teleportThreshold");
        private static readonly FieldInfo NtExtrapolation = AccessTools.Field(typeof(NetworkTransform), "_extrapolation");

        private sealed class NtWas { public bool Teleport; public float Threshold; public ushort Extrapolation; }
        private readonly Dictionary<FishNet.Component.Transforming.NetworkTransform, NtWas> snapped = new Dictionary<NetworkTransform, NtWas>();

        // bodies already done, so the few times a second this runs it doesn't look through them again
        private readonly HashSet<GameObject> snappedBodies = new HashSet<GameObject>();

        private void Snap(GameObject player)
        {
            if (player == null || NtTeleport == null || NtThreshold == null || !snappedBodies.Add(player)) return;
            foreach (var nt in player.GetComponentsInChildren<FishNet.Component.Transforming.NetworkTransform>(true))
            {
                if (snapped.ContainsKey(nt)) continue;
                try
                {
                    var was = new NtWas { Teleport = (bool)NtTeleport.GetValue(nt), Threshold = (float)NtThreshold.GetValue(nt) };
                    if (NtExtrapolation != null) was.Extrapolation = (ushort)NtExtrapolation.GetValue(nt);
                    snapped[nt] = was;
                    NtTeleport.SetValue(nt, true);
                    NtThreshold.SetValue(nt, 4f);
                    if (NtExtrapolation != null) NtExtrapolation.SetValue(nt, (ushort)0);
                }
                catch { }
            }
        }

        private void Unsnap()
        {
            foreach (var kv in snapped)
            {
                if (kv.Key == null) continue;
                try
                {
                    NtTeleport.SetValue(kv.Key, kv.Value.Teleport);
                    NtThreshold.SetValue(kv.Key, kv.Value.Threshold);
                    if (NtExtrapolation != null) NtExtrapolation.SetValue(kv.Key, kv.Value.Extrapolation);
                }
                catch { }
            }
            snapped.Clear();
            snappedBodies.Clear();
        }

        // Your new spot sent again a few times in the first second after a teleport, so a lost or late update
        // can't leave you somewhere else on the others' screens.
        private IEnumerator Resend(FirstPersonController p)
        {
            foreach (float wait in new[] { 0.1f, 0.25f, 0.5f, 1f })
            {
                yield return new WaitForSeconds(wait);
                if (p == null || arena == null) yield break;
                foreach (var nt in p.GetComponentsInChildren<FishNet.Component.Transforming.NetworkTransform>(true)) nt.ForceSend();
            }
        }

        // ---------------------------------------------------------- leaving

        // The host ends it for everyone.
        public void HostEnd()
        {
            if (!IsHost) return;
            foreach (var id in SendList()) if (id != Net.Me) Net.Send(id, "end");
            Leave(true);
        }

        // A player leaves on their own; the host takes their gun back.
        public void LeaveSelf()
        {
            if (!Active) return;
            if (IsHost) { HostEnd(); return; }
            Net.Send(host, "bye");
            Leave(true);
        }

        private void RemoveMember(ulong id)
        {
            if (id == Net.Me)
            {
                return;
            }
            if (specs.Remove(id))
            {
                SetHealth(id, normalHealth);
                SendEveryone("specs", string.Join(",", specs));
                if (!roster.Contains(id))
                {
                    return;
                }
            }
            roster.Remove(id);
            Board.Remove(id);
            lastHit.Remove(id);
            if (guns.TryGetValue(id, out var value))
            {
                guns.Remove(id);
                Gear.Despawn(value);
            }
            HostDropKit(id);
            DropNext(id);
            ggDealt.Remove(id);
            RefreshGunList();
            SetHealth(id, normalHealth);
            SendBoard();
            if (Mode.Rounds && roster.Count < 2 && !Over)
            {
                EndMatch((roster.Count > 0) ? roster[0] : Net.Me);
            }
            if (Mode.Smash && !Over)
            {
                CheckSmashWinner();
            }
            if (!Mode.Rounds && !Mode.Smash && roster.Count < 2 && !Over)
            {
                EndMatch((roster.Count > 0) ? roster[0] : 0);
            }
        }

        private void Leave(bool teleportBack)
        {
            if (arena == null)
            {
                return;
            }
            FirstPersonController localPlayer = Game.LocalPlayer;
            gear.RestoreViewmodel();
            UnghostAll();
            if (IsHost)
            {
                lastRoster.Clear();
                lastRoster.AddRange(roster);
                endedAt = Time.time;
                foreach (ulong item in roster)
                {
                    SetHealth(item, normalHealth);
                }
                foreach (ulong spec in specs)
                {
                    SetHealth(spec, normalHealth);
                }
                List<GameObject> toRemove = new List<GameObject>();
                foreach (KeyValuePair<ulong, GameObject> gun in guns)
                {
                    if (gun.Key != Net.Me || gun.Value != gear.Right)
                    {
                        toRemove.Add(gun.Value);
                    }
                }
                foreach (KeyValuePair<ulong, GameObject[]> hostKit in hostKits)
                {
                    GameObject[] kit = hostKit.Value;
                    foreach (GameObject piece in kit)
                    {
                        if (piece != null && piece != gear.Right)
                        {
                            toRemove.Add(piece);
                        }
                    }
                }
                foreach (GameObject next in ggNext.Values)
                {
                    if (next != null)
                    {
                        toRemove.Add(next);
                    }
                }
                StartCoroutine(DespawnLater(toRemove));
            }
            remotePoses.Clear();
            netcodeTold = false;
            SmashLeave();
            if (gear.Has)
            {
                StartCoroutine(gear.Remove());
            }
            if (teleportBack && localPlayer != null)
            {
                HomeBox.Send(localPlayer);
            }
            KeepNetworkObjects();
            Cleanup();
            Skies.Restore();
        }

        private static IEnumerator DespawnLater(List<GameObject> objects)
        {
            yield return new WaitForSeconds(0.6f);
            foreach (var go in objects) Gear.Despawn(go);
        }

        private void Cleanup()
        {
            FarView.Restore();
            ClearOutlines();
            UnghostAll();
            if (arena != null)
            {
                arena.Destroy();
            }
            arena = null;
            gear.Reset();
            Gear.RestoreTrails();
            host = 0uL;
            roster.Clear();
            specs.Clear();
            Spectating = false;
            Board.Clear();
            lastHit.Clear();
            budgets.Clear();
            fragAt.Clear();
            giving.Clear();
            guns.Clear();
            hostKits.Clear();
            hostKinds.Clear();
            ggNext.Clear();
            ggNextLevel.Clear();
            ggNextMade.Clear();
            ggDealt.Clear();
            ggKillWeapon = null;
            MeleeReset();
            LauncherReset();
            ggMelee = false;
            gunWeapons.Clear();
            tended.Clear();
            armsDefault.Clear();
            held.Clear();
            animParams.Clear();
            Unsnap();
            placedUntil = -1f;
            lastOutline = false;
            pendingGun = -1;
            boardDirtyAt = -1f;
            overAt = -1f;
            countdownEnd = -1f;
            countdownTick = -1;
            if (hud != null)
            {
                hud.Show(on: false);
            }
            HudLock.Restore();
            SmashHud(on: false);
            ResetBoost(on: false);
            ClearBeams();
        }

        private void OnSceneChanged(Scene a, Scene b)
        {
            Cleanup();
            modded.Clear();
            otherVersion.Clear();
            asked.Clear();
            nextAsk = 0f;
            StopAllCoroutines();
        }

        private sealed class BeamView
        {
            public GameObject Go;

            public LineRenderer Line;

            public LineRenderer Glow;

            public LineRenderer Haze;

            public AudioSource Hum;

            public AudioSource Hum2;

            public float Level;

            public Vector3 End;

            public Vector3 Shown;

            // the other player's facing when their latest beam message left (STRAFTH 1.7.9 on)
            public float Yaw;

            public bool HasYaw;

            public readonly Vector2[] Wobble = new Vector2[12];

            public float Seen;

            public float NextJitter;

            public bool On;
        }


        private sealed class BoostShot
        {
            public Vector3 Pos;

            public Vector3 Dir;

            public float Age;
        }


        private const float BeamRange = 32f;


        private const float BeamHit = 0.09f;


        private const float BeamTick = 0.0256f;




        private const float BeamFat = 0.14f;


        private const float BeamSend = 0.1f;


        private const float BeamShow = 0.05f;


        private const float DecayFloor = 4f;




        private const float DecayStep = 0.2f;


        private static readonly RaycastHit[] beamHits = new RaycastHit[24];


        private bool beaming;


        private float beamNextTick;


        private float beamNextSend;


        private float beamNextShow;


        private readonly Dictionary<ulong, float> beamDealt = new Dictionary<ulong, float>();


        private readonly Dictionary<ulong, BeamView> beams = new Dictionary<ulong, BeamView>();


        private static readonly RaycastHit[] beamBodies = new RaycastHit[16];


        private float nextDecay;


        private const int BeamPoints = 12;


        private static readonly Vector3[] beamPts = new Vector3[12];


        private readonly Dictionary<Weapon, KeyValuePair<Transform, Vector3>> barrels = new Dictionary<Weapon, KeyValuePair<Transform, Vector3>>();


        private const float HandToBarrel = 1.1f;


        private readonly Dictionary<ulong, Transform> hands = new Dictionary<ulong, Transform>();


        private static readonly FieldInfo FpArmsField = AccessTools.Field(typeof(PlayerSetup), "fpArms");


        private static readonly FieldInfo SetupCameras = AccessTools.Field(typeof(PlayerSetup), "cameras");


        private static AudioClip hum;


        private const float BoostSpeed = 70f;


        private const float BoostEvery = 0.8f;


        private const float BoostLife = 1.2f;


        private readonly List<BoostShot> boostShots = new List<BoostShot>();


        private readonly List<Weapon> unscoped = new List<Weapon>();


        private float boostReady;


        private const int RankEnd = 9;


        private const int RankFight = 8;


        private const int RankLife = 7;


        private const int RankMulti = 6;


        private const int RankStreak = 5;


        private const int RankLimit = 4;


        private const int RankKo = 4;


        private const int RankLead = 3;


        private const float ChainTime = 3f;


        private int seenKills;


        private int seenDeaths;


        private int streak;


        private int chain;


        private int leadState;


        private int limitCalled;


        private float lastKillAt;


        private bool minuteCalled;


        private readonly int[] gunShots = new int[4];


        private readonly int[] gunHits = new int[4];


        private double clockOffset;


        private bool clockSet;


        private static readonly FieldInfo CamTimer = AccessTools.Field(typeof(KillCam), "timer");


        private static readonly FieldInfo CamFree = AccessTools.Field(typeof(KillCam), "freeCam");


        private static readonly FieldInfo CamHp = AccessTools.Field(typeof(KillCam), "playerHpText");


        private static readonly FieldInfo CamName = AccessTools.Field(typeof(KillCam), "playerNameText");


        private static readonly FieldInfo CamSwitch = AccessTools.Field(typeof(KillCam), "switchCamText");


        private static readonly FieldInfo[] CamTexts = new FieldInfo[3] { CamHp, CamName, CamSwitch };


        private bool outCam;


        private GameObject outBody;


        private Camera outPlayerCam;


        private AudioListener outPlayerEar;


        private GameObject outGraphics;


        private const float BlastNear = 0.72f;








        private const float RocketSize = 0.12f;


        private readonly Dictionary<ulong, int> lastGun = new Dictionary<ulong, int>();


        private readonly HashSet<ulong> pendingHeads = new HashSet<ulong>();


        private Weapon emptyGun;


        private float emptySince;








        private const float BendRate = 12.5f;


        private const float BrakeRate = 0.25f;


        private const float SteerBuild = 1.1f;


        private float steerHeld;


        private Vector3 steerWish;


        private readonly HashSet<ulong> onGround = new HashSet<ulong>();


        private int groundSent = -1;


        private float groundAt = -10f;


        private float groundSentAt;


        private static readonly FieldInfo LeanLeft = AccessTools.Field(typeof(FirstPersonController), "isLeaningLeft");


        private static readonly FieldInfo LeanRight = AccessTools.Field(typeof(FirstPersonController), "isLeaningRight");


        private FirstPersonController leanOff;


        private const int BodyLayer = 2048;


        private static readonly Color[] PctStops = new Color[5]
        {
            Color.white,
            new Color(1f, 0.92f, 0.25f),
            new Color(1f, 0.55f, 0.12f),
            new Color(0.95f, 0.16f, 0.1f),
            new Color(0.45f, 0.02f, 0.02f)
        };


        private static readonly float[] PctAt = new float[5] { 0f, 50f, 100f, 150f, 220f };


        private readonly Dictionary<TextMeshProUGUI, string> tagTexts = new Dictionary<TextMeshProUGUI, string>();


        private readonly Dictionary<PlayerHealth, List<Collider>> mates = new Dictionary<PlayerHealth, List<Collider>>();


        private const int HitboxLayer = 11;


        public bool BoostOn { get; private set; }


        public static bool NoZoom
        {
            get
            {
                if (I != null && I.arena != null)
                {
                    return I.BoostOn;
                }
                return false;
            }
        }


        public static bool WatchLocked
        {
            get
            {
                if (I != null)
                {
                    return I.outCam;
                }
                return false;
            }
        }


        private bool OutOfLives
        {
            get
            {
                if (Mode.Smash)
                {
                    if (!Spectating)
                    {
                        return LineOf(Net.Me).State == 2;
                    }
                    return false;
                }
                if (Mode.Rounds)
                {
                    return Spectating;
                }
                return false;
            }
        }


        public ulong WatchedId
        {
            get
            {
                KillCam killCam = (outCam ? Game.KillCam : null);
                if (killCam == null || killCam.enemy == null || (CamFree != null && (bool)CamFree.GetValue(killCam)))
                {
                    return 0uL;
                }
                PlayerHealth componentInParent = killCam.enemy.GetComponentInParent<PlayerHealth>();
                if (!(componentInParent != null))
                {
                    return 0uL;
                }
                return Game.SteamOf(componentInParent);
            }
        }


        private void BeamAwake()
        {
            Net.On("lgb", OnBeam);
            Net.On("lgd", delegate(ulong from, string[] f)
            {
                if (IsHost && f.Length > 1)
                {
                    HostBeam(from, ULong(f[0]), Float(f[1]));
                }
            });
        }


        private void TickBeam(FirstPersonController p)
        {
            HostDecay();
            if (!Mode.Beam || arena == null)
            {
                if (beaming)
                {
                    StopBeam();
                }
                return;
            }
            // the beam checks its hits now, before LateUpdate puts the players in place (only the beam needs it here)
            ApplyPoses();
            Weapon rightW = gear.RightW;
            Camera playerCamera = p.playerCamera;
            bool firing = false;
            if (rightW != null && playerCamera != null && GunTags.KindOf(rightW) == GunKind.Lightning && !Spectating && !Frozen && !Over && rightW.isActiveAndEnabled)
            {
                PauseManager pm = PauseManager.Instance;
                bool blocked = (pm != null && (pm.pause || pm.chatting)) || Shell.IsOpen || Game.Typing;
                InputAction fire = (rightW.invertFire ? p.fire2 : p.fire1);
                PlayerHealth ph = p.GetComponent<PlayerHealth>();
                firing = !blocked && fire != null && fire.ReadValue<float>() > 0.1f && ph != null && ph.sync___get_value_health() > 0f;
            }
            if (!firing)
            {
                if (beaming)
                {
                    StopBeam();
                }
                return;
            }
            if (!beaming)
            {
                beaming = true;
                beamNextTick = (beamNextSend = (beamNextShow = Time.time));
                if (Time.time < myImmuneUntil)
                {
                    myImmuneUntil = 0f;
                    Net.Send(host, "unshield");
                }
            }
            Vector3 end;
            Vector3 reach;
            ulong target = BeamAim(p, playerCamera, out end, out reach);
            if (Time.time - beamNextTick > 0.25f)
            {
                beamNextTick = Time.time;
            }
            while (Time.time >= beamNextTick)
            {
                beamNextTick += BeamTick;
                shots++;
                if (target != 0L)
                {
                    hits++;
                    beamDealt.TryGetValue(target, out var value);
                    beamDealt[target] = value + BeamHit;
                    // (no hit sparks for now)
                }
            }
            if (Time.time >= beamNextSend)
            {
                beamNextSend = Time.time + BeamSend;
                SendDealt();
            }
            // the others get how far it reaches (a wall, or its full length) and each screen stops it at the first
            // player in its way there, like in Quake Live; yours stops at the player you hit. Both stay on the
            // crosshair line, only the length changes.
            Vector3 shown = arena.Local(reach);
            if (Time.time >= beamNextShow)
            {
                beamNextShow = Time.time + BeamShow;
                CultureInfo invariantCulture = CultureInfo.InvariantCulture;
                foreach (ulong to in SendList())
                {
                    if (to != Net.Me)
                    {
                        Net.Send(to, "lgb", 1, shown.x.ToString("0.##", invariantCulture), shown.y.ToString("0.##", invariantCulture), shown.z.ToString("0.##", invariantCulture), p.transform.eulerAngles.y.ToString("0.#", invariantCulture));
                    }
                }
            }
            BeamView beamView = View(Net.Me);
            beamView.On = true;
            beamView.Seen = Time.time;
            beamView.End = (beamView.Shown = arena.Local(end));
        }


        private void SendDealt()
        {
            if (beamDealt.Count == 0)
            {
                return;
            }
            CultureInfo invariantCulture = CultureInfo.InvariantCulture;
            foreach (KeyValuePair<ulong, float> dealt in beamDealt)
            {
                if (IsHost)
                {
                    HostBeam(Net.Me, dealt.Key, dealt.Value);
                    continue;
                }
                Net.Send(host, "lgd", dealt.Key, dealt.Value.ToString("0.###", invariantCulture));
            }
            beamDealt.Clear();
            Sounds.Body(gameToo: true);
        }


        private void StopBeam()
        {
            beaming = false;
            SendDealt();
            if (beams.TryGetValue(Net.Me, out var value))
            {
                value.On = false;
            }
            if (arena == null)
            {
                return;
            }
            foreach (ulong to in SendList())
            {
                if (to != Net.Me)
                {
                    Net.Send(to, "lgb", 0);
                }
            }
        }


        private ulong BeamAim(FirstPersonController p, Camera cam, out Vector3 end, out Vector3 reach)
        {
            Vector3 position = cam.transform.position;
            Vector3 forward = cam.transform.forward;
            end = position + forward * BeamRange;
            Transform root = p.transform.root;
            float wallDist = BeamRange;
            int count = Physics.RaycastNonAlloc(position, forward, beamHits, BeamRange, -1, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = beamHits[i].collider;
                if (!(c == null) && !c.transform.IsChildOf(root) && !(c.GetComponentInParent<PlayerHealth>() != null) && beamHits[i].distance < wallDist)
                {
                    wallDist = beamHits[i].distance;
                    end = beamHits[i].point;
                }
            }
            reach = end;
            count = Physics.SphereCastNonAlloc(position, BeamFat, forward, beamBodies, wallDist, BodyLayer, QueryTriggerInteraction.Collide);
            float bestDist = float.MaxValue;
            ulong best = 0uL;
            for (int j = 0; j < count; j++)
            {
                Collider c = beamBodies[j].collider;
                if (!(c == null) && !c.transform.IsChildOf(root) && !(beamBodies[j].distance >= bestDist))
                {
                    ulong id = Member(c.GetComponentInParent<PlayerHealth>());
                    if (id != 0L && id != Net.Me)
                    {
                        bestDist = beamBodies[j].distance;
                        best = id;
                    }
                }
            }
            if (best != 0L)
            {
                end = position + forward * Mathf.Max(0.5f, bestDist + BeamFat);
            }
            return best;
        }


        private void HostDecay()
        {
            if (!Running || !Mode.Beam || Over || Frozen || Time.time < graceUntil || Time.time < nextDecay)
            {
                return;
            }
            nextDecay = Time.time + DecayStep;
            foreach (ulong id in roster)
            {
                PlayerHealth ph = HealthOf(id);
                if (!(ph == null))
                {
                    float hp = ph.sync___get_value_health();
                    if (hp > DecayFloor)
                    {
                        ph.sync___set_value_health(Mathf.Max(DecayFloor, hp - 0.016f), asServer: true);
                    }
                }
            }
        }


        private void HostBeam(ulong from, ulong vid, float dmg)
        {
            if (!Running || !Mode.Beam || from == vid || !roster.Contains(from) || !roster.Contains(vid) || Over || Frozen || JustFragged(vid))
            {
                return;
            }
            // the beam deals BeamHit every BeamTick: a quarter more than that a second, half a second of it at once
            dmg = Spend(from, Mathf.Clamp(dmg, 0f, 1.7578126f), BeamHit / BeamTick * 1.25f, BeamHit / BeamTick * 0.5f);
            PlayerHealth victim = HealthOf(vid);
            PlayerHealth shooter = HealthOf(from);
            if (victim == null || shooter == null || dmg <= 0f)
            {
                return;
            }
            float hp = victim.sync___get_value_health();
            if (!(hp <= 0f) && !(shooter.sync___get_value_health() <= 0f))
            {
                float taken = Mathf.Min(dmg, hp);
                shooter.sync___set_value_health(Mathf.Min(8f, shooter.sync___get_value_health() + taken * Mode.Vamp), asServer: true);
                lastHit[vid] = new KeyValuePair<ulong, float>(from, Time.time);
                if (hp - dmg > 0f)
                {
                    victim.sync___set_value_health(hp - dmg, asServer: true);
                }
                else
                {
                    Frag(vid, from);
                }
            }
        }


        private void OnBeam(ulong from, string[] f)
        {
            if (arena == null || from == Net.Me || !roster.Contains(from) || f.Length == 0)
            {
                return;
            }
            BeamView beamView = View(from);
            if (Int(f[0]) != 1 || f.Length < 4)
            {
                beamView.On = false;
                return;
            }
            Vector3 at = new Vector3(Float(f[1]), Float(f[2]), Float(f[3]));
            if (!beamView.On)
            {
                beamView.Shown = at;
            }
            beamView.End = at;
            beamView.HasYaw = f.Length >= 5;
            if (beamView.HasYaw) beamView.Yaw = Float(f[4]);
            beamView.On = true;
            beamView.Seen = Time.time;
        }


        private BeamView View(ulong id)
        {
            if (beams.TryGetValue(id, out var value) && value.Go != null)
            {
                return value;
            }
            value = new BeamView
            {
                Go = new GameObject("ST_Beam")
            };
            if (arena != null && arena.Root != null)
            {
                value.Go.transform.SetParent(arena.Root.transform, worldPositionStays: false);
            }
            value.Haze = BeamLine(value.Go, "haze", 0.7f * BeamSize, new Color(0f, 0f, 0f, 0.1f), 0);
            value.Glow = BeamLine(value.Go, "glow", 0.4f * BeamSize, new Color(0f, 0f, 0f, 0.24f), 1);
            value.Line = BeamLine(value.Go, "core", 0.2f * BeamSize, new Color(0f, 0f, 0f, 1f), 2);
            value.Hum = HumSource(value.Go, id == Net.Me);
            value.Hum2 = HumSource(value.Go, id == Net.Me);
            beams[id] = value;
            return value;
        }


        // The beam's width along it. Its width is in the world, so the parts close to you looked much bigger:
        // a beam hitting you up close (or yours on someone close) swelled up and seemed to lock on. Closer than
        // 8m it's thinned in step with the distance, so on screen it stays about as wide as it is 8m away (never
        // under a floor, so your own beam still starts a little wider at the gun).
        private static readonly Keyframe[] widthKeys = new Keyframe[12];
        private static readonly AnimationCurve widthCurve = new AnimationCurve();
        private const float BeamFullWidthAt = 8f;
        // how thick the beam is drawn (1 was the first size)
        private const float BeamSize = 0.7f;

        private static AnimationCurve BeamWidths(Vector3 eye, float floor)
        {
            for (int j = 0; j < BeamPoints; j++)
            {
                float t = (float)j / (BeamPoints - 1);
                float shape = t < 0.08f ? Mathf.Lerp(0.45f, 1f, t / 0.08f) : 1f;
                float near = Mathf.Clamp(Vector3.Distance(eye, beamPts[j]) / BeamFullWidthAt, floor, 1f);
                widthKeys[j] = new Keyframe(t, shape * near);
            }
            widthCurve.keys = widthKeys;
            return widthCurve;
        }

        private static LineRenderer BeamLine(GameObject parent, string name, float width, Color c, int order)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent.transform, worldPositionStays: false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = Shields.LineMaterial();
            lr.useWorldSpace = true;
            lr.positionCount = BeamPoints;
            lr.widthMultiplier = width;
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.08f, 1f), new Keyframe(1f, 1f));
            Color startColor = (lr.endColor = c);
            lr.startColor = startColor;
            lr.numCapVertices = 4;
            lr.sortingOrder = order;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }


        private void DrawBeams()
        {
            if (beams.Count == 0)
            {
                return;
            }
            FirstPersonController localPlayer = Game.LocalPlayer;
            foreach (KeyValuePair<ulong, BeamView> beam in beams)
            {
                BeamView value = beam.Value;
                if (value.Go == null)
                {
                    continue;
                }
                bool on = value.On && Time.time - value.Seen < 0.3f && arena != null;
                Vector3 from = Vector3.zero;
                Camera camera = null;
                Camera drawBy = null;
                int layer = 0;
                if (on)
                {
                    if (beam.Key == Net.Me)
                    {
                        camera = ((localPlayer != null) ? localPlayer.playerCamera : null);
                        from = Muzzle(gear.RightW, camera, localPlayer, out drawBy, out layer);
                    }
                    else
                    {
                        from = RemoteMuzzle(beam.Key, arena.World(value.Shown));
                    }
                    on = from != Vector3.zero;
                }
                if (!on)
                {
                    if (value.Line.enabled)
                    {
                        value.Line.enabled = false;
                        value.Glow.enabled = false;
                        value.Haze.enabled = false;
                    }
                    if (value.Hum.isPlaying)
                    {
                        value.Level = Mathf.MoveTowards(value.Level, 0f, Time.deltaTime * 24f);
                        SetHum(value);
                        if (value.Level <= 0.001f)
                        {
                            value.Hum.Stop();
                            value.Hum2.Stop();
                        }
                    }
                    continue;
                }
                value.Shown = ((beam.Key == Net.Me || value.HasYaw) ? value.End : Vector3.Lerp(value.Shown, value.End, Mathf.Clamp01(Time.deltaTime * 25f)));
                Vector3 to = arena.World(value.Shown);
                if (beam.Key == Net.Me)
                {
                    // where your crosshair points this frame, not the frame before (the hit is worked out before the
                    // view turns): the same distance out
                    if (camera != null)
                    {
                        Vector3 eye = camera.transform.position;
                        to = eye + camera.transform.forward * (to - eye).magnitude;
                    }
                }
                else if (value.HasYaw)
                {
                    // theirs turns with them: their beam messages come 20 times a second over the network, so the
                    // beam is turned by however much they've turned since theirs was sent, around them
                    PlayerHealth them = HealthOf(beam.Key);
                    if (them != null)
                    {
                        Vector3 pivot = them.transform.position + Vector3.up * 1.5f;
                        float turned = Mathf.DeltaAngle(value.Yaw, them.transform.eulerAngles.y);
                        to = pivot + Quaternion.Euler(0f, turned, 0f) * (to - pivot);
                    }
                }
                if (beam.Key != Net.Me) to = ClipToBodies(beam.Key, from, to);
                if (drawBy != null)
                {
                    Vector3 onScreen = camera.WorldToScreenPoint(to);
                    to = drawBy.ScreenToWorldPoint(new Vector3(onScreen.x, onScreen.y, Mathf.Clamp(onScreen.z, 0.5f, drawBy.farClipPlane * 0.9f)));
                }
                if (value.Go.layer != layer)
                {
                    value.Go.layer = layer;
                    foreach (Transform seg in value.Go.transform)
                    {
                        seg.gameObject.layer = layer;
                    }
                }
                if (Time.time >= value.NextJitter)
                {
                    value.NextJitter = Time.time + 0.04f;
                    for (int i = 0; i < BeamPoints; i++)
                    {
                        float wobble = Mathf.Sin((float)i / 11f * MathF.PI) * 0.03f;
                        value.Wobble[i] = new Vector2(UnityEngine.Random.Range(0f - wobble, wobble), UnityEngine.Random.Range(0f - wobble, wobble));
                    }
                }
                Vector3 span = to - from;
                Vector3 side = Vector3.Cross(span, Vector3.up);
                if (side.sqrMagnitude < 0.0001f)
                {
                    side = Vector3.right;
                }
                side.Normalize();
                Vector3 lift = Vector3.Cross(side, span.normalized);
                for (int j = 0; j < BeamPoints; j++)
                {
                    float t = (float)j / 11f;
                    beamPts[j] = from + span * t + side * value.Wobble[j].x + lift * value.Wobble[j].y;
                }
                value.Line.SetPositions(beamPts);
                value.Glow.SetPositions(beamPts);
                value.Haze.SetPositions(beamPts);
                Camera viewer = drawBy != null ? drawBy : (localPlayer != null ? localPlayer.playerCamera : null);
                if (viewer != null)
                {
                    AnimationCurve widths = BeamWidths(viewer.transform.position, beam.Key == Net.Me ? 0.4f : 0.15f);
                    value.Line.widthCurve = widths;
                    value.Glow.widthCurve = widths;
                    value.Haze.widthCurve = widths;
                }
                if (!value.Line.enabled)
                {
                    value.Line.enabled = true;
                    value.Glow.enabled = true;
                    value.Haze.enabled = true;
                }
                value.Go.transform.position = from;
                float target = Mathf.Min(1.6f, Gear.GunVolumeNow() * ((beam.Key == Net.Me) ? 2.56f : 1.536f));
                if (!value.Hum.isPlaying)
                {
                    value.Level = 0f;
                    SetHum(value);
                    value.Hum.Play();
                    value.Hum2.Play();
                }
                value.Level = Mathf.MoveTowards(value.Level, target, Time.deltaTime * 40f);
                SetHum(value);
            }
        }


        private static GameObject[] SetupArms(PlayerSetup s)
        {
            if (!(FpArmsField != null))
            {
                return null;
            }
            return FpArmsField.GetValue(s) as GameObject[];
        }


        private Transform HandOf(ulong id, PlayerHealth ph)
        {
            if (hands.TryGetValue(id, out var value) && value != null)
            {
                return value;
            }
            if (ph == null)
            {
                return null;
            }
            PlayerSetup setup = ph.GetComponent<PlayerSetup>();
            GameObject[] arms = ((setup != null) ? SetupArms(setup) : null);
            Vector3 position = ph.transform.position;
            float lowest = float.MaxValue;
            Animator[] componentsInChildren = ph.GetComponentsInChildren<Animator>(includeInactive: true);
            foreach (Animator an in componentsInChildren)
            {
                if (an == null || !an.isHuman)
                {
                    continue;
                }
                Transform boneTransform = an.GetBoneTransform(HumanBodyBones.RightHand);
                Transform boneTransform2 = an.GetBoneTransform(HumanBodyBones.Hips);
                bool live = an.enabled && an.gameObject.activeInHierarchy;
                bool isArm = arms != null && Array.Exists(arms, (GameObject x) => x != null && (x.transform.IsChildOf(an.transform) || an.transform.IsChildOf(x.transform)));
                if (!(boneTransform == null || !live || isArm))
                {
                    float drop = ((boneTransform2 != null) ? (boneTransform2.position.y - position.y) : 99f);
                    if (drop < lowest)
                    {
                        lowest = drop;
                        value = boneTransform;
                    }
                }
            }
            if (value != null)
            {
                hands[id] = value;
            }
            return value;
        }


        // Someone else's beam stops at the first player between their gun and where it reaches, you included, on
        // your screen: it never shows through anyone.
        private Vector3 ClipToBodies(ulong shooter, Vector3 from, Vector3 to)
        {
            Vector3 span = to - from;
            float len = span.magnitude;
            if (len < 0.05f) return to;
            Vector3 dir = span / len;
            PlayerHealth sh = HealthOf(shooter);
            Transform shooterRoot = sh != null ? sh.transform.root : null;
            FirstPersonController me = Game.LocalPlayer;
            Transform myRoot = me != null ? me.transform.root : null;
            float best = len;
            int n = Physics.SphereCastNonAlloc(from, 0.05f, dir, beamBodies, len, BodyLayer, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                Collider c = beamBodies[i].collider;
                if (c == null || beamBodies[i].distance <= 0f) continue;
                if (shooterRoot != null && c.transform.IsChildOf(shooterRoot)) continue;
                if (beamBodies[i].distance < best) best = beamBodies[i].distance;
            }
            // you: an upright capsule around your body (your own hitboxes aren't always there on your screen)
            if (me != null && shooterRoot != myRoot)
            {
                Vector3 feet = me.transform.position;
                float t = ThroughCapsule(from, dir, best, feet + Vector3.up * 0.35f, feet + Vector3.up * 1.6f, 0.42f);
                if (t < best) best = Mathf.Max(0.3f, t);
            }
            return from + dir * best;
        }

        // How far along a ray it first enters a capsule (a to b, radius r), or maxT when it doesn't.
        private static float ThroughCapsule(Vector3 o, Vector3 dir, float maxT, Vector3 a, Vector3 b, float r)
        {
            Vector3 ab = b - a;
            Vector3 w = o - a;
            float abab = Vector3.Dot(ab, ab), abd = Vector3.Dot(ab, dir), abw = Vector3.Dot(ab, w), dw = Vector3.Dot(dir, w);
            float denom = abab - abd * abd;
            float t = denom > 1e-5f ? (abd * abw - abab * dw) / denom : 0f;
            t = Mathf.Clamp(t, 0f, maxT);
            float u = Mathf.Clamp01((abw + abd * t) / abab);
            Vector3 onAxis = a + ab * u;
            // the nearest point on the ray to that axis point
            t = Mathf.Clamp(Vector3.Dot(onAxis - o, dir), 0f, maxT);
            float d = Vector3.Distance(o + dir * t, onAxis);
            if (d >= r) return maxT;
            return Mathf.Max(0f, t - Mathf.Sqrt(r * r - d * d));
        }

        private Vector3 RemoteMuzzle(ulong id, Vector3 aimAt)
        {
            PlayerHealth body = HealthOf(id);
            if (body == null)
            {
                return Vector3.zero;
            }
            Vector3 chest = body.transform.position + Vector3.up * 1.5f;
            if (guns.TryGetValue(id, out var gun) && gun != null)
            {
                Weapon weapon = gun.GetComponent<Weapon>();
                if (weapon == null)
                {
                    weapon = gun.GetComponentInChildren<Weapon>();
                }
                Transform muzzle = MuzzlePoint(weapon);
                if (muzzle != null && (muzzle.position - chest).sqrMagnitude < 9f)
                {
                    return muzzle.position;
                }
            }
            Vector3 aim = aimAt - chest;
            aim = ((aim.sqrMagnitude > 0.0001f) ? aim.normalized : body.transform.forward);
            Transform hand = HandOf(id, body);
            if (!(hand != null))
            {
                return chest + Vector3.down * 0.35f + aim * 0.5f;
            }
            return hand.position + aim * HandToBarrel;
        }


        private Vector3 Muzzle(Weapon w, Camera cam, FirstPersonController p, out Camera drawBy, out int layer)
        {
            drawBy = null;
            layer = 0;
            if (cam == null)
            {
                return Vector3.zero;
            }
            Transform sp = MuzzlePoint(w);
            if (sp != null && (sp.position - cam.transform.position).sqrMagnitude < 9f)
            {
                Camera weaponCam = WeaponCamera(p);
                int spLayer = sp.gameObject.layer;
                if (weaponCam != null && weaponCam != cam && (weaponCam.cullingMask & (1 << spLayer)) != 0)
                {
                    drawBy = weaponCam;
                    layer = spLayer;
                }
                return sp.position;
            }
            if (w != null)
            {
                if (!barrels.TryGetValue(w, out var value) || value.Key == null)
                {
                    value = Barrel(w, cam.transform.position, cam.transform.forward);
                    if (value.Key != null)
                    {
                        barrels[w] = value;
                    }
                }
                if (value.Key != null && value.Key.gameObject.activeInHierarchy)
                {
                    Vector3 tip = value.Key.TransformPoint(value.Value);
                    if ((tip - cam.transform.position).sqrMagnitude < 9f)
                    {
                        Camera camera = WeaponCamera(p);
                        int layer2 = value.Key.gameObject.layer;
                        if (camera != null && camera != cam && (camera.cullingMask & (1 << layer2)) != 0)
                        {
                            drawBy = camera;
                            layer = layer2;
                        }
                        return tip;
                    }
                }
            }
            return cam.transform.position + cam.transform.right * 0.22f - cam.transform.up * 0.2f + cam.transform.forward * 0.5f;
        }


        // The gun's muzzle: the point its muzzle flash comes out of (the game's own muzzleFlashPoint, at the end of the
        // barrel), else the point its shots start from. Null when the gun or that point isn't showing.
        private static Transform MuzzlePoint(Weapon w)
        {
            if (w == null) return null;
            Transform t = w.muzzleFlashPoint;
            if (t == null)
            {
                var flash = w.GetComponentInChildren<FlashPointObject>(true);
                if (flash != null) t = flash.transform;
            }
            if (t == null || !t.gameObject.activeInHierarchy) t = w.shootPoint;
            return t != null && t.gameObject.activeInHierarchy ? t : null;
        }

        private static Camera WeaponCamera(FirstPersonController p)
        {
            if (p == null || SetupCameras == null)
            {
                return null;
            }
            PlayerSetup setup = p.GetComponent<PlayerSetup>();
            if (setup == null)
            {
                setup = p.GetComponentInParent<PlayerSetup>();
            }
            Camera[] cams = ((setup != null) ? (SetupCameras.GetValue(setup) as Camera[]) : null);
            Camera weaponCam = ((cams != null && cams.Length > 1) ? cams[1] : null);
            if (!(weaponCam != null) || !weaponCam.isActiveAndEnabled)
            {
                return null;
            }
            return weaponCam;
        }


        private static KeyValuePair<Transform, Vector3> Barrel(Weapon w, Vector3 eye, Vector3 dir)
        {
            Transform key = null;
            Vector3 value = Vector3.zero;
            float best = float.MinValue;
            Transform muzzleFlashPoint = w.muzzleFlashPoint;
            MeshFilter[] componentsInChildren = w.GetComponentsInChildren<MeshFilter>(includeInactive: false);
            foreach (MeshFilter meshFilter in componentsInChildren)
            {
                MeshRenderer mr = meshFilter.GetComponent<MeshRenderer>();
                Mesh sharedMesh = meshFilter.sharedMesh;
                if (mr == null || !mr.enabled || mr.forceRenderingOff || sharedMesh == null)
                {
                    continue;
                }
                Transform transform = meshFilter.transform;
                if ((muzzleFlashPoint != null && transform.IsChildOf(muzzleFlashPoint)) || transform.GetComponentInParent<FlashPointObject>() != null || transform.GetComponentInParent<ParticleSystem>() != null)
                {
                    continue;
                }
                string label = (transform.name + " " + ((mr.sharedMaterial != null) ? mr.sharedMaterial.name : "")).ToLowerInvariant();
                if (label.Contains("flash") || label.Contains("muzzle") || label.Contains("trail") || label.Contains("laser") || label.Contains("fx"))
                {
                    continue;
                }
                Vector3 dir2 = transform.InverseTransformDirection(dir);
                float reach;
                if (sharedMesh.isReadable && Tip(sharedMesh, dir2, out var tip))
                {
                    reach = Vector3.Dot(transform.TransformPoint(tip) - eye, dir);
                }
                else
                {
                    Bounds b = sharedMesh.bounds;
                    tip = b.center;
                    float ax = Mathf.Abs(dir2.x);
                    float ay = Mathf.Abs(dir2.y);
                    float az = Mathf.Abs(dir2.z);
                    if (ax >= ay && ax >= az)
                    {
                        tip.x += Mathf.Sign(dir2.x) * b.extents.x;
                    }
                    else if (ay >= az)
                    {
                        tip.y += Mathf.Sign(dir2.y) * b.extents.y;
                    }
                    else
                    {
                        tip.z += Mathf.Sign(dir2.z) * b.extents.z;
                    }
                    reach = Vector3.Dot(transform.TransformPoint(tip) - eye, dir);
                }
                if (!(reach <= best))
                {
                    best = reach;
                    key = transform;
                    value = tip;
                }
            }
            return new KeyValuePair<Transform, Vector3>(key, value);
        }


        private static bool Tip(Mesh mesh, Vector3 dir, out Vector3 tip)
        {
            tip = Vector3.zero;
            Vector3[] vertices;
            try
            {
                vertices = mesh.vertices;
            }
            catch
            {
                return false;
            }
            if (vertices == null || vertices.Length == 0)
            {
                return false;
            }
            float best = float.MinValue;
            Vector3[] verts = vertices;
            foreach (Vector3 lhs in verts)
            {
                best = Mathf.Max(best, Vector3.Dot(lhs, dir));
            }
            Vector3 zero = Vector3.zero;
            int bestIndex = 0;
            verts = vertices;
            foreach (Vector3 v in verts)
            {
                if (Vector3.Dot(v, dir) >= best - 0.02f)
                {
                    zero += v;
                    bestIndex++;
                }
            }
            if (bestIndex == 0)
            {
                return false;
            }
            tip = zero / bestIndex;
            return true;
        }


        private void ClearBeams()
        {
            foreach (BeamView value in beams.Values)
            {
                if (value.Go != null)
                {
                    UnityEngine.Object.Destroy(value.Go);
                }
            }
            beams.Clear();
            barrels.Clear();
            hands.Clear();
            beamDealt.Clear();
            beaming = false;
        }


        private static AudioSource HumSource(GameObject go, bool yours)
        {
            AudioSource audioSource = go.AddComponent<AudioSource>();
            audioSource.clip = HumClip();
            audioSource.loop = true;
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = (yours ? 0f : 1f);
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.minDistance = 4f;
            audioSource.maxDistance = 45f;
            audioSource.dopplerLevel = 0f;
            return audioSource;
        }


        private static void SetHum(BeamView v)
        {
            float low = Mathf.Min(1f, v.Level);
            float high = Mathf.Clamp01(v.Level - 1f);
            if (Mathf.Abs(v.Hum.volume - low) > 0.0005f)
            {
                v.Hum.volume = low;
            }
            if (Mathf.Abs(v.Hum2.volume - high) > 0.0005f)
            {
                v.Hum2.volume = high;
            }
        }


        private static AudioClip HumClip()
        {
            if (hum != null)
            {
                return hum;
            }
            float[] data = new float[44100];
            for (int i = 0; i < 44100; i++)
            {
                float t = (float)i / 44100f;
                float w = MathF.PI * 2f * t;
                float body = Mathf.Sin(w * 98f) + 0.5f * Mathf.Sin(w * 196f) + 0.3f * Mathf.Sin(w * 294f) + 0.18f * Mathf.Sin(w * 392f) + 0.1f * Mathf.Sin(w * 490f);
                float beat = 0.45f * Mathf.Sin(w * 101f) + 0.2f * Mathf.Sin(w * 203f);
                float buzz = 0.12f * Mathf.Sin(w * 587f + 0.8f * Mathf.Sin(w * 23f)) + 0.07f * Mathf.Sin(w * 881f + 0.6f * Mathf.Sin(w * 31f));
                float swell = 0.82f + 0.18f * Mathf.Sin(w * 14f);
                data[i] = (body + beat + buzz) * swell * 0.45f;
            }
            hum = AudioClip.Create("ST_LightningHum", 44100, 1, 44100, stream: false);
            hum.SetData(data, 0);
            UnityEngine.Object.DontDestroyOnLoad(hum);
            return hum;
        }


        private void ResetBoost(bool on)
        {
            BoostOn = on;
            boostShots.Clear();
            boostReady = 0f;
            Rescope();
        }


        private void TickBoost(FirstPersonController p)
        {
            if (!BoostOn)
            {
                return;
            }
            if (p.isZooming)
            {
                p.isZooming = false;
            }
            Unscope();
            TickBoostShots(p);
            if (Spectating || Frozen || Over || Time.time < boostReady || p.zoom == null)
            {
                return;
            }
            PauseManager pm = PauseManager.Instance;
            if ((pm != null && (pm.pause || pm.chatting)) || Shell.IsOpen || Game.Typing || !p.zoom.WasPressedThisFrame())
            {
                return;
            }
            Camera playerCamera = p.playerCamera;
            if (!(playerCamera == null))
            {
                boostReady = Time.time + BoostEvery;
                BoostShot boostShot = new BoostShot
                {
                    Pos = playerCamera.transform.position,
                    Dir = playerCamera.transform.forward
                };
                if (!BoostFly(p, boostShot, boostShot.Dir * 1.1f))
                {
                    boostShots.Add(boostShot);
                }
            }
        }


        private void TickBoostShots(FirstPersonController p)
        {
            float deltaTime = Time.deltaTime;
            for (int last = boostShots.Count - 1; last >= 0; last--)
            {
                BoostShot boostShot = boostShots[last];
                boostShot.Age += deltaTime;
                if (boostShot.Age > BoostLife || BoostFly(p, boostShot, boostShot.Dir * BoostSpeed * deltaTime))
                {
                    boostShots.RemoveAt(last);
                }
            }
        }


        private bool BoostFly(FirstPersonController p, BoostShot s, Vector3 step)
        {
            float magnitude = step.magnitude;
            if (magnitude < 0.0001f)
            {
                return false;
            }
            Transform root = p.transform.root;
            int count = Physics.SphereCastNonAlloc(s.Pos, RocketSize, step / magnitude, sweep, magnitude, -1, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            int hitIndex = -1;
            for (int i = 0; i < count; i++)
            {
                Collider c = sweep[i].collider;
                if (!(c == null) && !c.transform.IsChildOf(root) && !(c.GetComponentInParent<PlayerHealth>() != null) && sweep[i].distance < nearest)
                {
                    nearest = sweep[i].distance;
                    hitIndex = i;
                }
            }
            if (hitIndex < 0)
            {
                s.Pos += step;
                return false;
            }
            RaycastHit hit = sweep[hitIndex];
            bool inside = hit.distance <= 0f;
            Vector3 at = (inside ? s.Pos : hit.point);
            Vector3 hitNormal = (inside ? (-s.Dir) : hit.normal);
            Vector3 mid = (inside ? (s.Pos - s.Dir * 0.35f) : (s.Pos + step / magnitude * hit.distance + hit.normal * 0.15f));
            Ring(at + hitNormal * 0.03f, hitNormal, 0.9f);
            RocketJumpFrom(at, mid);
            return true;
        }


        private void Unscope()
        {
            Weapon rightW = gear.RightW;
            if (!(rightW == null) && rightW.ScopeAimWeapon)
            {
                rightW.ScopeAimWeapon = false;
                if (!unscoped.Contains(rightW)) unscoped.Add(rightW);
            }
        }


        private void Rescope()
        {
            foreach (Weapon w in unscoped)
            {
                if (w != null)
                {
                    w.ScopeAimWeapon = true;
                }
            }
            unscoped.Clear();
        }


        public static bool ZoomPrefix(FirstPersonController __instance)
        {
            if (!NoZoom)
            {
                return true;
            }
            __instance.isZooming = false;
            return false;
        }


        private void ResetCallouts()
        {
            seenKills = (seenDeaths = (streak = (chain = (limitCalled = 0))));
            lastKillAt = -10f;
            leadState = -2;
            minuteCalled = false;
            Announcer.Clear();
        }


        private static void Call(Announcer.Line line, int rank, string kind, float life = 3f)
        {
            Announcer.Say(line, rank, kind, life);
        }


        private void CallFight()
        {
            Call(Announcer.Line.Fight, RankFight, "fight", 1.5f);
        }


        private void CallEnd(bool won)
        {
            Call(won ? Announcer.Line.Victory : Announcer.Line.Defeat, RankEnd, "end", 6f);
        }


        private void AddStreak(int n)
        {
            int was = streak;
            streak += n;
            if (was < 15 && streak >= 15)
            {
                Call(Announcer.Line.Streak15, RankStreak, "streak");
            }
            else if (was < 10 && streak >= 10)
            {
                Call(Announcer.Line.Streak10, RankStreak, "streak");
            }
            else if (was < 5 && streak >= 5)
            {
                Call(Announcer.Line.Streak5, RankStreak, "streak");
            }
        }


        private int Chain(int n)
        {
            chain = ((Time.time - lastKillAt <= ChainTime) ? (chain + n) : n);
            lastKillAt = Time.time;
            return chain;
        }


        private void TickCallouts()
        {
            if (Mode.Smash || Spectating || !roster.Contains(Net.Me) || !Board.TryGetValue(Net.Me, out var value))
            {
                return;
            }
            if (value.Deaths > seenDeaths)
            {
                streak = 0;
                chain = 0;
            }
            seenDeaths = value.Deaths;
            if (value.Kills > seenKills)
            {
                int n = value.Kills - seenKills;
                int chainNow = Chain(n);
                if (!Mode.Rounds)
                {
                    if (chainNow >= 3)
                    {
                        Call(Announcer.Line.MultiKill, RankMulti, "multi");
                    }
                    else if (chainNow == 2)
                    {
                        Call(Announcer.Line.DoubleKill, RankMulti, "multi");
                    }
                }
                AddStreak(n);
            }
            seenKills = value.Kills;
            if (Over)
            {
                return;
            }
            // who's in front: by kills, or in gun game by how far along the guns
            bool gg = Mode.GunGame;
            int mine = gg ? value.Level : value.Kills;
            int best = 0;
            foreach (KeyValuePair<ulong, Line> row in Board)
            {
                if (row.Key != Net.Me)
                {
                    best = Mathf.Max(best, gg ? row.Value.Level : row.Value.Kills);
                }
            }
            int kills = Mathf.Max(mine, best);
            if (roster.Count >= 2)
            {
                int lead = ((mine > best) ? 1 : ((mine != best) ? (-1) : 0));
                if (leadState != -2 && lead != leadState)
                {
                    switch (lead)
                    {
                    case 1:
                        Call(Announcer.Line.TakenLead, RankLead, "lead");
                        break;
                    case -1:
                        if (leadState == 1)
                        {
                            Call(Announcer.Line.LostLead, RankLead, "lead");
                        }
                        break;
                    }
                }
                leadState = lead;
            }
            // gun game: the golden impetus is the last frag, five guns before it five frags left
            if (gg)
            {
                int left = GunGame.Last - kills;
                if (left == 0 && (limitCalled & 2) == 0)
                {
                    limitCalled |= 3;
                    Call(Announcer.Line.OneFragLeft, RankLimit, "limit");
                }
                else if (left > 0 && left <= 4 && (limitCalled & 1) == 0)
                {
                    limitCalled |= 1;
                    Call(Announcer.Line.FiveFragsLeft, RankLimit, "limit");
                }
            }
            else if (killLimit > 0 && !Mode.Rounds)
            {
                int left = killLimit - kills;
                if (left == 1 && (limitCalled & 2) == 0)
                {
                    limitCalled |= 3;
                    Call(Announcer.Line.OneFragLeft, RankLimit, "limit");
                }
                else if (left > 1 && left <= 5 && killLimit > 5 && (limitCalled & 1) == 0)
                {
                    limitCalled |= 1;
                    Call(Announcer.Line.FiveFragsLeft, RankLimit, "limit");
                }
            }
            if (!(timeLimit > 60f) || minuteCalled || countdownTick >= 0)
            {
                return;
            }
            float timeLeft = timeLimit - (Time.time - startedAt - 3f);
            if (timeLeft <= 60f)
            {
                minuteCalled = true;
                if (timeLeft > 50f)
                {
                    Call(Announcer.Line.OneMinute, RankLimit, "time");
                }
            }
        }


        private void CallDown(ulong victim, ulong killer, int lives)
        {
            if (Spectating || !roster.Contains(Net.Me))
            {
                return;
            }
            if (victim == Net.Me)
            {
                streak = 0;
                chain = 0;
                if (lives == 1)
                {
                    Call(Announcer.Line.LastLife, RankLife, "life");
                }
            }
            else if (killer == Net.Me && SidesLeft() > 1)
            {
                if (Chain(1) >= 2)
                {
                    Call(Announcer.Line.DoubleKnockout, RankMulti, "multi");
                }
                else if (lives <= 0)
                {
                    Call(Announcer.Line.Eliminated, RankStreak, "multi");
                }
                else
                {
                    Call(Announcer.Line.Knockout, RankKo, "multi");
                }
                AddStreak(1);
            }
        }


        private int SidesLeft()
        {
            HashSet<ulong> sides = new HashSet<ulong>();
            foreach (ulong id in roster)
            {
                if (LineOf(id).State != 2)
                {
                    int team = TeamOf(id);
                    sides.Add((team > 0) ? ((ulong)team) : id);
                }
            }
            return sides.Count;
        }


        private bool Mine(Weapon w)
        {
            if (gear.Holds(w))
            {
                return true;
            }
            PlayerHealth holder = HolderOf(w);
            if (holder != null)
            {
                return Game.SteamOf(holder) == Net.Me;
            }
            return false;
        }


        private static PlayerHealth HolderOf(Weapon w)
        {
            ItemBehaviour ib = w.GetComponent<ItemBehaviour>();
            if (!(ib != null) || !(ib.playerPickup != null))
            {
                return null;
            }
            return ib.playerPickup.GetComponent<PlayerHealth>();
        }


        public string ShownName(ulong id)
        {
            if (!TeamsOn)
            {
                return Game.NameOf(id);
            }
            return Game.PlainName(id);
        }


        public static Color TeamOutline(int team)
        {
            return team switch
            {
                1 => new Color(0f, 0.95f, 1f),
                2 => new Color(1f, 0.9f, 0f),
                3 => new Color(1f, 0.08f, 0.08f),
                4 => new Color(0.1f, 1f, 0.2f),
                _ => OutlineHandler.EnemyColor,
            };
        }


        public static string TeamName(int team)
        {
            return team switch
            {
                1 => "blue",
                2 => "yellow",
                3 => "red",
                4 => "green",
                _ => "team " + team,
            };
        }


        public int HealthShown(ulong id)
        {
            PlayerHealth ph = HealthOf(id);
            if (!(ph != null))
            {
                return 0;
            }
            return Mathf.Max(0, Mathf.CeilToInt(ph.sync___get_value_health() * 25f - 0.01f));
        }


        private int StartSpawn(ulong id)
        {
            int count = Stage.Spawns.Length;
            if (count == 0)
            {
                return 0;
            }
            int index = Mathf.Max(0, roster.IndexOf(id));
            if (!TeamsOn)
            {
                return index % count;
            }
            int[] taken = new int[count];
            List<int> used = new List<int>();
            for (int i = 1; i <= 4; i++)
            {
                List<ulong> members = new List<ulong>();
                foreach (ulong other in roster)
                {
                    if (TeamOf(other) == i)
                    {
                        members.Add(other);
                    }
                }
                if (members.Count == 0)
                {
                    continue;
                }
                int first = -1;
                float farthest = -1f;
                for (int j = 0; j < count; j++)
                {
                    if (taken[j] != 0)
                    {
                        continue;
                    }
                    float gap = float.MaxValue;
                    foreach (int u in used)
                    {
                        gap = Mathf.Min(gap, (Stage.Spawns[j] - Stage.Spawns[u]).sqrMagnitude);
                    }
                    if (used.Count == 0)
                    {
                        gap = -j;
                    }
                    if (gap > farthest)
                    {
                        farthest = gap;
                        first = j;
                    }
                }
                if (first < 0)
                {
                    break;
                }
                List<int> group = new List<int> { first };
                taken[first] = i;
                while (group.Count < members.Count)
                {
                    int nearest = -1;
                    float nearestSq = float.MaxValue;
                    for (int k = 0; k < count; k++)
                    {
                        if (taken[k] == 0)
                        {
                            float sqrMagnitude = (Stage.Spawns[k] - Stage.Spawns[first]).sqrMagnitude;
                            if (sqrMagnitude < nearestSq)
                            {
                                nearestSq = sqrMagnitude;
                                nearest = k;
                            }
                        }
                    }
                    if (nearest < 0)
                    {
                        group.Add(first);
                        continue;
                    }
                    taken[nearest] = i;
                    group.Add(nearest);
                }
                used.AddRange(group);
                int slot = members.IndexOf(id);
                if (slot >= 0)
                {
                    return group[slot];
                }
            }
            return index % count;
        }


        private double SharedTime()
        {
            double unscaledTimeAsDouble = Time.unscaledTimeAsDouble;
            TimeManager timeManager = InstanceFinder.TimeManager;
            if (timeManager == null || timeManager.TickDelta <= 0.0)
            {
                return unscaledTimeAsDouble;
            }
            double offset = (double)timeManager.Tick * timeManager.TickDelta - unscaledTimeAsDouble;
            if (!clockSet || Math.Abs(offset - clockOffset) > 0.5)
            {
                clockOffset = offset;
                clockSet = true;
            }
            else
            {
                clockOffset += (offset - clockOffset) * Math.Min(1.0, (double)Time.unscaledDeltaTime * 0.5);
            }
            return unscaledTimeAsDouble + clockOffset;
        }


        private void TickMovers(FirstPersonController p)
        {
            if (arena == null || arena.Movers.Count == 0)
            {
                return;
            }
            CharacterController cc = ((p != null) ? p.characterController : null);
            bool riding = cc != null && cc.enabled && !Spectating && !SmashDown;
            Arena.MovingPart movingPart = (riding ? Under(p) : null);
            Vector3 partPos = movingPart?.T.position ?? Vector3.zero;
            double arg = SharedTime();
            foreach (Arena.MovingPart mover in arena.Movers)
            {
                if (mover.T != null)
                {
                    mover.T.localPosition = mover.Home + mover.At(arg);
                }
            }
            Physics.SyncTransforms();
            if (!riding)
            {
                return;
            }
            if (movingPart != null && movingPart.T != null)
            {
                Vector3 motion = movingPart.T.position - partPos;
                if (motion.sqrMagnitude > 1E-08f)
                {
                    cc.Move(motion);
                }
            }
            PushOut(p, cc);
        }


        private Arena.MovingPart Under(FirstPersonController p)
        {
            if (!Physics.Raycast(p.transform.position + Vector3.up * 0.3f, Vector3.down, out var hitInfo, 0.6f, -1, QueryTriggerInteraction.Ignore))
            {
                return null;
            }
            foreach (Arena.MovingPart mover in arena.Movers)
            {
                if (mover.C == hitInfo.collider)
                {
                    return mover;
                }
            }
            return null;
        }


        private void PushOut(FirstPersonController p, CharacterController cc)
        {
            Bounds b = cc.bounds;
            foreach (Arena.MovingPart mover in arena.Movers)
            {
                if (!(mover.C == null) && mover.C.bounds.Intersects(b) && Physics.ComputePenetration(cc, cc.transform.position, cc.transform.rotation, mover.C, mover.T.position, mover.T.rotation, out var direction, out var distance))
                {
                    p.transform.position += direction * (distance + 0.01f);
                    Physics.SyncTransforms();
                    b = cc.bounds;
                }
            }
        }


        private void TickOutCam(FirstPersonController p)
        {
            bool watching = OutOfLives && p != null && arena != null;
            if (watching != outCam)
            {
                OutCam(watching, p);
            }
            if (!SmashDown)
            {
                return;
            }
            GameObject[] kit = myKit;
            foreach (GameObject gameObject in kit)
            {
                Weapon weapon = ((gameObject != null) ? gameObject.GetComponent<Weapon>() : null);
                if (weapon != null && (weapon.inRightHand || weapon.inLeftHand))
                {
                    weapon.inRightHand = false;
                    weapon.inLeftHand = false;
                    weapon.isClicked = false;
                }
            }
        }


        private void OutCam(bool on, FirstPersonController p = null)
        {
            KillCam killCam = Game.KillCam;
            if (on)
            {
                if (!(killCam == null) && !(p == null))
                {
                    outCam = true;
                    if (outBody == null)
                    {
                        outBody = new GameObject("ST_OutBody");
                        new GameObject("Hips").transform.SetParent(outBody.transform, worldPositionStays: false);
                    }
                    outBody.transform.position = arena.World(specSpot);
                    killCam.firstPosition = outBody.transform.position + Vector3.up * 2f;
                    PlayerHealth ph = p.GetComponent<PlayerHealth>();
                    outGraphics = ((ph != null) ? ph.graphics : null);
                    if (outGraphics != null && outGraphics.activeSelf)
                    {
                        outGraphics.SetActive(value: false);
                    }
                    else
                    {
                        outGraphics = null;
                    }
                    killCam.ragdoll = outBody.transform.Find("Hips");
                    killCam.triggerLookAtBody = false;
                    killCam.enemy = FirstToWatch();
                    killCam.isDead = true;
                    if (CamTimer != null)
                    {
                        CamTimer.SetValue(killCam, -1f);
                    }
                    if (CamFree != null)
                    {
                        CamFree.SetValue(killCam, false);
                    }
                    outPlayerCam = p.playerCamera;
                    outPlayerEar = ((outPlayerCam != null) ? outPlayerCam.GetComponent<AudioListener>() : null);
                    if (outPlayerCam != null)
                    {
                        outPlayerCam.enabled = false;
                    }
                    if (outPlayerEar != null)
                    {
                        outPlayerEar.enabled = false;
                    }
                    KeepOutCam();
                }
            }
            else
            {
                if (!outCam)
                {
                    return;
                }
                outCam = false;
                if (killCam != null)
                {
                    killCam.isDead = false;
                    killCam.ragdoll = null;
                    killCam.enemy = null;
                    killCam.triggerLookAtBody = false;
                    if (CamFree != null)
                    {
                        CamFree.SetValue(killCam, false);
                    }
                    FieldInfo[] camTexts = CamTexts;
                    foreach (FieldInfo fi in camTexts)
                    {
                        TextMeshProUGUI label = ((fi != null) ? (fi.GetValue(killCam) as TextMeshProUGUI) : null);
                        if (label != null)
                        {
                            label.text = "";
                        }
                    }
                    Camera cam = killCam.GetComponent<Camera>();
                    if (cam != null)
                    {
                        cam.enabled = false;
                    }
                    AudioListener listener = killCam.GetComponent<AudioListener>();
                    if (listener != null)
                    {
                        listener.enabled = false;
                    }
                }
                if (outPlayerCam != null)
                {
                    outPlayerCam.enabled = true;
                }
                if (outPlayerEar != null)
                {
                    outPlayerEar.enabled = true;
                }
                if (outGraphics != null)
                {
                    outGraphics.SetActive(value: true);
                }
                outPlayerCam = null;
                outPlayerEar = null;
                outGraphics = null;
                if (outBody != null)
                {
                    UnityEngine.Object.Destroy(outBody);
                }
                outBody = null;
            }
        }


        private void KeepOutCam()
        {
            if (!outCam)
            {
                return;
            }
            KillCam killCam = Game.KillCam;
            if (!(killCam == null))
            {
                Camera cam = killCam.GetComponent<Camera>();
                if (cam != null && !cam.enabled)
                {
                    cam.enabled = true;
                }
                AudioListener listener = killCam.GetComponent<AudioListener>();
                if (listener != null && !listener.enabled)
                {
                    listener.enabled = true;
                }
                if (outPlayerCam != null && outPlayerCam.enabled)
                {
                    outPlayerCam.enabled = false;
                }
                if (outPlayerEar != null && outPlayerEar.enabled)
                {
                    outPlayerEar.enabled = false;
                }
            }
        }


        private Transform FirstToWatch()
        {
            foreach (ulong id in roster)
            {
                if (id != Net.Me && (!Mode.Smash || LineOf(id).State == 0))
                {
                    PlayerHealth ph = HealthOf(id);
                    if (ph != null && ph.graphics != null && ph.graphics.activeInHierarchy)
                    {
                        return ph.graphics.transform;
                    }
                }
            }
            return null;
        }


        public static void OutCamText(KillCam kc)
        {
            if (!WatchLocked || kc == null)
            {
                return;
            }
            FieldInfo[] camTexts = CamTexts;
            foreach (FieldInfo fi in camTexts)
            {
                TextMeshProUGUI label = ((fi != null) ? (fi.GetValue(kc) as TextMeshProUGUI) : null);
                if (label != null && label.text.Length > 0)
                {
                    label.text = "";
                }
            }
        }


        public static int GunIndex(GunKind k)
        {
            return Array.IndexOf(Kit, k);
        }


        private void TickAirControl(FirstPersonController p)
        {
            CharacterController cc = ((p != null) ? p.characterController : null);
            if (cc == null || cc.isGrounded || SmashDown || Frozen || p.move == null)
            {
                steerHeld = 0f;
                return;
            }
            Vector2 stick = p.move.ReadValue<Vector2>();
            Vector3 forward = p.transform.forward;
            Vector3 right = p.transform.right;
            forward.y = 0f;
            right.y = 0f;
            Vector3 wish = forward.normalized * stick.y + right.normalized * stick.x;
            if (stick.sqrMagnitude < 0.01f || wish.sqrMagnitude < 0.0001f)
            {
                steerHeld = 0f;
                return;
            }
            wish.Normalize();
            if (steerHeld > 0f && Vector3.Angle(wish, steerWish) > 60f)
            {
                steerHeld = 0f;
            }
            steerWish = wish;
            steerHeld += Time.deltaTime;
            float grip = Mathf.Pow(Mathf.Clamp01(steerHeld / SteerBuild), 2.5f);
            Knock.Steer(p, wish, BendRate * grip * Time.deltaTime, BrakeRate * grip * Time.deltaTime);
        }


        private static void Ring(Vector3 at, Vector3 normal, float size)
        {
            try
            {
                GameObject gameObject = new GameObject("ST_Ring");
                gameObject.transform.position = at;
                gameObject.transform.rotation = Quaternion.FromToRotation(Vector3.up, (normal.sqrMagnitude > 0.0001f) ? normal : Vector3.up);
                LineRenderer lr = gameObject.AddComponent<LineRenderer>();
                lr.sharedMaterial = Shields.LineMaterial();
                lr.useWorldSpace = false;
                lr.loop = true;
                lr.widthMultiplier = 0.08f;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.positionCount = 28;
                for (int i = 0; i < 28; i++)
                {
                    float f = (float)i / 28f * MathF.PI * 2f;
                    lr.SetPosition(i, new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)));
                }
                gameObject.AddComponent<PuffFade>().Size = size;
            }
            catch
            {
            }
        }


        private void ReportGround(FirstPersonController p)
        {
            CharacterController cc = p.GetComponent<CharacterController>();
            if (!(cc == null))
            {
                if (cc.isGrounded)
                {
                    groundAt = Time.time;
                }
                int grounded = ((!SmashDown && Time.time - groundAt < 0.1f) ? 1 : 0);
                if (grounded != groundSent || !(Time.time - groundSentAt < 1f))
                {
                    groundSent = grounded;
                    groundSentAt = Time.time;
                    Net.Send(host, "gnd", grounded);
                }
            }
        }


        private void NoLean(FirstPersonController p)
        {
            if (p.leanLeft != null && p.leanLeft.enabled)
            {
                p.leanLeft.Disable();
            }
            if (p.leanRight != null && p.leanRight.enabled)
            {
                p.leanRight.Disable();
            }
            leanOff = p;
            if (p.isLeaning)
            {
                if (LeanLeft != null)
                {
                    LeanLeft.SetValue(p, false);
                }
                if (LeanRight != null)
                {
                    LeanRight.SetValue(p, false);
                }
                p.isLeaning = false;
            }
        }


        private void LeanBack()
        {
            FirstPersonController fpc = leanOff;
            leanOff = null;
            if (!(fpc == null) && fpc.isActiveAndEnabled)
            {
                if (fpc.leanLeft != null)
                {
                    fpc.leanLeft.Enable();
                }
                if (fpc.leanRight != null)
                {
                    fpc.leanRight.Enable();
                }
            }
        }


        public bool SmashShooterHit(Weapon w, PlayerHealth victim, string part)
        {
            if (!SmashActive)
            {
                return false;
            }
            if (!gear.Holds(w) || Spectating || SmashDown || Frozen)
            {
                return true;
            }
            ulong id = Member(victim);
            if (id == 0L || id == Net.Me)
            {
                return true;
            }
            pendingHits.TryGetValue(id, out var value);
            pendingHits[id] = value + 1;
            pendingKinds[id] = GunTags.KindOf(w);
            if (part == "Head_Col" || part == "Neck_1_Col")
            {
                pendingHeads.Add(id);
            }
            return true;
        }


        private void SendHit(ulong victim, GunKind k, int count, Vector3 dir, float scale = 1f, bool head = false)
        {
            if (!SameTeam(Net.Me, victim))
            {
                CultureInfo invariantCulture = CultureInfo.InvariantCulture;
                Net.Send(host, "sh", victim, (int)k, count, dir.x.ToString("0.###", invariantCulture), dir.y.ToString("0.###", invariantCulture), dir.z.ToString("0.###", invariantCulture), scale.ToString("0.###", invariantCulture), head ? 1 : 0);
            }
        }


        private bool Fly(Rocket r, Vector3 step)
        {
            FirstPersonController localPlayer = Game.LocalPlayer;
            Transform transform = ((localPlayer != null) ? localPlayer.transform.root : null);
            float magnitude = step.magnitude;
            if (magnitude < 0.0001f)
            {
                return false;
            }
            int count = Physics.SphereCastNonAlloc(r.Pos, RocketSize, step / magnitude, sweep, magnitude, -1, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            int hitIndex = -1;
            for (int i = 0; i < count; i++)
            {
                Collider c = sweep[i].collider;
                if (!(c == null) && (!(transform != null) || !c.transform.IsChildOf(transform)) && !(c.GetComponentInParent<PlayerHealth>() != null) && sweep[i].distance < nearest)
                {
                    nearest = sweep[i].distance;
                    hitIndex = i;
                }
            }
            RaycastHit wallHit = ((hitIndex >= 0) ? sweep[hitIndex] : default(RaycastHit));
            count = Physics.SphereCastNonAlloc(r.Pos, RocketSize, step / magnitude, sweep, magnitude, BodyLayer, QueryTriggerInteraction.Collide);
            PlayerHealth body = null;
            RaycastHit bodyHit = default(RaycastHit);
            for (int j = 0; j < count; j++)
            {
                Collider c = sweep[j].collider;
                if (!(c == null) && (!(transform != null) || !c.transform.IsChildOf(transform)) && !(sweep[j].distance >= nearest))
                {
                    PlayerHealth componentInParent = c.GetComponentInParent<PlayerHealth>();
                    if (!(componentInParent == null))
                    {
                        nearest = sweep[j].distance;
                        body = componentInParent;
                        bodyHit = sweep[j];
                    }
                }
            }
            if (hitIndex < 0 && body == null)
            {
                r.Pos += step;
                return false;
            }
            RaycastHit hit = ((body != null) ? bodyHit : wallHit);
            bool inside = hit.distance <= 0f;
            Vector3 at = (inside ? r.Pos : hit.point);
            Vector3 mid = (inside ? (r.Pos - r.Dir * 0.35f) : (r.Pos + step / magnitude * hit.distance + hit.normal * 0.15f));
            ulong direct = Member(body);
            RocketBlast(at, mid, r.Dir, (direct != Net.Me && direct != 0L && LineOf(direct).State == 0) ? direct : 0);
            return true;
        }


        private void RocketBlast(Vector3 at, Vector3 mid, Vector3 dir, ulong direct)
        {
            bool directHit = direct != 0L && !SameTeam(Net.Me, direct);
            if (direct != 0L)
            {
                SendHit(direct, GunKind.Rocket, 1, dir);
            }
            foreach (ulong id in roster)
            {
                if (id == Net.Me || id == direct || LineOf(id).State != 0)
                {
                    continue;
                }
                FirstPersonController fpc = Game.PlayerOf(id);
                if (fpc == null)
                {
                    continue;
                }
                float dist = Vector3.Distance(NearestOnBody(fpc.transform.position, at), at);
                if (!(dist > BlastRadius) && Reaches(mid, fpc.transform.position))
                {
                    Vector3 away = fpc.transform.position + Vector3.up * 0.9f - at;
                    if (away.sqrMagnitude < 0.01f)
                    {
                        away = dir;
                    }
                    SendHit(id, GunKind.Rocket, 1, away.normalized, Mathf.Lerp(BlastNear, BlastEdge, dist / BlastRadius));
                    if (!SameTeam(Net.Me, id))
                    {
                        directHit = true;
                    }
                }
            }
            if (directHit)
            {
                hits++;
                gunHits[3]++;
            }
            RocketJumpFrom(at, mid);
        }


        private bool Reaches(Vector3 mid, Vector3 feet)
        {
            if (!Sees(mid, feet + Vector3.up * 0.2f) && !Sees(mid, feet + Vector3.up * 0.9f))
            {
                return Sees(mid, feet + Vector3.up * 1.6f);
            }
            return true;
        }


        private void RocketJumpFrom(Vector3 at, Vector3 mid)
        {
            FirstPersonController localPlayer = Game.LocalPlayer;
            if (!(localPlayer == null) && !SmashDown && !(Vector3.Distance(NearestOnBody(localPlayer.transform.position, at), at) > BlastRadius) && Reaches(mid, localPlayer.transform.position))
            {
                Vector3 away = localPlayer.transform.position + Vector3.up * 0.9f - at;
                if (away.sqrMagnitude < 0.0001f)
                {
                    away = Vector3.up;
                }
                away.Normalize();
                if (away.y < 0.45f)
                {
                    away.y = 0.45f;
                    away.Normalize();
                }
                Knock.Launch(localPlayer, away * RocketJump, replace: false);
            }
        }


        public static Color Ramp(Color[] stops, float[] at, float v)
        {
            if (v <= at[0])
            {
                return stops[0];
            }
            for (int i = 1; i < at.Length; i++)
            {
                if (v <= at[i])
                {
                    return Color.Lerp(stops[i - 1], stops[i], (v - at[i - 1]) / (at[i] - at[i - 1]));
                }
            }
            return stops[^1];
        }


        private void Untouchable(PlayerHealth ph, ulong id)
        {
            List<Collider> value;
            if (!TeamsOn || !SameTeam(Net.Me, id))
            {
                if (!mates.TryGetValue(ph, out value))
                {
                    return;
                }
                foreach (Collider c in value)
                {
                    if (c != null)
                    {
                        c.enabled = true;
                    }
                }
                mates.Remove(ph);
                return;
            }
            if (!mates.TryGetValue(ph, out value))
            {
                value = new List<Collider>();
                mates[ph] = value;
            }
            ph.GetComponentsInChildren(includeInactive: true, colBuf);
            foreach (Collider c in colBuf)
            {
                if (c.enabled && c.gameObject.layer == HitboxLayer && !(c is CharacterController))
                {
                    c.enabled = false;
                    if (!value.Contains(c))
                    {
                        value.Add(c);
                    }
                }
            }
            colBuf.Clear();
        }


        private void TouchableAll()
        {
            foreach (KeyValuePair<PlayerHealth, List<Collider>> mate in mates)
            {
                foreach (Collider c in mate.Value)
                {
                    if (c != null)
                    {
                        c.enabled = true;
                    }
                }
            }
            mates.Clear();
        }


        private const float EaseTimeBig = 0.16f;


        private const float TeleportDist = 10f;


        private bool ggMelee;


        private readonly Dictionary<ulong, int> ggKnifeIds = new Dictionary<ulong, int>();


        private readonly Dictionary<ulong, int> ggGunIds = new Dictionary<ulong, int>();


        private readonly HashSet<ulong> ggKnifeOut = new HashSet<ulong>();


        private GameObject myKnife;


        private GameObject myGun;


        private bool knifeOut;


        private bool knifePending;


        private float knifeSeenAt = -1f;


        private float knifeAskedAt;


        private float nextGgHide;


        private float knifedAt = -10f;


        public const int LauncherShots = 3;


        public const float LauncherRefill = 1.5f;


        private GameObject lnGun;


        private int lnShots = 3;


        private int lnLastAmmo;


        private float lnNextBack;


        private float lnLastTimer;


        private bool lnLimited;


        private static readonly RaycastHit[] viewHits = new RaycastHit[16];


        private static readonly float[] viewTurns = new float[14]
        {
            0f, 25f, -25f, 50f, -50f, 75f, -75f, 100f, -100f, 130f,
            -130f, 160f, -160f, 180f
        };


        public static bool GunGameMelee
        {
            get
            {
                if (Active && I.Mode.GunGame)
                {
                    return I.ggMelee;
                }
                return false;
            }
        }


        private bool FromMember(PredictedProjectile proj)
        {
            try
            {
                GameObject gameObject = ((ProjRoot != null) ? (ProjRoot.GetValue(proj) as GameObject) : null);
                if (gameObject != null && Member(gameObject.GetComponentInParent<PlayerHealth>()) != 0L)
                {
                    return true;
                }
                Weapon weapon = proj.weapon;
                return weapon != null && Member(weapon.GetComponentInParent<PlayerHealth>()) != 0;
            }
            catch
            {
                return false;
            }
        }


        private void MeleeAwake()
        {
            Net.On("ggknife", delegate(ulong from, string[] f)
            {
                if (FromHost(from) && f.Length >= 2)
                {
                    ulong who = ULong(f[0]);
                    ggKnifeIds[who] = Int(f[1]);
                    nextGgHide = 0f;
                    if (who == Net.Me && myKnife == null)
                    {
                        knifePending = true;
                        knifeSeenAt = -1f;
                    }
                }
            });
            Net.On("needknife", delegate(ulong from, string[] f)
            {
                if (IsHost && GunGameMelee && hostKits.TryGetValue(from, out var kit))
                {
                    SendKnife(from, kit);
                }
            });
            Net.On("ggslot", delegate(ulong from, string[] f)
            {
                if (Active && f.Length >= 3 && ULong(f[0]) == from)
                {
                    if (Int(f[1]) == 1)
                    {
                        ggKnifeOut.Add(from);
                    }
                    else
                    {
                        ggKnifeOut.Remove(from);
                    }
                    int gunId = Int(f[2]);
                    if (gunId >= 0)
                    {
                        ggGunIds[from] = gunId;
                    }
                    if (f.Length > 3 && Int(f[3]) >= 0)
                    {
                        ggKnifeIds[from] = Int(f[3]);
                    }
                    nextGgHide = 0f;
                }
            });
        }


        private void MeleeReset()
        {
            ggKnifeIds.Clear();
            ggGunIds.Clear();
            ggKnifeOut.Clear();
            myKnife = (myGun = null);
            knifeOut = (knifePending = false);
            knifeSeenAt = -1f;
            knifeAskedAt = 0f;
            nextGgHide = 0f;
        }


        private IEnumerator HostKnives()
        {
            GameObject prefab = GunGame.KnifePrefab();
            if (prefab == null)
            {
                Game.Notify("could not find the stylus, no melee demotion");
                yield break;
            }
            List<NetworkObject> made = new List<NetworkObject>();
            ulong[] players = roster.ToArray();
            foreach (ulong id in players)
            {
                try
                {
                    GameObject knife = UnityEngine.Object.Instantiate(prefab, arena.World(GunGameMaps.Locker(8 + Mathf.Max(0, roster.IndexOf(id)))), Quaternion.identity, arena.Root.transform);
                    InstanceFinder.ServerManager.Spawn(knife);
                    hostKits[id] = new GameObject[1] { knife };
                    NetworkObject net = knife.GetComponent<NetworkObject>();
                    if (net != null)
                    {
                        made.Add(net);
                    }
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogError("Gun game stylus failed: " + ex);
                }
            }
            for (int i = 0; i < 120; i++)
            {
                bool allSpawned = true;
                foreach (NetworkObject n in made)
                {
                    if (n != null && !n.IsSpawned)
                    {
                        allSpawned = false;
                    }
                }
                if (allSpawned)
                {
                    break;
                }
                yield return null;
            }
            RefreshGunList();
            foreach (KeyValuePair<ulong, GameObject[]> kit in hostKits)
            {
                GameObject[] pieces = kit.Value;
                foreach (GameObject piece in pieces)
                {
                    if (piece != null)
                    {
                        Gear.SetVolume(piece.GetComponent<Weapon>());
                    }
                }
            }
            yield return new WaitForSeconds(0.5f);
            if (!IsHost || arena == null)
            {
                yield break;
            }
            foreach (KeyValuePair<ulong, GameObject[]> kit in hostKits)
            {
                SendKnife(kit.Key, kit.Value);
            }
        }


        private void SendKnife(ulong owner, GameObject[] kit)
        {
            NetworkObject networkObject = ((kit.Length != 0 && kit[0] != null) ? kit[0].GetComponent<NetworkObject>() : null);
            if (networkObject != null)
            {
                SendEveryone("ggknife", owner, networkObject.ObjectId);
            }
        }


        private bool IsKnife(Weapon w)
        {
            if (w == null || !Mode.GunGame)
            {
                return false;
            }
            foreach (GameObject[] value in hostKits.Values)
            {
                foreach (GameObject gameObject in value)
                {
                    if (gameObject != null && gameObject == w.gameObject)
                    {
                        return true;
                    }
                }
            }
            return false;
        }


        private void LevelDown(ulong id, Line l, ulong by)
        {
            if (l.Level <= 0)
            {
                SendEveryone("lvl", id, 0, l.Assists, "knifed", by);
            }
            else
            {
                l.Level--;
                l.Assists = 0;
                SendEveryone("lvl", id, l.Level, l.Assists, "knifed", by);
                boardDirtyAt = Time.time;
                StartCoroutine(GgSwap(id, l.Level));
            }
        }


        private static int IdOf(GameObject go)
        {
            NetworkObject networkObject = ((go != null) ? go.GetComponent<NetworkObject>() : null);
            if (!(networkObject != null))
            {
                return -1;
            }
            return networkObject.ObjectId;
        }


        private void MeleeTick(FirstPersonController p)
        {
            if (!ggMelee)
            {
                return;
            }
            TakeKnife();
            HideMelee();
            if (Spectating)
            {
                return;
            }
            if (knifePending || myKnife == null)
            {
                if (Time.time - startedAt > 8f && Time.time - knifeAskedAt > 5f)
                {
                    knifeAskedAt = Time.time;
                    Net.Send(host, "needknife");
                }
            }
            else
            {
                if (Shell.IsOpen || Game.Typing || pendingGun >= 0)
                {
                    return;
                }
                PauseManager instance = PauseManager.Instance;
                if (!(instance != null) || !instance.pause || Frozen)
                {
                    if (!knifeOut && Shell.KeyDown(Cfg.GunGameKeys[1].Value.MainKey))
                    {
                        GgWield(knife: true);
                    }
                    else if (knifeOut && Shell.KeyDown(Cfg.GunGameKeys[0].Value.MainKey))
                    {
                        GgWield(knife: false);
                    }
                }
            }
        }


        private void TakeKnife()
        {
            if (!knifePending || !ggKnifeIds.TryGetValue(Net.Me, out var value))
            {
                return;
            }
            GameObject gameObject = Spawned(value);
            if (!(gameObject == null))
            {
                if (knifeSeenAt < 0f)
                {
                    knifeSeenAt = Time.time;
                }
                if (!(Time.time - knifeSeenAt < 0.2f))
                {
                    knifePending = false;
                    myKnife = gameObject;
                    Weapon component = gameObject.GetComponent<Weapon>();
                    Gear.SetVolume(component);
                    Gear.Bloodless(component);
                }
            }
        }


        private void GgWield(bool knife)
        {
            FirstPersonController localPlayer = Game.LocalPlayer;
            PlayerPickup playerPickup = ((localPlayer != null) ? localPlayer.GetComponent<PlayerPickup>() : null);
            GameObject wanted = (knife ? myKnife : myGun);
            if (playerPickup == null || wanted == null)
            {
                return;
            }
            GameObject right = gear.Right;
            if (right != null && right != wanted)
            {
                Weapon held = right.GetComponent<Weapon>();
                if (held != null)
                {
                    held.inRightHand = false;
                    held.inLeftHand = false;
                    held.isClicked = false;
                }
            }
            knifeOut = knife;
            gear.Forget();
            gear.Set(wanted, right: true);
            GameObject other = (knife ? myGun : myKnife);
            Weapon otherWeapon = ((other != null) ? other.GetComponent<Weapon>() : null);
            if (otherWeapon != null)
            {
                gear.Spare.Add(otherWeapon);
            }
            if (!Gear.Equip(playerPickup, wanted, right: true))
            {
                Game.Notify("could not put the " + (knife ? "stylus" : "gun") + " in your hand, check the log");
            }
            gear.ApplyViewmodel(localPlayer);
            SendSlot();
        }


        private void SendSlot()
        {
            SendEveryone("ggslot", Net.Me, knifeOut ? 1 : 0, IdOf(myGun), IdOf(myKnife));
        }


        private void PutKnifeAway(PlayerPickup pickup)
        {
            if (myKnife == null || pickup == null || pickup.sync___get_value_objInHand() != myKnife)
            {
                return;
            }
            Weapon component = myKnife.GetComponent<Weapon>();
            if (component != null)
            {
                component.inRightHand = false;
                component.inLeftHand = false;
                component.isClicked = false;
            }
            try
            {
                pickup.sync___set_value_hasObjectInHand(value: false, asServer: true);
                pickup.sync___set_value_objInHand((GameObject)null, asServer: true);
                pickup.HandsReconstruct();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Stylus away failed: " + ex.Message);
            }
        }


        private void GunTaken(GameObject go)
        {
            if (ggMelee)
            {
                myGun = go;
                knifeOut = false;
                Weapon weapon = ((myKnife != null) ? myKnife.GetComponent<Weapon>() : null);
                if (weapon != null)
                {
                    gear.Spare.Add(weapon);
                }
                SendSlot();
            }
        }


        private void HideMelee()
        {
            if (Time.time < nextGgHide)
            {
                return;
            }
            nextGgHide = Time.time + 0.2f;
            foreach (KeyValuePair<ulong, int> knife in ggKnifeIds)
            {
                bool playing = roster.Contains(knife.Key);
                bool knifeOut = ggKnifeOut.Contains(knife.Key);
                MeleeShow(knife.Value, playing && knifeOut);
                if (ggGunIds.TryGetValue(knife.Key, out var gunId))
                {
                    MeleeShow(gunId, playing && !knifeOut);
                }
            }
        }


        private void MeleeShow(int id, bool show)
        {
            if (id >= 0 && show != !kitHidden.Contains(id) && ShowKitGun(id, show))
            {
                if (show)
                {
                    kitHidden.Remove(id);
                }
                else
                {
                    kitHidden.Add(id);
                }
            }
        }


        private void LauncherReset()
        {
            lnGun = null;
            lnLimited = false;
            lnShots = 3;
            lnNextBack = 0f;
        }


        private void LauncherTick(FirstPersonController p)
        {
            PlayerPickup pickup = ((p != null) ? p.GetComponent<PlayerPickup>() : null);
            GameObject inHand = ((pickup != null) ? pickup.sync___get_value_objInHand() : null);
            Weapon weapon = ((inHand != null) ? inHand.GetComponent<Weapon>() : null);
            if (weapon != null && inHand != lnGun && (!ggMelee || !(inHand == myKnife)))
            {
                lnGun = inHand;
                lnLimited = GunGame.IsLimited(weapon);
                lnShots = 3;
                lnNextBack = 0f;
                lnLastAmmo = weapon.sync___get_value_currentAmmo();
                lnLastTimer = Game.GetFloat(weapon, "fireTimer");
            }
            if (!lnLimited)
            {
                return;
            }
            if (lnShots < 3 && Time.time >= lnNextBack)
            {
                lnShots++;
                lnNextBack = ((lnShots < 3) ? (Time.time + 1.5f) : 0f);
            }
            if (weapon == null || inHand != lnGun)
            {
                return;
            }
            int ammo = weapon.sync___get_value_currentAmmo();
            float timer = Game.GetFloat(weapon, "fireTimer");
            int fired = 0;
            if (ammo < lnLastAmmo && ammo > 0)
            {
                fired = lnLastAmmo - ammo;
            }
            else if (!weapon.needsAmmo && timer > lnLastTimer + 0.05f)
            {
                fired = 1;
            }
            lnLastAmmo = ammo;
            if (fired > 0)
            {
                if (lnShots >= 3)
                {
                    lnNextBack = Time.time + 1.5f;
                }
                lnShots = Mathf.Max(0, lnShots - fired);
            }
            if (lnShots <= 0)
            {
                float wait = Mathf.Max(0.05f, lnNextBack - Time.time);
                if (timer < wait)
                {
                    Game.SetField(weapon, "fireTimer", wait);
                }
                timer = Mathf.Max(timer, wait);
            }
            lnLastTimer = timer;
        }


        private string LauncherLine()
        {
            if (!lnLimited || lnGun == null)
            {
                return "";
            }
            return "   shots " + lnShots + "/" + 3;
        }


        private void FeedKill(ulong victim, ulong killer, bool fell, string with = null)
        {
            string name = FeedName(victim, victim: true);
            bool byOther = killer != 0L && killer != victim;
            if (fell)
            {
                Feed(byOther ? (name + " was knocked into the void by " + FeedName(killer, victim: false)) : (name + " fell into the void"));
                return;
            }
            if (!byOther)
            {
                Feed(name + " died");
                return;
            }
            string weapon = with ?? (Mode.GunGame ? GunGame.NameAt(LevelOf(killer)) : Stage.Weapon);
            bool vowel = weapon.Length > 0 && "aeiouAEIOU".IndexOf(weapon[0]) >= 0;
            Feed(name + " was killed with " + (vowel ? "an" : "a") + " <b><color=white>" + weapon + "</color></b> by " + FeedName(killer, victim: false));
        }


        // Which way a player faces on a spawn. Gun game: the mode's own direction if at least 6 m is open that way,
        // otherwise the turn (viewTurns) with the longest open view.
        private float SpawnYaw(Vector3 spawn)
        {
            float yaw = ModeDef.Yaw(spawn);
            if (!Mode.GunGame || arena == null)
            {
                return yaw;
            }
            Vector3 origin = arena.World(spawn) + Vector3.up * 1.6f;
            float best = yaw;
            float bestDist = -1f;
            float[] turns = viewTurns;
            foreach (float turn in turns)
            {
                float tryYaw = yaw + turn;
                Vector3 direction = Quaternion.Euler(0f, tryYaw, 0f) * Vector3.forward;
                float free = 30f;
                int hits = Physics.RaycastNonAlloc(origin, direction, viewHits, free, -1, QueryTriggerInteraction.Ignore);
                for (int j = 0; j < hits; j++)
                {
                    if (arena.Owns(viewHits[j].collider) && viewHits[j].distance < free)
                    {
                        free = viewHits[j].distance;
                    }
                }
                if (free >= 6f)
                {
                    return tryYaw;
                }
                if (free > bestDist)
                {
                    bestDist = free;
                    best = tryYaw;
                }
            }
            return best;
        }
    }
}
