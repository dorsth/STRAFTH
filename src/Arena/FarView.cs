// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using UnityEngine;

namespace Strafth
{
    // While a multiplayer arena is up, cameras only draw out to 320m: the map far below doesn't need drawing. The
    // game's own view distance comes back when the match ends.
    internal static class FarView
    {
        private const float Far = 320f;

        private struct Was { public float Far; public float[] Layers; public bool Spherical; }

        private static readonly Dictionary<Camera, Was> was = new Dictionary<Camera, Was>();

        private static float[] limited;

        public static void Limit()
        {
            HomeBox.Hide(hide: true);
            if (limited == null)
            {
                limited = new float[32];
                for (int i = 0; i < 32; i++) limited[i] = Far;
            }
            // the cameras into one array kept around: Camera.allCameras makes a new one every call, every frame
            int count = Camera.allCamerasCount;
            if (camBuf.Length < count) camBuf = new Camera[count + 4];
            count = Camera.GetAllCameras(camBuf);
            for (int c = 0; c < count; c++)
            {
                Camera camera = camBuf[c];
                if (!(camera == null) && !(camera.farClipPlane <= Far))
                {
                    if (!was.ContainsKey(camera)) was[camera] = new Was { Far = camera.farClipPlane, Layers = camera.layerCullDistances, Spherical = camera.layerCullSpherical };
                    camera.farClipPlane = Far;
                    camera.layerCullSpherical = true;
                    camera.layerCullDistances = limited;
                }
            }
        }

        private static Camera[] camBuf = new Camera[8];

        public static void Restore()
        {
            System.Array.Clear(camBuf, 0, camBuf.Length);
            HomeBox.Hide(hide: false);
            foreach (KeyValuePair<Camera, Was> wa in was)
            {
                Camera key = wa.Key;
                if (key == null) continue;
                key.farClipPlane = wa.Value.Far;
                if (wa.Value.Layers != null) key.layerCullDistances = wa.Value.Layers;
                key.layerCullSpherical = wa.Value.Spherical;
            }
            was.Clear();
        }
    }
}
