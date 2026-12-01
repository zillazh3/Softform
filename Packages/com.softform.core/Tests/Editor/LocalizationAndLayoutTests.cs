using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Softform.Tests
{
    /// <summary>The text table and the inspector section layout: both are hand-maintained, so these keep them in step with the code.</summary>
    public class LocalizationAndLayoutTests
    {
        static readonly Regex Placeholder = new Regex(@"\{(\d+)");

        static HashSet<string> Placeholders(string text) =>
            new HashSet<string>(Placeholder.Matches(text ?? "").Cast<Match>().Select(m => m.Groups[1].Value));

        [Test]
        public void EveryTextHasSpanishAndEveryNonTooltipHasEnglish()
        {
            foreach (var kv in Strings.Table)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(kv.Value.es), $"{kv.Key} has no Spanish text");
                // a tooltip's English text may be missing: the field's [Tooltip] attribute is the English source
                if (!kv.Key.StartsWith("t."))
                    Assert.IsFalse(string.IsNullOrWhiteSpace(kv.Value.en), $"{kv.Key} has no English text");
            }
        }

        [Test]
        public void PlaceholdersMatchBetweenLanguages()
        {
            foreach (var kv in Strings.Table.Where(e => e.Value.en != null))
                CollectionAssert.AreEquivalent(Placeholders(kv.Value.en), Placeholders(kv.Value.es), $"{kv.Key}: {{n}} placeholders differ");
        }

        [Test]
        public void EverySectionFieldHasLabelAndSpanishTooltip()
        {
            foreach (var field in InspectorLayout.AllFields().Concat(InspectorLayout.AllGluteFields()))
            {
                Assert.IsTrue(Strings.Table.ContainsKey("f." + field), $"missing label f.{field}");
                Assert.IsTrue(Strings.Table.ContainsKey("t." + field), $"missing tooltip t.{field}");
            }
        }

        [Test]
        public void EveryTabAndGroupHasATitle_AndTheInfoTabExists()
        {
            Assert.IsTrue(Strings.Table.ContainsKey("tab.info"));
            Assert.IsTrue(Strings.Table.ContainsKey("ui.advanced"));
            foreach (var tab in InspectorLayout.BreastTabs.Concat(InspectorLayout.GluteTabs))
            {
                Assert.IsTrue(Strings.Table.ContainsKey(tab.titleKey), $"missing tab title {tab.titleKey}");
                Assert.IsNotEmpty(tab.groups, $"tab {tab.id} has no groups");
                foreach (var group in tab.groups)
                {
                    Assert.IsTrue(Strings.Table.ContainsKey(group.titleKey), $"missing group title {group.titleKey}");
                    Assert.IsNotEmpty(group.fields, $"group {group.id} has no fields");
                }
            }
        }

        [Test]
        public void EveryPresetFieldHasALabelAndTheNumericOnesATooltip()
        {
            foreach (var f in typeof(PresetData).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                Assert.IsTrue(Strings.Table.ContainsKey("f." + f.Name), $"missing label f.{f.Name}");
                if (f.FieldType == typeof(float))
                    Assert.IsTrue(Strings.Table.ContainsKey("t." + f.Name), $"missing tooltip t.{f.Name}");
            }
        }

        [Test]
        public void EveryEnumValueHasLocalizedText()
        {
            foreach (var type in new[] { typeof(GravityMode), typeof(ColliderMode), typeof(TouchMode) })
                foreach (var name in System.Enum.GetNames(type))
                    Assert.IsTrue(Strings.Table.ContainsKey($"e.{type.Name}.{name}"), $"missing e.{type.Name}.{name}");
        }

        [Test]
        public void EveryKeyUsedByValidationExists()
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(BreastValidation).Assembly);
            Assert.IsNotNull(info, "the package could not be located");
            string source = File.ReadAllText(Path.Combine(info.resolvedPath, "Editor", "Breast", "BreastValidation.cs"));
            var keys = Regex.Matches(source, "\"((?:v|fix)\\.[A-Za-z]+)\"").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
            Assert.Greater(keys.Count, 10, "the scan found no keys: did the source move?");
            foreach (var key in keys)
                Assert.IsTrue(Strings.Table.ContainsKey(key), $"BreastValidation uses {key}, which is not in the table");
        }

        [Test]
        public void EnglishTextFillsItsArguments()
        {
            StringAssert.Contains("same parent", Loc.English("v.parent"));
            StringAssert.Contains("'Foo'", Loc.English("v.outside", "Foo"));
            StringAssert.Contains("6 bits", Loc.English("v.bits", 6, 5));
        }

        [Test]
        public void EveryVisibleFieldIsInExactlyOneGroup_Breast()
        {
            AssertLayoutMatchesVisibleFields<SoftformBreast>(InspectorLayout.AllFields().ToList());
        }

        [Test]
        public void EveryVisibleFieldIsInExactlyOneGroup_Glutes()
        {
            AssertLayoutMatchesVisibleFields<SoftformGlutes>(InspectorLayout.AllGluteFields().ToList());
        }

        static void AssertLayoutMatchesVisibleFields<T>(List<string> listed) where T : Component
        {
            var go = new GameObject("LayoutTest");
            try
            {
                var so = new SerializedObject(go.AddComponent<T>());
                var visible = new List<string>();
                var it = so.GetIterator();
                for (bool enter = true; it.NextVisible(enter); enter = false)
                    if (it.name != "m_Script") visible.Add(it.name);

                CollectionAssert.AllItemsAreUnique(listed, "a field is listed in two groups");
                CollectionAssert.AreEquivalent(visible, listed, "the inspector groups and the component's visible fields differ");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void DependentFieldsFollowTheirSettings()
        {
            var go = new GameObject("VisibilityTest");
            try
            {
                var b = go.AddComponent<SoftformBreast>();
                b.mirrorLR = true;
                Assert.IsFalse(InspectorLayout.IsVisible(b, "presetRight"));
                Assert.IsTrue(InspectorLayout.IsVisible(b, "asymmetry"));
                b.mirrorLR = false;
                Assert.IsTrue(InspectorLayout.IsVisible(b, "presetRight"));
                Assert.IsFalse(InspectorLayout.IsVisible(b, "asymmetry"));

                b.gravityMode = GravityMode.Off;
                Assert.IsFalse(InspectorLayout.IsVisible(b, "stretchAmount"));
                Assert.IsFalse(InspectorLayout.IsVisible(b, "splayAngle"));
                b.gravityMode = GravityMode.UprightOnly;
                Assert.IsTrue(InspectorLayout.IsVisible(b, "squashAmount"));
                Assert.IsFalse(InspectorLayout.IsVisible(b, "splayAngle"));
                b.gravityMode = GravityMode.Plumb;
                b.splayAngle = 0f;
                Assert.IsTrue(InspectorLayout.IsVisible(b, "splayAngle"));
                Assert.IsFalse(InspectorLayout.IsVisible(b, "splayOffset"));
                b.gravityMode = GravityMode.Angle; // posture without contacts: splay and side receivers stay
                b.splayAngle = 20f;
                Assert.IsTrue(InspectorLayout.IsVisible(b, "splayAngle"));
                Assert.IsTrue(InspectorLayout.IsVisible(b, "sideReceivers"));
                // Contact size still scales the touch receivers, so it shows while a touch audience is on (the default)
                Assert.IsTrue(InspectorLayout.IsVisible(b, "contactScale"));
                Assert.IsTrue(InspectorLayout.IsVisible(b, "touchRadius"));
                Assert.IsFalse(InspectorLayout.IsVisible(b, "hitRadius"), "the slap volume needs Impact");
                b.touchImpact = true;
                Assert.IsTrue(InspectorLayout.IsVisible(b, "hitRadius"));
                b.touchImpact = false;
                b.touchOthers = TouchMode.Off;
                b.touchSelf = TouchMode.Off;
                Assert.IsFalse(InspectorLayout.IsVisible(b, "contactScale"), "nothing to scale: no touch receivers and no Plumb sensors");
                Assert.IsFalse(InspectorLayout.IsVisible(b, "touchRadius"));
                b.gravityMode = GravityMode.Plumb;
                b.splayAngle = 0f;

                b.touchOthers = TouchMode.Off;
                b.touchSelf = TouchMode.Off;
                b.touchMutual = false;
                Assert.IsFalse(InspectorLayout.IsVisible(b, "touchMutual"));
                b.touchMutual = true; // stays reachable so it can be turned off
                Assert.IsTrue(InspectorLayout.IsVisible(b, "touchMutual"));

                b.colliderMode = ColliderMode.AutoDetect;
                Assert.IsFalse(InspectorLayout.IsVisible(b, "manualRadius"));
                b.manualSizeSource = false;
                Assert.IsFalse(InspectorLayout.IsVisible(b, "sizeParameter"));
                b.manualSizeSource = true;
                Assert.IsTrue(InspectorLayout.IsVisible(b, "sizeParameter"));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ValidationFixesAreOfferedAndWork()
        {
            var go = new GameObject("FixTest");
            try
            {
                var b = go.AddComponent<SoftformBreast>();
                b.manualSizeSource = true;
                b.sizeParameter = "";
                // a base bone is needed to get past the early "no base bone" return
                var bone = new GameObject("Breast_L").transform;
                bone.SetParent(go.transform, false);
                b.leftBase = bone;

                var issue = BreastValidation.Validate(b).Find(i => i.key == "v.sizeParamEmpty");
                Assert.IsNotNull(issue.fix, "the empty-parameter warning comes with a fix");
                issue.fix(b);
                Assert.IsFalse(b.manualSizeSource);
                Assert.IsFalse(BreastValidation.Validate(b).Exists(i => i.key == "v.sizeParamEmpty"));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void GravBlendshapesAreOptional_ReportedOnlyWhenTurnedOnAndMissing()
        {
            var go = new GameObject("GravShapeTest");
            try
            {
                var b = go.AddComponent<SoftformBreast>();
                var bone = new GameObject("Breast_L").transform;
                bone.SetParent(go.transform, false);
                b.leftBase = bone;
                var mesh = go.AddComponent<SkinnedMeshRenderer>();
                mesh.sharedMesh = new Mesh(); // no blendshapes at all
                b.targetMesh = mesh;

                Assert.IsFalse(b.driveStretchShape || b.driveSquashShape || b.driveSpreadShape, "the Grav_ shapes are off by default");
                Assert.IsFalse(BreastValidation.Validate(b).Exists(i => i.key == "v.noShape"), "a mesh without Grav_ shapes is fine by default");

                b.driveSquashShape = true;
                var issue = BreastValidation.Validate(b).Find(i => i.key == "v.noShape");
                Assert.IsNotNull(issue.fix, "a missing shape that was turned on comes with a fix");
                issue.fix(b);
                Assert.IsFalse(b.driveSquashShape);
                Assert.IsFalse(BreastValidation.Validate(b).Exists(i => i.key == "v.noShape"));
            }
            finally
            {
                if (go.GetComponent<SkinnedMeshRenderer>()) Object.DestroyImmediate(go.GetComponent<SkinnedMeshRenderer>().sharedMesh);
                Object.DestroyImmediate(go);
            }
        }
    }
}
