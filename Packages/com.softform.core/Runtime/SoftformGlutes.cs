using UnityEngine;

namespace Softform
{
    /// <summary>The sound a slap plays: one of the five clips shipped with the package (SlapN = Audio/SF_Slap_N.wav), none, or the clip you assign.</summary>
    public enum SlapSound { Off, Slap1, Slap2, Slap3, Slap4, Slap5, Custom }

    /// <summary>
    /// Glutes module configuration. Builds the proxy chains, the PhysBones, the constraints, the menu and the On toggle, plus optional thigh and floor
    /// colliders and a volume effect that follows how far the glutes are displaced.
    /// The glute bones must exist and be weighted in the avatar (created in Blender): Softform does not create them.
    /// </summary>
    [AddComponentMenu("Softform/Softform Glutes")]
    [DisallowMultipleComponent]
    public class SoftformGlutes : SoftformRegion
    {
        // The target mesh, the size source, the collision values (PhysBone radius, collider shape, offset, rotation, size, hit volume, neighbour
        // limit), contactScale, touchAmount, impactMinVelocity and handColliders live in SoftformRegion.

        // A glute is bigger than a breast bone's default: the manual collider shape starts at 9 cm (the base class default is the breast's),
        // and its PhysBone radius is the one you set (not taken from the collider).
        public SoftformGlutes()
        {
            manualRadius = 0.09f;
            physBoneRadiusMode = PhysBoneRadiusMode.Manual;
            collisionRight.manualRadius = 0.09f;
        }

        [Header("Touch")]
        [Tooltip("Other players' hands flatten the glute. Off = not built. Menu = a toggle in the radial (1 synced bit). Always = always on, nothing in the radial (the default).")]
        public TouchMode touchOthers = TouchMode.Always;
        [Tooltip("Your own hands flatten the glute too (the PhysBone push from your own hands is separate and always on). Off = not built. Menu = a toggle in the radial (1 synced bit). Always = always on, nothing in the radial (the default).")]
        public TouchMode touchSelf = TouchMode.Always;
        [Tooltip("Extra receiver on each glute that reacts to fast hits (a slap): a short extra flatten and push. Costs 2 contacts. Needs Touch Others or Touch Self.")]
        public bool touchImpact = false;
        [Tooltip("Sound a slap plays. Needs Impact (slaps). Slap 1-5 are the clips shipped with Softform; Custom uses the clip below. One AudioSource per glute, built at upload only: there is no radial toggle.")]
        public SlapSound slapSound = SlapSound.Slap1;
        [Tooltip("Your own slap sound, used when Slap sound is Custom.")]
        public AudioClip slapClip;
        [Tooltip("Volume of the slap sound.")]
        [Range(0f, 1f)] public float slapVolume = 0.6f;
        [Tooltip("A short flash and impact lines at the glute on each slap. Needs Impact (slaps). Two particle systems per glute, built at upload only.")]
        public bool slapParticles = true;
        [Tooltip("Exaggerated bounce after a slap: the glute squashes, rebounds and wobbles for about a second, fading out, on top of the physics. 0 = off. Needs Impact (slaps). Built into the animator: no synced bits.")]
        [Range(0f, 1f)] public float slapBounce = 0.5f;
        [Tooltip("Adds a menu toggle (Allow Grab) that lets other players grab the glutes. Needs a second set of PhysBones (doubles the PhysBones, transforms and collision checks) and one more synced bit.")]
        public bool allowOthersGrab = false;

        [Header("Colliders")]
        [Tooltip("Glute-to-glute collision (off by default): one capsule collider per glute, and each side's PhysBone collides with the other side's, so the glutes push each other when they touch. Off = no glute colliders are built; the collider shape below still sizes the touch receivers. Needs both sides. The shape comes from the Collider shape settings (manual by default, AutoDetect is experimental).")]
        public bool gluteColliders = false;
        [Tooltip("A capsule collider on each thigh: when the leg rises to sit, it pushes the glutes outward and back, with no animation and no synced bits. Built at upload only: there is no radial toggle. In Collider mode AutoDetect (experimental) its radius is measured from the thigh in the body mesh and the radius fields below are ignored.")]
        public bool thighColliders = true;
        [Tooltip("Optional. Empty = the humanoid left upper-leg bone of the avatar.")]
        public Transform leftThigh;
        [Tooltip("Optional. Empty = the humanoid right upper-leg bone of the avatar.")]
        public Transform rightThigh;
        [Tooltip("Thigh capsule radius in meters. It should only just touch the glute at rest, or it pushes the rest pose.")]
        [Range(0.02f, 0.25f)] public float thighRadius = 0.09f;
        [Tooltip("Offset from the thigh bone in meters, in avatar axes: X outward (mirrored for the right side), Y up, Z forward.")]
        public Vector3 thighOffset = Vector3.zero;
        [Tooltip("Length of the thigh capsule as a multiple of the hip-to-knee length, scaled about its centre. 1 = the whole thigh.")]
        [Range(0.3f, 1.5f)] public float thighLength = 1f;
        [Tooltip("Right thigh capsule radius in meters. Used only when Mirror L/R is off.")]
        [Range(0.02f, 0.25f)] public float thighRadiusRight = 0.09f;
        [Tooltip("Right thigh capsule offset, same axes as the left one (X outward). Used only when Mirror L/R is off.")]
        public Vector3 thighOffsetRight = Vector3.zero;
        [Tooltip("Right thigh capsule length multiplier. Used only when Mirror L/R is off.")]
        [Range(0.3f, 1.5f)] public float thighLengthRight = 1f;
        [Tooltip("Off (default): the capsule is shrunk automatically until it does not touch the glute at rest, because a collider that overlaps the glute holds it displaced. On: it is built at exactly the size above, even if it overlaps.")]
        public bool thighKeepSize = false;
        [Tooltip("A flat collider at the avatar's floor: when sitting or lying on the ground the glutes flatten against it. It does not help on chairs. Built at upload only: there is no radial toggle.")]
        public bool floorPlane = false;
        [Tooltip("Height of the floor plane above the avatar's origin, in meters.")]
        [Range(-0.2f, 0.5f)] public float floorOffset = 0.02f;

        [Header("Volume")]
        [Tooltip("How much the glutes squash when they are displaced (a hit, a landing, sitting). A harder movement squashes more, and it fades with the bounce. 0 = no volume effect.")]
        [Range(0f, 1f)] public float volumeSquash = 0.35f;
        [Tooltip("How much the glutes spread outward when they are displaced. 0 = none.")]
        [Range(0f, 1f)] public float volumeSpread = 0.25f;
        [Tooltip("Optional: the bones already do the effect. Turn on only if the target mesh has the blendshape Glute_Squash.")]
        public bool squashShape = false;
        [Tooltip("Optional: the bones already do the effect. Turn on only if the target mesh has the blendshape Glute_Spread.")]
        public bool spreadShape = false;
        [Tooltip("Seconds the volume takes to rise when a glute is displaced. Lower = reacts faster.")]
        [Range(0.01f, 1f)] public float volumeAttackSeconds = 0.08f;
        [Tooltip("Seconds the volume takes to return to rest. Higher = recovers more slowly.")]
        [Range(0.05f, 2f)] public float volumeReleaseSeconds = 0.25f;

        /// <summary>Also copies the thigh capsule values, which are per side when Mirror collision is off.</summary>
        public override void CopyCollision(bool fromLeft)
        {
            base.CopyCollision(fromLeft);
            if (fromLeft) { thighRadiusRight = thighRadius; thighOffsetRight = thighOffset; thighLengthRight = thighLength; }
            else { thighRadius = thighRadiusRight; thighOffset = thighOffsetRight; thighLength = thighLengthRight; }
        }

        // Reset runs when the component is added in the editor: the glute defaults replace the breast ones of the base class.
        protected override void Reset()
        {
            base.Reset();
            preset = PresetData.GlutesNatural();
            presetRight = PresetData.GlutesNatural();
            menuName = "Glutes";
        }
    }
}
