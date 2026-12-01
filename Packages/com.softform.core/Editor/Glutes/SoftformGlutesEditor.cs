using System.Collections.Generic;
using Softform.Core;
using UnityEditor;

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

        protected override InspectorPerf ComputePerf()
        {
            var plan = BreastPlan.CreateGlutes(G, out string error);
            return plan == null || error != null ? default : new InspectorPerf(PerfCounter.Compute(G), plan.handColliders.Count + plan.customColliders.Count);
        }

        protected override void DrawPresetLibrary() => PresetLibraryGUI.Draw(G);
    }
}
