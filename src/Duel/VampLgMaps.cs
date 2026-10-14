// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using Strafth.AimTrainer;
using UnityEngine;

namespace Strafth.Duels
{
    // Vamp lg 1v1: first to the round limit with the lightning gun on a small platform. Your hits heal you, health
    // over 100 wears off, everyone else spectates.
    internal static class VampLgMaps
    {
        private const float Half = 16f;

        public static readonly ModeDef Def = new ModeDef
        {
            Id = DuelMode.VampLg1v1,
            Name = "vamp lg 1v1",
            Vamp = 1f,
            MaxPlayers = 2,
            KillLimit = 5,
            Rounds = true,
            Beam = true,
            Desc = "first to the round limit with the lightning gun on a small platform. your hits heal you.",
            Tags = new string[4] { "2 players", "spectators", "first to 5-20", "lightning gun" },
            Stages = new Stage[1]
            {
                new Stage
                {
                    Name = "lg platform",
                    Rec = "small",
                    Gun = GunKind.Lightning,
                    Half = new Vector3(17f, 8f, 17f),
                    Open = true,
                    Spawns = new Vector3[2]
                    {
                        new Vector3(0f, 0f, 11f),
                        new Vector3(0f, 0f, -11f)
                    },
                    Build = Platform
                }
            }
        };

        private static void Platform(Arena a)
        {
            a.Begin();
            Shapes.Slab(a, -Half, -Half, Half, Half, 0f);
            a.End();
        }
    }
}
