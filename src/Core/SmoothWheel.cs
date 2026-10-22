// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Strafth
{
    // Smooth mouse wheel scrolling for a menu list or page: each notch sets where it's going and the list glides
    // there over a moment, instead of jumping a row at a time. Dragging the bar still works as before.
    internal sealed class SmoothWheel : MonoBehaviour, IScrollHandler, IEventSystemHandler
    {
        // how far one notch of the wheel goes, and how quickly it glides there (higher is snappier)
        private const float PerNotch = 90f, Rate = 16f;

        private ScrollRect scroll;
        private float target;
        private bool gliding;

        public void Init(ScrollRect sr)
        {
            scroll = sr;
            // the scroll rect's own wheel steps off, this does it instead
            sr.scrollSensitivity = 0f;
            target = sr.content != null ? sr.content.anchoredPosition.y : 0f;
        }

        private float Most()
        {
            if (scroll == null || scroll.content == null || scroll.viewport == null) return 0f;
            return Mathf.Max(0f, scroll.content.rect.height - scroll.viewport.rect.height);
        }

        public void OnScroll(PointerEventData e)
        {
            if (scroll == null || scroll.content == null) return;
            float now = scroll.content.anchoredPosition.y;
            if (!gliding) target = now;
            target = Mathf.Clamp(target - e.scrollDelta.y * PerNotch, 0f, Most());
            gliding = true;
        }

        private void Update()
        {
            if (!gliding || scroll == null || scroll.content == null) return;
            var pos = scroll.content.anchoredPosition;
            float next = Mathf.Lerp(pos.y, target, 1f - Mathf.Exp(-Rate * Time.unscaledDeltaTime));
            if (Mathf.Abs(next - target) < 0.5f) { next = target; gliding = false; }
            pos.y = next;
            scroll.content.anchoredPosition = pos;
        }
    }
}
