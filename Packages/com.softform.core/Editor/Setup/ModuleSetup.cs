using System.Collections.Generic;
using Softform.Core;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Softform
{
    /// <summary>What the setup window proposes for one module on an avatar: base bones, body mesh and size blendshapes.</summary>
    public sealed class SetupProposal
    {
        public Transform left, right;
        public SkinnedMeshRenderer mesh;
        public List<string> sizeShapes = new List<string>();

        /// <summary>Both bones set, different, and inside the avatar: the least a component needs to be added.</summary>
        public bool IsComplete(Transform avatarRoot) =>
            left && right && left != right && left.IsChildOf(avatarRoot) && right.IsChildOf(avatarRoot);
    }

    /// <summary>The logic behind Tools > Softform > Setup: propose from names, then add or update the component in one undo step.</summary>
    public static class ModuleSetup
    {
        public const string HolderName = "Softform";

        /// <summary>Bones, mesh and size shapes found by name under the avatar root. Only proposes; nothing is changed.</summary>
        public static SetupProposal Propose(Transform avatarRoot, bool glutes)
        {
            var p = new SetupProposal();
            if (glutes)
            {
                BreastSuggest.FindGlutes(avatarRoot, out p.left, out p.right);
                p.mesh = BreastSuggest.FindGluteBodyMesh(avatarRoot, p.left, p.right);
                if (p.mesh) p.sizeShapes = BreastSuggest.FindGluteSizeShapes(p.mesh.sharedMesh);
            }
            else
            {
                BreastSuggest.Find(avatarRoot, out p.left, out p.right);
                p.mesh = BreastSuggest.FindBodyMesh(avatarRoot, p.left, p.right);
                if (p.mesh) p.sizeShapes = BreastSuggest.FindSizeShapes(p.mesh.sharedMesh);
            }
            return p;
        }

        /// <summary>The values an existing component already has, so the window shows them instead of a fresh guess.</summary>
        public static SetupProposal FromExisting(SoftformRegion region) => new SetupProposal
        {
            left = region.leftBase,
            right = region.rightBase,
            mesh = region.targetMesh,
            sizeShapes = new List<string>(region.sizeBlendshapes),
        };

        /// <summary>
        /// Adds the module component to the avatar (on the shared "Softform" object when the other module is already there) or, when it exists,
        /// fills in the proposal. Only values that are set are written, and the size blendshapes only when some were found. One undo step.
        /// </summary>
        public static T Apply<T>(VRCAvatarDescriptor avatar, SetupProposal p) where T : SoftformRegion
        {
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Softform setup");

            var component = avatar.GetComponentInChildren<T>(true);
            if (!component)
            {
                var other = avatar.GetComponentInChildren<SoftformRegion>(true);
                var holder = other ? other.gameObject : null;
                if (!holder)
                {
                    holder = new GameObject(HolderName);
                    Undo.RegisterCreatedObjectUndo(holder, "Add Softform");
                    GameObjectUtility.SetParentAndAlign(holder, avatar.gameObject);
                }
                component = Undo.AddComponent<T>(holder);
            }
            else Undo.RecordObject(component, "Update Softform setup");

            if (p.left) component.leftBase = p.left;
            if (p.right) component.rightBase = p.right;
            if (p.mesh) component.targetMesh = p.mesh;
            if (p.sizeShapes != null && p.sizeShapes.Count > 0) component.sizeBlendshapes = new List<string>(p.sizeShapes);

            EditorUtility.SetDirty(component);
            BreastLayout.ClearCache(component);
            Undo.CollapseUndoOperations(group);
            return component;
        }
    }
}
