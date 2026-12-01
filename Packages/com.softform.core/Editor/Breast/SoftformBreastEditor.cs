using System.Collections.Generic;
using Softform.Core;
using UnityEditor;

namespace Softform
{
    /// <summary>Inspector of the breast module. Everything it draws is in <see cref="RegionInspector"/> and <see cref="RegionTools"/>; this is what only breasts have.</summary>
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
            return plan == null || error != null ? default : new InspectorPerf(PerfCounter.Compute(plan), plan.handColliders.Count + plan.customColliders.Count);
        }

        protected override void DrawPresetLibrary() => PresetLibraryGUI.Draw(B);
    }
}
