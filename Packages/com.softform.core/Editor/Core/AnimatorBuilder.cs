using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Dynamics.Constraint.Components;

namespace Softform.Core
{
    internal sealed class BreastAnimatorInputs
    {
        public GameObject avatarRoot;
        public List<VRCRotationConstraint> constraints;    // sources: 0 = rest, k + 1 = preset k
        public List<List<Transform>> presetRoots;          // per preset: roots to enable (disabled by GameObject when inactive)
        public List<string> physBoneParameterPrefixes;     // one per generated VRCPhysBone
        public GravityAnimatorInputs gravity;              // null when the gravity module is off
        public bool writeDefaults = true;                  // Write Defaults of the generated FX state
        public TouchAnimatorInputs touch;                  // touch receivers' effects and the grab effects (null in unit tests)
        public bool grabVariants;                          // presetRoots holds every slot twice: normal, then the "others can grab" variant
        public SizeScaleInputs sizeScale;                  // null when the avatar's breast size is not driven by a parameter
        public IntensityAnimatorInputs intensity;          // null when nothing changes how strongly the breasts follow the physics
        public VolumeAnimatorInputs volume;                // glutes: volume that follows the displacement (null = none)
        public SlapFxInputs slap;                          // slap sound and particle objects the animator switches on (glutes) and the slap bounce (both modules) (null = none)
        public RegionNames names = RegionNames.Breast;     // parameter prefix, layer and controller name of the module
        public bool masterToggle;                          // the avatar has several modules: SF/On also gates this one
    }

    /// <summary>Which properties of the preset clips a clip writes: the constraint source weights, the chain roots' active state, or both.</summary>
    internal enum ClipPart { Both, Weights, Active }

    /// <summary>
    /// Generates the FX controller: one layer, one Direct Blend Tree (Write Defaults per the component option, ON by default).
    /// Root (BP/One) -> 1D on BP/On [0: rest clip, 1: the preset clip, or with Allow Grab a 1D on BP/GrabOthers of the two sets].
    /// Every clip is one-hot on the constraint source weights, so blends keep the weights summing to 1.
    /// </summary>
    internal static class AnimatorBuilder
    {
        internal const string ParamOne = "BP/One";
        internal const string ParamOn = "BP/On";
        internal const string ParamGravity = "BP/Gravity";
        internal const string ParamSizeGravity = "BP/SizeGravity"; // gravity strength factor from the breast size, 0..1, not synced
        // The touch, grab and ready parameters are per module: RegionNames.TouchOthers / TouchSelf / GrabOthers / Ready.
        const float LoadSeconds = 1.5f;

        internal static AnimatorController Build(BreastAnimatorInputs inputs)
        {
            int presetCount = inputs.presetRoots.Count;
            var names = inputs.names;
            bool master = inputs.masterToggle;
            var controller = new AnimatorController { name = names.controller };
            AddParameter(controller, names.One, AnimatorControllerParameterType.Float, 1f);
            AddParameter(controller, names.On, AnimatorControllerParameterType.Float, 1f);
            if (master) AddParameter(controller, RegionNames.MasterOn, AnimatorControllerParameterType.Float, 1f);
            foreach (var prefix in inputs.physBoneParameterPrefixes)
            {
                AddParameter(controller, prefix + "_IsGrabbed", AnimatorControllerParameterType.Bool, 0f);
                AddParameter(controller, prefix + "_IsPosed", AnimatorControllerParameterType.Bool, 0f);
                AddParameter(controller, prefix + "_Angle", AnimatorControllerParameterType.Float, 0f);
                AddParameter(controller, prefix + "_Stretch", AnimatorControllerParameterType.Float, 0f);
                AddParameter(controller, prefix + "_Squish", AnimatorControllerParameterType.Float, 0f);
            }

            var weightBindings = ResolveWeightBindings(inputs, presetCount);

            if (inputs.grabVariants) AddParameter(controller, names.GrabOthers, AnimatorControllerParameterType.Float, 0f);

            // BP/On 0 = rest pose, 1 = the live chain set. With an intensity the constraint weights go through one more tree
            // (rest <-> live by BP/Intensity); the chain roots' active state stays a plain on/off so it never takes a fractional value.
            Motion LiveSet(ClipPart part, out Motion restClip)
            {
                restClip = MakeClip(inputs, weightBindings, names.obj + "_Rest", -1, part);
                var clips = new List<Motion>();
                for (int k = 0; k < presetCount; k++)
                    clips.Add(MakeClip(inputs, weightBindings, $"{names.obj}_Preset{k}", k, part));
                return SelectPreset(names, clips, inputs.grabVariants);
            }

            ChildMotion C(Motion m) => Child(m, names.One);
            var rootChildren = new List<ChildMotion>();
            if (inputs.intensity == null)
            {
                var live = LiveSet(ClipPart.Both, out var rest);
                rootChildren.Add(C(OnTree(names, master, rest, live)));
            }
            else
            {
                var liveWeights = LiveSet(ClipPart.Weights, out var restWeights);
                var liveActive = LiveSet(ClipPart.Active, out var restActive);
                var byIntensity = Tree1D(IntensityBuilder.Smoothed, new List<Motion> { restWeights, liveWeights });
                rootChildren.Add(C(OnTree(names, master, restWeights, byIntensity)));
                rootChildren.Add(C(OnTree(names, master, restActive, liveActive)));
                rootChildren.AddRange(IntensityChildren(controller, inputs.intensity));
            }
            // One rest clip for every additive effect (gravity, touch, grab): two rest clips would add the rest value twice.
            var additive = AdditiveEffects(inputs);
            if (additive.Count > 0) rootChildren.Add(C(EffectGroup.RestClip(additive)));
            // shortcut: the gravity helper below still uses the breast parameter names (BP/...); the glutes module builds no gravity yet.
            // Thread RegionNames through it when the glute posture deformation is added. Touch, grab and size use the module's names.
            if (inputs.gravity != null) rootChildren.AddRange(GravityChildren(controller, inputs.gravity, master));
            if (inputs.touch != null) rootChildren.AddRange(TouchChildren(controller, inputs, presetCount));
            if (inputs.volume != null) rootChildren.AddRange(VolumeChildren(controller, inputs));
            if (inputs.sizeScale != null) rootChildren.Add(C(SizeScaleTree(controller, inputs)));

            var direct = new BlendTree { name = names.obj + " Direct", blendType = BlendTreeType.Direct };
            direct.children = rootChildren.ToArray();

            var layers = controller.layers;
            if (layers.Length == 0) controller.AddLayer(names.layer);
            layers = controller.layers;
            layers[0].name = names.layer;
            layers[0].defaultWeight = 1f;
            controller.layers = layers;
            var state = controller.layers[0].stateMachine.AddState(names.obj + " Direct");
            state.writeDefaultValues = inputs.writeDefaults;
            state.motion = direct;
            if (inputs.touch != null && inputs.touch.HasGrab) AddLoadLayer(controller, names, inputs.writeDefaults);
            if (inputs.slap != null) AddSlapLayers(controller, inputs);
            return controller;
        }

        const float SlapThreshold = 0.5f; // the slap contact is a one-frame 0 / 1 pulse; the raw value is used because the smoothing lags and blurs it

        // The slap bounce: x(t) = exp(-t / decay) * cos(2 pi f t), written as two non-negative floats (its positive half squashes the glute, its
        // negative half is the rebound), restarted by every slap.
        const float BounceSeconds = 1.2f, BounceHz = 3.5f, BounceDecaySeconds = 0.4f;

        /// <summary>
        /// Per side, when the side's slap contact fires while the module is on:
        /// the sound and particle object (Idle: off -> Play: on for the effect's length -> Idle, which switches it off so the next slap plays from
        /// the start), and the bounce (Idle: both bounce floats 0 -> Bounce: the damped oscillation, which a new slap restarts -> Idle).
        /// Every state writes what its layer drives, so the layers do not depend on Write Defaults.
        /// </summary>
        static void AddSlapLayers(AnimatorController controller, BreastAnimatorInputs inputs)
        {
            const float frame = 1f / 60f;
            void Trigger(AnimatorStateTransition t, string hitParam)
            {
                t.hasExitTime = false;
                t.hasFixedDuration = true;
                t.duration = 0f;
                t.AddCondition(AnimatorConditionMode.Greater, SlapThreshold, hitParam);
                t.AddCondition(AnimatorConditionMode.Greater, 0.5f, inputs.names.On);
                if (inputs.masterToggle) t.AddCondition(AnimatorConditionMode.Greater, 0.5f, RegionNames.MasterOn);
            }
            void Finish(AnimatorStateTransition t)
            {
                t.hasExitTime = true;
                t.exitTime = 1f;
                t.hasFixedDuration = true;
                t.duration = 0f;
            }
            AnimatorStateMachine NewLayer(string name)
            {
                controller.AddLayer(name);
                var layers = controller.layers;
                layers[layers.Length - 1].defaultWeight = 1f;
                controller.layers = layers;
                return controller.layers[controller.layers.Length - 1].stateMachine;
            }

            foreach (var side in inputs.slap.sides)
            {
                AddParameter(controller, side.hitParam, AnimatorControllerParameterType.Float, 0f);

                if (side.fx != null)
                {
                    var machine = NewLayer(side.fx.name);
                    var idle = machine.AddState(side.fx.name + " Idle");
                    var play = machine.AddState(side.fx.name + " Play");
                    idle.writeDefaultValues = play.writeDefaultValues = inputs.writeDefaults;
                    string path = AnimationUtility.CalculateTransformPath(side.fx, inputs.avatarRoot.transform);
                    idle.motion = ActiveClip(side.fx.name + " Off", path, 0f, frame);
                    play.motion = ActiveClip(side.fx.name + " On", path, 1f, inputs.slap.playSeconds);
                    Trigger(idle.AddTransition(play), side.hitParam);
                    Finish(play.AddTransition(idle));
                }

                if (side.bounceParam != null)
                {
                    string name = $"{inputs.names.obj}_Bounce_{side.label}";
                    var machine = NewLayer(name);
                    var idle = machine.AddState(name + " Idle");
                    var bounce = machine.AddState(name + " Bounce");
                    idle.writeDefaultValues = bounce.writeDefaultValues = inputs.writeDefaults;
                    var avatar = inputs.avatarRoot.transform;
                    idle.motion = BounceClip(name + " Rest", side, false, avatar);
                    bounce.motion = BounceClip(name, side, true, avatar);
                    Trigger(idle.AddTransition(bounce), side.hitParam);
                    Trigger(bounce.AddTransition(bounce), side.hitParam); // a new slap restarts the bounce; listed first so it wins over the exit
                    Finish(bounce.AddTransition(idle));
                }
            }
        }

        /// <summary>
        /// The bounce floats of a side: the damped oscillation (<paramref name="oscillate"/>) or both held at 0. With swing pivots, the same
        /// oscillation also rocks them about the swing axis (the negative half tips the chain up first), and the rest clip holds their rest pose.
        /// </summary>
        static AnimationClip BounceClip(string name, SlapFxInputs.Side side, bool oscillate, Transform avatarRoot)
        {
            var clip = new AnimationClip { name = name };
            int count = oscillate ? Mathf.CeilToInt(BounceSeconds * 60f) + 1 : 2;
            var squash = new Keyframe[count];
            var rebound = new Keyframe[count];
            var swing = new List<(string path, Quaternion rest, Vector3 axis, Keyframe[][] q)>();
            if (side.swingPivots != null)
                foreach (var pivot in side.swingPivots)
                    if (pivot)
                        swing.Add((AnimationUtility.CalculateTransformPath(pivot, avatarRoot), pivot.localRotation,
                            pivot.parent ? pivot.parent.InverseTransformDirection(side.swingAxis) : side.swingAxis, new[] { new Keyframe[count], new Keyframe[count], new Keyframe[count], new Keyframe[count] }));
            for (int i = 0; i < count; i++)
            {
                float time = i / 60f;
                float x = oscillate ? Mathf.Exp(-time / BounceDecaySeconds) * Mathf.Cos(2f * Mathf.PI * BounceHz * time) : 0f;
                squash[i] = new Keyframe(time, Mathf.Max(x, 0f));
                rebound[i] = new Keyframe(time, Mathf.Max(-x, 0f));
                foreach (var s in swing)
                {
                    var rotation = Quaternion.AngleAxis(-side.swingDegrees * x, s.axis) * s.rest;
                    s.q[0][i] = new Keyframe(time, rotation.x);
                    s.q[1][i] = new Keyframe(time, rotation.y);
                    s.q[2][i] = new Keyframe(time, rotation.z);
                    s.q[3][i] = new Keyframe(time, rotation.w);
                }
            }
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), side.bounceParam), new AnimationCurve(squash));
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), side.reboundParam), new AnimationCurve(rebound));
            string[] components = { "x", "y", "z", "w" };
            foreach (var s in swing)
                for (int c = 0; c < 4; c++)
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(s.path, typeof(Transform), "m_LocalRotation." + components[c]), new AnimationCurve(s.q[c]));
            return clip;
        }

        static AnimationClip ActiveClip(string name, string path, float active, float seconds)
        {
            var clip = new AnimationClip { name = name };
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(GameObject), "m_IsActive"), AnimationCurve.Constant(0f, seconds, active));
            return clip;
        }

        /// <summary>Every effect that is added on top of the rest clip (rotation effects are absolute and not part of it).</summary>
        static List<EffectDef> AdditiveEffects(BreastAnimatorInputs inputs)
        {
            var list = new List<EffectDef>();
            if (inputs.gravity != null) list.AddRange(inputs.gravity.effects.Where(e => !e.absolute));
            if (inputs.touch != null)
            {
                list.AddRange(inputs.touch.touchEffects);
                foreach (var grab in inputs.touch.grabEffects) list.AddRange(grab);
            }
            if (inputs.volume != null) list.AddRange(inputs.volume.effects);
            return list;
        }

        /// <summary>
        /// Picks the live motion among one per chain set: the only one, or with the grab variants the one chosen by BP/GrabOthers
        /// (the list holds the normal set, then the variant).
        /// </summary>
        static Motion SelectPreset(RegionNames names, List<Motion> motions, bool grabVariants)
        {
            return grabVariants ? Tree1D(names.GrabOthers, motions) : motions[0];
        }

        static ChildMotion Child(Motion m) => Child(m, ParamOne);

        static ChildMotion Child(Motion m, string oneParameter) => new ChildMotion { motion = m, directBlendParameter = oneParameter, timeScale = 1f };

        /// <summary>Rest when the module is off, <paramref name="live"/> when it is on. With a master toggle, SF/On = 0 also means rest.</summary>
        static Motion OnTree(RegionNames names, bool master, Motion rest, Motion live)
        {
            Motion byModule = Tree1D(names.On, new List<Motion> { rest, live });
            return master ? Tree1D(RegionNames.MasterOn, new List<Motion> { rest, byModule }) : byModule;
        }

        /// <summary>The module's On gate for its effects. With a master toggle, SF/On gates them too (the whole of Softform off).</summary>
        static BlendTree GateOn(RegionNames names, bool master, Motion active, Motion off = null)
        {
            var byModule = EffectGroup.Gate(names.On, active, off);
            return master ? EffectGroup.Gate(RegionNames.MasterOn, byModule, off) : byModule;
        }

        /// <summary>
        /// Root children for the gravity module. They touch properties disjoint from the preset tree:
        /// the zero clip protects the smoothed parameters, the smoothing trees run always, and only the effects are
        /// gated by BP/On and BP/Gravity (gate 0 = empty clip). The effects are deltas from rest, and an ungated rest clip
        /// holds the rest pose, so every animated property always has weight 1 and Write Defaults ON or OFF behave the same.
        /// </summary>
        static List<ChildMotion> GravityChildren(AnimatorController controller, GravityAnimatorInputs g, bool master)
        {
            AddParameter(controller, ParamGravity, AnimatorControllerParameterType.Float, 1f);
            foreach (var kv in g.constants) AddParameter(controller, kv.Key, AnimatorControllerParameterType.Float, kv.Value);
            foreach (var f in g.floats) AddParameter(controller, f, AnimatorControllerParameterType.Float, 0f);
            if (g.declareUpright) AddParameter(controller, "Upright", AnimatorControllerParameterType.Float, 1f);

            var children = new List<ChildMotion> { Child(EffectGroup.ZeroClip(g.smoothing)) };
            foreach (var s in g.smoothing) children.Add(Child(EffectGroup.Smooth(s)));

            // Angle mode: each PhysBone angle parameter becomes the two raw posture weights that a pair of opposite contacts would write,
            // so the smoothing and the effects below do not care where the weights come from.
            foreach (var map in g.angleMaps)
            {
                float dead = PostureLayout.AngleDeadZone;
                var thresholds = new[] { 0f, 0.5f - dead, 0.5f + dead, 1f };
                var motions = new List<Motion>();
                foreach (float t in thresholds)
                {
                    var (positive, negative) = PostureLayout.AngleWeights(t);
                    var clip = EffectGroup.AapClip($"SF_BP Angle {map.source} {t:0.##}", map.positive, positive);
                    EffectGroup.SetAap(clip, map.negative, negative);
                    motions.Add(clip);
                }
                children.Add(Child(Tree1D(map.source, motions, thresholds)));
            }

            // Gravity strength by breast size: an animator float (0..1) set from the avatar's size parameter, used as one more gate.
            var size = g.sizeGravity;
            if (size != null)
            {
                AddParameter(controller, size.parameter, AnimatorControllerParameterType.Float, size.defaultValue);
                AddParameter(controller, ParamSizeGravity, AnimatorControllerParameterType.Float, size.DefaultFactor);
                var factors = new List<Motion>();
                for (int i = 0; i < size.factors.Length; i++)
                    factors.Add(EffectGroup.AapClip($"SF_BP Gravity size {size.thresholds[i]:0.##}", ParamSizeGravity, size.factors[i]));
                children.Add(Child(Tree1D(size.parameter, factors, size.thresholds)));
            }

            // Scale, position and blendshapes: deltas added on top of an ungated rest clip.
            var additive = g.effects.Where(e => !e.absolute).ToList();
            if (additive.Count > 0)
            {
                Motion effects = EffectGroup.Effects("SF_BP Gravity effects", additive);
                if (size != null) effects = EffectGroup.Gate(ParamSizeGravity, effects);
                children.Add(Child(GateOn(RegionNames.Breast, master, EffectGroup.Gate(ParamGravity, effects))));
            }
            // Rotations (splay): absolute poses lerped from rest; a closed gate plays the rest pose, not an empty clip.
            var chained = g.effects.Where(e => e.absolute).ToList();
            if (chained.Count > 0)
            {
                var rest = EffectGroup.RestClip(chained);
                Motion chain = EffectGroup.Chain(chained, rest);
                if (size != null) chain = EffectGroup.Gate(ParamSizeGravity, chain, rest);
                children.Add(Child(GateOn(RegionNames.Breast, master, EffectGroup.Gate(ParamGravity, chain, rest), rest)));
            }
            return children;
        }

        /// <summary>
        /// Root children for touch and grab: the audience gates, the asymmetric smoothing of the touch contacts, the flatten effect
        /// (gated by BP/On; the inputs are already gated by Touch Others / Touch Self), the receiver toggles and the grab effects
        /// (gated by BP/On and BP/Ready, and only the active chain set's tree).
        /// </summary>
        static List<ChildMotion> TouchChildren(AnimatorController controller, BreastAnimatorInputs inputs, int presetCount)
        {
            var t = inputs.touch;
            var names = inputs.names;
            string one = names.One;
            ChildMotion K(Motion m) => Child(m, one); // every direct child is weighted by the module's own One parameter
            AddParameter(controller, names.Ready, AnimatorControllerParameterType.Float, 0f);
            if (t.othersToggle != null) AddParameter(controller, t.othersToggle, AnimatorControllerParameterType.Float, 1f);
            if (t.selfToggle != null) AddParameter(controller, t.selfToggle, AnimatorControllerParameterType.Float, 1f);
            foreach (var f in t.floats) AddParameter(controller, f, AnimatorControllerParameterType.Float, 0f);

            var children = new List<ChildMotion>();
            if (t.smoothing.Count > 0)
            {
                // the gated values are written every frame, so the zero clip holds them at 0 too
                children.Add(K(EffectGroup.ZeroClip(t.smoothing, t.gates.Select(g => g.output))));
                foreach (var g in t.gates)
                    children.Add(K(EffectGroup.AudienceGate(g.raw, g.output, g.senderType, g.toggle, g.othersToggle, g.selfToggle)));
                foreach (var s in t.smoothing)
                    foreach (var motion in EffectGroup.AsymSmooth(s)) children.Add(K(motion));
            }
            if (t.touchEffects.Count > 0)
                children.Add(K(GateOn(names, inputs.masterToggle, EffectGroup.Effects(names.obj + " Touch effects", t.touchEffects))));
            if (t.receivers.Count > 0 && t.receiverToggles.Count > 0)
                children.Add(K(ReceiverToggle(inputs.avatarRoot.transform, t.receivers, t.receiverToggles, names)));
            if (t.othersReceivers.Count > 0 && t.othersReceiverToggles.Count > 0)
                children.Add(K(ReceiverToggle(inputs.avatarRoot.transform, t.othersReceivers, t.othersReceiverToggles, names)));

            if (t.HasGrab)
            {
                // A disabled preset's PhysBone leaves stale outputs, so the active preset selects which tree gets any weight.
                var perPreset = new List<Motion>();
                for (int k = 0; k < presetCount; k++)
                    perPreset.Add(EffectGroup.Effects($"{names.obj} Grab P{k}", t.grabEffects[k]));
                Motion grab = SelectPreset(names, perPreset, inputs.grabVariants);
                children.Add(K(GateOn(names, inputs.masterToggle, EffectGroup.Gate(names.Ready, grab))));
            }
            return children;
        }

        /// <summary>
        /// Root children for the glute volume: the raw value is written from the PhysBone's angle (a ramp), smoothed with separate attack and
        /// release, and the squash / spread effects (deltas from the shared rest clip) are gated by the module's On toggle. Nothing is synced.
        /// </summary>
        static List<ChildMotion> VolumeChildren(AnimatorController controller, BreastAnimatorInputs inputs)
        {
            var v = inputs.volume;
            string one = inputs.names.One;
            foreach (var f in v.floats) AddParameter(controller, f, AnimatorControllerParameterType.Float, 0f);

            // the raw and smoothed values are written every frame: the zero clip holds them at 0 so no default leaks into the blend
            var children = new List<ChildMotion>
            {
                Child(EffectGroup.ZeroClip(v.smoothing, v.ramps.Select(r => r.raw)), one),
            };
            foreach (var r in v.ramps)
            {
                Motion Ramp(string angle) => EffectGroup.Ramp(angle, EffectGroup.AapClip($"{r.raw} 0", r.raw, 0f), EffectGroup.AapClip($"{r.raw} 1", r.raw, 1f), r.full);
                // with the grab variant, only the live chain set's angle is read (the other set's PhysBone leaves stale outputs)
                Motion ramp = r.grabAngle == null ? Ramp(r.angle) : Tree1D(inputs.names.GrabOthers, new List<Motion> { Ramp(r.angle), Ramp(r.grabAngle) });
                children.Add(Child(ramp, one));
            }
            foreach (var s in v.smoothing)
                foreach (var motion in EffectGroup.AsymSmooth(s)) children.Add(Child(motion, one));
            children.Add(Child(GateOn(inputs.names, inputs.masterToggle, EffectGroup.Effects(inputs.names.obj + " Volume effects", v.effects)), one));
            return children;
        }

        /// <summary>
        /// Scales the breast colliders and touch receivers with the avatar's size parameter: one clip per key, a 1D tree on that
        /// parameter. Always weight 1 and the same properties in every clip, so Write Defaults ON or OFF behave the same.
        /// </summary>
        static BlendTree SizeScaleTree(AnimatorController controller, BreastAnimatorInputs inputs)
        {
            var s = inputs.sizeScale;
            AddParameter(controller, s.parameter, AnimatorControllerParameterType.Float, s.defaultValue);

            const float end = 1f / 60f;
            var root = inputs.avatarRoot.transform;
            var clips = new List<Motion>();
            for (int k = 0; k < s.thresholds.Length; k++)
            {
                var clip = new AnimationClip { name = $"{inputs.names.obj} Size {s.thresholds[k]:0.##}" };
                foreach (var target in s.targets)
                {
                    string path = AnimationUtility.CalculateTransformPath(target.transform, root);
                    var scale = target.baseScale * target.ratios[k];
                    var position = target.positions[k];
                    string[] axes = { "x", "y", "z" };
                    for (int a = 0; a < 3; a++)
                    {
                        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalScale." + axes[a]),
                            AnimationCurve.Constant(0f, end, scale[a]));
                        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition." + axes[a]),
                            AnimationCurve.Constant(0f, end, position[a]));
                    }
                }
                clips.Add(clip);
            }

            var tree = Tree1D(s.parameter, clips);
            var children = tree.children;
            for (int k = 0; k < children.Length; k++) children[k].threshold = s.thresholds[k];
            tree.children = children;
            return tree;
        }

        /// <summary>
        /// Enables the receivers while one of the toggles (1 or 2 of them) is on, disables them when all are off. Total weight is always
        /// 1, so the active state is written every frame regardless of Write Defaults.
        /// </summary>
        static BlendTree ReceiverToggle(Transform avatarRoot, List<Transform> receivers, List<string> toggles, RegionNames names)
        {
            const float end = 1f / 60f;
            var off = new AnimationClip { name = names.obj + " Touch receivers off" };
            var on = new AnimationClip { name = names.obj + " Touch receivers on" };
            foreach (var r in receivers)
            {
                var binding = EditorCurveBinding.FloatCurve(AnimationUtility.CalculateTransformPath(r, avatarRoot), typeof(GameObject), "m_IsActive");
                AnimationUtility.SetEditorCurve(off, binding, AnimationCurve.Constant(0f, end, 0f));
                AnimationUtility.SetEditorCurve(on, binding, AnimationCurve.Constant(0f, end, 1f));
            }
            // an OR of the toggles: the first one on wins, otherwise fall through to the next
            Motion result = off;
            for (int i = toggles.Count - 1; i >= 0; i--)
                result = Tree1D(toggles[i], new List<Motion> { result, on });
            return (BlendTree)result;
        }


        /// <summary>
        /// Load protection: BP/Ready stays 0 for about 1.5 s after the avatar loads, then becomes 1. PhysBone outputs can be
        /// wrong right after loading, so the grab effects wait for it. Both states animate the same parameter, so the layer
        /// does not depend on Write Defaults.
        /// </summary>
        static void AddLoadLayer(AnimatorController controller, RegionNames names, bool writeDefaults)
        {
            controller.AddLayer(names.obj + "_Load");
            var layers = controller.layers;
            layers[layers.Length - 1].defaultWeight = 1f;
            controller.layers = layers;

            var machine = controller.layers[controller.layers.Length - 1].stateMachine;
            var wait = machine.AddState(names.obj + " Wait");
            var ready = machine.AddState(names.obj + " Ready");
            wait.writeDefaultValues = ready.writeDefaultValues = writeDefaults;
            wait.motion = ReadyClip(names.obj + " Not ready", names.Ready, 0f, LoadSeconds);
            ready.motion = ReadyClip(names.obj + " Ready", names.Ready, 1f, 1f / 60f);

            var transition = wait.AddTransition(ready);
            transition.hasExitTime = true;
            transition.exitTime = 1f;
            transition.hasFixedDuration = true;
            transition.duration = 0f;
        }

        static AnimationClip ReadyClip(string name, string parameter, float value, float seconds)
        {
            var clip = new AnimationClip { name = name };
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), parameter), AnimationCurve.Constant(0f, seconds, value));
            return clip;
        }

        static void AddParameter(AnimatorController c, string name, AnimatorControllerParameterType type, float defaultValue)
        {
            if (c.parameters.Any(p => p.name == name)) return; // the size parameter is shared by the size trees
            c.AddParameter(new AnimatorControllerParameter
            {
                name = name,
                type = type,
                defaultFloat = defaultValue,
                defaultBool = defaultValue != 0f,
            });
        }

        /// <summary>Finds the animatable binding of every source weight instead of guessing its property path.</summary>
        static Dictionary<(VRCRotationConstraint, int), EditorCurveBinding> ResolveWeightBindings(BreastAnimatorInputs inputs, int presetCount)
        {
            var result = new Dictionary<(VRCRotationConstraint, int), EditorCurveBinding>();
            foreach (var c in inputs.constraints)
            {
                var available = AnimationUtility.GetAnimatableBindings(c.gameObject, inputs.avatarRoot);
                for (int s = 0; s <= presetCount; s++)
                {
                    string suffix = $"source{s}.Weight";
                    bool found = false;
                    foreach (var b in available)
                    {
                        if (b.type != typeof(VRCRotationConstraint) || !b.propertyName.EndsWith(suffix, StringComparison.Ordinal)) continue;
                        result[(c, s)] = b;
                        found = true;
                        break;
                    }
                    if (!found)
                    {
                        var names = new List<string>();
                        foreach (var b in available) if (b.type == typeof(VRCRotationConstraint)) names.Add(b.propertyName);
                        throw new InvalidOperationException(
                            $"No animatable binding ending in '{suffix}' on '{c.name}'. VRCRotationConstraint exposes: {string.Join(", ", names)}");
                    }
                }
            }
            return result;
        }

        /// <summary>
        /// Root children for the intensity: the raw level (written every frame from the avatar's state), its smoothing, and the
        /// parameters it reads (declared here so the controller knows them; Softform never syncs them).
        /// </summary>
        static List<ChildMotion> IntensityChildren(AnimatorController controller, IntensityAnimatorInputs i)
        {
            AddParameter(controller, IntensityBuilder.Raw, AnimatorControllerParameterType.Float, 1f);
            AddParameter(controller, IntensityBuilder.Smoothed, AnimatorControllerParameterType.Float, 1f);
            AddParameter(controller, IntensityBuilder.Factor, AnimatorControllerParameterType.Float, i.factor);
            foreach (var name in i.external) AddParameter(controller, name, AnimatorControllerParameterType.Float, 0f);
            return new List<ChildMotion>
            {
                Child(EffectGroup.ZeroClip(new[] { i.smoothing })),
                Child(i.raw),
                Child(EffectGroup.Smooth(i.smoothing)),
            };
        }

        /// <summary>Clip that makes preset <paramref name="active"/> the live one (-1 = rest, everything off).</summary>
        static AnimationClip MakeClip(BreastAnimatorInputs inputs, Dictionary<(VRCRotationConstraint, int), EditorCurveBinding> bindings, string name, int active,
            ClipPart part = ClipPart.Both)
        {
            var clip = new AnimationClip { name = name };
            const float end = 1f / 60f;
            foreach (var c in part == ClipPart.Active ? new List<VRCRotationConstraint>() : inputs.constraints)
            {
                for (int s = 0; s <= inputs.presetRoots.Count; s++)
                {
                    float weight = s == active + 1 ? 1f : 0f; // source 0 = rest, source k + 1 = preset k
                    AnimationUtility.SetEditorCurve(clip, bindings[(c, s)], AnimationCurve.Constant(0f, end, weight));
                }
            }
            for (int k = 0; part != ClipPart.Weights && k < inputs.presetRoots.Count; k++)
            {
                foreach (var root in inputs.presetRoots[k])
                {
                    string path = AnimationUtility.CalculateTransformPath(root, inputs.avatarRoot.transform);
                    var binding = EditorCurveBinding.FloatCurve(path, typeof(GameObject), "m_IsActive");
                    AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0f, end, k == active ? 1f : 0f));
                }
            }
            return clip;
        }

        static BlendTree Tree1D(string parameter, List<Motion> motions, float[] thresholds)
        {
            var tree = Tree1D(parameter, motions);
            var children = tree.children;
            for (int i = 0; i < children.Length; i++) children[i].threshold = thresholds[i];
            tree.children = children;
            return tree;
        }

        /// <summary>1D tree with children at thresholds 0, 1, 2, ...</summary>
        static BlendTree Tree1D(string parameter, List<Motion> motions)
        {
            var tree = new BlendTree
            {
                name = parameter,
                blendType = BlendTreeType.Simple1D,
                blendParameter = parameter,
                useAutomaticThresholds = false,
            };
            var children = new ChildMotion[motions.Count];
            for (int i = 0; i < children.Length; i++)
                children[i] = new ChildMotion { motion = motions[i], threshold = i, timeScale = 1f };
            tree.children = children;
            return tree;
        }
    }
}
