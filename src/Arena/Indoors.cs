// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Strafth
{
    // Flat, even light while you're in an arena with a ceiling, so closed rooms aren't dark. The map's own lighting
    // comes back once you're out.
    internal static class Indoors
    {
        private static readonly Color Ambient = new Color(0.5f, 0.5f, 0.52f);

        private static readonly HashSet<Arena> rooms = new HashSet<Arena>();

        private static bool saved;

        private static AmbientMode mode;

        private static Color light;

        private static float intensity;

        private static SphericalHarmonicsL2 probe;

        private static int scene;

        public static void Set(Arena room, bool roofed)
        {
            if (!(roofed ? rooms.Add(room) : rooms.Remove(room)))
            {
                return;
            }
            if (rooms.Count > 0 && !saved)
            {
                saved = true;
                scene = SceneManager.GetActiveScene().handle;
                mode = RenderSettings.ambientMode;
                light = RenderSettings.ambientLight;
                intensity = RenderSettings.ambientIntensity;
                probe = RenderSettings.ambientProbe;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = Ambient;
                RenderSettings.ambientIntensity = 1f;
                SphericalHarmonicsL2 ambientProbe = default(SphericalHarmonicsL2);
                ambientProbe.AddAmbientLight(Ambient);
                RenderSettings.ambientProbe = ambientProbe;
            }
            else if (rooms.Count == 0 && saved)
            {
                saved = false;
                if (SceneManager.GetActiveScene().handle == scene)
                {
                    RenderSettings.ambientMode = mode;
                    RenderSettings.ambientLight = light;
                    RenderSettings.ambientIntensity = intensity;
                    RenderSettings.ambientProbe = probe;
                }
            }
        }
    }
}
