using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace Softform.Core
{
    /// <summary>The colliders the glute PhysBones list: one capsule per thigh, optionally a floor plane, and optionally one capsule per glute. Null = not built.</summary>
    internal sealed class GluteColliders
    {
        public VRCPhysBoneCollider left, right, floor;
        /// <summary>The glute-to-glute colliders (each side's PhysBone lists the other side's); null when they are off.</summary>
        public BreastColliders glute;
    }

    /// <summary>
    /// Thigh capsules and the floor plane. They are built from the component's toggles only: nothing goes to the radial menu or the synced
    /// parameters. A thigh capsule follows the leg, so when it rises to sit it pushes the glute proxies outward and back.
    /// </summary>
    internal static class GluteColliderBuilder
    {
        /// <summary>The thigh bone of a side: the manual override, otherwise the humanoid upper leg (null when neither exists).</summary>
        internal static Transform ThighBone(SoftformGlutes g, bool left)
        {
            var manual = left ? g.leftThigh : g.rightThigh;
            if (manual) return manual;
            var avatar = g.GetComponentInParent<VRCAvatarDescriptor>(true);
            var animator = avatar ? avatar.GetComponent<Animator>() : null;
            if (!animator || !animator.isHuman) return null;
            return animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
        }

        /// <summary>The knee end of the thigh capsule: the humanoid lower leg, otherwise the thigh's first child (null when there is none).</summary>
        static Transform KneeBone(SoftformGlutes g, Transform thigh, bool left)
        {
            var avatar = g.GetComponentInParent<VRCAvatarDescriptor>(true);
            var animator = avatar ? avatar.GetComponent<Animator>() : null;
            if (animator && animator.isHuman)
            {
                var lower = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                if (lower && lower.IsChildOf(thigh) && lower != thigh) return lower;
            }
            return thigh.childCount > 0 ? thigh.GetChild(0) : null;
        }

        /// <summary>Builds the colliders for the assigned sides. <paramref name="layout"/> is the glute shape (see <see cref="GluteLayout"/>).</summary>
        internal static GluteColliders Build(SoftformGlutes g, Transform avatarRoot, BreastLayout layout)
        {
            var result = new GluteColliders();
            if (g.gluteColliders && layout != null && layout.left != null && layout.right != null)
                result.glute = ColliderBuilder.Build(layout, "SF_GP_Collider_");
            if (g.thighColliders)
            {
                if (g.leftBase) result.left = Thigh(g, avatarRoot, true);
                if (g.rightBase) result.right = Thigh(g, avatarRoot, false);
            }
            if (g.floorPlane) result.floor = Floor(g, avatarRoot);
            return result;
        }

        /// <summary>
        /// Where a thigh capsule goes: the thigh bone, the capsule's centre and axis (world, pointing to the knee) and the bone-to-knee length.
        /// False when there is no thigh bone or knee. The build and the scene gizmo both use it.
        /// </summary>
        internal static bool ThighShape(SoftformGlutes g, Transform avatarRoot, bool left, out Transform thigh, out Vector3 center, out Vector3 axis, out float length)
        {
            center = axis = Vector3.zero;
            length = 0f;
            thigh = ThighBone(g, left);
            if (!thigh) return false;
            var knee = KneeBone(g, thigh, left);
            if (!knee) return false;

            var offset = RequestedOffset(g, left);
            if (!left) offset.x = -offset.x; // X is outward: the character's left is +X when it faces +Z
            axis = knee.position - thigh.position;
            length = axis.magnitude;
            if (length < 1e-4f) return false;
            axis /= length;
            center = thigh.position + axis * (0.5f * length) + avatarRoot.rotation * offset;
            length *= RequestedLength(g, left); // scaled about the centre
            return true;
        }

        sealed class AutoFit
        {
            public string key;
            public FitResult fit;
        }

        static readonly System.Collections.Generic.Dictionary<int, AutoFit> AutoFits = new System.Collections.Generic.Dictionary<int, AutoFit>();

        /// <summary>
        /// AutoDetect mode (experimental): the thigh measured from the body mesh. Only its radius is used: the vertices that follow the thigh bone
        /// include the whole leg below it, so the measured length and centre are not trusted. False in Manual mode, without a target mesh, or when
        /// the measurement fails (the manual radius is used then). Cached until the mesh, the bone or its pose changes.
        /// </summary>
        internal static bool AutoThighFit(SoftformGlutes g, bool left, Transform thigh, out CapsuleFit capsule)
        {
            capsule = default;
            if (g.colliderMode != ColliderMode.AutoDetect || !g.targetMesh || !g.targetMesh.sharedMesh || !thigh) return false;

            int id = g.GetInstanceID() * 2 + (left ? 0 : 1);
            string key = $"{g.targetMesh.GetInstanceID()}:{g.targetMesh.sharedMesh.GetInstanceID()}:{thigh.GetInstanceID()}:{thigh.localPosition:F4}:{thigh.localRotation:F4}";
            if (!AutoFits.TryGetValue(id, out var cached) || cached.key != key)
            {
                cached = new AutoFit { key = key, fit = BreastFit.Measure(g.targetMesh, new[] { thigh }, null)[0] };
                AutoFits[id] = cached;
            }
            capsule = cached.fit.capsule;
            return cached.fit.status == FitStatus.Ok && capsule.valid && capsule.radius > 1e-4f;
        }

        /// <summary>Forgets the thigh measurements (the Re-detect button).</summary>
        internal static void ClearAutoFits() => AutoFits.Clear();

        // The right side has its own values only when Mirror L/R is off; both sides use the same axes (X outward).
        internal static float RequestedRadius(SoftformGlutes g, bool left)
        {
            // AutoDetect: the measured radius (the manual one is ignored while the measurement works)
            var thigh = ThighBone(g, left);
            if (thigh && AutoThighFit(g, left, thigh, out var fit)) return fit.radius;
            return left || g.mirrorLR ? g.thighRadius : g.thighRadiusRight;
        }
        internal static Vector3 RequestedOffset(SoftformGlutes g, bool left) => left || g.mirrorLR ? g.thighOffset : g.thighOffsetRight;
        internal static float RequestedLength(SoftformGlutes g, bool left) => left || g.mirrorLR ? g.thighLength : g.thighLengthRight;

        const float RestMargin = 0.003f;     // meters of clearance between the thigh capsule and the glute at rest
        const float MinThighRadius = 0.02f;  // below this there is no room for a useful capsule: it is not built

        internal static Transform AvatarRoot(SoftformGlutes g)
        {
            var avatar = g.GetComponentInParent<VRCAvatarDescriptor>(true);
            return avatar ? avatar.transform : g.transform.root;
        }

        /// <summary>
        /// The PhysBone radius: the component's, grown by <paramref name="shapeScale"/> (the size blendshape adjustments at the size the avatar
        /// loads with, <see cref="BreastLayout.shapeScale"/>), and with Limit radius to neighbour never more than 0.45 x the distance between the
        /// two glute bases, so grabbing one glute cannot move the other.
        /// </summary>
        internal static float PhysBoneRadius(SoftformGlutes g, float shapeScale = 1f)
        {
            float radius = g.radius * shapeScale;
            if (!g.limitRadiusToNeighbour || !g.leftBase || !g.rightBase) return radius;
            return Mathf.Max(0.02f, Mathf.Min(radius, BreastLayout.MaxFractionOfDistance * Vector3.Distance(g.leftBase.position, g.rightBase.position)));
        }

        /// <summary>The glute chain at rest (world points, with a fallback tip for a single bone) and the PhysBone collision radius in world units.</summary>
        static Vector3[] GlutePoints(SoftformGlutes g, bool left, out float physBoneRadius)
        {
            physBoneRadius = 0f;
            var bone = left ? g.leftBase : g.rightBase;
            if (!bone) return new Vector3[0];
            var chain = BreastPlan.ResolveChain(bone, left ? g.leftEnd : g.rightEnd, out string error);
            if (error != null) return new Vector3[0];
            var s = bone.lossyScale;
            physBoneRadius = PhysBoneRadius(g) * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            var points = new System.Collections.Generic.List<Vector3>();
            foreach (var t in chain) points.Add(t.position);
            if (points.Count == 1) points.Add(chain[0].position + chain[0].up * BreastPlan.FallbackTipLength);
            return points.ToArray();
        }

        /// <summary>
        /// The largest thigh capsule radius (up to the requested one) that does not touch the glute's PhysBone at rest. A PhysBone pushes every bone
        /// that is inside a collider out of it, even at rest, so a capsule that overlaps the glute would hold it displaced all the time. Returns 0 when
        /// there is no room for a capsule of at least <see cref="MinThighRadius"/>.
        /// </summary>
        internal static float SafeRadius(SoftformGlutes g, bool left, Vector3 center, Vector3 axis, float length)
        {
            float requested = RequestedRadius(g, left);
            if (g.thighKeepSize) return requested; // the user's size, exactly (Overlaps tells whether it will hold the glute displaced)
            var points = GlutePoints(g, left, out float physBoneRadius);
            if (points.Length < 2) return requested;
            // When the avatar's size slider grows the glutes, the capsule is scaled up with it (about its own centre), but the glute's PhysBone
            // stays as it was at load. So the capsule must clear the glute at its largest size, not only at the size the avatar loads with.
            float growth = Mathf.Max(1f, GluteLayout.MaxGrowth(g, left));
            for (float r = requested; r >= MinThighRadius; r *= 0.9f)
                if (Clears(points, physBoneRadius, growth, center, axis, length, r)) return r;
            return 0f;
        }

        /// <summary>True when a capsule of radius <paramref name="r"/> (scaled by <paramref name="growth"/> about its centre) stays clear of the glute chain.</summary>
        static bool Clears(Vector3[] points, float physBoneRadius, float growth, Vector3 center, Vector3 axis, float length, float r)
        {
            float half = growth * Mathf.Max(0f, 0.5f * length - r); // the capsule's core is shorter than the bone by the two end caps
            Vector3 a = center - axis * half, b = center + axis * half;
            float nearest = float.MaxValue;
            for (int i = 0; i + 1 < points.Length; i++) nearest = Mathf.Min(nearest, SegmentDistance(points[i], points[i + 1], a, b));
            return nearest >= r * growth + physBoneRadius + RestMargin;
        }

        /// <summary>True when the capsule at the requested size would touch the glute at its largest size (what the auto-fit avoids).</summary>
        internal static bool Overlaps(SoftformGlutes g, bool left)
        {
            if (!ThighShape(g, AvatarRoot(g), left, out _, out var center, out var axis, out float length)) return false;
            var points = GlutePoints(g, left, out float physBoneRadius);
            if (points.Length < 2) return false;
            float growth = Mathf.Max(1f, GluteLayout.MaxGrowth(g, left));
            return !Clears(points, physBoneRadius, growth, center, axis, length, RequestedRadius(g, left));
        }

        /// <summary>True when a thigh capsule is built for this side, and the radius it gets (never more than the requested one).</summary>
        internal static bool WillBuildThigh(SoftformGlutes g, bool left, out float radius)
        {
            radius = 0f;
            if (!g.thighColliders) return false;
            if (!ThighShape(g, AvatarRoot(g), left, out _, out var center, out var axis, out float length)) return false;
            radius = SafeRadius(g, left, center, axis, length);
            return radius > 0f;
        }

        /// <summary>Shortest distance between the segments p1-q1 and p2-q2 (closest points of two segments).</summary>
        static float SegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            const float eps = 1e-8f;
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            if (a <= eps && e <= eps) return r.magnitude;
            if (a <= eps)
            {
                s = 0f;
                t = Mathf.Clamp01(f / e);
            }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= eps)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom > eps ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f)
                    {
                        t = 0f;
                        s = Mathf.Clamp01(-c / a);
                    }
                    else if (t > 1f)
                    {
                        t = 1f;
                        s = Mathf.Clamp01((b - c) / a);
                    }
                }
            }
            return ((p1 + d1 * s) - (p2 + d2 * t)).magnitude;
        }

        static VRCPhysBoneCollider Thigh(SoftformGlutes g, Transform avatarRoot, bool left)
        {
            if (!ThighShape(g, avatarRoot, left, out var thigh, out var center, out var axis, out float length)) return null;
            float thighRadius = SafeRadius(g, left, center, axis, length);
            if (thighRadius <= 0f) return null; // no room at rest: building it would hold the glute displaced

            var holder = ProxyChainBuilder.NewChild("SF_GP_Thigh_" + (left ? "L" : "R"), thigh);
            holder.SetPositionAndRotation(center, Quaternion.FromToRotation(Vector3.up, axis));

            // The collider's size is in the holder's local units: divide by the bone's scale (an average, assuming a near-uniform scale).
            var scale = holder.lossyScale;
            float local = Mathf.Max(1e-5f, (Mathf.Abs(scale.x) + Mathf.Abs(scale.y) + Mathf.Abs(scale.z)) / 3f);
            var collider = holder.gameObject.AddComponent<VRCPhysBoneCollider>();
            collider.shapeType = VRCPhysBoneColliderBase.ShapeType.Capsule;
            collider.radius = thighRadius / local;
            collider.height = Mathf.Max(length, 2f * thighRadius) / local;
            collider.position = Vector3.zero;
            collider.globalCollision = VRCPhysBoneBase.AdvancedBool.False; // only the glute PhysBones list it
            return collider;
        }

        /// <summary>
        /// A plane at the avatar's floor. Assumption, not verified against the SDK source: the plane's normal is the holder's local +Y and bones
        /// are kept on that side (Inside Bounds off). Check it with the collider's scene gizmo.
        /// </summary>
        static VRCPhysBoneCollider Floor(SoftformGlutes g, Transform avatarRoot)
        {
            var holder = ProxyChainBuilder.NewChild("SF_GP_Floor", avatarRoot);
            holder.SetPositionAndRotation(avatarRoot.position + avatarRoot.up * g.floorOffset, avatarRoot.rotation);
            var collider = holder.gameObject.AddComponent<VRCPhysBoneCollider>();
            collider.shapeType = VRCPhysBoneColliderBase.ShapeType.Plane;
            collider.insideBounds = false;
            collider.position = Vector3.zero;
            collider.globalCollision = VRCPhysBoneBase.AdvancedBool.False;
            return collider;
        }
    }
}
