using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Softform.Core
{
    /// <summary>
    /// Single source of truth for what a <see cref="SoftformBreast"/> will build: resolved real-bone chains per side,
    /// the single preset and whether it needs one PhysBone per side.
    /// Used by the NDMF pass, the validation and the performance counter.
    /// </summary>
    public sealed class BreastPlan
    {
        // shortcut: fixed 8 cm tip when a base bone has no child, replace with auto-fit measurements in Phase 5.
        public const float FallbackTipLength = 0.08f;

        public List<Transform> leftChain;   // null when the side is not assigned
        public List<Transform> rightChain;
        /// <summary>True = one PhysBone per side (whenever both sides exist).</summary>
        public bool splitSides;

        public GravityMode gravityMode;
        public bool sideReceivers;
        /// <summary>Plumb sensor + posture contacts are built (PC mode).</summary>
        public bool Plumb => gravityMode == GravityMode.Plumb;
        /// <summary>Posture comes from PhysBone angle parameters: two plumb PhysBones, no contacts.</summary>
        public bool Angle => gravityMode == GravityMode.Angle;
        /// <summary>Either mode that knows the posture direction (front, back, sides): gravity effects and splay need it.</summary>
        public bool HasPosture => Plumb || Angle;
        /// <summary>Per-side pivots above the proxy chains that the animator rotates (needs the Back/Side postures).</summary>
        public bool splay;

        /// <summary>Who can flatten the breast: other players' hands, and the avatar's own hands. Off = nothing is built for that audience.</summary>
        public TouchMode touchOthers, touchSelf;
        /// <summary>Touch receivers (one per assigned side) are built, for at least one audience.</summary>
        public bool touch;
        /// <summary>Synced radial toggles: BP/TouchOthers and BP/TouchSelf (only the Menu mode costs a bit).</summary>
        public bool TouchOthersMenu => touchOthers == TouchMode.Menu;
        public bool TouchSelfMenu => touchSelf == TouchMode.Menu;
        /// <summary>Optional touch extras (they need <see cref="touch"/>): receiver above the breast, OnEnter impact, mutual squash.</summary>
        public bool touchTop, touchImpact, touchMutual;
        /// <summary>The preset PhysBones are built twice and the Allow Grab menu toggle picks which set is live.</summary>
        public bool allowOthersGrab;
        /// <summary>The number of proxy chain sets: the preset, and again as the "others can grab" variant.</summary>
        public int VirtualPresetCount => allowOthersGrab ? 2 : 1;
        /// <summary>One capsule collider per breast, each in the other side's PhysBone collider list (needs both sides).</summary>
        public bool breastColliders;
        /// <summary>A floor plane every breast PhysBone lists (breasts only: the glutes read their own toggle).</summary>
        public bool floorPlane;
        /// <summary>Own-hand PhysBone colliders the preset PhysBones listen to (manual list or auto-detected).</summary>
        public List<VRC.Dynamics.VRCPhysBoneColliderBase> handColliders = new List<VRC.Dynamics.VRCPhysBoneColliderBase>();
        /// <summary>The user's extra colliders (<see cref="CustomColliders"/>) every PhysBone also lists, without the ones already in <see cref="handColliders"/>.</summary>
        public List<VRC.Dynamics.VRCPhysBoneColliderBase> customColliders = new List<VRC.Dynamics.VRCPhysBoneColliderBase>();

        /// <summary>Posture receivers created: Front, Back and optionally Side_L / Side_R (Down was never read by an effect).</summary>
        public int ReceiverCount => Plumb ? 2 + (sideReceivers ? 2 : 0) : 0;

        public int SideCount => (leftChain != null ? 1 : 0) + (rightChain != null ? 1 : 0);

        /// <summary>Proxy transforms for a side: one per real bone, at least 2 (a fallback tip is added for single-bone chains).</summary>
        public static int ProxyCount(List<Transform> chain) => Mathf.Max(2, chain.Count);

        /// <summary>Real bones that follow a proxy (every proxy except the last one drives the bone it mirrors).</summary>
        public static int ConstrainedCount(List<Transform> chain) => ProxyCount(chain) - 1;

        /// <summary>Resolves the real-bone chain: base, then either the path to <paramref name="end"/> or the first child, max 3 bones.</summary>
        public static List<Transform> ResolveChain(Transform baseBone, Transform end, out string error)
        {
            error = null;
            var list = new List<Transform> { baseBone };
            if (end)
            {
                if (end == baseBone || !end.IsChildOf(baseBone))
                {
                    error = $"Chain end '{end.name}' is not below '{baseBone.name}'.";
                    return list;
                }
                var path = new List<Transform>();
                for (var t = end; t != baseBone; t = t.parent) path.Add(t);
                path.Reverse();
                list.AddRange(path);
                if (list.Count > SoftformBreast.MaxChainBones)
                    error = $"Chain from '{baseBone.name}' to '{end.name}' has {list.Count} bones, the maximum is {SoftformBreast.MaxChainBones}.";
            }
            else
            {
                var t = baseBone;
                while (list.Count < SoftformBreast.MaxChainBones && t.childCount > 0)
                {
                    t = t.GetChild(0);
                    list.Add(t);
                }
            }
            return list;
        }

        /// <summary>Builds the plan. Returns null and an error message when a chain cannot be resolved.</summary>
        public static BreastPlan Create(SoftformBreast b, out string error)
        {
            error = null;
            var plan = new BreastPlan();
            if (b.leftBase)
            {
                plan.leftChain = ResolveChain(b.leftBase, b.leftEnd, out error);
                if (error != null) return null;
            }
            if (b.rightBase)
            {
                plan.rightChain = ResolveChain(b.rightBase, b.rightEnd, out error);
                if (error != null) return null;
            }

            plan.gravityMode = b.gravityMode;
            plan.sideReceivers = b.sideReceivers;
            plan.splay = plan.HasPosture && b.splayAngle > 0f;
            plan.touchOthers = b.touchOthers;
            plan.touchSelf = b.touchSelf;
            plan.touch = b.touchOthers != TouchMode.Off || b.touchSelf != TouchMode.Off;
            plan.touchTop = plan.touch && b.touchTop;
            plan.touchImpact = plan.touch && b.touchImpact;
            // the mutual receivers only listen to other avatars' chest senders
            plan.touchMutual = b.touchOthers != TouchMode.Off && b.touchMutual;
            plan.allowOthersGrab = b.allowOthersGrab;
            plan.handColliders = HandColliders.Resolve(b);
            plan.customColliders = CustomColliders.Resolve(b).Except(plan.handColliders).ToList();
            plan.breastColliders = b.breastColliders && plan.SideCount == 2;
            plan.floorPlane = b.floorPlane;

            // One PhysBone per side, always: a grab, stretch or push on one breast never moves the other (they would share the
            // grab outputs and the collision radius otherwise), splay needs a pivot per side, and each side can list the
            // other side's collider.
            plan.splitSides = plan.SideCount == 2;
            return plan;
        }

        /// <summary>
        /// The same plan for the glutes module: chains and the touch, grab, own-hand and glute collider settings (<see cref="breastColliders"/> means
        /// the glute colliders here). Gravity, splay and the top and mutual touch extras stay off. Returns null and an error message when a chain cannot be resolved.
        /// </summary>
        public static BreastPlan CreateGlutes(SoftformGlutes g, out string error)
        {
            error = null;
            var plan = new BreastPlan { gravityMode = GravityMode.Off };
            if (g.leftBase)
            {
                plan.leftChain = ResolveChain(g.leftBase, g.leftEnd, out error);
                if (error != null) return null;
            }
            if (g.rightBase)
            {
                plan.rightChain = ResolveChain(g.rightBase, g.rightEnd, out error);
                if (error != null) return null;
            }
            plan.touchOthers = g.touchOthers;
            plan.touchSelf = g.touchSelf;
            plan.touch = g.touchOthers != TouchMode.Off || g.touchSelf != TouchMode.Off;
            plan.touchImpact = plan.touch && g.touchImpact;
            plan.allowOthersGrab = g.allowOthersGrab;
            plan.handColliders = HandColliders.Resolve(g);
            plan.customColliders = CustomColliders.Resolve(g).Except(plan.handColliders).ToList();
            plan.breastColliders = g.gluteColliders && plan.SideCount == 2; // the glute colliders use the same flag: one capsule per side, each in the other side's PhysBone
            plan.splitSides = plan.SideCount == 2;
            return plan;
        }
    }
}
