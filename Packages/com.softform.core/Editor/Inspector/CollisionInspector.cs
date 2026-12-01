using System;
using System.Collections.Generic;
using System.Linq;
using Softform.Core;
using UnityEditor;
using UnityEngine;

namespace Softform
{
    /// <summary>
    /// The collision editing both inspectors share, in two groups. <see cref="Draw"/> is the Physics tab's "Collision" group: what pushes what
    /// (the build toggle, the PhysBone radius and its curve, the assigned collider's shape, size, offset and rotation, a list of every volume,
    /// the geometric test probe) with the details in an Advanced foldout. <see cref="DrawContacts"/> is the Interaction tab's "Contact volumes"
    /// group: the touch contact and the slap volume. Both edit the left or the right side, and at the previewed size. Fields that do not apply
    /// to the chosen shape or mode are not shown. Units are meters and degrees, stepped to 1 mm and 0.1 degree.
    /// </summary>
    internal static class CollisionInspector
    {
        const float MeterStep = 0.001f, DegreeStep = 0.1f;
        const string SideKey = "Softform.Collision.Side";

        static bool EditingLeft { get => SessionState.GetInt(SideKey, 0) == 0; set => SessionState.SetInt(SideKey, value ? 0 : 1); }

        /// <summary>The volumes of a component and which state the fields below edit: the base, or the size blendshape the preview bar shows.</summary>
        sealed class State
        {
            public List<Volume> volumes;
            public bool left;
            public string pre;
            public BreastLayout layout;
            public ActiveShape shown;
            public Volume Of(VolumeKind kind) => volumes.FirstOrDefault(v => v.kind == kind && v.left == left && !v.warn);
        }

        /// <summary>
        /// The banner that says which state the values edit, and the layout behind it. With no size blendshapes there is nothing to say and
        /// nothing is computed: the values are always the base ones.
        /// </summary>
        static State DrawBanner(SoftformRegion r)
        {
            var state = new State();
            if (r.sizeBlendshapes.Count == 0) return state;
            state.layout = ShapeState.Layout(r);
            state.shown = ShapeState.Dominant(r, state.layout);
            if (state.shown == null)
            {
                EditorGUILayout.HelpBox(Loc.T("cv.stateBase"), MessageType.None);
                return state;
            }
            EditorGUILayout.HelpBox(Loc.F("cv.stateShape", state.shown.shape, (state.shown.factor * 100f).ToString("0")), MessageType.Warning);
            if (GUILayout.Button(Loc.T("cv.backToBase"))) // the preview bar lives in the Setup tab: reset it from here
            {
                BreastPreview.Reset();
                SceneView.RepaintAll();
            }
            return state;
        }

        /// <summary>Fills in the volumes and the side being edited (call after the side toolbar, which can change it).</summary>
        static State Complete(State state, SoftformRegion r)
        {
            state.volumes = CollisionVolumes.Collect(r);
            state.left = EditingLeft || r.mirrorCollision;
            state.pre = CollisionVolumes.PathPrefix(r, state.left);
            return state;
        }

        /// <summary>The Physics tab's Collision group: the build toggle on top, then the shape and size details in an Advanced foldout.</summary>
        internal static void Draw(SerializedObject so, SoftformRegion r, string costChip = null)
        {
            Field(so, r is SoftformGlutes ? "gluteColliders" : "breastColliders");
            if (costChip != null) EditorGUILayout.LabelField("", costChip, EditorStyles.miniLabel);
            var banner = DrawBanner(r);
            if (!RegionInspector.Foldout("Collision.Shape", Loc.F("ui.advanced", Loc.T("cv.shapeTitle")), false)) return;

            DrawSides(so, r);
            var c = Complete(banner, r);
            var shown = c.shown;
            var layout = c.layout;
            string pre = c.pre;
            bool left = c.left;

            // with Mirror collision on only the left values are edited (the right side uses them)
            Header("cv.sectionRadius");
            EnumPopup(so, "physBoneRadiusMode", typeof(PhysBoneRadiusMode));
            if (r.physBoneRadiusMode == PhysBoneRadiusMode.Manual)
            {
                // the glute PhysBone follows the size through its proxies; the breast one cannot (VRChat cannot animate a radius)
                if (shown != null && r is SoftformGlutes) StateSize(so, r, left, SizeKind.PhysBone, "radius", c.Of(VolumeKind.PhysBone), layout);
                else Field(so, pre + "radius", MeterStep);
                if (shown != null && !(r is SoftformGlutes)) EditorGUILayout.HelpBox(Loc.T("cv.pbBaseOnly"), MessageType.None);
            }
            Field(so, pre + "radiusCurve");
            DrawRadiusInfo(r, left, c.volumes);

            Header("cv.sectionCollider");
            EnumPopup(so, "colliderMode", typeof(ColliderMode));
            EnumPopup(so, "colliderShape", typeof(ColliderShape));
            bool capsule = r.colliderShape == ColliderShape.Capsule;
            if (shown == null)
            {
                if (r.colliderMode == ColliderMode.Manual)
                {
                    Field(so, pre + "manualRadius", MeterStep);
                    if (capsule) Field(so, pre + "manualStretch", 0.01f);
                }
                Field(so, pre + "colliderOffset", MeterStep);
                if (capsule) Field(so, pre + "colliderRotation", DegreeStep);
                Field(so, pre + "colliderSizeScale", 0.01f);
            }
            else
            {
                // at a size: the collider as it is drawn now (what you set here becomes the blendshape's adjustment)
                StateSize(so, r, left, SizeKind.Collider, "manualRadius", c.Of(VolumeKind.Collider), layout);
                StateVector(so, r, left, OffsetKind.Collider, "colliderOffset", layout);
                if (capsule) StateVector(so, r, left, OffsetKind.Rotation, "colliderRotation", layout);
            }
            Field(so, "limitRadiusToNeighbour");

            DrawVolumeList(r, c.volumes);
            DrawProbe(r, c.volumes);
        }

        /// <summary>The Interaction tab's Contact volumes group: where and how big the touch contact and the slap volume are, on the side being edited.</summary>
        internal static void DrawContacts(SerializedObject so, SoftformRegion r)
        {
            var banner = DrawBanner(r);
            if (r.mirrorCollision) EditingLeft = true;
            else DrawSideToolbar();
            var c = Complete(banner, r);
            var shown = c.shown;
            var layout = c.layout;
            string pre = c.pre;
            bool left = c.left;

            if (c.volumes.Any(v => v.kind == VolumeKind.Touch))
            {
                Header("cv.sectionTouch");
                if (shown == null)
                {
                    Field(so, pre + "touchOffset", MeterStep);
                    Field(so, pre + "touchRadius", MeterStep);
                }
                else
                {
                    StateVector(so, r, left, OffsetKind.Touch, "touchOffset", layout);
                    StateSize(so, r, left, SizeKind.Touch, "touchRadius", c.Of(VolumeKind.Touch), layout);
                }
                EditorGUILayout.HelpBox(Loc.T("cv.touchInfo"), MessageType.None);
            }

            if (c.volumes.Any(v => v.kind == VolumeKind.Hit))
            {
                Header("cv.sectionHit");
                if (shown == null)
                {
                    Field(so, pre + "hitOffset", MeterStep);
                    Field(so, pre + "hitRadius", MeterStep);
                    Field(so, pre + "hitSizeScale", 0.01f);
                }
                else
                {
                    StateVector(so, r, left, OffsetKind.Hit, "hitOffset", layout);
                    StateSize(so, r, left, SizeKind.Hit, "hitRadius", c.Of(VolumeKind.Hit), layout);
                }
                DrawSlapInfo(r, c.volumes, left);
            }
        }

        // ---- values at a size (an edit becomes the showing blendshape's adjustment)

        /// <summary>An offset or a rotation, shown as it is drawn at the previewed size.</summary>
        static void StateVector(SerializedObject so, SoftformRegion r, bool left, OffsetKind kind, string field, BreastLayout layout)
        {
            var effective = ShapeState.Effective(r, left, kind, layout);
            EditorGUI.BeginChangeCheck();
            var typed = EditorGUILayout.Vector3Field(StateLabel(so, field), effective);
            if (!EditorGUI.EndChangeCheck()) return;
            so.ApplyModifiedProperties();
            ShapeState.Move(r, left, kind, typed - effective, layout);
            so.Update();
        }

        /// <summary>A size in meters (the drawn volume's radius at the previewed size); null volume = nothing to show.</summary>
        static void StateSize(SerializedObject so, SoftformRegion r, bool left, SizeKind kind, string field, Volume volume, BreastLayout layout)
        {
            if (volume == null) return;
            EditorGUI.BeginChangeCheck();
            float typed = EditorGUILayout.FloatField(StateLabel(so, field), volume.radius);
            if (!EditorGUI.EndChangeCheck() || typed <= 1e-4f) return;
            so.ApplyModifiedProperties();
            ShapeState.Scale(r, left, kind, typed / Mathf.Max(1e-4f, volume.radius), layout);
            so.Update();
        }

        static GUIContent StateLabel(SerializedObject so, string field) => Loc.Label(so.FindProperty(field));

        // ---- sides and mirroring

        static void DrawSides(SerializedObject so, SoftformRegion r)
        {
            if (r.mirrorCollision)
            {
                EditorGUILayout.HelpBox(Loc.T("cv.mirrorOn"), MessageType.None);
                EditingLeft = true;
            }
            else
            {
                DrawSideToolbar();
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(Loc.T("cv.mirrorLR"))) Mirror(so, r, true);
                // with Mirror collision on the right values are hidden and unused, so copying them over the left would lose the left ones
                if (!r.mirrorCollision && GUILayout.Button(Loc.T("cv.mirrorRL"))) Mirror(so, r, false);
            }
        }

        /// <summary>The Left / Right switch (only when the two sides have their own values).</summary>
        static void DrawSideToolbar() =>
            EditingLeft = GUILayout.Toolbar(EditingLeft ? 0 : 1, new[] { Loc.T("cv.left"), Loc.T("cv.right") }) == 0;

        /// <summary>
        /// Copies one side's collision values onto the other and turns Mirror collision off, so either side can be fine-tuned afterwards. The
        /// values are side-neutral (X outward, angles in the avatar's frame), so a copy puts the other side where the mirror image would be,
        /// whatever each bone's own axes are.
        /// </summary>
        static void Mirror(SerializedObject so, SoftformRegion r, bool fromLeft)
        {
            so.ApplyModifiedProperties();
            Undo.RecordObject(r, "Mirror Softform collision");
            r.CopyCollision(fromLeft);
            r.mirrorCollision = false;
            EditorUtility.SetDirty(r);
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            so.Update();
            SceneView.RepaintAll();
            GUIUtility.ExitGUI();
        }

        // ---- sections

        static void Header(string key)
        {
            EditorGUILayout.Space(2);
            EditorGUILayout.LabelField(Loc.T(key), EditorStyles.boldLabel);
        }

        /// <summary>The PhysBone radius in world meters, and the number the SDK gets (it multiplies the radius by the scale of the proxy chain).</summary>
        static void DrawRadiusInfo(SoftformRegion r, bool left, List<Volume> volumes)
        {
            var v = volumes.FirstOrDefault(x => x.kind == VolumeKind.PhysBone && x.left == left);
            var bone = left ? r.leftBase : r.rightBase;
            if (v == null || !bone || !bone.parent) return;
            float scale = ProxyChainBuilder.ProxyScale(bone.parent);
            string follow = r.physBoneRadiusMode == PhysBoneRadiusMode.FollowCollider ? Loc.T("cv.followInfo") + " " : "";
            EditorGUILayout.HelpBox(follow + Loc.F("cv.radiusInfo", v.radius, scale, v.radius / scale), MessageType.None);
        }

        /// <summary>What drives the slap: a Contact Receiver (detection volume, kept apart from the physical collider) and the hands that push the PhysBone.</summary>
        static void DrawSlapInfo(SoftformRegion r, List<Volume> volumes, bool left)
        {
            var plan = CollisionVolumes.Plan(r);
            var hit = volumes.FirstOrDefault(x => x.kind == VolumeKind.Hit && x.left == left);
            if (plan == null || hit == null) return;
            string hands = plan.handColliders.Count == 0 ? Loc.T("cv.noHands")
                : string.Join(", ", plan.handColliders.Where(c => c).Take(4).Select(c => c.name)) + (plan.handColliders.Count > 4 ? ", …" : "");
            EditorGUILayout.HelpBox(Loc.F("cv.slapInfo", hit.chain, r.impactMinVelocity, hands), MessageType.None);
        }

        // ---- the list of volumes

        static void DrawVolumeList(SoftformRegion r, List<Volume> volumes)
        {
            if (volumes.Count == 0) return;
            Header("cv.sectionVolumes");
            var selected = CollisionSelection.Current(volumes);
            foreach (var v in volumes)
            {
                if (v.kind == VolumeKind.Floor) continue;
                bool on = v.Is(selected);

                var text = (on ? "▶ " : "   ") + v.Description + (v.built ? "" : " (" + Loc.T("cv.notBuilt") + ")");
                if (GUILayout.Toggle(on, text, EditorStyles.miniButton) && !on) CollisionSelection.Select(v);
            }
        }

        // ---- the test probe

        static void DrawProbe(SoftformRegion r, List<Volume> volumes)
        {
            if (!RegionInspector.Foldout("Probe", Loc.T("probe.title"), false)) return;

            EditorGUILayout.HelpBox(Loc.T("probe.note"), MessageType.Info);
            bool enabled = EditorGUILayout.Toggle(Loc.T("probe.enable"), CollisionProbe.Enabled);
            if (enabled != CollisionProbe.Enabled) CollisionProbe.Enabled = enabled;
            if (!enabled) return;

            CollisionProbe.Target = EditorGUILayout.Popup(Loc.T("probe.target"), CollisionProbe.Target,
                new[] { Loc.T("probe.thisModule"), Loc.T("probe.otherModule"), Loc.T("probe.both") });
            EditorGUI.BeginChangeCheck();
            float radius = EditorGUILayout.Slider(Loc.T("probe.radius"), CollisionProbe.Radius, 0.005f, 0.2f);
            if (EditorGUI.EndChangeCheck()) { CollisionProbe.Radius = radius; SceneView.RepaintAll(); }

            foreach (bool left in new[] { true, false })
                using (new EditorGUILayout.HorizontalScope())
                {
                    string side = Loc.T(left ? "cv.left" : "cv.right");
                    if (GUILayout.Button($"{Loc.T("probe.centered")} ({side})")) CollisionProbe.Place(r, left, false);
                    if (GUILayout.Button($"{Loc.T("probe.nearMiss")} ({side})")) CollisionProbe.Place(r, left, true);
                    if (GUILayout.Button($"{Loc.T("probe.opposite")} ({side})")) ReportOpposite(r, left);
                }

            var hits = CollisionProbe.Overlaps(r);
            if (hits.Count == 0) EditorGUILayout.LabelField(Loc.T("probe.none"));
            foreach (var h in hits) EditorGUILayout.LabelField(h.volume.Description, $"{h.depth * 100f:0.0} cm");
        }

        static void ReportOpposite(SoftformRegion r, bool left)
        {
            var result = CollisionProbe.Opposite(r, left);
            string message = result == null ? Loc.T("probe.noHit")
                : result.Value.reaches ? Loc.F("probe.oppositeYes", Loc.T(left ? "cv.left" : "cv.right"), result.Value.depth * 100f)
                : Loc.F("probe.oppositeNo", Loc.T(left ? "cv.left" : "cv.right"));
            EditorUtility.DisplayDialog(Loc.T("probe.title"), message, Loc.T("dlg.ok"));
        }

        /// <summary>What the Scene View draws: the same toggles in both inspectors (and in the Scene View's own panel).</summary>
        internal static void PreviewToggles()
        {
            EditorGUI.BeginChangeCheck();
            BreastPreview.ShowColliders = EditorGUILayout.ToggleLeft(Loc.T("pv.colliders"), BreastPreview.ShowColliders);
            BreastPreview.ShowTouch = EditorGUILayout.ToggleLeft(Loc.T("pv.touch"), BreastPreview.ShowTouch);
            BreastPreview.ShowPhysBone = EditorGUILayout.ToggleLeft(Loc.T("pv.physbone"), BreastPreview.ShowPhysBone);
            BreastPreview.ShowKeys = EditorGUILayout.ToggleLeft(Loc.T("pv.keys"), BreastPreview.ShowKeys);
            BreastPreview.SelectedOnly = EditorGUILayout.ToggleLeft(Loc.T("pv.selectedOnly"), BreastPreview.SelectedOnly);
            BreastPreview.XRay = EditorGUILayout.ToggleLeft(Loc.T("pv.xray"), BreastPreview.XRay);
            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
        }

        // ---- field helpers

        static void Field(SerializedObject so, string path, float step = 0f)
        {
            var p = so.FindProperty(path);
            if (p == null) return;
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(p, Loc.Label(p), true);
            if (!EditorGUI.EndChangeCheck()) return;
            if (step > 0f && p.propertyType == SerializedPropertyType.Float) p.floatValue = Mathf.Round(p.floatValue / step) * step;
            else if (step > 0f && p.propertyType == SerializedPropertyType.Vector3) p.vector3Value = CollisionVolumes.Round(p.vector3Value, step);
            if (so.ApplyModifiedProperties()) SceneView.RepaintAll(); // also so the checks below read the new value
        }

        static void EnumPopup(SerializedObject so, string path, Type type)
        {
            var p = so.FindProperty(path);
            if (p == null) return;
            RegionInspector.EnumField(p, Loc.Label(p), type);
            if (so.ApplyModifiedProperties()) SceneView.RepaintAll(); // also so the checks below read the new value
        }
    }
}
