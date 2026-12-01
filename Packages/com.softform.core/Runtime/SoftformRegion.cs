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
    public abstract class SoftformRegion : MonoBehaviour, IEditorOnly, ISerializationCallbackReceiver
    {
        public const int MaxChainBones = 3;

        /// <summary>
        /// The collision values of one side. The left side lives in this component's own fields (so saved data and prefab overrides keep
        /// working) and the right side here; both use the same field names. Offsets and rotations are side-neutral, in the avatar's frame:
        /// X outward (flipped for the right side), Y up, Z forward.
        /// </summary>
        [Serializable]
        public class CollisionSide
        {
            [Tooltip("PhysBone radius in meters (world size, whatever the rig's scale): the grab area of each bone, and how much it touches colliders.")]
            [Range(0.02f, 0.3f)] public float radius = 0.05f;
            [Tooltip("Scales the PhysBone radius along the chain (0 = base, 1 = tip). A flat curve at 1 keeps the radius constant.")]
            public AnimationCurve radiusCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 1f));
            [Range(0.01f, 0.4f)] public float manualRadius = 0.06f;
            [Range(0f, 3f)] public float manualStretch = 0f;
            public Vector3 colliderOffset = Vector3.zero;
            [Tooltip("Collider rotation in degrees, in the avatar's frame (X outward, Y up, Z forward). Capsules only.")]
            public Vector3 colliderRotation = Vector3.zero;
            [Range(0.25f, 4f)] public float colliderSizeScale = 1f;
            [Tooltip("Moves the slap (Hit) detection volume, in meters, relative to where it sits by default.")]
            public Vector3 hitOffset = Vector3.zero;
            [Tooltip("Radius of the slap (Hit) detection volume in meters, on its own: it does not depend on the collider, Contact size or the neighbour limit. 0 = automatic (the touch receiver size).")]
            [Range(0f, 0.5f)] public float hitRadius = 0f;
            [Tooltip("Size multiplier of the slap (Hit) detection volume.")]
            [Range(0.25f, 4f)] public float hitSizeScale = 1f;
            [Tooltip("Moves the touch contact, in meters, relative to where it sits by default.")]
            public Vector3 touchOffset = Vector3.zero;
            [Tooltip("Radius of the touch contact in meters, on its own: it does not depend on the collider, Contact size or the neighbour limit. 0 = automatic (collider size x Contact size).")]
            [Range(0f, 0.5f)] public float touchRadius = 0f;

            public CollisionSide Copy()
            {
                var c = (CollisionSide)MemberwiseClone();
                c.radiusCurve = new AnimationCurve(radiusCurve.keys);
                return c;
            }

            /// <summary>True when the curve changes nothing (every key is 1), so the PhysBone gets no curve at all.</summary>
            public bool CurveIsFlat()
            {
                if (radiusCurve == null) return true;
                foreach (var k in radiusCurve.keys) if (Mathf.Abs(k.value - 1f) > 1e-4f) return false;
                return true;
            }
        }

        [Header("Collision")]
        [Tooltip("On: the right side uses the left side's collision values. Off: the right side has its own (mirror one side onto the other with the buttons, then fine-tune either).")]
        public bool mirrorCollision = true;
        [Tooltip("PhysBone radius: Follow collider takes it from the collider shape (breast default); Manual uses the radius you set.")]
        public PhysBoneRadiusMode physBoneRadiusMode = PhysBoneRadiusMode.FollowCollider;
        [Tooltip("Collider shape. A sphere ignores stretch and rotation.")]
        public ColliderShape colliderShape = ColliderShape.Capsule;
        [Tooltip("PhysBone radius in meters (world size, whatever the rig's scale): the grab area of each bone, and how much it touches colliders. Used in Manual radius mode.")]
        [Range(0.02f, 0.3f)] public float radius = 0.05f;
        [Tooltip("Scales the PhysBone radius along the chain (0 = base, 1 = tip). A flat curve at 1 keeps the radius constant.")]
        public AnimationCurve radiusCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 1f));
        [Tooltip("Collider rotation in degrees, in the avatar's frame (X outward, Y up, Z forward). Capsules only.")]
        public Vector3 colliderRotation = Vector3.zero;
        [Tooltip("Moves the slap (Hit) detection volume, in meters, relative to where it sits by default: X outward, Y up, Z forward.")]
        public Vector3 hitOffset = Vector3.zero;
        [Tooltip("Radius of the slap (Hit) detection volume in meters, on its own: it does not depend on the collider, Contact size or the neighbour limit. 0 = automatic (the touch receiver size).")]
        [Range(0f, 0.5f)] public float hitRadius = 0f;
        [Tooltip("Size multiplier of the slap (Hit) detection volume.")]
        [Range(0.25f, 4f)] public float hitSizeScale = 1f;
        [Tooltip("Moves the touch contact, in meters, relative to where it sits by default: X outward, Y up, Z forward.")]
        public Vector3 touchOffset = Vector3.zero;
        [Tooltip("Radius of the touch contact in meters, on its own: it does not depend on the collider, Contact size or the neighbour limit. 0 = automatic (collider size x Contact size).")]
        [Range(0f, 0.5f)] public float touchRadius = 0f;
        /// <summary>The right side's collision values; used only when Mirror collision is off.</summary>
        public CollisionSide collisionRight = new CollisionSide();
        [HideInInspector] public int collisionVersion;

        /// <summary>The collision values that apply to a side: the left ones, or the right ones when Mirror collision is off.</summary>
        public CollisionSide CollisionFor(bool left)
        {
            if (!left && !mirrorCollision) return collisionRight;
            return new CollisionSide
            {
                radius = radius, radiusCurve = radiusCurve, manualRadius = manualRadius, manualStretch = manualStretch,
                colliderOffset = colliderOffset, colliderRotation = colliderRotation, colliderSizeScale = colliderSizeScale,
                hitOffset = hitOffset, hitRadius = hitRadius, hitSizeScale = hitSizeScale, touchOffset = touchOffset, touchRadius = touchRadius,
            };
        }

        /// <summary>Stores a side's collision values (see <see cref="CollisionFor"/>): onto the right side's own values, or onto this component's fields.</summary>
        public void SetCollision(bool left, CollisionSide c)
        {
            if (!left && !mirrorCollision) { collisionRight = c; return; }
            radius = c.radius; manualRadius = c.manualRadius; manualStretch = c.manualStretch;
            colliderOffset = c.colliderOffset; colliderRotation = c.colliderRotation; colliderSizeScale = c.colliderSizeScale;
            hitOffset = c.hitOffset; hitRadius = c.hitRadius; hitSizeScale = c.hitSizeScale; touchOffset = c.touchOffset; touchRadius = c.touchRadius;
        }

        /// <summary>Copies the values of one side onto the other (the Mirror buttons). Offsets are side-neutral, so a plain copy mirrors them.</summary>
        public virtual void CopyCollision(bool fromLeft)
        {
            // the per-blendshape adjustments are side values too
            foreach (var a in shapeAdjustments)
            {
                if (a == null) continue;
                if (fromLeft) a.right = a.ValuesFor(true, true);
                else a.SetValues(true, true, a.right.Copy());
            }
            var from = fromLeft ? CollisionFor(true) : collisionRight;
            if (fromLeft)
            {
                collisionRight = from.Copy();
                return;
            }
            radius = from.radius; radiusCurve = new AnimationCurve(from.radiusCurve.keys); manualRadius = from.manualRadius; manualStretch = from.manualStretch;
            colliderOffset = from.colliderOffset; colliderRotation = from.colliderRotation; colliderSizeScale = from.colliderSizeScale;
            hitOffset = from.hitOffset; hitRadius = from.hitRadius; hitSizeScale = from.hitSizeScale; touchOffset = from.touchOffset; touchRadius = from.touchRadius;
        }

        public void OnBeforeSerialize() { }

        /// <summary>Components saved before Mirror collision existed: a per-side setup (Mirror L/R off) keeps its sides, starting equal.</summary>
        public void OnAfterDeserialize()
        {
            if (collisionVersion >= 1) return;
            collisionVersion = 1;
            if (mirrorLR) return;
            mirrorCollision = false;
            collisionRight = CollisionFor(true).Copy();
            foreach (var a in shapeAdjustments) if (a != null) a.right = a.ValuesFor(true, true);
        }

        /// <summary>Runs when the component is added in the editor: a new component has nothing to migrate (see <see cref="OnAfterDeserialize"/>).</summary>
        protected virtual void Reset() { collisionVersion = 1; }

        public Transform leftBase;
        public Transform rightBase;
        [Tooltip("Optional. Empty = follow the first child, up to 3 bones.")]
        public Transform leftEnd;
        [Tooltip("Optional. Empty = follow the first child, up to 3 bones.")]
        public Transform rightEnd;

        [Tooltip("On: the right side uses the left side's preset (with the asymmetry below). Off: per-side presets. Collision has its own Mirror collision toggle.")]
        public bool mirrorLR = true;

        [Header("Preset")]
        [Tooltip("PhysBone feel built into the avatar. Pick a ready-made or saved preset in the Preset section below, or edit the values by hand. Only this one preset is built (no radial switching, which keeps the PhysBone count low).")]
        public PresetData preset = PresetData.Natural();
        [Tooltip("Right side values. Used only when Mirror L/R is off.")]
        public PresetData presetRight = PresetData.Natural();
        [Tooltip("With Mirror L/R on, the right side's Pull, Momentum and Spring differ by about this fraction (0.04, shown as 4 %, changes each by 3-5 %), so the sides do not move perfectly mirrored. The same on every build and every client. 0 = identical sides. Ignored when Mirror L/R is off.")]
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

        [Header("Floor")]
        [Tooltip("A flat collider at the avatar's floor: when you lie or sit on the ground, or on a bed whose surface is at the avatar's origin, the region flattens against it. The plane follows the avatar's own up direction, so it does not work with a station that tilts the whole avatar. Built at upload only: there is no radial toggle.")]
        public bool floorPlane = false;
        [Tooltip("Height of the floor plane above the avatar's origin, in meters. Raise it to match a bed or other surface you lie on.")]
        [Range(-0.2f, 0.5f)] public float floorOffset = 0.02f;

        [Tooltip("Extra PhysBone colliders added to every PhysBone Softform builds (on top of your hands, the floor and the other side). Empty slots and colliders outside the avatar are ignored.")]
        public List<VRCPhysBoneColliderBase> customColliders = new List<VRCPhysBoneColliderBase>();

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

        /// <summary>The adjustment values of one side at weight 100 of a size blendshape. Neutral = no effect.</summary>
        [Serializable]
        public class ShapeValues
        {
            public Vector3 offset = Vector3.zero;
            public float sizeScale = 1f;
            public Vector3 rotation = Vector3.zero;
            public Vector3 hitOffset = Vector3.zero;
            public float hitSizeScale = 1f;
            public Vector3 touchOffset = Vector3.zero;
            public float touchSizeScale = 1f;
            public float radiusScale = 1f;

            public ShapeValues Copy() => (ShapeValues)MemberwiseClone();
        }

        /// <summary>
        /// Adjustment applied in proportion to one size blendshape's weight (0 at weight 0, the full values at weight 100). The left (or shared)
        /// values live in this class's own fields and the right side's in <see cref="right"/>, used when Mirror collision is off. Edited by
        /// changing the collision values while that blendshape is previewed, not by hand.
        /// </summary>
        [Serializable]
        public class ShapeAdjust
        {
            public string shape;
            [Tooltip("Meters added to the offset at weight 100: X outward, Y up, Z forward. Moves the collider and the touch receiver.")]
            public Vector3 offset = Vector3.zero;
            [Tooltip("Size multiplier at weight 100 of the collider, the touch receiver and the thigh capsules.")]
            [Range(0.25f, 4f)] public float sizeScale = 1f;
            public Vector3 rotation = Vector3.zero;
            public Vector3 hitOffset = Vector3.zero;
            public float hitSizeScale = 1f;
            public Vector3 touchOffset = Vector3.zero;
            public float touchSizeScale = 1f;
            public float radiusScale = 1f;
            public ShapeValues right = new ShapeValues();

            /// <summary>The values that apply to a side: the left ones, or the right ones when Mirror collision is off. The right ones are the stored object, the left ones a copy.</summary>
            public ShapeValues ValuesFor(bool left, bool mirrorCollision)
            {
                if (!left && !mirrorCollision) return right;
                return new ShapeValues { offset = offset, sizeScale = sizeScale, rotation = rotation, hitOffset = hitOffset, hitSizeScale = hitSizeScale, radiusScale = radiusScale, touchOffset = touchOffset, touchSizeScale = touchSizeScale };
            }

            public void SetValues(bool left, bool mirrorCollision, ShapeValues v)
            {
                if (!left && !mirrorCollision) { right = v.Copy(); return; }
                offset = v.offset; sizeScale = v.sizeScale; rotation = v.rotation; hitOffset = v.hitOffset; hitSizeScale = v.hitSizeScale; radiusScale = v.radiusScale; touchOffset = v.touchOffset; touchSizeScale = v.touchSizeScale;
            }

            /// <summary>True when the left and right values change nothing (the entry can be dropped).</summary>
            public bool IsNeutral()
            {
                bool Neutral(ShapeValues v) => v.offset == Vector3.zero && v.rotation == Vector3.zero && v.hitOffset == Vector3.zero && v.touchOffset == Vector3.zero && Mathf.Approximately(v.touchSizeScale, 1f)
                    && Mathf.Approximately(v.sizeScale, 1f) && Mathf.Approximately(v.hitSizeScale, 1f) && Mathf.Approximately(v.radiusScale, 1f);
                return Neutral(ValuesFor(true, true)) && Neutral(right);
            }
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
