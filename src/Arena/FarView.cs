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

        private static readonly Dictionary<Camera, float> was = new Dictionary<Camera, float>();

        private static readonly Dictionary<Camera, float[]> wasLayers = new Dictionary<Camera, float[]>();

        private static readonly Dictionary<Camera, bool> wasSpherical = new Dictionary<Camera, bool>();

        private static float[] limited;

        public static void Limit()
        {
            HomeBox.Hide(hide: true);
            if (limited == null)
            {
                limited = new float[32];
                for (int i = 0; i < 32; i++)
                {
                    limited[i] = Far;
                }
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
                    if (!was.ContainsKey(camera))
                    {
                        was[camera] = camera.farClipPlane;
                        wasLayers[camera] = camera.layerCullDistances;
                        wasSpherical[camera] = camera.layerCullSpherical;
                    }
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
            foreach (KeyValuePair<Camera, float> wa in was)
            {
                Camera key = wa.Key;
                if (!(key == null))
                {
                    key.farClipPlane = wa.Value;
                    if (wasLayers.TryGetValue(key, out var value) && value != null)
                    {
                        key.layerCullDistances = value;
                    }
                    if (wasSpherical.TryGetValue(key, out var spherical))
                    {
                        key.layerCullSpherical = spherical;
                    }
                }
            }
            was.Clear();
            wasLayers.Clear();
            wasSpherical.Clear();
        }
    }
}
