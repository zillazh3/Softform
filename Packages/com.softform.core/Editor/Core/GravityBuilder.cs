using System.Collections.Generic;
using nadena.dev.ndmf;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using static Softform.Core.PostureLayout;

namespace Softform.Core
{
    /// <summary>A splay pivot the animator rotates: one per side per preset.</summary>
    internal sealed class PivotInfo
    {
        public Transform pivot;
        public bool left;
        public float presetFactor;
    }

    /// <summary>
    /// Gravity and posture: the plumb sensor and posture receivers (created once per avatar), and the animator
    /// definitions (smoothing + effects) that turn the contacts into stretch, squash, spread, shift and splay.
    /// </summary>
    internal static class GravityBuilder
    {
        const float StretchScale = 0.30f;      // s = 1 + 0.30 x Stretch Amount
        const float SquashScale = 0.25f;       // s = 1 - 0.25 x Squash Amount
        const float LyingStretchScale = 0.20f; // s = 1 + 0.20 x Stretch Amount while lying on the back
        const float TogetherOfOffset = 0.5f;   // how far the breasts draw together, as a fraction of the full-amount offset
        const float OffsetOfHeight = 0.02f;    // full-amount offset, as a fraction of avatar height
        const float RightSideAsymmetry = 0.96f; // 4 % so the fall is not perfectly mirrored
        const string RawPrefix = "BP/Prox/";
        const string SmoothPrefix = "BP/Grav/";
        const string KFast = "BP/Grav/_kFast";
        const string KSlow = "BP/Grav/_kSlow";

        sealed class Sensors
        {
            public string tag;
            public Transform chest;
        }

        internal static GravityAnimatorInputs Build(BuildContext ctx, SoftformBuildState state, SoftformBreast b, BreastPlan plan,
            Transform chest, List<PivotInfo> pivots, SizeSource size)
        {
            var g = new GravityAnimatorInputs();
            // Gravity strength by breast size: only when the avatar's own size curve was detected.
            if (b.sizeAffectsGravity && size != null && size.Found)
                g.sizeGravity = SizeGravity.Compute(size.parameter, size.Min, size.Max, size.defaultValue, b.gravityAtSmallest, b.gravityAtLargest);
            var root = ctx.AvatarRootTransform;
            float height = AvatarHeight(ctx);
            var up = root.up;
            var forward = root.forward;
            var left = LeftAxis(plan, chest, root, up);

            g.constants[KFast] = SmoothingFactor(b.postureSmoothSeconds);
            g.constants[KSlow] = SmoothingFactor(b.splayAttackSeconds);

            if (plan.HasPosture)
            {
                string chestPath = AnimationUtility.CalculateTransformPath(chest, root);
                string key = (plan.Angle ? "angle:" : "plumb:") + chestPath;
                state.Sensors.GetOrCreate(key, () => plan.Angle
                    ? BuildAngleSensors(plan, chest, height, up, forward, left, g, b.contactScale)
                    : BuildSensors(ctx, plan, chest, height, up, forward, left, chestPath, g, b.contactScale));
                // A second module on the same avatar reuses the sensors; its params are declared by the first.
                Smooth(g, Posture.Front, KFast);
                Smooth(g, Posture.Back, KFast);
                if (plan.sideReceivers) { Smooth(g, Posture.SideL, KFast); Smooth(g, Posture.SideR, KFast); }
                if (plan.splay)
                {
                    SmoothSlow(g, Posture.Back);
                    if (plan.sideReceivers) { SmoothSlow(g, Posture.SideL); SmoothSlow(g, Posture.SideR); }
                }
            }
            else if (plan.gravityMode == GravityMode.UprightOnly)
            {
                g.declareUpright = true;
                g.floats.Add(SmoothPrefix + "Squash");
                g.smoothing.Add(new SmoothDef { input = "Upright", output = SmoothPrefix + "Squash", factorParam = KFast, invert = true });
            }

            AddPostureEffects(ctx, b, plan, g, height, up, forward, left);
            if (plan.splay) AddSplayEffects(ctx, b, g, height, up, forward, left, pivots);
            return g;
        }

        // ---------------------------------------------------------------- sensors

        static Sensors BuildSensors(BuildContext ctx, BreastPlan plan, Transform chest, float height, Vector3 up, Vector3 forward,
            Vector3 left, string chestPath, GravityAnimatorInputs g, float contactScale)
        {
            string tag = TagFor(ctx.AvatarRootObject.name, chestPath);
            var (center, length) = SensorGeometry(plan, chest, height, up, contactScale);

            // Plumb: a 2-transform PhysBone that hangs along gravity. Its tip carries the sender.
            var plumbRoot = ProxyChainBuilder.NewChild("SF_BP_Plumb", chest);
            plumbRoot.SetPositionAndRotation(center, chest.rotation);
            var tip = ProxyChainBuilder.NewChild("SF_BP_PlumbTip", plumbRoot);
            tip.SetPositionAndRotation(center - up * length, chest.rotation);

            var pb = plumbRoot.gameObject.AddComponent<VRCPhysBone>();
            pb.version = VRCPhysBoneBase.Version.Version_1_1;
            pb.integrationType = VRCPhysBoneBase.IntegrationType.Advanced;
            pb.rootTransform = plumbRoot;
            pb.pull = 0.05f;
            pb.spring = 0.1f;
            pb.stiffness = 0f;
            pb.gravity = 1f;
            pb.gravityFalloff = 0f;
            pb.immobile = 0f;
            pb.limitType = VRCPhysBoneBase.LimitType.None;
            pb.allowCollision = VRCPhysBoneBase.AdvancedBool.False;
            pb.allowGrabbing = VRCPhysBoneBase.AdvancedBool.False;

            var sender = tip.gameObject.AddComponent<VRCContactSender>();
            sender.shapeType = ContactBase.ShapeType.Sphere;
            sender.radius = length / 6f;
            sender.position = Vector3.zero;
            sender.collisionTags = new List<string> { tag };
            sender.localOnly = false; // every client computes the same posture

            AddReceiver(chest, center, "Front", Posture.Front, tag, length, up, forward, left, g);
            AddReceiver(chest, center, "Back", Posture.Back, tag, length, up, forward, left, g);
            if (plan.sideReceivers)
            {
                AddReceiver(chest, center, "Side_L", Posture.SideL, tag, length, up, forward, left, g);
                AddReceiver(chest, center, "Side_R", Posture.SideR, tag, length, up, forward, left, g);
            }
            return new Sensors { tag = tag, chest = chest };
        }

        /// <summary>
        /// The Angle mode's sensors: no contacts. One plumb PhysBone per axis whose rest direction points opposite to the positive posture,
        /// so its <c>_Angle</c> parameter (the end bone's angle from rest over 180 degrees) is 0 at the negative posture, 0.5 standing and 1
        /// at the positive one. The animator turns each into the same raw weights the receivers would write (see <see cref="AngleMap"/>).
        /// </summary>
        static Sensors BuildAngleSensors(BreastPlan plan, Transform chest, float height, Vector3 up, Vector3 forward, Vector3 left,
            GravityAnimatorInputs g, float contactScale)
        {
            var (center, length) = SensorGeometry(plan, chest, height, up, contactScale);
            // front/back: rest toward the back, so lying on the back reads 0 and face down reads 1
            AddAnglePhysBone(chest, center, "FB", -forward, length, Posture.Front, Posture.Back, g);
            // sides: rest toward the right, so lying on the right side reads 0 and on the left side reads 1
            if (plan.sideReceivers) AddAnglePhysBone(chest, center, "LR", -left, length, Posture.SideL, Posture.SideR, g);
            return new Sensors { tag = null, chest = chest };
        }

        static void AddAnglePhysBone(Transform chest, Vector3 center, string axis, Vector3 restDirection, float length, Posture positive, Posture negative,
            GravityAnimatorInputs g)
        {
            var root = ProxyChainBuilder.NewChild("SF_BP_Angle" + axis, chest);
            root.SetPositionAndRotation(center, chest.rotation);
            var tip = ProxyChainBuilder.NewChild("SF_BP_Angle" + axis + "Tip", root);
            tip.SetPositionAndRotation(center + restDirection * length, chest.rotation);

            var pb = root.gameObject.AddComponent<VRCPhysBone>();
            pb.version = VRCPhysBoneBase.Version.Version_1_1;
            pb.integrationType = VRCPhysBoneBase.IntegrationType.Advanced;
            pb.rootTransform = root;
            pb.pull = 0.05f;
            pb.spring = 0.1f;
            pb.stiffness = 0f;
            pb.gravity = 1f;
            pb.gravityFalloff = 0f;
            pb.immobile = 0f;
            pb.limitType = VRCPhysBoneBase.LimitType.None;
            pb.allowCollision = VRCPhysBoneBase.AdvancedBool.False;
            pb.allowGrabbing = VRCPhysBoneBase.AdvancedBool.False;
            pb.parameter = "SF_BP_Angle" + axis;

            // the PhysBone writes <parameter>_Angle; 0.5 (standing) until its first update so the neutral pose shows first
            string source = pb.parameter + "_Angle";
            g.constants[source] = 0.5f;
            g.floats.Add(RawParam(positive));
            g.floats.Add(RawParam(negative));
            g.angleMaps.Add(new AngleMap { source = source, positive = RawParam(positive), negative = RawParam(negative) });
        }

        /// <summary>
        /// Sensors sized and centred on the breasts. Centre = midpoint of the base bones. Length = the larger of the breast bone
        /// chain length (base to last bone, averaged over the sides) and half the distance between the base bones, times the
        /// "Contact Size" option. Detection only depends on distance / radius, so any size reads the same.
        /// </summary>
        static (Vector3 center, float length) SensorGeometry(BreastPlan plan, Transform chest, float height, Vector3 up, float scale)
        {
            float min = 0.02f * height; // guards a degenerate setup (zero-length chain, both bones on the same spot)
            float chainLength = BreastMetrics.MeanChainLength(plan.leftChain, plan.rightChain);

            Vector3 center;
            float spread;
            if (plan.leftChain != null && plan.rightChain != null)
            {
                Vector3 l = plan.leftChain[0].position, r = plan.rightChain[0].position;
                center = (l + r) * 0.5f;
                spread = 0.5f * Vector3.ProjectOnPlane(l - r, up).magnitude;
            }
            else
            {
                // one side only: centred on the chest at the bone's height, sized by the bone's sideways offset
                var offset = (plan.leftChain ?? plan.rightChain)[0].position - chest.position;
                center = chest.position + Vector3.Project(offset, up);
                spread = Vector3.ProjectOnPlane(offset, up).magnitude;
            }
            return (center, Mathf.Max(min, Mathf.Max(chainLength, spread) * scale));
        }

        static void AddReceiver(Transform chest, Vector3 center, string name, Posture p, string tag, float length, Vector3 up,
            Vector3 forward, Vector3 left, GravityAnimatorInputs g)
        {
            var t = ProxyChainBuilder.NewChild("SF_BP_Prox_" + name, chest);
            t.position = center + Direction(p, up, forward, left) * length;
            string param = RawParam(p);

            var r = t.gameObject.AddComponent<VRCContactReceiver>();
            r.shapeType = ContactBase.ShapeType.Sphere;
            r.radius = 0.75f * length;
            r.position = Vector3.zero;
            r.receiverType = ContactReceiver.ReceiverType.Proximity;
            r.collisionTags = new List<string> { tag };
            r.allowSelf = true;
            r.allowOthers = false;
            r.localOnly = false;
            r.parameter = param;
            g.floats.Add(param);
        }

        static string RawParam(Posture p) => RawPrefix + (p == Posture.SideL ? "SideL" : p == Posture.SideR ? "SideR" : p.ToString());
        static string SmoothParam(Posture p) => SmoothPrefix + (p == Posture.SideL ? "SideL" : p == Posture.SideR ? "SideR" : p.ToString());
        static string SlowParam(Posture p) => SmoothParam(p) + "Slow";

        static void Smooth(GravityAnimatorInputs g, Posture p, string factor)
        {
            g.floats.Add(SmoothParam(p));
            g.smoothing.Add(new SmoothDef { input = RawParam(p), output = SmoothParam(p), factorParam = factor });
        }

        static void SmoothSlow(GravityAnimatorInputs g, Posture p)
        {
            g.floats.Add(SlowParam(p));
            g.smoothing.Add(new SmoothDef { input = RawParam(p), output = SlowParam(p), factorParam = KSlow });
        }

        // ---------------------------------------------------------------- effects

        static void AddPostureEffects(BuildContext ctx, SoftformBreast b, BreastPlan plan, GravityAnimatorInputs g, float height,
            Vector3 up, Vector3 forward, Vector3 left)
        {
            var root = ctx.AvatarRootTransform;
            float offset = OffsetOfHeight * height;
            var sides = Sides(plan);
            float m = g.sizeGravity != null ? g.sizeGravity.amountScale : 1f;

            // bending forward: stretch toward gravity
            var front = NewEffect("SF_BP Front", SmoothParam(Posture.Front));
            // lying on the back: squash and spread
            var back = NewEffect("SF_BP Back", SmoothParam(Posture.Back));
            var sideL = NewEffect("SF_BP SideL", SmoothParam(Posture.SideL));
            var sideR = NewEffect("SF_BP SideR", SmoothParam(Posture.SideR));
            // Quest fallback: built-in Upright as squash intensity only
            var upright = NewEffect("SF_BP Upright", SmoothPrefix + "Squash");

            foreach (var (bone, isLeft) in sides)
            {
                string path = AnimationUtility.CalculateTransformPath(bone, root);
                var parent = bone.parent;
                Vector3 restScale = bone.localScale, restPos = bone.localPosition;
                float lateral = isLeft ? 1f : -1f;

                // Built at the largest size multiplier; the animator factor brings it down for smaller breasts.
                float stretch = b.stretchAmount * m, squash = b.squashAmount * m, spread = b.spreadAmount * m;
                float sStretch = 1f + StretchScale * stretch;
                float sSquash = Mathf.Max(0.2f, 1f - SquashScale * squash);
                float sLying = 1f + LyingStretchScale * stretch;

                // Face down and face up: the breasts stretch and draw a little toward each other, they do not separate.
                var together = -left * lateral * offset * spread * TogetherOfOffset;
                SetTransform(front, path, Vector3.Scale(restScale, VolumeScale(sStretch)),
                    restPos + parent.InverseTransformVector(forward * offset * stretch + together), restScale, restPos);
                SetTransform(back, path, Vector3.Scale(restScale, VolumeScale(sLying)),
                    restPos + parent.InverseTransformVector(together), restScale, restPos);
                SetTransform(sideL, path, restScale, restPos + parent.InverseTransformVector(left * offset * spread), restScale, restPos);
                SetTransform(sideR, path, restScale, restPos + parent.InverseTransformVector(-left * offset * spread), restScale, restPos);
                SetTransform(upright, path, Vector3.Scale(restScale, VolumeScale(sSquash)), restPos, restScale, restPos);
            }

            AddShape(ctx, b, front, "Grav_Stretch", b.driveStretchShape);
            AddShape(ctx, b, back, "Grav_Stretch", b.driveStretchShape); // lying on the back stretches (squash is for the upright fallback)
            AddShape(ctx, b, back, "Grav_Spread", b.driveSpreadShape);
            AddShape(ctx, b, upright, "Grav_Squash", b.driveSquashShape);

            if (plan.HasPosture)
            {
                Keep(g, front); Keep(g, back);
                if (plan.sideReceivers) { Keep(g, sideL); Keep(g, sideR); }
            }
            else if (plan.gravityMode == GravityMode.UprightOnly) Keep(g, upright);
        }

        static void AddSplayEffects(BuildContext ctx, SoftformBreast b, GravityAnimatorInputs g, float height,
            Vector3 up, Vector3 forward, Vector3 left, List<PivotInfo> pivots)
        {
            var root = ctx.AvatarRootTransform;
            float yawSign = YawSignToLeft(up, forward, left);
            float m = g.sizeGravity != null ? g.sizeGravity.amountScale : 1f;
            float offset = OffsetOfHeight * height * b.splayOffset * m;

            var postures = new List<Posture> { Posture.Back };
            if (b.sideReceivers) { postures.Add(Posture.SideL); postures.Add(Posture.SideR); }

            foreach (var posture in postures)
            {
                var e = NewEffect("SF_BP Splay " + posture, SlowParam(posture), absolute: true); // rotation: not additive
                foreach (var info in pivots)
                {
                    float c = SplayCoefficient(info.left, posture);
                    float asym = info.left ? 1f : RightSideAsymmetry;
                    float angle = c * yawSign * b.splayAngle * m * info.presetFactor * asym;
                    var parent = info.pivot.parent;
                    var axisInParent = parent.InverseTransformDirection(up);
                    var rot = Quaternion.AngleAxis(angle, axisInParent) * info.pivot.localRotation;
                    // toward the armpit: mostly sideways in the fall direction, a little up
                    var world = (left * (0.8f * c) + up * (0.2f * Mathf.Abs(c))) * offset * info.presetFactor;
                    string path = AnimationUtility.CalculateTransformPath(info.pivot, root);
                    SetRotation(e, path, rot, info.pivot.localRotation);
                    SetPosition(e, path, info.pivot.localPosition + parent.InverseTransformVector(world), info.pivot.localPosition);
                }
                Keep(g, e);
            }
        }

        static EffectDef NewEffect(string name, string weightParam, bool absolute = false) =>
            new EffectDef { name = name, weightParam = weightParam, absolute = absolute };

        static void Keep(GravityAnimatorInputs g, EffectDef e)
        {
            if (e.curves.Count > 0) g.effects.Add(e);
        }

        // Every setter takes the target value and the rest value: the effect clip stores the delta, the rest clip the rest.
        static void SetTransform(EffectDef e, string path, Vector3 scale, Vector3 position, Vector3 restScale, Vector3 restPosition)
        {
            Vec(e, path, "m_LocalScale", scale, restScale);
            SetPosition(e, path, position, restPosition);
        }

        static void SetPosition(EffectDef e, string path, Vector3 position, Vector3 rest) => Vec(e, path, "m_LocalPosition", position, rest);

        static void SetRotation(EffectDef e, string path, Quaternion q, Quaternion rest)
        {
            e.curves.Add((EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.x"), q.x, rest.x));
            e.curves.Add((EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.y"), q.y, rest.y));
            e.curves.Add((EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.z"), q.z, rest.z));
            e.curves.Add((EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.w"), q.w, rest.w));
        }

        internal static void Vec(EffectDef e, string path, string property, Vector3 v, Vector3 rest)
        {
            e.curves.Add((EditorCurveBinding.FloatCurve(path, typeof(Transform), property + ".x"), v.x, rest.x));
            e.curves.Add((EditorCurveBinding.FloatCurve(path, typeof(Transform), property + ".y"), v.y, rest.y));
            e.curves.Add((EditorCurveBinding.FloatCurve(path, typeof(Transform), property + ".z"), v.z, rest.z));
        }

        static void AddShape(BuildContext ctx, SoftformBreast b, EffectDef e, string shape, bool enabled)
        {
            if (!enabled || !b.targetMesh || !b.targetMesh.sharedMesh) return;
            int index = b.targetMesh.sharedMesh.GetBlendShapeIndex(shape);
            if (index < 0) return;
            string path = AnimationUtility.CalculateTransformPath(b.targetMesh.transform, ctx.AvatarRootTransform);
            e.curves.Add((EditorCurveBinding.FloatCurve(path, typeof(SkinnedMeshRenderer), "blendShape." + shape), 100f, b.targetMesh.GetBlendShapeWeight(index)));
        }

        // ---------------------------------------------------------------- helpers

        static List<(Transform bone, bool left)> Sides(BreastPlan plan)
        {
            var list = new List<(Transform, bool)>();
            if (plan.leftChain != null) list.Add((plan.leftChain[0], true));
            if (plan.rightChain != null) list.Add((plan.rightChain[0], false));
            return list;
        }

        internal static float AvatarHeight(BuildContext ctx)
        {
            var descriptor = ctx.AvatarRootObject.GetComponent<VRCAvatarDescriptor>();
            float h = descriptor ? descriptor.ViewPosition.y * ctx.AvatarRootTransform.lossyScale.y : 0f;
            return h > 0.2f ? h : 1.2f; // ViewPosition not set up: fall back to a typical eye height
        }

        /// <summary>Avatar-left axis from the two base bones, or from the single assigned bone's offset from the chest.</summary>
        static Vector3 LeftAxis(BreastPlan plan, Transform chest, Transform root, Vector3 up)
        {
            if (plan.leftChain != null && plan.rightChain != null)
            {
                var d = LeftDirection(plan.leftChain[0].position, plan.rightChain[0].position, up);
                if (d != Vector3.zero) return d;
            }
            else
            {
                var bone = (plan.leftChain ?? plan.rightChain)[0];
                var offset = Vector3.ProjectOnPlane(bone.position - chest.position, up);
                if (offset.sqrMagnitude > 1e-8f) return (plan.leftChain != null ? offset : -offset).normalized;
            }
            return root.right; // bone sits on the midline: cannot tell, assume the root's right axis points left
        }
    }
}
