using System.Collections.Generic;
using System.Linq;
using Softform.Core;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;

namespace Softform
{
    internal enum VolumeKind { PhysBone, Collider, Hit, Touch, Thigh, Floor, Custom }

    /// <summary>
    /// One shape the Scene View draws and the inspector lists, in world meters: a PhysBone radius along a chain, an assigned collider, the
    /// slap (Hit) receiver, the touch receiver, a thigh capsule or the floor plane. Built from the same <see cref="BreastLayout"/> the NDMF build
    /// uses, for both modules, so the preview shows what is built.
    /// </summary>
    internal sealed class Volume
    {
        public SoftformRegion region;
        public VolumeKind kind;
        public bool left;
        public Vector3 center;
        public Vector3 axis = Vector3.up;   // capsule axis (unit)
        public float radius;
        public float height;                // capsule total height; a sphere has 2 x radius
        public Vector3[] points;            // PhysBone: the chain, with a fallback tip for a single bone
        public AnimationCurve curve;        // PhysBone: radius multiplier along the chain
        public string chain = "";
        public bool built = true;           // false: previewed but not built (for example the colliders are off)
        public bool warn;                   // a thigh capsule as asked that is not built as asked
        public bool editable;               // the Scene View handles can edit it
        public VRCPhysBoneColliderBase collider; // Custom: the user's own component (the handles write to it); it has no side, so left stays true
        public int index;                   // Custom: its place in the resolved list, so two customs are never the same volume
        public bool plane;                  // Custom: an infinite plane (normal = axis), drawn like the floor

        public bool IsSphere => height <= 2f * radius + 1e-5f;
        public string ModuleName => Loc.T(region is SoftformGlutes ? "cv.glutes" : "cv.breasts");
        public string Tag => Loc.T("cv.tag." + kind);
        public string Title => kind == VolumeKind.Custom ? $"{ModuleName} · {Loc.T("cv.kind.Custom")}"
            : $"{ModuleName} · {Loc.T(left ? "cv.left" : "cv.right")} · {Loc.T("cv.kind." + kind)}";
        /// <summary>Where it belongs, for the Scene View panel: module, side and the bone chain.</summary>
        public string Subtitle => (kind == VolumeKind.Custom ? ModuleName : $"{ModuleName} · {Loc.T(left ? "cv.left" : "cv.right")}") + (chain.Length == 0 ? "" : " · " + chain);
        public string Description => chain.Length == 0 ? Title : $"{Title} · {chain}";

        public bool Is(Volume other) => other != null && other.region == region && other.kind == kind && other.left == left && other.warn == warn && other.index == index;
    }

    /// <summary>The volume the inspector and the Scene View both have selected (kept for the editor session).</summary>
    internal static class CollisionSelection
    {
        const string Key = "Softform.Collision.Selected";

        internal static void Select(Volume v)
        {
            SessionState.SetString(Key, $"{v.region.GetInstanceID()}|{(int)v.kind}|{(v.left ? 1 : 0)}|{v.index}");
            SceneView.RepaintAll();
        }

        /// <summary>Selects a module's left collider (the way in when a GameObject carries both modules).</summary>
        internal static void SelectModule(SoftformRegion r)
        {
            var first = CollisionVolumes.Collect(r).FirstOrDefault(v => v.kind == VolumeKind.Collider && v.left);
            if (first != null) Select(first);
        }

        /// <summary>Instance id of the component that owns the selected volume, or 0.</summary>
        internal static int OwnerId =>
            int.TryParse(SessionState.GetString(Key, "").Split('|')[0], out int id) ? id : 0;

        internal static bool IsSelected(Volume v)
        {
            var parts = SessionState.GetString(Key, "").Split('|');
            return parts.Length == 4 && parts[0] == v.region.GetInstanceID().ToString() && parts[1] == ((int)v.kind).ToString()
                   && parts[2] == (v.left ? "1" : "0") && parts[3] == v.index.ToString();
        }

        /// <summary>The selected volume of this component, or its first collider when nothing (or something of another component) is selected.</summary>
        internal static Volume Current(List<Volume> volumes) =>
            volumes.FirstOrDefault(v => !v.warn && IsSelected(v)) ?? volumes.FirstOrDefault(v => v.kind == VolumeKind.Collider && v.left) ?? volumes.FirstOrDefault();
    }

    internal static class CollisionVolumes
    {
        internal static Transform AvatarRoot(SoftformRegion r)
        {
            var avatar = r.GetComponentInParent<VRCAvatarDescriptor>(true);
            return avatar ? avatar.transform : r.transform.root;
        }

        /// <summary>The world direction the hands come from toward the region: the avatar's forward for the breasts, backward for the glutes.</summary>
        internal static Vector3 Approach(SoftformRegion r, Transform avatarRoot) => r is SoftformGlutes ? -avatarRoot.forward : avatarRoot.forward;

        internal static BreastPlan Plan(SoftformRegion r)
        {
            string error;
            var plan = r is SoftformGlutes g ? BreastPlan.CreateGlutes(g, out error) : BreastPlan.Create((SoftformBreast)r, out error);
            return error == null ? plan : null;
        }

        internal static string ChainName(List<Transform> chain) =>
            chain == null || chain.Count == 0 ? "" : chain.Count == 1 ? chain[0].name : $"{chain[0].name} → {chain[chain.Count - 1].name}";

        /// <summary>Every volume of a component (empty in Play Mode and while the setup has errors: the layout measures the body mesh).</summary>
        internal static List<Volume> Collect(SoftformRegion r)
        {
            var list = new List<Volume>();
            if (Application.isPlaying) return list;
            var plan = Plan(r);
            if (plan == null) return list;

            var layout = BreastLayout.Compute(r, plan, BreastPreview.ParameterFor(r));
            var reference = r is SoftformGlutes ? BreastLayout.Compute(r, plan) : layout; // the glute PhysBone radius follows the size through its proxy's scale
            var root = AvatarRoot(r);
            var approach = Approach(r, root);

            foreach (var side in layout.Sides)
            {
                var chain = side.left ? plan.leftChain : plan.rightChain;
                var refSide = side.left ? reference.left : reference.right;
                string chainName = ChainName(chain);
                float ratio = r is SoftformGlutes ? RuntimeRatio(r, side, refSide) : 1f;

                var points = new List<Vector3>();
                if (chain != null) foreach (var t in chain) points.Add(t.position);
                if (points.Count == 1) points.Add(points[0] + side.bone.up * BreastPlan.FallbackTipLength);
                list.Add(new Volume
                {
                    region = r, kind = VolumeKind.PhysBone, left = side.left, chain = chainName, points = points.ToArray(),
                    curve = r.CollisionFor(side.left).radiusCurve,
                    radius = BreastLayout.PhysBoneRadius(r, side.left, r is SoftformGlutes ? refSide : side, reference.shapeScale) * ratio,
                    center = side.bone.position, editable = r.physBoneRadiusMode == PhysBoneRadiusMode.Manual,
                });
                list.Add(new Volume
                {
                    region = r, kind = VolumeKind.Collider, left = side.left, chain = chainName, center = side.CenterWorld, axis = side.AxisWorld,
                    radius = side.colliderRadius, height = side.height, built = plan.breastColliders, editable = true,
                });
                if (plan.touch)
                    list.Add(new Volume
                    {
                        region = r, kind = VolumeKind.Touch, left = side.left, chain = chainName,
                        center = side.TouchCenter(approach), radius = side.TouchVolumeRadius, height = 2f * side.TouchVolumeRadius, editable = true,
                    });
                if (plan.touchImpact)
                    list.Add(new Volume
                    {
                        region = r, kind = VolumeKind.Hit, left = side.left, chain = chainName, center = side.HitCenter(approach),
                        radius = side.HitRadius, height = 2f * side.HitRadius, editable = true,
                    });
            }

            if (r is SoftformGlutes glutes) AddGluteExtras(glutes, root, layout, reference, list);
            var customs = CustomColliders.Resolve(r);
            for (int i = 0; i < customs.Count; i++) list.Add(CustomVolume(r, customs[i], i));
            if (r.floorPlane)
                list.Add(new Volume { region = r, kind = VolumeKind.Floor, left = true, center = root.position + root.up * r.floorOffset, axis = root.up });
            return list;
        }

        /// <summary>The transform a PhysBone collider is measured in: its Root Transform, or its own.</summary>
        internal static Transform CustomSpace(VRCPhysBoneColliderBase c) => c.rootTransform ? c.rootTransform : c.transform;

        /// <summary>A user's collider as a world volume. Sizes use the space's uniform scale (X), the same convention as <see cref="SideLayout.ToLocal"/>.</summary>
        static Volume CustomVolume(SoftformRegion r, VRCPhysBoneColliderBase c, int index)
        {
            var space = CustomSpace(c);
            float scale = space.lossyScale.x;
            bool plane = c.shapeType == VRCPhysBoneColliderBase.ShapeType.Plane;
            bool capsule = c.shapeType == VRCPhysBoneColliderBase.ShapeType.Capsule;
            float radius = plane ? 0f : c.radius * scale;
            return new Volume
            {
                region = r, kind = VolumeKind.Custom, left = true, index = index, collider = c, plane = plane, chain = c.name, editable = true,
                center = space.TransformPoint(c.position), axis = (space.rotation * c.rotation) * Vector3.up, radius = radius,
                height = capsule ? Mathf.Max(c.height * scale, 2f * radius) : 2f * radius,
            };
        }

        /// <summary>The other module of the same avatar that lists this custom collider too (it is edited for both), or null.</summary>
        internal static SoftformRegion OtherUser(Volume v) =>
            v.collider ? AvatarRoot(v.region).GetComponentsInChildren<SoftformRegion>(true).FirstOrDefault(x => x != v.region && x.customColliders.Contains(v.collider)) : null;

        /// <summary>
        /// How much the built glute PhysBone radius has grown at this size compared with the size the avatar loads with: the glute proxies are
        /// scaled by the size slider. Manual radius follows the size blendshapes' multiplier, Follow collider follows the collider's growth.
        /// </summary>
        internal static float RuntimeRatio(SoftformRegion r, SideLayout side, SideLayout refSide)
        {
            if (refSide == null) return 1f;
            if (r.physBoneRadiusMode == PhysBoneRadiusMode.Manual) return refSide.pbScale > 1e-5f ? side.pbScale / refSide.pbScale : 1f;
            return refSide.fitRadius > 1e-5f ? side.fitRadius / refSide.fitRadius : 1f;
        }

        static void AddGluteExtras(SoftformGlutes g, Transform root, BreastLayout layout, BreastLayout reference, List<Volume> list)
        {
            foreach (bool left in new[] { true, false })
            {
                var side = left ? layout.left : layout.right;
                var refSide = left ? reference.left : reference.right;
                if (!g.thighColliders || side == null || refSide == null) continue;
                if (!GluteColliderBuilder.ThighShape(g, root, left, out _, out var center, out var axis, out float length)) continue;

                float ratio = refSide.fitRadius > 1e-5f ? side.fitRadius / refSide.fitRadius : 1f;
                float requested = GluteColliderBuilder.RequestedRadius(g, left);
                float built = GluteColliderBuilder.SafeRadius(g, left, center, axis, length);
                bool overlaps = g.thighKeepSize && GluteColliderBuilder.Overlaps(g, left);
                string chain = ChainName(new List<Transform> { GluteColliderBuilder.ThighBone(g, left) });
                if (built < requested - 1e-4f || overlaps)
                    list.Add(new Volume { region = g, kind = VolumeKind.Thigh, left = left, chain = chain, warn = true, center = center, axis = axis,
                        radius = requested * ratio, height = Mathf.Max(length, 2f * requested) * ratio });
                if (built > 0f && !overlaps)
                    list.Add(new Volume { region = g, kind = VolumeKind.Thigh, left = left, chain = chain, center = center, axis = axis,
                        radius = built * ratio, height = Mathf.Max(length, 2f * built) * ratio });
            }
        }

        // ---- overlap (the test probe)

        static float PointSegmentDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude < 1e-10f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector3.Distance(p, a + ab * t);
        }

        /// <summary>
        /// Distance from the surface of a sphere (<paramref name="p"/>, <paramref name="pr"/>) to the volume's surface: negative = how deep they
        /// overlap, in meters. Geometric only: speed, tags and VRChat's own contact rules are not simulated. The floor plane is not tested.
        /// </summary>
        internal static float Gap(Vector3 p, float pr, Volume v)
        {
            if (v.kind == VolumeKind.Floor || v.plane) return float.MaxValue;
            if (v.kind == VolumeKind.PhysBone)
            {
                float best = float.MaxValue;
                for (int i = 0; i + 1 < v.points.Length; i++)
                {
                    float t = v.points.Length > 2 ? (i + 0.5f) / (v.points.Length - 1) : 0.5f;
                    float r = v.radius * (v.curve != null && v.curve.length >= 2 ? Mathf.Max(0f, v.curve.Evaluate(t)) : 1f);
                    best = Mathf.Min(best, PointSegmentDistance(p, v.points[i], v.points[i + 1]) - r - pr);
                }
                return best;
            }
            float half = Mathf.Max(0f, 0.5f * v.height - v.radius);
            return PointSegmentDistance(p, v.center - v.axis * half, v.center + v.axis * half) - v.radius - pr;
        }

        // ---- editing (world <-> the stored, side-neutral values)

        const float MeterStep = 0.001f, DegreeStep = 0.1f;

        static float Round(float value, float step) => Mathf.Round(value / step) * step;
        internal static Vector3 Round(Vector3 v, float step) => new Vector3(Round(v.x, step), Round(v.y, step), Round(v.z, step));

        /// <summary>A world displacement as a stored offset change: avatar frame, X outward (flipped for the right side).</summary>
        internal static Vector3 ToNeutral(Transform avatarRoot, bool left, Vector3 world)
        {
            var v = Quaternion.Inverse(avatarRoot.rotation) * world;
            if (!left) v.x = -v.x;
            return v;
        }

        internal static Vector3 MovedOffset(Vector3 offset, Transform avatarRoot, bool left, Vector3 worldDelta) =>
            Round(offset + ToNeutral(avatarRoot, left, worldDelta), MeterStep);

        /// <summary>The world rotation a rotation handle starts from for a stored angle (the build rotates the capsule axis the same way).</summary>
        internal static Quaternion HandleRotation(Transform avatarRoot, bool left, Vector3 stored)
        {
            if (!left) stored = new Vector3(stored.x, -stored.y, -stored.z);
            return avatarRoot.rotation * Quaternion.Euler(stored);
        }

        /// <summary>The stored angle for a rotation handle's new world rotation, in degrees between -180 and 180.</summary>
        internal static Vector3 StoredRotation(Transform avatarRoot, bool left, Quaternion world)
        {
            var e = (Quaternion.Inverse(avatarRoot.rotation) * world).eulerAngles;
            e = new Vector3(Mathf.DeltaAngle(0f, e.x), Mathf.DeltaAngle(0f, e.y), Mathf.DeltaAngle(0f, e.z));
            if (!left) e = new Vector3(e.x, -e.y, -e.z);
            return Round(e, DegreeStep);
        }

        /// <summary>A world point reflected across the avatar's center plane (X flipped in the avatar's frame).</summary>
        internal static Vector3 MirrorPoint(Transform avatarRoot, Vector3 world)
        {
            var local = avatarRoot.InverseTransformPoint(world);
            local.x = -local.x;
            return avatarRoot.TransformPoint(local);
        }

        /// <summary>A world rotation reflected across the avatar's center plane: the axis is mirrored, so the turn keeps its angle (x, -y, -z, w in the avatar's frame).</summary>
        internal static Quaternion MirrorRotation(Transform avatarRoot, Quaternion world)
        {
            var l = Quaternion.Inverse(avatarRoot.rotation) * world;
            return avatarRoot.rotation * new Quaternion(l.x, -l.y, -l.z, l.w);
        }

        /// <summary>Stretch (a multiple of the diameter) that gives a capsule this total height at this radius.</summary>
        internal static float StretchFor(float height, float radius) => Mathf.Max(0f, Round(height / Mathf.Max(1e-4f, 2f * radius) - 1f, 0.01f));

        internal static float RoundMeters(float v) => Round(v, MeterStep);

        internal static string PathPrefix(SoftformRegion r, bool left) => left || r.mirrorCollision ? "" : "collisionRight.";
    }
}
