using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Softform.Core;
using UnityEditor;
using UnityEngine;

namespace Softform
{
    /// <summary>Inspector of the glutes module: the same tabs, status and problem list as the breast one (<see cref="RegionInspector"/>).</summary>
    [CustomEditor(typeof(SoftformGlutes))]
    internal sealed class SoftformGlutesEditor : RegionInspector
    {
        SoftformGlutes G => (SoftformGlutes)target;

        protected override InspectorLayout.Tab[] LayoutTabs => InspectorLayout.GluteTabs;
        protected override string IntroKey => "ui.introGlutes";
        protected override bool IsVisible(string field) => InspectorLayout.IsVisible(G, field);
        protected override List<ValidationIssue> Validate() => BreastValidation.ValidateGlutes(G);
        protected override InspectorPerf ComputePerf() => new InspectorPerf(PerfCounter.Compute(G));

        protected override void BeforeGroup(InspectorLayout.Group group)
        {
            if (group.id == "preset") PresetLibraryGUI.Draw(G, PresetData.GluteBuiltIns(), "Glute Natural", "ui.gluteNaturalDefault", false);
        }

        protected override void AfterGroup(InspectorLayout.Group group)
        {
            if (group.id == "shape") DrawSize(G);
        }

        protected override void DrawField(SerializedProperty p, string name, GUIContent label)
        {
            switch (name)
            {
                case "colliderMode": EnumField(p, label, typeof(ColliderMode)); break;
                case "slapSound": EnumField(p, label, typeof(SlapSound)); break;
                case "touchOthers":
                case "touchSelf": EnumField(p, label, typeof(TouchMode)); break;
                default: base.DrawField(p, name, label); break;
            }
        }

        static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>
        /// What the size blendshapes do to the glutes: the suggest / re-detect buttons, the size curve the avatar drives (or the manual one) and
        /// sliders that apply the blendshapes to the body, so the glute size can be seen and the thigh capsule gizmo checked at each size.
        /// </summary>
        static void DrawSize(SoftformGlutes g)
        {
            // what the scene gizmos draw (shared with the breast preview)
            EditorGUI.BeginChangeCheck();
            BreastPreview.ShowColliders = EditorGUILayout.ToggleLeft(Loc.T("pv.gluteColliders"), BreastPreview.ShowColliders);
            BreastPreview.ShowTouch = EditorGUILayout.ToggleLeft(Loc.T("pv.touch"), BreastPreview.ShowTouch);
            BreastPreview.ShowPhysBone = EditorGUILayout.ToggleLeft(Loc.T("pv.physbone"), BreastPreview.ShowPhysBone);
            BreastPreview.ShowKeys = EditorGUILayout.ToggleLeft(Loc.T("pv.keys"), BreastPreview.ShowKeys);
            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();

            DrawColliderStatus(g);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(Loc.T("pv.redetect"))) { GluteLayout.ClearCache(g); GluteColliderBuilder.ClearAutoFits(); SceneView.RepaintAll(); }
                if (GUILayout.Button(Loc.T("fix.suggestShapes"))) SuggestSizeShapes(g);
            }
            if (!g.targetMesh || !g.targetMesh.sharedMesh)
            {
                EditorGUILayout.HelpBox(Loc.T("pv.gluteNeedMesh"), MessageType.Info);
                return;
            }
            if (g.sizeBlendshapes.Count == 0) return;

            var mesh = g.targetMesh.sharedMesh;
            var source = GluteLayout.Get(g)?.layout.source ?? new SizeSource(); // cached: this runs on every repaint
            EditorGUILayout.LabelField(Loc.T("pv.size"), EditorStyles.boldLabel);
            if (source.Found)
            {
                string keys = string.Join(", ", source.keys.Select(k => N(k.parameter)));
                EditorGUILayout.HelpBox(Loc.F("pv.following", source.parameter, keys, N(source.defaultValue)), MessageType.Info);

                float current = BreastPreview.IsActive(g) ? BreastPreview.ParameterFor(g) : source.defaultValue;
                EditorGUI.BeginChangeCheck();
                float value = EditorGUILayout.Slider(source.parameter, current, source.Min, source.Max);
                if (EditorGUI.EndChangeCheck()) BreastPreview.Apply(g, SizeSource.Evaluate(source.keys, value), value);
            }
            else
            {
                if (g.followBlendshapes || g.manualSizeSource)
                    EditorGUILayout.HelpBox(Loc.T("pv.gluteNoTree"), MessageType.None);
                foreach (var shape in g.sizeBlendshapes)
                {
                    int index = string.IsNullOrEmpty(shape) ? -1 : mesh.GetBlendShapeIndex(shape);
                    if (index < 0)
                    {
                        EditorGUILayout.LabelField(shape, Loc.T("pv.notFound"));
                        continue;
                    }
                    EditorGUI.BeginChangeCheck();
                    float value = EditorGUILayout.Slider(shape, g.targetMesh.GetBlendShapeWeight(index), 0f, 100f);
                    if (EditorGUI.EndChangeCheck()) BreastPreview.Apply(g, new Dictionary<string, float> { [shape] = value });
                }
            }

            SoftformBreastEditor.DrawManualSize(g);
            SoftformBreastEditor.DrawShapeAdjust(g);

            if (BreastPreview.IsActive(g))
            {
                EditorGUILayout.HelpBox(Loc.T("pv.previewing"), MessageType.Warning);
                if (GUILayout.Button(Loc.T("pv.reset"))) BreastPreview.Reset();
            }
        }

        /// <summary>What the collider shape is built from: the manual values, or the AutoDetect measurement (experimental) and why it failed.</summary>
        static void DrawColliderStatus(SoftformGlutes g)
        {
            var plan = BreastPlan.CreateGlutes(g, out string error);
            if (plan == null || error != null)
            {
                EditorGUILayout.HelpBox(Loc.T("pv.fixErrors"), MessageType.None);
                return;
            }
            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox(Loc.T("pv.noPlay"), MessageType.None);
                return;
            }
            if (g.colliderMode == ColliderMode.Manual)
            {
                EditorGUILayout.HelpBox(Loc.T("pv.manualInfo"), MessageType.Info);
                return;
            }
            if (!g.targetMesh)
            {
                EditorGUILayout.HelpBox(Loc.T("pv.needMesh"), MessageType.Info);
                return;
            }
            var layout = BreastLayout.Compute(g, plan, BreastPreview.ParameterFor(g));
            if (layout.status == FitStatus.Ok)
            {
                string sides = string.Join("   ", layout.Sides.Select(s => (s.left ? "L" : "R") + " r=" + (s.fitRadius * 100f).ToString("F1", CultureInfo.InvariantCulture) + " cm"));
                EditorGUILayout.HelpBox(Loc.F("pv.autoOk", sides), MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox(Loc.F("pv.fail", layout.status, layout.message), MessageType.Warning);
                if (layout.status != FitStatus.NoMesh) SoftformBreastEditor.DrawReadWrite(g);
            }
        }

        static void SuggestSizeShapes(SoftformGlutes g)
        {
            var found = BreastSuggest.FindGluteSizeShapes(g.targetMesh ? g.targetMesh.sharedMesh : null);
            if (found.Count == 0)
            {
                EditorUtility.DisplayDialog("Softform", Loc.T("dlg.noShapeMatch"), Loc.T("dlg.ok"));
                return;
            }
            string list = string.Join(System.Environment.NewLine, found);
            if (!EditorUtility.DisplayDialog(Loc.T("dlg.suggestedShapesTitle"), Loc.F("dlg.suggestedShapes", list), Loc.T("dlg.use"), Loc.T("dlg.cancel"))) return;

            BreastPreview.Reset();
            Undo.RecordObject(g, "Assign Softform size blendshapes");
            g.sizeBlendshapes = found;
            EditorUtility.SetDirty(g);
            GluteLayout.ClearCache(g);
        }
    }
}
