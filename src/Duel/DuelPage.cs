// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using FishNet;
using TMPro;
using UnityEngine;
using BepInEx.Configuration;
using System;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Strafth.Duels
{
    // play / multiplayer / a mode: what it is, the map or events, who in your game plays (and who watches), and
    // start or end.
    internal sealed class DuelPage : MenuPage
    {
        private readonly ModeDef mode;
        public DuelPage(ModeDef mode) { this.mode = mode; }
        public override string[] Path { get { return new[] { "play", "multiplayer", mode.Name }; } }

        private const float RowH = 36f,RowStep = 40f;

        public override void Build(PageUI ui)
        {
            DuelSession duel = DuelSession.I;
            ui.Crumb();
            float y = ui.Y;
            bool flag = InstanceFinder.IsServer || (Game.InMainMenu && InstanceFinder.IsOffline);
            bool flag2 = DuelSession.Active && duel.Mode == mode;
            if (flag && duel != null)
            {
                duel.Hello();
            }
            ui.Text(mode.Name, 34f, UI.Txt, 0f, y, 590f, 44f);
            string desc = mode.Desc;
            TextMeshProUGUI textMeshProUGUI = ui.Text(desc, 18f, UI.Mix(0.6f), 0f, y + 48f, 590f, 72f, TextAlignmentOptions.TopLeft);
            textMeshProUGUI.characterSpacing = 0f;
            float num = Mathf.Min(72f, textMeshProUGUI.GetPreferredValues(desc, 590f, 0f).y);
            string why;
            if (flag2)
            {
                UI.At((RectTransform)UI.Btn(ui.Root, duel.IsHost ? "end" : "leave", 24f, delegate
                {
                    duel.LeaveSelf();
                    ui.Rebuild();
                }, filled: true).transform, 620f, y + 4f, 190f, 54f);
            }
            else if (flag && !DuelSession.Active && DuelSession.CanHost(out why))
            {
                UI.At((RectTransform)UI.Btn(ui.Root, "start", 24f, delegate
                {
                    duel.HostStart(mode.Id);
                }, filled: true).transform, 620f, y + 4f, 190f, 54f);
            }
            y += 56f + num;
            ui.Tags(mode.Tags, 0f, y);
            ui.Y = y + 48f;
            if (mode.Rounds)
            {
                if (mode.Stages.Length > 1)
                {
                    List<string> names2 = new List<string> { "random" };
                    Stage[] stages = mode.Stages;
                    foreach (Stage stage in stages)
                    {
                        names2.Add(stage.Name);
                    }
                    string cur = Vamp1v1Maps.Renamed(Cfg.Event.Value);
                    if (!names2.Contains(cur))
                    {
                        cur = "random";
                    }
                    ui.Pick("events", cur, delegate(int step)
                    {
                        Cfg.Event.Value = ArenaFeature.Step(names2, cur, step);
                        ui.Rebuild();
                    });
                }
                ConfigEntry<int> setting = mode.RoundsSetting();
                int lo = (mode.Beam ? 5 : 10);
                int hi = (mode.Beam ? 20 : 30);
                int rounds = Mathf.Clamp(setting.Value / 5 * 5, lo, hi);
                ui.Pick("first to", rounds + " rounds", delegate(int step)
                {
                    setting.Value = Wrap(rounds + step * 5, lo, hi);
                    ui.Rebuild();
                });
            }
            else if (mode.PickMap)
            {
                List<string> names = new List<string>();
                Stage[] stages = mode.Stages;
                foreach (Stage stage2 in stages)
                {
                    names.Add(stage2.Name);
                }
                Stage picked = mode.Stages[mode.PickedStage()];
                ui.Pick("map", picked.Label, delegate(int step)
                {
                    mode.MapSetting().Value = ArenaFeature.Step(names, picked.Name, step);
                    ui.Rebuild();
                });
            }
            if (mode.Smash)
            {
                ui.Pick("mode", Cfg.SmashTeams.Value ? "teams" : "free for all", delegate
                {
                    Cfg.SmashTeams.Value = !Cfg.SmashTeams.Value;
                    ui.Rebuild();
                });
            }
            if (mode.Instagib)
            {
                int num2 = ((Cfg.InstagibMinutes.Value > 0) ? Mathf.Clamp(Cfg.InstagibMinutes.Value, 5, 30) : 0);
                int frags = Mathf.Clamp(Cfg.InstagibFrags.Value, 20, 50);
                int at = Array.IndexOf(TimeSteps, num2);
                if (at < 0)
                {
                    at = 1;
                }
                ui.Pick("time limit", (num2 == 0) ? "∞" : (num2 + " minutes"), delegate(int step)
                {
                    Cfg.InstagibMinutes.Value = TimeSteps[(at + step + TimeSteps.Length) % TimeSteps.Length];
                    ui.Rebuild();
                });
                ui.Pick("frag limit", frags + " frags", delegate(int step)
                {
                    Cfg.InstagibFrags.Value = Wrap(frags + step * 10, 20, 50);
                    ui.Rebuild();
                });
            }
            Players(ui, duel, flag);
        }

        private static readonly int[] TimeSteps = { 5, 10, 15, 20, 25, 30, 0 };

        // past the last value back to the first, and the other way round
        private static int Wrap(int v, int lo, int hi) { return v > hi ? lo : v < lo ? hi : v; }


        private void Players(PageUI ui, DuelSession duel, bool host)
        {
            bool flag = mode.Spectators && host && !DuelSession.Active && duel != null;
            bool flag2 = mode.Smash && Cfg.SmashTeams.Value && host && !DuelSession.Active && duel != null;
            ui.Header(flag ? "players  ·  click to pick" : (flag2 ? "players  ·  click to set teams" : "players"));
            List<ulong> list = new List<ulong>();
            List<ulong> list2 = new List<ulong>();
            if (host && duel != null && !DuelSession.Active)
            {
                duel.Split(mode, list, list2);
            }
            List<ClientInstance> list3 = new List<ClientInstance>(Game.Clients);
            if (list3.Count > 8)
            {
                list3.RemoveRange(8, list3.Count - 8);
            }
            bool flag3 = list3.Count > 4;
            float num = (flag3 ? 399f : 810f);
            float y = ui.Y;
            for (int i = 0; i < list3.Count; i++)
            {
                ulong playerSteamID = list3[i].PlayerSteamID;
                bool num2 = playerSteamID == Net.Me;
                string text = (DuelSession.Active ? (duel.Roster.Contains(playerSteamID) ? ((playerSteamID == Net.Me) ? "you, playing" : "playing") : ((!duel.Watchers.Contains(playerSteamID)) ? "not in it" : ((playerSteamID == Net.Me) ? "you, spectating" : "spectating"))) : ((!host) ? ((playerSteamID == Net.Me) ? "you" : "") : ((duel == null) ? "no strafth" : ((list.Contains(playerSteamID) && flag2) ? (((playerSteamID == Net.Me) ? "you, " : "") + DuelSession.TeamName(duel.TeamPick(playerSteamID))) : (list.Contains(playerSteamID) ? ((!mode.Spectators) ? ((playerSteamID == Net.Me) ? "you" : "ready") : ((playerSteamID == Net.Me) ? "you, plays" : "plays")) : ((!list2.Contains(playerSteamID)) ? (duel.OtherVersion(playerSteamID) ? "other strafth version" : "no strafth") : ((playerSteamID == Net.Me) ? "you, spectates" : "spectates")))))));
                float x = ((flag3 && i >= 4) ? (num + 12f) : 0f);
                float y2 = y + (float)(flag3 ? (i % 4) : i) * RowStep;
                if (num2)
                {
                    UI.At(UI.Accent(ui.Root).rectTransform, x, y2, num, RowH);
                }
                ulong who = playerSteamID;
                UnityAction onClick = null;
                if (flag && (list.Contains(playerSteamID) || list2.Contains(playerSteamID)))
                {
                    onClick = delegate
                    {
                        duel.TogglePick(who);
                        ui.Rebuild();
                    };
                }
                if (flag2 && list.Contains(playerSteamID))
                {
                    onClick = delegate
                    {
                        duel.CycleTeam(who);
                        ui.Rebuild();
                    };
                }
                bool flag4 = flag2 && list.Contains(playerSteamID);
                Button button = UI.Btn(ui.Root, flag4 ? Game.PlainName(playerSteamID) : Game.NameOf(playerSteamID), 20f, onClick);
                UI.At((RectTransform)button.transform, x, y2, num, RowH);
                TextMeshProUGUI textMeshProUGUI = (flag4 ? button.GetComponentInChildren<TextMeshProUGUI>() : null);
                if (textMeshProUGUI != null)
                {
                    textMeshProUGUI.color = DuelSession.TeamColor(duel.TeamPick(playerSteamID));
                }
                TextMeshProUGUI textMeshProUGUI2 = UI.Label(button.transform, text, 16f, text.Contains("play") ? UI.Txt : UI.Mix(0.55f), TextAlignmentOptions.MidlineRight);
                if (flag2 && list.Contains(playerSteamID))
                {
                    textMeshProUGUI2.color = DuelSession.TeamColor(duel.TeamPick(playerSteamID));
                }
                UI.Fill(textMeshProUGUI2.rectTransform);
                textMeshProUGUI2.margin = new Vector4(0f, 0f, 16f, 0f);
            }
            int num3 = (flag3 ? Mathf.Min(4, list3.Count) : list3.Count);
            ui.Y = y + (float)num3 * RowStep;
        }
    }
}
