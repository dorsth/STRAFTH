// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using UnityEngine;

namespace Strafth.Duels
{
    // Spawn protection you can see: two glowing rings around a player who can't be hit yet, one at the feet and
    // one at the chest, pulsing and fading out as it runs out.
    internal sealed class Shields
    {
        private sealed class Ring { public Transform Root; public LineRenderer[] Lines; public float Until,Length; }

        private readonly Dictionary<ulong, Ring> rings = new Dictionary<ulong, Ring>();
        // protection given while their body wasn't found on this side yet: the rings go on as soon as it is
        private readonly Dictionary<ulong, KeyValuePair<float, float>> waiting = new Dictionary<ulong, KeyValuePair<float, float>>();
        private static Material mat;

        public void Give(ulong id, float seconds, FirstPersonController body)
        {
            Ring r;
            waiting.Remove(id);
            if (seconds <= 0f)
            {
                if (rings.TryGetValue(id, out r)) { if (r.Root != null) Object.Destroy(r.Root.gameObject); rings.Remove(id); }
                return;
            }
            if (body == null) { waiting[id] = new KeyValuePair<float, float>(Time.time + seconds, seconds); return; }
            Put(id, body, Time.time + seconds, seconds);
        }

        private void Put(ulong id, FirstPersonController body, float until, float length)
        {
            Ring r;
            try
            {
                if (!rings.TryGetValue(id, out r) || r.Root == null) { r = Make(body.transform); rings[id] = r; }
                else if (r.Root.parent != body.transform) r.Root.SetParent(body.transform, false);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Spawn protection rings: " + e.Message); return; }
            r.Until = until;
            r.Length = length;
            r.Root.localPosition = Vector3.zero;
            r.Root.gameObject.SetActive(true);
        }

        // still protected, as far as this side knows
        public bool Has(ulong id)
        {
            Ring r;
            return rings.TryGetValue(id, out r) && r.Root != null && Time.time < r.Until;
        }

        private readonly List<ulong> waitingIds = new List<ulong>();

        public void Tick()
        {
            if (waiting.Count > 0)
            {
                waitingIds.Clear();
                waitingIds.AddRange(waiting.Keys);
                foreach (var id in waitingIds)
                {
                    var w = waiting[id];
                    if (Time.time >= w.Key) { waiting.Remove(id); continue; }
                    var body = Game.PlayerOf(id);
                    if (body == null) continue;
                    waiting.Remove(id);
                    Put(id, body, w.Key, w.Value);
                }
            }
            if (rings.Count == 0) return;
            List<ulong> done = null;
            foreach (var kv in rings)
            {
                var r = kv.Value;
                if (r.Root == null || Time.time >= r.Until)
                {
                    if (r.Root != null) Object.Destroy(r.Root.gameObject);
                    (done ?? (done = new List<ulong>())).Add(kv.Key);
                    continue;
                }
                float left = (r.Until - Time.time) / Mathf.Max(0.01f, r.Length);
                float a = (0.7f + 0.3f * Mathf.Sin(Time.time * 12f)) * Mathf.Clamp01(left * 2f + 0.35f);
                var c = UI.A(UI.Txt, a);
                foreach (var l in r.Lines) { l.startColor = c; l.endColor = c; }
                r.Root.localRotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
            }
            if (done != null) foreach (var id in done) rings.Remove(id);
        }

        public void Clear()
        {
            foreach (var r in rings.Values) if (r.Root != null) Object.Destroy(r.Root.gameObject);
            rings.Clear();
            waiting.Clear();
        }

        // the line material, for the double jump's puff too
        public static Material LineMaterial()
        {
            if (mat == null) MakeMaterial();
            return mat;
        }

        private static void MakeMaterial()
        {
            {
                // a shader that's surely in the game: the sprite one takes the line's colors, the others get white
                Shader sh = null;
                foreach (var n in new[] { "Sprites/Default", "UI/Default", "Unlit/Color", "Legacy Shaders/Particles/Alpha Blended", "Standard" })
                    if ((sh = Shader.Find(n)) != null) break;
                if (sh == null) throw new System.Exception("no shader for the rings");
                mat = new Material(sh) { color = Color.white };
                Object.DontDestroyOnLoad(mat);
            }
        }

        private static Ring Make(Transform body)
        {
            if (mat == null) MakeMaterial();
            var root = new GameObject("ST_Shield").transform;
            root.SetParent(body, false);
            var lines = new LineRenderer[2];
            float[] heights = { 0.12f, 1.15f };
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("ring");
                go.transform.SetParent(root, false);
                var l = go.AddComponent<LineRenderer>();
                l.sharedMaterial = mat;
                l.useWorldSpace = false;
                l.loop = true;
                l.widthMultiplier = 0.09f;
                l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                l.receiveShadows = false;
                const int n = 40;
                l.positionCount = n;
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)n * Mathf.PI * 2f;
                    l.SetPosition(k, new Vector3(Mathf.Cos(t) * 0.75f, heights[i], Mathf.Sin(t) * 0.75f));
                }
                lines[i] = l;
            }
            return new Ring { Root = root, Lines = lines };
        }
    }
}
