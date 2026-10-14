// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using Strafth.AimTrainer;
using UnityEngine;
using System;
using System.Collections.Generic;

namespace Strafth.Duels
{
    // Smash, after Kovaak's Smash Quake mod: no health, every hit adds to your knockback percent and launches
    // you away, the higher it is the further you fly. Knock everyone else off the arena. Five lives each, the last
    // one standing wins. Three arenas over the void, 55 to 75m across with 8 spawns each.
    internal static class SmashMaps
    {
        public static readonly ModeDef Def = new ModeDef
        {
            Id = DuelMode.Smash,
            Name = "smash",
            Smash = true,
            Lives = 5,
            Desc = "hits raise your percent, the higher it is the further you fly. last one standing wins. double jump in the air.",
            Tags = new string[5] { "knockback", "up to 8 players", "ffa or teams", "5 lives", "12 maps" },
            MapSetting = () => Cfg.SmashMap,
            Stages = new Stage[12]
            {
                new Stage
                {
                    Name = "apex",
                    Rec = "small",
                    Gun = GunKind.None,
                    Half = new Vector3(30f, 12f, 30f),
                    Open = true,
                    KillY = -14f,
                    BlastSide = 50f,
                    BlastTop = 40f,
                    Spawns = new Vector3[8]
                    {
                        new Vector3(10f, 0f, 10f),
                        new Vector3(-10f, 0f, -10f),
                        new Vector3(-10f, 0f, 10f),
                        new Vector3(10f, 0f, -10f),
                        new Vector3(0f, 0f, 13f),
                        new Vector3(0f, 0f, -13f),
                        new Vector3(13f, 0f, 0f),
                        new Vector3(-13f, 0f, 0f)
                    },
                    Build = Apex
                },
                new Stage
                {
                    Name = "foundry",
                    Rec = "medium",
                    Gun = GunKind.None,
                    Half = new Vector3(30f, 12f, 28f),
                    Open = true,
                    KillY = -19f,
                    BlastSide = 52f,
                    BlastTop = 42f,
                    Spawns = new Vector3[8]
                    {
                        new Vector3(-20f, 0f, -11f),
                        new Vector3(20f, 0f, 11f),
                        new Vector3(-20f, 0f, 11f),
                        new Vector3(20f, 0f, -11f),
                        new Vector3(0f, 2.5f, 22f),
                        new Vector3(0f, 2.5f, -22f),
                        new Vector3(-13f, -8f, 4f),
                        new Vector3(13f, -8f, -4f)
                    },
                    Pads = new Pad[4]
                    {
                        new Pad
                        {
                            Center = new Vector3(2.25f, -8f, 9f),
                            Half = new Vector2(0.7f, 1f),
                            Launch = new Vector3(0f, 26f, -3f)
                        },
                        new Pad
                        {
                            Center = new Vector3(-2.25f, -8f, 9f),
                            Half = new Vector2(0.7f, 1f),
                            Launch = new Vector3(0f, 26f, -3f)
                        },
                        new Pad
                        {
                            Center = new Vector3(2.25f, -8f, -9f),
                            Half = new Vector2(0.7f, 1f),
                            Launch = new Vector3(0f, 26f, 3f)
                        },
                        new Pad
                        {
                            Center = new Vector3(-2.25f, -8f, -9f),
                            Half = new Vector2(0.7f, 1f),
                            Launch = new Vector3(0f, 26f, 3f)
                        }
                    },
                    Build = Foundry
                },
                new Stage
                {
                    Name = "spire",
                    Rec = "medium",
                    Gun = GunKind.None,
                    Half = new Vector3(30f, 14f, 24f),
                    Open = true,
                    KillY = -15f,
                    BlastSide = 52f,
                    BlastTop = 44f,
                    Spawns = new Vector3[8]
                    {
                        new Vector3(21f, 0f, -2f),
                        new Vector3(-21f, 0f, 2f),
                        new Vector3(21f, 0f, 2f),
                        new Vector3(-21f, 0f, -2f),
                        new Vector3(24.5f, 0f, -3f),
                        new Vector3(-24.5f, 0f, 3f),
                        new Vector3(24.5f, 0f, 3f),
                        new Vector3(-24.5f, 0f, -3f)
                    },
                    Pads = SpirePads(),
                    Build = Spire
                },
                new Stage
                {
                    Name = "skyline",
                    Rec = "large",
                    Gun = GunKind.None,
                    Half = new Vector3(42f, 16f, 42f),
                    Open = true,
                    KillY = -18f,
                    BlastSide = 64f,
                    BlastTop = 50f,
                    Spawns = new Vector3[8]
                    {
                        new Vector3(-7f, 0f, 33f),
                        new Vector3(7f, 0f, -33f),
                        new Vector3(33f, 0f, 7f),
                        new Vector3(-33f, 0f, -7f),
                        new Vector3(7f, 0f, 33f),
                        new Vector3(-7f, 0f, -33f),
                        new Vector3(33f, 0f, -7f),
                        new Vector3(-33f, 0f, 7f)
                    },
                    Pads = SkylinePads(),
                    Build = Skyline
                },
                new Stage
                {
                    Name = "strata",
                    Rec = "large",
                    Gun = GunKind.None,
                    Half = new Vector3(36f, 16f, 28f),
                    Open = true,
                    KillY = -16f,
                    BlastSide = 62f,
                    BlastTop = 50f,
                    Spawns = new Vector3[8]
                    {
                        new Vector3(20f, 0f, -6f),
                        new Vector3(-20f, 0f, 6f),
                        new Vector3(20f, 0f, 6f),
                        new Vector3(-20f, 0f, -6f),
                        new Vector3(29f, 0f, -5f),
                        new Vector3(-29f, 0f, 5f),
                        new Vector3(29f, 0f, 5f),
                        new Vector3(-29f, 0f, -5f)
                    },
                    Pads = StrataPads(),
                    Build = Strata
                },
                new Stage
                {
                    Name = "orbit",
                    Rec = "large",
                    Gun = GunKind.None,
                    Half = new Vector3(46f, 20f, 46f),
                    Open = true,
                    KillY = -22f,
                    BlastSide = 68f,
                    BlastTop = 58f,
                    Spawns = OrbitSpawns(),
                    Pads = OrbitPads(),
                    Build = Orbit
                },
                new Stage
                {
                    Name = "cascade",
                    Rec = "large",
                    Gun = GunKind.None,
                    Half = new Vector3(36f, 20f, 54f),
                    Open = true,
                    KillY = -22f,
                    BlastSide = 70f,
                    BlastTop = 58f,
                    Spawns = new Vector3[8]
                    {
                        new Vector3(4f, 5f, 35f),
                        new Vector3(-4f, 5f, -35f),
                        new Vector3(-4f, 5f, 35f),
                        new Vector3(4f, 5f, -35f),
                        new Vector3(15.5f, 5f, 35f),
                        new Vector3(-15.5f, 5f, -35f),
                        new Vector3(-15.5f, 5f, 35f),
                        new Vector3(15.5f, 5f, -35f)
                    },
                    Pads = CascadePads(),
                    Build = Cascade
                },
                new Stage
                {
                    Name = "scaffold",
                    Rec = "large",
                    Gun = GunKind.None,
                    Half = new Vector3(44f, 20f, 30f),
                    Open = true,
                    KillY = -20f,
                    BlastSide = 66f,
                    BlastTop = 56f,
                    Spawns = new Vector3[8]
                    {
                        new Vector3(33f, 5f, -3.5f),
                        new Vector3(-33f, 5f, 3.5f),
                        new Vector3(33f, 5f, 3.5f),
                        new Vector3(-33f, 5f, -3.5f),
                        new Vector3(37.5f, 5f, -6f),
                        new Vector3(-37.5f, 5f, 6f),
                        new Vector3(37.5f, 5f, 6f),
                        new Vector3(-37.5f, 5f, -6f)
                    },
                    Pads = ScaffoldPads(),
                    Build = Scaffold
                },
                new Stage
                {
                    Name = "bastion",
                    Rec = "large",
                    Gun = GunKind.None,
                    Half = new Vector3(41f, 22f, 41f),
                    Open = true,
                    KillY = -22f,
                    BlastSide = 66f,
                    BlastTop = 58f,
                    Spawns = new Vector3[8]
                    {
                        new Vector3(5f, 0f, 35.5f),
                        new Vector3(-5f, 0f, -35.5f),
                        new Vector3(35.5f, 0f, -5f),
                        new Vector3(-35.5f, 0f, 5f),
                        new Vector3(-5f, 0f, 35.5f),
                        new Vector3(5f, 0f, -35.5f),
                        new Vector3(35.5f, 0f, 5f),
                        new Vector3(-35.5f, 0f, -5f)
                    },
                    Pads = BastionPads(),
                    Build = Bastion
                },
                new Stage
                {
                    Name = "drift",
                    Rec = "large",
                    Gun = GunKind.None,
                    Half = new Vector3(63f, 22f, 63f),
                    Open = true,
                    KillY = -24f,
                    BlastSide = 67f,
                    BlastTop = 58f,
                    Spawns = new Vector3[8]
                    {
                        new Vector3(5f, 0f, 39.5f),
                        new Vector3(-5f, 0f, -39.5f),
                        new Vector3(39.5f, 0f, -5f),
                        new Vector3(-39.5f, 0f, 5f),
                        new Vector3(-5f, 0f, 39.5f),
                        new Vector3(5f, 0f, -39.5f),
                        new Vector3(39.5f, 0f, 5f),
                        new Vector3(-39.5f, 0f, -5f)
                    },
                    Movers = DriftMovers(),
                    Build = Drift
                },
                ClockworkStage(),
                GalleonStage()
            }
        };

        // Symmetrical: a big square in the middle with a low block on it, a raised platform off every corner with a
        // ramp up to it, and a small ledge off every side you have to jump to. Open sightlines everywhere for
        // rockets, and nothing past the edges.
        private static void Apex(Arena a)
        {
            a.Begin();
            Shapes.Slab(a, -16f, -16f, 16f, 16f, 0f, 3f);
            a.Box(new Vector3(-3f, 0f, -3f), new Vector3(3f, 1.2f, 3f));
            // corner platforms
            Shapes.Quad(a, new Vector3(18f, 2f, 18f), new Vector3(26f, 3.5f, 26f));
            foreach (float sx in new[] { 1f, -1f })
                foreach (float sz in new[] { 1f, -1f })
                    a.Ramp(new Vector3(13.5f * sx, 0f, 13.5f * sz), new Vector3(19.5f * sx, 3.5f, 19.5f * sz), 3f);
            // side ledges, a jump away from the edge
            Shapes.Slab(a, -4f, 19.5f, 4f, 24.5f, 1.2f, 1.2f);
            Shapes.Slab(a, -4f, -24.5f, 4f, -19.5f, 1.2f, 1.2f);
            Shapes.Slab(a, 19.5f, -4f, 24.5f, 4f, 1.2f, 1.2f);
            Shapes.Slab(a, -24.5f, -4f, -19.5f, 4f, 1.2f, 1.2f);
            a.End();
        }

        // Multi-level: two long floors with a gap down the middle, a hub over the gap with ramps up from both
        // floors, bridges across the gap at both ends, and perches above the hub. Always two or three ways up or
        // across, so a launched player can find their way back.
        private static void Foundry(Arena a)
        {
            a.Begin();
            // the floors
            Shapes.Slab(a, -28f, -26f, -6f, 26f, 0f, 3f);
            Shapes.Slab(a, 6f, -26f, 28f, 26f, 0f, 3f);
            // the hub, with a ramp up from each floor
            Shapes.Slab(a, -6f, -6f, 6f, 6f, 4f, 1.5f);
            a.Ramp(new Vector3(-14f, 0f, 0f), new Vector3(-6f, 4f, 0f), 4f);
            a.Ramp(new Vector3(14f, 0f, 0f), new Vector3(6f, 4f, 0f), 4f);
            // bridges over the gap at both ends, a ramp up to each end of them
            foreach (float s in new[] { 1f, -1f })
            {
                Shapes.Slab(a, -10f, 20f * s, 10f, 24f * s, 2.5f, 0.6f);
                a.Ramp(new Vector3(-16f, 0f, 22f * s), new Vector3(-10f, 2.5f, 22f * s), 4f);
                a.Ramp(new Vector3(16f, 0f, 22f * s), new Vector3(10f, 2.5f, 22f * s), 4f);
                // perches above the hub
                Shapes.Slab(a, -3f, 12f * s, 3f, 17f * s, 7f, 1f);
                a.Ramp(new Vector3(0f, 4f, 6f * s), new Vector3(0f, 7f, 12f * s), 3f);
            }
            // a little cover on the floors
            Shapes.Pair(a, new Vector3(-22f, 0f, -4f), new Vector3(-20.5f, 1.4f, 4f));
            Shapes.Pair(a, new Vector3(-17f, 0f, 12f), new Vector3(-14f, 1.3f, 15f));
            Shapes.Pair(a, new Vector3(-25f, 0f, -16f), new Vector3(-22f, 2.5f, -13f));
            // the lower level, under the floors: open to the gap, a ramp up out of it along each floor's edge and two
            // pads under the gap up onto the hub. Its outer edges drop into the void.
            Shapes.Slab(a, -20f, -16f, 20f, 16f, -8f, 1.5f);
            Shapes.RampPair(a, new Vector3(-4.5f, -8f, 4f), new Vector3(-4.5f, 0f, 18f), 3f);
            Shapes.RampPair(a, new Vector3(4.5f, -8f, 4f), new Vector3(4.5f, 0f, 18f), 3f);
            // pillars holding up the floors, and cover down there
            Shapes.Quad(a, new Vector3(11f, -8f, 7f), new Vector3(12.5f, -3f, 8.5f));
            Shapes.Pair(a, new Vector3(-17f, -8f, -3f), new Vector3(-15.5f, -6.6f, 3f));
            Shapes.Pair(a, new Vector3(-9f, -8f, 11f), new Vector3(-6.5f, -6.8f, 13.5f));
            Shapes.Pair(a, new Vector3(6.5f, -8f, 1f), new Vector3(8f, -5.8f, 2.5f));
            a.End();
        }

        // Big and open: four wide platforms on the outside, islands off the corners with stepping stones between,
        // a ring of raised platforms around a high middle with a top tier over it. Ramps lead from every outer
        // platform to the middle, jump pads fly you between the rings. Made for rocket jumps, air fights and ring outs.
        private static void Skyline(Arena a)
        {
            a.Begin();
            foreach (float s in new[] { 1f, -1f })
            {
                // the outer platforms (z sides, then x sides)
                Shapes.Slab(a, -14f, 28f * s, 14f, 38f * s, 0f, 2.5f);
                Shapes.Slab(a, 28f * s, -14f, 38f * s, 14f, 0f, 2.5f);
                // a ramp in from each, a bridge piece, and a ramp up onto the middle
                a.Ramp(new Vector3(0f, 0f, 28f * s), new Vector3(0f, 3f, 22f * s), 4f);
                a.Ramp(new Vector3(28f * s, 0f, 0f), new Vector3(22f * s, 3f, 0f), 4f);
                Shapes.Slab(a, -4f, 16f * s, 4f, 22f * s, 3f, 1f);
                Shapes.Slab(a, 16f * s, -4f, 22f * s, 4f, 3f, 1f);
                a.Ramp(new Vector3(0f, 3f, 16f * s), new Vector3(0f, 6f, 8f * s), 4f);
                a.Ramp(new Vector3(16f * s, 3f, 0f), new Vector3(8f * s, 6f, 0f), 4f);
                // stepping stones out to the corner islands
                foreach (float t in new[] { 1f, -1f })
                {
                    Shapes.Slab(a, 18f * t, 30f * s, 21f * t, 33f * s, 1f, 1f);
                    Shapes.Slab(a, 30f * s, 18f * t, 33f * s, 21f * t, 1f, 1f);
                }
            }
            // cover on the outer platforms
            Shapes.Quad(a, new Vector3(3.5f, 0f, 34f), new Vector3(5f, 1.4f, 36.5f));
            Shapes.Quad(a, new Vector3(34f, 0f, 3.5f), new Vector3(36.5f, 1.4f, 5f));
            // the corner islands, a bit higher
            Shapes.Quad(a, new Vector3(24f, 0f, 24f), new Vector3(32f, 2f, 32f));
            Shapes.Quad(a, new Vector3(29f, 2f, 29f), new Vector3(31f, 3.6f, 31f));
            // the ring of raised platforms on the diagonals
            Shapes.Quad(a, new Vector3(10f, 1.5f, 10f), new Vector3(18f, 3f, 18f));
            Shapes.Quad(a, new Vector3(15.5f, 3f, 15.5f), new Vector3(17f, 4.3f, 17f));
            // the middle, and the top tier over it on four pillars
            Shapes.Slab(a, -8f, -8f, 8f, 8f, 6f, 2f);
            Shapes.Slab(a, -3f, -3f, 3f, 3f, 11f, 1f);
            Shapes.Quad(a, new Vector3(2.2f, 6f, 2.2f), new Vector3(3f, 10f, 3f));
            a.End();
        }

        private static Pad[] SkylinePads()
        {
            var l = new System.Collections.Generic.List<Pad>();
            foreach (float s in new[] { 1f, -1f })
                foreach (float t in new[] { 1f, -1f })
                {
                    // outer platforms up onto the raised ring
                    l.Add(new Pad { Center = new Vector3(11f * t, 0f, 30f * s), Launch = new Vector3(3.5f * t, 17f, -13f * s) });
                    l.Add(new Pad { Center = new Vector3(30f * s, 0f, 11f * t), Launch = new Vector3(-13f * s, 17f, 3.5f * t) });
                    // corner islands onto the raised ring
                    l.Add(new Pad { Center = new Vector3(26.5f * t, 2f, 26.5f * s), Launch = new Vector3(-8.4f * t, 16f, -8.4f * s) });
                    // raised ring onto the middle
                    l.Add(new Pad { Center = new Vector3(12f * t, 3f, 12f * s), Half = new Vector2(1.2f, 1.2f), Launch = new Vector3(-5f * t, 16f, -5f * s) });
                }
            // middle onto the top tier, where the ramps come up
            foreach (float s in new[] { 1f, -1f })
            {
                l.Add(new Pad { Center = new Vector3(0f, 6f, 5.5f * s), Half = new Vector2(0.9f, 0.9f), Launch = new Vector3(0f, 17f, -3.2f * s) });
                l.Add(new Pad { Center = new Vector3(5.5f * s, 6f, 0f), Half = new Vector2(0.9f, 0.9f), Launch = new Vector3(-3.2f * s, 17f, 0f) });
            }
            return l.ToArray();
        }


        private const float OrbitR = 38f;


        private const float BIn = 16f;


        private const float BOut = 20f;


        private const float BGate = 2.5f;


        private const float BKeep = 6f;


        private const float DHub = 18f;


        private const float DIsland = 34f;


        private const float DFerryT = 12f;


        private const float DSkiffT = 14f;


        private const float DBargeT = 34f;


        private const float DOrbitR = 53f;


        private const float DOrbitT = 70f;


        private const float DWallZ = 60f;


        private const float DWallT = 24f;


        private const float CFace = 15f;


        private const float CRim = 37f;


        private const float CMinute = 60f;


        private const float CHour = 150f;


        private const float CSwing = 16f;


        private const float GW = 9f;


        private const float GSkiffT = 26f;


        private const float GBoatT = 22f;


        private static void Spire(Arena a)
        {
            a.Begin();
            float[] array = new float[2] { 1f, -1f };
            foreach (float num in array)
            {
                Shapes.Slab(a, 17f * num, -11f, 27f * num, 11f, 0f, 2.5f);
                float[] array2 = new float[2] { 1f, -1f };
                foreach (float num2 in array2)
                {
                    a.Box(new Vector3((num > 0f) ? 19f : (-20f), 0f, (num2 > 0f) ? 4f : (-5.5f)), new Vector3((num > 0f) ? 20f : (-19f), 1.6f, (num2 > 0f) ? 5.5f : (-4f)));
                    Shapes.Slab(a, 23.5f * num, 5f * num2, 27f * num, 14f * num2, 2.5f, 1f);
                    a.Ramp(new Vector3(18f * num, 0f, 8f * num2), new Vector3(23.5f * num, 2.5f, 8f * num2), 3f);
                    a.Ramp(new Vector3(17f * num, 0f, 7f * num2), new Vector3(11f * num, -3f, 7f * num2), 4f);
                }
                Shapes.Slab(a, -23.5f, 11f * num, 23.5f, 14f * num, 2.5f, 0.6f);
                Shapes.Slab(a, -1.5f, 4.5f * num, 1.5f, 11f * num, 2.5f, 0.6f);
            }
            Shapes.Slab(a, -11f, -10f, 11f, 10f, -3f);
            Shapes.Pair(a, new Vector3(6f, -3f, 6f), new Vector3(7.5f, -1.6f, 8f));
            Shapes.Pair(a, new Vector3(-7.5f, -3f, 6f), new Vector3(-6f, -1.6f, 8f));
            a.Box(new Vector3(-4.5f, -3f, -4.5f), new Vector3(4.5f, 2.5f, 4.5f));
            a.Box(new Vector3(-0.6f, 2.5f, -0.6f), new Vector3(0.6f, 7f, 0.6f));
            Shapes.Slab(a, -2.5f, -2.5f, 2.5f, 2.5f, 8f, 1f);
            a.End();
        }


        private static Pad[] SpirePads()
        {
            List<Pad> list = new List<Pad>();
            float[] array = new float[2] { 1f, -1f };
            foreach (float num in array)
            {
                list.Add(new Pad
                {
                    Center = new Vector3(18.5f * num, 0f, 0f),
                    Half = new Vector2(1.2f, 1.2f),
                    Launch = new Vector3(-18f * num, 15f, 0f)
                });
                list.Add(new Pad
                {
                    Center = new Vector3(8.5f * num, -3f, 0f),
                    Half = new Vector2(1f, 1f),
                    Launch = new Vector3(-7f * num, 17f, 0f)
                });
                float[] array2 = new float[2] { 1f, -1f };
                foreach (float num2 in array2)
                {
                    list.Add(new Pad
                    {
                        Center = new Vector3(4f * num, 2.5f, 4f * num2),
                        Half = new Vector2(0.5f, 0.5f),
                        Launch = new Vector3(-2.6f * num, 21f, -2.6f * num2)
                    });
                }
            }
            return list.ToArray();
        }


        private static void Strata(Arena a)
        {
            a.Begin();
            float[] array = new float[2] { 1f, -1f };
            foreach (float num in array)
            {
                Shapes.Slab(a, 16f * num, -22f, 32f * num, 22f, 0f, 3f);
                float[] array2 = new float[2] { 1f, -1f };
                foreach (float num2 in array2)
                {
                    a.Box(new Vector3((num > 0f) ? 24f : (-30f), 0f, (num2 > 0f) ? 12f : (-18f)), new Vector3((num > 0f) ? 30f : (-24f), 6f, (num2 > 0f) ? 18f : (-12f)));
                    a.Ramp(new Vector3(25.5f * num, 0f, 1f * num2), new Vector3(25.5f * num, 6f, 12f * num2), 3f);
                    a.Ramp(new Vector3(16f * num, 0f, 6f * num2), new Vector3(10f * num, -3f, 6f * num2), 4f);
                    a.Box(new Vector3((num > 0f) ? 17f : (-18.2f), 0f, (num2 > 0f) ? 9f : (-12f)), new Vector3((num > 0f) ? 18.2f : (-17f), 1.4f, (num2 > 0f) ? 12f : (-9f)));
                    a.Ramp(new Vector3(24f * num, 6f, 15f * num2), new Vector3(5f * num, 8f, 5f * num2), 2f);
                }
                Shapes.Slab(a, -16f, 14f * num, 16f, 18f * num, 0f, 1f);
            }
            Shapes.Slab(a, -10f, -10f, 10f, 10f, -3f);
            Shapes.Pair(a, new Vector3(5f, -3f, -8.5f), new Vector3(8f, -1.6f, -7f));
            Shapes.Pair(a, new Vector3(-8f, -3f, -8.5f), new Vector3(-5f, -1.6f, -7f));
            Shapes.Slab(a, -5f, -5f, 5f, 5f, 8f, 1f);
            Shapes.Quad(a, new Vector3(3.5f, -3f, 3.5f), new Vector3(4.5f, 7f, 4.5f));
            a.End();
        }


        private static Pad[] StrataPads()
        {
            List<Pad> list = new List<Pad>();
            float[] array = new float[2] { 1f, -1f };
            foreach (float num in array)
            {
                list.Add(new Pad
                {
                    Center = new Vector3(0f, -3f, 9.2f * num),
                    Half = new Vector2(0.8f, 0.8f),
                    Launch = new Vector3(0f, 25f, -6.8f * num)
                });
                float[] array2 = new float[2] { 1f, -1f };
                foreach (float num2 in array2)
                {
                    list.Add(new Pad
                    {
                        Center = new Vector3(20f * num, 0f, 15f * num2),
                        Half = new Vector2(1.2f, 1.2f),
                        Launch = new Vector3(7f * num, 19f, 0f)
                    });
                }
            }
            return list.ToArray();
        }


        private static void Orbit(Arena a)
        {
            a.Begin();
            for (int i = 0; i < 16; i++)
            {
                float f = (float)i * 22.5f * (MathF.PI / 180f);
                float f2 = (float)(i + 1) * 22.5f * (MathF.PI / 180f);
                Vector3 vector = new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f)) * 38f;
                Vector3 vector2 = new Vector3(Mathf.Sin(f2), 0f, Mathf.Cos(f2)) * 38f;
                Vector3 normalized = (vector2 - vector).normalized;
                a.Ramp(vector - normalized * 0.6f, vector2 + normalized * 0.6f, 7f, 2f);
            }
            for (int j = 0; j < 4; j++)
            {
                float f3 = (float)j * 90f * (MathF.PI / 180f);
                Vector3 vector3 = new Vector3(Mathf.Sin(f3), 0f, Mathf.Cos(f3));
                a.Ramp(vector3 * 35f, vector3 * 9f + Vector3.up * 4f, 4f);
                for (int k = 0; k < 2; k++)
                {
                    float f4 = ((float)j * 90f + 22.5f + (float)k * 45f) * (MathF.PI / 180f);
                    Vector3 vector4 = new Vector3(Mathf.Sin(f4), 0f, Mathf.Cos(f4)) * 35.6f;
                    Vector3 vector5 = new Vector3(Mathf.Cos(f4), 0f, 0f - Mathf.Sin(f4));
                    a.Ramp(vector4 - vector5 * 1.6f + Vector3.up * 1.3f, vector4 + vector5 * 1.6f + Vector3.up * 1.3f, 0.8f, 1.3f);
                }
            }
            float[] array = new float[2] { 1f, -1f };
            foreach (float num in array)
            {
                float[] array2 = new float[2] { 1f, -1f };
                foreach (float num2 in array2)
                {
                    Shapes.Slab(a, 12f * num, 12f * num2, 19f * num, 19f * num2, 6f, 1.5f);
                    a.Box(new Vector3((num > 0f) ? 16.5f : (-18f), 6f, (num2 > 0f) ? 16.5f : (-18f)), new Vector3((num > 0f) ? 18f : (-16.5f), 7.3f, (num2 > 0f) ? 18f : (-16.5f)));
                    a.Ramp(new Vector3(12.3f * num, 6f, 12.3f * num2), new Vector3(8.6f * num, 4f, 8.6f * num2), 1.6f);
                }
            }
            Shapes.Slab(a, -9f, -9f, 9f, 9f, 4f, 1.5f);
            Shapes.Quad(a, new Vector3(7f, -8f, 7f), new Vector3(9f, 2.5f, 9f));
            a.Box(new Vector3(5f, 4f, -1.2f), new Vector3(6.5f, 5.3f, 1.2f));
            a.Box(new Vector3(-6.5f, 4f, -1.2f), new Vector3(-5f, 5.3f, 1.2f));
            a.Box(new Vector3(-1.2f, 4f, 5f), new Vector3(1.2f, 5.3f, 6.5f));
            a.Box(new Vector3(-1.2f, 4f, -6.5f), new Vector3(1.2f, 5.3f, -5f));
            a.Box(new Vector3(-1f, 4f, -1f), new Vector3(1f, 9f, 1f));
            Shapes.Slab(a, -5f, -5f, 5f, 5f, 10f, 1f);
            a.Box(new Vector3(-0.5f, 10f, -0.5f), new Vector3(0.5f, 14.2f, 0.5f));
            Shapes.Slab(a, -2f, -2f, 2f, 2f, 15f, 0.8f);
            Shapes.Slab(a, -14f, -14f, 14f, 14f, -8f);
            a.End();
        }


        private static Vector3[] OrbitSpawns()
        {
            float[] array = new float[8] { 22.5f, 202.5f, 67.5f, 247.5f, 112.5f, 292.5f, 157.5f, 337.5f };
            Vector3[] array2 = new Vector3[array.Length];
            for (int i = 0; i < array.Length; i++)
            {
                float f = array[i] * (MathF.PI / 180f);
                array2[i] = new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f)) * 38.3f;
            }
            return array2;
        }


        private static Pad[] OrbitPads()
        {
            List<Pad> list = new List<Pad>();
            float[] array = new float[2] { 1f, -1f };
            foreach (float num in array)
            {
                float[] array2 = new float[2] { 1f, -1f };
                foreach (float num2 in array2)
                {
                    list.Add(new Pad
                    {
                        Center = new Vector3(26.2f * num, 0f, 26.2f * num2),
                        Half = new Vector2(1.2f, 1.2f),
                        Launch = new Vector3(-12.374249f * num, 17f, -12.374249f * num2)
                    });
                    list.Add(new Pad
                    {
                        Center = new Vector3(6.5f * num, 4f, 6.5f * num2),
                        Half = new Vector2(0.6f, 0.6f),
                        Launch = new Vector3(-3.39408f * num, 21f, -3.39408f * num2)
                    });
                }
            }
            for (int k = 0; k < 4; k++)
            {
                float f = (22.5f + (float)k * 90f) * (MathF.PI / 180f);
                Vector3 vector = new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f));
                list.Add(new Pad
                {
                    Center = vector * 13f + Vector3.down * 8f,
                    Half = new Vector2(0.8f, 0.8f),
                    Launch = -vector * 5f + Vector3.up * 26f
                });
            }
            return list.ToArray();
        }


        private static void Cascade(Arena a)
        {
            a.Begin();
            float[] array = new float[2] { 1f, -1f };
            foreach (float num in array)
            {
                Shapes.Slab(a, -12f, 40f * num, 12f, 50f * num, 10f, 5f);
                a.Box(new Vector3(-6f, 10f, (num > 0f) ? 40f : (-40.8f)), new Vector3(-2f, 11.2f, (num > 0f) ? 40.8f : (-40f)));
                a.Box(new Vector3(2f, 10f, (num > 0f) ? 40f : (-40.8f)), new Vector3(6f, 11.2f, (num > 0f) ? 40.8f : (-40f)));
                Shapes.Slab(a, -18f, 30f * num, 18f, 40f * num, 5f, 5f);
                Shapes.Slab(a, -24f, 18f * num, 24f, 30f * num, 0f, 3f);
                float[] array2 = new float[2] { 1f, -1f };
                foreach (float num2 in array2)
                {
                    a.Ramp(new Vector3(9f * num2, 5f, 30f * num), new Vector3(9f * num2, 10f, 40f * num), 3f);
                    a.Ramp(new Vector3(14f * num2, 0f, 20f * num), new Vector3(14f * num2, 5f, 30f * num), 3.5f);
                    a.Ramp(new Vector3(10f * num2, 0f, 20f * num), new Vector3(10f * num2, -6f, 8f * num), 4f);
                    a.Ramp(new Vector3(22f * num2, 0f, 24f * num), new Vector3(27.5f * num2, 2f, 24f * num), 3f);
                    a.Box(new Vector3((num2 > 0f) ? 3f : (-5f), 0f, (num > 0f) ? 22f : (-23.2f)), new Vector3((num2 > 0f) ? 5f : (-3f), 1.4f, (num > 0f) ? 23.2f : (-22f)));
                    a.Box(new Vector3((num2 > 0f) ? 11.5f : (-13f), 5f, (num > 0f) ? 33f : (-34.2f)), new Vector3((num2 > 0f) ? 13f : (-11.5f), 6.4f, (num > 0f) ? 34.2f : (-33f)));
                }
                a.Ramp(new Vector3(0f, 5f, 30f * num), new Vector3(0f, 9f, 6f * num), 2f);
                Shapes.Slab(a, 27f * num, -30f, 31f * num, 30f, 2f, 1f);
                a.Box(new Vector3((num > 0f) ? 27f : (-31f), 2f, -3f), new Vector3((num > 0f) ? 31f : (-27f), 6f, 3f));
                a.Ramp(new Vector3(29f * num, 2f, 11f), new Vector3(29f * num, 6f, 3f), 4f);
                a.Ramp(new Vector3(29f * num, 2f, -11f), new Vector3(29f * num, 6f, -3f), 4f);
            }
            Shapes.Slab(a, -16f, -12f, 16f, 12f, -6f);
            Shapes.Quad(a, new Vector3(6f, -6f, 4f), new Vector3(8f, -2f, 6f));
            a.Box(new Vector3(-3f, -6f, -0.6f), new Vector3(3f, -4.8f, 0.6f));
            Shapes.Slab(a, -6f, -6f, 6f, 6f, 9f, 1.5f);
            a.End();
        }


        private static Pad[] CascadePads()
        {
            return new Pad[2]
            {
                new Pad
                {
                    Center = new Vector3(11f, -6f, 0f),
                    Half = new Vector2(1f, 1f),
                    Launch = new Vector3(-7.25f, 28f, 0f)
                },
                new Pad
                {
                    Center = new Vector3(-11f, -6f, 0f),
                    Half = new Vector2(1f, 1f),
                    Launch = new Vector3(7.25f, 28f, 0f)
                }
            };
        }


        private static void Scaffold(Arena a)
        {
            a.Begin();
            Shapes.Slab(a, -20f, -14f, 20f, 14f, 0f, 2.5f);
            float[] array = new float[2] { 1f, -1f };
            foreach (float num in array)
            {
                float x = ((num > 0f) ? 11.4f : (-12.6f));
                float x2 = ((num > 0f) ? 12.6f : (-11.4f));
                a.Box(new Vector3(x, 0f, -5.2f), new Vector3(x2, 4f, -4f));
                a.Box(new Vector3(x, 0f, 4f), new Vector3(x2, 4f, 5.2f));
                a.Box(new Vector3(x, 4f, -5.2f), new Vector3(x2, 4.8f, 5.2f));
                a.Box(new Vector3((num > 0f) ? 16f : (-17.2f), 0f, -1.5f), new Vector3((num > 0f) ? 17.2f : (-16f), 1.4f, 1.5f));
                float[] array2 = new float[2] { 1f, -1f };
                foreach (float num2 in array2)
                {
                    a.Box(new Vector3((num > 0f) ? 19.2f : (-20f), -11f, (num2 > 0f) ? 10f : (-10.8f)), new Vector3((num > 0f) ? 20f : (-19.2f), -2.5f, (num2 > 0f) ? 10.8f : (-10f)));
                }
            }
            Shapes.Quad(a, new Vector3(4.5f, 0f, 3f), new Vector3(5.7f, 1.4f, 4.2f));
            Shapes.Slab(a, -6f, -6f, 6f, 6f, 10f, 1.2f);
            array = new float[2] { 1f, -1f };
            foreach (float num3 in array)
            {
                Shapes.Slab(a, 30f * num3, -11f, 40f * num3, 11f, 5f);
                float x3 = ((num3 > 0f) ? 30.6f : (-31.8f));
                float x4 = ((num3 > 0f) ? 31.8f : (-30.6f));
                a.Box(new Vector3(x3, 5f, -10.7f), new Vector3(x4, 9f, -9.5f));
                a.Box(new Vector3(x3, 5f, 9.5f), new Vector3(x4, 9f, 10.7f));
                a.Box(new Vector3(x3, 9f, -10.7f), new Vector3(x4, 9.8f, 10.7f));
                a.Box(new Vector3((num3 > 0f) ? 35.5f : (-36.5f), 5f, -2f), new Vector3((num3 > 0f) ? 36.5f : (-35.5f), 6.4f, 2f));
                float[] array2 = new float[2] { 1f, -1f };
                foreach (float num4 in array2)
                {
                    a.Box(new Vector3((num3 > 0f) ? 30f : (-30.8f), -11f, (num4 > 0f) ? 1f : (-1.8f)), new Vector3((num3 > 0f) ? 30.8f : (-30f), 3f, (num4 > 0f) ? 1.8f : (-1f)));
                    Shapes.Stairs(a, new Vector3(20f * num3, 0f, 7f * num4), new Vector3(30f * num3, 5f, 7f * num4), 3f);
                }
                a.Box(new Vector3(-0.7f, 0f, (num3 > 0f) ? 10.3f : (-11.7f)), new Vector3(0.7f, 4.2f, (num3 > 0f) ? 11.7f : (-10.3f)));
                Shapes.Slab(a, -4f, 8.5f * num3, 4f, 13.5f * num3, 5f, 0.8f);
                array2 = new float[2] { 1f, -1f };
                foreach (float num5 in array2)
                {
                    Shapes.Stairs(a, new Vector3(14f * num5, 0f, 11f * num3), new Vector3(4f * num5, 5f, 11f * num3), 2.5f);
                }
                Shapes.Slab(a, -0.6f, 13.5f * num3, 0.6f, 23.4f * num3, 5f, 0.6f);
                Shapes.Slab(a, -32f, 23.4f * num3, 32f, 24.6f * num3, 5f, 0.6f);
                Shapes.Slab(a, 31.4f, 11f * num3, 32.6f, 23.4f * num3, 5f, 0.6f);
                Shapes.Slab(a, -32.6f, 11f * num3, -31.4f, 23.4f * num3, 5f, 0.6f);
                for (float num6 = -28f; num6 <= 28.1f; num6 += 8f)
                {
                    a.Box(new Vector3(num6 - 0.45f, -11f, 24f * num3 - 0.45f), new Vector3(num6 + 0.45f, 4.4f, 24f * num3 + 0.45f));
                }
                Shapes.Slab(a, -16f, 17f * num3, 16f, 22f * num3, -6f, 1.5f);
                array2 = new float[2] { 1f, -1f };
                foreach (float num7 in array2)
                {
                    a.Box(new Vector3((num7 > 0f) ? 5f : (-6.2f), -6f, (num3 > 0f) ? 18.5f : (-20f)), new Vector3((num7 > 0f) ? 6.2f : (-5f), -4.6f, (num3 > 0f) ? 20f : (-18.5f)));
                }
            }
            a.End();
        }


        private static Pad[] ScaffoldPads()
        {
            List<Pad> list = new List<Pad>();
            float[] array = new float[2] { 1f, -1f };
            foreach (float num in array)
            {
                float[] array2 = new float[2] { 1f, -1f };
                foreach (float num2 in array2)
                {
                    list.Add(new Pad
                    {
                        Center = new Vector3(8.5f * num, 0f, 8.5f * num2),
                        Half = new Vector2(0.7f, 0.7f),
                        Launch = new Vector3(-4.772925f * num, 26f, -4.772925f * num2)
                    });
                    list.Add(new Pad
                    {
                        Center = new Vector3(15f * num, -6f, 19.5f * num2),
                        Half = new Vector2(1f, 1f),
                        Launch = new Vector3(0f, 19f, -11.5f * num2)
                    });
                }
            }
            return list.ToArray();
        }


        private static void Bastion(Arena a)
        {
            a.Begin();
            Shapes.Slab(a, -16f, -16f, 16f, 16f, 0f, 10f);
            for (int i = 0; i < 4; i++)
            {
                MapKit.TBox(a, i, new Vector3(-20f, -10f, 16f), new Vector3(-13.4f, 5f, 20f));
                MapKit.TBox(a, i, new Vector3(-13.4f, -10f, 16f), new Vector3(-8.6f, 1.2f, 20f));
                MapKit.TBox(a, i, new Vector3(-8.6f, -10f, 16f), new Vector3(-2.5f, 5f, 20f));
                MapKit.TBox(a, i, new Vector3(-13.1f, 1.2f, 16.6f), new Vector3(-11.8f, 2.4f, 19.4f));
                MapKit.TBox(a, i, new Vector3(-10.2f, 1.2f, 16.6f), new Vector3(-8.9f, 3.8f, 19.4f));
                MapKit.TBox(a, i, new Vector3(2.5f, -10f, 16f), new Vector3(16f, 5f, 20f));
                MapKit.TBox(a, i, new Vector3(-2.5f, 3.5f, 16f), new Vector3(2.5f, 5f, 20f));
                MapKit.TBox(a, i, new Vector3(-2.5f, -10f, 16f), new Vector3(2.5f, 0f, 20f));
                float[] array = new float[5] { 7.4f, 12.6f, 15f, -7.4f, -15f };
                foreach (float num in array)
                {
                    MapKit.TBox(a, i, new Vector3(num - 0.6f, 5f, 19.2f), new Vector3(num + 0.6f, 6.3f, 20f));
                }
                MapKit.TStairs(a, i, new Vector3(5f, 0f, 14.75f), new Vector3(16f, 5f, 14.75f), 2.5f);
                array = new float[2] { 1f, -1f };
                foreach (float num2 in array)
                {
                    MapKit.TBox(a, i, new Vector3(Mathf.Min(2.5f * num2, 6f * num2), -3f, 20f), new Vector3(Mathf.Max(2.5f * num2, 6f * num2), 8f, 23f));
                    MapKit.TBox(a, i, new Vector3(Mathf.Min(4.6f * num2, 6f * num2), 8f, 22.2f), new Vector3(Mathf.Max(4.6f * num2, 6f * num2), 9.2f, 23f));
                    MapKit.TBox(a, i, new Vector3(Mathf.Min(6.5f * num2, 9f * num2), 0f, 38.2f), new Vector3(Mathf.Max(6.5f * num2, 9f * num2), 1.3f, 39f));
                }
                MapKit.TSlab(a, i, -1.75f, 20f, 1.75f, 30f, 0f, 0.6f);
                MapKit.TSlab(a, i, -11f, 30f, 11f, 39f, 0f, 3f);
                MapKit.TBox(a, i, new Vector3(-3f, 0f, 31.2f), new Vector3(3f, 1.4f, 32f));
                MapKit.TSlab(a, i, 23.5f, 23.5f, 30.5f, 30.5f, 9f, 21f);
                MapKit.TRamp(a, i, new Vector3(19.2f, 5f, 19.2f), new Vector3(23.9f, 9f, 23.9f), 2.2f);
                MapKit.TBox(a, i, new Vector3(28.3f, 9f, 29.7f), new Vector3(30.5f, 10.2f, 30.5f));
                MapKit.TBox(a, i, new Vector3(29.7f, 9f, 25f), new Vector3(30.5f, 10.2f, 27.2f));
                MapKit.TBox(a, i, new Vector3(25f, 9f, 29.7f), new Vector3(27.2f, 10.2f, 30.5f));
                MapKit.TBox(a, i, new Vector3(10f, 0f, 1f), new Vector3(11.4f, 1.4f, 4.5f));
            }
            a.Box(new Vector3(-6f, 0f, -6f), new Vector3(6f, 7f, 6f));
            for (int k = 0; k < 4; k += 2)
            {
                MapKit.TStairs(a, k, new Vector3(7.25f, 0f, 6.5f), new Vector3(7.25f, 7f, -5.5f), 2.5f);
                MapKit.TRamp(a, k, new Vector3(0f, 5f, 16f), new Vector3(0f, 7f, 6f), 1.6f);
                MapKit.TBox(a, k, new Vector3(-3.2f, 7f, 5.2f), new Vector3(-1.8f, 8.1f, 6f));
                MapKit.TBox(a, k, new Vector3(1.8f, 7f, 5.2f), new Vector3(3.2f, 8.1f, 6f));
                MapKit.TBox(a, k, new Vector3(5.2f, 7f, -1.6f), new Vector3(6f, 8.1f, 0f));
            }
            a.Box(new Vector3(-2f, 7f, -2f), new Vector3(2f, 11f, 2f));
            Shapes.Slab(a, -3f, -3f, 3f, 3f, 12f, 1f);
            a.End();
        }


        private static Pad[] BastionPads()
        {
            List<Pad> list = new List<Pad>();
            for (int i = 0; i < 4; i++)
            {
                list.Add(MapKit.TPad(i, new Vector3(9.5f, 0f, 31.6f), 0.8f, new Vector3(0f, 20f, -12.5f)));
                list.Add(MapKit.TPad(i, new Vector3(27.8f, 9f, 27.8f), 0.5f, new Vector3(-19.44525f, 20f, -19.44525f)));
            }
            for (int j = 0; j < 4; j += 2)
            {
                list.Add(MapKit.TPad(j, new Vector3(5f, 7f, 1.2f), 0.4f, new Vector3(-3.5f, 22f, 0f)));
            }
            return list.ToArray();
        }


        private static void Drift(Arena a)
        {
            a.Begin();
            Shapes.Slab(a, -18f, -18f, 18f, 18f, 0f, 3f);
            a.Box(new Vector3(-5f, 0f, -5f), new Vector3(5f, 4f, 5f));
            for (int i = 0; i < 4; i++)
            {
                MapKit.TRamp(a, i, new Vector3(0f, 0f, 13f), new Vector3(0f, 4f, 5f), 3f);
                MapKit.TBox(a, i, new Vector3(7f, 0f, 11f), new Vector3(12f, 1.4f, 12f));
                MapKit.TBox(a, i, new Vector3(-14f, 0f, 4f), new Vector3(-13f, 1.4f, 8f));
                MapKit.TSlab(a, i, -11f, 34f, 11f, 46f, 0f, 3f);
                MapKit.TBox(a, i, new Vector3(-11f, 0f, 43f), new Vector3(11f, 2.5f, 46f));
                float[] array = new float[2] { 1f, -1f };
                foreach (float num in array)
                {
                    MapKit.TRamp(a, i, new Vector3(9.5f * num, 0f, 39f), new Vector3(9.5f * num, 2.5f, 43f), 2.5f);
                }
                MapKit.TBox(a, i, new Vector3(-3f, 0f, 35f), new Vector3(3f, 1.4f, 35.8f));
            }
            a.End();
        }


        private static Mover[] DriftMovers()
        {
            List<Mover> list = new List<Mover>();
            for (int i = 0; i < 4; i++)
            {
                double ph2 = ((i % 2 == 0) ? 0.0 : 0.5);
                list.Add(MapKit.TMover(i, new Vector3(-2.5f, -1f, 18f), new Vector3(2.5f, 0f, 23f), (double t) => new Vector3(0f, 0f, 11f * MapKit.PingPong(t, 12.0, 2.5, ph2))));
                double q = (double)i / 4.0;
                list.Add(new Mover
                {
                    Min = new Vector3(-2.5f, -2f, -2.5f),
                    Max = new Vector3(2.5f, -1f, 2.5f),
                    At = delegate(double t)
                    {
                        double num3 = Math.PI * 2.0 * (t / 70.0 + q);
                        return new Vector3((float)(53.0 * Math.Sin(num3)), 0f, (float)(53.0 * Math.Cos(num3)));
                    }
                });
                double wp = (double)i * 0.25;
                list.Add(MapKit.TMover(i, new Vector3(-5f, -10f, 59.5f), new Vector3(5f, 8f, 60.5f), (double t) => new Vector3((float)(-25.0 + 18.0 * Math.Sin(Math.PI * 2.0 * (t / 24.0 + wp))), 0f, 0f)));
                list.Add(MapKit.TMover(i, new Vector3(-5f, -10f, 59.5f), new Vector3(5f, 8f, 60.5f), (double t) => new Vector3((float)(25.0 - 18.0 * Math.Sin(Math.PI * 2.0 * (t / 24.0 + wp))), 0f, 0f)));
            }
            for (int j = 0; j < 4; j++)
            {
                double ph = ((j % 2 == 0) ? 0.0 : 0.5);
                list.Add(MapKit.TMover(j, new Vector3(21f, -1f, 21f), new Vector3(25f, 0f, 25f), delegate(double t)
                {
                    float num2 = 9f * MapKit.PingPong(t, 14.0, 2.0, ph);
                    return new Vector3(num2, 0f, num2);
                }));
            }
            list.Add(new Mover
            {
                Min = new Vector3(-4f, 6.4f, -4f),
                Max = new Vector3(4f, 7f, 4f),
                At = delegate(double t)
                {
                    double num = Math.PI * 2.0 * t / 34.0;
                    return new Vector3((float)(11.0 * Math.Sin(num)), 0f, (float)(11.0 * Math.Cos(num)));
                }
            });
            return list.ToArray();
        }


        private static Stage ClockworkStage()
        {
            Stage stage = new Stage();
            stage.Name = "clockwork";
            stage.Rec = "large";
            stage.Gun = GunKind.None;
            stage.Half = new Vector3(44f, 16f, 44f);
            stage.Open = true;
            stage.KillY = -18f;
            stage.BlastSide = 64f;
            stage.BlastTop = 52f;
            stage.Spawns = new Vector3[8]
            {
                new Vector3(2.5f, 0f, 37.5f),
                new Vector3(-2.5f, 0f, -37.5f),
                new Vector3(37.5f, 0f, -2.5f),
                new Vector3(-37.5f, 0f, 2.5f),
                new Vector3(-2.5f, 0f, 37.5f),
                new Vector3(2.5f, 0f, -37.5f),
                new Vector3(37.5f, 0f, 2.5f),
                new Vector3(-37.5f, 0f, -2.5f)
            };
            stage.Pads = ClockworkPads();
            stage.Movers = ClockworkMovers();
            stage.Build = Clockwork;
            return stage;
        }


        private static Vector3 Polar(float r, float deg, float y)
        {
            float f = deg * (MathF.PI / 180f);
            return new Vector3(r * Mathf.Sin(f), y, r * Mathf.Cos(f));
        }


        private static float ToEdge(Vector3 u, float hx, float hz)
        {
            return Mathf.Min((Mathf.Abs(u.x) > 0.0001f) ? (hx / Mathf.Abs(u.x)) : 10000f, (Mathf.Abs(u.z) > 0.0001f) ? (hz / Mathf.Abs(u.z)) : 10000f);
        }


        private static void Clockwork(Arena a)
        {
            a.Begin();
            Shapes.Slab(a, -10.6f, -10.6f, 10.6f, 10.6f, 0f);
            a.Box(new Vector3(-4.5f, 0f, -4.5f), new Vector3(4.5f, 1.2f, 4.5f));
            for (int i = 0; i < 4; i++)
            {
                MapKit.TSlab(a, i, -6.2f, 10.6f, 6.2f, 15f, 0f, 2f);
                MapKit.TSlab(a, i, -4.5f, 33.5f, 4.5f, 40.5f, 0f, 3f);
                float[] array = new float[2] { 30f, 60f };
                foreach (float deg in array)
                {
                    Vector3 vector = Polar(37f, deg, 1.5f);
                    MapKit.TSlab(a, i, vector.x - 2.25f, vector.z - 2.25f, vector.x + 2.25f, vector.z + 2.25f, 1.5f, 2.5f);
                }
                Beam(a, i, 0f, 0f, 4.5f, 3.5f, 30f, 1.5f, 2.25f, 2.25f);
                Beam(a, i, 30f, 1.5f, 2.25f, 2.25f, 60f, 1.5f, 2.25f, 2.25f);
                Beam(a, i, 60f, 1.5f, 2.25f, 2.25f, 90f, 0f, 3.5f, 4.5f);
                Vector3 vector2 = Polar(9.5f, 45f, 0f);
                MapKit.TBox(a, i, new Vector3(vector2.x - 1f, 0f, vector2.z - 1f), new Vector3(vector2.x + 1f, 1.2f, vector2.z + 1f));
            }
            a.End();
        }


        private static void Beam(Arena a, int k, float deg1, float y1, float hx1, float hz1, float deg2, float y2, float hx2, float hz2)
        {
            Vector3 vector = Polar(37f, deg1, y1);
            Vector3 vector2 = Polar(37f, deg2, y2);
            Vector3 vector3 = new Vector3(vector2.x - vector.x, 0f, vector2.z - vector.z);
            Vector3 vector4 = vector3 / vector3.magnitude;
            Vector3 vector5 = vector + vector4 * (ToEdge(vector4, hx1, hz1) - 0.3f);
            Vector3 vector6 = vector2 - vector4 * (ToEdge(vector4, hx2, hz2) - 0.3f);
            MapKit.TRamp(a, k, new Vector3(vector5.x, y1, vector5.z), new Vector3(vector6.x, y2, vector6.z), 1.2f);
        }


        private static Pad[] ClockworkPads()
        {
            List<Pad> list = new List<Pad>();
            for (int i = 0; i < 4; i++)
            {
                list.Add(MapKit.TPad(i, new Vector3(0f, 0f, 34.8f), 0.9f, new Vector3(0f, 20f, -22.44f)));
                Vector3 center = Polar(11.5f, 30f, 0f);
                Vector3 vector = Polar(1f, 30f, 0f);
                list.Add(MapKit.TPad(i, center, 0.8f, new Vector3(vector.x * 23.5f, 18f, vector.z * 23.5f)));
            }
            return list.ToArray();
        }


        private static Mover[] ClockworkMovers()
        {
            List<Mover> list = new List<Mover>();
            float[] array = new float[4] { 18.5f, 22.5f, 26.5f, 30.5f };
            foreach (float num in array)
            {
                float rr2 = num;
                list.Add(new Mover
                {
                    Min = new Vector3(-1.3f, -1.3f, -1.3f),
                    Max = new Vector3(1.3f, -0.3f, 1.3f),
                    At = delegate(double t)
                    {
                        double num4 = Math.PI * 2.0 * t / 60.0;
                        return new Vector3((float)((double)rr2 * Math.Sin(num4)), 0f, (float)((double)rr2 * Math.Cos(num4)));
                    }
                });
            }
            array = new float[3] { 19.5f, 24f, 28.5f };
            foreach (float num2 in array)
            {
                float rr = num2;
                list.Add(new Mover
                {
                    Min = new Vector3(-1.5f, 2.4f, -1.5f),
                    Max = new Vector3(1.5f, 3f, 1.5f),
                    At = delegate(double t)
                    {
                        double num3 = Math.PI * 2.0 * (t / 150.0 + 0.5);
                        return new Vector3((float)((double)rr * Math.Sin(num3)), 0f, (float)((double)rr * Math.Cos(num3)));
                    }
                });
            }
            list.Add(new Mover
            {
                Min = new Vector3(-3f, -7f, -2f),
                Max = new Vector3(3f, -6f, 2f),
                At = (double t) => new Vector3((float)(30.0 * Math.Sin(Math.PI * 2.0 * t / 16.0)), 0f, 0f)
            });
            list.Add(new Mover
            {
                Min = new Vector3(-2f, -7f, -3f),
                Max = new Vector3(2f, -6f, 3f),
                At = (double t) => new Vector3(0f, 0f, (float)(30.0 * Math.Cos(Math.PI * 2.0 * t / 16.0)))
            });
            return list.ToArray();
        }


        private static Stage GalleonStage()
        {
            Stage stage = new Stage();
            stage.Name = "galleon";
            stage.Rec = "large";
            stage.Gun = GunKind.None;
            stage.Half = new Vector3(40f, 20f, 50f);
            stage.Open = true;
            stage.KillY = -20f;
            stage.BlastSide = 64f;
            stage.BlastTop = 56f;
            stage.Spawns = new Vector3[8]
            {
                new Vector3(4.5f, 3f, 28f),
                new Vector3(-4f, 3.5f, -21f),
                new Vector3(-4.5f, 3f, 28f),
                new Vector3(4f, 3.5f, -21f),
                new Vector3(2.5f, 3f, 31.5f),
                new Vector3(-7f, 3.5f, -25.5f),
                new Vector3(-2.5f, 3f, 31.5f),
                new Vector3(7f, 3.5f, -25.5f)
            };
            stage.SpawnOffsets = new Vector3[3]
            {
                new Vector3(0f, 0f, -1.5f),
                Vector3.zero,
                new Vector3(0f, 0f, 1.5f)
            };
            stage.Pads = GalleonPads();
            stage.Movers = GalleonMovers();
            stage.Build = Galleon;
            return stage;
        }


        private static void Galleon(Arena a)
        {
            a.Begin();
            a.Box(new Vector3(-9f, -4f, -18f), new Vector3(9f, 0f, 26f));
            a.Box(new Vector3(-9f, -4f, -36f), new Vector3(9f, 3.5f, -18f));
            a.Box(new Vector3(-9f, -4f, 26f), new Vector3(9f, 3f, 30f));
            a.Box(new Vector3(-6.5f, -3f, 30f), new Vector3(6.5f, 3f, 33f));
            a.Box(new Vector3(-3.5f, -2f, 33f), new Vector3(3.5f, 3f, 36f));
            Shapes.SolidStairs(a, new Vector3(0f, 0f, -12f), new Vector3(0f, 3.5f, -18f), 18f);
            Shapes.SolidStairs(a, new Vector3(0f, 0f, 20f), new Vector3(0f, 3f, 26f), 18f);
            a.Box(new Vector3(-5f, 3.5f, -36f), new Vector3(5f, 7f, -29f));
            Shapes.SolidStairs(a, new Vector3(0f, 3.5f, -23f), new Vector3(0f, 7f, -29f), 10f);
            a.Box(new Vector3(-1f, 0f, 11.5f), new Vector3(1f, 17f, 13.5f));
            a.Box(new Vector3(-3f, 9.4f, 9.5f), new Vector3(3f, 10f, 15.5f));
            a.Box(new Vector3(-8f, 4.5f, 12.2f), new Vector3(8f, 9f, 12.8f));
            a.Box(new Vector3(-1f, 0f, -1f), new Vector3(1f, 21f, 1f));
            a.Box(new Vector3(-3.5f, 12.4f, -3.5f), new Vector3(3.5f, 13f, 3.5f));
            a.Box(new Vector3(-8.5f, 4.5f, -0.3f), new Vector3(8.5f, 12f, 0.3f));
            a.Box(new Vector3(-0.8f, 3.5f, -20.8f), new Vector3(0.8f, 16f, -19.2f));
            a.Box(new Vector3(-2.8f, 10.4f, -22.8f), new Vector3(2.8f, 11f, -17.2f));
            a.Ramp(new Vector3(0f, 3f, 35.5f), new Vector3(0f, 8f, 46f), 1.2f);
            float[] array = new float[3] { -6f, 6f, 17f };
            foreach (float num in array)
            {
                float[] array2 = new float[2] { 1f, -1f };
                foreach (float num2 in array2)
                {
                    a.Box(new Vector3((num2 > 0f) ? 7.4f : (-8.6f), 0f, num - 1f), new Vector3((num2 > 0f) ? 8.6f : (-7.4f), 1.1f, num + 1f));
                }
            }
            a.End();
        }


        private static Pad[] GalleonPads()
        {
            return new Pad[3]
            {
                new Pad
                {
                    Center = new Vector3(0f, 0f, 8f),
                    Half = new Vector2(0.8f, 0.8f),
                    Launch = new Vector3(0f, 25f, -4.94f)
                },
                new Pad
                {
                    Center = new Vector3(0f, 0f, 18.2f),
                    Half = new Vector2(0.6f, 0.6f),
                    Launch = new Vector3(0f, 24f, -3.09f)
                },
                new Pad
                {
                    Center = new Vector3(6f, 3.5f, -19f),
                    Half = new Vector2(0.7f, 0.7f),
                    Launch = new Vector3(-4.05f, 20f, -0.99f)
                }
            };
        }


        private static Mover[] GalleonMovers()
        {
            return new Mover[3]
            {
                new Mover
                {
                    Min = new Vector3(13.5f, -2f, -4.5f),
                    Max = new Vector3(20.5f, -1f, 4.5f),
                    At = (double t) => new Vector3(0f, 0f, (float)(24.0 * Math.Sin(Math.PI * 2.0 * t / 26.0)))
                },
                new Mover
                {
                    Min = new Vector3(-20.5f, -2f, -4.5f),
                    Max = new Vector3(-13.5f, -1f, 4.5f),
                    At = (double t) => new Vector3(0f, 0f, (float)(-24.0 * Math.Sin(Math.PI * 2.0 * t / 26.0)))
                },
                new Mover
                {
                    Min = new Vector3(-3f, -8f, 1.5f),
                    Max = new Vector3(3f, -7f, 6.5f),
                    At = (double t) => new Vector3((float)(30.0 * Math.Sin(Math.PI * 2.0 * t / 22.0)), 0f, 0f)
                }
            };
        }
    }
}
