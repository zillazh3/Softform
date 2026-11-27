using System.Collections.Generic;
using UnityEngine;

namespace Softform.Core
{
    /// <summary>How the gravity strength follows the breast size parameter (the avatar's own size curve).</summary>
    public sealed class SizeGravityInputs
    {
        public string parameter;        // the avatar's size parameter
        public float defaultValue;      // its value when the avatar loads (the neutral size)
        public float[] thresholds;      // size parameter values, ascending
        public float[] factors;         // gravity factor at each threshold, 0..1 (already divided by AmountScale)
        public float amountScale = 1f;  // the gravity amounts are multiplied by this; the animator factor brings it back down
        public float DefaultFactor => 1f / amountScale;
    }

    public static class SizeGravity
    {
        /// <summary>
        /// Gravity multiplier: <paramref name="small"/> at the smallest size, 1 at the size the avatar loads with,
        /// <paramref name="big"/> at the largest, linear in between. The animator can only weigh an effect between 0 and 1, so the
        /// amounts are built at the largest multiplier and the animator factor is each multiplier divided by it.
        /// Null when nothing would change.
        /// </summary>
        public static SizeGravityInputs Compute(string parameter, float min, float max, float neutral, float small, float big)
        {
            if (string.IsNullOrEmpty(parameter) || max - min < 1e-4f) return null;
            if (Mathf.Abs(small - 1f) < 1e-3f && Mathf.Abs(big - 1f) < 1e-3f) return null;

            float m = Mathf.Max(1f, small, big);
            neutral = Mathf.Clamp(neutral, min, max);
            bool neutralAtMin = neutral - min < 1e-4f, neutralAtMax = max - neutral < 1e-4f;

            var thresholds = new List<float> { min };
            var factors = new List<float> { (neutralAtMin ? 1f : small) / m };
            if (!neutralAtMin && !neutralAtMax)
            {
                thresholds.Add(neutral);
                factors.Add(1f / m);
            }
            thresholds.Add(max);
            factors.Add((neutralAtMax ? 1f : big) / m);

            return new SizeGravityInputs
            {
                parameter = parameter,
                defaultValue = neutral,
                thresholds = thresholds.ToArray(),
                factors = factors.ToArray(),
                amountScale = m,
            };
        }
    }
}
