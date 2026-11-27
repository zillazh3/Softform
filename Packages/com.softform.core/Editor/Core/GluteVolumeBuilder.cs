using System.Collections.Generic;
using nadena.dev.ndmf;
using UnityEditor;
using UnityEngine;

namespace Softform.Core
{
    /// <summary>What the glute volume effect needs in the animator.</summary>
    internal sealed class VolumeAnimatorInputs
    {
        /// <summary>
        /// Per side: the PhysBone's _Angle output, the same output of the "others can grab" variant (null without it), the raw 0..1 value written
        /// from it, and the angle value that counts as 1.
        /// </summary>
        public readonly List<(string angle, string grabAngle, string raw, float full)> ramps = new List<(string, string, string, float)>();
        /// <summary>The raw value smoothed with separate attack and release.</summary>
        public readonly List<SmoothDef> smoothing = new List<SmoothDef>();
        /// <summary>Squash and spread per side (scale and position deltas on the glute bone, plus the optional blendshapes), weighted by the smoothed value.</summary>
        public readonly List<EffectDef> effects = new List<EffectDef>();
        /// <summary>Animator floats written at runtime (raw, smoothed and the smoothing helpers), default 0.</summary>
        public readonly List<string> floats = new List<string>();
    }

    /// <summary>
    /// Volume that follows how far a glute is displaced. A harder hit, a landing or a thigh pushing it while sitting raises the PhysBone's
    /// <c>_Angle</c> output; that is turned into a squash (the bone's scale, volume preserving) and a spread (outward shift), which ease back as the
    /// PhysBone settles. No seated detector and no synced parameter.
    /// </summary>
    internal static class GluteVolumeBuilder
    {
        const float SquashScale = 0.25f;        // s = 1 - 0.25 x Squash at full displacement
        const float SpreadOfHeight = 0.025f;    // outward shift at full displacement, as a fraction of avatar height
        const float FullAtFractionOfLimit = 0.5f; // the effect is complete when the glute has moved half of its PhysBone limit

        /// <param name="sides">Per assigned side: the real glute bone, whether it is the left one, its PhysBone parameter prefix and the prefix of the grab variant (null = none).</param>
        /// <returns>The inputs, or null when both Squash and Spread are 0.</returns>
        internal static VolumeAnimatorInputs Build(BuildContext ctx, SoftformGlutes g, List<(Transform bone, bool left, string prefix, string grabPrefix)> sides)
        {
            if (g.volumeSquash <= 0f && g.volumeSpread <= 0f) return null;

            var v = new VolumeAnimatorInputs();
            var root = ctx.AvatarRootTransform;
            float height = GravityBuilder.AvatarHeight(ctx);
            var up = root.up;
            var leftDirection = root.right; // the character's left is +X when it faces +Z
            float squash = Mathf.Max(0.2f, 1f - SquashScale * g.volumeSquash);
            float attack = PostureLayout.SmoothingFactor(g.volumeAttackSeconds);
            float release = PostureLayout.SmoothingFactor(g.volumeReleaseSeconds);

            foreach (var (bone, left, prefix, grabPrefix) in sides)
            {
                string side = left ? "L" : "R";
                var data = g.DataFor(left);
                float limit = Mathf.Max(data.maxPitch, data.maxYaw, 1f); // degrees; _Angle is normalized to 180 degrees
                string raw = $"GP/Vol/{side}/Raw";
                var smooth = new SmoothDef { input = raw, output = $"GP/Vol/{side}", attack = attack, release = release };
                v.ramps.Add((prefix + "_Angle", grabPrefix == null ? null : grabPrefix + "_Angle", raw, FullAtFractionOfLimit * limit / 180f));
                v.smoothing.Add(smooth);
                v.floats.AddRange(new[] { raw, smooth.output, smooth.DiffParam, smooth.FactorParam });

                var e = new EffectDef { name = "SF_GP Volume " + side, weightParam = smooth.output };
                string path = AnimationUtility.CalculateTransformPath(bone, root);
                Vector3 restScale = bone.localScale, restPos = bone.localPosition;

                // squash along the avatar's vertical axis, whatever the bone's own axes are
                int axis = PostureLayout.DominantAxis(bone.InverseTransformDirection(up));
                var scale = Vector3.Scale(restScale, PostureLayout.VolumeScaleOnAxis(axis, squash));
                var outward = (left ? 1f : -1f) * leftDirection * (SpreadOfHeight * height * g.volumeSpread);
                var position = restPos + (bone.parent ? bone.parent.InverseTransformVector(outward) : outward);
                GravityBuilder.Vec(e, path, "m_LocalScale", scale, restScale);
                GravityBuilder.Vec(e, path, "m_LocalPosition", position, restPos);

                // each side adds half of the mesh-wide blendshape, so both sides at full displacement give the full amount
                AddShape(ctx, g, e, "Glute_Squash", g.squashShape, 50f * g.volumeSquash);
                AddShape(ctx, g, e, "Glute_Spread", g.spreadShape, 50f * g.volumeSpread);
                v.effects.Add(e);
            }
            return v;
        }

        static void AddShape(BuildContext ctx, SoftformGlutes g, EffectDef e, string shape, bool enabled, float weight)
        {
            if (!enabled || !g.targetMesh || !g.targetMesh.sharedMesh) return;
            int index = g.targetMesh.sharedMesh.GetBlendShapeIndex(shape);
            if (index < 0) return;
            string path = AnimationUtility.CalculateTransformPath(g.targetMesh.transform, ctx.AvatarRootTransform);
            float rest = g.targetMesh.GetBlendShapeWeight(index);
            e.curves.Add((EditorCurveBinding.FloatCurve(path, typeof(SkinnedMeshRenderer), "blendShape." + shape), rest + weight, rest));
        }
    }
}
