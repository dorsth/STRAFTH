// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using Strafth.AimTrainer;
using Strafth.Duels;
using UnityEngine;

namespace Strafth
{
    // The arena part of STRAFTH: the aim trainer and multiplayer (duels), plus the visuals and
    // audio tabs they share.
    internal sealed class ArenaFeature : Feature
    {
        public static MenuTab PlayTab,VisualsTab,AudioTab;

        public override string Name { get { return "arena"; } }

        public override void Init(ConfigFile config, GameObject host)
        {
            PlayTab = new MenuTab("play", () => new PlayPage(), 10);
            VisualsTab = new MenuTab("visuals", () => new VisualsPage(), 30);
            AudioTab = new MenuTab("audio", () => new AudioPage(), 40);
            Cfg.Bind(config);
            Records.Load(StatsPath());
            Trained.TakeOld(Path.Combine(Paths.ConfigPath, Plugin.Guid + ".aimtrainer.time.txt"));
            Looks.Init();
            ArenaPatches.Apply();
            TrainerPatches.Apply();
            Routes.RouteTrainer.PatchCountdown();
            Patcher.Done();
            host.AddComponent<Announcer>();
            host.AddComponent<Trainer>();
            host.AddComponent<DuelSession>();
            Routes.RouteTrainer.BindConfig(config);
            host.AddComponent<Routes.RouteTrainer>();
        }

        private static string StatsPath()
        {
            return Path.Combine(Paths.ConfigPath, Plugin.Guid + ".aimtrainer.stats.txt");
        }

        public override IEnumerable<MenuTab> Tabs()
        {
            yield return PlayTab;
            yield return VisualsTab;
            yield return AudioTab;
        }

        // what each leave or end button does, on hover
        public const string LeaveTrainerTip = "leave the aim trainer and go back to the STRAFTH box";
        public const string EndMatchTip = "end the match for everyone, all players go back to the STRAFTH box";
        public const string LeaveMatchTip = "leave the match and go back to the STRAFTH box, the others keep playing";
        public const string LeaveLobbyTip = "leave the lobby and go back to the main menu, like the game's leave match button";

        public override IEnumerable<MenuAction> Actions()
        {
            var t = Trainer.I;
            if (t != null && t.InArena) yield return new MenuAction("leave", () => { t.LeaveArena(true); Shell.I.Rebuild(); }, tip: LeaveTrainerTip);
            var d = DuelSession.I;
            if (DuelSession.Active) yield return new MenuAction(d.IsHost ? "end" : "leave", () => { d.LeaveSelf(); Shell.I.Rebuild(); }, tip: d.IsHost ? EndMatchTip : LeaveMatchTip);
            // in the box: leave the match, like the game's own button
            else if ((t == null || !t.InArena) && HomeBox.InBox) yield return new MenuAction("leave", () => { Shell.I.Close(false); HomeBox.Leave(); }, tip: LeaveLobbyTip);
        }

        // Settings that belong to a mode live on that mode's page; here is only what the trainer has.
        public override IEnumerable<SettingsLink> Settings()
        {
            yield return new SettingsLink("aim trainer", "stats hud, pb bar, countdown", () => new TrainerSettingsPage());
            yield return new SettingsLink("route trainer", "timer, key presses, speed, countdown", () => new Routes.RouteSettingsPage());
            yield return new SettingsLink("multiplayer", "smash and gun game keys, smash hud", () => new SmashKeysPage());
        }

        public override void OnMenuOpened() { if (Trainer.I != null) Trainer.I.OnMenuOpened(); }
        public override void OnMenuClosed(bool byUser) { if (Trainer.I != null) Trainer.I.OnMenuClosed(byUser); }

        public static string Fmt(float v) { return Mathf.RoundToInt(v).ToString(CultureInfo.InvariantCulture); }

        // The next or previous entry in a list, wrapping around.
        public static string Step(List<string> list, string current, int step)
        {
            if (list.Count == 0) return current;
            int i = list.IndexOf(current);
            if (i < 0) i = 0;
            i = ((i + step) % list.Count + list.Count) % list.Count;
            return list[i];
        }


        public override MenuPage OpenOn()
        {
            // what you're doing: the scenario you're running, or the mode you're playing
            Trainer i = Trainer.I;
            if (i != null && i.Current.HasValue) return TrainerPages.ScenarioPageFor(i.Current.Value);
            if (DuelSession.Active && DuelSession.I != null)
            {
                var play = new PlayPage { Tab = PlayTab };
                var multi = new MultiplayerPage { Tab = PlayTab, Parent = play };
                return new Duels.DuelPage(DuelSession.I.Mode) { Tab = PlayTab, Parent = multi };
            }
            return null;
        }
    }

    // ---------------------------------------------------------- play

    internal sealed class PlayPage : MenuPage
    {
        public override string[] Path { get { return new[] { "play" }; } }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            ui.Link("aim trainer", Scenarios.All.Length + " scenarios", () => Child(new SinglePlayerPage()));
            ui.Link("route trainer", "spawn to a weapon on the tournament maps", () => Child(new Routes.RoutesPage()));
            ui.Link("multiplayer", DuelSession.Active ? "playing " + DuelSession.I.Mode.Name : ModeDef.All.Length + " modes", () => Child(new MultiplayerPage()));
        }
    }

    internal sealed class MultiplayerPage : MenuPage
    {
        public override string[] Path { get { return new[] { "play", "multiplayer" }; } }
        // the search lists the modes itself
        public override bool InSearch { get { return false; } }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            foreach (var m in ModeDef.All)
            {
                var def = m;
                bool on = DuelSession.Active && (DuelSession.I.Mode == def || (def == InstagibMaps.Def && DuelSession.I.Mode == InstagibMaps.BounceDef));
                string info = def.Spectators ? "1v1, others spectate" : "up to " + def.MaxPlayers + " players";
                if (def.PickMap) info += ", " + def.Stages.Length + " maps";
                ui.Link(def.Name, on ? "playing" : info, () => Child(new DuelPage(def)), on);
            }
        }
    }

    // ---------------------------------------------------------- visuals

    internal sealed class VisualsPage : MenuPage
    {
        public override string[] Path { get { return new[] { "visuals" }; } }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            // what the maps look like
            ui.Header("aim trainer arena");
            ui.Link("floor", Cfg.Floor.Texture.Value.ToLowerInvariant(), () => Child(new SurfacePage(Cfg.Floor, "floor")));
            ui.Link("walls", Cfg.Wall.Texture.Value.ToLowerInvariant(), () => Child(new SurfacePage(Cfg.Wall, "walls")));
            ui.Link("sky", Cfg.Sky.Value, () => Child(new SkyPage()));
            ui.HexColor("jump pads", Dressing.PadTint, delegate(Color c)
            {
                Dressing.PadTint = c;
            });
            // the players you shoot at
            ui.Header("players");
            // the aim trainer's bots only: real players in multiplayer keep their own outfit and hat
            ui.Link("bot look", Trainer.Pretty(Cfg.BotSuit.Value) + ", " + Trainer.Pretty(Cfg.BotHat.Value), () => Child(new BotsPage()));
            ui.Toggle("outlines", "red outline on players you shoot", Cfg.Outlines.Value, delegate(bool v)
            {
                Cfg.Outlines.Value = v;
                if (Trainer.I != null)
                {
                    Trainer.I.RefreshOutlines();
                }
            });
            ui.Toggle("blood sparks", "sparks on hits. off: no blood", Cfg.BloodSparks.Value, delegate(bool v)
            {
                Cfg.BloodSparks.Value = v;
                Retune();
            });
            // your own gun and shots
            ui.Header("your gun");
            ui.Toggle("viewmodel", "show your gun and arms. some guns always show", Cfg.Viewmodel.Value, delegate(bool v)
            {
                Cfg.Viewmodel.Value = v;
                if (Trainer.I != null)
                {
                    Trainer.I.ApplyViewmodelSetting(Game.LocalPlayer);
                }
                if (DuelSession.I != null)
                {
                    DuelSession.I.ApplyViewmodelSetting();
                }
                Retune();
            });
            ui.Toggle("bullet trails", "your own trails, faded", Cfg.Trails.Value, delegate(bool v)
            {
                Cfg.Trails.Value = v;
                Retune();
            });
            ui.Toggle("hitmarker", "a mark on your crosshair when you hit", Cfg.Hitmarker.Value, delegate(bool v)
            {
                Cfg.Hitmarker.Value = v;
                Retune();
            });
            ui.Header("menu and hud");
            ui.Link("colors", Theme.IsDefault ? "default" : "custom", () => Child(new MenuColorPage()));
        }

        internal static void Retune()
        {
            if (Trainer.I != null) Trainer.I.RetuneWeapons();
            if (DuelSession.I != null) DuelSession.I.RetuneWeapons();
        }
    }

    // visuals / menu and hud: the color of the STRAFTH menu and hud
    internal sealed class MenuColorPage : MenuPage
    {
        public override string[] Path { get { return new[] { "visuals", "menu and hud colors" }; } }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            ui.Header("menu");
            ui.ColorPicker("text", Theme.Text, c =>
            {
                Cfg.MenuColor.Value = Theme.Hex(c);
                Theme.Apply();
                Shell.I.RebuildWhenReleased();
            });
            ui.ColorPicker("background", Theme.Back, c =>
            {
                Cfg.MenuBackground.Value = Theme.Hex(c);
                Theme.Apply();
                Shell.I.RebuildWhenReleased();
            });
            // the hud's own pair; the huds that are up take a change right away
            ui.Header("hud");
            ui.ColorPicker("text", Theme.HudText, c =>
            {
                Cfg.HudColor.Value = Theme.Hex(c);
                UI.HudVersion++;
            }, "hud text");
            ui.ColorPicker("background", Theme.HudBack, c =>
            {
                Cfg.HudBackground.Value = Theme.Hex(c);
                UI.HudVersion++;
            }, "hud background");
            // the pb bar's two colors: on pace for your best, and behind it
            ui.Header("pb bar");
            ui.ColorPicker("on pace", Theme.OnPace, c =>
            {
                Cfg.PbOnPace.Value = Theme.Hex(c);
                UI.HudVersion++;
            }, "pb bar on pace");
            ui.ColorPicker("behind", Theme.Behind, c =>
            {
                Cfg.PbBehind.Value = Theme.Hex(c);
                UI.HudVersion++;
            }, "pb bar behind");
            ui.Unlisted = true;
            ui.Row("reset", "default colors", () => { Theme.Reset(); ui.Rebuild(); });
        }
    }

    internal sealed class SurfacePage : MenuPage
    {
        private readonly Surface sf;
        private readonly string name;
        public SurfacePage(Surface sf, string name) { this.sf = sf; this.name = name; }
        public override string[] Path { get { return new[] { "visuals", name }; } }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            var names = new List<string>();
            foreach (var e in Looks.List) names.Add(e.Name);
            ui.Pick("texture", sf.Texture.Value, st => { sf.Texture.Value = ArenaFeature.Step(names, sf.Texture.Value, st); Arena.LookChanged(); ui.Rebuild(); });
            ui.ColorPicker("color", sf.Tint, c => { sf.Tint = c; Arena.LookChanged(); });
            ui.Slider("scale", 1f, 16f, sf.Scale.Value, x => x.ToString("0.#", CultureInfo.InvariantCulture) + "m", x => { sf.Scale.Value = x; Arena.LookChanged(); });
            ui.Slider("brightness", 0.3f, 1.6f, sf.Brightness.Value, PageUI.Pct, x => { sf.Brightness.Value = x; Arena.LookChanged(); });
            ui.Slider("saturation", 0f, 2f, sf.Saturation.Value, PageUI.Pct, x => { sf.Saturation.Value = x; Arena.LookChanged(); });
            ui.Unlisted = true;
            ui.Row("reset", "default look", () => { sf.Reset(); Arena.LookChanged(); ui.Rebuild(); });
        }
    }

    internal sealed class BotsPage : MenuPage
    {
        public override string[] Path { get { return new[] { "visuals", "bot look" }; } }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            ui.Pick("outfit", Trainer.Pretty(Cfg.BotSuit.Value), st => { Cfg.BotSuit.Value = ArenaFeature.Step(Trainer.SuitNames(), Cfg.BotSuit.Value, st); ui.Rebuild(); });
            ui.Pick("hat", Trainer.Pretty(Cfg.BotHat.Value), st => { Cfg.BotHat.Value = ArenaFeature.Step(Trainer.HatNames(), Cfg.BotHat.Value, st); ui.Rebuild(); });
        }
    }

    internal sealed class SkyPage : MenuPage
    {
        public override string[] Path { get { return new[] { "visuals", "sky" }; } }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            // the skies are choices, not settings: the search finds this page, not each sky
            ui.Unlisted = true;
            foreach (var n in Skies.Names())
            {
                string name = n;
                bool sel = name == Cfg.Sky.Value;
                ui.Row(name, null, () =>
                {
                    Cfg.Sky.Value = name;
                    Arena.SkyChanged();
                    ui.Rebuild();
                }, sel);
            }
        }
    }

    // ---------------------------------------------------------- audio

    internal sealed class AudioPage : MenuPage
    {
        public override string[] Path { get { return new[] { "audio" }; } }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            ui.Header("sounds");
            ui.Pick("hit", Cfg.HitSound.Value, delegate(int st)
            {
                Cfg.HitSound.Value = ArenaFeature.Step(new List<string>(Sounds.HitNames), Cfg.HitSound.Value, st);
                Sounds.Preview(0);
                ui.Rebuild();
            });
            ui.Pick("headshot", Cfg.HeadSound.Value, delegate(int st)
            {
                Cfg.HeadSound.Value = ArenaFeature.Step(new List<string>(Sounds.HeadNames), Cfg.HeadSound.Value, st);
                Sounds.Preview(1);
                ui.Rebuild();
            });
            ui.Pick("kill", Cfg.KillSound.Value, delegate(int st)
            {
                Cfg.KillSound.Value = ArenaFeature.Step(new List<string>(Sounds.KillNames), Cfg.KillSound.Value, st);
                Sounds.Preview(2);
                ui.Rebuild();
            });
            ui.Header("volume");
            ui.Slider("hit sounds", 0f, 1f, Cfg.Volume.Value, PageUI.Pct, delegate(float x)
            {
                Cfg.Volume.Value = x;
            });
            ui.Slider("guns", 0f, 1f, Cfg.GunVolume.Value, PageUI.Pct, delegate(float x)
            {
                Cfg.GunVolume.Value = x;
                VisualsPage.Retune();
            });
            ui.Slider("announcer", 0f, 1f, Cfg.AnnouncerVolume.Value, PageUI.Pct, delegate(float x)
            {
                Cfg.AnnouncerVolume.Value = x;
                Announcer.Preview();
            });
            ui.Toggle("welcome voice", null, Cfg.WelcomeVoice.Value, v => Cfg.WelcomeVoice.Value = v);
        }
    }

    // ---------------------------------------------------------- settings

    internal sealed class TrainerSettingsPage : MenuPage
    {
        public override string[] Path { get { return new[] { "settings", "aim trainer" }; } }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            ui.Header("hud");
            ui.Toggle("stats hud", "time, score and accuracy while you play", Cfg.StatsHud.Value, v => Cfg.StatsHud.Value = v);
            ui.Toggle("pb bar", "fills up to your best score while you play", Cfg.PbBar.Value, v => Cfg.PbBar.Value = v);
            ui.Header("runs");
            int secs = Cfg.CountdownSeconds;
            ui.Pick("countdown", secs switch { 1 => "1 second", 0 => "off", _ => secs + " seconds" }, st =>
            {
                // 3, 2, 1, off and round again
                Cfg.Countdown.Value = (Cfg.CountdownSeconds + st + 4) % 4;
                ui.Rebuild();
            });
            ui.Toggle("detailed countdown", "the countdown as \"2.47\" instead of whole seconds, here and in the route trainer", Cfg.CountdownHundredths.Value, v => Cfg.CountdownHundredths.Value = v);
        }
    }

    // settings / multiplayer: smash's keys and hud, gun game's keys
    internal sealed class SmashKeysPage : MenuPage
    {
        public override string[] Path { get { return new[] { "settings", "multiplayer" }; } }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            ui.Header("smash: weapon keys");
            string[] guns = new string[4] { "kusma", "smith", "shotgun", "rocket launcher" };
            for (int i = 0; i < Cfg.SmashKeys.Length && i < guns.Length; i++)
            {
                ui.Key(guns[i], "takes out the " + guns[i], Cfg.SmashKeys[i]);
            }
            ui.Header("smash: hud");
            ui.Toggle("knockback numbers", "how hard each hit launches", Cfg.HitNumbers.Value, delegate(bool v)
            {
                Cfg.HitNumbers.Value = v;
            });
            ui.Toggle("detailed scoreboard", "stats for every gun", Cfg.SmashDetailed.Value, delegate(bool v)
            {
                Cfg.SmashDetailed.Value = v;
            });
            ui.Header("gun game: keys with melee demotion on");
            ui.Key("main weapon", "takes out your gun", Cfg.GunGameKeys[0]);
            ui.Key("melee", "takes out your stylus", Cfg.GunGameKeys[1]);
        }
    }
}
