// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using FishNet;
using UnityEngine;
using UnityEngine.SceneManagement;
using Strafth.Duels;
using System.Globalization;
using FishNet.Object;
using HarmonyLib;
using System.Collections;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.UI;

namespace Strafth.AimTrainer
{
    // The aim trainer: builds an arena far above the map, spawns players to shoot and scores the run.
    // Split over a few files: this one has the flow, Weapons, Scenario, Bots and Hud the rest.
    internal sealed partial class Trainer : MonoBehaviour
    {
        public static Trainer I;
        public static bool Active { get { return I != null && I.arena != null; } }
        public static bool HasBots { get { return I != null && I.bots.Count > 0; } }
        public static bool Countdown { get { return I != null && I.arena != null && I.state == RunState.Countdown; } }
        public static bool Locked
        {
            get { return I != null && I.arena != null && I.cur != null && (I.state == RunState.Countdown || (I.state == RunState.Running && !I.cur.Free)); }
        }

        // A run going and paused (a menu open): no reload starts, one that's going waits until the run goes on.
        public static bool RunPaused { get { return I != null && I.halted && I.state == RunState.Running; } }

        // Run time. Stands still while the run is paused, so every timer in a run pauses with it.
        public static float Clock;

        private enum RunState { None, Countdown, Running }

        private sealed class Stats
        {
            public int Shots,Hits,Kills;
            public float Points;

            public int HeadHits;
        }

        internal sealed class Result
        {
            public ScenarioId Id;
            public float Score,Acc,PrevHigh;
            public bool NewHigh;
            public int Kills;

            public float HeadRate;
        }

        private const float Duration = 60f;

        private Arena arena;
        private Vector3 lockPos;

        private RunState state;
        private ScenarioDef cur;
        private float countdownEnd,runEnd,nextSpawnAt;
        private int countTick;
        private bool menuPause,halted;
        private Stats stats = new Stats();
        private Result last;
        private readonly List<Bot> bots = new List<Bot>();
        private float realHealth = 10f;

        private readonly List<KeyValuePair<GameObject, float>> debris = new List<KeyValuePair<GameObject, float>>();
        private float nextHatSweep;

        public bool InArena { get { return arena != null; } }
        public Result LastResult { get { return last; } }

        private void Awake()
        {
            I = this;
            SceneManager.activeSceneChanged += OnSceneChanged;
            try { Sounds.Init(gameObject); }
            catch (Exception e) { Plugin.Log.LogError("Sounds failed to load, hits will be silent: " + e); }
        }

        private void Start()
        {
            TrainerPatches.PatchOtherMods();
            Sounds.LookUpCombatSounds();
            RunLogCode.Warm();
            Cfg.BotSuit.SettingChanged += LookChanged;
            Cfg.BotHat.SettingChanged += LookChanged;
        }

        private void OnDestroy()
        {
            SceneManager.activeSceneChanged -= OnSceneChanged;
            Cfg.BotSuit.SettingChanged -= LookChanged;
            Cfg.BotHat.SettingChanged -= LookChanged;
            if (I == this)
            {
                I = null;
            }
        }

        private void OnSceneChanged(Scene a, Scene b)
        {
            inMainMenu = SceneManager.GetActiveScene().name == "MainMenu";
            Skies.Forget();
            RestoreHud();
            state = RunState.None;
            menuPause = halted = false;
            cur = null;
            bots.Clear();
            debris.Clear();
            if (arena != null) arena.Destroy();
            arena = null;
            roomFor = null;
            gear.Reset();
            granting = false;
            Gear.RestoreTrails();
            StopAllCoroutines();
            if (hudCanvas != null) hudCanvas.gameObject.SetActive(false);
        }

        // Your player is gone without a scene change (a respawn): the map gets its own sky back, then the same
        // clean up as a scene change.
        private void Abandon()
        {
            ClearRun();
            DrainPool();
            gear.Despawn();
            Skies.Restore();
            RestoreHud();
            OnSceneChanged(default(Scene), default(Scene));
        }

        // ---------------------------------------------------------- flow

        public void RequestStart(ScenarioId id)
        {
            if (Ban.Stop()) return;
            if (!Game.CanTrain(out var why))
            {
                Plugin.Log.LogInfo("Can't start " + id + ": " + why);
                Game.Notify(why);
                return;
            }
            Cfg.Scenario.Value = id;
            if (Shell.I != null)
            {
                Shell.I.Close(byUser: false);
            }
            if (Game.InMainMenu)
            {
                if (pending.HasValue && !pendingLeftMenu)
                {
                    // already on its way: this one is played instead when the map is in
                    pending = id;
                    Plugin.Log.LogInfo("Already opening a map, " + id + " starts when it's in (" + Game.EnterState() + ")");
                }
                else if (Game.EnterExplore())
                {
                    pending = id;
                    pendingUntil = Time.unscaledTime + 60f;
                    pendingLeftMenu = false;
                    retryId = null;
                    lobbyRetryAt = Time.unscaledTime + LobbyRetryDelay;
                    lobbyRetries = 0;
                    Cover.Show(65f);
                }
            }
            else
            {
                StartScenario(Scenarios.Get(id));
            }
        }

        private ScenarioId? pending;
        private float pendingUntil,pendingReadyAt = -1f;
        private bool pendingLeftMenu;
        // a scenario started from the main menu: if the game takes the arena away in the first seconds (it can
        // respawn your player or finish switching scenes just after you're in), it's started again
        private ScenarioId? retryId;
        private float retryUntil;

        // Waiting on the map opened from the main menu, behind the cover: once you've spawned and settled, play.
        // Ready means your player is there on an explore map you host, whatever the scene is called by then.
        private void TickPending()
        {
            if (!pending.HasValue && retryId.HasValue && Time.unscaledTime < retryUntil && !Game.InMainMenu)
            {
                Plugin.Log.LogInfo("Scenario arena went away right after it started, starting it again");
                pending = retryId;
                pendingUntil = Time.unscaledTime + 20f;
                pendingLeftMenu = true;
                retryId = null;
                Cover.Show(25f);
            }
            if (!pending.HasValue)
            {
                return;
            }
            if (!Game.InMainMenu)
            {
                pendingLeftMenu = true;
            }

            else if (!pendingLeftMenu && lobbyRetries < 3 && Time.unscaledTime > lobbyRetryAt && Game.RetryLobby())
            {
                lobbyRetries++;
                lobbyRetryAt = Time.unscaledTime + LobbyRetryDelay;
                Plugin.Log.LogInfo("No lobby yet after starting from the menu, asking Steam again (" + lobbyRetries + ")");
            }
            if (Time.unscaledTime > pendingUntil || (Game.InMainMenu && pendingLeftMenu && Game.LocalPlayer == null))
            {
                Plugin.Log.LogInfo("Scenario start from the menu gave up (" + Game.EnterState() + ")");
                pending = null;
                HomeBox.Fallback();
            }
            else if (Game.LocalPlayer != null && Game.OthersPresent)
            {
                pending = null;
                Game.Notify("only works when you're alone in the lobby");
                HomeBox.Fallback();
            }
            else if (!(Game.LocalPlayer != null) || !InstanceFinder.IsServer || !Game.InExploration || DuelSession.Active)
            {
                pendingReadyAt = -1f;
            }
            else if (pendingReadyAt < 0f)
            {
                pendingReadyAt = Time.unscaledTime + 0.5f;
            }
            else if (!(Time.unscaledTime < pendingReadyAt))
            {
                ScenarioId value = pending.Value;
                pending = null;
                pendingReadyAt = -1f;
                Plugin.Log.LogInfo("Starting " + value.ToString() + " from the menu");
                StartScenario(Scenarios.Get(value));
                if (arena != null)
                {
                    retryId = value;
                    retryUntil = Time.unscaledTime + 8f;
                }
            }
        }

        private void StartScenario(ScenarioDef def)
        {
            FirstPersonController localPlayer = Game.LocalPlayer;
            if (localPlayer == null)
            {
                return;
            }
            ClearRun();
            TrainerPatches.ResetPose(localPlayer);
            // a fresh clock every run: a float that only ever grows loses precision after an hour or two of
            // training, and the run's 60 seconds, the countdown and the bots' timing would drift with it
            Clock = 0f;
            RunLog.Ticket = null;
            Leaderboard.RequestTicket(this, def);
            if (arena == null)
            {
                Gear.DropHeld(localPlayer);
                MakeArena(localPlayer);
            }
            try
            {
                // restarting the same scenario keeps its room: building it again (pieces, colliders, light) was most
                // of the hitch when you restart
                if (roomFor != def.Id || arena.Root == null)
                {
                    roomFor = null;
                    BuildRoom(def);
                    roomFor = def.Id;
                }
                if (arena.Floor == null)
                {
                    arena.ApplyLook();
                }
                Skies.Apply(Cfg.Sky.Value);
                Physics.SyncTransforms();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("Arena build failed: " + ex);
                LeaveArena(teleportBack: true);
                Cover.Hide();
                Game.Notify("the arena failed to load, check the log");
                return;
            }
            GameObject gameObject = Game.CharacterPrefab();
            if (gameObject != null)
            {
                PlayerHealth ph = gameObject.GetComponent<PlayerHealth>();
                if (ph != null && ph.health > 0f)
                {
                    realHealth = ph.health;
                }
            }
            cur = def;
            stats = new Stats();
            last = null;
            menuPause = (halted = false);
            Gear.Teleport(localPlayer, arena.World(def.Start), 0f);
            lockPos = arena.World(def.Start);
            ApplyViewmodelSetting(localPlayer);
            // a new run starts unzoomed, unless you're holding the zoom button right now
            localPlayer.isZooming = !localPlayer.aimToggle && ZoomHeld(localPlayer);
            EnsureWeapons(def);
            gear.FreshMags();
            peekLeft = UnityEngine.Random.value < 0.5f;
            state = RunState.Countdown;
            countdownEnd = Clock + Cfg.CountdownSeconds;
            countTick = Cfg.CountdownSeconds > 0 ? Cfg.CountdownSeconds + 1 : -1;
            nextSpawnAt = 0f;
            SpawnInitial();
            ShowHud(on: true);
            Cover.Hide();
        }

        // The game only hears the zoom button let go while it isn't paused, and a restart (or the menu) pauses it for a
        // moment: let go then and the zoom stayed on. Holding to zoom, it now follows the button itself.
        private static void UnstickZoom(FirstPersonController p, PauseManager pm)
        {
            if (p == null || p.aimToggle || !p.isZooming || (pm != null && pm.pause)) return;
            if (!ZoomHeld(p)) p.isZooming = false;
        }

        private static bool ZoomHeld(FirstPersonController p)
        {
            try { return p.zoom != null && p.zoom.IsPressed(); }
            catch { return false; }
        }

        private void ClearRun()
        {
            RunLog.Stop();
            pausedSince = -1f;
            // a run that ends (or starts over) stands you back up
            if (arena != null) TrainerPatches.ResetPose(Game.LocalPlayer);
            state = RunState.None;
            initialLeft = 0;
            menuPause = halted = false;
            for (int i = bots.Count - 1; i >= 0; i--) Retire(bots[i]);
            bots.Clear();
        }

        public void LeaveArena(bool teleportBack)
        {
            // left on purpose (or for a reason that stays): no starting it again
            retryId = null;
            ClearRun();
            DrainPool();
            if (arena == null) return;
            var p = Game.LocalPlayer;
            gear.RestoreViewmodel();
            RemoveWeapons();
            // back to the STRAFTH box, not the map
            if (teleportBack && p != null) HomeBox.Send(p);
            arena.Destroy();
            arena = null;
            roomFor = null;
            Skies.Restore();
            RestoreHud();
            Gear.RestoreTrails();
            cur = null;
            foreach (var d in debris) if (d.Key != null) Destroy(d.Key);
            debris.Clear();
            ShowHud(false);
        }

        // Menu opened mid run: everything stops until it's closed again.
        public void OnMenuOpened()
        {
            if (state != RunState.None) menuPause = true;
        }

        // Closing the menu carries on the run. In an empty arena it starts your scenario, so you're never left standing in an empty room.
        public void OnMenuClosed(bool byUser)
        {
            if (menuPause) { menuPause = false; return; }
            string why;
            if (byUser && arena != null && state == RunState.None && Game.CanTrain(out why)) StartScenario(Scenarios.Get(Cfg.Scenario.Value));
        }

        private void MakeArena(FirstPersonController p)
        {
            int layer;
            string tag;
            Arena.GroundStyle(p, out layer, out tag);
            arena = new Arena(Arena.FindSpace(new Vector3(40f, 8f, 80f)), layer, tag);
            roomFor = null;
        }

        private float AccuracyNow()
        {
            if (cur == null) return 0f;
            return stats.Shots > 0 ? Mathf.Clamp01(stats.Hits / (float)stats.Shots) : 0f;
        }

        public const float PerHit = 10f;

        // Scoring, also described to players by Scenarios.Scoring:
        // clicking and sniper: 100 per kill (times the headshot multiplier for a headshot kill), times 0.5 to 1 by accuracy.
        // switching: 100 per kill, times 0.75 to 1 by accuracy. tracking: 10 per hit, times the headshot multiplier on the head.
        private float ScoreNow()
        {
            if (cur == null) return 0f;
            float acc = AccuracyNow();
            switch (cur.Kind)
            {
                case ScoreKind.Kills: return Mathf.Round(stats.Points * (0.5f + 0.5f * acc));
                case ScoreKind.Clear: return Mathf.Round(stats.Kills * 100f * (0.75f + 0.25f * acc));
                default: return Mathf.Round(stats.Points);
            }
        }

        private void Finish()
        {
            float score = ScoreNow();
            float acc = AccuracyNow();
            float high = Records.Get(cur.Id).High;
            string log = RunLog.Finish(Game.LocalPlayer, Duration, high);
            bool newHigh = Records.Add(cur.Id, score, acc);
            Leaderboard.Post(this, cur, score, acc, stats.Kills, log);
            last = new Result
            {
                Id = cur.Id,
                Score = score,
                Acc = acc,
                PrevHigh = high,
                NewHigh = (newHigh && high >= 0f),
                Kills = stats.Kills,
                HeadRate = ((stats.Hits > 0) ? ((float)stats.HeadHits / (float)stats.Hits) : 0f)
            };
            if (last.NewHigh)
            {
                Sounds.Highscore();
            }
            ScenarioId id = cur.Id;
            ClearRun();
            if (Shell.I != null)
            {
                Shell.I.Open(TrainerPages.ScenarioPageFor(id));
            }
        }

        // ---------------------------------------------------------- update

        private void Update()
        {
            if (inMainMenu)
            {
                HideHudInMenu();
            }
            Game.TickEnter();
            Trained.Tick(arena != null && cur != null && state == RunState.Running && !halted);
            HandleKeys();
            Arena.Tick();
            if (arena == null)
            {
                if (debris.Count > 0)
                {
                    CleanDebris(all: true);
                }
                TickPending();
                return;
            }
            FirstPersonController localPlayer = Game.LocalPlayer;
            if (localPlayer == null)
            {
                Abandon();
                return;
            }
            if (!InstanceFinder.IsServer || !Game.InExploration)
            {
                LeaveArena(teleportBack: false);
                return;
            }
            if (Game.OthersPresent)
            {
                LeaveArena(teleportBack: true);
                Game.Notify("closed the arena, someone joined");
                return;
            }
            PauseManager pm = PauseManager.Instance;
            bool wantPause = menuPause || (state == RunState.Running && pm != null && pm.pause) || TrainerPatches.PauseMenuOpen(pm);
            // three pauses a run: after that a menu opened mid run doesn't stop it, the clock and the players go on
            if (wantPause && !halted && state == RunState.Running)
            {
                if (pausesUsed >= MaxPauses)
                {
                    wantPause = false;
                    if (!toldNoPauses) { toldNoPauses = true; Game.Notify("no pauses left this run, it goes on"); }
                }
                else
                {
                    pausesUsed++;
                    int left = MaxPauses - pausesUsed;
                    Game.Notify(left == 0 ? "paused, that was the last pause this run" : "paused, " + left + (left == 1 ? " pause" : " pauses") + " left this run");
                }
            }
            else if (!wantPause) toldNoPauses = false;
            SetHalted(wantPause);
            if (!halted)
            {
                Clock += Time.deltaTime;
            }
            // a reload going on stands still with the run (TrainerPatches.ReloadPostfix), its animation and sound too
            gear.HoldReloads(halted && state == RunState.Running);
            float clock = Clock;
            CleanDebris(all: false);
            if (Time.time >= nextHatSweep)
            {
                nextHatSweep = Time.time + 0.25f;
                Bodies.SweepHats(arena);
            }
            MaintainWeapons(localPlayer);
            ForceMinimalHud(localPlayer);
            UnstickZoom(localPlayer, pm);
            if (state == RunState.Countdown) SpawnNextInitial();
            // the countdown (3 2 1, or shorter) starts once the loading screen has faded out
            // (nothing ticks or starts while it's still up, or the "3" plays every frame of the fade)
            bool covered = state == RunState.Countdown && Cover.Up;
            if (covered)
            {
                countdownEnd = clock + Cfg.CountdownSeconds;
                countTick = Cfg.CountdownSeconds > 0 ? Cfg.CountdownSeconds + 1 : -1;
            }
            if (!halted)
            {
                if (!covered && state == RunState.Countdown && countTick > 0)
                {
                    int left = Mathf.CeilToInt(countdownEnd - clock);
                    if (left >= 1 && left < countTick)
                    {
                        countTick = left;
                        Sounds.Tick();
                    }
                }
                if (!covered && state == RunState.Countdown && clock >= countdownEnd)
                {
                    if (countTick > 0)
                    {
                        Sounds.Go();
                    }
                    countTick = -1;
                    FinishInitial();
                    state = RunState.Running;
                    runEnd = clock + Duration;
                    pausesUsed = 0;
                    toldNoPauses = false;
                    RunLog.Begin();
                    foreach (Bot bot in bots)
                    {
                        bot.Frozen = false;
                        if (cur.Stay > 0f) bot.Expire = clock + cur.Stay;
                    }
                    if (cur.Id == ScenarioId.FgFlick)
                    {
                        nextSpawnAt = clock + 0.4f;
                    }
                }
                UpdateBots(localPlayer, clock);
                SpawnMarkTick(clock);
                if (state == RunState.Running)
                {
                    LogFrame(localPlayer, clock);
                    ScenarioTick(clock);
                    if (clock >= runEnd)
                    {
                        Finish();
                    }
                }
            }
            HudColorsChanged();
            UpdateHud(clock);
        }

        // Seconds into the run.
        private float RunTime { get { return Clock - (runEnd - Duration); } }

        // The run log's frame: the view, and whether the crosshair is on a player.
        private void LogFrame(FirstPersonController p, float clock)
        {
            Camera cam = p.playerCamera;
            Bot under = null;
            bool on = cam != null && RayBot(cam.transform.position, cam.transform.forward, out under, out _, wantHead: false);
            float t = clock - (runEnd - Duration);
            // the first time your crosshair reaches a player that came into sight: how long that took
            if (under != null && !under.Acquired)
            {
                under.Acquired = true;
                if (under.SeenAt >= 0f && under.SeenAngle >= 0f) RunLog.Acquire(t, clock - under.SeenAt, under.SeenAngle);
            }
            RunLog.Frame(p, t, on);
        }

        // How far the crosshair is from the nearest player's chest, in degrees.
        private float AimError(Vector3 origin, Vector3 dir)
        {
            float best = 180f;
            foreach (var b in bots)
            {
                if (b.Dead || b.T == null) continue;
                best = Mathf.Min(best, Vector3.Angle(dir, Drawn(b) + Vector3.up * 1.2f - origin));
            }
            return best;
        }

        // Freezes the bots' animations along with the run.
        // when the running run was paused (real time), -1 while it isn't
        private float pausedSince = -1f;

        private void SetHalted(bool on)
        {
            if (on == halted) return;
            halted = on;
            // a pause while the run is going goes in its log (more than a few keep the run off strafth.com)
            if (on && state == RunState.Running) pausedSince = Time.unscaledTime;
            else if (!on && pausedSince >= 0f)
            {
                RunLog.Pause(RunTime, Time.unscaledTime - pausedSince);
                pausedSince = -1f;
            }
            foreach (var b in bots)
            {
                if (b.Anim != null) b.Anim.speed = on ? 0f : 1f;
                if (b.Pose != null && b.Pose != b.Anim) b.Pose.speed = on ? 0f : 1f;
            }
        }

        private bool inMainMenu;

        // Leave match from the game's menu can leave the minimal hud (your health) up in the main menu,
        // the game only hides it while it still counts you as the player's owner. It never belongs there.
        private static void HideHudInMenu()
        {
            var pm = PauseManager.Instance;
            if (pm != null && pm.minimalistUi != null && pm.minimalistUi.activeSelf) pm.minimalistUi.SetActive(false);
        }

        private void ForceMinimalHud(FirstPersonController p) { HudLock.Force(p); }

        private void RestoreHud() { HudLock.Restore(); }

        // pauses a run can have, and how many this one has had
        private const int MaxPauses = 3;
        private int pausesUsed;
        private bool toldNoPauses;

        private void LateUpdate()
        {
            // after every Update: the arena never keeps the home screen's 90 fps cap
            ArenaPatches.FrameCap();
            try { SmoothBodies(); } catch (System.Exception fail) { Plugin.WarnOnce("Trainer.LateUpdate", fail); }
            try { AimHeads(); } catch (System.Exception fail) { Plugin.WarnOnce("Trainer.LateUpdate", fail); }
            if (!Locked) return;
            var p = Game.LocalPlayer;
            if (p == null) return;
            Vector3 pos = p.transform.position;
            // only correct real drift, and move the controller instead of teleporting it.
            // toggling the controller every frame reset its grounded state, which made the arms bob and jitter
            if (new Vector2(pos.x - lockPos.x, pos.z - lockPos.z).sqrMagnitude > 0.0009f || pos.y > lockPos.y + 0.6f)
            {
                var cc = p.characterController;
                Vector3 target = new Vector3(lockPos.x, Mathf.Min(pos.y, lockPos.y + 0.6f), lockPos.z);
                if (cc != null && cc.enabled)
                {
                    Vector3 delta = target - pos;
                    if (cc.isGrounded) delta.y -= 0.02f;
                    cc.Move(delta);
                }
                else p.transform.position = target;
            }
            p.customForceFinal = Vector3.zero;
            CachePlayer(p);
            Gear.StopPush(pForce);
        }

        private FirstPersonController pCached;
        private CustomAddForce pForce;

        private void CachePlayer(FirstPersonController p)
        {
            if (p == pCached) return;
            pCached = p;
            pForce = p != null ? p.GetComponent<CustomAddForce>() : null;
        }

        private void HandleKeys()
        {
            // the key first: the checks after it cost more and only matter when it's pressed
            if (!InArena || !Shell.KeyDown(Cfg.RestartKey.Value.MainKey)) return;
            if (Shell.I != null && (Shell.I.Rebinding != null || Shell.I.ReboundFrame == Time.frameCount)) return;
            var pm = PauseManager.Instance;
            if (Game.Typing) return;
            // the game's own pause menu is open: leave the key alone
            if (pm != null && pm.pause && !Shell.IsOpen && state != RunState.Countdown && !Game.InMainMenu) return;
            RequestStart(Cfg.Scenario.Value);
        }

        public void AddDebris(GameObject go)
        {
            if (go != null) debris.Add(new KeyValuePair<GameObject, float>(go, Time.time + 2f));
        }

        private void CleanDebris(bool all)
        {
            for (int i = debris.Count - 1; i >= 0; i--)
            {
                if (all || debris[i].Key == null || Time.time >= debris[i].Value)
                {
                    if (debris[i].Key != null) Destroy(debris[i].Key);
                    debris.RemoveAt(i);
                }
            }
        }

        private const float LobbyRetryDelay = 5f;

        private float lobbyRetryAt;

        private int lobbyRetries;

        public ScenarioId? Current
        {
            get
            {
                if (arena == null || cur == null)
                {
                    return null;
                }
                return cur.Id;
            }
        }

        // a jump once it's back at full speed on its new strafe (a player jumps running, measured: about 8.5 at
        // takeoff), and mostly held the same way to the landing (0.53 s); now and then it switches side in the air
        private static void JumpSoon(Bot b, float t)
        {
            b.JumpAt = t + UnityEngine.Random.Range(0.22f, 0.4f);
            float air = UnityEngine.Random.value < 0.35f ? UnityEngine.Random.Range(0.15f, 0.4f) : UnityEngine.Random.Range(0.58f, 0.75f);
            b.SegEnd = Mathf.Max(b.SegEnd, b.JumpAt + air);
        }

        private void UpdateHud(float t)
        {
            if (hudCanvas == null || !hudCanvas.gameObject.activeSelf)
            {
                return;
            }
            bool running = state == RunState.Running && cur != null;
            hudPanel.SetActive(running && Cfg.StatsHud.Value);
            UpdatePb(running);
            bool isOpen = Shell.IsOpen;
            hudPaused.gameObject.SetActive(halted && !isOpen);
            hudCount.gameObject.SetActive(state == RunState.Countdown && countdownEnd > t && !halted && !Cover.Up);
            hudHint.gameObject.SetActive(state == RunState.None && !isOpen);
            string hint = "";
            if (running && cur.Peek)
            {
                foreach (Bot bot in bots)
                {
                    if (!bot.Dead && bot.T != null)
                    {
                        hint = ((arena.Local(bot.T.position).x < 0f) ? "< left" : "right >");
                        break;
                    }
                }
            }
            hudArrow.gameObject.SetActive(hint.Length > 0);
            if ((object)hint != shownArrow)
            {
                shownArrow = hint;
                hudArrow.text = hint;
            }
            if (state == RunState.Countdown)
            {
                int n = CountText.Units(countdownEnd - t);
                if (n != shownCount) { shownCount = n; hudCount.text = CountText.Of(n); }
            }
            if (running)
            {
                int tenths = Mathf.CeilToInt(Mathf.Max(0f, runEnd - t) * 10f);
                if (tenths != shownTenths)
                {
                    shownTenths = tenths;
                    hudTime.text = ((float)tenths / 10f).ToString("0.0", CultureInfo.InvariantCulture);
                }
                SetNum(hudScore, ref shownScore, Mathf.RoundToInt(ScoreNow()), null);
                SetNum(hudAcc, ref shownAcc, Mathf.RoundToInt(AccuracyNow() * 100f), "%");
            }
            else
            {
                shownTenths = (shownScore = (shownAcc = int.MinValue));
            }
            if (state == RunState.None)
            {
                int hintKey = (int)((int)((int)Cfg.RestartKey.Value.MainKey * 64 + Cfg.Scenario.Value) * 1024 + (int)CoreConfig.MenuKey.Value.MainKey);
                if (hintKey != shownHint)
                {
                    shownHint = hintKey;
                    hudHint.text = "press " + PageUI.KeyLabel(Cfg.RestartKey.Value.MainKey) + " to play " + Scenarios.Get(Cfg.Scenario.Value).Title + "      " + PageUI.KeyLabel(CoreConfig.MenuKey.Value.MainKey) + " for the menu";
                }
            }
        }

        // Whether any part of a body standing there is on your screen with nothing of the arena in the way. Feet,
        // middle and head are each checked against the whole view (up and down too, not just left and right).
        internal static bool InSightOf(Arena arena, Vector3 feet)
        {
            FirstPersonController localPlayer = Game.LocalPlayer;
            Camera camera = localPlayer != null ? localPlayer.playerCamera : null;
            if (camera == null) return true;
            Vector3 eye = camera.transform.position;
            foreach (float up in SightHeights)
            {
                Vector3 point = feet + Vector3.up * up;
                Vector3 vp = camera.WorldToViewportPoint(point);
                if (vp.z <= 0f || vp.x < -0.02f || vp.x > 1.02f || vp.y < -0.02f || vp.y > 1.02f) continue;
                Vector3 to = point - eye;
                bool blocked = false;
                foreach (RaycastHit hit in Physics.RaycastAll(eye, to.normalized, to.magnitude, -1, QueryTriggerInteraction.Ignore))
                {
                    if (arena != null && arena.Owns(hit.collider)) { blocked = true; break; }
                }
                if (!blocked) return true;
            }
            return false;
        }

        private static readonly float[] SightHeights = new float[3] { 0.3f, 1.1f, 1.8f };

        private static readonly List<ParticleSystem> strayFx = new List<ParticleSystem>(16);

        private static readonly HashSet<GameObject> strayRoots = new HashSet<GameObject>();

        // Removes effect objects that got attached to a bot: every "(Clone)" under it that holds a particle system,
        // except what sits under the hat's spot.
        private static void StripEffects(GameObject go, PlayerSetup setup)
        {
            if (go == null)
            {
                return;
            }
            Transform hatSpot = ((setup != null && setup.hatToWearPosition != null) ? setup.hatToWearPosition.transform : null);
            go.GetComponentsInChildren(includeInactive: true, strayFx);
            foreach (ParticleSystem fx in strayFx)
            {
                if (fx == null)
                {
                    continue;
                }
                Transform cloneRoot = null;
                Transform up = fx.transform;
                while (up != null && up != go.transform)
                {
                    if (hatSpot != null && up == hatSpot)
                    {
                        cloneRoot = null;
                        break;
                    }
                    if (up.name.EndsWith("(Clone)", StringComparison.Ordinal))
                    {
                        cloneRoot = up;
                    }
                    up = up.parent;
                }
                if (cloneRoot != null)
                {
                    strayRoots.Add(cloneRoot.gameObject);
                }
            }
            strayFx.Clear();
            foreach (GameObject strayRoot in strayRoots)
            {
                strayRoot.SetActive(value: false);
                UnityEngine.Object.Destroy(strayRoot);
            }
            strayRoots.Clear();
        }
    }
}
