using System.Collections.Generic;
using UnityEngine;

namespace Softform.Core
{
    /// <summary>Breast size measured from the real bone chains. Sizes contacts and the PhysBone radius.</summary>
    public static class BreastMetrics
    {
        /// <summary>Length of a bone chain: the sum of the distances from the base bone to the last one.</summary>
        public static float ChainLength(List<Transform> chain)
        {
            float total = 0f;
            for (int i = 1; i < chain.Count; i++) total += Vector3.Distance(chain[i - 1].position, chain[i].position);
            return total;
        }

        /// <summary>Mean chain length of the assigned sides, or 0 when none is assigned.</summary>
        public static float MeanChainLength(List<Transform> left, List<Transform> right)
        {
            float total = 0f;
            int sides = 0;
            if (left != null) { total += ChainLength(left); sides++; }
            if (right != null) { total += ChainLength(right); sides++; }
            return sides == 0 ? 0f : total / sides;
        }
    }
}
