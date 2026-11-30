using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Softform
{
    /// <summary>
    /// Editor-only preview state: which shapes the scene gizmos draw, and the size blendshape weights applied to the body while a
    /// preview is active. The preview never outlives the editing session: the original weights are put back on Reset, when the
    /// selection moves away, before Play Mode, before a scene save, before a domain reload and on quit.
    /// </summary>
    [InitializeOnLoad]
    internal static class BreastPreview
    {
        const string KeyColliders = "Softform.Preview.Colliders";
        const string KeyTouch = "Softform.Preview.Touch";
        const string KeyPhysBone = "Softform.Preview.PhysBone";

        static SoftformRegion active;                       // component whose body weights are overridden (breast or glutes)
        static readonly Dictionary<string, float> Originals = new Dictionary<string, float>(); // shape name -> weight before the preview
        static float parameter = float.NaN;                 // size parameter value while previewing

        static BreastPreview()
        {
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.ExitingEditMode) Reset(); };
            AssemblyReloadEvents.beforeAssemblyReload += Reset;
            EditorSceneManager.sceneSaving += (scene, path) => Reset();
            EditorApplication.quitting += Reset;
            Selection.selectionChanged += () =>
            {
                if (active && !System.Array.Exists(Selection.gameObjects, g => g == active.gameObject)) Reset();
            };
        }

        internal static bool ShowColliders
        {
            get => SessionState.GetBool(KeyColliders, true);
            set => SessionState.SetBool(KeyColliders, value);
        }

        internal static bool ShowTouch
        {
            get => SessionState.GetBool(KeyTouch, true);
            set => SessionState.SetBool(KeyTouch, value);
        }

        internal static bool ShowPhysBone
        {
            get => SessionState.GetBool(KeyPhysBone, true);
            set => SessionState.SetBool(KeyPhysBone, value);
        }

        internal static bool ShowKeys
        {
            get => SessionState.GetBool("Softform.Preview.Keys", false);
            set => SessionState.SetBool("Softform.Preview.Keys", value);
        }

        /// <summary>Draw only the selected volume (both modules).</summary>
        internal static bool SelectedOnly
        {
            get => SessionState.GetBool("Softform.Preview.SelectedOnly", false);
            set => SessionState.SetBool("Softform.Preview.SelectedOnly", value);
        }

        /// <summary>Draw every volume through the mesh at full strength, instead of the dim occluded style (both modules).</summary>
        internal static bool XRay
        {
            get => SessionState.GetBool("Softform.Preview.XRay", false);
            set => SessionState.SetBool("Softform.Preview.XRay", value);
        }

        internal static bool IsActive(SoftformRegion b) => active == b;

        /// <summary>Size parameter value of the active preview for this component, NaN when it is not previewing.</summary>
        internal static float ParameterFor(SoftformRegion b) => active == b ? parameter : float.NaN;

        /// <summary>Applies the blendshape weights to the body. The first call remembers the weights to restore.</summary>
        internal static void Apply(SoftformRegion b, IDictionary<string, float> weights, float parameterValue = float.NaN)
        {
            var smr = b.targetMesh;
            if (!smr || !smr.sharedMesh) return;
            if (active && active != b) Reset();
            active = b;
            parameter = parameterValue;

            foreach (var kv in weights)
            {
                int index = smr.sharedMesh.GetBlendShapeIndex(kv.Key);
                if (index < 0) continue;
                if (!Originals.ContainsKey(kv.Key)) Originals[kv.Key] = smr.GetBlendShapeWeight(index);
                smr.SetBlendShapeWeight(index, kv.Value);
            }
            SceneView.RepaintAll();
        }

        /// <summary>Puts the original weights back and ends the preview.</summary>
        internal static void Reset()
        {
            if (active && active.targetMesh && active.targetMesh.sharedMesh)
            {
                var smr = active.targetMesh;
                foreach (var kv in Originals)
                {
                    int index = smr.sharedMesh.GetBlendShapeIndex(kv.Key);
                    if (index >= 0) smr.SetBlendShapeWeight(index, kv.Value);
                }
            }
            Originals.Clear();
            active = null;
            parameter = float.NaN;
            SceneView.RepaintAll();
        }
    }
}
