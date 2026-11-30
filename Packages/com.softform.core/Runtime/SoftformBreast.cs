using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.Dynamics;

namespace Softform
{
    /// <summary>Off; Plumb: PhysBone plumb sensor + posture contacts; UprightOnly: built-in Upright only; Angle: posture from PhysBone angle parameters, no contacts (appended last so saved values keep their meaning).</summary>
    public enum GravityMode { Off, Plumb, UprightOnly, Angle }

    /// <summary>How the breast colliders get their shape. AutoDetect is experimental.</summary>
    public enum ColliderMode { Manual, AutoDetect }

    /// <summary>Shape of the region's PhysBone collider.</summary>
    public enum ColliderShape { Capsule, Sphere }

    /// <summary>Where the PhysBone collision radius comes from: the collider's shape, or the value set on the component.</summary>
    public enum PhysBoneRadiusMode { FollowCollider, Manual }

    /// <summary>Off: not built (cheaper). Menu: a synced toggle in the radial. Always: built and always on, no radial entry, no synced bit.</summary>
    public enum TouchMode { Off, Menu, Always }

    /// <summary>
    /// Breast module configuration. Editor-only: consumed by the NDMF plugin and removed from the built avatar.
    /// </summary>
    [AddComponentMenu("Softform/Softform Breast")]
    [DisallowMultipleComponent]
    public class SoftformBreast : SoftformRegion
    {
        // The bones, the preset, the menu name and Write Defaults live in SoftformRegion.
        // The target mesh, the size source (blendshapes, manual parameter), touchAmount, impactMinVelocity and handColliders live in SoftformRegion.

        [Header("Intensity")]
        [Tooltip("How strongly the breasts follow the physics, from 0 (rest pose) to 1 (full, the default). When several apply the first one wins, in this order: AFK, seated, bra, speed. All 1 and no bra parameter = off (nothing is built, 0 synced bits, 0 PhysBones). Touch, gravity and grab effects are not scaled.")]
        [Range(0f, 1f)] public float seatedIntensity = 1f;
        [Range(0f, 1f)] public float afkIntensity = 1f;
        [Tooltip("Intensity while standing still. It rises to 1 as the avatar's speed reaches Full Speed (running); 1 = no speed effect.")]
        [Range(0f, 1f)] public float idleIntensity = 1f;
        [Tooltip("Speed in m/s (the VelocityMagnitude built-in) at which the intensity reaches 1.")]
        [Range(0.5f, 8f)] public float speedFullAt = 3f;
        [Tooltip("Optional: name of an existing avatar parameter that is on while a bra (or other support) is worn, for example a clothing toggle. Empty = off. No extra synced bits.")]
        public string braParameter = "";
        [Tooltip("Intensity while the bra parameter is on.")]
        [Range(0f, 1f)] public float braIntensity = 0.35f;

        [Header("Gravity and posture")]
        [Tooltip("Angle (default): posture from two plumb PhysBones' angle parameters, no contacts. Plumb: PhysBone plumb sensor + posture contacts. UprightOnly: built-in Upright parameter, intensity only (Quest-friendly).")]
        public GravityMode gravityMode = GravityMode.Angle;
        [Tooltip("How much the breasts stretch when bending forward, lying face down and lying on the back.")]
        [Range(0f, 1f)] public float stretchAmount = 0.5f;
        [Tooltip("Squash intensity of the UprightOnly (Quest) fallback. In Plumb mode lying on the back stretches instead.")]
        [Range(0f, 1f)] public float squashAmount = 0.5f;
        [Tooltip("How much the breasts draw toward each other when lying face up or face down, and shift sideways when lying on a side.")]
        [Range(0f, 1f)] public float spreadAmount = 0.5f;
        [Tooltip("Create Side_L / Side_R receivers (lateral shift when lying on a side).")]
        public bool sideReceivers = true;
        // contactScale (size of the posture sensors and touch receivers) lives in SoftformRegion.
        [Tooltip("Optional: the bones already do the deformation. Turn on only if the target mesh has the blendshapes Grav_Stretch / Grav_Squash / Grav_Spread and you want them driven too.")]
        public bool driveStretchShape = false;
        public bool driveSquashShape = false;
        public bool driveSpreadShape = false;

        [Header("Size and gravity")]
        [Tooltip("Make the gravity effects (stretch, squash, spread, splay) depend on the breast size, following the avatar's own size parameter. Needs a detected size curve (see the Preview section); does nothing otherwise.")]
        public bool sizeAffectsGravity = true;
        [Tooltip("Gravity strength at the smallest size, as a multiple of the amounts above (1 = unchanged).")]
        [Range(0f, 2f)] public float gravityAtSmallest = 0.6f;
        [Tooltip("Gravity strength at the largest size, as a multiple of the amounts above (1 = unchanged). Above 1 raises the amounts; blendshapes cannot go past their 100 weight.")]
        [Range(0f, 2f)] public float gravityAtLargest = 1.4f;

        [Header("Splay (lying face up)")]
        [Tooltip("Degrees each breast falls toward its own side when lying. Keep it low (or 0, which disables splay) if you want the breasts to stay together.")]
        [Range(0f, 40f)] public float splayAngle = 8f;
        [Tooltip("Armpit offset, 0..1 (scaled by avatar height).")]
        [Range(0f, 1f)] public float splayOffset = 0.25f;
        [Tooltip("Seconds the splay takes to settle (slow attack, reads as falling under weight).")]
        public float splayAttackSeconds = 0.5f;
        [Tooltip("Seconds used to smooth the posture contacts for stretch/squash.")]
        public float postureSmoothSeconds = 0.15f;

        [Header("Colliders")]
        [Tooltip("Breast-to-breast collision (off by default): one capsule collider per breast, and each side's PhysBone collides with the other side's, so the breasts push each other when they touch (a repel feel). Off = no breast colliders are built; the size settings below still set the touch receiver and PhysBone radius. Needs both sides.")]
        public bool breastColliders = false;

        // colliderMode, manualRadius, manualStretch, colliderOffset, colliderSizeScale and limitRadiusToNeighbour live in SoftformRegion.

        // shapeAdjustments (and the ShapeAdjust class) live in SoftformRegion.

        [Header("Touch")]
        [Tooltip("Other players' hands flatten the breast. Off = not built. Menu = a toggle in the radial (1 synced bit). Always = always on, nothing in the radial. Own-hand physics and grab stretch/squish do not depend on it.")]
        public TouchMode touchOthers = TouchMode.Menu;
        [Tooltip("Your own hands flatten the breast too (the PhysBone push from your own hands is separate and always on). Off = not built. Menu = a toggle in the radial (1 synced bit). Always = always on, nothing in the radial.")]
        public TouchMode touchSelf = TouchMode.Menu;
        [Tooltip("Extra receiver above each breast: other hands touching the top squash it vertically. Costs 2 contacts. Needs Touch Enabled.")]
        public bool touchTop = false;
        [Tooltip("Extra receiver on each breast that reacts to fast hits (a slap): a short extra flatten. Costs 2 contacts. Needs Touch Enabled.")]
        public bool touchImpact = false;
        [Tooltip("Exaggerated bounce after a slap: the breast rocks up and down, squashes and rebounds for about a second, fading out, on top of the physics. 0 = off. Needs Impact (slaps). Built into the animator: no synced bits.")]
        [Range(0f, 1f)] public float slapBounce = 0.5f;
        [Tooltip("Mutual squash: breasts of two avatars that both have Softform press against each other (a hug). Adds a sender on the chest (tag BP_Mutual) and one extra receiver per breast: 3 contacts. Needs Touch Enabled.")]
        public bool touchMutual = false;
        [Tooltip("Adds a menu toggle (Allow Grab) that lets other players grab the breasts. Needs a second set of PhysBones (doubles the PhysBones, transforms and collision checks) and one more synced bit (it counts toward the combined synced-bit budget).")]
        public bool allowOthersGrab = false;
    }
}
