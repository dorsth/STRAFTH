// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Strafth
{
    // While a STRAFTH map is up (any arena with its own light): a flat, even fill light and only the arena's own sun,
    // the game map's suns switched off, so every surface is lit the same way wherever it stands and closed rooms
    // aren't dark. The map's own lighting comes back once you're out.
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

        // the game map's suns switched off while a STRAFTH map is up
        private static readonly List<Light> suns = new List<Light>();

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
                suns.Clear();
                foreach (var l in Object.FindObjectsOfType<Light>())
                {
                    if (l == null || !l.enabled || l.type != LightType.Directional) continue;
                    if (l.gameObject.name.StartsWith("ST_", System.StringComparison.Ordinal)) continue;
                    l.enabled = false;
                    suns.Add(l);
                }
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
                foreach (var l in suns) if (l != null) l.enabled = true;
                suns.Clear();
            }
        }
    }
}
