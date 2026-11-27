using Softform.Core;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Softform
{
    /// <summary>
    /// Scene gizmos of the selected glutes component, drawn from the same geometry the build uses: the glute collider shape (green, dim while the
    /// glute colliders are off; it also sizes the touch receivers), the touch receivers (magenta), the PhysBone radius along each glute chain
    /// (yellow), the thigh capsules (cyan; red where the capsule you asked for differs from the built one or overlaps the glute) and the floor
    /// plane (blue). They follow the size slider of the inspector, and each measured size key can be drawn dim. Which ones are drawn is set by the
    /// toggles of the Shape and size section. The thigh capsule should only just touch the glute at rest: if the two overlap, the capsule
    /// pushes the rest pose.
    /// </summary>
    internal static class GluteGizmos
    {
        static readonly Color ColliderColor = new Color(0.3f, 0.9f, 0.4f, 1f);
        static readonly Color ThighColor = new Color(0.3f, 0.8f, 0.95f, 1f);
        static readonly Color RequestedColor = new Color(0.95f, 0.3f, 0.3f, 0.6f);
        static readonly Color PhysBoneColor = new Color(1f, 0.9f, 0.2f, 0.8f);
        static readonly Color TouchColor = new Color(1f, 0.3f, 0.9f, 1f);
        static readonly Color FloorColor = new Color(0.4f, 0.7f, 1f, 0.9f);

        [DrawGizmo(GizmoType.Selected)]
        static void Draw(SoftformGlutes g, GizmoType type)
        {
            var avatar = g.GetComponentInParent<VRCAvatarDescriptor>(true);
            var avatarRoot = avatar ? avatar.transform : g.transform.root;
            bool touch = g.touchOthers != TouchMode.Off || g.touchSelf != TouchMode.Off;

            // The layout measures the body mesh in AutoDetect mode, so it is not drawn in Play Mode.
            var plan = Application.isPlaying ? null : BreastPlan.CreateGlutes(g, out _);
            var layout = plan == null ? null : BreastLayout.Compute(g, plan, BreastPreview.ParameterFor(g));
            var reference = plan == null ? null : BreastLayout.Compute(g, plan);

            foreach (bool left in new[] { true, false })
            {
                var bone = left ? g.leftBase : g.rightBase;
                if (!bone) continue;
                var chain = BreastPlan.ResolveChain(bone, left ? g.leftEnd : g.rightEnd, out string error);
                if (error != null) continue;

                var side = layout == null ? null : left ? layout.left : layout.right;
                var referenceSide = reference == null ? null : left ? reference.left : reference.right;
                float ratio = side != null && referenceSide != null && referenceSide.fitRadius > 1e-5f ? side.fitRadius / referenceSide.fitRadius : 1f;

                if (BreastPreview.ShowPhysBone)
                {
                    // the built PhysBone follows the size through the scale of its root proxy, so the preview does too
                    Gizmos.color = PhysBoneColor;
                    float scale = Mathf.Max(Mathf.Abs(bone.lossyScale.x), Mathf.Abs(bone.lossyScale.y), Mathf.Abs(bone.lossyScale.z));
                    foreach (var t in chain) Gizmos.DrawWireSphere(t.position, GluteColliderBuilder.PhysBoneRadius(g, reference?.shapeScale ?? 1f) * scale * ratio);
                }

                if (BreastPreview.ShowColliders)
                {
                    if (side != null)
                    {
                        // dimmed when the glute colliders are not built (the shape still sizes the touch receivers)
                        Gizmos.color = plan.breastColliders ? ColliderColor : new Color(ColliderColor.r, ColliderColor.g, ColliderColor.b, 0.35f);
                        BreastGizmos.WireCapsule(side.CenterWorld, side.AxisWorld, side.colliderRadius, side.height);
                    }
                    if (g.thighColliders && GluteColliderBuilder.ThighShape(g, avatarRoot, left, out _, out var center, out var axis, out float length))
                        DrawThigh(g, left, center, axis, length, ratio);
                }

                if (BreastPreview.ShowTouch && touch && side != null)
                {
                    Gizmos.color = TouchColor;
                    Gizmos.DrawWireSphere(ReceiverCenter(side, avatarRoot), side.touchRadius); // the slap receiver sits in the same place
                }
            }

            // One dim shape per measured size sample (the avatar's size keys and any extra points), from the cached measurement.
            if (BreastPreview.ShowKeys && layout != null && layout.source.Found)
            {
                foreach (float p in layout.samplePoints)
                {
                    var sample = BreastLayout.Compute(g, plan, p);
                    foreach (var side in sample.Sides)
                    {
                        Gizmos.color = new Color(ColliderColor.r, ColliderColor.g, ColliderColor.b, 0.25f);
                        BreastGizmos.WireCapsule(side.CenterWorld, side.AxisWorld, side.colliderRadius, side.height);
                        Handles.Label(side.CenterWorld, p.ToString("0.##"));
                    }
                }
            }

            if (g.floorPlane) DrawFloor(avatarRoot, g.floorOffset);
        }

        /// <summary>Where TouchBuilder puts the receiver: on the side the hand comes from (behind the glute), half a radius from its centre.</summary>
        static Vector3 ReceiverCenter(SideLayout side, Transform avatarRoot) => side.CenterWorld - avatarRoot.forward * (0.5f * side.fitRadius);

        /// <summary>
        /// The capsule you asked for (red) when it differs from the built one or would overlap the glute, and the capsule that is built (cyan).
        /// Both are scaled by the size ratio of the preview, because the built capsule follows the avatar's size slider about its centre.
        /// </summary>
        static void DrawThigh(SoftformGlutes g, bool left, Vector3 center, Vector3 axis, float length, float ratio)
        {
            float requested = GluteColliderBuilder.RequestedRadius(g, left);
            float built = GluteColliderBuilder.SafeRadius(g, left, center, axis, length);
            bool overlaps = g.thighKeepSize && GluteColliderBuilder.Overlaps(g, left);
            if (built < requested - 1e-4f || overlaps)
            {
                Gizmos.color = RequestedColor;
                BreastGizmos.WireCapsule(center, axis, requested * ratio, Mathf.Max(length, 2f * requested) * ratio);
            }
            if (built > 0f && !overlaps)
            {
                Gizmos.color = ThighColor;
                BreastGizmos.WireCapsule(center, axis, built * ratio, Mathf.Max(length, 2f * built) * ratio);
            }
        }

        /// <summary>A square on the floor plane and an arrow along the side the glutes are kept on (assumed to be the plane's +Y, see GluteColliderBuilder).</summary>
        static void DrawFloor(Transform avatarRoot, float offset)
        {
            Gizmos.color = FloorColor;
            var origin = avatarRoot.position + avatarRoot.up * offset;
            var right = avatarRoot.right * 0.5f;
            var forward = avatarRoot.forward * 0.5f;
            Gizmos.DrawLine(origin - right - forward, origin + right - forward);
            Gizmos.DrawLine(origin + right - forward, origin + right + forward);
            Gizmos.DrawLine(origin + right + forward, origin - right + forward);
            Gizmos.DrawLine(origin - right + forward, origin - right - forward);
            Gizmos.DrawLine(origin, origin + avatarRoot.up * 0.15f);
        }
    }
}
