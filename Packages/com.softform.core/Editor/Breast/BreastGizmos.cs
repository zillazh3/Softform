using System.Collections.Generic;
using Softform.Core;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Softform
{
    /// <summary>
    /// Scene gizmos that stay on for every breast component: the chain of each side (left in blue, right in orange), and for the selected one
    /// the mutual (hug) sender. The collision volumes of the selected component (PhysBone radius, colliders, touch and slap receivers) are
    /// drawn, with handles, by <see cref="CollisionSceneView"/>, which both modules share.
    /// </summary>
    internal static class BreastGizmos
    {
        static readonly Color LeftColor = new Color(0.25f, 0.6f, 1f, 1f);
        static readonly Color RightColor = new Color(1f, 0.6f, 0.15f, 1f);
        static readonly Color TouchColor = new Color(1f, 0.3f, 0.9f, 1f);

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected | GizmoType.Pickable)]
        static void Draw(SoftformBreast b, GizmoType type)
        {
            DrawSide(b.leftBase, b.leftEnd, LeftColor);
            DrawSide(b.rightBase, b.rightEnd, RightColor);

            // The layout bakes the body mesh the first time, so only the selected component draws it, and never in Play Mode.
            if ((type & GizmoType.Selected) != 0 && !Application.isPlaying) DrawMutual(b);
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

        /// <summary>The mutual sender: between the breasts and in front, as TouchBuilder places it.</summary>
        static void DrawMutual(SoftformBreast b)
        {
            if (!BreastPreview.ShowTouch) return;
            var plan = BreastPlan.Create(b, out string error);
            if (plan == null || error != null || !plan.touchMutual) return;
            var layout = BreastLayout.Compute(b, plan, BreastPreview.ParameterFor(b));
            var avatar = b.GetComponentInParent<VRCAvatarDescriptor>(true);
            var forward = avatar ? avatar.transform.forward : b.transform.forward;

            var centre = Vector3.zero;
            float radius = 0f;
            int count = 0;
            foreach (var side in layout.Sides) { centre += side.CenterWorld; radius += side.fitRadius; count++; }
            if (count == 0) return;
            radius /= count;
            Gizmos.color = TouchColor;
            Gizmos.DrawWireSphere(centre / count + forward * (0.5f * radius), radius);
        }
    }
}
