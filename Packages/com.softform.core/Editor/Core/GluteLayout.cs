using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Softform.Core
{
    /// <summary>
    /// The glute shapes. They come from the same <see cref="BreastLayout"/> the breast module uses: in Manual mode (the default) the shape is the
    /// radius, stretch, offset and size set on the component, in AutoDetect mode (experimental) it is measured from the body mesh, and the avatar's
    /// size slider and the per-blendshape adjustments follow the same rules. This only adds what the glute builders need on top: the shape at each
    /// size key and how much the glute can grow.
    /// </summary>
    internal static class GluteLayout
    {
        /// <summary>The layout for the size the avatar loads with, and one per sample point of the size parameter (null when the size is not driven).</summary>
        internal sealed class Result
        {
            public BreastLayout layout;
            public List<BreastLayout> keyLayouts;
            public float maxGrowthLeft = 1f, maxGrowthRight = 1f;
        }

        /// <summary>Forgets the measurement and the detected size source (the breast layout owns the cache).</summary>
        internal static void ClearCache(SoftformRegion g) => BreastLayout.ClearCache(g);

        /// <summary>Largest size ratio of a side over the size keys (1 when the size is not driven or never grows).</summary>
        internal static float MaxGrowth(SoftformGlutes g, bool left)
        {
            var result = Get(g);
            return result == null ? 1f : left ? result.maxGrowthLeft : result.maxGrowthRight;
        }

        /// <summary>The layout of the component, or null when a chain cannot be resolved. The mesh measurement is cached by <see cref="BreastLayout"/>.</summary>
        internal static Result Get(SoftformGlutes g)
        {
            var plan = BreastPlan.CreateGlutes(g, out _);
            return plan == null ? null : Compute(g, plan);
        }

        internal static Result Compute(SoftformGlutes g, BreastPlan plan)
        {
            var layout = BreastLayout.Compute(g, plan);
            var result = new Result { layout = layout };
            if (!layout.source.Found) return result;

            result.keyLayouts = layout.samplePoints.Select(p => BreastLayout.Compute(g, plan, p)).ToList();
            foreach (var k in result.keyLayouts)
            {
                if (k.left != null && layout.left != null) result.maxGrowthLeft = Mathf.Max(result.maxGrowthLeft, k.left.fitRadius / layout.left.fitRadius);
                if (k.right != null && layout.right != null) result.maxGrowthRight = Mathf.Max(result.maxGrowthRight, k.right.fitRadius / layout.right.fitRadius);
            }
            return result;
        }
    }
}
