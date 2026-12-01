using System.Collections.Generic;
using nadena.dev.ndmf;
using Softform.Core;
using UnityEngine;
using VRC.SDK3.Dynamics.Constraint.Components;

namespace Softform.Ndmf
{
    /// <summary>Builds the breast module: proxy chains, constraints, FX layer, menu and parameters. Called by <see cref="BuildModulesPass"/>.</summary>
    internal static class BuildBreastPass
    {
        /// <param name="master">The avatar has several Softform modules, so SF/On also gates this one.</param>
        internal static void Build(BuildContext ctx, SoftformBreast b, bool master)
        {
            var issues = BreastValidation.Validate(b);
            issues.AddRange(CustomColliders.Issues(b));
            bool failed = false;
            foreach (var issue in issues)
            {
                SoftformError.Report(issue.level, issue.message);
                failed |= issue.level == IssueLevel.Error;
            }
            if (failed) return;

            var plan = BreastPlan.Create(b, out _);
            var state = ctx.GetState<SoftformBuildState>();
            var avatarRoot = ctx.AvatarRootTransform;

            // 1. The real bones carry no PhysBone: disable any existing one that targets them.
            foreach (var pb in BreastValidation.ExistingPhysBones(ctx.AvatarRootObject, b.leftBase, b.rightBase))
                pb.enabled = false;

            // Breast shapes measured from the body mesh (the editor preview draws the same layout), then the breast colliders.
            var layout = BreastLayout.Compute(b, plan);
            var breastColliders = plan.breastColliders ? ColliderBuilder.Build(layout) : null;
            // Optional floor plane (every breast PhysBone lists it), so lying face down flattens the breasts against the surface
            var floor = plan.floorPlane ? GluteColliderBuilder.Floor(b, avatarRoot, "SF_BP_Floor") : null;

            var parent = (b.leftBase ? b.leftBase : b.rightBase).parent;

            // 2. Static rest sources, one per constrained bone.
            var restRoot = ProxyChainBuilder.NewChild("SF_BP_Rest", parent);
            var restL = ProxyChainBuilder.RestSources("L", restRoot, plan.leftChain);
            var restR = ProxyChainBuilder.RestSources("R", restRoot, plan.rightChain);

            // 3. One chain root per preset (two when the sides differ or splay is on), each holding one PhysBone.
            var proxiesL = new List<List<Transform>>();
            var proxiesR = new List<List<Transform>>();
            var presetRoots = new List<List<Transform>>();
            var pbPrefixes = new List<string>();
            var pivots = new List<PivotInfo>();
            // The slap swing: one extra pivot above each side's chain (every preset variant) that the animator rocks after a slap.
            bool swing = plan.touchImpact && b.slapBounce > 0f;
            var swingL = swing ? new List<Transform>() : null;
            var swingR = swing ? new List<Transform>() : null;
            var presetPrefixes = new List<(string left, string right)>(); // PhysBone parameter prefix per preset and side
            // The one preset, built once, and again as the "others can grab" variant when Allow Grab is on (the animator picks the live
            // one with BP/GrabOthers). The names keep the old slot index 0.
            for (int v = 0; v < plan.VirtualPresetCount; v++)
            {
                const int k = 0;
                bool grab = v > 0;
                string g = grab ? "G" : "";
                var roots = new List<Transform>();
                if (plan.splitSides)
                {
                    var rootL = ProxyChainBuilder.NewChild($"SF_BP_Preset{k}{g}_L", parent);
                    var rootR = ProxyChainBuilder.NewChild($"SF_BP_Preset{k}{g}_R", parent);
                    var dataL = b.DataFor(true);
                    var dataR = b.DataFor(false);
                    var pL = SideRig("L", rootL, plan.leftChain, plan.splay, true, dataL.splayFactor, pivots, swingL);
                    var pR = SideRig("R", rootR, plan.rightChain, plan.splay, false, dataR.splayFactor, pivots, swingR);
                    // each side's PhysBone collides with the OTHER breast's collider, so they only push each other on contact
                    AddPb(rootL.gameObject, pL[0], false, dataL, $"BP/P{k}{g}L", pbPrefixes, plan, layout.left, breastColliders?.right, grab, b, layout.shapeScale, floor);
                    AddPb(rootR.gameObject, pR[0], false, dataR, $"BP/P{k}{g}R", pbPrefixes, plan, layout.right, breastColliders?.left, grab, b, layout.shapeScale, floor);
                    presetPrefixes.Add(($"BP/P{k}{g}L", $"BP/P{k}{g}R"));
                    proxiesL.Add(pL); proxiesR.Add(pR);
                    roots.Add(rootL); roots.Add(rootR);
                }
                else
                {
                    var root = ProxyChainBuilder.NewChild($"SF_BP_Preset{k}{g}", parent);
                    // a single side: use that side's values
                    var data = b.DataFor(plan.leftChain != null || b.mirrorLR);
                    var pL = plan.leftChain != null ? SideRig("L", root, plan.leftChain, plan.splay, true, data.splayFactor, pivots, swingL) : null;
                    var pR = plan.rightChain != null ? SideRig("R", root, plan.rightChain, plan.splay, false, data.splayFactor, pivots, swingR) : null;
                    bool both = pL != null && pR != null;
                    AddPb(root.gameObject, both ? root : (pL ?? pR)[0], both, data, $"BP/P{k}{g}", pbPrefixes, plan, layout.left ?? layout.right, null, grab, b, layout.shapeScale, floor);
                    presetPrefixes.Add(($"BP/P{k}{g}", $"BP/P{k}{g}"));
                    proxiesL.Add(pL); proxiesR.Add(pR);
                    roots.Add(root);
                }
                presetRoots.Add(roots);
                if (v > 0) foreach (var r in roots) r.gameObject.SetActive(false); // the animator enables the active one
            }

            // 4. Constraints on the real bones.
            var constraints = new List<VRCRotationConstraint>();
            if (plan.leftChain != null) constraints.AddRange(ConstraintWiring.Wire(plan.leftChain, restL, proxiesL));
            if (plan.rightChain != null) constraints.AddRange(ConstraintWiring.Wire(plan.rightChain, restR, proxiesR));

            // 5. Gravity and posture (plumb sensor, posture contacts, animator definitions).
            GravityAnimatorInputs gravity = null;
            if (plan.gravityMode != GravityMode.Off)
                gravity = GravityBuilder.Build(ctx, state, b, plan, parent, pivots, layout.source);

            // 6. Touch receivers and effects, and the grab effects of each preset's PhysBone.
            // The PhysBone roots of each side (every preset variant): a touch shoves them so the breast jiggles with its preset's physics.
            var kickL = new List<Transform>();
            var kickR = new List<Transform>();
            foreach (var p in proxiesL) if (p != null) kickL.Add(p[0]);
            foreach (var p in proxiesR) if (p != null) kickR.Add(p[0]);
            var touch = TouchBuilder.Build(ctx, b, plan, layout, presetPrefixes, RegionNames.Breast, ctx.AvatarRootTransform.forward,
                bounce: swing ? b.slapBounce : 0f, kickRootsL: kickL, kickRootsR: kickR);
            // The animated slap bounce: squash and shove (above) plus the swing pivots' rocking; the rock is about the avatar's left-right axis.
            var slap = SlapFxBuilder.Bounce(plan, layout, touch, RegionNames.Breast, b.slapBounce, swingL, swingR, ctx.AvatarRootTransform.right);

            // The colliders and receivers follow the avatar's own size parameter, when the body changes size with one.
            var followers = new List<SizeFollower>(touch.sizeFollowers);
            if (breastColliders?.left) followers.Add(new SizeFollower { transform = breastColliders.left.transform, left = true });
            if (breastColliders?.right) followers.Add(new SizeFollower { transform = breastColliders.right.transform, left = false });
            var sizeScale = SizeScaleBuilder.Build(b, plan, layout, followers);

            // 7. FX layer, parameters and menu through Modular Avatar.
            var controller = AnimatorBuilder.Build(new BreastAnimatorInputs
            {
                avatarRoot = ctx.AvatarRootObject,
                constraints = constraints,
                presetRoots = presetRoots,
                physBoneParameterPrefixes = pbPrefixes,
                gravity = gravity,
                writeDefaults = b.writeDefaults,
                touch = touch,
                slap = slap,
                sizeScale = sizeScale,
                intensity = IntensityBuilder.Build(b),
                grabVariants = plan.allowOthersGrab,
                names = RegionNames.Breast,
                masterToggle = master,
            });
            ctx.AssetSaver.SaveAsset(controller);

            var generated = new GameObject("SF_BP_Generated");
            generated.transform.SetParent(avatarRoot, false);
            bool hasGravity = plan.gravityMode != GravityMode.Off;
            MenuBuilder.AddAnimatorAndParameters(generated, controller, RegionNames.Breast, hasGravity, plan.TouchOthersMenu, plan.TouchSelfMenu, plan.allowOthersGrab);
            var menuRoot = MenuBuilder.GetMenuRoot(state, avatarRoot);
            MenuBuilder.AddModuleMenu(menuRoot, string.IsNullOrEmpty(b.menuName) ? "Breasts" : b.menuName, RegionNames.Breast, hasGravity, plan.TouchOthersMenu, plan.TouchSelfMenu, plan.allowOthersGrab);
        }

        /// <summary>
        /// One side's proxy chain under <paramref name="parent"/>. With splay, a pivot sits between the parent and the
        /// chain (outside the PhysBone) so the animator can rotate the whole chain without the simulation fighting it.
        /// </summary>
        static List<Transform> SideRig(string side, Transform parent, List<Transform> chain, bool splay, bool left, float presetFactor,
            List<PivotInfo> pivots, List<Transform> swingPivots = null)
        {
            var attach = parent;
            if (splay)
            {
                var pivot = ProxyChainBuilder.NewChild($"Splay_{side}", parent);
                pivot.SetPositionAndRotation(chain[0].position, chain[0].rotation); // same pose as proxy 0: rest is unchanged
                pivots.Add(new PivotInfo { pivot = pivot, left = left, presetFactor = presetFactor });
                attach = pivot;
            }
            if (swingPivots != null)
            {
                // The slap swing rocks this pivot (animated, outside the PhysBone like the splay one); the constraint copies it onto the real bone.
                var swing = ProxyChainBuilder.NewChild($"SlapSwing_{side}", attach);
                swing.SetPositionAndRotation(chain[0].position, chain[0].rotation);
                swingPivots.Add(swing);
                attach = swing;
            }
            return ProxyChainBuilder.BuildSide($"Proxy_{side}", attach, chain);
        }

        /// <summary>
        /// PhysBone for one preset and side. Radius = the fitted breast radius (limited so it never reaches the other breast);
        /// colliders = own hands plus the other breast's collider, when there is one.
        /// </summary>
        static void AddPb(GameObject owner, Transform root, bool multiChild, PresetData data, string prefix, List<string> prefixes,
            BreastPlan plan, SideLayout side, VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBoneCollider otherBreast, bool grabOthers,
            SoftformRegion region, float shapeScale, VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBoneCollider floor)
        {
            var colliders = new List<VRC.Dynamics.VRCPhysBoneColliderBase>(plan.handColliders);
            if (otherBreast) colliders.Add(otherBreast);
            if (floor) colliders.Add(floor);
            colliders.AddRange(plan.customColliders);
            ProxyChainBuilder.AddPhysBone(owner, root, multiChild, data, prefix, BreastLayout.PhysBoneRadius(region, side.left, side, shapeScale),
                colliders, grabOthers, region.CollisionFor(side.left));
            prefixes.Add(prefix);
        }

    }
}
