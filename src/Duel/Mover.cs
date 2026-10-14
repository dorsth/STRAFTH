// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using UnityEngine;

namespace Strafth.Duels
{
    // A moving part of an arena: the space it moves in and where it is at a given time.
    internal sealed class Mover
    {
        public Vector3 Min;

        public Vector3 Max;

        public Func<double, Vector3> At;
    }
}
