using System.Globalization;
using UnityEngine;

namespace Strafth
{
    // The countdown before an aim trainer run or a route: whole seconds ("3"), or with "countdown hundredths" on the
    // seconds big and the hundredths after them smaller ("2.47"). Every digit as wide as the others, so the number
    // stays put while it counts down.
    internal static class CountText
    {
        // what's shown, as a number that changes when the text does: seconds, or hundredths with the setting on
        // (whole seconds come out as their own range, so turning the setting on or off mid countdown redraws it)
        public static int Units(float left)
        {
            if (Cfg.CountdownHundredths.Value) return Mathf.CeilToInt(left * 100f);
            return -Mathf.CeilToInt(left);
        }

        public static string Of(int units)
        {
            if (units <= 0) return "<mspace=0.6em>" + (-units).ToString(CultureInfo.InvariantCulture) + "</mspace>";
            return "<mspace=0.6em>" + (units / 100).ToString(CultureInfo.InvariantCulture) + "</mspace><size=45%>.<mspace=0.6em>" + (units % 100).ToString("00", CultureInfo.InvariantCulture) + "</mspace></size>";
        }
    }
}
