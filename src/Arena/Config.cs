// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using BepInEx.Configuration;
using Strafth.AimTrainer;
using UnityEngine;

namespace Strafth
{
    // Settings for the arena, the trainer and duels. The section and key names are what's saved in the
    // config file, so they stay the same when things move around.
    internal static class Cfg
    {
        public static ConfigEntry<KeyboardShortcut> RestartKey;
        public static ConfigEntry<ScenarioId> Scenario;
        public static ConfigEntry<bool> InstagibBounce;
        public static ConfigEntry<bool> Outlines,Viewmodel,Trails,Hitmarker,BloodSparks,StatsHud,PbBar;
        // seconds of countdown before a trainer run, 0 to 3 (0: none)
        public static ConfigEntry<int> Countdown;
        public static ConfigEntry<bool> CountdownHundredths;
        public static ConfigEntry<float> Volume,GunVolume;
        public static ConfigEntry<string> BotSuit,BotHat,Sky,HitSound,HeadSound,KillSound,Event,InstagibMap,SmashMap;
        // smash: the key for each of the four guns
        public static ConfigEntry<KeyboardShortcut>[] SmashKeys;
        public static ConfigEntry<int> InstagibMinutes,InstagibFrags,DuelRounds;
        public static ConfigEntry<bool> SmashTeams;
        // finished trainer runs go on the strafth.com leaderboard
        public static ConfigEntry<bool> ShareScores;
        // the menu and hud colors: the text and the background, as hex
        public static ConfigEntry<string> MenuColor, MenuBackground, HudColor, HudBackground, PbOnPace, PbBehind;
        public static Surface Floor,Wall;

        public static void Bind(ConfigFile c)
        {
            RestartKey = c.Bind("Keys", "Restart", new KeyboardShortcut(KeyCode.F8), "Starts the selected scenario again.");
            Outlines = c.Bind("Settings", "Outlines", defaultValue: true, "Red outline on targets.");
            Viewmodel = c.Bind("Settings", "Viewmodel", defaultValue: true, "Show your gun in the arena. The Smith and M2000 always show.");
            Trails = c.Bind("Settings", "Bullet trails", defaultValue: true, "Show your bullet trails in the arena, faded. Other players' trails always show.");
            Countdown = c.Bind("Settings", "Countdown", 3, new ConfigDescription("Seconds of countdown before a run starts, 1 to 3, or 0 to start right away.", new AcceptableValueRange<int>(0, 3)));
            CountdownHundredths = c.Bind("Settings", "Detailed countdown", defaultValue: false, "Show the countdown with hundredths (\"2.47\") instead of whole seconds, in the aim trainer and the route trainer.");
            ConfigEntry<bool> configEntry = c.Bind("Settings", "Skip countdown", defaultValue: false, "Replaced by Countdown, leave it.");
            if (configEntry.Value)
            {
                Countdown.Value = 0;
                configEntry.Value = false;
            }
            StatsHud = c.Bind("Settings", "Stats hud", defaultValue: true, "Time, score and accuracy at the top while you play.");
            PbBar = c.Bind("Settings", "Pb bar", defaultValue: true, "A bar under the stats that fills up to your best score on the scenario while you play.");
            Hitmarker = c.Bind("Settings", "Hitmarker", defaultValue: true, "Show the hitmarker when you hit.");
            BloodSparks = c.Bind("Settings", "Blood sparks", defaultValue: true, "Small sparks on body and head hits. Off means no blood at all.");
            Volume = c.Bind("Audio", "Hit volume", 1f, new ConfigDescription("Volume of the hit and kill sounds.", new AcceptableValueRange<float>(0f, 1f)));
            AnnouncerVolume = c.Bind("Audio", "Announcer level", 1f, new ConfigDescription("Volume of the announcer, the voice that calls out the big moments in multiplayer. 0 turns it off.", new AcceptableValueRange<float>(0f, 1f)));
            WelcomeVoice = c.Bind("Audio", "Welcome voice", defaultValue: true, "Says welcome to STRAFTH the first time you open the menu after starting the game. Plays at the announcer volume.");
            FirstOn = c.Bind("Leaderboard", "First place on", "", "Scenarios you hold first place on, kept by STRAFTH so \"new record!\" only plays when you take it. Leave it.");
            GunVolume = c.Bind("Audio", "Gun volume", 1f, new ConfigDescription("Volume of the guns in the arena, yours and the other players'.", new AcceptableValueRange<float>(0f, 1f)));
            PadColor = c.Bind("Settings", "Jump pad color", "B5F7B7", "Hex color of the jump pads in the multiplayer arenas.");
            ShareScores = c.Bind("Settings", "Share scores", defaultValue: true, "Post your finished aim trainer runs to the leaderboard on strafth.com, under your Steam name.");
            MenuColor = c.Bind("Settings", "Menu color", Theme.DefaultText, "The text color of the STRAFTH menu, as hex. Easier to pick in the menu.");
            MenuBackground = c.Bind("Settings", "Menu background", Theme.DefaultBack, "The background color of the STRAFTH menu, as hex. Easier to pick in the menu.");
            HudColor = c.Bind("Settings", "Hud color", "", "The text color of the STRAFTH hud, as hex. Empty: the same as the menu. Easier to pick in the menu.");
            HudBackground = c.Bind("Settings", "Hud background", "", "The background color of the STRAFTH hud, as hex. Empty: the same as the menu. Easier to pick in the menu.");
            PbOnPace = c.Bind("Settings", "Pb bar on pace", Theme.DefaultOnPace, "The pb bar's color while you're on pace for your best score, as hex. Easier to pick in the menu.");
            PbBehind = c.Bind("Settings", "Pb bar behind", Theme.DefaultBehind, "The pb bar's color while you're behind your best score, as hex. Easier to pick in the menu.");
            Theme.Apply();
            Scenario = c.Bind("Settings", "Last scenario", ScenarioId.GroundClicking, "The scenario the restart key runs.");
            Floor = new Surface(c, "Floor", "Grid Dark");
            Wall = new Surface(c, "Wall", "Grid Light");
            BotSuit = c.Bind("Bots", "Outfit", "default", "default, random or an outfit name. Easier to pick in the menu.");
            BotHat = c.Bind("Bots", "Hat", "default", "default, random or a hat name. Easier to pick in the menu.");
            Sky = c.Bind("Arena", "Sky", "clear day", "Pick it in the menu.");
            if (Sky.Value == "map default" || Sky.Value == "void")
            {
                Sky.Value = ((Sky.Value == "void") ? "blackout" : "clear day");
            }
            HitSound = c.Bind("Audio", "Hit sound", "default", "default (the game's own), wood knock, soft tap, rim, thud, click, pop, tink, thock or keycap.");
            HeadSound = c.Bind("Audio", "Head hit sound", "default", "default (the game's own), hollow block, bamboo, tom, rimshot, low bell, ding, chime, crack or marble.");
            KillSound = c.Bind("Audio", "Kill sound", "default", "default (the game's own), soft tom, deep kick, double clack, bass drop, brush, rise, punch, bell or vice.");
            ConfigEntry<bool> configEntry2 = c.Bind("Audio", "Game sounds by default", defaultValue: false, "Set once by STRAFTH, leave it.");
            if (!configEntry2.Value)
            {
                if (HitSound.Value == "wood knock")
                {
                    HitSound.Value = "default";
                }
                if (HeadSound.Value == "hollow block")
                {
                    HeadSound.Value = "default";
                }
                if (KillSound.Value == "soft tom")
                {
                    KillSound.Value = "default";
                }
                configEntry2.Value = true;
            }
            Event = c.Bind("Multiplayer", "Vamp 1v1 events", "random", "random, or one event for the whole match. Easier to pick in the menu.");
            InstagibMap = c.Bind("Multiplayer", "Instagib map", "crossfire", "crossfire, citadel, quarry, atrium, bastion or canyon. Easier to pick in the menu.");
            SmashMap = c.Bind("Multiplayer", "Smash map", "apex", "apex, foundry, spire, skyline, strata, orbit, cascade, scaffold, bastion, drift, clockwork or galleon. Easier to pick in the menu.");
            InstagibBounce = c.Bind("Multiplayer", "Instagib bounce", defaultValue: false, "Instagib's mode: off is normal, on is bounce (right click fires a rocket that only launches you).");
            InstagibMinutes = c.Bind("Multiplayer", "Instagib time limit", 10, new ConfigDescription("Minutes, 5 to 30, or 0 for no time limit.", new AcceptableValueRange<int>(0, 30)));
            HitNumbers = c.Bind("Smash", "Knockback numbers", defaultValue: true, "Show how hard your hits launch, as numbers coming off the players you hit.");
            SmashDetailed = c.Bind("Smash", "Detailed scoreboard", defaultValue: false, "The smash scoreboard with hits, accuracy, percent dealt and knockouts per gun. Off: the simple one, lives, percent, knockouts and damage.");
            SmashTeams = c.Bind("Multiplayer", "Smash teams", defaultValue: false, "Smash in teams (the host picks them in the menu) instead of free for all.");
            DuelRounds = c.Bind("Multiplayer", "Vamp 1v1 first to", 10, new ConfigDescription("Rounds to win, 10 to 30.", new AcceptableValueRange<int>(10, 30)));
            LgRounds = c.Bind("Multiplayer", "Vamp LG 1v1 rounds to win", 5, new ConfigDescription("Rounds to win, 5 to 20.", new AcceptableValueRange<int>(5, 20)));
            InstagibFrags = c.Bind("Multiplayer", "Instagib frag limit", 30, new ConfigDescription("Kills to win, 20 to 50.", new AcceptableValueRange<int>(20, 50)));
            string[] smashGuns = new string[4] { "kusma", "smith", "shotgun", "rocket launcher" };
            SmashKeys = new ConfigEntry<KeyboardShortcut>[smashGuns.Length];
            for (int i = 0; i < smashGuns.Length; i++)
            {
                SmashKeys[i] = c.Bind("Smash keys", "Slot " + (i + 1) + " " + smashGuns[i], new KeyboardShortcut((KeyCode)(49 + i)), "Takes out the " + smashGuns[i] + " in smash.");
            }
            GunGameKeys = new ConfigEntry<KeyboardShortcut>[2]
            {
                c.Bind("Gun game keys", "Main weapon", new KeyboardShortcut(KeyCode.Alpha1), "Takes out your gun in gun game (with melee demotion on)."),
                c.Bind("Gun game keys", "Melee", new KeyboardShortcut(KeyCode.Alpha2), "Takes out your stylus in gun game (with melee demotion on).")
            };
            GunGameDemotion = c.Bind("Multiplayer", "Gun game melee demotion", defaultValue: false, "Gun game: everyone also carries a stylus, and a kill with it sends the one you killed back a gun.");
            GunGameGuns = c.Bind("Multiplayer", "Gun game guns", "classic", "The weapon set: classic, sharpshooter, spray and pray, heavy or comp. Easier to pick in the menu.");
            GunGameMap = c.Bind("Multiplayer", "Gun game map", "nuketown", "Easier to pick in the menu.");
        }


        public static ConfigEntry<float> AnnouncerVolume;
        public static ConfigEntry<bool> WelcomeVoice;
        public static ConfigEntry<string> FirstOn;


        public static ConfigEntry<string> PadColor;


        public static ConfigEntry<int> LgRounds;


        public static ConfigEntry<bool> HitNumbers;


        public static ConfigEntry<bool> SmashDetailed;


        public static int CountdownSeconds => Mathf.Clamp(Countdown.Value, 0, 3);


        public static ConfigEntry<KeyboardShortcut>[] GunGameKeys;


        public static ConfigEntry<bool> GunGameDemotion;


        public static ConfigEntry<string> GunGameGuns;


        public static ConfigEntry<string> GunGameMap;
    }

    // The look of the floor or the walls.
    internal sealed class Surface
    {
        public readonly string Fallback;
        public readonly ConfigEntry<string> Texture,Color;
        public readonly ConfigEntry<float> Scale,Brightness,Saturation;

        public Surface(ConfigFile c, string name, string fallback)
        {
            Fallback = fallback;
            string sec = "Arena " + name.ToLowerInvariant();
            Texture = c.Bind(sec, "Texture", fallback, "Pick it in the menu.");
            Color = c.Bind(sec, "Color", "FFFFFF", "Hex color the texture is multiplied by.");
            Scale = c.Bind(sec, "Scale", 4f, new ConfigDescription("Meters per texture repeat.", new AcceptableValueRange<float>(1f, 16f)));
            Brightness = c.Bind(sec, "Brightness", 1f, new ConfigDescription("", new AcceptableValueRange<float>(0.3f, 1.6f)));
            Saturation = c.Bind(sec, "Saturation", 1f, new ConfigDescription("", new AcceptableValueRange<float>(0f, 2f)));
        }

        public UnityEngine.Color Tint
        {
            get
            {
                UnityEngine.Color col;
                return ColorUtility.TryParseHtmlString("#" + Color.Value, out col) ? col : UnityEngine.Color.white;
            }
            set { Color.Value = ColorUtility.ToHtmlStringRGB(value); }
        }

        public void Reset()
        {
            Texture.Value = Fallback;
            Color.Value = "FFFFFF";
            Scale.Value = 4f;
            Brightness.Value = 1f;
            Saturation.Value = 1f;
        }
    }
}
