using System.Collections.Generic;
using System.Linq;
using nadena.dev.ndmf;
using Softform.Core;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace Softform.Ndmf
{
    /// <summary>
    /// Builds the glutes module: one PhysBone per side on invisible proxy chains, rotation constraints on the real bones, optional thigh and
    /// floor colliders and own-hand colliders, touch and slap receivers, the grab variant, a volume effect that follows the displacement, the
    /// size following, the FX layer, the parameters and the "Glutes" menu. Called by <see cref="BuildModulesPass"/>. Same building blocks as the
    /// breast module; posture deformation is not built.
    /// </summary>
    internal static class BuildGlutesPass
    {
        const float SlapPush = 0.3f; // fraction of the glute radius a slap shoves the bone away from the hand

        /// <param name="master">The avatar has several Softform modules, so SF/On also gates this one.</param>
        internal static void Build(BuildContext ctx, SoftformGlutes g, bool master)
        {
            bool failed = false;
            foreach (var issue in BreastValidation.ValidateGlutes(g).Concat(CustomColliders.Issues(g)))
            {
                SoftformError.Report(issue.level, issue.message);
                failed |= issue.level == IssueLevel.Error;
            }
            if (failed) return;

            var state = ctx.GetState<SoftformBuildState>();
            var avatarRoot = ctx.AvatarRootTransform;
            var names = RegionNames.Glutes;

            var plan = BreastPlan.CreateGlutes(g, out _);
            if (plan == null) return; // ValidateGlutes already reported the chain error
            var leftChain = plan.leftChain;
            var rightChain = plan.rightChain;

            // The real bones carry no PhysBone: disable any existing one that targets them.
            foreach (var pb in BreastValidation.ExistingPhysBones(ctx.AvatarRootObject, g.leftBase, g.rightBase))
                pb.enabled = false;

            var parent = (g.leftBase ? g.leftBase : g.rightBase).parent;
            var restRoot = ProxyChainBuilder.NewChild("SF_GP_Rest", parent);
            var restL = ProxyChainBuilder.RestSources("L", restRoot, leftChain);
            var restR = ProxyChainBuilder.RestSources("R", restRoot, rightChain);

            // Thigh capsules and the floor plane, from the component's toggles (nothing in the radial menu). Each PhysBone lists its own side's
            // thigh, the floor and the own-hand colliders.
            // The glute shape (manual by default, AutoDetect is experimental) sizes the touch receivers and, when on, the glute-to-glute colliders.
            var layout = BreastLayout.Compute(g, plan);
            var colliders = GluteColliderBuilder.Build(g, avatarRoot, layout);

            // One PhysBone per side, always: moving one glute never moves the other. The chain set is built once, and again as the "others can
            // grab" variant when Allow Grab is on (the animator picks the live one with GP/GrabOthers).
            var presetRoots = new List<List<Transform>>();
            var prefixes = new List<string>();
            var presetPrefixes = new List<(string left, string right)>();
            var proxiesL = new List<List<Transform>>();
            var proxiesR = new List<List<Transform>>();
            for (int v = 0; v < plan.VirtualPresetCount; v++)
            {
                bool grab = v > 0;
                string suffix = grab ? "G" : "";
                var roots = new List<Transform>();

                List<Transform> Side(string side, bool left, List<Transform> chain, VRCPhysBoneCollider thigh, VRCPhysBoneCollider otherGlute)
                {
                    if (chain == null) return null;
                    var root = ProxyChainBuilder.NewChild($"SF_GP_Preset0{suffix}_{side}", parent);
                    var proxies = ProxyChainBuilder.BuildSide($"Proxy_{side}", root, chain);
                    string prefix = $"GP/P0{suffix}{side}";
                    var list = new List<VRCPhysBoneColliderBase>(plan.handColliders);
                    if (thigh) list.Add(thigh);
                    if (otherGlute) list.Add(otherGlute); // each glute pushes against the other one, not against itself
                    if (colliders.floor) list.Add(colliders.floor);
                    list.AddRange(plan.customColliders);
                    // follows the size blendshapes' adjustments at the load size
                    float physBoneRadius = GluteColliderBuilder.PhysBoneRadius(g, left, layout.shapeScale, left ? layout.left : layout.right);
                    ProxyChainBuilder.AddPhysBone(root.gameObject, proxies[0], false, g.DataFor(left), prefix, physBoneRadius, list, grab, g.CollisionFor(left));
                    roots.Add(root);
                    prefixes.Add(prefix);
                    return proxies;
                }
                proxiesL.Add(Side("L", true, leftChain, colliders.left, colliders.glute?.right));
                proxiesR.Add(Side("R", false, rightChain, colliders.right, colliders.glute?.left));
                presetPrefixes.Add(($"GP/P0{suffix}L", $"GP/P0{suffix}R"));
                presetRoots.Add(roots);
                if (grab) foreach (var r in roots) r.gameObject.SetActive(false); // the animator enables the active one
            }

            var constraints = new List<VRCRotationConstraint>();
            if (leftChain != null) constraints.AddRange(ConstraintWiring.Wire(leftChain, restL, proxiesL));
            if (rightChain != null) constraints.AddRange(ConstraintWiring.Wire(rightChain, restR, proxiesR));

            // Touch and slap receivers and effects, and the grab effects of each chain set. The hands come from behind.
            var touch = TouchBuilder.Build(ctx, g, plan, layout, presetPrefixes, names, -avatarRoot.forward, plan.touchImpact ? SlapPush : 0f, plan.touchImpact ? g.slapBounce : 0f);
            // The slap sound and particles sit at the slap receivers; the animator switches them on (null when the slap or both effects are off).
            var slap = SlapFxBuilder.Build(ctx, g, plan, layout, touch, names);

            // The thigh capsules, the glute colliders and the receivers follow the avatar's size slider, when the glutes change size with one.
            var followers = new List<SizeFollower>(touch.sizeFollowers);
            if (colliders.glute?.left) followers.Add(new SizeFollower { transform = colliders.glute.left.transform, left = true });
            if (colliders.glute?.right) followers.Add(new SizeFollower { transform = colliders.glute.right.transform, left = false });
            if (colliders.left) followers.Add(new SizeFollower { transform = colliders.left.transform, left = true, keepPosition = true });
            if (colliders.right) followers.Add(new SizeFollower { transform = colliders.right.transform, left = false, keepPosition = true });
            // The PhysBone radius cannot be animated on avatars, but it follows the scale of its transforms: scaling each chain's root proxy (in
            // place, so the chain does not move) makes the PhysBone's collision and grab radius grow and shrink with the size, like the receivers.
            foreach (var proxies in proxiesL) if (proxies != null) followers.Add(new SizeFollower { transform = proxies[0], left = true, keepPosition = true, physBone = g.physBoneRadiusMode == PhysBoneRadiusMode.Manual });
            foreach (var proxies in proxiesR) if (proxies != null) followers.Add(new SizeFollower { transform = proxies[0], left = false, keepPosition = true, physBone = g.physBoneRadiusMode == PhysBoneRadiusMode.Manual });
            var sizeScale = SizeScaleBuilder.Build(g, plan, layout, followers);

            // Volume that follows how far each glute is displaced (a hit, a landing, a thigh pushing it).
            var volumeSides = new List<(Transform bone, bool left, string prefix, string grabPrefix)>();
            if (leftChain != null) volumeSides.Add((g.leftBase, true, presetPrefixes[0].left, plan.allowOthersGrab ? presetPrefixes[1].left : null));
            if (rightChain != null) volumeSides.Add((g.rightBase, false, presetPrefixes[0].right, plan.allowOthersGrab ? presetPrefixes[1].right : null));

            var controller = AnimatorBuilder.Build(new BreastAnimatorInputs
            {
                avatarRoot = ctx.AvatarRootObject,
                constraints = constraints,
                presetRoots = presetRoots,
                physBoneParameterPrefixes = prefixes,
                writeDefaults = g.writeDefaults,
                touch = touch,
                slap = slap,
                grabVariants = plan.allowOthersGrab,
                sizeScale = sizeScale,
                volume = GluteVolumeBuilder.Build(ctx, g, volumeSides),
                names = names,
                masterToggle = master,
            });
            ctx.AssetSaver.SaveAsset(controller);

            var generated = new GameObject("SF_GP_Generated");
            generated.transform.SetParent(avatarRoot, false);
            MenuBuilder.AddAnimatorAndParameters(generated, controller, names, false, plan.TouchOthersMenu, plan.TouchSelfMenu, plan.allowOthersGrab);
            var menuRoot = MenuBuilder.GetMenuRoot(state, avatarRoot);
            MenuBuilder.AddModuleMenu(menuRoot, string.IsNullOrEmpty(g.menuName) ? "Glutes" : g.menuName, names, false, plan.TouchOthersMenu, plan.TouchSelfMenu, plan.allowOthersGrab);

            // What was built, so a missing piece is visible in the NDMF report without opening the hierarchy.
            int receivers = avatarRoot.GetComponentsInChildren<VRCContactReceiver>(true).Count(r => r.name.StartsWith("SF_GP_"));
            string size = sizeScale != null ? $"follows '{sizeScale.parameter}' ({sizeScale.thresholds.Length} keys)"
                : layout.source.Found ? $"'{layout.source.parameter}' found but the shape does not change with it"
                : "not detected (no size following)";
            SoftformError.Report(IssueLevel.Info, $"Glutes built: {prefixes.Count} PhysBones, {receivers} touch/slap receivers, {slap?.sides.Count(x => x.fx != null) ?? 0} slap sound/particle objects, bounce {(slap != null && slap.sides.Any(x => x.bounceParam != null) ? "on" : "off")}. Size: {size}.");
        }
    }
}
