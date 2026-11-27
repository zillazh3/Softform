using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDKBase;

namespace Softform
{
    /// <summary>
    /// What every body region module shares (breasts, glutes; later thighs and belly): the two bone chains, the PhysBone preset and the
    /// menu entry. Editor-only: the NDMF pass reads it and removes it from the built avatar. Field names are part of the serialized
    /// data of existing components, so they must not change when a field moves here.
    /// </summary>
    public abstract class SoftformRegion : MonoBehaviour, IEditorOnly
    {
        public const int MaxChainBones = 3;

        public Transform leftBase;
        public Transform rightBase;
        [Tooltip("Optional. Empty = follow the first child, up to 3 bones.")]
        public Transform leftEnd;
        [Tooltip("Optional. Empty = follow the first child, up to 3 bones.")]
        public Transform rightEnd;

        [Tooltip("On: the right side uses the left side's values (preset, and on the glutes also the thigh capsule and the touch receiver, mirrored). Off: per-side values.")]
        public bool mirrorLR = true;

        [Header("Preset")]
        [Tooltip("PhysBone feel built into the avatar. Pick a ready-made or saved preset in the Preset section below, or edit the values by hand. Only this one preset is built (no radial switching, which keeps the PhysBone count low).")]
        public PresetData preset = PresetData.Natural();
        [Tooltip("Right side values. Used only when Mirror L/R is off.")]
        public PresetData presetRight = PresetData.Natural();
        [Tooltip("With Mirror L/R on, the right side's Pull and Momentum differ by about this fraction (0.04 = 3-5 %), so the sides do not move perfectly mirrored. The same on every build and every client. 0 = identical sides. Ignored when Mirror L/R is off.")]
        [Range(0f, 0.1f)] public float asymmetry = 0.04f;

        public string menuName = "Breasts";

        [Tooltip("Write Defaults of the generated FX state. On (default) is the common avatar setup; turn Off when the rest of your FX layers use Write Defaults Off. The result looks the same either way.")]
        public bool writeDefaults = true;

        [Header("Size and mesh")]
        [Tooltip("The body mesh. Used to follow the size blendshapes, and by the optional effect blendshapes.")]
        public SkinnedMeshRenderer targetMesh;
        [Tooltip("Blendshapes of the target mesh that change the size of this region (for example Breast +, Glute +). The colliders and contacts are measured from the mesh with them applied. Use Suggest to fill the list.")]
        public List<string> sizeBlendshapes = new List<string>();
        [Tooltip("On: follow the avatar's own size control (a blend tree on an animator parameter that drives the size blendshapes), so the colliders and contacts grow and shrink with the body. Off: measure once at the mesh's current blendshape weights. VRCFury-built toggles are not parsed.")]
        public bool followBlendshapes = true;
        [Tooltip("Use the parameter and weights below instead of detecting the avatar's size curve. For avatars whose size is driven by VRCFury toggles or by something that is not a single 1D blend tree. The avatar must still drive the parameter at runtime.")]
        public bool manualSizeSource = false;
        [Tooltip("Manual size source: the animator parameter that changes the size of this region (for example BoobaSize).")]
        public string sizeParameter = "";
        [Tooltip("Manual size source: the parameter's lowest, neutral (the value the avatar loads with) and highest value.")]
        public float sizeMin = 0f, sizeDefault = 0.5f, sizeMax = 1f;
        // Edited in the inspector's manual size section: weight of each size blendshape at the three parameter values.
        [HideInInspector] public List<ManualSizeShape> manualSizeShapes = new List<ManualSizeShape>();

        [Serializable]
        public class ManualSizeShape
        {
            public string shape;
            public float atMin, atDefault, atMax;
        }

        [Header("Collider shape")]
        [Tooltip("Manual: you set the radius, height and offset yourself (reliable, the default). AutoDetect (experimental): measures the shape from the body mesh; it can fail on some meshes, and the offset and size below still apply on top of it.")]
        public ColliderMode colliderMode = ColliderMode.Manual;
        [Tooltip("Manual mode: collider radius in meters. It grows the whole collider (the length follows the radius), like a sphere.")]
        [Range(0.01f, 0.4f)] public float manualRadius = 0.06f;
        [Tooltip("Manual mode: how much longer than a sphere the capsule is along the bone chain, as a multiple of its diameter. 0 = sphere. The radius slider keeps this proportion, so it enlarges instead of stretching.")]
        [Range(0f, 3f)] public float manualStretch = 0f;
        [Tooltip("Offset from the base bone, in meters, relative to the avatar: X outward (mirrored for the right side), Y up, Z forward. Moves the collider and the touch receiver together (and the PhysBone radius on breasts). The scene preview shows it live.")]
        public Vector3 colliderOffset = Vector3.zero;
        [Tooltip("Makes the whole collider and the touch receiver (and the PhysBone radius on breasts) bigger or smaller at once (radius and length together), on top of the manual size or of the automatic fit.")]
        [Range(0.25f, 4f)] public float colliderSizeScale = 1f;
        [Tooltip("On: the touch receiver (and the PhysBone radius) never reach the other side (a radius is capped at 0.45 x the distance between the two centres), so grabbing one side cannot move the other. The collider itself is never capped. Turn off only if you want them as big as you set them.")]
        public bool limitRadiusToNeighbour = true;

        /// <summary>Adjustment applied in proportion to one size blendshape's weight (0 at weight 0, the full values at weight 100).</summary>
        [Serializable]
        public class ShapeAdjust
        {
            public string shape;
            [Tooltip("Meters added to the offset at weight 100: X outward, Y up, Z forward. Breasts: moves the collider, the touch receiver and the PhysBone radius. Glutes: moves the touch receivers.")]
            public Vector3 offset = Vector3.zero;
            [Tooltip("Size multiplier at weight 100. Breasts: the collider, touch receiver and PhysBone radius. Glutes: the touch receivers and the thigh capsules.")]
            [Range(0.25f, 4f)] public float sizeScale = 1f;
        }

        // Edited in the inspector's size section, next to the preview slider that shows its effect.
        [HideInInspector] public List<ShapeAdjust> shapeAdjustments = new List<ShapeAdjust>();

        [Header("Touch")]
        [Tooltip("Size of the touch receivers (contacts), and of the posture sensors on breasts, as a multiple of the region's size. Raise it if the contacts look too small.")]
        [Range(0.5f, 3f)] public float contactScale = 1.5f;
        [Tooltip("Strength of the touch flatten and of the grab stretch / squish.")]
        [Range(0f, 1f)] public float touchAmount = 0.5f;
        [Tooltip("Minimum speed of a hand entering the region for the impact (slap) to count.")]
        [Range(0f, 3f)] public float impactMinVelocity = 0.3f;
        [Tooltip("PhysBone colliders of your own hands and fingers that push this region. Empty = auto-detect the VRCPhysBoneColliders under the hand bones (humanoid rigs).")]
        public List<VRCPhysBoneColliderBase> handColliders = new List<VRCPhysBoneColliderBase>();

        /// <summary>Values for one side, honoring the mirror toggle. Mirrored: the right side is the left one with a small, fixed variation (see Asymmetry).</summary>
        public PresetData DataFor(bool leftSide)
        {
            if (!mirrorLR) return leftSide ? preset : presetRight;
            return leftSide ? preset : PresetData.Varied(preset, asymmetry, PresetData.SeedFromName(transform.root.name));
        }
    }
}
