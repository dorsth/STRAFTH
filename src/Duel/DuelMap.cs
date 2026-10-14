// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using Strafth.AimTrainer;
using UnityEngine;

namespace Strafth.Duels
{
    internal enum DuelMode { Vamp, Instagib, Vamp1v1, Smash, InstagibBounce, VampLg1v1, GunGame }

    // A jump pad: standing on it launches you. Center is the middle of its top, launch is the speed you get.
    internal sealed class Pad
    {
        public Vector3 Center,Launch;
        public Vector2 Half = new Vector2(1.5f, 1.5f);
    }

    // One arena and the gun played in it. Most modes have one or a few to pick from, vamp 1v1 has an event per round.
    internal sealed class Stage
    {
        public string Name;
        // how big it is (small, medium or large), shown next to the name
        public string Rec;
        public GunKind Gun;
        // half the size of the space the arena needs, to find an empty spot for it above the map
        public Vector3 Half;
        // where players start and respawn (local coordinates); the first ones are where a game starts
        public Vector3[] Spawns;
        public Action<Arena> Build;
        // no walls, just platforms over the void: falling off is a death
        public bool Open;
        // below this you're out (open arenas), and for smash the sides and the top of the blast zone
        public float KillY = -12f,BlastSide = 999f,BlastTop = 999f;
        public Pad[] Pads;
        // spots around each spawn, one picked by the host for every spawn so nobody spawns on the exact same line
        // twice (a small default set when there's none)
        public Vector3[] SpawnOffsets;

        public string Weapon { get { return Scenarios.WeaponName(Gun); } }
        // the guns stay exactly as the game has them (gun game hands out every kind of gun)
        public bool NoTune;
        // the gun always shows, whatever the viewmodel setting
        public bool ShowGun;
        // trainer tuning on the gun: no reloads, spread, recoil or kick
        public bool Tuned { get { return !NoTune && !Scenarios.Vanilla(Gun); } }
        public bool ShowAlways { get { return ShowGun || Scenarios.AlwaysVisible(Gun); } }
        // "citadel (medium)"
        public string Label { get { return string.IsNullOrEmpty(Rec) ? Name : Name + " (" + Rec + ")"; } }


        public Mover[] Movers;
    }

    // A multiplayer mode: its rules and its arenas.
    internal sealed class ModeDef
    {
        public DuelMode Id;
        public string Name,Desc;
        public string[] Tags;
        // every hit kills
        public bool OneShot;
        // part of the damage you deal that heals you
        public float Vamp;
        public int MaxPlayers = Lobby.MaxPlayers;
        // seconds, 0 for no time limit
        public float TimeLimit;
        // kills to win, 0 for no limit
        public int KillLimit;
        // every kill ends the round, everyone goes back to their spawn on the next event
        public bool Rounds;
        // smash: knockback percent instead of health, lives instead of kills
        public bool Smash;
        // gun game: every kill moves you on to the next gun of the ladder (GunGame), a kill with the last one wins
        public bool GunGame;
        // the game's own health (100) instead of the duels' 200
        public bool NormalHealth;
        public int Lives;
        public Stage[] Stages;
        // the setting that remembers the picked map, for modes with more than one
        public Func<ConfigEntry<string>> MapSetting;

        public bool PickMap { get { return !Rounds && Stages.Length > 1 && MapSetting != null; } }
        public bool Spectators { get { return MaxPlayers == 2; } }

        // room for the biggest of its arenas, so every event fits the same spot
        public Vector3 Space
        {
            get
            {
                Vector3 s = Vector3.zero;
                foreach (var st in Stages) s = Vector3.Max(s, st.Half);
                return s;
            }
        }

        // The map picked in the menu.
        public int PickedStage()
        {
            if (!PickMap) return 0;
            string want = MapSetting().Value;
            for (int i = 0; i < Stages.Length; i++) if (string.Equals(Stages[i].Name, want, StringComparison.OrdinalIgnoreCase)) return i;
            return 0;
        }

        // Built on first use: a plain static array here would be filled in while the maps are still setting
        // themselves up, and come out with an empty slot.
        private static ModeDef[] all;
        public static ModeDef[] All
        {
            get
            {
                object obj = all;
                if (obj == null)
                {
                    obj = new ModeDef[7]
                    {
                        VampMap.Def,
                        Vamp1v1Maps.Def,
                        VampLgMaps.Def,
                        InstagibMaps.Def,
                        InstagibMaps.BounceDef,
                        SmashMaps.Def,
                        GunGameMaps.Def
                    };
                    all = (ModeDef[])obj;
                }
                return (ModeDef[])obj;
            }
        }

        public static ModeDef Get(DuelMode id)
        {
            foreach (var m in All) if (m.Id == id) return m;
            return All[0];
        }

        // Facing the middle of the room.
        public static float Yaw(Vector3 spawn) { return Mathf.Atan2(-spawn.x, -spawn.z) * Mathf.Rad2Deg; }


        public bool Bounce;


        public bool Beam;


        public bool Instagib
        {
            get
            {
                if (Id != DuelMode.Instagib)
                {
                    return Id == DuelMode.InstagibBounce;
                }
                return true;
            }
        }


        public ConfigEntry<int> RoundsSetting()
        {
            if (!Beam)
            {
                return Cfg.DuelRounds;
            }
            return Cfg.LgRounds;
        }
    }

    // Builders the maps share.
    internal static class Shapes
    {
        // A box and the same box turned around the middle, for the other side.
        public static void Pair(Arena a, Vector3 min, Vector3 max)
        {
            a.Box(min, max);
            a.Box(new Vector3(-max.x, min.y, -max.z), new Vector3(-min.x, max.y, -min.z));
        }

        public static void RampPair(Arena a, Vector3 from, Vector3 to, float width)
        {
            a.Ramp(from, to, width);
            a.Ramp(new Vector3(-from.x, from.y, -from.z), new Vector3(-to.x, to.y, -to.z), width);
        }

        // The same box in all four quarters (x and z mirrored).
        public static void Quad(Arena a, Vector3 min, Vector3 max)
        {
            foreach (float sx in new[] { 1f, -1f })
                foreach (float sz in new[] { 1f, -1f })
                    a.Box(new Vector3(sx > 0 ? min.x : -max.x, min.y, sz > 0 ? min.z : -max.z), new Vector3(sx > 0 ? max.x : -min.x, max.y, sz > 0 ? max.z : -min.z));
        }

        // A floating slab: its top at y, 2m thick, so it reads as solid from below too.
        public static void Slab(Arena a, float x0, float z0, float x1, float z1, float y, float thick = 2f)
        {
            a.Box(new Vector3(Mathf.Min(x0, x1), y - thick, Mathf.Min(z0, z1)), new Vector3(Mathf.Max(x0, x1), y, Mathf.Max(z0, z1)));
        }


        public static void Stairs(Arena a, Vector3 from, Vector3 to, float width)
        {
            Vector3 vector = new Vector3(to.x - from.x, 0f, to.z - from.z);
            float num = to.y - from.y;
            float magnitude = vector.magnitude;
            if (!(magnitude < 0.5f))
            {
                Vector3 vector2 = vector / magnitude;
                Vector3 vector3 = new Vector3(vector2.z, 0f, 0f - vector2.x);
                int num2 = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(num) / 0.3f));
                float num3 = magnitude / (float)num2;
                float num4 = num / (float)num2;
                for (int i = 0; i < num2; i++)
                {
                    float num5 = from.y + num4 * (float)(i + 1);
                    Vector3 vector4 = from + vector2 * (num3 * (float)i);
                    Vector3 vector5 = from + vector2 * (num3 * (float)(i + 1));
                    Vector3 vector6 = Vector3.Min(vector4 - vector3 * (width * 0.5f), vector5 + vector3 * (width * 0.5f));
                    Vector3 vector7 = Vector3.Max(vector4 - vector3 * (width * 0.5f), vector5 + vector3 * (width * 0.5f));
                    a.Box(new Vector3(vector6.x, num5 - 0.35f, vector6.z), new Vector3(vector7.x, num5, vector7.z));
                }
                a.HiddenRamp(from - vector2 * num3, new Vector3(to.x, to.y, to.z) - vector2 * num3, width);
            }
        }


        public static void SolidStairs(Arena a, Vector3 from, Vector3 to, float width)
        {
            Vector3 vector = new Vector3(to.x - from.x, 0f, to.z - from.z);
            float num = to.y - from.y;
            float magnitude = vector.magnitude;
            if (!(magnitude < 0.5f))
            {
                Vector3 vector2 = vector / magnitude;
                Vector3 vector3 = new Vector3(vector2.z, 0f, 0f - vector2.x);
                int num2 = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(num) / 0.3f));
                float num3 = magnitude / (float)num2;
                float num4 = num / (float)num2;
                for (int i = 0; i < num2; i++)
                {
                    float y = from.y + num4 * (float)(i + 1);
                    Vector3 vector4 = from + vector2 * (num3 * (float)i);
                    Vector3 vector5 = from + vector2 * (num3 * (float)(i + 1));
                    Vector3 vector6 = Vector3.Min(vector4 - vector3 * (width * 0.5f), vector5 + vector3 * (width * 0.5f));
                    Vector3 vector7 = Vector3.Max(vector4 - vector3 * (width * 0.5f), vector5 + vector3 * (width * 0.5f));
                    a.Box(new Vector3(vector6.x, from.y, vector6.z), new Vector3(vector7.x, y, vector7.z));
                }
                a.HiddenRamp(from - vector2 * num3, new Vector3(to.x, to.y, to.z) - vector2 * num3, width);
            }
        }
    }

    // Vamp playground, after Thunderstruck from the Quake LG vamp duels: raised ledges at both ends, a bridge across
    // the middle you can run under, ramps up to it from the sides, and four pillars for a bit of cover.
    internal static class VampMap
    {
        private const float HalfW = 22f,HalfL = 28f,WallH = 14f;
        private const float LedgeH = 2f,LedgeZ = 21f;
        private const float BridgeH = 3f,BridgeX = 9f,BridgeHalfD = 3f;

        public static readonly ModeDef Def = new ModeDef
        {
            Id = DuelMode.Vamp, Name = "vamp playground", Vamp = 1f,
            Desc = "free for all. your hits heal you, a kill heals you to full.",
            Tags = new[] { "tracking", "up to 8 players" },
            Stages = new[]
            {
                new Stage
                {
                    Name = "thunderstruck", Rec = "medium", Gun = GunKind.Yangtse,
                    Half = new Vector3(HalfW + 2f, WallH * 0.5f + 2f, HalfL + 2f),
                    Spawns = new[]
                    {
                        new Vector3(16f, LedgeH, 25f),
                        new Vector3(-16f, LedgeH, -25f),
                        new Vector3(-16f, LedgeH, 25f),
                        new Vector3(16f, LedgeH, -25f),
                        new Vector3(19.5f, 0f, 3f),
                        new Vector3(-19.5f, 0f, -3f),
                        new Vector3(5f, BridgeH, 0f),
                        new Vector3(-5f, BridgeH, 0f),
                    },
                    Build = Build,
                },
            },
        };

        private static void Build(Arena a)
        {
            a.Begin();
            a.Room(HalfW, HalfL, HalfL, WallH);

            // the ledges at both ends, with a ramp down the middle of each
            a.Box(new Vector3(-HalfW, 0f, LedgeZ), new Vector3(HalfW, LedgeH, HalfL));
            a.Box(new Vector3(-HalfW, 0f, -HalfL), new Vector3(HalfW, LedgeH, -LedgeZ));
            a.Ramp(new Vector3(0f, LedgeH, LedgeZ), new Vector3(0f, 0f, LedgeZ - 6f), 6f);
            a.Ramp(new Vector3(0f, LedgeH, -LedgeZ), new Vector3(0f, 0f, -LedgeZ + 6f), 6f);

            // the bridge, standing on two blocks so the middle stays open underneath
            a.Box(new Vector3(-BridgeX, BridgeH - 0.5f, -BridgeHalfD), new Vector3(BridgeX, BridgeH, BridgeHalfD));
            a.Box(new Vector3(6f, 0f, -1.5f), new Vector3(8.5f, BridgeH - 0.5f, 1.5f));
            a.Box(new Vector3(-8.5f, 0f, -1.5f), new Vector3(-6f, BridgeH - 0.5f, 1.5f));
            a.Ramp(new Vector3(BridgeX, BridgeH, 0f), new Vector3(BridgeX + 8f, 0f, 0f), 6f);
            a.Ramp(new Vector3(-BridgeX, BridgeH, 0f), new Vector3(-BridgeX - 8f, 0f, 0f), 6f);

            // pillars between the bridge and the ledges
            foreach (float x in new[] { -11f, 11f })
                foreach (float z in new[] { -10f, 10f })
                    a.Box(new Vector3(x - 1f, 0f, z - 1f), new Vector3(x + 1f, 5f, z + 1f));

            a.End();
        }
    }

    // Vamp 1v1: first to 10, every kill moves you both to the next event, after a 3, 2, 1. Islands at range with
    // nothing to hide behind (kusma, silenzzio, webley), a plain box, and close range rooms. Every layout looks the
    // same from both spawns (turned around), so neither side has the better one. Anyone else in the lobby with
    // STRAFTH watches.
    internal static class Vamp1v1Maps
    {
        // three spots per side on the islands: left and a bit back, the middle, right and a bit forward
        private static readonly Vector3[] IslandOffsets = { new Vector3(-3f, 0f, 1f), new Vector3(0f, 0f, -0.8f), new Vector3(3f, 0f, 0.4f) };

        public static readonly ModeDef Def = new ModeDef
        {
            Id = DuelMode.Vamp1v1, Name = "vamp 1v1", Vamp = 1f, MaxPlayers = 2, KillLimit = 10, Rounds = true,
            Desc = "first to the round limit. each kill ends the round, the next one starts on a new event. the host picks who plays.",
            Tags = new[] { "2 players", "spectators", "first to 10-30", "9 events" },
            Stages = new[]
            {
                new Stage
                {
                    Name = "kusma islands", Rec = "large", Gun = GunKind.Kusma, Half = new Vector3(12f, 10f, 26f), Open = true,
                    SpawnOffsets = IslandOffsets,
                    Spawns = new[] { new Vector3(0f, 0f, 18f), new Vector3(0f, 0f, -18f) },
                    Build = KusmaIslands,
                },
                new Stage
                {
                    Name = "silenzzio islands", Rec = "large", Gun = GunKind.Click, Half = new Vector3(11f, 10f, 22f), Open = true,
                    SpawnOffsets = IslandOffsets,
                    Spawns = new[] { new Vector3(0f, 0f, 14.5f), new Vector3(0f, 0f, -14.5f) },
                    Build = SilenzzioIslands,
                },
                new Stage
                {
                    Name = "yangtse pit", Rec = "small", Gun = GunKind.Yangtse, Half = new Vector3(9.5f, 6f, 9.5f),
                    Spawns = new[] { new Vector3(0f, 0f, 5.5f), new Vector3(0f, 0f, -5.5f) },
                    Build = YangtseBox,
                },
                new Stage
                {
                    Name = "yangtse rubble", Rec = "medium", Gun = GunKind.Yangtse, Half = new Vector3(13f, 7f, 13f),
                    Spawns = new[] { new Vector3(0f, 0f, 9.5f), new Vector3(0f, 0f, -9.5f) },
                    Build = SmgRubble,
                },
                new Stage
                {
                    Name = "silenzzio pillars", Rec = "medium", Gun = GunKind.Click, Half = new Vector3(12f, 7f, 14f),
                    Spawns = new[] { new Vector3(0f, 0f, 10f), new Vector3(0f, 0f, -10f) },
                    Build = SilenzzioPillars,
                },
                new Stage
                {
                    Name = "havoc courtyard", Rec = "small", Gun = GunKind.Havoc, Half = new Vector3(12f, 6f, 14f),
                    Spawns = new[] { new Vector3(0f, 0f, 10f), new Vector3(0f, 0f, -10f) },
                    Build = HavocCourtyard,
                },
                new Stage
                {
                    Name = "havoc bunker", Rec = "medium", Gun = GunKind.Havoc, Half = new Vector3(12.5f, 6f, 14.5f),
                    Spawns = new[] { new Vector3(0f, 0f, 10.5f), new Vector3(0f, 0f, -10.5f) },
                    Build = HavocBunker,
                },
                new Stage
                {
                    Name = "webley islands", Rec = "large", Gun = GunKind.Webley, Half = new Vector3(11f, 10f, 21f), Open = true,
                    SpawnOffsets = IslandOffsets,
                    Spawns = new[] { new Vector3(0f, 0f, 13.5f), new Vector3(0f, 0f, -13.5f) },
                    Build = WebleyIslands,
                },
                new Stage
                {
                    Name = "webley pillars", Rec = "medium", Gun = GunKind.Webley, Half = new Vector3(12f, 7f, 14f),
                    Spawns = new[] { new Vector3(0f, 0f, 10.5f), new Vector3(0f, 0f, -10.5f) },
                    Build = WebleyPillars,
                },
            },
        };

        // older names of renamed events, so a picked event carries over
        public static string Renamed(string name)
        {
            switch (name)
            {
                case "kusma towers": return "kusma islands";
                case "silenzzio ledges": return "silenzzio islands";
                default: return name;
            }
        }

        // Two flat islands 36m apart over the void. No cover: you stand and fight at range or fall.
        private static void KusmaIslands(Arena a)
        {
            a.Begin();
            Shapes.Slab(a, -8f, 14f, 8f, 22f, 0f);
            Shapes.Slab(a, -8f, -22f, 8f, -14f, 0f);
            a.End();
        }

        // The same at silenzzio range, 29m apart.
        private static void SilenzzioIslands(Arena a)
        {
            a.Begin();
            Shapes.Slab(a, -7f, 11f, 7f, 18f, 0f);
            Shapes.Slab(a, -7f, -18f, 7f, -11f, 0f);
            a.End();
        }

        // The same for the webley, 27m apart.
        private static void WebleyIslands(Arena a)
        {
            a.Begin();
            Shapes.Slab(a, -7f, 10f, 7f, 17f, 0f);
            Shapes.Slab(a, -7f, -17f, 7f, -10f, 0f);
            a.End();
        }

        // Just a box: the STRAFTH room, a bit bigger. Nothing in it.
        private static void YangtseBox(Arena a)
        {
            const float half = 7.5f, height = 7f;
            a.Begin();
            a.Room(half, half, half, height);
            a.Box(new Vector3(-half - 1f, height, -half - 1f), new Vector3(half + 1f, height + 1f, half + 1f));
            a.Roofed = true;
            a.End();
        }

        // A small room with bumps and slabs all over the floor, so nobody moves in a straight line for long.
        private static void SmgRubble(Arena a)
        {
            a.Begin();
            a.Room(11f, 11f, 11f, 10f);
            // a mound in the middle
            Mound(a, 0f, 0f, 3f, 1f, true);
            // and the others, each with its twin on the other side
            foreach (float s in new[] { 1f, -1f })
            {
                Mound(a, -6f * s, 4.5f * s, 2.5f, 0.8f, false);
                Mound(a, 6f * s, 4f * s, 2f, 1.2f, true);
            }
            // low slabs to step up on
            Shapes.Pair(a, new Vector3(1.5f, 0f, 5.5f), new Vector3(4.5f, 0.4f, 7.5f));
            Shapes.Pair(a, new Vector3(-9.5f, 0f, -1f), new Vector3(-7.5f, 0.6f, 1f));
            a.End();
        }

        // A block with a slope up to it on two sides, along x or along z.
        private static void Mound(Arena a, float cx, float cz, float w, float h, bool alongX)
        {
            float hw = w * 0.5f, len = h * 2.5f;
            a.Box(new Vector3(cx - hw, 0f, cz - hw), new Vector3(cx + hw, h, cz + hw));
            if (alongX)
            {
                a.Ramp(new Vector3(cx + hw, h, cz), new Vector3(cx + hw + len, 0f, cz), w);
                a.Ramp(new Vector3(cx - hw, h, cz), new Vector3(cx - hw - len, 0f, cz), w);
            }
            else
            {
                a.Ramp(new Vector3(cx, h, cz + hw), new Vector3(cx, 0f, cz + hw + len), w);
                a.Ramp(new Vector3(cx, h, cz - hw), new Vector3(cx, 0f, cz - hw - len), w);
            }
        }

        // Six tall pillars to fight around and a low wall in the middle.
        private static void SilenzzioPillars(Arena a)
        {
            a.Begin();
            a.Room(10f, 12f, 12f, 10f);
            foreach (float x in new[] { -5f, 0f, 5f })
                Shapes.Pair(a, new Vector3(x - 0.6f, 0f, 3.4f), new Vector3(x + 0.6f, 5f, 4.6f));
            a.Box(new Vector3(-2f, 0f, -0.4f), new Vector3(2f, 1f, 0.4f));
            a.End();
        }

        // A walled box with tall pillars, staggered so there's always one to peek from and one to
        // fall back behind, and a low block in the middle.
        private static void WebleyPillars(Arena a)
        {
            const float w = 10f, d = 12f, h = 6f;
            a.Begin();
            a.Room(w, d, d, h);
            foreach (float x in new[] { -6f, 0f, 6f })
                Shapes.Pair(a, new Vector3(x - 0.7f, 0f, 6f), new Vector3(x + 0.7f, h, 7.4f));
            foreach (float x in new[] { -3f, 3f })
                Shapes.Pair(a, new Vector3(x - 0.7f, 0f, 2.3f), new Vector3(x + 0.7f, h, 3.7f));
            Shapes.Pair(a, new Vector3(7.3f, 0f, -0.7f), new Vector3(8.7f, h, 0.7f));
            a.Box(new Vector3(-1.5f, 0f, -0.5f), new Vector3(1.5f, 1.1f, 0.5f));
            a.End();
        }

        // A small walled yard for shotgun duels: waist high walls and pillars to close the distance behind, a crate
        // in the middle. Nothing lets you hold an angle for long, you have to get close.
        private static void HavocCourtyard(Arena a)
        {
            a.Begin();
            a.Room(10f, 12f, 12f, 8f);
            Shapes.Pair(a, new Vector3(2.5f, 0f, 4f), new Vector3(6.5f, 1.2f, 4.8f));
            Shapes.Pair(a, new Vector3(-7.5f, 0f, 6.5f), new Vector3(-6f, 3.2f, 8f));
            Shapes.Pair(a, new Vector3(6.5f, 0f, -1.2f), new Vector3(8f, 3.2f, 1.2f));
            Shapes.Pair(a, new Vector3(-4f, 0f, 1f), new Vector3(-2.6f, 3.2f, 2.4f));
            a.Box(new Vector3(-1f, 0f, -1f), new Vector3(1f, 1.1f, 1f));
            a.End();
        }

        // A room cut in half by a wall with a wide opening in the middle and a pillar in it. A raised
        // corner with a ramp on each side, waist high walls and pillars to round. Every fight is around a corner.
        private static void HavocBunker(Arena a)
        {
            const float w = 11f, d = 13f, h = 6f;
            a.Begin();
            a.Room(w, d, d, h);
            // the dividing wall, open in the middle, with a pillar in the opening
            Shapes.Pair(a, new Vector3(-w, 0f, -0.4f), new Vector3(-5.5f, h, 0.4f));
            a.Box(new Vector3(-0.8f, 0f, -0.8f), new Vector3(0.8f, h, 0.8f));
            // raised corners with a ramp down toward the middle
            Shapes.Pair(a, new Vector3(6f, 0f, 8f), new Vector3(w, 1.5f, d));
            Shapes.RampPair(a, new Vector3(6f, 1.5f, 10.5f), new Vector3(2.5f, 0f, 10.5f), 2.5f);
            // waist high walls and pillars
            Shapes.Pair(a, new Vector3(-8f, 0f, 4.5f), new Vector3(-4f, 1.2f, 5.3f));
            Shapes.Pair(a, new Vector3(2f, 0f, -6f), new Vector3(2.8f, 1.2f, -2.5f));
            Shapes.Pair(a, new Vector3(7.5f, 0f, 3f), new Vector3(8.7f, h, 4.2f));
            Shapes.Pair(a, new Vector3(-3.5f, 0f, 7.5f), new Vector3(-2.3f, h, 8.7f));
            a.End();
        }
    }

    // Instagib: every hit kills. Four rooms to pick from in the menu: crossfire for a few players, citadel and quarry
    // for 3 to 4, bastion for 4 to 8. On the newer three every spawn is on the floor behind a wall of its own, so
    // nobody standing in the open can see it, and a respawn takes a random one of the few spawns furthest from
    // everyone that nobody can see (see DuelSession.FarSpawn).
    internal static class InstagibMaps
    {
        // the spawns first: static fields are set up in the order they're written, and Def uses these
        private static readonly Vector3[] CitadelSpawns = AlongWalls(31f, 31f, new float[5] { 20f, -8f, 4f, -24f, 26f }, new float[5] { -20f, 8f, -4f, 24f, -26f });
        private static readonly Vector3[] QuarrySpawns = Join(AlongWalls(33f, 99f, new float[0], new float[4] { -12f, 4f, 12f, -4f }), new Vector3[8]
        {
            new Vector3(-22f, 0f, 16.5f),
            new Vector3(22f, 0f, -16.5f),
            new Vector3(8f, 0f, 16.5f),
            new Vector3(-8f, 0f, -16.5f),
            new Vector3(22f, 0f, 16.5f),
            new Vector3(-22f, 0f, -16.5f),
            new Vector3(-8f, 0f, 16.5f),
            new Vector3(8f, 0f, -16.5f)
        });
        private static readonly Vector3[] BastionSpawns = AlongWalls(33f, 33f, new float[6] { 27f, -5f, 16f, -27f, 5f, -16f }, new float[6] { -27f, 5f, -16f, 27f, -5f, 16f });

        public static readonly ModeDef Def = new ModeDef
        {
            Id = DuelMode.Instagib,
            Name = "instagib",
            OneShot = true,
            TimeLimit = 600f,
            KillLimit = 30,
            Desc = "every hit kills, with the smith. first to the frag limit, or most kills when time runs out.",
            Tags = new string[4] { "clicking", "up to 8 players", "time and frag limit", "6 maps" },
            MapSetting = () => Cfg.InstagibMap,
            Stages = new Stage[6]
            {
                new Stage
                {
                    Name = "crossfire",
                    Rec = "small",
                    Gun = GunKind.Smith,
                    Half = new Vector3(28f, 10f, 28f),
                    Spawns = new Vector3[16]
                    {
                        new Vector3(20f, 3f, 20f),
                        new Vector3(-20f, 3f, -20f),
                        new Vector3(-20f, 3f, 20f),
                        new Vector3(20f, 3f, -20f),
                        new Vector3(22f, 0f, 0f),
                        new Vector3(-22f, 0f, 0f),
                        new Vector3(0f, 0f, 22f),
                        new Vector3(0f, 0f, -22f),
                        new Vector3(22f, 0f, 9f),
                        new Vector3(-22f, 0f, -9f),
                        new Vector3(-9f, 0f, 22f),
                        new Vector3(9f, 0f, -22f),
                        new Vector3(22f, 0f, -9f),
                        new Vector3(-22f, 0f, 9f),
                        new Vector3(9f, 0f, 22f),
                        new Vector3(-9f, 0f, -22f)
                    },
                    Build = Crossfire
                },
                new Stage
                {
                    Name = "citadel",
                    Rec = "medium",
                    Gun = GunKind.Smith,
                    Half = new Vector3(36f, 10f, 36f),
                    Spawns = CitadelSpawns,
                    Build = Citadel
                },
                new Stage
                {
                    Name = "quarry",
                    Rec = "medium",
                    Gun = GunKind.Smith,
                    Half = new Vector3(38f, 10f, 32f),
                    Spawns = QuarrySpawns,
                    Build = Quarry
                },
                AtriumStage(),
                new Stage
                {
                    Name = "bastion",
                    Rec = "large",
                    Gun = GunKind.Smith,
                    Half = new Vector3(38f, 10f, 38f),
                    Spawns = BastionSpawns,
                    Build = Bastion
                },
                CanyonStage()
            }
        };

        private static void Crossfire(Arena a)
        {
            const float Half = 26f, CornerH = 3f, TowerH = 4f, LowWall = 2.5f;
            a.Begin();
            a.Room(Half, Half, Half, 16f);
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    a.Box(new Vector3(sx > 0 ? 14f : -Half, 0f, sz > 0 ? 14f : -Half), new Vector3(sx > 0 ? Half : -14f, CornerH, sz > 0 ? Half : -14f));
                    a.Ramp(new Vector3(14f * sx, CornerH, 18f * sz), new Vector3(8f * sx, 0f, 18f * sz), 4f);
                    a.Box(new Vector3(8f * sx - 1f, 0f, 8f * sz - 1f), new Vector3(8f * sx + 1f, 6f, 8f * sz + 1f));
                }
                a.Box(new Vector3(sx > 0 ? 12f : -13f, 0f, -4f), new Vector3(sx > 0 ? 13f : -12f, LowWall, 4f));
                a.Box(new Vector3(-4f, 0f, sx > 0 ? 17f : -18f), new Vector3(4f, LowWall, sx > 0 ? 18f : -17f));
            }
            a.Box(new Vector3(-4f, 0f, -4f), new Vector3(4f, TowerH, 4f));
            a.Ramp(new Vector3(0f, TowerH, 4f), new Vector3(0f, 0f, 12f), 4f);
            a.Ramp(new Vector3(0f, TowerH, -4f), new Vector3(0f, 0f, -12f), 4f);
            a.End();
        }

        // Spawns along the walls: per side the given spots, in an order that spreads the first ones around the room.
        private static Vector3[] AlongWalls(float halfX, float halfZ, float[] alongX, float[] alongZ)
        {
            var l = new List<Vector3>();
            int n = Mathf.Max(alongX.Length, alongZ.Length);
            for (int i = 0; i < n; i++)
            {
                if (i < alongZ.Length) { l.Add(new Vector3(halfX, 0f, alongZ[i])); l.Add(new Vector3(-halfX, 0f, -alongZ[i])); }
                if (i < alongX.Length) { l.Add(new Vector3(-alongX[i], 0f, halfZ)); l.Add(new Vector3(alongX[i], 0f, -halfZ)); }
            }
            return l.ToArray();
        }

        // A wall 2.2m in front of a spawn on the side the room is, higher than your eyes: from the middle of the room
        // you can't see who spawns there.
        private static void Nooks(Arena a, Vector3[] spawns)
        {
            foreach (var sp in spawns)
            {
                if (Mathf.Abs(sp.x) >= Mathf.Abs(sp.z))
                {
                    float x = sp.x - Mathf.Sign(sp.x) * 2.2f;
                    a.Box(new Vector3(x - 0.4f, 0f, sp.z - 2.2f), new Vector3(x + 0.4f, 2.4f, sp.z + 2.2f));
                }
                else
                {
                    float z = sp.z - Mathf.Sign(sp.z) * 2.2f;
                    a.Box(new Vector3(sp.x - 2.2f, 0f, z - 0.4f), new Vector3(sp.x + 2.2f, 2.4f, z + 0.4f));
                }
            }
        }


        // 68m square. A keep in the middle with a ramp up every side, pillars and walls in a ring around it, crates
        // near the corners, and every spawn tucked behind its own wall along the outside.
        private static void Citadel(Arena a)
        {
            a.Begin();
            a.Room(34f, 34f, 34f, 16f);
            a.Box(new Vector3(-6f, 0f, -6f), new Vector3(6f, 4.5f, 6f));
            a.Ramp(new Vector3(0f, 4.5f, 6f), new Vector3(0f, 0f, 14f), 4f);
            a.Ramp(new Vector3(0f, 4.5f, -6f), new Vector3(0f, 0f, -14f), 4f);
            a.Ramp(new Vector3(6f, 4.5f, 0f), new Vector3(14f, 0f, 0f), 4f);
            a.Ramp(new Vector3(-6f, 4.5f, 0f), new Vector3(-14f, 0f, 0f), 4f);
            Shapes.Quad(a, new Vector3(3.5f, 4.5f, 3.5f), new Vector3(6f, 5.7f, 4.3f));
            Shapes.Quad(a, new Vector3(13f, 0f, 13f), new Vector3(15f, 6f, 15f));
            Shapes.Quad(a, new Vector3(9f, 0f, 20f), new Vector3(16f, 2.5f, 21f));
            Shapes.Quad(a, new Vector3(20f, 0f, 9f), new Vector3(21f, 2.5f, 16f));
            Shapes.Quad(a, new Vector3(23f, 0f, 23f), new Vector3(26f, 1.5f, 26f));
            Shapes.Quad(a, new Vector3(3f, 0f, 22f), new Vector3(5f, 3.5f, 24f));
            Shapes.Quad(a, new Vector3(22f, 0f, 3f), new Vector3(24f, 3.5f, 5f));
            Nooks(a, CitadelSpawns);
            a.End();
        }


        private static Vector3[] Join(Vector3[] a, Vector3[] b)
        {
            var l = new List<Vector3>(a);
            l.AddRange(b);
            return l.ToArray();
        }

        // 72 by 60. Ledges along both long sides with ramps up, a bridge between them over the middle you can walk
        // under, rocks and walls on the floor. Everyone spawns on the floor behind cover: at the foot of the ledges
        // and along the short walls, never up top.
        private static void Quarry(Arena a)
        {
            a.Begin();
            a.Room(36f, 30f, 30f, 16f);
            a.Box(new Vector3(-36f, 0f, 20f), new Vector3(36f, 3f, 30f));
            a.Box(new Vector3(-36f, 0f, -30f), new Vector3(36f, 3f, -20f));
            Shapes.RampPair(a, new Vector3(28f, 3f, 20f), new Vector3(28f, 0f, 12f), 4f);
            Shapes.RampPair(a, new Vector3(-28f, 3f, 20f), new Vector3(-28f, 0f, 12f), 4f);
            Shapes.RampPair(a, new Vector3(15f, 3f, 20f), new Vector3(15f, 0f, 13f), 3f);
            a.Box(new Vector3(-2f, 2.5f, -20f), new Vector3(2f, 3f, 20f));
            a.Box(new Vector3(-1f, 0f, -1f), new Vector3(1f, 2.5f, 1f));
            Shapes.Pair(a, new Vector3(-1f, 0f, 9f), new Vector3(1f, 2.5f, 11f));
            Shapes.Pair(a, new Vector3(-17f, 0f, -6f), new Vector3(-11f, 2f, 0f));
            Shapes.Pair(a, new Vector3(-24f, 0f, 3f), new Vector3(-21f, 3.5f, 7f));
            Shapes.Pair(a, new Vector3(-8f, 0f, 6f), new Vector3(-4f, 1.2f, 7f));
            Shapes.Pair(a, new Vector3(5f, 0f, 2f), new Vector3(7f, 3.5f, 4f));
            Shapes.Pair(a, new Vector3(-14f, 3f, 21f), new Vector3(-12f, 5f, 23f));
            Shapes.Pair(a, new Vector3(4f, 3f, 25f), new Vector3(6f, 5f, 27f));
            Nooks(a, QuarrySpawns);
            a.End();
        }


        // 72m square for big lobbies. A raised plaza with a ramp up every side, a ring of pillars and walls round it,
        // blocks and crates filling the space between, and 24 spawns each behind their own wall along the outside.
        private static void Bastion(Arena a)
        {
            a.Begin();
            a.Room(36f, 36f, 36f, 16f);
            a.Box(new Vector3(-7f, 0f, -7f), new Vector3(7f, 3.5f, 7f));
            a.Ramp(new Vector3(0f, 3.5f, 7f), new Vector3(0f, 0f, 14f), 4f);
            a.Ramp(new Vector3(0f, 3.5f, -7f), new Vector3(0f, 0f, -14f), 4f);
            a.Ramp(new Vector3(7f, 3.5f, 0f), new Vector3(14f, 0f, 0f), 4f);
            a.Ramp(new Vector3(-7f, 3.5f, 0f), new Vector3(-14f, 0f, 0f), 4f);
            Shapes.Quad(a, new Vector3(4.5f, 3.5f, 4.5f), new Vector3(7f, 4.7f, 5.3f));
            Shapes.Quad(a, new Vector3(11f, 0f, 11f), new Vector3(13f, 6f, 13f));
            a.Box(new Vector3(17f, 0f, -4f), new Vector3(18f, 2.5f, 4f));
            a.Box(new Vector3(-18f, 0f, -4f), new Vector3(-17f, 2.5f, 4f));
            a.Box(new Vector3(-4f, 0f, 17f), new Vector3(4f, 2.5f, 18f));
            a.Box(new Vector3(-4f, 0f, -18f), new Vector3(4f, 2.5f, -17f));
            Shapes.Quad(a, new Vector3(20f, 0f, 8f), new Vector3(23f, 1.5f, 11f));
            Shapes.Quad(a, new Vector3(8f, 0f, 20f), new Vector3(11f, 1.5f, 23f));
            Shapes.Quad(a, new Vector3(19f, 0f, 19f), new Vector3(22f, 4f, 22f));
            Shapes.Quad(a, new Vector3(24f, 0f, 24f), new Vector3(28f, 1.2f, 25f));
            Shapes.Quad(a, new Vector3(15f, 0f, 27f), new Vector3(17f, 3f, 29f));
            Shapes.Quad(a, new Vector3(27f, 0f, 15f), new Vector3(29f, 3f, 17f));
            Nooks(a, BastionSpawns);
            a.End();
        }


        public static readonly ModeDef BounceDef = new ModeDef
        {
            Id = DuelMode.InstagibBounce,
            Name = "instagib bounce",
            OneShot = true,
            Bounce = true,
            TimeLimit = 600f,
            KillLimit = 30,
            Desc = "instagib where right click fires a rocket that only launches you.",
            Tags = new string[4] { "clicking", "rocket jumps", "up to 8 players", "6 maps" },
            MapSetting = () => Cfg.InstagibMap,
            Stages = Def.Stages
        };


        private const float AHalfX = 28f;


        private const float AHalfZ = 22f;


        private const float ARoof = 12f;


        private const float AMezz = 4.5f;


        private const float ALoft = 8f;


        private const float AWall = 13.5f;


        private const float CHalfX = 40f;


        private const float CHalfZ = 32f;


        private const float CRoof = 16f;


        private const float CPlateau = 3f;


        private const float CTerrace = 6f;


        private const float CCliff = 9f;


        private const float CBack = 24f;


        private const float CTower = 11f;


        private static Stage AtriumStage()
        {
            return new Stage
            {
                Name = "atrium",
                Rec = "medium",
                Gun = GunKind.Smith,
                Half = new Vector3(30f, 7f, 24f),
                Spawns = AtriumSpawns(),
                Build = Atrium
            };
        }


        private static Vector3[] AtriumSpawns()
        {
            Vector3[] obj = new Vector3[8]
            {
                new Vector3(26f, 0f, -19f),
                new Vector3(25.5f, 8f, 19f),
                new Vector3(5f, 0f, 20f),
                new Vector3(17f, 4.5f, 11f),
                new Vector3(17f, 0f, -19f),
                new Vector3(8f, 4.5f, 19.5f),
                new Vector3(21f, 0f, 18f),
                new Vector3(26f, 0f, -11f)
            };
            List<Vector3> list = new List<Vector3>();
            Vector3[] array = obj;
            for (int i = 0; i < array.Length; i++)
            {
                Vector3 item = array[i];
                list.Add(item);
                list.Add(new Vector3(0f - item.x, item.y, 0f - item.z));
            }
            return list.ToArray();
        }


        private static void Atrium(Arena a)
        {
            a.Begin();
            a.Room(28f, 22f, 22f, 12f);
            a.Box(new Vector3(-29f, 12f, -23f), new Vector3(29f, 13f, 23f));
            a.Roofed = true;
            float num = 13.5f;
            float x = 14.5f;
            Shapes.Pair(a, new Vector3(num, 0f, -22f), new Vector3(x, 12f, -12f));
            Shapes.Pair(a, new Vector3(num, 3.5f, -12f), new Vector3(x, 12f, -8f));
            Shapes.Pair(a, new Vector3(num, 0f, -8f), new Vector3(x, 12f, 4f));
            Shapes.Pair(a, new Vector3(num, 3.5f, 4f), new Vector3(x, 12f, 8f));
            Shapes.Pair(a, new Vector3(num, 0f, 8f), new Vector3(x, 12f, 14f));
            Shapes.Pair(a, new Vector3(num, 0f, 14f), new Vector3(x, 4.5f, 20f));
            Shapes.Pair(a, new Vector3(num, 8f, 14f), new Vector3(x, 12f, 20f));
            Shapes.Pair(a, new Vector3(num, 0f, 20f), new Vector3(x, 12f, 22f));
            Shapes.Pair(a, new Vector3(0f - num, 3.9f, 14f), new Vector3(num, 4.5f, 22f));
            Shapes.Pair(a, new Vector3(3f, 4.5f, 14f), new Vector3(num, 5.6f, 14.4f));
            Shapes.Pair(a, new Vector3(0f - num, 4.5f, 14f), new Vector3(-6f, 5.6f, 14.4f));
            Shapes.SolidStairs(a, new Vector3(-9f, 0f, 6.5f), new Vector3(-9f, 4.5f, 14f), 3f);
            Shapes.SolidStairs(a, new Vector3(9f, 0f, -6.5f), new Vector3(9f, 4.5f, -14f), 3f);
            a.Box(new Vector3(-1.5f, 4f, -14f), new Vector3(1.5f, 4.5f, 14f));
            Shapes.Pair(a, new Vector3(4.5f, 0f, -3.5f), new Vector3(7.5f, 1.4f, -2f));
            Shapes.Pair(a, new Vector3(-8.5f, 0f, -1f), new Vector3(-6.5f, 2.6f, 1f));
            Shapes.Pair(a, new Vector3(3f, 0f, 8f), new Vector3(4.5f, 1.4f, 11f));
            Shapes.Pair(a, new Vector3(x, 3.9f, 8f), new Vector3(28f, 4.5f, 22f));
            Shapes.Pair(a, new Vector3(x, 4.5f, 8f), new Vector3(23f, 5.6f, 8.4f));
            a.Ramp(new Vector3(25.5f, 4.5f, 8f), new Vector3(25.5f, 0f, -5f), 4f);
            a.Ramp(new Vector3(-25.5f, 4.5f, -8f), new Vector3(-25.5f, 0f, 5f), 4f);
            Shapes.Pair(a, new Vector3(22f, 7.4f, 16f), new Vector3(28f, 8f, 22f));
            Shapes.Stairs(a, new Vector3(16f, 4.5f, 18.5f), new Vector3(22f, 8f, 18.5f), 3f);
            Shapes.Stairs(a, new Vector3(-16f, 4.5f, -18.5f), new Vector3(-22f, 8f, -18.5f), 3f);
            Shapes.Pair(a, new Vector3(18f, 0f, -14f), new Vector3(21f, 1.4f, -12.5f));
            Shapes.Pair(a, new Vector3(23f, 0f, -16f), new Vector3(24.5f, 2.6f, -14.5f));
            Shapes.Pair(a, new Vector3(16f, 0f, -4f), new Vector3(17.5f, 1.4f, -1f));
            Shapes.Pair(a, new Vector3(18.5f, 0f, 8f), new Vector3(19.3f, 3.9f, 8.8f));
            a.End();
        }


        private static Stage CanyonStage()
        {
            return new Stage
            {
                Name = "canyon",
                Rec = "large",
                Gun = GunKind.Smith,
                Half = new Vector3(42f, 9f, 34f),
                Spawns = CanyonSpawns(),
                Build = Canyon
            };
        }


        private static Vector3[] CanyonSpawns()
        {
            Vector3[] obj = new Vector3[5]
            {
                new Vector3(37f, 0f, 5f),
                new Vector3(30f, 6f, 29f),
                new Vector3(6f, 3f, 19f),
                new Vector3(37f, 3f, 16f),
                new Vector3(5f, 6f, 29f)
            };
            List<Vector3> list = new List<Vector3>();
            Vector3[] array = obj;
            for (int i = 0; i < array.Length; i++)
            {
                Vector3 item = array[i];
                list.Add(item);
                list.Add(new Vector3(0f - item.x, item.y, 0f - item.z));
                list.Add(new Vector3(0f - item.x, item.y, item.z));
                list.Add(new Vector3(item.x, item.y, 0f - item.z));
            }
            return list.ToArray();
        }


        private static void Canyon(Arena a)
        {
            a.Begin();
            a.Room(40f, 32f, 32f, 16f);
            a.Box(new Vector3(-41f, 16f, -33f), new Vector3(41f, 17f, 33f));
            a.Roofed = true;
            float[] array = new float[2] { 1f, -1f };
            foreach (float num in array)
            {
                Shapes.Slab(a, -40f, 9f * num, 40f, 32f * num, 3f, 3f);
                Shapes.Slab(a, -40f, 24f * num, 40f, 32f * num, 6f, 3f);
                float[] array2 = new float[2] { 1f, -1f };
                foreach (float num2 in array2)
                {
                    Shapes.SolidStairs(a, new Vector3(24f * num2, 0f, 3f * num), new Vector3(24f * num2, 3f, 9f * num), 3f);
                }
                Shapes.SolidStairs(a, new Vector3(0f, 3f, 17f * num), new Vector3(0f, 6f, 24f * num), 4f);
                array2 = new float[2] { 1f, -1f };
                foreach (float num3 in array2)
                {
                    float num4 = 11f * num3;
                    Shapes.Slab(a, num4 - 3f, 9f * num, num4 + 3f, 15f * num, 6f, 3f);
                    Shapes.Slab(a, num4 - 1.5f, 15f * num, num4 + 1.5f, 24f * num, 6f, 0.6f);
                    a.Box(new Vector3(Mathf.Min(4f * num3, 20f * num3), 6f, Mathf.Min(24f * num, 24.4f * num)), new Vector3(Mathf.Max(4f * num3, 20f * num3), 7.1f, Mathf.Max(24f * num, 24.4f * num)));
                }
            }
            array = new float[2] { 1f, -1f };
            foreach (float num5 in array)
            {
                a.Box(new Vector3(11f * num5 - 1.5f, 5.4f, -9f), new Vector3(11f * num5 + 1.5f, 6f, 9f));
            }
            a.Box(new Vector3(-3f, 0f, -3f), new Vector3(3f, 4.5f, 3f));
            Shapes.SolidStairs(a, new Vector3(10.5f, 0f, 0f), new Vector3(3f, 4.5f, 0f), 3f);
            Shapes.SolidStairs(a, new Vector3(-10.5f, 0f, 0f), new Vector3(-3f, 4.5f, 0f), 3f);
            Shapes.Quad(a, new Vector3(17f, 0f, 2.5f), new Vector3(20f, 2f, 4f));
            Shapes.Quad(a, new Vector3(31f, 0f, -1f), new Vector3(33f, 2.6f, 1f));
            Shapes.Quad(a, new Vector3(5f, 0f, 5.5f), new Vector3(7f, 1.4f, 7f));
            Shapes.Quad(a, new Vector3(30f, 3f, 12f), new Vector3(32f, 4.4f, 14f));
            Shapes.Quad(a, new Vector3(18f, 3f, 18f), new Vector3(21f, 5.6f, 20f));
            Shapes.Quad(a, new Vector3(4f, 3f, 12f), new Vector3(6f, 4.4f, 13.5f));
            Shapes.Quad(a, new Vector3(36f, 6f, 26f), new Vector3(38f, 7.4f, 28f));
            a.End();
        }
    }
}
