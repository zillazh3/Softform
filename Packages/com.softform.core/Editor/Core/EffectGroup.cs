using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Softform.Core
{
    /// <summary>One animator parameter smoothed in time: <c>output = lerp(output, input or 1 - input, factor)</c> every frame.</summary>
    public sealed class SmoothDef
    {
        public string input;
        public string output;
        public string factorParam;
        public bool invert;
        /// <summary>Per-frame factors for separate attack / release smoothing (see <see cref="EffectGroup.AsymSmooth"/>). 0 = symmetric.</summary>
        public float attack, release;

        public bool IsAsymmetric => attack > 0f && release > 0f;
        /// <summary>Animator float the asymmetric smoothing uses for input - output.</summary>
        public string DiffParam => output + "_d";
        /// <summary>Animator float the asymmetric smoothing uses for the factor it picked.</summary>
        public string FactorParam => output + "_k";
    }

    /// <summary>
    /// A pose (transform / blendshape values) applied with the weight of an animator parameter. Each curve keeps its
    /// target value and its rest value: the clip stores the delta (value - rest) and <see cref="EffectGroup.RestClip"/>
    /// holds the rest, so the result is the same with Write Defaults ON or OFF.
    /// </summary>
    public sealed class EffectDef
    {
        public string name;
        public string weightParam;
        /// <summary>
        /// Rotations cannot be added as deltas (Unity normalises quaternions). An absolute effect stores its real values and is
        /// blended with <see cref="EffectGroup.Chain"/> (lerp from rest) instead of the additive Direct tree.
        /// </summary>
        public bool absolute;
        public readonly List<(EditorCurveBinding binding, float value, float rest)> curves = new List<(EditorCurveBinding, float, float)>();
    }

    /// <summary>A PhysBone <c>_Angle</c> parameter (0..1) turned into the two raw posture weights a pair of opposite contacts would give.</summary>
    internal sealed class AngleMap
    {
        public string source;    // the PhysBone's angle parameter
        public string positive;  // raw weight of the posture at angle 1
        public string negative;  // raw weight of the posture at angle 0
    }

    /// <summary>Everything the animator needs for the gravity module.</summary>
    internal sealed class GravityAnimatorInputs
    {
        public readonly List<SmoothDef> smoothing = new List<SmoothDef>();
        public readonly List<EffectDef> effects = new List<EffectDef>();
        /// <summary>Animator floats with a fixed default (smoothing factors).</summary>
        public readonly Dictionary<string, float> constants = new Dictionary<string, float>();
        /// <summary>Animator floats written at runtime (contact outputs, smoothed values), default 0.</summary>
        public readonly List<string> floats = new List<string>();
        /// <summary>Declare the built-in Upright parameter (read-only, written by VRChat).</summary>
        public bool declareUpright;
        /// <summary>Posture weights taken from a PhysBone angle parameter instead of contacts (the Angle gravity mode).</summary>
        public readonly List<AngleMap> angleMaps = new List<AngleMap>();
        /// <summary>Gravity strength that follows the breast size parameter; null = constant.</summary>
        public SizeGravityInputs sizeGravity;
    }

    /// <summary>Builds the smoothing and effect sub-trees that live in the shared Direct root.</summary>
    public static class EffectGroup
    {
        const float ClipLength = 1f / 60f;

        /// <summary>Clip that sets an animator parameter (AAP) to a constant.</summary>
        internal static AnimationClip AapClip(string name, string parameter, float value)
        {
            var clip = new AnimationClip { name = name };
            SetAap(clip, parameter, value);
            return clip;
        }

        internal static void SetAap(AnimationClip clip, string parameter, float value)
        {
            var binding = EditorCurveBinding.FloatCurve("", typeof(Animator), parameter);
            AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0f, ClipLength, value));
        }

        /// <summary>1D tree that copies <paramref name="source"/> (0..1) into <paramref name="target"/>, optionally inverted.</summary>
        static BlendTree Copier(string name, string source, string target, bool invert)
        {
            return Tree1D(name, source, new Motion[]
            {
                AapClip(name + " 0", target, invert ? 1f : 0f),
                AapClip(name + " 1", target, invert ? 0f : 1f),
            });
        }

        /// <summary>
        /// Exponential smoothing in the animator: a 1D tree on the factor blends "keep the current output" (factor 0)
        /// with "take the input" (factor 1). Same technique VRCFury uses. Outputs must stay unsynced.
        /// </summary>
        internal static BlendTree Smooth(SmoothDef d)
        {
            return Tree1D($"Smooth {d.output}", d.factorParam, new Motion[]
            {
                Copier($"Keep {d.output}", d.output, d.output, false),
                Copier($"Take {d.input}", d.input, d.output, d.invert),
            });
        }

        /// <summary>Clip that holds every smoothed output (and any extra written parameter) at 0 with weight 1, so the parameter default never leaks into the blend.</summary>
        internal static AnimationClip ZeroClip(IEnumerable<SmoothDef> smoothing, IEnumerable<string> extraZeros = null)
        {
            var clip = new AnimationClip { name = "SF_BP AAP zero" };
            if (extraZeros != null) foreach (var name in extraZeros) SetAap(clip, name, 0f);
            foreach (var d in smoothing)
            {
                SetAap(clip, d.output, 0f);
                if (!d.IsAsymmetric) continue;
                SetAap(clip, d.DiffParam, 0f);
                SetAap(clip, d.FactorParam, 0f);
            }
            return clip;
        }

        /// <summary>
        /// Smoothing with separate attack and release: <c>output = lerp(output, input, k)</c>, with k = attack while the input is
        /// above the output and k = release while it is below. Built from animator-parameter clips and trees, all running every
        /// frame (the same technique as <see cref="Smooth"/>):
        /// 1. Diff: a Direct tree writes d = input - output (a +1 clip weighted by the input, a -1 clip weighted by the output).
        /// 2. Rate: a 1D tree on d writes k = release for d below 0 and k = attack for d above 0.
        /// 3. Smooth: the usual keep/take tree, with k as its factor.
        /// Each step reads what the previous one wrote the frame before, so the output lags by two frames; harmless for touch.
        /// The factors are per frame, so the feel depends on the frame rate (calibrated for <see cref="PostureLayout.ReferenceFps"/>).
        /// The zero clip (<see cref="ZeroClip"/>) must also hold d and k so nothing sticks with Write Defaults OFF.
        /// </summary>
        public static Motion[] AsymSmooth(SmoothDef d)
        {
            var diff = new BlendTree { name = $"Diff {d.output}", blendType = BlendTreeType.Direct };
            diff.children = new[]
            {
                new ChildMotion { motion = AapClip($"Diff {d.output} +", d.DiffParam, 1f), directBlendParameter = d.input, timeScale = 1f },
                new ChildMotion { motion = AapClip($"Diff {d.output} -", d.DiffParam, -1f), directBlendParameter = d.output, timeScale = 1f },
            };
            var rate = Tree1D($"Rate {d.output}", d.DiffParam, new Motion[]
            {
                AapClip($"Rate {d.output} release", d.FactorParam, d.release),
                AapClip($"Rate {d.output} release", d.FactorParam, d.release),
                AapClip($"Rate {d.output} attack", d.FactorParam, d.attack),
                AapClip($"Rate {d.output} attack", d.FactorParam, d.attack),
            }, new[] { -1f, -0.001f, 0.001f, 1f });
            var smooth = Smooth(new SmoothDef { input = d.input, output = d.output, factorParam = d.FactorParam });
            return new Motion[] { diff, rate, smooth };
        }

        /// <summary>Clip holding the rest value of every property an effect touches. Play it ungated at weight 1.</summary>
        public static AnimationClip RestClip(IEnumerable<EffectDef> effects)
        {
            var clip = new AnimationClip { name = "SF_BP rest" };
            foreach (var e in effects)
                foreach (var (binding, _, rest) in e.curves) // same binding in several effects shares one rest value
                    AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0f, ClipLength, rest));
            return clip;
        }

        /// <summary>Direct tree with one clip per effect (delta from rest), weighted by that effect's (smoothed) parameter.</summary>
        public static BlendTree Effects(string name, IEnumerable<EffectDef> effects)
        {
            var children = new List<ChildMotion>();
            foreach (var e in effects)
            {
                var clip = new AnimationClip { name = e.name };
                foreach (var (binding, value, rest) in e.curves)
                    AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0f, ClipLength, value - rest));
                children.Add(new ChildMotion { motion = clip, directBlendParameter = e.weightParam, timeScale = 1f });
            }
            return new BlendTree { name = name, blendType = BlendTreeType.Direct, children = children.ToArray() };
        }

        /// <summary>
        /// Absolute poses blended one after another: lerp(lerp(rest, e1, w1), e2, w2). Every tree has total weight 1, so it is
        /// correct for rotations and does not depend on Write Defaults. Mutually exclusive postures give exactly their pose.
        /// </summary>
        public static Motion Chain(IList<EffectDef> effects, AnimationClip rest)
        {
            Motion current = rest;
            foreach (var e in effects)
            {
                var pose = new AnimationClip { name = e.name };
                foreach (var (binding, value, _) in e.curves)
                    AnimationUtility.SetEditorCurve(pose, binding, AnimationCurve.Constant(0f, ClipLength, value));
                current = Tree1D($"Chain {e.name}", e.weightParam, new Motion[] { current, pose });
            }
            return current;
        }

        /// <summary>
        /// Writes <c>output = raw x toggle</c>: a direct child weighted by the raw contact value holds a tree that yields the toggle
        /// (0 or 1; a null toggle is always on). With a <paramref name="senderType"/> parameter (both audiences) the tree is picked by
        /// who owns the sender: 1 = the own avatar uses <paramref name="selfToggle"/>; 0 and 2 or more (other avatar, world, item)
        /// use <paramref name="othersToggle"/>. Without it, <paramref name="toggle"/> is the only audience's toggle.
        /// </summary>
        public static BlendTree AudienceGate(string raw, string output, string senderType, string toggle, string othersToggle, string selfToggle)
        {
            Motion Toggle(string param) => param == null
                ? AapClip($"Gate {output} on", output, 1f)
                : Tree1D($"Gate {param}", param, new Motion[] { AapClip($"Gate {output} off", output, 0f), AapClip($"Gate {output} on", output, 1f) });

            Motion inner = senderType == null
                ? Toggle(toggle)
                : Tree1D($"Sender {senderType}", senderType, new[]
                {
                    Toggle(othersToggle), Toggle(selfToggle), Toggle(othersToggle), Toggle(othersToggle), Toggle(othersToggle),
                });
            return new BlendTree
            {
                name = $"Gate {raw}",
                blendType = BlendTreeType.Direct,
                children = new[] { new ChildMotion { motion = inner, directBlendParameter = raw, timeScale = 1f } },
            };
        }

        /// <summary>Plays <paramref name="active"/> when <paramref name="parameter"/> is 1 and <paramref name="off"/> (default: an empty clip) when it is 0.</summary>
        internal static BlendTree Gate(string parameter, Motion active, Motion off = null)
        {
            return Tree1D($"Gate {parameter}", parameter, new Motion[] { off ?? new AnimationClip { name = "SF_BP empty" }, active });
        }

        /// <summary>Blends <paramref name="from"/> (parameter 0) into <paramref name="to"/> (parameter <paramref name="full"/> and above); the parameter is clamped at both ends.</summary>
        public static BlendTree Ramp(string parameter, Motion from, Motion to, float full)
        {
            return Tree1D($"Ramp {parameter}", parameter, new[] { from, to }, new[] { 0f, Mathf.Max(0.01f, full) });
        }

        static BlendTree Tree1D(string name, string parameter, Motion[] motions, float[] thresholds)
        {
            var tree = Tree1D(name, parameter, motions);
            var children = tree.children;
            for (int i = 0; i < children.Length; i++) children[i].threshold = thresholds[i];
            tree.children = children;
            return tree;
        }

        static BlendTree Tree1D(string name, string parameter, Motion[] motions)
        {
            var tree = new BlendTree
            {
                name = name,
                blendType = BlendTreeType.Simple1D,
                blendParameter = parameter,
                useAutomaticThresholds = false,
            };
            var children = new ChildMotion[motions.Length];
            for (int i = 0; i < children.Length; i++)
                children[i] = new ChildMotion { motion = motions[i], threshold = i, timeScale = 1f };
            tree.children = children;
            return tree;
        }
    }
}
