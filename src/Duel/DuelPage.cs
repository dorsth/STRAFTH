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
        public override bool InSearch { get { return false; } }

        private const float RowH = 36f,RowStep = 40f;

        public override void Build(PageUI ui)
        {
            DuelSession duel = DuelSession.I;
            ui.Crumb();
            float y = ui.Y;
            bool flag = InstanceFinder.IsServer || (Game.InMainMenu && InstanceFinder.IsOffline);
            bool num = DuelSession.Active && duel.Mode == mode;
            if (flag && duel != null)
            {
                duel.Hello();
            }
            ui.Text(mode.Name, 34f, UI.Txt, 0f, y, 590f, 44f);
            string desc = mode.Desc;
            TextMeshProUGUI textMeshProUGUI = ui.Text(desc, 18f, UI.Mix(0.6f), 0f, y + 48f, 590f, 72f, TextAlignmentOptions.TopLeft);
            textMeshProUGUI.characterSpacing = 0f;
            float num2 = Mathf.Min(72f, textMeshProUGUI.GetPreferredValues(desc, 590f, 0f).y);
            string why;
            if (num)
            {
                Button button = UI.Btn(ui.Root, duel.IsHost ? "end" : "leave", 24f, delegate
                {
                    duel.LeaveSelf();
                    ui.Rebuild();
                }, filled: true);
                UI.At((RectTransform)button.transform, 620f, y + 4f, 190f, 54f);
                button.gameObject.AddComponent<TipArea>().Text = (duel.IsHost ? "end the match for everyone, all players go back to the STRAFTH box" : "leave the match and go back to the STRAFTH box, the others keep playing");
            }
            else if (flag && !DuelSession.Active && DuelSession.CanHost(out why))
            {
                UI.At((RectTransform)UI.Btn(ui.Root, "start", 24f, delegate
                {
                    duel.HostStart(mode.Id);
                }, filled: true).transform, 620f, y + 4f, 190f, 54f);
            }
            y += 56f + num2;
            ui.Tags(mode.Tags, 0f, y);
            ui.Y = y + 48f;
            if (mode.Rounds)
            {
                if (mode.Stages.Length > 1)
                {
                    List<string> eventNames = new List<string> { "random" };
                    Stage[] stages = mode.Stages;
                    foreach (Stage stage in stages)
                    {
                        eventNames.Add(stage.Name);
                    }
                    string cur = Vamp1v1Maps.Renamed(Cfg.Event.Value);
                    if (!eventNames.Contains(cur))
                    {
                        cur = "random";
                    }
                    ui.Pick("events", cur, delegate(int step)
                    {
                        Cfg.Event.Value = ArenaFeature.Step(eventNames, cur, step);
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
                List<string> mapNames = new List<string>();
                Stage[] stages = mode.Stages;
                foreach (Stage stage2 in stages)
                {
                    mapNames.Add(stage2.Name);
                }
                Stage picked = mode.Stages[mode.PickedStage()];
                ui.Pick("map", picked.Label, delegate(int step)
                {
                    mode.MapSetting().Value = ArenaFeature.Step(mapNames, picked.Name, step);
                    ui.Rebuild();
                });
            }
            if (mode.GunGame)
            {
                GunGame.GunSet set = GunGame.Picked();
                List<string> setNames = new List<string>();
                GunGame.GunSet[] sets = GunGame.Sets;
                foreach (GunGame.GunSet gunSet in sets)
                {
                    setNames.Add(gunSet.Name);
                }
                ui.Pick("guns", set.Name, delegate(int step)
                {
                    Cfg.GunGameGuns.Value = ArenaFeature.Step(setNames, set.Name, step);
                    ui.Rebuild();
                });
                ui.Pick("melee demotion", Cfg.GunGameDemotion.Value ? "on" : "off", delegate
                {
                    Cfg.GunGameDemotion.Value = !Cfg.GunGameDemotion.Value;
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
                bool bounce = Cfg.InstagibBounce.Value;
                ui.Pick("mode", bounce ? "bounce" : "normal", delegate
                {
                    Cfg.InstagibBounce.Value = !Cfg.InstagibBounce.Value;
                    ui.Rebuild();
                }, bounce ? "right click fires a rocket that doesn't hurt anyone, it only launches you. jump and shoot it at your feet or a wall to fly. left click is the smith, every hit kills."
                          : "left click is the smith, every hit kills. switch to bounce for a right click rocket that launches you.");
                int num3 = ((Cfg.InstagibMinutes.Value > 0) ? Mathf.Clamp(Cfg.InstagibMinutes.Value, 5, 30) : 0);
                int frags = Mathf.Clamp(Cfg.InstagibFrags.Value, 20, 50);
                int at = Array.IndexOf(TimeSteps, num3);
                if (at < 0)
                {
                    at = 1;
                }
                ui.Pick("time limit", (num3 == 0) ? "∞" : (num3 + " minutes"), delegate(int step)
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

        private const float AvatarSize = 28f;
        private static readonly Dictionary<ulong, Texture2D> faces = new Dictionary<ulong, Texture2D>();
        private static readonly Dictionary<ulong, float> faceRetry = new Dictionary<ulong, float>();

        // a player's Steam picture (rounded), kept once Steam has it and asked for again every couple of seconds
        // until then; the page shows it the next time it's built
        private static Texture2D Face(ulong id)
        {
            if (faces.TryGetValue(id, out var t) && t != null) return t;
            if (faceRetry.TryGetValue(id, out float next) && Time.unscaledTime < next) return null;
            faceRetry[id] = Time.unscaledTime + 2f;
            t = UI.Avatar(id, false);
            if (t != null) faces[id] = t;
            return t;
        }

        // past the last value back to the first, and the other way round
        private static int Wrap(int v, int lo, int hi) { return v > hi ? lo : v < lo ? hi : v; }


        private void Players(PageUI ui, DuelSession duel, bool host)
        {
            bool picking = mode.Spectators && host && !DuelSession.Active && duel != null;
            bool teams = mode.Smash && Cfg.SmashTeams.Value && host && !DuelSession.Active && duel != null;
            ui.Header(picking ? "players: click to pick" : (teams ? "players: click to set teams" : "players"));
            List<ulong> plays = new List<ulong>();
            List<ulong> watches = new List<ulong>();
            if (host && duel != null && !DuelSession.Active)
            {
                duel.Split(mode, plays, watches);
            }
            List<ClientInstance> clients = new List<ClientInstance>(Game.Clients);
            if (clients.Count > 8)
            {
                clients.RemoveRange(8, clients.Count - 8);
            }
            bool twoColumns = clients.Count > 4;
            float colW = (twoColumns ? 399f : 810f);
            float y = ui.Y;
            for (int i = 0; i < clients.Count; i++)
            {
                ulong id = clients[i].PlayerSteamID;
                bool isMe = id == Net.Me;
                string status = (DuelSession.Active ? (duel.Roster.Contains(id) ? ((id == Net.Me) ? "you, playing" : "playing") : ((!duel.Watchers.Contains(id)) ? "not in it" : ((id == Net.Me) ? "you, spectating" : "spectating"))) : ((!host) ? ((id == Net.Me) ? "you" : "") : ((duel == null) ? "no strafth" : ((plays.Contains(id) && teams) ? (((id == Net.Me) ? "you, " : "") + DuelSession.TeamName(duel.TeamPick(id))) : (plays.Contains(id) ? ((!mode.Spectators) ? ((id == Net.Me) ? "you" : "ready") : ((id == Net.Me) ? "you, plays" : "plays")) : ((!watches.Contains(id)) ? (duel.OtherVersion(id) ? "other strafth version" : "no strafth") : ((id == Net.Me) ? "you, spectates" : "spectates")))))));
                float x = ((twoColumns && i >= 4) ? (colW + 12f) : 0f);
                float rowY = y + (float)(twoColumns ? (i % 4) : i) * RowStep;
                if (isMe)
                {
                    UI.At(UI.Accent(ui.Root).rectTransform, x, rowY, colW, RowH);
                }
                ulong who = id;
                UnityAction onClick = null;
                if (picking && (plays.Contains(id) || watches.Contains(id)))
                {
                    onClick = delegate
                    {
                        duel.TogglePick(who);
                        ui.Rebuild();
                    };
                }
                if (teams && plays.Contains(id))
                {
                    onClick = delegate
                    {
                        duel.CycleTeam(who);
                        ui.Rebuild();
                    };
                }
                bool teamColored = teams && plays.Contains(id);
                Button button = UI.Btn(ui.Root, teamColored ? Game.PlainName(id) : Game.NameOf(id), 20f, onClick);
                UI.At((RectTransform)button.transform, x, rowY, colW, RowH);
                // their Steam picture on the left, the name moves over for it
                TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
                if (label != null) label.margin = new Vector4(48f, 0f, 16f, 0f);
                RawImage pic = UI.Node("avatar", button.transform).gameObject.AddComponent<RawImage>();
                pic.raycastTarget = false;
                UI.At(pic.rectTransform, 10f, (RowH - AvatarSize) * 0.5f, AvatarSize, AvatarSize);
                Texture2D face = Face(id);
                if (face != null) pic.texture = face;
                else pic.color = UI.Tint(0.14f);
                TextMeshProUGUI nameText = (teamColored ? label : null);
                if (nameText != null)
                {
                    nameText.color = DuelSession.TeamColor(duel.TeamPick(id));
                }
                TextMeshProUGUI statusText = UI.Label(button.transform, status, 16f, status.Contains("play") ? UI.Txt : UI.Mix(0.55f), TextAlignmentOptions.MidlineRight);
                if (teams && plays.Contains(id))
                {
                    statusText.color = DuelSession.TeamColor(duel.TeamPick(id));
                }
                UI.Fill(statusText.rectTransform);
                statusText.margin = new Vector4(0f, 0f, 16f, 0f);
            }
            int rows = (twoColumns ? Mathf.Min(4, clients.Count) : clients.Count);
            ui.Y = y + (float)rows * RowStep;
        }
    }
}
