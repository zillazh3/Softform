using System;
using System.Collections.Generic;
using System.Linq;
using Softform.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using VRC.Dynamics;

namespace Softform
{
    /// <summary>
    /// The Scene View side of collision editing, shared by the Breast and Glutes inspectors: every volume of the component drawn with a dark
    /// outer stroke (readable on white and dark avatars), a line style and a tag per kind, parts inside the mesh drawn dimmer, an optional
    /// X-ray and selected-only mode, a dot per volume to select it, and Move / Rotate / Size handles on the selected one. Everything is
    /// editor-only and writes through a SerializedObject, so Undo and prefab overrides work.
    /// </summary>
    [InitializeOnLoad]
    internal static class CollisionSceneView
    {
        // Hooked here, not in an Editor.OnSceneGUI of the inspector base class: Unity may not call a private method of a base class.
        static CollisionSceneView() => SceneView.duringSceneGui += OnScene;

        static void OnScene(SceneView view)
        {
            var go = Selection.activeGameObject;
            if (!go) return;
            // A GameObject can carry both modules: every one draws its volumes, but only one panel (the one owning the selected volume) is shown.
            var regions = go.GetComponents<SoftformRegion>();
            var owner = regions.FirstOrDefault(x => CollisionSelection.OwnerId == x.GetInstanceID()) ?? regions.FirstOrDefault();
            foreach (var region in regions) Draw(region, region == owner, view, regions);
        }

        /// <summary>The panel rectangle: right of the Scene View tool palette, and never wider than the view, so it fits any window size.</summary>
        static Rect PanelRect(SceneView view, float height)
        {
            const float Left = 48f, Margin = 10f, MaxWidth = 380f, MinWidth = 160f;
            float available = view ? view.position.width - Left - Margin : MaxWidth;
            return new Rect(Left, Margin, Mathf.Clamp(available, MinWidth, MaxWidth), height);
        }

        enum Dash { Solid, Dashed, Dotted }
        enum Tool { Move, Rotate, Size }

        static readonly Color Outline = new Color(0f, 0f, 0f, 0.85f);
        static GUIStyle labelStyle;
        static Texture2D darkTexture;

        static Color ColorOf(Volume v)
        {
            switch (v.kind)
            {
                case VolumeKind.PhysBone: return new Color(1f, 0.92f, 0.2f);
                case VolumeKind.Collider: return new Color(0.3f, 0.95f, 0.45f);
                case VolumeKind.Hit: return new Color(1f, 0.35f, 0.95f);
                case VolumeKind.Touch: return new Color(1f, 0.6f, 0.2f);
                case VolumeKind.Thigh: return v.warn ? new Color(0.95f, 0.3f, 0.3f) : new Color(0.35f, 0.85f, 1f);
                case VolumeKind.Custom: return new Color(0.9f, 0.9f, 1f);
                default: return new Color(0.5f, 0.75f, 1f);
            }
        }

        // Line style by kind, so the kinds differ by more than color.
        static Dash DashOf(Volume v) => v.kind == VolumeKind.PhysBone ? Dash.Dashed : v.kind == VolumeKind.Hit || v.kind == VolumeKind.Touch ? Dash.Dotted : Dash.Solid;

        static bool Visible(Volume v, Volume selected)
        {
            if (BreastPreview.SelectedOnly) return v.Is(selected);
            switch (v.kind)
            {
                case VolumeKind.PhysBone: return BreastPreview.ShowPhysBone;
                case VolumeKind.Hit: case VolumeKind.Touch: return BreastPreview.ShowTouch;
                default: return BreastPreview.ShowColliders;
            }
        }

        internal static void Draw(SoftformRegion r, bool owner, SceneView panelView, SoftformRegion[] regions)
        {
            var volumes = CollisionVolumes.Collect(r);
            if (volumes.Count == 0)
            {
                if (!owner) return;
                // say why nothing is drawn instead of failing silently
                EnsureStyles();
                var rect = PanelRect(panelView, 2f * Pad + panelHint.CalcHeight(new GUIContent(Loc.T("cv.empty")), PanelRect(panelView, 0f).width - 2f * Pad));
                Handles.BeginGUI();
                BeginPanel(rect);
                GUILayout.Label(Loc.T("cv.empty"), panelHint);
                EndPanel();
                Handles.EndGUI();
                return;
            }
            var selected = owner ? CollisionSelection.Current(volumes) : volumes.FirstOrDefault(CollisionSelection.IsSelected);
            var root = CollisionVolumes.AvatarRoot(r);
            var view = SceneView.currentDrawingSceneView;
            var cam = view ? view.camera : Camera.current;
            if (!cam) return;

            var shown = volumes.Where(v => Visible(v, selected)).OrderBy(v => v.Is(selected) ? 1 : 0).ToList();
            if (Event.current.type == EventType.Repaint)
            {
                DrawVolumes(shown, selected, cam);
                if (BreastPreview.ShowKeys && !BreastPreview.SelectedOnly) DrawKeys(r, cam);
            }

            // pick dots: the same size on screen at any zoom, so they stay easy to grab
            foreach (var v in shown)
            {
                if (v.Is(selected)) continue;
                float size = HandleUtility.GetHandleSize(v.center) * 0.06f;
                if (Event.current.type == EventType.Repaint)
                {
                    Handles.color = Outline; // dark backing so the dot reads on any avatar
                    Handles.DotHandleCap(0, v.center, Quaternion.identity, size * 1.4f, EventType.Repaint);
                }
                Handles.color = ColorOf(v);
                if (Handles.Button(v.center, Quaternion.identity, size, size * 1.6f, Handles.DotHandleCap)) CollisionSelection.Select(v);
            }

            if (selected != null) EditHandles(r, selected, root);
            DrawProbe(r);
            if (owner) DrawOverlay(r, selected, panelView, regions, volumes);
        }

        // ---- drawing

        static void DrawVolumes(List<Volume> shown, Volume selected, Camera cam)
        {
            var saved = Handles.zTest;
            bool xray = BreastPreview.XRay;
            foreach (var v in shown)
            {
                bool isSelected = v.Is(selected);
                var shape = Shape(v, cam);
                var color = ColorOf(v);
                if (!v.built) color.a = 0.45f;
                if (!xray)
                {
                    // the part behind the mesh: thin, dotted and dim, so it is clear what sits inside the body
                    Handles.zTest = CompareFunction.Greater;
                    Stroke(shape, new Color(color.r, color.g, color.b, 0.4f), isSelected ? 2.5f : 1.5f, Dash.Dotted);
                    Handles.zTest = CompareFunction.LessEqual;
                }
                else Handles.zTest = CompareFunction.Always;

                float width = isSelected ? 4.5f : 2.5f;
                Stroke(shape, Outline, width + 3f, DashOf(v));                       // dark outer stroke
                Stroke(shape, isSelected ? Color.Lerp(color, Color.white, 0.35f) : color, width, DashOf(v));
                Handles.zTest = CompareFunction.Always;
                Label(v, isSelected, cam);
            }
            Handles.zTest = saved;
        }

        static void DrawKeys(SoftformRegion r, Camera cam)
        {
            var plan = CollisionVolumes.Plan(r);
            if (plan == null) return;
            var layout = BreastLayout.Compute(r, plan, BreastPreview.ParameterFor(r));
            if (!layout.source.Found) return;
            foreach (float p in layout.samplePoints)
                foreach (var side in BreastLayout.Compute(r, plan, p).Sides)
                {
                    var key = new Volume { region = r, kind = VolumeKind.Collider, center = side.CenterWorld, axis = side.AxisWorld, radius = side.colliderRadius, height = side.sphere ? 2f * side.colliderRadius : side.height };
                    Stroke(Shape(key, cam), new Color(0.3f, 0.95f, 0.45f, 0.3f), 1.5f, Dash.Solid);
                    Handles.Label(side.CenterWorld, p.ToString("0.##"));
                }
        }

        static void Label(Volume v, bool selected, Camera cam)
        {
            if (labelStyle == null)
            {
                darkTexture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                darkTexture.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.8f));
                darkTexture.Apply();
                labelStyle = new GUIStyle(EditorStyles.miniBoldLabel) { padding = new RectOffset(4, 4, 1, 1) };
                labelStyle.normal.background = darkTexture;
            }
            labelStyle.normal.textColor = ColorOf(v);
            string text = selected ? v.Description : $"{v.Tag} {(v.kind == VolumeKind.Custom ? v.chain : v.left ? "L" : "R")}";
            Handles.Label(v.center + cam.transform.up * (v.radius + 0.012f), text, labelStyle);
        }

        static void Stroke(List<Vector3[]> lines, Color color, float width, Dash dash)
        {
            Handles.color = color;
            int on = dash == Dash.Dashed ? 3 : 1, off = 2;
            foreach (var line in lines)
            {
                if (dash == Dash.Solid) { Handles.DrawAAPolyLine(width, line); continue; }
                for (int i = 0; i + 1 < line.Length; i += on + off)
                    Handles.DrawAAPolyLine(width, line.Skip(i).Take(Mathf.Min(on, line.Length - 1 - i) + 1).ToArray());
            }
        }

        // ---- shapes, as polylines (resampled so dashes read evenly)

        static Vector3 Perpendicular(Vector3 n)
        {
            var u = Vector3.Cross(n, Mathf.Abs(Vector3.Dot(n, Vector3.up)) > 0.95f ? Vector3.right : Vector3.up);
            return u.normalized;
        }

        static Vector3[] Circle(Vector3 c, Vector3 normal, float r, int n = 36)
        {
            var u = Perpendicular(normal);
            var w = Vector3.Cross(normal, u);
            var pts = new Vector3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float a = 2f * Mathf.PI * i / n;
                pts[i] = c + (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * r;
            }
            return pts;
        }

        /// <summary>A half circle around <paramref name="c"/> from +<paramref name="side"/> over <paramref name="apex"/> to -<paramref name="side"/>.</summary>
        static Vector3[] Arc(Vector3 c, Vector3 side, Vector3 apex, float r, int n = 18)
        {
            var pts = new Vector3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.PI * i / n;
                pts[i] = c + (side * Mathf.Cos(a) + apex * Mathf.Sin(a)) * r;
            }
            return pts;
        }

        static Vector3[] Segment(Vector3 a, Vector3 b, int n = 12)
        {
            var pts = new Vector3[n + 1];
            for (int i = 0; i <= n; i++) pts[i] = Vector3.Lerp(a, b, (float)i / n);
            return pts;
        }

        static List<Vector3[]> Shape(Volume v, Camera cam)
        {
            var lines = new List<Vector3[]>();
            if (v.kind == VolumeKind.Floor || v.plane)
            {
                var right = Vector3.Cross(v.axis, Vector3.forward).sqrMagnitude > 0.01f ? Vector3.Cross(v.axis, Vector3.forward).normalized : Vector3.right;
                var fwd = Vector3.Cross(right, v.axis);
                var o = v.center;
                lines.Add(Segment(o - right * 0.5f - fwd * 0.5f, o + right * 0.5f - fwd * 0.5f));
                lines.Add(Segment(o + right * 0.5f - fwd * 0.5f, o + right * 0.5f + fwd * 0.5f));
                lines.Add(Segment(o + right * 0.5f + fwd * 0.5f, o - right * 0.5f + fwd * 0.5f));
                lines.Add(Segment(o - right * 0.5f + fwd * 0.5f, o - right * 0.5f - fwd * 0.5f));
                lines.Add(Segment(o, o + v.axis * 0.15f));
                return lines;
            }
            if (v.kind == VolumeKind.PhysBone)
            {
                ChainShape(v, lines, cam);
                return lines;
            }

            if (v.IsSphere || v.region.colliderShape == ColliderShape.Sphere && v.kind == VolumeKind.Collider)
            {
                foreach (var n in new[] { Vector3.right, Vector3.up, Vector3.forward }) lines.Add(Circle(v.center, n, v.radius));
                lines.Add(Circle(v.center, cam.transform.forward, v.radius));
                return lines;
            }

            // capsule: a ring and two half circles at each end, joined by four lines
            var axis = v.axis.normalized;
            float half = Mathf.Max(0f, 0.5f * v.height - v.radius);
            var top = v.center + axis * half;
            var bottom = v.center - axis * half;
            var u = Perpendicular(axis);
            var w = Vector3.Cross(axis, u);
            lines.Add(Circle(top, axis, v.radius));
            lines.Add(Circle(bottom, axis, v.radius));
            foreach (var side in new[] { u, w })
            {
                lines.Add(Arc(top, side, axis, v.radius));
                lines.Add(Arc(bottom, side, -axis, v.radius));
            }
            foreach (var off in new[] { u, -u, w, -w }) lines.Add(Segment(top + off * v.radius, bottom + off * v.radius));
            return lines;
        }

        /// <summary>The PhysBone radius along its chain: a ring at each bone (radius x the curve) joined by four lines, plus a view-facing ring.</summary>
        static void ChainShape(Volume v, List<Vector3[]> lines, Camera cam)
        {
            int n = v.points.Length;
            var rings = new List<(Vector3 c, Vector3 u, Vector3 w, float r)>();
            for (int i = 0; i < n; i++)
            {
                var dir = i + 1 < n ? v.points[i + 1] - v.points[i] : v.points[i] - v.points[i - 1];
                dir = dir.sqrMagnitude > 1e-10f ? dir.normalized : Vector3.up;
                float t = n > 1 ? (float)i / (n - 1) : 0f;
                float r = v.radius * (v.curve != null && v.curve.length >= 2 ? Mathf.Max(0f, v.curve.Evaluate(t)) : 1f);
                var u = Perpendicular(dir);
                rings.Add((v.points[i], u, Vector3.Cross(dir, u), r));
                lines.Add(Circle(v.points[i], dir, r));
                lines.Add(Circle(v.points[i], cam.transform.forward, r));
            }
            for (int i = 0; i + 1 < n; i++)
            {
                var a = rings[i];
                var b = rings[i + 1];
                foreach (var s in new[] { 1f, -1f })
                {
                    lines.Add(Segment(a.c + a.u * (s * a.r), b.c + b.u * (s * b.r)));
                    lines.Add(Segment(a.c + a.w * (s * a.r), b.c + b.w * (s * b.r)));
                }
            }
        }

        // ---- handles on the selected volume

        static bool CanMove(Volume v) => v != null && v.editable && (v.kind == VolumeKind.Collider || v.kind == VolumeKind.Hit || v.kind == VolumeKind.Touch || v.kind == VolumeKind.Custom);
        static bool CanRotate(Volume v) => v != null && v.editable && (v.kind == VolumeKind.Collider && v.region.colliderShape == ColliderShape.Capsule
            || v.kind == VolumeKind.Custom && v.collider && v.collider.shapeType != VRCPhysBoneColliderBase.ShapeType.Sphere);
        static bool CanSize(Volume v) => v != null && v.editable && !v.plane; // a plane has no radius

        /// <summary>The chosen tool, or Size when the chosen one does not apply to this volume (a PhysBone radius has no arrows to move, for example).</summary>
        static Tool ToolFor(Volume v)
        {
            var tool = (Tool)SessionState.GetInt("Softform.Collision.Tool", 0);
            if (tool == Tool.Size && v != null && v.plane) return Tool.Move;
            if (tool == Tool.Move && !CanMove(v) || tool == Tool.Rotate && !CanRotate(v)) return Tool.Size;
            return tool;
        }

        // Every edit goes through ShapeState: with a size blendshape showing it becomes that blendshape's adjustment, otherwise the base value.
        static void EditHandles(SoftformRegion r, Volume v, Transform root)
        {
            if (!v.editable || !BreastPreview.ShowColliders && (v.kind == VolumeKind.Collider || v.kind == VolumeKind.Custom)) return;
            var tool = ToolFor(v);
            var layout = ShapeState.Layout(r);

            switch (v.kind)
            {
                case VolumeKind.Collider:
                    if (tool == Tool.Move) MoveHandle(r, v, root, OffsetKind.Collider, layout);
                    else if (tool == Tool.Rotate && r.colliderShape == ColliderShape.Capsule)
                    {
                        var effective = ShapeState.Effective(r, v.left, OffsetKind.Rotation, layout);
                        EditorGUI.BeginChangeCheck();
                        var turned = Handles.RotationHandle(CollisionVolumes.HandleRotation(root, v.left, effective), v.center);
                        if (EditorGUI.EndChangeCheck()) ShapeState.Move(r, v.left, OffsetKind.Rotation, AngleDelta(effective, CollisionVolumes.StoredRotation(root, v.left, turned)), layout);
                    }
                    else if (tool == Tool.Size)
                    {
                        SizeHandle(r, v, SizeKind.Collider, layout);
                        if (r.colliderShape == ColliderShape.Capsule && r.colliderMode == ColliderMode.Manual) HeightHandle(r, v);
                    }
                    break;

                case VolumeKind.Hit:
                    if (tool == Tool.Move) MoveHandle(r, v, root, OffsetKind.Hit, layout);
                    else if (tool == Tool.Size) SizeHandle(r, v, SizeKind.Hit, layout);
                    break;

                case VolumeKind.Touch:
                    if (tool == Tool.Move) MoveHandle(r, v, root, OffsetKind.Touch, layout);
                    else if (tool == Tool.Size) SizeHandle(r, v, SizeKind.Touch, layout);
                    break;

                case VolumeKind.PhysBone:
                    if (tool == Tool.Size) SizeHandle(r, v, SizeKind.PhysBone, layout);
                    break;

                case VolumeKind.Custom:
                    EditCustom(v, tool);
                    break;
            }
        }

        /// <summary>
        /// A custom collider is the user's own component, so the handles write to it directly (with Undo and prefab overrides), not through
        /// ShapeState: its values are fixed, they do not follow the size blendshapes. Anything else using the collider moves with it.
        /// </summary>
        static void EditCustom(Volume v, Tool tool)
        {
            var c = v.collider;
            if (!c) return;
            var space = CollisionVolumes.CustomSpace(c);
            var world = space.rotation * c.rotation;
            float scale = Mathf.Max(1e-5f, space.lossyScale.x);
            var root = CollisionVolumes.AvatarRoot(v.region);
            var pair = MirrorPair(v); // the same edit, reflected, on the collider of the other side
            var pairSpace = pair ? CollisionVolumes.CustomSpace(pair) : null;
            float pairScale = pair ? Mathf.Max(1e-5f, pairSpace.lossyScale.x) : 1f;

            if (tool == Tool.Move)
            {
                EditorGUI.BeginChangeCheck();
                var moved = Handles.PositionHandle(v.center, world);
                if (!EditorGUI.EndChangeCheck()) return;
                Record("Move custom collider", c, pair);
                c.position = CollisionVolumes.Round(space.InverseTransformPoint(moved), 0.0001f);
                if (pair) pair.position = CollisionVolumes.Round(pairSpace.InverseTransformPoint(CollisionVolumes.MirrorPoint(root, moved)), 0.0001f);
            }
            else if (tool == Tool.Rotate)
            {
                EditorGUI.BeginChangeCheck();
                var turned = Handles.RotationHandle(world, v.center);
                if (!EditorGUI.EndChangeCheck()) return;
                Record("Rotate custom collider", c, pair);
                c.rotation = Quaternion.Inverse(space.rotation) * turned;
                if (pair) pair.rotation = Quaternion.Inverse(pairSpace.rotation) * CollisionVolumes.MirrorRotation(root, turned);
            }
            else if (tool == Tool.Size)
            {
                bool changed = false;
                if (RadiusDrag(v, out float radius))
                {
                    changed = true;
                    Record("Resize custom collider", c, pair);
                    c.radius = Mathf.Max(0.001f, radius / scale);
                    if (pair && pair.shapeType != VRCPhysBoneColliderBase.ShapeType.Plane) pair.radius = Mathf.Max(0.001f, radius / pairScale);
                }
                if (c.shapeType == VRCPhysBoneColliderBase.ShapeType.Capsule && TipDrag(v, out float height))
                {
                    changed = true;
                    Record("Resize custom collider", c, pair);
                    c.height = Mathf.Max(2f * c.radius, height / scale);
                    if (pair && pair.shapeType == VRCPhysBoneColliderBase.ShapeType.Capsule) pair.height = Mathf.Max(2f * pair.radius, height / pairScale);
                }
                if (!changed) return;
            }
            Edited(c);
            if (pair) Edited(pair);
        }

        const string MirrorKey = "Softform.Collision.MirrorCustom";

        /// <summary>The custom collider of the other side to edit together with this one (same name, Arm L / Arm R), or null when there is none or the mirror is off.</summary>
        static VRCPhysBoneColliderBase MirrorPair(Volume v) =>
            v.collider && SessionState.GetBool(MirrorKey, true) ? CustomColliders.Mirror(v.region, v.collider) : null;

        static void Record(string name, VRCPhysBoneColliderBase c, VRCPhysBoneColliderBase pair) =>
            Undo.RecordObjects(pair ? new UnityEngine.Object[] { c, pair } : new UnityEngine.Object[] { c }, name);

        static void Edited(VRCPhysBoneColliderBase c)
        {
            EditorUtility.SetDirty(c);
            PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            SceneView.RepaintAll();
        }

        /// <summary>The shortest signed turn from one stored angle to another, so a wrap at +-180 does not become a 360 degree delta.</summary>
        static Vector3 AngleDelta(Vector3 from, Vector3 to) =>
            new Vector3(Mathf.DeltaAngle(from.x, to.x), Mathf.DeltaAngle(from.y, to.y), Mathf.DeltaAngle(from.z, to.z));

        static void MoveHandle(SoftformRegion r, Volume v, Transform root, OffsetKind kind, BreastLayout layout)
        {
            EditorGUI.BeginChangeCheck();
            var moved = Handles.PositionHandle(v.center, root.rotation);
            if (!EditorGUI.EndChangeCheck() || (moved - v.center).sqrMagnitude < 1e-10f) return;
            ShapeState.Move(r, v.left, kind, CollisionVolumes.ToNeutral(root, v.left, moved - v.center), layout);
        }

        const float HandleDot = 0.07f; // resize squares: the same size on screen at any zoom, about twice Unity's own radius dots

        /// <summary>
        /// A resize square: a dark backing so it reads on any avatar (the same trick as the pick dots), drawn through the mesh, then a slider along
        /// <paramref name="direction"/>. Returns the dragged position.
        /// </summary>
        static Vector3 DotSlider(Vector3 point, Vector3 direction, Color color)
        {
            float size = HandleUtility.GetHandleSize(point) * HandleDot;
            var savedTest = Handles.zTest;
            Handles.zTest = CompareFunction.Always;
            if (Event.current.type == EventType.Repaint)
            {
                Handles.color = Outline;
                Handles.DotHandleCap(0, point, Quaternion.identity, size * 1.4f, EventType.Repaint);
            }
            Handles.color = color;
            var moved = Handles.Slider(point, direction, size, Handles.DotHandleCap, 0.001f);
            Handles.zTest = savedTest;
            return moved;
        }

        /// <summary>
        /// The radius handle: four squares on the volume's outline, facing the camera. The radius you drag to is in meters, the same as the volume
        /// drawn (not a multiplier).
        /// </summary>
        static void SizeHandle(SoftformRegion r, Volume v, SizeKind kind, BreastLayout layout)
        {
            if (RadiusDrag(v, out float radius)) ShapeState.Scale(r, v.left, kind, radius / Mathf.Max(1e-4f, v.radius), layout, v.radius);
        }

        /// <summary>The four radius squares; true while one is dragged, with the radius (meters) it was dragged to.</summary>
        static bool RadiusDrag(Volume v, out float newRadius)
        {
            var view = SceneView.currentDrawingSceneView;
            var cam = view ? view.camera : Camera.current;
            var right = cam ? cam.transform.right : Vector3.right;
            var up = cam ? cam.transform.up : Vector3.up;
            var color = ColorOf(v);
            float radius = v.radius;
            EditorGUI.BeginChangeCheck();
            foreach (var dir in new[] { right, -right, up, -up })
            {
                var moved = DotSlider(v.center + dir * v.radius, dir, color);
                float dragged = Vector3.Dot(moved - v.center, dir);
                if (Mathf.Abs(dragged - v.radius) > 1e-6f) radius = Mathf.Max(0.001f, dragged); // only the square being dragged differs
            }
            newRadius = radius;
            return EditorGUI.EndChangeCheck();
        }

        /// <summary>A dot at the capsule's tip; true while it is dragged, with the total height (meters) it was dragged to.</summary>
        static bool TipDrag(Volume v, out float newHeight)
        {
            var tip = v.center + v.axis * (0.5f * v.height);
            EditorGUI.BeginChangeCheck();
            var moved = DotSlider(tip, v.axis, ColorOf(v));
            float grow = 2f * Vector3.Dot(moved - tip, v.axis);
            newHeight = v.height + grow;
            return EditorGUI.EndChangeCheck() && Mathf.Abs(grow) >= 1e-5f;
        }

        /// <summary>The capsule's length (Manual mode): a dot at the tip. Stretch is a base value; the size blendshapes scale it with the radius.</summary>
        static void HeightHandle(SoftformRegion r, Volume v)
        {
            if (!TipDrag(v, out float height)) return;
            var so = new SerializedObject(r);
            so.FindProperty(CollisionVolumes.PathPrefix(r, v.left) + "manualStretch").floatValue = Mathf.Clamp(CollisionVolumes.StretchFor(height, v.radius), 0f, 3f);
            so.ApplyModifiedProperties();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        // ---- the test probe

        static void DrawProbe(SoftformRegion r)
        {
            if (!CollisionProbe.Enabled) return;
            EditorGUI.BeginChangeCheck();
            var position = Handles.PositionHandle(CollisionProbe.Position, Quaternion.identity);
            if (EditorGUI.EndChangeCheck()) CollisionProbe.Position = position;

            var hits = CollisionProbe.Overlaps(r);
            if (Event.current.type != EventType.Repaint) return;
            var color = hits.Count > 0 ? new Color(1f, 0.25f, 0.25f) : new Color(0.9f, 0.9f, 0.9f);
            var saved = Handles.zTest;
            Handles.zTest = CompareFunction.Always;
            var cam = SceneView.currentDrawingSceneView ? SceneView.currentDrawingSceneView.camera : Camera.current;
            var ring = new Volume { region = r, kind = VolumeKind.Touch, center = CollisionProbe.Position, radius = CollisionProbe.Radius, height = 2f * CollisionProbe.Radius };
            var shape = Shape(ring, cam);
            Stroke(shape, Outline, 5f, Dash.Dashed);
            Stroke(shape, color, 2.5f, Dash.Dashed);
            string text = Loc.T("probe.label") + (hits.Count == 0 ? " · " + Loc.T("probe.none")
                : "\n" + string.Join("\n", hits.Select(h => $"{h.volume.Description}: {h.depth * 100f:0.0} cm")));
            Handles.Label(CollisionProbe.Position + cam.transform.up * (CollisionProbe.Radius + 0.02f), text, labelStyle ?? EditorStyles.miniBoldLabel);
            Handles.zTest = saved;
        }

        // ---- the small panel in the corner of the Scene View

        // Layout constants of the panel (points): one rhythm, so the rows line up and the height is known without measuring text.
        const float Pad = 8f, RowHeight = 20f, Gap = 6f, TitleHeight = 18f, SubtitleHeight = 14f;
        // The panel lets the scene show through; text and controls stay readable over a dark or light avatar at this level.
        const float PanelOpacity = 0.45f;
        // Controls add their own vertical margins (about 2 pt each side); this keeps the last row from being clipped by the area.
        const float RowSlack = 4f;

        static GUIStyle titleStyle, subtitleStyle, panelHint;

        static void EnsureStyles()
        {
            if (titleStyle != null) return;
            // One line each, cut with an ellipsis instead of wrapping into the rows below.
            titleStyle = new GUIStyle(EditorStyles.boldLabel) { clipping = TextClipping.Clip, fontSize = 12, padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0) };
            subtitleStyle = new GUIStyle(EditorStyles.miniLabel) { clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0) };
            subtitleStyle.normal.textColor = EditorGUIUtility.isProSkin ? new Color(0.62f, 0.62f, 0.62f) : new Color(0.33f, 0.33f, 0.33f);
            panelHint = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true, padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0) };
        }

        /// <summary>Draws the flat panel behind the controls (follows the editor skin) and opens the area for them. Pair with <see cref="EndPanel"/>.</summary>
        static void BeginPanel(Rect rect)
        {
            EnsureStyles();
            bool pro = EditorGUIUtility.isProSkin;
            EditorGUI.DrawRect(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f), new Color(0f, 0f, 0f, pro ? 0.55f : 0.3f)); // 1 pt edge
            EditorGUI.DrawRect(rect, pro ? new Color(0.16f, 0.16f, 0.16f, PanelOpacity) : new Color(0.88f, 0.88f, 0.88f, PanelOpacity));
            GUILayout.BeginArea(new Rect(rect.x + Pad, rect.y + Pad, rect.width - 2f * Pad, rect.height - 2f * Pad));
        }

        static void EndPanel() => GUILayout.EndArea();

        static void Divider()
        {
            var line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(line, new Color(0.5f, 0.5f, 0.5f, 0.35f));
        }

        /// <summary>A row of buttons that read as one control (the selected one lit), each item can be disabled on its own.</summary>
        static int Segmented(int selected, string[] names, bool[] enabled)
        {
            int result = selected;
            using (new EditorGUILayout.HorizontalScope(GUILayout.Height(RowHeight)))
            {
                for (int i = 0; i < names.Length; i++)
                {
                    var style = names.Length == 1 ? EditorStyles.miniButton : i == 0 ? EditorStyles.miniButtonLeft : i == names.Length - 1 ? EditorStyles.miniButtonRight : EditorStyles.miniButtonMid;
                    using (new EditorGUI.DisabledScope(!enabled[i]))
                        if (GUILayout.Toggle(selected == i, names[i], style, GUILayout.MinWidth(0f), GUILayout.Height(RowHeight)) && selected != i) result = i;
                }
            }
            return result;
        }

        /// <summary>A toggle that selects one contact (Touch or Slap) with the Size tool; clicking the lit one again goes back to the side's collider and the earlier tool.</summary>
        static void ContactToggle(Volume contact, Volume active, List<Volume> volumes, string labelKey, string tipKey)
        {
            using (new EditorGUI.DisabledScope(contact == null))
            {
                bool on = contact != null && contact.Is(active);
                bool now = GUILayout.Toggle(on, new GUIContent(Loc.T(labelKey), Loc.T(tipKey)), EditorStyles.miniButton, GUILayout.MinWidth(0f), GUILayout.Height(RowHeight));
                if (contact == null || now == on) return;
                if (now)
                {
                    // switching from the other contact keeps the tool that was set before either was picked
                    if (active == null) SessionState.SetInt("Softform.Collision.ToolBeforeContact", SessionState.GetInt("Softform.Collision.Tool", 0));
                    CollisionSelection.Select(contact);
                    SessionState.SetInt("Softform.Collision.Tool", (int)Tool.Size);
                }
                else
                {
                    var collider = volumes.FirstOrDefault(v => v.kind == VolumeKind.Collider && v.left == contact.left);
                    if (collider != null) CollisionSelection.Select(collider);
                    SessionState.SetInt("Softform.Collision.Tool", SessionState.GetInt("Softform.Collision.ToolBeforeContact", 0));
                }
            }
        }

        static void DrawOverlay(SoftformRegion r, Volume selected, SceneView view, SoftformRegion[] regions, List<Volume> volumes)
        {
            EnsureStyles();
            bool modules = regions.Length > 1;
            // header + (module switch) + divider + tool row + slap row + view row, each separated by one Gap
            float rows = modules ? 4f : 3f;
            float height = 2f * Pad + TitleHeight + SubtitleHeight + Gap + 1f + Gap + 3f * (RowHeight + Gap) - Gap + (modules ? RowHeight + Gap : 0f) + rows * RowSlack;

            Handles.BeginGUI();
            BeginPanel(PanelRect(view, height));

            // 1. what is selected: a color chip that matches the volume in the scene, its kind, and where it belongs
            string title = selected != null ? Loc.T("cv.kind." + selected.kind) + (selected.built ? "" : " · " + Loc.T("cv.notBuilt")) : Loc.T("cv.none");
            // which state an edit goes to: the base values, or the size blendshape that is showing
            var shown = ShapeState.Dominant(r, ShapeState.Layout(r));
            if (selected != null && shown != null && selected.kind != VolumeKind.Custom) title += $" · {shown.shape} {shown.factor * 100f:0} %";
            string subtitle = selected != null ? selected.Subtitle : "";
            var sharedWith = selected != null ? CollisionVolumes.OtherUser(selected) : null;
            if (sharedWith) subtitle += " · " + Loc.F("cv.sharedWith", Loc.T(sharedWith is SoftformGlutes ? "cv.glutes" : "cv.breasts"));
            var mirrorOf = selected != null && selected.kind == VolumeKind.Custom ? CustomColliders.Mirror(r, selected.collider) : null;
            if (mirrorOf) subtitle += " · ↔ " + mirrorOf.name;
            using (new EditorGUILayout.HorizontalScope(GUILayout.Height(TitleHeight)))
            {
                if (selected != null)
                {
                    var chip = GUILayoutUtility.GetRect(10f, TitleHeight, GUILayout.Width(10f));
                    EditorGUI.DrawRect(new Rect(chip.x, chip.y + 4f, 10f, 10f), ColorOf(selected));
                    GUILayout.Space(4f);
                }
                GUILayout.Label(new GUIContent(title, selected?.Description), titleStyle, GUILayout.Height(TitleHeight), GUILayout.MinWidth(0f));
            }
            GUILayout.Label(new GUIContent(subtitle, subtitle), subtitleStyle, GUILayout.Height(SubtitleHeight), GUILayout.MinWidth(0f));
            GUILayout.Space(Gap);

            // 2. which module, when the object carries both
            if (modules)
            {
                var names = regions.Select(x => Loc.T(x is SoftformGlutes ? "cv.glutes" : "cv.breasts")).ToArray();
                int current = Mathf.Max(0, System.Array.IndexOf(regions, r));
                int picked = Segmented(current, names, names.Select(_ => true).ToArray());
                if (picked != current) CollisionSelection.SelectModule(regions[picked]);
                GUILayout.Space(Gap);
            }

            Divider();
            GUILayout.Space(Gap);

            // 3. what to do with it: the tool (one of three) and, set apart on the right, an action that does not change the tool
            using (new EditorGUILayout.HorizontalScope(GUILayout.Height(RowHeight)))
            {
                var tool = (int)ToolFor(selected);
                bool editable = selected != null && selected.editable;
                var enabled = new[] { editable && CanMove(selected), editable && CanRotate(selected), CanSize(selected) };
                int picked = Segmented(tool, new[] { Loc.T("tool.move"), Loc.T("tool.rotate"), Loc.T("tool.size") }, enabled);
                if (picked != tool) SessionState.SetInt("Softform.Collision.Tool", picked);

                GUILayout.Space(Gap);
                // highlights the bone of this volume in the Hierarchy without changing the selection (moving the real bone would change the rig)
                var bone = selected == null ? null : selected.collider ? selected.collider.transform : selected.left ? r.leftBase : r.rightBase;
                using (new EditorGUI.DisabledScope(!bone))
                    if (GUILayout.Button(new GUIContent(Loc.T("tool.bone"), Loc.T("tool.boneTip")), EditorStyles.miniButton, GUILayout.Height(RowHeight), GUILayout.MinWidth(0f)))
                        EditorGUIUtility.PingObject(bone);
            }
            GUILayout.Space(Gap);

            // 3b. the two contacts of this side, Touch and Slap: one click selects it with the Size tool, and the field types its radius in meters.
            // Both go through ShapeState, so at a size blendshape the radius is saved as that blendshape's adjustment.
            bool sideLeft = selected == null || selected.left;
            var touch = volumes.FirstOrDefault(v => v.kind == VolumeKind.Touch && v.left == sideLeft);
            var hit = volumes.FirstOrDefault(v => v.kind == VolumeKind.Hit && v.left == sideLeft);
            var active = touch != null && touch.Is(selected) ? touch : hit != null && hit.Is(selected) ? hit : null;
            using (new EditorGUILayout.HorizontalScope(GUILayout.Height(RowHeight)))
            {
                ContactToggle(touch, active, volumes, "tool.touch", "tool.touchTip");
                ContactToggle(hit, active, volumes, "tool.slap", "tool.slapTip");
                GUILayout.Space(Gap);
                using (new EditorGUI.DisabledScope(active == null))
                {
                    EditorGUI.BeginChangeCheck();
                    float typed = EditorGUILayout.FloatField(new GUIContent("", Loc.T("tool.contactRadius")), active == null ? 0f : Mathf.Round(active.radius * 1000f) / 1000f, GUILayout.MinWidth(0f), GUILayout.Height(RowHeight));
                    if (EditorGUI.EndChangeCheck() && active != null && active.radius > 1e-4f && typed >= 0.005f)
                        ShapeState.Scale(r, active.left, active.kind == VolumeKind.Touch ? SizeKind.Touch : SizeKind.Hit, typed / active.radius, ShapeState.Layout(r));
                    GUILayout.Label("m", EditorStyles.miniLabel, GUILayout.Width(14f));
                }
            }
            GUILayout.Space(Gap);

            // 4. how it is drawn: two switches, not buttons, so they do not compete with the tools above
            using (new EditorGUILayout.HorizontalScope(GUILayout.Height(RowHeight)))
            {
                EditorGUI.BeginChangeCheck();
                BreastPreview.SelectedOnly = EditorGUILayout.ToggleLeft(Loc.T("pv.selectedOnlyShort"), BreastPreview.SelectedOnly, EditorStyles.miniLabel, GUILayout.MinWidth(0f));
                BreastPreview.XRay = EditorGUILayout.ToggleLeft(Loc.T("pv.xrayShort"), BreastPreview.XRay, EditorStyles.miniLabel, GUILayout.MinWidth(0f));
                if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();

                // edits of a custom collider named like "Arm L" also go to "Arm R"; greyed out when the selected volume has no such pair
                using (new EditorGUI.DisabledScope(!mirrorOf))
                {
                    bool on = SessionState.GetBool(MirrorKey, true);
                    bool now = EditorGUILayout.ToggleLeft(new GUIContent(Loc.T("cv.mirrorCustom"), Loc.T("cv.mirrorTip")), on, EditorStyles.miniLabel, GUILayout.MinWidth(0f));
                    if (now != on) SessionState.SetBool(MirrorKey, now);
                }
            }

            EndPanel();
            Handles.EndGUI();
        }
    }
}
