using System.Collections.Generic;
using Softform.Core;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Softform
{
    /// <summary>
    /// Scene gizmos. Always the chain of each side (left in blue, right in orange). For the selected component also what will be
    /// built, from the same <see cref="BreastLayout"/> the NDMF build uses: the breast collider capsule (green), the touch
    /// receiver (magenta) and the PhysBone radius along the chain (yellow). Which ones are drawn is set in the inspector Preview.
    /// </summary>
    internal static class BreastGizmos
    {
        static readonly Color LeftColor = new Color(0.25f, 0.6f, 1f, 1f);
        static readonly Color RightColor = new Color(1f, 0.6f, 0.15f, 1f);
        static readonly Color ColliderColor = new Color(0.3f, 0.9f, 0.4f, 1f);
        static readonly Color TouchColor = new Color(1f, 0.3f, 0.9f, 1f);
        static readonly Color PhysBoneColor = new Color(1f, 0.9f, 0.2f, 0.8f);

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected | GizmoType.Pickable)]
        static void Draw(SoftformBreast b, GizmoType type)
        {
            DrawSide(b.leftBase, b.leftEnd, LeftColor);
            DrawSide(b.rightBase, b.rightEnd, RightColor);

            // The layout bakes the body mesh the first time, so only the selected component draws it, and never in Play Mode.
            if ((type & GizmoType.Selected) != 0 && !Application.isPlaying) DrawLayout(b);
        }

        static void DrawSide(Transform baseBone, Transform end, Color color)
        {
            if (!baseBone) return;
            var chain = BreastPlan.ResolveChain(baseBone, end, out string error);
            if (error != null) return;

            var points = new List<Vector3>();
            foreach (var t in chain) points.Add(t.position);
            if (chain.Count == 1) points.Add(baseBone.position + baseBone.up * BreastPlan.FallbackTipLength);

            Gizmos.color = color;
            for (int i = 0; i < points.Count; i++)
            {
                Gizmos.DrawWireSphere(points[i], 0.008f);
                if (i > 0) Gizmos.DrawLine(points[i - 1], points[i]);
            }
        }

        static void DrawLayout(SoftformBreast b)
        {
            var plan = BreastPlan.Create(b, out string error);
            if (plan == null || error != null) return;
            var layout = BreastLayout.Compute(b, plan, BreastPreview.ParameterFor(b));
            var avatar = b.GetComponentInParent<VRCAvatarDescriptor>(true);
            var forward = avatar ? avatar.transform.forward : b.transform.forward;
            var up = avatar ? avatar.transform.up : b.transform.up;

            foreach (var side in layout.Sides)
            {
                if (BreastPreview.ShowColliders)
                {
                    // dimmed when the collider is not built (breast colliders off) or the shape is not measured
                    Gizmos.color = side.fitted && plan.breastColliders ? ColliderColor : new Color(ColliderColor.r, ColliderColor.g, ColliderColor.b, 0.35f);
                    WireCapsule(side.CenterWorld, side.AxisWorld, side.colliderRadius, side.height);
                }
                if (BreastPreview.ShowTouch && plan.touch)
                {
                    Gizmos.color = TouchColor;
                    // front receiver (also where the hit and the mutual receivers sit), and the one above the breast
                    Gizmos.DrawWireSphere(side.CenterWorld + forward * (0.5f * side.fitRadius), side.touchRadius);
                    if (plan.touchTop) Gizmos.DrawWireSphere(side.CenterWorld + up * (0.5f * side.fitRadius), side.touchRadius);
                }
                if (BreastPreview.ShowPhysBone)
                {
                    Gizmos.color = PhysBoneColor;
                    var chain = side.left ? plan.leftChain : plan.rightChain;
                    foreach (var bone in chain) Gizmos.DrawWireSphere(bone.position, side.radius);
                }
            }

            // One dim capsule per measured size sample (the avatar's size keys and any extra points), from the cached measurement.
            if (BreastPreview.ShowKeys && layout.source.Found)
            {
                foreach (float p in layout.samplePoints)
                {
                    var sample = BreastLayout.Compute(b, plan, p);
                    foreach (var side in sample.Sides)
                    {
                        Gizmos.color = new Color(ColliderColor.r, ColliderColor.g, ColliderColor.b, 0.25f);
                        WireCapsule(side.CenterWorld, side.AxisWorld, side.colliderRadius, side.height);
                        Handles.Label(side.CenterWorld, p.ToString("0.##"));
                    }
                }
            }

            // the mutual sender: between the breasts and in front, as TouchBuilder places it
            if (BreastPreview.ShowTouch && plan.touchMutual)
            {
                var centre = Vector3.zero;
                float radius = 0f;
                int count = 0;
                foreach (var side in layout.Sides) { centre += side.CenterWorld; radius += side.fitRadius; count++; }
                if (count > 0)
                {
                    radius /= count;
                    Gizmos.color = TouchColor;
                    Gizmos.DrawWireSphere(centre / count + forward * (0.5f * radius), radius);
                }
            }
        }

        /// <summary>Wire capsule: two end spheres joined by four lines. <paramref name="height"/> is the total height, caps included.</summary>
        internal static void WireCapsule(Vector3 center, Vector3 axis, float radius, float height)
        {
            float half = Mathf.Max(0f, 0.5f * height - radius); // distance from the centre to each end-cap centre
            var top = center + axis * half;
            var bottom = center - axis * half;
            Gizmos.DrawWireSphere(top, radius);
            Gizmos.DrawWireSphere(bottom, radius);
            if (half <= 1e-5f) return;

            var rotation = Quaternion.FromToRotation(Vector3.up, axis);
            foreach (var side in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                var offset = rotation * side * radius;
                Gizmos.DrawLine(top + offset, bottom + offset);
            }
        }
    }
}
