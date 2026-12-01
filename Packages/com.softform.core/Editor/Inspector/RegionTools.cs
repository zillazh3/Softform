using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Softform.Core;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Softform
{
    /// <summary>
    /// What the Breast and Glutes inspectors share: suggesting bones and size blendshapes (also the fix buttons of the validation), and the
    /// "Size and fit" section of the Setup tab (size sliders, manual size source, per-size adjustments, scene preview toggles).
    /// </summary>
    internal static class RegionTools
    {
        static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        // ---- bones and size shapes (also the targets of the validation fix buttons)

        internal static void SuggestBones(SoftformRegion r)
        {
            bool glutes = r is SoftformGlutes;
            var avatar = r.GetComponentInParent<VRCAvatarDescriptor>(true);
            if (!avatar)
            {
                EditorUtility.DisplayDialog("Softform", Loc.T("dlg.noAvatar"), Loc.T("dlg.ok"));
                return;
            }
            Transform left, right;
            if (glutes) BreastSuggest.FindGlutes(avatar.transform, out left, out right);
            else BreastSuggest.Find(avatar.transform, out left, out right);
            if (!left && !right)
            {
                EditorUtility.DisplayDialog("Softform", Loc.T(glutes ? "dlg.noBoneMatchGlute" : "dlg.noBoneMatch"), Loc.T("dlg.ok"));
                return;
            }

            string none = Loc.T("dlg.none");
            string msg = Loc.F("dlg.suggestedBones", left ? PathOf(left, avatar.transform) : none, right ? PathOf(right, avatar.transform) : none);
            if (!EditorUtility.DisplayDialog(Loc.T("dlg.suggestedBonesTitle"), msg, Loc.T("dlg.assign"), Loc.T("dlg.cancel"))) return;

            Undo.RecordObject(r, "Assign Softform bones");
            if (left) r.leftBase = left;
            if (right) r.rightBase = right;
            EditorUtility.SetDirty(r);
        }

        static string PathOf(Transform t, Transform root) => AnimationUtility.CalculateTransformPath(t, root);

        internal static void SuggestSizeShapes(SoftformRegion r)
        {
            bool glutes = r is SoftformGlutes;
            var mesh = r.targetMesh ? r.targetMesh.sharedMesh : null;
            var found = glutes ? BreastSuggest.FindGluteSizeShapes(mesh) : BreastSuggest.FindSizeShapes(mesh);
            if (found.Count == 0)
            {
                EditorUtility.DisplayDialog("Softform", Loc.T(glutes ? "dlg.noShapeMatchGlute" : "dlg.noShapeMatch"), Loc.T("dlg.ok"));
                return;
            }
            if (!EditorUtility.DisplayDialog(Loc.T("dlg.suggestedShapesTitle"), Loc.F("dlg.suggestedShapes", string.Join("\n", found)), Loc.T("dlg.use"), Loc.T("dlg.cancel"))) return;

            BreastPreview.Reset();
            Undo.RecordObject(r, "Assign Softform size blendshapes");
            r.sizeBlendshapes = found;
            EditorUtility.SetDirty(r);
            BreastLayout.ClearCache(r);
        }

        // ---- the "Size and fit" section

        /// <summary>
        /// What the size blendshapes do to the region: the suggest / re-detect buttons, the size curve the avatar drives (or the manual one) and
        /// sliders that apply the blendshapes to the body, so the size can be seen and the colliders checked at each size. The scene preview
        /// toggles and the collider status are in a foldout below.
        /// </summary>
        internal static void DrawSizeSection(SoftformRegion r)
        {
            bool glutes = r is SoftformGlutes;
            var mesh = r.targetMesh ? r.targetMesh.sharedMesh : null;
            bool manualCollider = r.colliderMode == ColliderMode.Manual;

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(Loc.T("fix.suggestShapes"))) SuggestSizeShapes(r);
                if (GUILayout.Button(Loc.T(manualCollider ? "pv.redetect" : "pv.measure"))) Redetect(r);
            }

            if (glutes && !mesh) EditorGUILayout.HelpBox(Loc.T("pv.gluteNeedMesh"), MessageType.Info);
            else DrawSizeBar(r, mesh);

            DrawShapeAdjust(r);

            if (BreastPreview.IsActive(r))
            {
                EditorGUILayout.HelpBox(Loc.T("pv.previewing"), MessageType.Warning);
                if (GUILayout.Button(Loc.T("pv.reset"))) BreastPreview.Reset();
            }

            if (!RegionInspector.Foldout("Preview", Loc.T("pv.title"), false)) return;
            CollisionInspector.PreviewToggles();
            DrawColliderStatus(r);
        }

        static void Redetect(SoftformRegion r)
        {
            BreastLayout.ClearCache(r);
            if (r is SoftformGlutes) GluteColliderBuilder.ClearAutoFits();
            SceneView.RepaintAll();
        }

        static void DrawSizeBar(SoftformRegion r, Mesh mesh)
        {
            var plan = CollisionVolumes.Plan(r);
            if (plan == null)
            {
                EditorGUILayout.HelpBox(Loc.T("pv.fixErrors"), MessageType.None);
                return;
            }
            var layout = BreastLayout.Compute(r, plan, BreastPreview.ParameterFor(r));
            var source = layout.source;
            bool glutes = r is SoftformGlutes;

            if (r is SoftformBreast b && b.sizeAffectsGravity && !source.Found && b.gravityMode != GravityMode.Off)
                EditorGUILayout.HelpBox(Loc.T("pv.noCurve"), MessageType.None);

            if (source.Found)
            {
                EditorGUILayout.LabelField(Loc.T("pv.size"), EditorStyles.boldLabel);
                string keys = string.Join(", ", source.keys.Select(k => N(k.parameter)));
                EditorGUILayout.HelpBox(Loc.F("pv.following", source.parameter, keys, N(source.defaultValue)), MessageType.Info);

                float current = BreastPreview.IsActive(r) ? layout.parameterValue : source.defaultValue;
                EditorGUI.BeginChangeCheck();
                float value = EditorGUILayout.Slider(source.parameter, current, source.Min, source.Max);
                if (EditorGUI.EndChangeCheck()) BreastPreview.Apply(r, SizeSource.Evaluate(source.keys, value), value);
            }
            else if (r.sizeBlendshapes.Count > 0)
            {
                EditorGUILayout.LabelField(Loc.T(glutes ? "pv.size" : "pv.sizeShapes"), EditorStyles.boldLabel);
                if (r.followBlendshapes || r.manualSizeSource)
                    EditorGUILayout.HelpBox(Loc.T(glutes ? "pv.gluteNoTree" : "pv.noTree"), MessageType.None);
                foreach (var shape in r.sizeBlendshapes)
                {
                    int index = !mesh || string.IsNullOrEmpty(shape) ? -1 : mesh.GetBlendShapeIndex(shape);
                    if (index < 0)
                    {
                        EditorGUILayout.LabelField(shape, Loc.T("pv.notFound"));
                        continue;
                    }
                    EditorGUI.BeginChangeCheck();
                    float value = EditorGUILayout.Slider(shape, r.targetMesh.GetBlendShapeWeight(index), 0f, 100f);
                    if (EditorGUI.EndChangeCheck()) BreastPreview.Apply(r, new Dictionary<string, float> { [shape] = value });
                }
            }
        }

        /// <summary>What the collider shape is built from: the manual values, or the AutoDetect measurement (experimental) and why it failed.</summary>
        static void DrawColliderStatus(SoftformRegion r)
        {
            var plan = CollisionVolumes.Plan(r);
            if (plan == null)
            {
                EditorGUILayout.HelpBox(Loc.T("pv.fixErrors"), MessageType.None);
                return;
            }
            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox(Loc.T("pv.noPlay"), MessageType.None);
                return;
            }
            if (r.colliderMode == ColliderMode.Manual)
            {
                EditorGUILayout.HelpBox(Loc.T("pv.manualInfo"), MessageType.Info);
                return;
            }
            if (!r.targetMesh)
            {
                EditorGUILayout.HelpBox(Loc.T("pv.needMesh"), MessageType.Info);
                return;
            }
            var layout = BreastLayout.Compute(r, plan, BreastPreview.ParameterFor(r));
            if (layout.status == FitStatus.Ok)
            {
                string sides = string.Join("   ", layout.Sides.Select(s => (s.left ? "L" : "R") + " r=" + s.fitRadius.ToString("0.000", CultureInfo.InvariantCulture) + " m (" + (s.fitRadius * 100f).ToString("F1", CultureInfo.InvariantCulture) + " cm)"));
                EditorGUILayout.HelpBox(Loc.F("pv.autoOk", sides), MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox(Loc.F("pv.fail", layout.status, layout.message), MessageType.Warning);
                if (layout.status != FitStatus.NoMesh) DrawReadWrite(r);
            }
        }

        /// <summary>Weight of each size blendshape at the lowest, neutral and highest value of the manual size parameter.</summary>
        internal static void DrawManualSize(SoftformRegion b)
        {
            if (!b.manualSizeSource) return;
            EditorGUILayout.LabelField(Loc.T("ms.title"), EditorStyles.boldLabel);
            if (string.IsNullOrWhiteSpace(b.sizeParameter) || b.sizeBlendshapes.Count == 0)
            {
                EditorGUILayout.HelpBox(Loc.T("ms.needParam"), MessageType.Info);
                return;
            }
            EditorGUILayout.HelpBox(Loc.F("ms.help", b.sizeParameter, N(b.sizeMin), N(b.sizeDefault), N(b.sizeMax)), MessageType.None);

            foreach (var shape in b.sizeBlendshapes)
            {
                if (string.IsNullOrEmpty(shape)) continue;
                var entry = b.manualSizeShapes.Find(m => m != null && m.shape == shape);
                var weights = entry != null ? new Vector3(entry.atMin, entry.atDefault, entry.atMax) : Vector3.zero;

                EditorGUI.BeginChangeCheck();
                weights = EditorGUILayout.Vector3Field(Loc.F("ms.row", shape), weights);
                if (!EditorGUI.EndChangeCheck()) continue;

                Undo.RecordObject(b, "Edit Softform manual size");
                if (entry == null)
                {
                    entry = new SoftformRegion.ManualSizeShape { shape = shape };
                    b.manualSizeShapes.Add(entry);
                }
                entry.atMin = weights.x;
                entry.atDefault = weights.y;
                entry.atMax = weights.z;
                EditorUtility.SetDirty(b);
                BreastLayout.ClearCache(b);
                SceneView.RepaintAll();
            }
        }

        /// <summary>
        /// What each size blendshape changes at weight 100, read-only: the adjustments are made by editing the collision values while the size bar
        /// shows that blendshape (see <see cref="ShapeState"/>), not here. Each one can be reset.
        /// </summary>
        internal static void DrawShapeAdjust(SoftformRegion b)
        {
            if (b.sizeBlendshapes.Count == 0) return;
            EditorGUILayout.LabelField(Loc.T("adj.title"), EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(Loc.T("adj.help"), MessageType.None);

            string reset = null;
            int shown = 0;
            foreach (var shape in b.sizeBlendshapes)
            {
                var adjust = b.shapeAdjustments.Find(a => a != null && a.shape == shape);
                if (adjust == null) continue;
                string text = ShapeState.Describe(adjust);
                if (text.Length == 0) continue;
                shown++;
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(new GUIContent(shape, text), new GUIContent(text), EditorStyles.miniLabel);
                    if (GUILayout.Button(Loc.T("adj.reset"), EditorStyles.miniButton, GUILayout.Width(64f))) reset = shape;
                }
            }
            if (shown == 0) EditorGUILayout.LabelField(Loc.T("adj.none"), EditorStyles.miniLabel);
            if (reset != null) ShapeState.Reset(b, reset);
        }

        internal static void DrawReadWrite(SoftformRegion b)
        {
            var path = AssetDatabase.GetAssetPath(b.targetMesh.sharedMesh);
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer) || importer.isReadable) return;
            if (!GUILayout.Button(Loc.T("pv.enableRW"))) return;
            if (!EditorUtility.DisplayDialog("Softform", Loc.F("dlg.readWrite", path), Loc.T("dlg.enable"), Loc.T("dlg.cancel"))) return;
            importer.isReadable = true;
            importer.SaveAndReimport();
            BreastLayout.ClearCache(b);
        }
    }
}
