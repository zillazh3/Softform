using System.Collections.Generic;
using System.Linq;
using Softform.Core;
using UnityEditor;
using UnityEngine;

namespace Softform
{
    internal enum OffsetKind { Collider, Rotation, Hit, Touch }
    internal enum SizeKind { Collider, Hit, PhysBone, Touch }

    /// <summary>The size blendshape the preview bar is showing, and how far it is (0..1).</summary>
    internal sealed class ActiveShape
    {
        public string shape;
        public float factor;
    }

    /// <summary>
    /// Editing "at the previewed size". With every size blendshape at 0 the collision values are the base values. With a blendshape
    /// showing, an edit is stored as that blendshape's adjustment, solved so that at the current weight you see exactly what you set
    /// (at weight 100 it equals what you set). The inspector fields and the Scene View handles both go through here, so they always agree.
    /// A size blendshape counts as showing from 1 % up; with several showing, the strongest one takes the edit.
    /// </summary>
    internal static class ShapeState
    {
        const float MinWeight = 1f;

        /// <summary>The layout the editor shows now: the previewed size when a preview is active.</summary>
        internal static BreastLayout Layout(SoftformRegion r)
        {
            var plan = CollisionVolumes.Plan(r);
            return plan == null ? null : BreastLayout.Compute(r, plan, BreastPreview.ParameterFor(r));
        }

        /// <summary>The strongest size blendshape showing in this layout, or null when the base values are being edited.</summary>
        internal static ActiveShape Dominant(SoftformRegion r, BreastLayout layout)
        {
            if (layout == null) return null;
            ActiveShape best = null;
            float bestWeight = MinWeight - 1e-4f;
            foreach (var shape in r.sizeBlendshapes)
            {
                if (string.IsNullOrEmpty(shape) || !layout.shapeWeights.TryGetValue(shape, out float w) || w <= bestWeight) continue;
                bestWeight = w;
                best = new ActiveShape { shape = shape, factor = Mathf.Clamp01(w / 100f) };
            }
            return best;
        }

        // ---- the math (pure)

        /// <summary>The adjustment (at weight 100) after the effective value moved by <paramref name="delta"/> while the shape shows at <paramref name="factor"/>.</summary>
        internal static Vector3 SolveAdditive(Vector3 stored, Vector3 delta, float factor) => stored + delta / factor;

        /// <summary>
        /// The size multiplier (at weight 100) after the effective size was multiplied by <paramref name="k"/> while the shape shows at
        /// <paramref name="factor"/>. The effective size is base x others x lerp(1, multiplier, factor), so only that last term has to change.
        /// </summary>
        internal static float SolveMultiplier(float stored, float k, float factor) =>
            Mathf.Clamp(1f + (Mathf.Lerp(1f, stored, factor) * k - 1f) / factor, 0.25f, 4f);

        // ---- effective values at the shown size (what the fields display)

        internal static Vector3 Effective(SoftformRegion r, bool left, OffsetKind kind, BreastLayout layout)
        {
            var c = r.CollisionFor(left);
            var value = kind == OffsetKind.Collider ? c.colliderOffset : kind == OffsetKind.Rotation ? c.colliderRotation : kind == OffsetKind.Touch ? c.touchOffset : c.hitOffset;
            if (layout == null) return value;
            foreach (var a in r.shapeAdjustments)
            {
                if (a == null || !layout.shapeWeights.TryGetValue(a.shape ?? "", out float w)) continue;
                var v = a.ValuesFor(left, r.mirrorCollision);
                value += (kind == OffsetKind.Collider ? v.offset : kind == OffsetKind.Rotation ? v.rotation : kind == OffsetKind.Touch ? v.touchOffset : v.hitOffset) * Mathf.Clamp01(w / 100f);
            }
            return value;
        }

        // ---- writing

        static SoftformRegion.ShapeAdjust AdjustFor(SoftformRegion r, string shape)
        {
            var a = r.shapeAdjustments.Find(x => x != null && x.shape == shape);
            if (a != null) return a;
            a = new SoftformRegion.ShapeAdjust { shape = shape };
            r.shapeAdjustments.Add(a);
            return a;
        }

        static void Commit(SoftformRegion r)
        {
            r.shapeAdjustments.RemoveAll(a => a == null || a.IsNeutral()); // an adjustment that changes nothing is not kept
            EditorUtility.SetDirty(r);
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        static Vector3 Round(Vector3 v, float step) => CollisionVolumes.Round(v, step);

        /// <summary>Moves the collider, rotates it, or moves the Hit volume, by <paramref name="delta"/> (stored form: avatar frame, X outward) at the shown size.</summary>
        internal static void Move(SoftformRegion r, bool left, OffsetKind kind, Vector3 delta, BreastLayout layout)
        {
            Undo.RecordObject(r, "Edit Softform collision");
            float step = kind == OffsetKind.Rotation ? 0.1f : 0.001f;
            var dominant = Dominant(r, layout);
            if (dominant == null)
            {
                var c = r.CollisionFor(left);
                if (kind == OffsetKind.Collider) c.colliderOffset = Round(c.colliderOffset + delta, step);
                else if (kind == OffsetKind.Rotation) c.colliderRotation = Round(c.colliderRotation + delta, step);
                else if (kind == OffsetKind.Touch) c.touchOffset = Round(c.touchOffset + delta, step);
                else c.hitOffset = Round(c.hitOffset + delta, step);
                r.SetCollision(left, c);
            }
            else
            {
                var a = AdjustFor(r, dominant.shape);
                var v = a.ValuesFor(left, r.mirrorCollision);
                if (kind == OffsetKind.Collider) v.offset = Round(SolveAdditive(v.offset, delta, dominant.factor), 0.0001f);
                else if (kind == OffsetKind.Rotation) v.rotation = Round(SolveAdditive(v.rotation, delta, dominant.factor), 0.01f);
                else if (kind == OffsetKind.Touch) v.touchOffset = Round(SolveAdditive(v.touchOffset, delta, dominant.factor), 0.0001f);
                else v.hitOffset = Round(SolveAdditive(v.hitOffset, delta, dominant.factor), 0.0001f);
                a.SetValues(left, r.mirrorCollision, v);
            }
            Commit(r);
        }

        /// <summary>Multiplies the size of the collider, the Hit volume or the PhysBone radius by <paramref name="k"/> at the shown size.</summary>
        internal static void Scale(SoftformRegion r, bool left, SizeKind kind, float k, BreastLayout layout, float shownRadius = 0f)
        {
            if (k <= 0f || Mathf.Approximately(k, 1f)) return;
            Undo.RecordObject(r, "Edit Softform collision");
            // the breasts' PhysBone radius cannot follow the size at runtime (VRChat cannot animate it), so it is always the base value there
            var dominant = kind == SizeKind.PhysBone && !(r is SoftformGlutes) ? null : Dominant(r, layout);
            if (dominant == null)
            {
                var c = r.CollisionFor(left);
                var side = layout == null ? null : left ? layout.left : layout.right;
                if (kind == SizeKind.Collider)
                {
                    if (r.colliderMode == ColliderMode.Manual) c.manualRadius = Mathf.Clamp(CollisionVolumes.RoundMeters(c.manualRadius * k), 0.01f, 0.4f);
                    else c.colliderSizeScale = Mathf.Clamp(c.colliderSizeScale * k, 0.25f, 4f);
                }
                else if (kind == SizeKind.Hit)
                {
                    float current = c.hitRadius > 0f ? c.hitRadius : side != null ? side.touchRadius : 0.05f;
                    c.hitRadius = Mathf.Clamp(CollisionVolumes.RoundMeters(current * k), 0.005f, 0.5f);
                }
                else if (kind == SizeKind.Touch)
                {
                    float current = c.touchRadius > 0f ? c.touchRadius : side != null ? side.touchRadius : 0.05f;
                    c.touchRadius = Mathf.Clamp(CollisionVolumes.RoundMeters(current * k), 0.005f, 0.5f);
                }
                // the shown radius can be capped by the neighbour limit; scaling the stored one by a ratio of the capped one would run away on every drag event
                else c.radius = Mathf.Clamp(CollisionVolumes.RoundMeters((shownRadius > 0f ? shownRadius : c.radius) * k), 0.02f, 0.3f);
                r.SetCollision(left, c);
            }
            else
            {
                var a = AdjustFor(r, dominant.shape);
                var v = a.ValuesFor(left, r.mirrorCollision);
                if (kind == SizeKind.Collider) v.sizeScale = SolveMultiplier(v.sizeScale, k, dominant.factor);
                else if (kind == SizeKind.Hit) v.hitSizeScale = SolveMultiplier(v.hitSizeScale, k, dominant.factor);
                else if (kind == SizeKind.Touch) v.touchSizeScale = SolveMultiplier(v.touchSizeScale, k, dominant.factor);
                else v.radiusScale = SolveMultiplier(v.radiusScale, k, dominant.factor);
                a.SetValues(left, r.mirrorCollision, v);
            }
            Commit(r);
        }

        /// <summary>Drops one blendshape's adjustment (the Reset button of the summary).</summary>
        internal static void Reset(SoftformRegion r, string shape)
        {
            Undo.RecordObject(r, "Reset Softform size adjustment");
            r.shapeAdjustments.RemoveAll(a => a == null || a.shape == shape);
            Commit(r);
        }

        /// <summary>One short line describing what an adjustment does at weight 100 (the summary list).</summary>
        internal static string Describe(SoftformRegion.ShapeAdjust a)
        {
            var parts = new List<string>();
            foreach (bool left in new[] { true, false })
            {
                var v = a.ValuesFor(left, left); // the shared (left) values, then the right side's own
                var p = new List<string>();
                if (v.offset != Vector3.zero) p.Add($"{Loc.T("adj.s.offset")} {Vec(v.offset)}");
                if (v.rotation != Vector3.zero) p.Add($"{Loc.T("adj.s.rotation")} {Vec(v.rotation)}°");
                if (!Mathf.Approximately(v.sizeScale, 1f)) p.Add($"{Loc.T("adj.s.size")} ×{v.sizeScale:0.##}");
                if (v.hitOffset != Vector3.zero) p.Add($"Hit {Vec(v.hitOffset)}");
                if (!Mathf.Approximately(v.hitSizeScale, 1f)) p.Add($"Hit ×{v.hitSizeScale:0.##}");
                if (v.touchOffset != Vector3.zero) p.Add($"Touch {Vec(v.touchOffset)}");
                if (!Mathf.Approximately(v.touchSizeScale, 1f)) p.Add($"Touch ×{v.touchSizeScale:0.##}");
                if (!Mathf.Approximately(v.radiusScale, 1f)) p.Add($"PB ×{v.radiusScale:0.##}");
                if (p.Count > 0) parts.Add((left ? "" : Loc.T("cv.right") + ": ") + string.Join(", ", p));
            }
            return string.Join(" | ", parts);
        }

        static string Vec(Vector3 v) => $"({v.x:0.###}, {v.y:0.###}, {v.z:0.###})";
    }
}
