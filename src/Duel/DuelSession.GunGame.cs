// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections;
using System.Collections.Generic;
using FishNet;
using FishNet.Object;
using Strafth.AimTrainer;
using UnityEngine;
using Object = UnityEngine.Object;
using FishNet.Component.Transforming;
using FishNet.Managing.Client;
using FishNet.Managing.Timing;
using HarmonyLib;
using System.Globalization;
using System.Reflection;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Strafth.Duels
{
    // Gun game (see GunGame for the ladder). Everyone starts on the first gun. A kill moves you on to the next gun
    // right away, two assists do too (but never onto the win). A kill with the golden impetus, the last gun, wins;
    // it kills in one hit. If the time runs out, the furthest along wins.
    //
    // The guns are the game's own, untouched: reloads, spread and recoil as usual. They just never run out of ammo
    // (the ammo is topped up like in the other modes) and the ammo count isn't shown. Health is the game's own 100.
    //
    // The host makes every player's next gun ahead of time, in a locker under the map, so a level up hands it over
    // the moment the kill counts instead of after the half second a new gun takes to show up for everyone.
    internal sealed partial class DuelSession
    {
        // assists: damage dealt to someone in the last few seconds before they died, at least a quarter of their health
        private const float AssistWindow = 8f,AssistMin = 1f;

        // host: each player's next gun, waiting in the locker, and the level it's for
        private readonly Dictionary<ulong, GameObject> ggNext = new Dictionary<ulong, GameObject>();
        private readonly Dictionary<ulong, int> ggNextLevel = new Dictionary<ulong, int>();
        private readonly Dictionary<ulong, float> ggNextMade = new Dictionary<ulong, float>();
        // host: who hurt whom lately: victim -> attacker -> (damage, when last)
        private readonly Dictionary<ulong, Dictionary<ulong, KeyValuePair<float, float>>> ggDealt = new Dictionary<ulong, Dictionary<ulong, KeyValuePair<float, float>>>();
        // host: the gun of the hit being turned into a kill right now (only a golden impetus kill wins)
        private Weapon ggKillWeapon;

        // full health in this mode: the game's own in gun game, double that in the others
        private float MaxHealth { get { return Mode.NormalHealth ? normalHealth : FullHealth; } }

        public int LevelOf(ulong id) { return LineOf(id).Level; }

        private void GunGameAwake()
        {
            Net.On("lvl", OnLevel);
            Net.On("ggdrop", delegate(ulong from, string[] f)
            {
                if (FromHost(from) && f.Length > 0) HideDropped(Int(f[0]));
            });
        }

        // ---------------------------------------------------------- host

        // Who hurt whom, for assists.
        private void NoteDealt(ulong victim, ulong attacker, float damage)
        {
            if (!Mode.GunGame || attacker == 0 || attacker == victim || damage <= 0f) return;
            Dictionary<ulong, KeyValuePair<float, float>> d;
            if (!ggDealt.TryGetValue(victim, out d)) ggDealt[victim] = d = new Dictionary<ulong, KeyValuePair<float, float>>();
            KeyValuePair<float, float> was;
            float sum = d.TryGetValue(attacker, out was) && Time.time - was.Value <= AssistWindow ? was.Key : 0f;
            d[attacker] = new KeyValuePair<float, float>(sum + damage, Time.time);
        }

        // Rockets and other things that hurt without a gun's hit name who fired them first (the game's SetKiller):
        // that counts as their last hit, so a rocket kill goes to whoever fired it.
        public void HostSetKiller(PlayerHealth victim, Transform killer)
        {
            if (!Running || !Mode.GunGame || killer == null) return;
            ulong vid = Member(victim);
            if (vid == 0) return;
            ulong sid = Member(killer.GetComponent<PlayerHealth>());
            if (sid != 0 && sid != vid) lastHit[vid] = new KeyValuePair<ulong, float>(sid, Time.time);
        }

        // A kill in gun game: the killer moves up a gun (or wins, with the golden impetus), anyone who helped gets
        // an assist, the victim respawns.
        private void GgFrag(ulong victim, ulong killer, bool fell)
        {
            Weapon killedWith = ggKillWeapon;
            ggKillWeapon = null;
            bool knifed = ggMelee && !fell && killer != 0L && killer != victim && IsKnife(killedWith);
            FeedKill(victim, killer, fell, knifed ? "stylus" : null);
            if (Board.TryGetValue(victim, out var victimRow))
            {
                victimRow.Deaths++;
            }
            bool won = false;
            if (killer != 0L && killer != victim && Board.TryGetValue(killer, out var row))
            {
                row.Kills++;
                SetHealth(killer, MaxHealth);
                Net.Send(killer, "frag", victim);
                if (!knifed)
                {
                    if (row.Level >= GunGame.Last)
                    {
                        won = killedWith != null && GunGame.IsImpetus(killedWith);
                    }
                    else
                    {
                        LevelUp(killer, row, "kill");
                    }
                }
            }
            if (knifed && victimRow != null)
            {
                LevelDown(victim, victimRow, killer);
            }
            Assists(victim, killer);
            ggDealt.Remove(victim);
            if (won)
            {
                EndMatch(killer);
            }
            else
            {
                RespawnVictim(victim, killer);
            }
        }

        private void Assists(ulong victim, ulong killer)
        {
            Dictionary<ulong, KeyValuePair<float, float>> d;
            if (!ggDealt.TryGetValue(victim, out d)) return;
            foreach (var kv in d)
            {
                ulong a = kv.Key;
                Line l;
                if (a == killer || a == victim || Time.time - kv.Value.Value > AssistWindow || kv.Value.Key < AssistMin || !Board.TryGetValue(a, out l)) continue;
                // the golden impetus has to get its own kill
                if (l.Level >= GunGame.Last) continue;
                l.Assists++;
                if (l.Assists >= 2) { l.Assists = 0; LevelUp(a, l, "assists"); }
                else SendEveryone("lvl", a, l.Level, l.Assists, "assist");
            }
        }

        private void LevelUp(ulong id, Line l, string why)
        {
            l.Level = Mathf.Min(l.Level + 1, GunGame.Last);
            SendEveryone("lvl", id, l.Level, l.Assists, why);
            boardDirtyAt = Time.time;
            StartCoroutine(GgSwap(id, l.Level));
        }

        // The new gun into their hand: the one waiting in the locker if it's the right one, a new one otherwise.
        // Their old gun drops and goes a moment later (everyone hides it right away).
        private IEnumerator GgSwap(ulong id, int level)
        {
            float wait = Time.time + 3f;
            while (giving.Contains(id) && Time.time < wait) yield return null;
            if (!IsHost || arena == null || LevelOf(id) != level || !roster.Contains(id)) yield break;
            giving.Add(id);
            GameObject go = null;
            try
            {
                GameObject pre;
                int preLevel;
                ggNext.TryGetValue(id, out pre);
                ggNextLevel.TryGetValue(id, out preLevel);
                var preNob = pre != null ? pre.GetComponent<NetworkObject>() : null;
                ggNext.Remove(id);
                if (pre != null && preLevel == level && preNob != null && preNob.IsSpawned)
                {
                    go = pre;
                    // made only a moment ago (two kills in a row): everyone's copy needs its half second first
                    float made;
                    if (ggNextMade.TryGetValue(id, out made) && Time.time - made < 0.5f) yield return new WaitForSeconds(0.5f - (Time.time - made));
                }
                else
                {
                    if (pre != null) Gear.Despawn(pre);
                    go = MakeGun(level, LockerSpot(id));
                    if (go == null) yield break;
                    var nob = go.GetComponent<NetworkObject>();
                    for (int i = 0; i < 90 && go != null && nob != null && !nob.IsSpawned; i++) yield return null;
                    // everyone's copy of the gun should be set up before it's picked up (see SpawnGun)
                    yield return new WaitForSeconds(0.5f);
                }
                if (go == null || !IsHost || arena == null || LevelOf(id) != level || !roster.Contains(id))
                {
                    Gear.Despawn(go);
                    yield break;
                }
                GameObject old;
                guns.TryGetValue(id, out old);
                guns[id] = go;
                RefreshGunList();
                Gear.SetVolume(go.GetComponent<Weapon>());
                Net.Send(id, "gun", go.GetComponent<NetworkObject>().ObjectId);
                if (old != null && old != go)
                {
                    var on = old.GetComponent<NetworkObject>();
                    if (on != null) SendEveryone("ggdrop", on.ObjectId);
                    StartCoroutine(DespawnAfter(old, 1.5f));
                }
            }
            finally { giving.Remove(id); }
            PrepareNext(id);
        }

        private static IEnumerator DespawnAfter(GameObject go, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            Gear.Despawn(go);
        }

        // Makes the gun after the one they have now, if it isn't waiting already.
        private void PrepareNext(ulong id)
        {
            Line l;
            if (!IsHost || arena == null || !Mode.GunGame || !Board.TryGetValue(id, out l) || l.Level >= GunGame.Last) return;
            int lv = l.Level + 1;
            GameObject pre;
            int preLevel;
            if (ggNext.TryGetValue(id, out pre) && pre != null && ggNextLevel.TryGetValue(id, out preLevel) && preLevel == lv) return;
            if (pre != null) Gear.Despawn(pre);
            var go = MakeGun(lv, LockerSpot(id));
            if (go == null) { ggNext.Remove(id); return; }
            ggNext[id] = go;
            ggNextLevel[id] = lv;
            ggNextMade[id] = Time.time;
        }

        private Vector3 LockerSpot(ulong id) { return GunGameMaps.Locker(Mathf.Max(0, roster.IndexOf(id))); }

        private GameObject MakeGun(int level, Vector3 local)
        {
            var prefab = GunGame.Prefab(level);
            if (prefab == null || arena == null)
            {
                Game.Notify("could not find the " + GunGame.NameAt(level));
                return null;
            }
            try
            {
                var go = Object.Instantiate(prefab, arena.World(local), Quaternion.identity, arena.Root.transform);
                InstanceFinder.ServerManager.Spawn(go);
                return go;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Gun game gun failed: " + e);
                return null;
            }
        }

        private void DropNext(ulong id)
        {
            GameObject pre;
            if (ggNext.TryGetValue(id, out pre)) Gear.Despawn(pre);
            ggNext.Remove(id);
            ggNextLevel.Remove(id);
            ggNextMade.Remove(id);
        }

        // Furthest along the ladder, then most kills; nobody on a tie.
        private ulong GgLeader()
        {
            ulong best = 0;
            int bestLevel = -1, bestKills = -1;
            bool tie = false;
            foreach (var id in roster)
            {
                Line l;
                if (!Board.TryGetValue(id, out l)) continue;
                if (l.Level > bestLevel || (l.Level == bestLevel && l.Kills > bestKills)) { bestLevel = l.Level; bestKills = l.Kills; best = id; tie = false; }
                else if (l.Level == bestLevel && l.Kills == bestKills) tie = true;
            }
            return tie ? 0 : best;
        }

        // ---------------------------------------------------------- everyone

        // Someone moved up a gun (or got an assist): their level on the board right away, and a line for you.
        private void OnLevel(ulong from, string[] f)
        {
            if (!FromHost(from) || f.Length < 3)
            {
                return;
            }
            ulong who = ULong(f[0]);
            int level = Mathf.Clamp(Int(f[1]), 0, GunGame.Last);
            string why = ((f.Length > 3) ? f[3] : "");
            if (Board.TryGetValue(who, out var row))
            {
                row.Level = level;
                row.Assists = Int(f[2]);
            }
            nextScan = Mathf.Min(nextScan, Time.time + 0.6f);
            if (hud == null)
            {
                return;
            }
            hud.BoardChanged();
            if (why == "knifed")
            {
                ulong by = ((f.Length > 4) ? ULong(f[4]) : 0);
                if (who == Net.Me)
                {
                    knifedAt = Time.time;
                }
                if (who == Net.Me)
                {
                    hud.Say("demoted" + ((by != 0L) ? (" by " + Game.NameOf(by)) : "") + ": " + GunGame.NameAt(level) + " (" + (level + 1) + "/" + GunGame.Count + ")");
                }
                else if (by == Net.Me)
                {
                    hud.Say("you demoted " + Game.NameOf(who) + ", back to the " + GunGame.NameAt(level));
                }
            }
            else if (who == Net.Me)
            {
                if (why == "assist")
                {
                    hud.Say("assist, one more for the next gun");
                    return;
                }
                Sounds.Go();
                if (level >= GunGame.Last)
                {
                    hud.Say("golden impetus! one hit kills, get a kill with it to win");
                    return;
                }
                hud.Say(((why == "assists") ? "two assists: " : "") + GunGame.NameAt(level) + " (" + (level + 1) + "/" + GunGame.Count + ")");
            }
            else if (level >= GunGame.Last && why != "assist")
            {
                hud.Say(Game.NameOf(who) + " has the golden impetus");
            }
        }

        // The gun someone just swapped away from, hidden here while it drops (the host removes it a moment later).
        private static void HideDropped(int objectId)
        {
            var cm = InstanceFinder.ClientManager;
            NetworkObject nob;
            if (cm == null || !cm.Objects.Spawned.TryGetValue(objectId, out nob) || nob == null) return;
            foreach (var r in nob.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        // The top line in gun game: your gun and the next one, the time left. Spectators see who's in front.
        private string GgTopLine()
        {
            string clock = "";
            if (timeLimit > 0f)
            {
                float played = Mathf.Max(0f, Time.time - startedAt - 3f);
                int left = Mathf.Max(0, Mathf.CeilToInt(timeLimit - played));
                clock = left / 60 + ":" + (left % 60).ToString("00", CultureInfo.InvariantCulture);
            }
            if (Spectating || !roster.Contains(Net.Me))
            {
                ulong leader = GgLeader();
                return ((leader != 0L) ? (Game.NameOf(leader) + " in front, " + (LevelOf(leader) + 1) + "/" + GunGame.Count + "   ") : "") + clock;
            }
            int level = LevelOf(Net.Me);
            string line = level + 1 + "/" + GunGame.Count + "  " + GunGame.NameAt(level);
            line += LauncherLine();
            if (level < GunGame.Last)
            {
                line = line + "   next: " + GunGame.NameAt(level + 1);
            }
            if (clock.Length <= 0)
            {
                return line;
            }
            return line + "     " + clock;
        }
    }
}
