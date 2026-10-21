// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using UnityEngine;

namespace Strafth.AimTrainer
{
    // For the run log: when in each frame your view turned without the mouse. The view is read at four points of
    // every frame and each change between them (other than the game's own mouse look) is put to that part:
    //
    //  0 before Update: physics and network messages, from the frame drawn until this frame's scripts start
    //  1 in Update, before the game's mouse look
    //  2 after the mouse look, until the last LateUpdate
    //  3 after LateUpdate, just before the frame is drawn
    //
    // The game's own code (and the training ar's kick) turns the view in 0 to 2. Added code that waits for the game
    // to finish and then turns the view shows up in 3. Only while a run is going; nothing otherwise.
    internal static class FrameSpots
    {
        // degrees turned in each part since the run log last read them
        public static readonly float[] Bucket = new float[4];
        public static Func<FirstPersonController> Who = () => null;

        private static bool have, looked, installed;
        private static float yaw, pitch;

        public static void Install(GameObject host)
        {
            if (installed) return;
            installed = true;
            host.AddComponent<Early>();
            host.AddComponent<Late>();
            Application.onBeforeRender += () => Mark(3);
        }

        public static void Clear()
        {
            for (int i = 0; i < Bucket.Length; i++) Bucket[i] = 0f;
            have = false;
        }

        // the part that just ended gets the turn since the last point
        private static void Mark(int part)
        {
            try
            {
                FirstPersonController me = Who();
                if (me == null) { have = false; return; }
                float y = me.transform.eulerAngles.y, p = me.rotationX;
                if (have) Bucket[part] += Mathf.Abs(Mathf.DeltaAngle(yaw, y)) + Mathf.Abs(p - pitch);
                yaw = y;
                pitch = p;
                have = true;
            }
            catch { have = false; }
        }

        public static void BeforeMouseLook() { Mark(1); }

        // the mouse look's own turn isn't counted: start again from here
        public static void AfterMouseLook()
        {
            have = false;
            Mark(2);
            looked = true;
        }

        [DefaultExecutionOrder(-32000)]
        private sealed class Early : MonoBehaviour
        {
            private void Update()
            {
                Mark(0);
                looked = false;
            }
        }

        [DefaultExecutionOrder(32000)]
        private sealed class Late : MonoBehaviour
        {
            // without a mouse look this frame, all of Update and LateUpdate counts as part 1
            private void LateUpdate() { Mark(looked ? 2 : 1); }
        }
    }
}
