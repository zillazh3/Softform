using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Softform.Core
{
    /// <summary>One point of the size curve: the weight of each size blendshape at one value of the size parameter.</summary>
    public sealed class SizeKey
    {
        public float parameter;
        public Dictionary<string, float> weights = new Dictionary<string, float>();
    }

    /// <summary>
    /// How the avatar itself changes the breast or glute size: an animator parameter (for example a menu radial) that a 1D blend tree maps
    /// to the weights of the size blendshapes. Softform follows it, so the colliders grow and shrink with the body and the avatar
    /// needs no new slider. Detected, not configured.
    /// </summary>
    public sealed class SizeSource
    {
        public string parameter;       // animator parameter that drives the size, empty when nothing was detected
        public float defaultValue;     // value of the parameter when the avatar loads: the size the colliders are built for
        public List<SizeKey> keys = new List<SizeKey>(); // sorted by parameter
        public int shapeCount;         // size blendshapes that the blend tree animates
        public AnimatorController controller;

        public bool Found => !string.IsNullOrEmpty(parameter) && keys.Count >= 2;
        public float Min => keys.Count > 0 ? keys[0].parameter : 0f;
        public float Max => keys.Count > 0 ? keys[keys.Count - 1].parameter : 1f;

        /// <summary>Segment of a sorted key list that contains <paramref name="p"/>: lower index and 0..1 position. Clamped outside the keys.</summary>
        public static void Segment(IList<float> parameters, float p, out int lower, out float t)
        {
            lower = 0;
            t = 0f;
            int n = parameters.Count;
            if (n < 2 || p <= parameters[0]) return;
            if (p >= parameters[n - 1]) { lower = n - 2; t = 1f; return; }
            while (lower < n - 2 && p > parameters[lower + 1]) lower++;
            float span = parameters[lower + 1] - parameters[lower];
            t = span > 1e-6f ? (p - parameters[lower]) / span : 0f;
        }

        /// <summary>Piecewise-linear blendshape weights at a parameter value (clamped to the first and last key).</summary>
        public static Dictionary<string, float> Evaluate(IList<SizeKey> keys, float p)
        {
            var result = new Dictionary<string, float>();
            if (keys.Count == 0) return result;
            if (keys.Count == 1) return new Dictionary<string, float>(keys[0].weights);

            Segment(keys.Select(k => k.parameter).ToList(), p, out int lower, out float t);
            var a = keys[lower];
            var b = keys[lower + 1];
            foreach (var shape in a.weights.Keys.Union(b.weights.Keys))
            {
                a.weights.TryGetValue(shape, out float wa);
                b.weights.TryGetValue(shape, out float wb);
                result[shape] = Mathf.Lerp(wa, wb, t);
            }
            return result;
        }

        /// <summary>
        /// Looks for a Simple1D blend tree, in the avatar's FX controller or in a Modular Avatar merged animator, whose clips
        /// animate the listed size blendshapes on the target mesh. Returns an empty source when there is none. Toggles that
        /// VRCFury components build are not parsed.
        /// </summary>
        public static SizeSource Detect(SoftformRegion b)
        {
            if (b.manualSizeSource) return FromManual(b);
            var none = new SizeSource();
            var smr = b.targetMesh;
            var avatar = b.GetComponentInParent<VRCAvatarDescriptor>(true);
            var shapes = b.sizeBlendshapes.Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
            if (!smr || !avatar || shapes.Count == 0) return none;

            string meshPath = AnimationUtility.CalculateTransformPath(smr.transform, avatar.transform);
            SizeSource best = null;
            foreach (var controller in Controllers(avatar))
                foreach (var tree in Trees(controller))
                {
                    var candidate = FromTree(tree, meshPath, shapes);
                    if (candidate == null || (best != null && candidate.shapeCount <= best.shapeCount)) continue;
                    candidate.controller = controller;
                    best = candidate;
                }
            if (best == null) return none;

            best.defaultValue = DefaultValue(avatar, best);
            return best;
        }

        /// <summary>
        /// The size curve typed into the component: the parameter and the weight of each size blendshape at its lowest, neutral and
        /// highest value. Keys that share a parameter value are merged (the last one wins). Empty (not Found) without a parameter
        /// name or when fewer than two distinct values remain.
        /// </summary>
        public static SizeSource FromManual(SoftformRegion b)
        {
            var source = new SizeSource();
            if (string.IsNullOrWhiteSpace(b.sizeParameter)) return source;

            var shapes = b.sizeBlendshapes.Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
            var points = new SortedDictionary<float, SizeKey>();
            void Add(float parameter, System.Func<SoftformRegion.ManualSizeShape, float> weightOf)
            {
                var key = new SizeKey { parameter = parameter };
                foreach (var shape in shapes)
                {
                    var entry = b.manualSizeShapes.Find(m => m != null && m.shape == shape);
                    key.weights[shape] = entry != null ? weightOf(entry) : 0f;
                }
                points[parameter] = key;
            }
            Add(b.sizeMin, m => m.atMin);
            Add(b.sizeDefault, m => m.atDefault);
            Add(b.sizeMax, m => m.atMax);
            if (points.Count < 2) return source;

            source.parameter = b.sizeParameter.Trim();
            source.defaultValue = b.sizeDefault;
            source.keys = points.Values.ToList();
            source.shapeCount = shapes.Count;
            return source;
        }

        static SizeSource FromTree(BlendTree tree, string meshPath, List<string> shapes)
        {
            if (tree.blendType != BlendTreeType.Simple1D || string.IsNullOrEmpty(tree.blendParameter)) return null;

            var children = tree.children;
            var source = new SizeSource { parameter = tree.blendParameter };
            var animated = new HashSet<string>();
            for (int i = 0; i < children.Length; i++)
            {
                var clip = children[i].motion as AnimationClip; // nested trees are not followed
                if (!clip) continue;

                float threshold = tree.useAutomaticThresholds
                    ? Mathf.Lerp(tree.minThreshold, tree.maxThreshold, children.Length > 1 ? i / (float)(children.Length - 1) : 0f)
                    : children[i].threshold;
                var key = new SizeKey { parameter = threshold };
                foreach (var shape in shapes)
                {
                    var binding = EditorCurveBinding.FloatCurve(meshPath, typeof(SkinnedMeshRenderer), "blendShape." + shape);
                    var curve = AnimationUtility.GetEditorCurve(clip, binding);
                    key.weights[shape] = curve != null ? curve.Evaluate(0f) : 0f; // a clip that does not set the shape leaves it at 0
                    if (curve != null) animated.Add(shape);
                }
                source.keys.Add(key);
            }
            if (animated.Count == 0 || source.keys.Count < 2) return null;

            source.keys = source.keys.OrderBy(k => k.parameter).ToList();
            source.shapeCount = animated.Count;
            return source;
        }

        static IEnumerable<AnimatorController> Controllers(VRCAvatarDescriptor avatar)
        {
            var found = new List<AnimatorController>();
            foreach (var layer in avatar.baseAnimationLayers.Concat(avatar.specialAnimationLayers))
                if (!layer.isDefault && layer.animatorController is AnimatorController c) found.Add(c);
            foreach (var merge in avatar.GetComponentsInChildren<ModularAvatarMergeAnimator>(true))
                if (merge.animator is AnimatorController c) found.Add(c);
            return found.Distinct();
        }

        static IEnumerable<BlendTree> Trees(AnimatorController controller)
        {
            foreach (var layer in controller.layers)
                foreach (var tree in Trees(layer.stateMachine))
                    yield return tree;
        }

        static IEnumerable<BlendTree> Trees(AnimatorStateMachine machine)
        {
            foreach (var state in machine.states)
                if (state.state.motion is BlendTree root)
                    foreach (var tree in Nested(root))
                        yield return tree;
            foreach (var sub in machine.stateMachines)
                foreach (var tree in Trees(sub.stateMachine))
                    yield return tree;
        }

        static IEnumerable<BlendTree> Nested(BlendTree tree)
        {
            yield return tree;
            foreach (var child in tree.children)
                if (child.motion is BlendTree nested)
                    foreach (var inner in Nested(nested))
                        yield return inner;
        }

        /// <summary>The parameter's value at load: expression parameters first, then the controller, then the first key.</summary>
        static float DefaultValue(VRCAvatarDescriptor avatar, SizeSource source)
        {
            var expression = avatar.expressionParameters;
            if (expression != null && expression.parameters != null)
                foreach (var p in expression.parameters)
                    if (p != null && p.name == source.parameter) return p.defaultValue;
            foreach (var p in source.controller.parameters)
                if (p.name == source.parameter) return p.defaultFloat;
            return source.keys[0].parameter;
        }
    }
}
