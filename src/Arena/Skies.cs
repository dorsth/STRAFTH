// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using UnityEngine;
using System;

namespace Strafth
{
    // A fixed set of skies made in code, the same for everyone. Uses the procedural sky shader when the game has it,
    // otherwise a drawn gradient.
    internal static class Skies
    {
        private sealed class Preset
        {
            public string Name;
            public float Exposure,Atmosphere;
            public Color Tint,Ground,Top,Horizon,Bottom;


            public bool Clouds;


            public bool Dark;
        }

        private static readonly Preset[] all = new Preset[7]
        {
            new Preset
            {
                Name = "clear day",
                Exposure = 1.3f,
                Atmosphere = 1f,
                Tint = new Color(0.5f, 0.55f, 0.6f),
                Ground = new Color(0.37f, 0.35f, 0.33f),
                Top = new Color(0.28f, 0.5f, 0.85f),
                Horizon = new Color(0.75f, 0.85f, 0.95f),
                Bottom = new Color(0.35f, 0.34f, 0.32f)
            },
            new Preset
            {
                Name = "sunset",
                Exposure = 1f,
                Atmosphere = 2.4f,
                Tint = new Color(0.85f, 0.5f, 0.4f),
                Ground = new Color(0.3f, 0.25f, 0.24f),
                Top = new Color(0.25f, 0.25f, 0.5f),
                Horizon = new Color(0.98f, 0.55f, 0.3f),
                Bottom = new Color(0.22f, 0.17f, 0.16f)
            },
            new Preset
            {
                Name = "overcast",
                Exposure = 0.9f,
                Atmosphere = 0.4f,
                Tint = new Color(0.55f, 0.55f, 0.55f),
                Ground = new Color(0.3f, 0.3f, 0.3f),
                Top = new Color(0.55f, 0.57f, 0.6f),
                Horizon = new Color(0.72f, 0.73f, 0.74f),
                Bottom = new Color(0.3f, 0.3f, 0.3f)
            },
            new Preset
            {
                Name = "night",
                Exposure = 0.15f,
                Atmosphere = 0.6f,
                Tint = new Color(0.2f, 0.25f, 0.4f),
                Ground = new Color(0.08f, 0.08f, 0.1f),
                Top = new Color(0.02f, 0.03f, 0.07f),
                Horizon = new Color(0.1f, 0.13f, 0.22f),
                Bottom = new Color(0.04f, 0.04f, 0.05f)
            },
            new Preset
            {
                Name = "hazy clouds",
                Clouds = true
            },
            new Preset
            {
                Name = "dark clouds",
                Clouds = true,
                Dark = true
            },
            new Preset
            {
                Name = "blackout",
                Exposure = 0f,
                Atmosphere = 0f,
                Tint = Color.black,
                Ground = Color.black,
                Top = Color.black,
                Horizon = Color.black,
                Bottom = Color.black
            }
        };

        private static readonly Dictionary<string, Material> made = new Dictionary<string, Material>();
        private static Material original;
        private static bool changed,logged;

        public static List<string> Names()
        {
            var l = new List<string>();
            foreach (var p in all) l.Add(p.Name);
            return l;
        }

        private static Material Make(Preset p)
        {
            if (made.TryGetValue(p.Name, out var value) && value != null)
            {
                return value;
            }
            string texName = null;
            Shader shader = Shader.Find("Skybox/6 Sided");
            if (shader != null && shader.isSupported)
            {
                value = new Material(shader);
                if (p.Clouds)
                {
                    Hazy.Fill(value, p.Dark);
                }
                else
                {
                    Preset preset = p;
                    Hazy.Cube(value, (Vector3 d) => Toward(preset, d), 128);
                }
                texName = "6 sided";
            }
            else
            {
                Shader shader2 = Shader.Find("Skybox/Panoramic");
                Shader shader3 = Shader.Find("Skybox/Procedural");
                if (shader2 != null && shader2.isSupported)
                {
                    value = new Material(shader2);
                    value.SetTexture("_MainTex", Gradient(p, 256, 128));
                    texName = "panoramic";
                }
                else
                {
                    if (!(shader3 != null) || !shader3.isSupported)
                    {
                        return null;
                    }
                    value = new Material(shader3);
                    value.SetFloat("_Exposure", p.Exposure);
                    value.SetFloat("_AtmosphereThickness", p.Atmosphere);
                    value.SetColor("_SkyTint", p.Tint);
                    value.SetColor("_GroundColor", p.Ground);
                    texName = "procedural";
                }
            }
            if (!logged)
            {
                logged = true;
                Plugin.Log.LogInfo("Skies: " + texName);
            }
            value.name = "AT_Sky";
            UnityEngine.Object.DontDestroyOnLoad(value);
            made[p.Name] = value;
            return value;
        }

        private static Texture2D Gradient(Preset p, int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                wrapMode = TextureWrapMode.Clamp
            };
            for (int i = 0; i < h; i++)
            {
                float f = ((float)i / (float)(h - 1) - 0.5f) * MathF.PI;
                Color col = Toward(p, new Vector3(0f, Mathf.Sin(f), Mathf.Cos(f)));
                for (int j = 0; j < w; j++)
                {
                    tex.SetPixel(j, i, col);
                }
            }
            tex.Apply();
            UnityEngine.Object.DontDestroyOnLoad(tex);
            return tex;
        }

        public static void Apply(string name)
        {
            if (!changed) { original = RenderSettings.skybox; changed = true; }
            // an unknown name (like the old "map default") gets the first sky, clear day
            Material want = null;
            foreach (var p in all) if (p.Name == name) { want = Make(p); break; }
            if (want == null) want = Make(all[0]);
            if (want == null) want = original;
            // the same sky again (a restart): lighting from it is already worked out, doing it again costs a frame
            if (RenderSettings.skybox == want) return;
            RenderSettings.skybox = want;
            try { DynamicGI.UpdateEnvironment(); } catch { }
        }

        public static void Restore()
        {
            if (!changed) return;
            changed = false;
            RenderSettings.skybox = original;
            try { DynamicGI.UpdateEnvironment(); } catch { }
        }

        public static void Forget() { changed = false; original = null; }


        private static Color Toward(Preset p, Vector3 d)
        {
            float t = Mathf.Pow(Mathf.Clamp01((Mathf.Sqrt(d.y * d.y + 0.0036f) - 0.06f) / 0.94f), 0.55f);
            Color result = ((d.y >= 0f) ? Color.Lerp(p.Horizon, p.Top, t) : Color.Lerp(p.Horizon, Color.Lerp(p.Top, p.Bottom, 0.3f), t));
            result.a = 1f;
            return result;
        }
    }
}
