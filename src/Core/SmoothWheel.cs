// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Strafth
{
    // Mouse wheel scrolling for a menu list or page: the list moves right away by exactly how far the wheel turned
    // (a small step per notch, finer with a precise wheel or a touchpad), no animation in between. The bar still
    // drags as before.
    internal sealed class SmoothWheel : MonoBehaviour, IScrollHandler, IEventSystemHandler
    {
        // how far one notch of the wheel moves the list
        private const float PerNotch = 40f;

        private ScrollRect scroll;

        public void Init(ScrollRect sr)
        {
            scroll = sr;
            // the scroll rect's own wheel handling off, this does it instead
            sr.scrollSensitivity = 0f;
        }

        public void OnScroll(PointerEventData e)
        {
            if (scroll == null || scroll.content == null || scroll.viewport == null) return;
            float most = Mathf.Max(0f, scroll.content.rect.height - scroll.viewport.rect.height);
            var pos = scroll.content.anchoredPosition;
            pos.y = Mathf.Clamp(pos.y - e.scrollDelta.y * PerNotch, 0f, most);
            scroll.content.anchoredPosition = pos;
        }
    }
}
