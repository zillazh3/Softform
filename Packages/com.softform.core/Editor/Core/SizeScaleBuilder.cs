using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Softform.Core
{
    /// <summary>A collider or receiver that follows the size parameter. A receiver sits <c>fraction x radius</c> away from the breast centre along <c>direction</c> (world); a collider has fraction 0.</summary>
    internal sealed class SizeFollower
    {
        public Transform transform;
        public bool left;
        public Vector3 direction;
        public float fraction;
        public bool keepPosition; // only scale (a holder that is not a child of the region's bone, such as a thigh capsule)
        public bool hit;          // the slap (Hit) receiver: follows its own radius and centre (Hit offset, Hit radius), not the collider's
        public bool touch;        // the touch (and mutual) receiver: follows its own radius and centre (Touch offset, Touch radius)
        public bool physBone;     // a PhysBone chain root: scaled by the size blendshapes' PhysBone multiplier (Manual radius) instead of the collider's growth
    }

    /// <summary>One transform that follows the size parameter: its local scale and position at each key of the parameter.</summary>
    internal sealed class SizeScaleTarget
    {
        public Transform transform;
        public Vector3 baseScale;
        public float[] ratios;      // per key: fitted radius at the key / fitted radius at the value the avatar loads with
        public Vector3[] positions; // per key: local position at the key
    }

    /// <summary>What the animator needs to move and scale the breast colliders and touch receivers with the avatar's own size parameter.</summary>
    internal sealed class SizeScaleInputs
    {
        public string parameter;
        public float defaultValue;
        public float[] thresholds;
        public readonly List<SizeScaleTarget> targets = new List<SizeScaleTarget>();
    }

    /// <summary>
    /// When the avatar changes the breast size with a parameter, the collider and the touch receiver of each side are scaled by the
    /// same factor the fitted radius changes and moved by the same amount the fitted centre moves (the manual offsets of each size
    /// blendshape included), so the build matches the editor preview. A PhysBone's own radius cannot be animated on an avatar, so the
    /// glutes module follows the scale of each chain's root proxy instead (a PhysBone's radius is multiplied by the scale of its transforms).
    /// </summary>
    internal static class SizeScaleBuilder
    {
        const float Tolerance = 1e-3f;

        /// <param name="layout">The layout built for the size the avatar loads with.</param>
        /// <param name="followers">Breast colliders and per-side touch receivers.</param>
        internal static SizeScaleInputs Build(SoftformRegion b, BreastPlan plan, BreastLayout layout, IEnumerable<SizeFollower> followers)
        {
            var source = layout.source;
            if (!source.Found) return null;

            // The sample points are the avatar's size keys plus the extra points where the fit is not linear between two keys.
            var keyLayouts = layout.samplePoints.Select(p => BreastLayout.Compute(b, plan, p)).ToList();
            return Build(layout, keyLayouts, followers);
        }

        /// <summary>
        /// The same, from layouts that are already computed: <paramref name="keyLayouts"/> holds one layout per sample point of
        /// <paramref name="layout"/> (the glutes module builds them without a breast plan).
        /// </summary>
        internal static SizeScaleInputs Build(BreastLayout layout, IList<BreastLayout> keyLayouts, IEnumerable<SizeFollower> followers)
        {
            var source = layout.source;
            if (!source.Found || keyLayouts == null) return null;
            var inputs = new SizeScaleInputs
            {
                parameter = source.parameter,
                defaultValue = source.defaultValue,
                thresholds = layout.samplePoints.ToArray(),
            };

            foreach (var follower in followers)
            {
                var t = follower.transform;
                bool left = follower.left;
                var reference = left ? layout.left : layout.right;
                if (reference == null || reference.fitRadius <= 1e-5f) continue;

                var inverse = Quaternion.Inverse(reference.bone.rotation);
                var ratios = new float[keyLayouts.Count];
                var positions = new Vector3[keyLayouts.Count];
                for (int k = 0; k < keyLayouts.Count; k++)
                {
                    var side = left ? keyLayouts[k].left : keyLayouts[k].right;
                    ratios[k] = side.fitRadius / reference.fitRadius;
                    if (follower.physBone && reference.pbScale > 1e-5f) ratios[k] = side.pbScale / reference.pbScale;

                    if (follower.touch)
                    {
                        ratios[k] = reference.TouchVolumeRadius > 1e-5f ? side.TouchVolumeRadius / reference.TouchVolumeRadius : 1f;
                        var move = side.TouchCenter(follower.direction) - reference.TouchCenter(follower.direction);
                        positions[k] = t.localPosition + (inverse * move) * reference.ToLocal(1f);
                        continue;
                    }

                    if (follower.hit)
                    {
                        // the Hit volume has its own radius, offset and size per blendshape state
                        ratios[k] = reference.HitRadius > 1e-5f ? side.HitRadius / reference.HitRadius : 1f;
                        var move = side.HitCenter(follower.direction) - reference.HitCenter(follower.direction);
                        positions[k] = t.localPosition + (inverse * move) * reference.ToLocal(1f);
                        continue;
                    }

                    if (follower.keepPosition)
                    {
                        positions[k] = t.localPosition;
                        continue;
                    }
                    // bone frame (meters) -> the bone's local units, the holder's parent space
                    var delta = side.center - reference.center;
                    // a receiver sits a fraction of the radius away from the centre, on the side the hand comes from
                    delta += inverse * (follower.direction * (follower.fraction * (side.fitRadius - reference.fitRadius)));
                    positions[k] = t.localPosition + delta * reference.ToLocal(1f);
                }
                inputs.targets.Add(new SizeScaleTarget { transform = t, baseScale = t.localScale, ratios = ratios, positions = positions });
            }

            bool changes = inputs.targets.Any(t => t.ratios.Any(r => Mathf.Abs(r - 1f) > Tolerance)
                || t.positions.Any(p => (p - t.transform.localPosition).sqrMagnitude > Tolerance * Tolerance * 0.01f));
            return changes ? inputs : null;
        }
    }
}
