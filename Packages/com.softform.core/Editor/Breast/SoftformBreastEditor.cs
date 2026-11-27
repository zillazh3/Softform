using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Softform.Core;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Softform
{
    [CustomEditor(typeof(SoftformBreast))]
    internal sealed class SoftformBreastEditor : RegionInspector
    {
        SoftformBreast B => (SoftformBreast)target;

        protected override InspectorLayout.Tab[] LayoutTabs => InspectorLayout.BreastTabs;
        protected override string IntroKey => "ui.intro";
        protected override bool IsVisible(string field) => InspectorLayout.IsVisible(B, field);
        protected override List<ValidationIssue> Validate() => BreastValidation.Validate(B);

        protected override InspectorPerf ComputePerf()
        {
            var plan = BreastPlan.Create(B, out string error);
            return plan == null || error != null ? default : new InspectorPerf(PerfCounter.Compute(plan));
        }

        protected override void RunFix(ValidationIssue issue) => issue.fix(B);

        protected override void BeforeGroup(InspectorLayout.Group group)
        {
            if (group.id == "preset") PresetLibraryGUI.Draw(B, PresetData.BuiltIns(), "Natural", "ui.naturalDefault", true);
        }

        protected override void AfterGroup(InspectorLayout.Group group)
        {
            if (group.id == "bones" && GUILayout.Button(Loc.T("ui.suggestBones"))) Suggest(B);
            else if (group.id == "shape") DrawPreview(B);
        }

        protected override void DrawField(SerializedProperty p, string name, GUIContent label)
        {
            switch (name)
            {
                case "gravityMode": EnumField(p, label, typeof(GravityMode)); break;
                case "colliderMode": EnumField(p, label, typeof(ColliderMode)); break;
                case "touchOthers":
                case "touchSelf": EnumField(p, label, typeof(TouchMode)); break;
                default: base.DrawField(p, name, label); break;
            }
        }

        // ---- bones and size shapes (also the targets of the validation fix buttons)

        internal static void Suggest(SoftformBreast b)
        {
            var avatar = b.GetComponentInParent<VRCAvatarDescriptor>(true);
            if (!avatar)
            {
                EditorUtility.DisplayDialog("Softform", Loc.T("dlg.noAvatar"), Loc.T("dlg.ok"));
                return;
            }
            BreastSuggest.Find(avatar.transform, out var left, out var right);
            if (!left && !right)
            {
                EditorUtility.DisplayDialog("Softform", Loc.T("dlg.noBoneMatch"), Loc.T("dlg.ok"));
                return;
            }

            string none = Loc.T("dlg.none");
            string msg = Loc.F("dlg.suggestedBones", left ? PathOf(left, avatar.transform) : none, right ? PathOf(right, avatar.transform) : none);
            if (!EditorUtility.DisplayDialog(Loc.T("dlg.suggestedBonesTitle"), msg, Loc.T("dlg.assign"), Loc.T("dlg.cancel"))) return;

            Undo.RecordObject(b, "Assign Softform breast bones");
            if (left) b.leftBase = left;
            if (right) b.rightBase = right;
            EditorUtility.SetDirty(b);
        }

        static string PathOf(Transform t, Transform root) => AnimationUtility.CalculateTransformPath(t, root);

        internal static void SuggestSizeShapes(SoftformBreast b)
        {
            var found = BreastSuggest.FindSizeShapes(b.targetMesh ? b.targetMesh.sharedMesh : null);
            if (found.Count == 0)
            {
                EditorUtility.DisplayDialog("Softform", Loc.T("dlg.noShapeMatch"), Loc.T("dlg.ok"));
                return;
            }
            if (!EditorUtility.DisplayDialog(Loc.T("dlg.suggestedShapesTitle"), Loc.F("dlg.suggestedShapes", string.Join("\n", found)), Loc.T("dlg.use"), Loc.T("dlg.cancel"))) return;

            BreastPreview.Reset();
            Undo.RecordObject(b, "Assign Softform size blendshapes");
            b.sizeBlendshapes = found;
            EditorUtility.SetDirty(b);
            BreastLayout.ClearCache(b);
        }

        // ---- scene preview and size controls

        static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        static void DrawPreview(SoftformBreast b)
        {
            const string FoldKey = "Softform.Preview.Fold";
            bool open = EditorGUILayout.Foldout(SessionState.GetBool(FoldKey, true), Loc.T("pv.title"), true);
            SessionState.SetBool(FoldKey, open);
            if (!open) return;

            EditorGUI.BeginChangeCheck();
            BreastPreview.ShowColliders = EditorGUILayout.ToggleLeft(Loc.T("pv.colliders"), BreastPreview.ShowColliders);
            BreastPreview.ShowTouch = EditorGUILayout.ToggleLeft(Loc.T("pv.touch"), BreastPreview.ShowTouch);
            BreastPreview.ShowPhysBone = EditorGUILayout.ToggleLeft(Loc.T("pv.physbone"), BreastPreview.ShowPhysBone);
            BreastPreview.ShowKeys = EditorGUILayout.ToggleLeft(Loc.T("pv.keys"), BreastPreview.ShowKeys);
            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();

            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox(Loc.T("pv.noPlay"), MessageType.None);
                return;
            }
            var plan = BreastPlan.Create(b, out string error);
            if (plan == null || error != null)
            {
                EditorGUILayout.HelpBox(Loc.T("pv.fixErrors"), MessageType.None);
                return;
            }
            bool manual = b.colliderMode == ColliderMode.Manual;
            if (!manual && !b.targetMesh)
            {
                EditorGUILayout.HelpBox(Loc.T("pv.needMesh"), MessageType.Info);
                return;
            }

            var layout = BreastLayout.Compute(b, plan, BreastPreview.ParameterFor(b));
            if (manual)
            {
                EditorGUILayout.HelpBox(Loc.T("pv.manualInfo"), MessageType.Info);
            }
            else if (layout.status == FitStatus.Ok)
            {
                string sides = string.Join("   ", layout.Sides.Select(s => $"{(s.left ? "L" : "R")} r={s.fitRadius * 100f:F1} cm"));
                EditorGUILayout.HelpBox(Loc.F("pv.autoOk", sides), MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox(Loc.F("pv.fail", layout.status, layout.message), MessageType.Warning);
                if (layout.status != FitStatus.NoMesh) DrawReadWrite(b);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(Loc.T(manual ? "pv.redetect" : "pv.measure"))) { BreastLayout.ClearCache(b); SceneView.RepaintAll(); }
                if (GUILayout.Button(Loc.T("fix.suggestShapes"))) SuggestSizeShapes(b);
            }

            DrawSizePreview(b, layout);
        }

        static void DrawSizePreview(SoftformBreast b, BreastLayout layout)
        {
            var mesh = b.targetMesh ? b.targetMesh.sharedMesh : null;
            var source = layout.source;
            if (b.sizeAffectsGravity && !source.Found && b.gravityMode != GravityMode.Off)
                EditorGUILayout.HelpBox(Loc.T("pv.noCurve"), MessageType.None);
            if (source.Found)
            {
                EditorGUILayout.LabelField(Loc.T("pv.size"), EditorStyles.boldLabel);
                string keys = string.Join(", ", source.keys.Select(k => k.parameter.ToString("0.##", CultureInfo.InvariantCulture)));
                EditorGUILayout.HelpBox(Loc.F("pv.following", source.parameter, keys, N(source.defaultValue)), MessageType.Info);

                float current = BreastPreview.IsActive(b) ? layout.parameterValue : source.defaultValue;
                EditorGUI.BeginChangeCheck();
                float value = EditorGUILayout.Slider(source.parameter, current, source.Min, source.Max);
                if (EditorGUI.EndChangeCheck()) BreastPreview.Apply(b, SizeSource.Evaluate(source.keys, value), value);
            }
            else if (b.sizeBlendshapes.Count > 0)
            {
                EditorGUILayout.LabelField(Loc.T("pv.sizeShapes"), EditorStyles.boldLabel);
                if (b.followBlendshapes)
                    EditorGUILayout.HelpBox(Loc.T("pv.noTree"), MessageType.None);
                foreach (var shape in b.sizeBlendshapes)
                {
                    int index = mesh ? mesh.GetBlendShapeIndex(shape) : -1;
                    if (index < 0)
                    {
                        EditorGUILayout.LabelField(shape, Loc.T("pv.notFound"));
                        continue;
                    }
                    EditorGUI.BeginChangeCheck();
                    float value = EditorGUILayout.Slider(shape, b.targetMesh.GetBlendShapeWeight(index), 0f, 100f);
                    if (EditorGUI.EndChangeCheck()) BreastPreview.Apply(b, new Dictionary<string, float> { [shape] = value });
                }
            }

            DrawManualSize(b);
            DrawShapeAdjust(b);

            if (BreastPreview.IsActive(b))
            {
                EditorGUILayout.HelpBox(Loc.T("pv.previewing"), MessageType.Warning);
                if (GUILayout.Button(Loc.T("pv.reset"))) BreastPreview.Reset();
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

        /// <summary>Offset and size of the colliders at weight 100 of each size blendshape; applied in proportion to its weight.</summary>
        internal static void DrawShapeAdjust(SoftformRegion b)
        {
            if (b.sizeBlendshapes.Count == 0) return;
            EditorGUILayout.LabelField(Loc.T("adj.title"), EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(Loc.T(b is SoftformGlutes ? "adj.gluteHelp" : "adj.help"), MessageType.None);

            foreach (var shape in b.sizeBlendshapes)
            {
                if (string.IsNullOrEmpty(shape)) continue;
                var adjust = b.shapeAdjustments.Find(a => a != null && a.shape == shape);
                var offset = adjust != null ? adjust.offset : Vector3.zero;
                float scale = adjust != null ? adjust.sizeScale : 1f;

                EditorGUI.BeginChangeCheck();
                offset = EditorGUILayout.Vector3Field(Loc.F("adj.offset", shape), offset);
                scale = EditorGUILayout.Slider(Loc.F("adj.size", shape), scale, 0.25f, 4f);
                if (!EditorGUI.EndChangeCheck()) continue;

                Undo.RecordObject(b, "Adjust Softform size blendshape");
                if (adjust == null)
                {
                    adjust = new SoftformRegion.ShapeAdjust { shape = shape };
                    b.shapeAdjustments.Add(adjust);
                }
                adjust.offset = offset;
                adjust.sizeScale = scale;
                EditorUtility.SetDirty(b);
                SceneView.RepaintAll();
            }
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
