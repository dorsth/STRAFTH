// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Strafth
{
    // Mouse wheel scrolling for a menu list or page: a small, even step per notch whatever Windows' "lines per
    // notch" is set to, glided over a few frames so it moves continuously without lagging behind the wheel.
    // Touchpads and free spinning wheels send smaller amounts and move by just that much. The bar still drags.
    internal sealed class SmoothWheel : MonoBehaviour, IScrollHandler, IEventSystemHandler
    {
        // how far one notch moves the list (about a row), and how quickly it eases in (most of the way in about
        // 150 ms): quick spins add up into one glide
        private const float PerNotch = 50f, Rate = 15f;

        private ScrollRect scroll;
        private float target;
        private bool gliding;
        // where the glide really is (the list itself sits on the nearest whole pixel)
        private float exact,lastSet;
        private bool placed;

        public void Init(ScrollRect sr)
        {
            scroll = sr;
            // the scroll rect's own wheel handling off, this does it instead
            sr.scrollSensitivity = 0f;
        }

        private float Most()
        {
            if (scroll == null || scroll.content == null || scroll.viewport == null) return 0f;
            return Mathf.Max(0f, scroll.content.rect.height - scroll.viewport.rect.height);
        }

        public void OnScroll(PointerEventData e)
        {
            if (scroll == null || scroll.content == null) return;
            float d = e.scrollDelta.y;
            // a notch reads as 1, 3 or 120 depending on the system: each notch is one step
            if (Mathf.Abs(d) >= 1f) d = Mathf.Sign(d);
            if (!gliding) { target = exact = scroll.content.anchoredPosition.y; placed = false; }
            target = Mathf.Clamp(target - d * PerNotch, 0f, Most());
            gliding = true;
        }

        private void Update()
        {
            if (!gliding || scroll == null || scroll.content == null) return;
            var pos = scroll.content.anchoredPosition;
            // something else moved the list since last frame (the scroll rect holding it at the end, or the bar
            // being dragged): stop there instead of pulling against it, which made the rows shake at the bottom
            if (placed && Mathf.Abs(pos.y - lastSet) > 0.5f) { gliding = false; placed = false; return; }
            float next = Mathf.Lerp(exact, target, 1f - Mathf.Exp(-Rate * Time.unscaledDeltaTime));
            if (Mathf.Abs(next - target) < 0.1f) { next = target; gliding = false; }
            // kept on whole screen pixels while it glides: in between, each row's text and lines land on a different
            // part of a pixel every frame and look like they shake
            var c = scroll.content.GetComponentInParent<Canvas>();
            float k = c != null && c.rootCanvas.scaleFactor > 0f ? c.rootCanvas.scaleFactor : 1f;
            exact = next;
            float y = Mathf.Round(next * k) / k;
            // through the scroll rect's own position, so it and its bar agree on where the list is: set directly,
            // the bar's next update put the list back a fraction of a pixel, and the two pulled it back and forth
            float most = Most();
            if (most > 0f) scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(y / most);
            else { pos.y = 0f; scroll.content.anchoredPosition = pos; }
            lastSet = scroll.content.anchoredPosition.y;
            placed = gliding;
        }
    }
}
