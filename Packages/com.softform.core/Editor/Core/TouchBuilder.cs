using System.Collections.Generic;
using nadena.dev.ndmf;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Contact.Components;
using static Softform.Core.PostureLayout;

namespace Softform.Core
{
    /// <summary>
    /// Lets a touch contact through only while its audience is switched on: <c>output = raw x toggle of the sender's audience</c>.
    /// One audience: a plain toggle. Both audiences: the receiver reports who owns the sender (<c>_SenderType</c>: 1 = own avatar,
    /// anything else = others) and that picks the toggle. A null toggle means that audience is always on.
    /// </summary>
    internal sealed class TouchGate
    {
        public string raw;
        public string output;
        public string senderType;                  // null = one audience only
        public string toggle;                      // one audience: its toggle
        public string othersToggle, selfToggle;    // both audiences
    }

    /// <summary>What the touch and grab part of the animator needs.</summary>
    internal sealed class TouchAnimatorInputs
    {
        /// <summary>Raw touch contacts, smoothed with separate attack and release.</summary>
        public readonly List<SmoothDef> smoothing = new List<SmoothDef>();
        /// <summary>Gates in front of the smoothing inputs (only for audiences that have a radial toggle).</summary>
        public readonly List<TouchGate> gates = new List<TouchGate>();
        /// <summary>Radial toggles that exist (null = Always or Off): the module's TouchOthers and TouchSelf.</summary>
        public string othersToggle, selfToggle;
        /// <summary>Flatten per side, weighted by the smoothed touch value (the inputs are already gated by the audience toggles).</summary>
        public readonly List<EffectDef> touchEffects = new List<EffectDef>();
        /// <summary>Per preset: stretch and squish per side, weighted by the PhysBone outputs. Gated by BP/Ready.</summary>
        public readonly List<List<EffectDef>> grabEffects = new List<List<EffectDef>>();
        /// <summary>Animator floats written at runtime (contact outputs, smoothed values and the smoothing helpers), default 0.</summary>
        public readonly List<string> floats = new List<string>();
        /// <summary>Receivers any audience can trigger: enabled while one of <see cref="receiverToggles"/> is on (empty list = always).</summary>
        public readonly List<Transform> receivers = new List<Transform>();
        public readonly List<string> receiverToggles = new List<string>();
        /// <summary>Receivers and senders only other players' avatars matter for (the mutual squash): enabled with Touch Others.</summary>
        public readonly List<Transform> othersReceivers = new List<Transform>();
        public readonly List<string> othersReceiverToggles = new List<string>();
        /// <summary>The per-side receivers whose size and position follow the avatar's size parameter.</summary>
        public readonly List<SizeFollower> sizeFollowers = new List<SizeFollower>();

        public bool HasGrab
        {
            get
            {
                foreach (var list in grabEffects) if (list.Count > 0) return true;
                return false;
            }
        }
    }

    /// <summary>
    /// Touch and grab: per-side touch receivers (other hands flatten the breast), the flatten effect, and the stretch / squish
    /// the PhysBone reports when the breast is grabbed. The effects are scale deltas on the real deform bones.
    /// </summary>
    internal static class TouchBuilder
    {
        const float FlattenScale = 0.35f;       // s = 1 - 0.35 x Touch Amount along the axis facing the torso
        const float GrabStretchScale = 0.30f;   // s = 1 + 0.30 x Touch Amount along the chain
        const float GrabSquishScale = 0.25f;    // s = 1 - 0.25 x Touch Amount along the chain
        const float Attack = 0.25f;             // per frame at 72 fps: presses in quickly
        const float Release = 0.08f;            // per frame at 72 fps: recovers slowly (the marshmallow feel)
        const float TopSquashScale = 0.25f;     // vertical squash from the top receiver
        const float ImpactSquashScale = 0.25f;  // extra flatten from a hit
        const float ImpactAttack = 0.8f;        // the OnEnter pulse lasts one frame, so it has to be taken almost at once
        const float ImpactRelease = 0.15f;
        const float BounceSquashScale = 0.35f;  // the slap bounce: squash along the axis facing the hand at strength 1
        const float BounceReboundScale = 0.25f; // ... and the stretch on the rebound
        const float BouncePush = 0.35f;         // fraction of the radius the bone is shoved in, and pulled back out on the rebound
        const float TouchKick = 0.25f;          // physics kick: fraction of the radius the PhysBone anchor is shoved toward the body at Touch Amount 1 (press and release jiggle)
        const string MutualTag = "BP_Mutual";

        /// <summary>
        /// The anchor shove of the physics kick, in <paramref name="root"/>'s parent space: <paramref name="meters"/> (world) toward the body.
        /// Moving the PhysBone root makes the chain lag and swing with the preset's own physics; the real bone only copies the rotation.
        /// </summary>
        internal static Vector3 KickDelta(Transform root, Vector3 towardBody, float meters)
        {
            var world = towardBody.normalized * meters;
            return root.parent ? root.parent.InverseTransformVector(world) : world;
        }

        /// <summary>
        /// Animator floats of the slap bounce of one side: the squash half and the rebound half of a damped oscillation, both 0..1. They are written
        /// by the slap layer (<see cref="AnimatorBuilder"/>) and weight the bounce effects built here.
        /// </summary>
        internal static string BounceParam(RegionNames names, string side, bool rebound) => $"{names.prefix}/Bounce{(rebound ? "B" : "")}/{side}";

        /// <summary>
        /// <paramref name="approach"/> is the world direction the hands come from toward the region (breast: the avatar's forward; glutes: backward).
        /// <paramref name="impactPush"/> &gt; 0 also pushes the bone away from the hand, by that fraction of the region's radius, on a hit.
        /// <paramref name="kickRootsL"/> / <paramref name="kickRootsR"/> (the PhysBone roots of each side, every preset variant) switch on the physics
        /// kick: a touch also shoves those roots toward the body so the PhysBone jiggles on press and release.
        /// </summary>
        internal static TouchAnimatorInputs Build(BuildContext ctx, SoftformRegion b, BreastPlan plan, BreastLayout layout,
            List<(string left, string right)> presetPrefixes, RegionNames names, Vector3 approach, float impactPush = 0f, float bounce = 0f,
            IReadOnlyList<Transform> kickRootsL = null, IReadOnlyList<Transform> kickRootsR = null)
        {
            var t = new TouchAnimatorInputs();
            var root = ctx.AvatarRootTransform;
            var forward = approach;
            var sides = Sides(plan);

            if (plan.touch)
            {
                bool othersOn = plan.touchOthers != TouchMode.Off, selfOn = plan.touchSelf != TouchMode.Off;
                t.othersToggle = plan.TouchOthersMenu ? names.TouchOthers : null;
                t.selfToggle = plan.TouchSelfMenu ? names.TouchSelf : null;
                // Any-audience receivers stay on for good when one built audience is Always; otherwise they follow the radial toggles.
                bool anyAlways = (othersOn && t.othersToggle == null) || (selfOn && t.selfToggle == null);
                if (!anyAlways)
                {
                    if (t.othersToggle != null) t.receiverToggles.Add(t.othersToggle);
                    if (t.selfToggle != null) t.receiverToggles.Add(t.selfToggle);
                }
                if (t.othersToggle != null) t.othersReceiverToggles.Add(t.othersToggle);

                // Own and other hands, from the front: flatten toward the torso.
                bool kicks = kickRootsL != null || kickRootsR != null;
                var kinds = new List<Kind> { new Kind { name = "Touch", allowSelf = true, direction = forward, squash = FlattenScale, kick = kicks ? TouchKick * b.touchAmount : 0f } };
                // Hands from above: vertical squash.
                if (plan.touchTop) kinds.Add(new Kind { name = "Top", allowSelf = true, direction = root.up, squash = TopSquashScale });
                // A fast hit: one frame OnEnter pulse, so a fast attack and a medium release give a short extra flatten.
                if (plan.touchImpact)
                    kinds.Add(new Kind
                    {
                        name = "Hit", type = ContactReceiver.ReceiverType.OnEnter, allowSelf = true, direction = forward,
                        squash = ImpactSquashScale, attack = ImpactAttack, release = ImpactRelease, minVelocity = b.impactMinVelocity, push = impactPush,
                        bounce = bounce,
                    });
                // Another Softform avatar's chest sender (a hug): never the own sender, so allowSelf stays off.
                if (plan.touchMutual)
                    kinds.Add(new Kind { name = "Mutual", tags = new[] { MutualTag }, allowSelf = false, direction = forward, squash = FlattenScale });

                foreach (var (chain, isLeft) in sides)
                    foreach (var kind in kinds)
                        AddKind(t, b, plan, names, isLeft ? layout.left : layout.right, chain[0], AnimationUtility.CalculateTransformPath(chain[0], root), kind,
                            root, isLeft ? kickRootsL : kickRootsR);

                if (plan.touchMutual) AddMutualSender(t, plan, layout, names, forward);
            }

            // Grab outputs of each preset's PhysBone, applied only while that preset is the active one.
            for (int k = 0; k < presetPrefixes.Count; k++)
            {
                var list = new List<EffectDef>();
                foreach (var (chain, isLeft) in sides)
                {
                    var bone = chain[0];
                    string side = isLeft ? "L" : "R";
                    string prefix = isLeft ? presetPrefixes[k].left : presetPrefixes[k].right;
                    string path = AnimationUtility.CalculateTransformPath(bone, root);
                    int axis = DominantAxis(bone.InverseTransformDirection(ChainDirection(chain)));
                    var restScale = bone.localScale;

                    var stretch = new EffectDef { name = $"{names.obj} Grab P{k} Stretch {side}", weightParam = prefix + "_Stretch" };
                    GravityBuilder.Vec(stretch, path, "m_LocalScale",
                        Vector3.Scale(restScale, VolumeScaleOnAxis(axis, 1f + GrabStretchScale * b.touchAmount)), restScale);
                    var squish = new EffectDef { name = $"{names.obj} Grab P{k} Squish {side}", weightParam = prefix + "_Squish" };
                    GravityBuilder.Vec(squish, path, "m_LocalScale",
                        Vector3.Scale(restScale, VolumeScaleOnAxis(axis, 1f - GrabSquishScale * b.touchAmount)), restScale);
                    list.Add(stretch);
                    list.Add(squish);
                }
                t.grabEffects.Add(list);
            }
            return t;
        }

        /// <summary>One kind of touch input on one side: a receiver, its smoothing and a squash effect, all named after the kind.</summary>
        sealed class Kind
        {
            public string name;
            public ContactReceiver.ReceiverType type = ContactReceiver.ReceiverType.Proximity;
            public string[] tags = { "Hand", "Finger" }; // the SDK's built-in hand and finger tags
            public bool allowSelf;      // the own hands can trigger it (when Touch Self is on); false = other players only
            public float attack = Attack, release = Release;
            public Vector3 direction;   // world: the receiver sits this way from the breast centre, and this is the axis it squashes
            public float squash;        // fraction removed along that axis at Touch Amount 1
            public float minVelocity;
            public float push;          // fraction of the radius the bone is also pushed away from the hand at full weight (0 = none)
            public float bounce;        // strength of the exaggerated bounce after the hit (0 = none)
            public float kick;          // fraction of the radius the PhysBone anchor is shoved toward the body at full weight (0 = none)
        }

        static void AddKind(TouchAnimatorInputs t, SoftformRegion b, BreastPlan plan, RegionNames names, SideLayout layout, Transform bone, string path, Kind k,
            Transform avatarRoot, IReadOnlyList<Transform> kickRoots)
        {
            string side = layout.left ? "L" : "R";
            bool othersAud = plan.touchOthers != TouchMode.Off;
            bool selfAud = k.allowSelf && plan.touchSelf != TouchMode.Off;
            if (!othersAud && !selfAud) return; // nobody can trigger it

            // <P>/Prox/<Kind><Side> (raw contact) -> [gate] -> <P>/<Kind>/<Side> (smoothed); Touch keeps the names of the first version
            string raw = $"{names.prefix}/Prox/{k.name}{side}";
            string input = raw;
            // Only an audience with a radial toggle needs a gate. Both audiences: the sender's owner picks the toggle.
            bool bySender = othersAud && selfAud && (t.othersToggle != null || t.selfToggle != null);
            string single = selfAud ? t.selfToggle : t.othersToggle;
            if (bySender || (!(othersAud && selfAud) && single != null))
            {
                var gate = new TouchGate
                {
                    raw = raw,
                    output = raw + "_Gated",
                    senderType = bySender ? raw + ContactReceiver.PARAM_SENDER_TYPE : null,
                    toggle = bySender ? null : single,
                    othersToggle = t.othersToggle,
                    selfToggle = t.selfToggle,
                };
                t.gates.Add(gate);
                t.floats.Add(gate.output);
                if (bySender) t.floats.Add(gate.senderType);
                input = gate.output;
            }
            var def = new SmoothDef { input = input, output = $"{names.prefix}/{k.name}/{side}", attack = k.attack, release = k.release };
            t.smoothing.Add(def);
            t.floats.AddRange(new[] { raw, def.input, def.output, def.DiffParam, def.FactorParam });

            var go = ProxyChainBuilder.NewChild($"{names.obj}_{k.name}_{side}", layout.bone);
            // on the side the hand comes from, not on the far side; the slap (Hit) volume has its own offset and size
            bool hit = k.name == "Hit";
            bool touchVolume = k.name == "Touch" || k.name == "Mutual"; // the touch contact has its own offset and radius too
            go.position = hit ? layout.HitCenter(k.direction) : touchVolume ? layout.TouchCenter(k.direction) : layout.CenterWorld + k.direction * (0.5f * layout.fitRadius);
            var r = go.gameObject.AddComponent<VRCContactReceiver>();
            r.shapeType = ContactBase.ShapeType.Sphere;
            r.radius = layout.ToLocal(hit ? layout.HitRadius : touchVolume ? layout.TouchVolumeRadius : layout.touchRadius); // Top keeps the fitted radius x Contact Size, kept clear of the other breast
            r.position = Vector3.zero;
            r.receiverType = k.type;
            r.minVelocity = k.minVelocity;
            r.collisionTags = new List<string>(k.tags);
            r.allowSelf = selfAud;
            r.allowOthers = othersAud;
            r.localOnly = false; // every client computes the same value
            r.parameter = raw;
            if (bySender) r.advancedParameters = ContactReceiver.AdvancedParameter.SenderType;
            (k.allowSelf ? t.receivers : t.othersReceivers).Add(go);
            t.sizeFollowers.Add(new SizeFollower { transform = go, left = layout.left, direction = k.direction, fraction = 0.5f, hit = hit, touch = touchVolume });

            // Squash the bone-local axis closest to the receiver's direction, volume preserving.
            int axis = DominantAxis(bone.InverseTransformDirection(k.direction));
            var restScale = bone.localScale;
            var effect = new EffectDef { name = $"{names.obj} {k.name} {side}", weightParam = def.output };
            GravityBuilder.Vec(effect, path, "m_LocalScale",
                Vector3.Scale(restScale, VolumeScaleOnAxis(axis, 1f - k.squash * b.touchAmount)), restScale);
            if (k.push > 0f && bone.parent)
            {
                // a slap also shoves the bone away from the hand (an additive delta, like the squash)
                var restPosition = bone.localPosition;
                var shove = bone.parent.InverseTransformVector(-k.direction * (k.push * layout.fitRadius));
                GravityBuilder.Vec(effect, path, "m_LocalPosition", restPosition + shove, restPosition);
            }
            if (k.kick > 0f && kickRoots != null)
            {
                // The physics kick: the same weight also shoves each PhysBone root toward the body (rest + delta, like the squash), so the chain
                // swings and settles by the preset instead of only flattening. Other players' hands can never push a PhysBone, this is how they do.
                foreach (var kickRoot in kickRoots)
                {
                    if (!kickRoot) continue;
                    var rest = kickRoot.localPosition;
                    GravityBuilder.Vec(effect, AnimationUtility.CalculateTransformPath(kickRoot, avatarRoot), "m_LocalPosition",
                        rest + KickDelta(kickRoot, -k.direction, k.kick * layout.fitRadius), rest);
                }
            }
            t.touchEffects.Add(effect);

            if (k.bounce > 0f)
            {
                // The slap bounce: a damped oscillation written into two floats by the slap layer. Its positive half squashes the bone and shoves it
                // toward the body, its negative half (the rebound) stretches it and pulls it back out, so the glute wobbles instead of just flattening.
                string squashParam = BounceParam(names, side, false), reboundParam = BounceParam(names, side, true);
                t.floats.Add(squashParam);
                t.floats.Add(reboundParam);
                var squashed = new EffectDef { name = $"{names.obj} Bounce {side}", weightParam = squashParam };
                var rebound = new EffectDef { name = $"{names.obj} Rebound {side}", weightParam = reboundParam };
                GravityBuilder.Vec(squashed, path, "m_LocalScale",
                    Vector3.Scale(restScale, VolumeScaleOnAxis(axis, 1f - BounceSquashScale * k.bounce)), restScale);
                GravityBuilder.Vec(rebound, path, "m_LocalScale",
                    Vector3.Scale(restScale, VolumeScaleOnAxis(axis, 1f + BounceReboundScale * k.bounce)), restScale);
                if (bone.parent)
                {
                    var restPosition = bone.localPosition;
                    var inward = bone.parent.InverseTransformVector(-k.direction * (BouncePush * k.bounce * layout.fitRadius));
                    GravityBuilder.Vec(squashed, path, "m_LocalPosition", restPosition + inward, restPosition);
                    GravityBuilder.Vec(rebound, path, "m_LocalPosition", restPosition - inward, restPosition);
                }
                t.touchEffects.Add(squashed);
                t.touchEffects.Add(rebound);
            }
        }

        /// <summary>The chest sender other Softform avatars' mutual receivers listen to, between the breasts and in front.</summary>
        static void AddMutualSender(TouchAnimatorInputs t, BreastPlan plan, BreastLayout layout, RegionNames names, Vector3 forward)
        {
            var chest = (plan.leftChain ?? plan.rightChain)[0].parent;
            var centre = Vector3.zero;
            float radius = 0f;
            int count = 0;
            foreach (var side in layout.Sides)
            {
                centre += side.CenterWorld;
                radius += side.fitRadius;
                count++;
            }
            if (count == 0) return;
            centre /= count;
            radius /= count;

            var go = ProxyChainBuilder.NewChild(names.obj + "_Mutual_Sender", chest);
            go.position = centre + forward * (0.5f * radius);
            var sender = go.gameObject.AddComponent<VRCContactSender>();
            sender.shapeType = ContactBase.ShapeType.Sphere;
            sender.radius = radius / go.lossyScale.x;
            sender.position = Vector3.zero;
            sender.collisionTags = new List<string> { MutualTag };
            sender.localOnly = false; // every client computes the same squash
            t.othersReceivers.Add(go); // Touch Others off also silences the sender, so the other avatar stops reacting
        }

        /// <summary>World direction along the chain (base to its first child); a single-bone chain follows its up axis like the proxy tip does.</summary>
        static Vector3 ChainDirection(List<Transform> chain)
        {
            if (chain.Count > 1)
            {
                var d = chain[1].position - chain[0].position;
                if (d.sqrMagnitude > 1e-10f) return d;
            }
            return chain[0].up;
        }

        static List<(List<Transform> chain, bool left)> Sides(BreastPlan plan)
        {
            var list = new List<(List<Transform>, bool)>();
            if (plan.leftChain != null) list.Add((plan.leftChain, true));
            if (plan.rightChain != null) list.Add((plan.rightChain, false));
            return list;
        }
    }
}
