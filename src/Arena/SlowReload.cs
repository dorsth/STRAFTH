// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using UnityEngine;

namespace Strafth
{
    // A gun whose reload takes longer (see GunTags.SlowerReload) plays its reload animation slower to match.
    internal sealed class SlowReload : MonoBehaviour
    {
        public const float Longer = 1.25f;

        public Weapon Gun;

        private bool slowed;

        private void LateUpdate()
        {
            Animator animator = ((Gun != null) ? Gun.animator : null);
            if (!(animator == null))
            {
                bool isReloading = Gun.isReloading;
                if (isReloading != slowed)
                {
                    slowed = isReloading;
                    animator.speed = (isReloading ? 1f / Longer : 1f);
                }
            }
        }

        private void OnDisable()
        {
            if (slowed && Gun != null && Gun.animator != null)
            {
                Gun.animator.speed = 1f;
            }
            slowed = false;
        }
    }
}
