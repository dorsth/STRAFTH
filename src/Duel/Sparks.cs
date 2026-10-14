// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using UnityEngine;
using UnityEngine.Rendering;

namespace Strafth.Duels
{
    // Hit sparks like Quake Live's lightning gun: while your beam is on someone, small round blurry dots pop out of
    // them just above where it hits, fall and fade within a third of a second. One particle system for all of them, made the
    // first time it's needed; the dot is a tiny soft texture drawn big, which is what makes it look low res.
    internal static class Sparks
    {
        private static ParticleSystem ps;
        private static float nextAt;

        // warm white
        private static readonly Color Tint = new Color(1f, 0.93f, 0.8f, 1f);
        private const float Every = 0.045f;

        public static void Hit(Vector3 at, Vector3 beamDir)
        {
            if (Time.time < nextAt) return;
            nextAt = Time.time + Every;
            if (ps == null && !Make()) return;
            Vector3 back = -beamDir.normalized;
            int n = Random.Range(1, 3);
            for (int i = 0; i < n; i++)
            {
                // out of the body a little above the hit, back toward you and up, then gravity takes it down
                Vector3 v = (back * 1.4f + Random.insideUnitSphere * 1.3f + Vector3.up * Random.Range(1.2f, 2.2f)) * Random.Range(0.8f, 1.15f);
                var e = new ParticleSystem.EmitParams
                {
                    position = at + back * 0.1f + Vector3.up * Random.Range(0.25f, 0.45f) + Random.insideUnitSphere * 0.06f,
                    velocity = v,
                    startSize = Random.Range(0.16f, 0.24f),
                    startLifetime = Random.Range(0.22f, 0.36f),
                    startColor = Tint,
                };
                ps.Emit(e, 1);
            }
        }

        private static bool Make()
        {
            Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (sh == null) return false;
            var go = new GameObject("ST_Sparks");
            Object.DontDestroyOnLoad(go);
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            // always playing (nothing is emitted on its own), so the dots handed to it move and fade
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 256;
            main.gravityModifier = 1.5f;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            // they fade out toward the end
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.45f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0.55f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.material = new Material(sh) { mainTexture = Dot() };
            ps.Play();
            return true;
        }

        // an 8 by 8 soft round dot that fades from the middle out (bell shaped), smoothed when drawn so it comes out
        // blurry and a bit low res
        private static Texture2D Dot()
        {
            const int n = 8;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "ST_SparkDot" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d2 = dx * dx + dy * dy;
                    float a = Mathf.Exp(-3.2f * d2) * Mathf.Clamp01(1f - Mathf.Sqrt(d2));
                    px[y * n + x] = new Color(1f, 1f, 1f, 0.9f * a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            Object.DontDestroyOnLoad(tex);
            return tex;
        }
    }
}
