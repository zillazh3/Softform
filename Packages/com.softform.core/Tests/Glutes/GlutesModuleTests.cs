using System.Linq;
using nadena.dev.ndmf;
using NUnit.Framework;
using Softform.Core;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using Object = UnityEngine.Object;

namespace Softform.Tests
{
    /// <summary>The glutes module (core) and how it shares the build with the breast module. Only public APIs are used.</summary>
    public class GlutesModuleTests
    {
        GameObject _avatar;

        [TearDown]
        public void TearDown()
        {
            if (_avatar) Object.DestroyImmediate(_avatar);
        }

        static Transform Child(Transform parent, string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            return go.transform;
        }

        /// <summary>
        /// An avatar with hips, two glute bones (each with a tip) and a mesh that is weighted to them when <paramref name="weighted"/>.
        /// With <paramref name="onTipsOnly"/> the weights are on the secondary bones (the tips) and the glute roots have none.
        /// </summary>
        SoftformGlutes GluteAvatar(bool weighted, out Transform hips, bool onTipsOnly = false)
        {
            _avatar = new GameObject("GluteAvatar");
            _avatar.AddComponent<Animator>();
            _avatar.AddComponent<VRCAvatarDescriptor>().ViewPosition = new Vector3(0f, 1.2f, 0f);
            hips = Child(_avatar.transform, "Hips", new Vector3(0f, 0.9f, 0f));
            var left = Child(hips, "Glute_L", new Vector3(0.1f, -0.05f, -0.1f));
            var right = Child(hips, "Glute_R", new Vector3(-0.1f, -0.05f, -0.1f));
            var tipLeft = Child(left, "Tip_L", new Vector3(0f, -0.05f, 0f));
            var tipRight = Child(right, "Tip_R", new Vector3(0f, -0.05f, 0f));

            var body = new GameObject("Body");
            body.transform.SetParent(_avatar.transform, false);
            var smr = body.AddComponent<SkinnedMeshRenderer>();
            var mesh = new Mesh
            {
                vertices = new[] { Vector3.zero, Vector3.right, Vector3.up },
                triangles = new[] { 0, 1, 2 },
            };
            // bones array: 0 = Glute_L, 1 = Glute_R, 2 = hips, 3 = Tip_L, 4 = Tip_R.
            // weighted: vertices on the roots (0 / 1); onTipsOnly: on the tips (3 / 4); unweighted: every vertex on the hips, which the glutes do not use
            int a = onTipsOnly ? 3 : 0, b = onTipsOnly ? 4 : 1;
            mesh.boneWeights = weighted
                ? new[] { new BoneWeight { boneIndex0 = a, weight0 = 1f }, new BoneWeight { boneIndex0 = b, weight0 = 1f }, new BoneWeight { boneIndex0 = a, weight0 = 1f } }
                : new[] { new BoneWeight { boneIndex0 = 2, weight0 = 1f }, new BoneWeight { boneIndex0 = 2, weight0 = 1f }, new BoneWeight { boneIndex0 = 2, weight0 = 1f } };
            mesh.bindposes = new[] { Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.identity };
            smr.sharedMesh = mesh;
            smr.bones = new[] { left, right, hips, tipLeft, tipRight };

            var glutes = Child(_avatar.transform, "SoftformGlutes", Vector3.zero).gameObject.AddComponent<SoftformGlutes>();
            glutes.leftBase = left;
            glutes.rightBase = right;
            glutes.preset = PresetData.GlutesNatural();
            glutes.presetRight = PresetData.GlutesNatural();
            glutes.menuName = "Glutes";
            return glutes;
        }

        static void AddBreasts(GameObject avatar)
        {
            var chest = Child(avatar.transform, "Chest", new Vector3(0f, 1.2f, 0f));
            var left = Child(chest, "Breast_L", new Vector3(0.1f, 0f, 0f));
            var right = Child(chest, "Breast_R", new Vector3(-0.1f, 0f, 0f));
            Child(left, "Tip_L", new Vector3(0f, 0.05f, 0f));
            Child(right, "Tip_R", new Vector3(0f, 0.05f, 0f));
            var breast = Child(avatar.transform, "SoftformBreast", Vector3.zero).gameObject.AddComponent<SoftformBreast>();
            breast.leftBase = left;
            breast.rightBase = right;
        }

        AnimatorController MergedFxWith(string parameter) =>
            _avatar.GetComponent<VRCAvatarDescriptor>().baseAnimationLayers
                .Select(l => l.animatorController).OfType<AnimatorController>()
                .FirstOrDefault(c => c.parameters.Any(p => p.name == parameter));

        [Test]
        public void GlutePresets_AreDistinct_BouncyBouncesMost_FirmIsTightest_AndLimitsDoNotClipBigHits()
        {
            var presets = PresetData.GluteBuiltIns();
            Assert.AreEqual(3, presets.Length);
            for (int i = 0; i < presets.Length; i++)
                for (int j = i + 1; j < presets.Length; j++)
                    Assert.IsFalse(presets[i].ValuesEqual(presets[j]), $"{presets[i].name} and {presets[j].name} are the same");

            var natural = PresetData.GlutesNatural();
            var firm = PresetData.GlutesFirm();
            var bouncy = PresetData.GlutesBouncy();
            Assert.Greater(bouncy.momentum, natural.momentum, "bouncy wobbles more");
            Assert.Greater(natural.momentum, firm.momentum);
            Assert.Less(bouncy.pull, natural.pull, "bouncy returns more slowly, so it keeps bouncing");
            Assert.Less(bouncy.immobile, natural.immobile, "bouncy lets the body's motion through");
            Assert.Greater(firm.pull, natural.pull);
            Assert.Greater(firm.immobile, natural.immobile);
            Assert.Greater(natural.immobile, bouncy.immobile);
            // the glutes must rest with a little sag (gravity with falloff < 1), not float at their authored pose
            foreach (var p in presets) Assert.Less(p.gravityFalloff, 1f, $"{p.name} has no gravity at rest");
            // a limit only clips: it must be wide enough that a landing is not flattened to a plateau
            Assert.GreaterOrEqual(natural.maxPitch, PresetData.Natural().maxPitch);
            Assert.GreaterOrEqual(bouncy.maxPitch, natural.maxPitch);
            Assert.GreaterOrEqual(bouncy.maxYaw, natural.maxYaw);

            foreach (var p in presets)
            {
                Assert.IsFalse(string.IsNullOrEmpty(p.notes), $"{p.name} has no description");
                Assert.That(p.pull, Is.InRange(0f, 1f));
                Assert.That(p.momentum, Is.InRange(0f, 1f));
                Assert.That(p.spring, Is.InRange(0f, 1f));
                Assert.That(p.immobile, Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void Integration_AdvancedByDefault_SimplifiedWritesSpringNotMomentum()
        {
            var glutes = GluteAvatar(weighted: true, out _);
            glutes.asymmetry = 0f;
            glutes.preset.spring = 0.77f;                       // Simplified-only value, not built while Advanced
            AvatarProcessor.ProcessAvatar(_avatar);
            var advanced = _avatar.GetComponentsInChildren<VRCPhysBone>(true);
            Assert.AreEqual(2, advanced.Length);
            foreach (var pb in advanced)
            {
                Assert.AreEqual(VRC.Dynamics.VRCPhysBoneBase.IntegrationType.Advanced, pb.integrationType);
                Assert.AreEqual(glutes.preset.momentum, pb.spring, 1e-5f, "Advanced builds Momentum");
                Assert.AreEqual(glutes.preset.stiffness, pb.stiffness, 1e-5f);
            }
            Object.DestroyImmediate(_avatar);

            glutes = GluteAvatar(weighted: true, out _);
            glutes.asymmetry = 0f;
            glutes.preset.integrationType = VRC.Dynamics.VRCPhysBoneBase.IntegrationType.Simplified;
            glutes.preset.spring = 0.77f;
            glutes.preset.momentum = 0.11f;                     // the other mode's value must not leak into the build
            AvatarProcessor.ProcessAvatar(_avatar);
            foreach (var pb in _avatar.GetComponentsInChildren<VRCPhysBone>(true))
            {
                Assert.AreEqual(VRC.Dynamics.VRCPhysBoneBase.IntegrationType.Simplified, pb.integrationType);
                Assert.AreEqual(0.77f, pb.spring, 1e-5f, "Simplified builds Spring");
                Assert.AreEqual(glutes.preset.pull, pb.pull, 1e-5f);
                Assert.AreEqual(glutes.preset.gravity, pb.gravity, 1e-5f);       // shared values are built in both modes
                Assert.AreEqual(glutes.preset.maxStretch, pb.maxStretch, 1e-5f);
            }
        }

        /// <summary>Gives the glute avatar two thigh bones (each with a knee) that the component can use without a humanoid rig.</summary>
        static void AssignThighs(SoftformGlutes g, Transform hips)
        {
            var left = Child(hips, "Thigh_L", new Vector3(0.1f, -0.05f, 0f));
            var right = Child(hips, "Thigh_R", new Vector3(-0.1f, -0.05f, 0f));
            Child(left, "Knee_L", new Vector3(0f, -0.4f, 0f));
            Child(right, "Knee_R", new Vector3(0f, -0.4f, 0f));
            g.leftThigh = left;
            g.rightThigh = right;
        }

        [Test]
        public void Colliders_AreBuiltFromTheComponentToggles_AndAddNothingToTheMenuParameters()
        {
            var glutes = GluteAvatar(weighted: true, out var hips);
            AssignThighs(glutes, hips);
            glutes.thighColliders = true;
            glutes.floorPlane = true;

            AvatarProcessor.ProcessAvatar(_avatar);

            Assert.AreEqual(3, _avatar.GetComponentsInChildren<VRCPhysBoneCollider>(true).Length, "two thigh capsules and the floor plane");
            foreach (var pb in _avatar.GetComponentsInChildren<VRCPhysBone>(true))
                Assert.AreEqual(2, pb.colliders.Count, "its own thigh and the floor");
            var names = MergedFxWith("GP/On").parameters.Select(p => p.name).ToList();
            Assert.IsFalse(names.Contains("GP/Thigh") || names.Contains("GP/Floor"), "no toggle parameters for the colliders");
        }

        [Test]
        public void ThighCapsule_ThatWouldTouchTheGluteAtRest_IsShrunk_AndNeverOverlapsIt()
        {
            var glutes = GluteAvatar(weighted: true, out var hips);
            AssignThighs(glutes, hips);
            glutes.thighRadius = 0.09f; // the glute chain is 0.1 m from the thigh axis, with a 0.05 m PhysBone radius: 0.09 would overlap

            var issues = BreastValidation.ValidateGlutes(glutes);
            Assert.IsTrue(issues.Any(i => i.key == "v.gluteThighShrunk"), "the shrink is reported");

            AvatarProcessor.ProcessAvatar(_avatar);

            var colliders = _avatar.GetComponentsInChildren<VRCPhysBoneCollider>(true);
            Assert.AreEqual(2, colliders.Length);
            foreach (var c in colliders)
            {
                Assert.Less(c.radius, 0.09f, "smaller than asked");
                Assert.LessOrEqual(c.radius + 0.05f, 0.1f, "capsule + PhysBone radius fit in the 0.1 m gap");
                Assert.GreaterOrEqual(c.radius, 0.02f);
            }
        }

        [Test]
        public void ThighCapsule_WithNoRoomAtRest_IsNotBuilt_AndTheUserIsWarned()
        {
            var glutes = GluteAvatar(weighted: true, out var hips);
            AssignThighs(glutes, hips);
            glutes.radius = 0.3f; // the glute's own radius already reaches the thigh axis

            Assert.IsTrue(BreastValidation.ValidateGlutes(glutes).Any(i => i.key == "v.gluteThighNoRoom" && i.level == IssueLevel.Warning));

            AvatarProcessor.ProcessAvatar(_avatar);

            Assert.AreEqual(0, _avatar.GetComponentsInChildren<VRCPhysBoneCollider>(true).Length);
        }

        [Test]
        public void Colliders_TurnedOff_AddNoColliders()
        {
            var glutes = GluteAvatar(weighted: true, out var hips);
            AssignThighs(glutes, hips);
            glutes.thighColliders = false;
            glutes.floorPlane = false;

            AvatarProcessor.ProcessAvatar(_avatar);

            Assert.AreEqual(0, _avatar.GetComponentsInChildren<VRCPhysBoneCollider>(true).Length);
            foreach (var pb in _avatar.GetComponentsInChildren<VRCPhysBone>(true)) Assert.AreEqual(0, pb.colliders.Count);
        }

        [Test]
        public void Volume_BuildsItsParametersPerSide_AndNothingWhenBothAmountsAreZero()
        {
            GluteAvatar(weighted: true, out _);
            AvatarProcessor.ProcessAvatar(_avatar);
            var names = MergedFxWith("GP/On").parameters.Select(p => p.name).ToList();
            CollectionAssert.IsSubsetOf(new[] { "GP/Vol/L", "GP/Vol/R", "GP/Vol/L/Raw", "GP/Vol/R/Raw" }, names);

            Object.DestroyImmediate(_avatar);
            var glutes = GluteAvatar(weighted: true, out _);
            glutes.volumeSquash = 0f;
            glutes.volumeSpread = 0f;
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.IsFalse(MergedFxWith("GP/On").parameters.Any(p => p.name.StartsWith("GP/Vol/")), "no volume effect when both amounts are 0");
        }

        [Test]
        public void ValidateGlutes_WarnsWhenNothingUnderTheRootsHasWeights_AndNeverErrorsForIt()
        {
            var glutes = GluteAvatar(weighted: false, out _);
            var issues = BreastValidation.ValidateGlutes(glutes);
            Assert.AreEqual(2, issues.Count(i => i.key == "v.gluteNoWeights" && i.level == IssueLevel.Warning), "one warning per bone without weights");
            Assert.IsFalse(issues.Any(i => i.level == IssueLevel.Error), "a missing weight must not abort the build");
            StringAssert.Contains("Blender", issues.First(i => i.key == "v.gluteNoWeights").message);

            Object.DestroyImmediate(_avatar);
            glutes = GluteAvatar(weighted: true, out _);
            Assert.IsFalse(BreastValidation.ValidateGlutes(glutes).Any(i => i.key == "v.gluteNoWeights"));
        }

        [Test]
        public void ValidateGlutes_AcceptsWeightsOnlyOnTheSecondaryBones()
        {
            var glutes = GluteAvatar(weighted: true, out _, onTipsOnly: true); // the roots Glute_L / Glute_R have no weights, their tips do
            var issues = BreastValidation.ValidateGlutes(glutes);
            Assert.IsFalse(issues.Any(i => i.key == "v.gluteNoWeights"), "weights on the child bones are enough");
            Assert.IsFalse(issues.Any(i => i.level == IssueLevel.Error));
        }

        [Test]
        public void SubtreeHasWeights_SeesChildrenButNotUnrelatedBones()
        {
            var glutes = GluteAvatar(weighted: true, out _, onTipsOnly: true);
            var smr = _avatar.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.IsTrue(BreastValidation.SubtreeHasWeights(smr, glutes.leftBase), "the root counts through its weighted tip");
            Assert.IsTrue(BreastValidation.SubtreeHasWeights(smr, glutes.leftBase.GetChild(0)), "the tip itself");
            Assert.IsFalse(BreastValidation.MeshHasWeights(smr, glutes.leftBase), "the root alone has none");

            var unrelated = new GameObject("Unrelated").transform;
            unrelated.SetParent(_avatar.transform, false);
            Assert.IsFalse(BreastValidation.SubtreeHasWeights(smr, unrelated), "a bone that is not in the mesh and has no mesh bone under it");
        }

        [Test]
        public void GlutesWithoutAnyWeights_StillBuild()
        {
            GluteAvatar(weighted: false, out _);

            AvatarProcessor.ProcessAvatar(_avatar);

            Assert.AreEqual(2, _avatar.GetComponentsInChildren<VRCPhysBone>(true).Length, "the missing weights are only a warning");
            Assert.IsNotNull(MergedFxWith("GP/On"));
        }

        [Test]
        public void ValidateGlutes_ErrorsWithoutBaseBones()
        {
            var glutes = GluteAvatar(weighted: true, out _);
            glutes.leftBase = glutes.rightBase = null;
            Assert.IsTrue(BreastValidation.ValidateGlutes(glutes).Any(i => i.key == "v.gluteNoBase" && i.level == IssueLevel.Error));
        }

        [Test]
        public void GlutesOnly_BuildsItsOwnLayerWithoutAMasterToggleOrBreastParameters()
        {
            GluteAvatar(weighted: true, out _);

            AvatarProcessor.ProcessAvatar(_avatar);

            Assert.AreEqual(0, _avatar.GetComponentsInChildren<SoftformGlutes>(true).Length, "the component is removed at build");
            Assert.AreEqual(2, _avatar.GetComponentsInChildren<VRCPhysBone>(true).Length, "one PhysBone per glute");
            Assert.AreEqual(2, _avatar.GetComponentsInChildren<VRCRotationConstraint>(true).Length, "one constraint per glute bone");
            var fx = MergedFxWith("GP/On");
            Assert.IsNotNull(fx, "the glutes layer was merged into FX");
            var names = fx.parameters.Select(p => p.name).ToList();
            Assert.IsFalse(names.Contains("SF/On"), "a single module has no master toggle");
            Assert.IsFalse(names.Any(n => n.StartsWith("BP/")), "no breast parameters");
        }

        [Test]
        public void BreastsAndGlutes_BuildTogetherWithAMasterToggleAndKeepTheBreastNames()
        {
            GluteAvatar(weighted: true, out _);
            AddBreasts(_avatar);

            AvatarProcessor.ProcessAvatar(_avatar);

            Assert.AreEqual(0, _avatar.GetComponentsInChildren<SoftformGlutes>(true).Length);
            Assert.AreEqual(0, _avatar.GetComponentsInChildren<SoftformBreast>(true).Length);
            Assert.AreEqual(4, _avatar.GetComponentsInChildren<VRCRotationConstraint>(true).Length, "two breast bones and two glute bones");
            var fx = MergedFxWith("GP/On");
            Assert.IsNotNull(fx);
            var names = fx.parameters.Select(p => p.name).ToList();
            CollectionAssert.IsSubsetOf(new[] { "BP/On", "GP/On", "SF/On" }, names);
        }

        // ---- touch, slap, own hands, grab and size

        static System.Collections.Generic.List<string> ParameterNames(AnimatorController fx) => fx.parameters.Select(p => p.name).ToList();

        static System.Collections.Generic.List<Transform> Named(GameObject root, string prefix) =>
            root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(prefix)).ToList();

        [Test]
        public void Touch_DefaultIsAlways_BuildsGluteReceiversAndNoToggleParameters()
        {
            GluteAvatar(weighted: true, out _);

            AvatarProcessor.ProcessAvatar(_avatar);

            Assert.AreEqual(2, Named(_avatar, "SF_GP_Touch_").Count, "one touch receiver per glute");
            var names = ParameterNames(MergedFxWith("GP/On"));
            Assert.IsTrue(names.Contains("GP/Touch/L") && names.Contains("GP/Touch/R"), "smoothed touch values");
            Assert.IsFalse(names.Contains("GP/TouchOthers") || names.Contains("GP/TouchSelf"), "Always: nothing in the radial");
            Assert.IsFalse(names.Any(n => n.StartsWith("BP/")), "no breast parameters");
        }

        [Test]
        public void Touch_MenuMode_AddsTheGlutesToggle_AndOffBuildsNoReceivers()
        {
            var glutes = GluteAvatar(weighted: true, out _);
            glutes.touchOthers = TouchMode.Menu;
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.IsTrue(ParameterNames(MergedFxWith("GP/On")).Contains("GP/TouchOthers"));
            Assert.IsFalse(ParameterNames(MergedFxWith("GP/On")).Contains("GP/TouchSelf"), "Touch Self stays Always");

            Object.DestroyImmediate(_avatar);
            glutes = GluteAvatar(weighted: true, out _);
            glutes.touchOthers = TouchMode.Off;
            glutes.touchSelf = TouchMode.Off;
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.AreEqual(0, Named(_avatar, "SF_GP_Touch_").Count, "nobody can touch: no receivers");
        }

        [Test]
        public void Slap_AddsHitReceivers_WhenTurnedOn()
        {
            var glutes = GluteAvatar(weighted: true, out _);
            glutes.touchImpact = true;

            AvatarProcessor.ProcessAvatar(_avatar);

            Assert.AreEqual(2, Named(_avatar, "SF_GP_Hit_").Count);
            Assert.IsTrue(ParameterNames(MergedFxWith("GP/On")).Contains("GP/Hit/L"));
        }

        [Test]
        public void SlapFx_BuildsAnInactiveSoundAndParticleObjectPerGlute_AndAnimatorLayersThatSwitchThemOn()
        {
            var glutes = GluteAvatar(weighted: true, out _);
            glutes.touchImpact = true;

            AvatarProcessor.ProcessAvatar(_avatar);

            var fx = Named(_avatar, "SF_GP_SlapFX_");
            Assert.AreEqual(2, fx.Count, "one per glute");
            foreach (var t in fx)
            {
                Assert.IsFalse(t.gameObject.activeSelf, "the animator switches it on");
                var source = t.GetComponent<AudioSource>();
                Assert.AreEqual("SF_Slap_1", source.clip.name, "the default variant");
                Assert.AreEqual(0.6f, source.volume, 1e-4f);
                Assert.IsFalse(source.loop);
                Assert.AreEqual(2, t.GetComponentsInChildren<ParticleSystem>(true).Length, "lines and flash");
            }
            var controller = MergedFxWith("GP/On");
            var layers = controller.layers.Select(l => l.name).ToList();
            Assert.IsTrue(layers.Any(n => n.Contains("SlapFX_L")) && layers.Any(n => n.Contains("SlapFX_R")), "a layer per side");

            // Touch is Always, so the effect starts from the slap receiver's own one-frame pulse (not the lagging smoothed value)
            var left = controller.layers.First(l => l.name.Contains("SlapFX_L")).stateMachine;
            var conditions = left.states.SelectMany(s => s.state.transitions).SelectMany(t => t.conditions).Select(c => c.parameter).ToList();
            CollectionAssert.Contains(conditions, "GP/Prox/HitL");
            CollectionAssert.Contains(conditions, "GP/On");
        }

        /// <summary>Every property path a controller's clips animate, as "path:property".</summary>
        static System.Collections.Generic.HashSet<string> AnimatedBindings(AnimatorController controller)
        {
            var result = new System.Collections.Generic.HashSet<string>();
            void Walk(Motion motion)
            {
                if (motion is AnimationClip clip)
                    foreach (var b in UnityEditor.AnimationUtility.GetCurveBindings(clip)) result.Add(b.path + ":" + b.propertyName);
                else if (motion is BlendTree tree)
                    foreach (var child in tree.children) Walk(child.motion);
            }
            void WalkMachine(UnityEditor.Animations.AnimatorStateMachine machine)
            {
                foreach (var s in machine.states) Walk(s.state.motion);
                foreach (var sub in machine.stateMachines) WalkMachine(sub.stateMachine);
            }
            foreach (var layer in controller.layers) WalkMachine(layer.stateMachine);
            return result;
        }

        [Test]
        public void PhysBoneRadius_GrowsWithTheSizeBlendshapeAdjustment_AtTheWeightsTheMeshHas()
        {
            float RadiusAt(float weight)
            {
                var glutes = GluteAvatarWithSizeSlider(out var smr);
                glutes.manualSizeSource = false;
                glutes.followBlendshapes = false;           // a static size: the weights the mesh has when the avatar is built
                glutes.colliderMode = ColliderMode.Manual;
                glutes.limitRadiusToNeighbour = false;
                glutes.radius = 0.05f;
                glutes.shapeAdjustments.Add(new SoftformRegion.ShapeAdjust { shape = "Big", sizeScale = 2f });
                smr.SetBlendShapeWeight(0, weight);
                AvatarProcessor.ProcessAvatar(_avatar);
                float radius = _avatar.GetComponentsInChildren<VRCPhysBone>(true).First().radius;
                Object.DestroyImmediate(_avatar);
                return radius;
            }

            Assert.AreEqual(0.05f, RadiusAt(0f), 1e-4f, "no blendshape: the component's radius");
            Assert.AreEqual(0.075f, RadiusAt(50f), 1e-4f, "half way to a size scale of 2");
            Assert.AreEqual(0.10f, RadiusAt(100f), 1e-4f);
        }

        [Test]
        public void PhysBoneRadius_IsWorldMeters_OnAScaledRig()
        {
            var glutes = GluteAvatar(weighted: true, out var hips);
            glutes.limitRadiusToNeighbour = false;
            glutes.radius = 0.05f;
            hips.localScale = Vector3.one * 0.5f; // the proxies inherit it, and the SDK multiplies the radius by it
            AvatarProcessor.ProcessAvatar(_avatar);

            foreach (var pb in _avatar.GetComponentsInChildren<VRCPhysBone>(true))
                Assert.AreEqual(0.05f, pb.radius * pb.rootTransform.lossyScale.x, 1e-4f, "effective radius in meters");
        }

        [Test]
        public void BreastPhysBoneRadius_IsWorldMeters_OnAScaledRig()
        {
            GluteAvatar(weighted: true, out _);
            AddBreasts(_avatar);
            var chest = _avatar.transform.Find("Chest");
            chest.localScale = Vector3.one * 0.5f;
            var layout = BreastLayout.Compute(_avatar.GetComponentInChildren<SoftformBreast>(), BreastPlan.Create(_avatar.GetComponentInChildren<SoftformBreast>(), out _));
            AvatarProcessor.ProcessAvatar(_avatar);

            var pbs = _avatar.GetComponentsInChildren<VRCPhysBone>(true).Where(p => p.parameter.StartsWith("BP/")).ToList();
            Assert.IsNotEmpty(pbs);
            foreach (var pb in pbs)
                Assert.AreEqual(layout.left.radius, pb.radius * pb.rootTransform.lossyScale.x, 1e-3f, "effective radius in meters");
        }

        [Test]
        public void Size_AlsoScalesEachPhysBoneRoot_SoThePhysBoneRadiusFollowsTheSize()
        {
            GluteAvatarWithSizeSlider(out _);
            AvatarProcessor.ProcessAvatar(_avatar);

            var bindings = AnimatedBindings(MergedFxWith("GP/On"));
            // a PhysBone radius cannot be animated, but its transforms' scale can: the chain roots under SF_GP_Preset0_L / _R are scaled
            Assert.IsTrue(bindings.Any(b => b.Contains("SF_GP_Preset0_L") && b.Contains("m_LocalScale")), "left PhysBone root scaled");
            Assert.IsTrue(bindings.Any(b => b.Contains("SF_GP_Preset0_R") && b.Contains("m_LocalScale")), "right PhysBone root scaled");
        }

        [Test]
        public void SlapFx_VariantSelectsTheClip_CustomUsesYours_AndEachEffectCanBeLeftOut()
        {
            var glutes = GluteAvatar(weighted: true, out _);
            glutes.touchImpact = true;
            glutes.slapSound = SlapSound.Slap3;
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.AreEqual("SF_Slap_3", Named(_avatar, "SF_GP_SlapFX_")[0].GetComponent<AudioSource>().clip.name);
            Object.DestroyImmediate(_avatar);

            glutes = GluteAvatar(weighted: true, out _);
            glutes.touchImpact = true;
            glutes.slapSound = SlapSound.Off; // particles only
            AvatarProcessor.ProcessAvatar(_avatar);
            var only = Named(_avatar, "SF_GP_SlapFX_")[0];
            Assert.IsNull(only.GetComponent<AudioSource>());
            Assert.AreEqual(2, only.GetComponentsInChildren<ParticleSystem>(true).Length);
            Object.DestroyImmediate(_avatar);

            glutes = GluteAvatar(weighted: true, out _);
            glutes.touchImpact = true;
            glutes.slapSound = SlapSound.Off;
            glutes.slapParticles = false;
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.AreEqual(0, Named(_avatar, "SF_GP_SlapFX_").Count, "nothing to play: nothing built");
            Object.DestroyImmediate(_avatar);

            glutes = GluteAvatar(weighted: true, out _); // the slap itself is off
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.AreEqual(0, Named(_avatar, "SF_GP_SlapFX_").Count);
        }

        [Test]
        public void SlapBounce_AddsADampedOscillationLayerAndEffects_AndTurnsOffAtZero()
        {
            var glutes = GluteAvatar(weighted: true, out _);
            glutes.touchImpact = true;
            glutes.slapSound = SlapSound.Off;
            glutes.slapParticles = false; // the bounce works on its own
            AvatarProcessor.ProcessAvatar(_avatar);

            var controller = MergedFxWith("GP/On");
            var names = ParameterNames(controller);
            Assert.IsTrue(names.Contains("GP/Bounce/L") && names.Contains("GP/BounceB/L"), "squash and rebound floats");
            var layer = controller.layers.First(l => l.name.Contains("Bounce_L"));
            Assert.IsTrue(layer.stateMachine.states.Any(s => s.state.transitions.Any(t => t.destinationState == s.state)), "a new slap restarts it");
            Assert.AreEqual(0, Named(_avatar, "SF_GP_SlapFX_").Count, "no sound or particle objects");
            Object.DestroyImmediate(_avatar);

            glutes = GluteAvatar(weighted: true, out _);
            glutes.touchImpact = true;
            glutes.slapBounce = 0f;
            AvatarProcessor.ProcessAvatar(_avatar);
            controller = MergedFxWith("GP/On");
            Assert.IsFalse(ParameterNames(controller).Contains("GP/Bounce/L"));
            Assert.IsFalse(controller.layers.Any(l => l.name.Contains("Bounce_")));
        }

        [Test]
        public void SlapFx_CustomWithoutAClip_WarnsAndStillBuildsTheParticles_AndPerfCountsTheComponents()
        {
            var glutes = GluteAvatar(weighted: true, out _);
            glutes.touchImpact = true;
            glutes.slapSound = SlapSound.Custom;
            Assert.IsTrue(BreastValidation.ValidateGlutes(glutes).Any(i => i.key == "v.slapNoClip"));
            var perf = Softform.Core.PerfCounter.Compute(glutes);
            Assert.AreEqual(0, perf.audioSources);
            Assert.AreEqual(4, perf.particleSystems, "two per glute");

            glutes.slapSound = SlapSound.Slap2;
            Assert.IsFalse(BreastValidation.ValidateGlutes(glutes).Any(i => i.key == "v.slapNoClip"));
            Assert.AreEqual(2, Softform.Core.PerfCounter.Compute(glutes).audioSources, "one per glute");
        }

        [Test]
        public void AllowOthersGrab_BuildsASecondInactiveSet_AndTheGlutesGrabParameter()
        {
            var glutes = GluteAvatar(weighted: true, out _);
            glutes.allowOthersGrab = true;

            AvatarProcessor.ProcessAvatar(_avatar);

            var pbs = _avatar.GetComponentsInChildren<VRCPhysBone>(true);
            Assert.AreEqual(4, pbs.Length, "two sides, twice");
            Assert.AreEqual(2, pbs.Count(pb => pb.gameObject.activeSelf), "only the normal set starts live");
            var names = ParameterNames(MergedFxWith("GP/On"));
            Assert.IsTrue(names.Contains("GP/GrabOthers"));
            Assert.IsTrue(names.Contains("GP/P0GL_Angle"), "the variant's PhysBone outputs are declared");
            Assert.IsFalse(names.Any(n => n.StartsWith("BP/")));
        }

        [Test]
        public void OwnHandColliders_AreListedInEveryGlutePhysBone()
        {
            var glutes = GluteAvatar(weighted: true, out _);
            var hand = Child(_avatar.transform, "Hand", Vector3.zero).gameObject.AddComponent<VRCPhysBoneCollider>();
            glutes.handColliders.Add(hand);

            AvatarProcessor.ProcessAvatar(_avatar);

            foreach (var pb in _avatar.GetComponentsInChildren<VRCPhysBone>(true))
                CollectionAssert.Contains(pb.colliders, hand);
        }

        [Test]
        public void CustomColliders_AreListedOnceInEveryPhysBone_AndEmptyOrOutsideEntriesAreSkippedWithAWarning()
        {
            var glutes = GluteAvatar(weighted: true, out _);
            var inside = Child(_avatar.transform, "Custom", Vector3.zero).gameObject.AddComponent<VRCPhysBoneCollider>();
            var hand = Child(_avatar.transform, "Hand", Vector3.zero).gameObject.AddComponent<VRCPhysBoneCollider>();
            var outsideObject = new GameObject("OtherAvatarCollider");
            try
            {
                var outside = outsideObject.AddComponent<VRCPhysBoneCollider>();
                glutes.handColliders.Add(hand);
                glutes.customColliders.AddRange(new VRCPhysBoneColliderBase[] { inside, null, inside, outside, hand });

                var issues = CustomColliders.Issues(glutes);
                Assert.IsTrue(issues.Any(i => i.key == "v.ccEmpty" && i.level == IssueLevel.Warning), "the empty slot is reported");
                Assert.IsTrue(issues.Any(i => i.key == "v.ccOutside" && i.level == IssueLevel.Warning), "the collider outside the avatar is reported");

                AvatarProcessor.ProcessAvatar(_avatar);

                var pbs = _avatar.GetComponentsInChildren<VRCPhysBone>(true);
                Assert.IsNotEmpty(pbs);
                foreach (var pb in pbs)
                {
                    Assert.AreEqual(1, pb.colliders.Count(c => c == inside), "once, however often it is listed");
                    Assert.AreEqual(1, pb.colliders.Count(c => c == hand), "already a hand collider: not listed twice");
                    CollectionAssert.DoesNotContain(pb.colliders, outside);
                    Assert.IsTrue(pb.colliders.All(c => c), "no empty entries");
                }
            }
            finally { Object.DestroyImmediate(outsideObject); }
        }

        [Test]
        public void Perf_CountsContactsBitsAndTheGrabSet()
        {
            var glutes = GluteAvatar(weighted: true, out _);
            var baseline = Softform.Core.PerfCounter.Compute(glutes);
            Assert.AreEqual(2, baseline.physBones);
            Assert.AreEqual(2, baseline.contacts, "one touch receiver per glute");
            Assert.AreEqual(1, baseline.syncedBits, "GP/On only: touch is Always");

            glutes.touchImpact = true;
            Assert.AreEqual(4, Softform.Core.PerfCounter.Compute(glutes).contacts);

            glutes.touchOthers = TouchMode.Menu;
            glutes.touchSelf = TouchMode.Menu;
            Assert.AreEqual(3, Softform.Core.PerfCounter.Compute(glutes).syncedBits);

            glutes.allowOthersGrab = true;
            var grab = Softform.Core.PerfCounter.Compute(glutes);
            Assert.AreEqual(4, grab.syncedBits);
            Assert.AreEqual(4, grab.physBones);
        }

        [Test]
        public void SyncedBits_AreCountedAcrossModules_AndTheDefaultsStayInTheBudget()
        {
            var glutes = GluteAvatar(weighted: true, out _);
            AddBreasts(_avatar);

            // breast: On + Gravity + Touch Others + Touch Self = 4, glutes: On = 1, plus SF/On once there are two modules
            Assert.AreEqual(6, Softform.Core.PerfCounter.AvatarSyncedBits(_avatar));
            Assert.IsFalse(BreastValidation.ValidateGlutes(glutes).Any(i => i.key == "v.bits"));
            Assert.IsFalse(BreastValidation.Validate(_avatar.GetComponentInChildren<SoftformBreast>()).Any(i => i.key == "v.bits"));
        }

        /// <summary>A sphere of radius 0.05 weighted to the first bone (the left glute), with a blendshape "Big" that grows it 1.5 times.</summary>
        static Mesh SphereMesh(SkinnedMeshRenderer smr, Transform[] bones)
        {
            const int n = 400;
            var vertices = new Vector3[n];
            var deltas = new Vector3[n];
            var weights = new BoneWeight[n];
            for (int i = 0; i < n; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / n;
                float r = Mathf.Sqrt(1f - y * y);
                float phi = i * 2.399963f;
                vertices[i] = 0.05f * new Vector3(Mathf.Cos(phi) * r, y, Mathf.Sin(phi) * r);
                deltas[i] = vertices[i] * 0.5f;
                weights[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            }
            var mesh = new Mesh { name = "GluteSphere", vertices = vertices, boneWeights = weights, triangles = new[] { 0, 1, 2 } };
            mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * smr.transform.localToWorldMatrix).ToArray();
            mesh.AddBlendShapeFrame("Big", 100f, deltas, null, null);
            return mesh;
        }

        SoftformGlutes GluteAvatarWithSizeSlider(out SkinnedMeshRenderer smr)
        {
            var glutes = GluteAvatar(weighted: true, out var hips);
            smr = _avatar.GetComponentInChildren<SkinnedMeshRenderer>();
            smr.sharedMesh = SphereMesh(smr, smr.bones);
            glutes.targetMesh = smr;
            glutes.colliderMode = ColliderMode.AutoDetect; // the size ratios and the shape come from measuring the mesh
            glutes.sizeBlendshapes = new System.Collections.Generic.List<string> { "Big" };
            glutes.manualSizeSource = true;
            glutes.sizeParameter = "GluteSize";
            glutes.sizeMin = 0f;
            glutes.sizeDefault = 0f;
            glutes.sizeMax = 1f;
            glutes.manualSizeShapes.Add(new SoftformRegion.ManualSizeShape { shape = "Big", atMin = 0f, atDefault = 0f, atMax = 100f });
            AssignThighs(glutes, hips);
            return glutes;
        }

        [Test]
        public void Size_FollowsTheAvatarsSizeParameter_AndTheThighCapsuleShrinksSoItNeverTouchesABiggerGlute()
        {
            var plain = GluteAvatar(weighted: true, out var hips0);
            AssignThighs(plain, hips0);
            plain.thighRadius = 0.09f;
            AvatarProcessor.ProcessAvatar(_avatar);
            float radiusWithoutSize = _avatar.GetComponentsInChildren<VRCPhysBoneCollider>(true).First().radius;
            Object.DestroyImmediate(_avatar);

            var glutes = GluteAvatarWithSizeSlider(out var smr);
            glutes.thighRadius = 0.09f;
            AvatarProcessor.ProcessAvatar(_avatar);

            Assert.IsTrue(ParameterNames(MergedFxWith("GP/On")).Contains("GluteSize"), "the size tree is driven by the avatar's parameter");
            float radiusWithSize = _avatar.GetComponentsInChildren<VRCPhysBoneCollider>(true).First().radius;
            Assert.Less(radiusWithSize, radiusWithoutSize, "the capsule leaves room for the glute at its largest size");
            Assert.AreEqual(0f, smr.GetBlendShapeWeight(0), "measuring puts the blendshape weights back");
        }

        // ---- collider adjustment: touch receivers, per-side thigh capsules, per-blendshape adjustment

        static VRCContactReceiver Receiver(GameObject avatar, string name) =>
            avatar.GetComponentsInChildren<VRCContactReceiver>(true).First(r => r.name == name);

        static VRCPhysBoneCollider Thigh(GameObject avatar, string side) =>
            avatar.GetComponentsInChildren<VRCPhysBoneCollider>(true).First(c => c.name == "SF_GP_Thigh_" + side);

        [Test]
        public void ColliderShape_ManualIsTheDefault_AndItSizesTheTouchReceiver()
        {
            var glutes = GluteAvatar(weighted: true, out _);
            Assert.AreEqual(ColliderMode.Manual, glutes.colliderMode, "manual is the default");
            Assert.AreEqual(0.09f, glutes.manualRadius, 1e-5f, "glutes start at 9 cm");
            glutes.limitRadiusToNeighbour = false; // the glutes are only 0.2 m apart: keep the cap out of the way
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.AreEqual(0.135f, Receiver(_avatar, "SF_GP_Touch_L").radius, 1e-4f, "1.5 x the 0.09 manual radius");
            Object.DestroyImmediate(_avatar);

            glutes = GluteAvatar(weighted: true, out _);
            glutes.limitRadiusToNeighbour = false;
            glutes.manualRadius = 0.05f;
            glutes.colliderSizeScale = 2f;
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.AreEqual(0.15f, Receiver(_avatar, "SF_GP_Touch_L").radius, 1e-4f, "0.05 x 2 x 1.5");
        }

        [Test]
        public void ContactScale_ChangesTheTouchReceiverRadius()
        {
            var glutes = GluteAvatar(weighted: true, out _);
            glutes.limitRadiusToNeighbour = false;
            glutes.contactScale = 2f;
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.AreEqual(0.18f, Receiver(_avatar, "SF_GP_Touch_L").radius, 1e-4f, "2 x the 0.09 manual radius");
        }

        [Test]
        public void LimitRadiusToNeighbour_KeepsTheReceiverAndPhysBoneAwayFromTheOtherGlute()
        {
            GluteAvatar(weighted: true, out _);
            AvatarProcessor.ProcessAvatar(_avatar);
            // the glute bones are 0.2 m apart: a radius is capped at 0.45 x that
            Assert.AreEqual(0.09f, Receiver(_avatar, "SF_GP_Touch_L").radius, 1e-4f);
            foreach (var pb in _avatar.GetComponentsInChildren<VRCPhysBone>(true)) Assert.LessOrEqual(pb.radius, 0.09f + 1e-4f);
        }

        [Test]
        public void ColliderOffset_MovesTheReceiver_AndTheRightSideIsMirrored()
        {
            GluteAvatar(weighted: true, out _);
            AvatarProcessor.ProcessAvatar(_avatar);
            var l0 = Receiver(_avatar, "SF_GP_Touch_L").transform.position;
            var r0 = Receiver(_avatar, "SF_GP_Touch_R").transform.position;
            Object.DestroyImmediate(_avatar);

            var glutes = GluteAvatar(weighted: true, out _);
            glutes.colliderOffset = new Vector3(0.05f, 0.1f, 0f); // X outward, Y up
            AvatarProcessor.ProcessAvatar(_avatar);
            var l1 = Receiver(_avatar, "SF_GP_Touch_L").transform.position;
            var r1 = Receiver(_avatar, "SF_GP_Touch_R").transform.position;

            Assert.AreEqual(0.05f, l1.x - l0.x, 1e-4f, "the character's left is +X");
            Assert.AreEqual(-0.05f, r1.x - r0.x, 1e-4f, "the right side is mirrored");
            Assert.AreEqual(0.1f, l1.y - l0.y, 1e-4f);
            Assert.AreEqual(0.1f, r1.y - r0.y, 1e-4f);
        }

        [Test]
        public void GluteColliders_AreOffByDefault_AndWhenOnEachPhysBoneListsTheOtherGlutesCollider()
        {
            GluteAvatar(weighted: true, out _);
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.AreEqual(0, _avatar.GetComponentsInChildren<VRCPhysBoneCollider>(true).Length, "off by default");
            Object.DestroyImmediate(_avatar);

            var glutes = GluteAvatar(weighted: true, out _);
            glutes.gluteColliders = true;
            Assert.AreEqual(2, Softform.Core.PerfCounter.Compute(glutes).colliders);
            AvatarProcessor.ProcessAvatar(_avatar);

            var left = _avatar.GetComponentsInChildren<VRCPhysBoneCollider>(true).First(c => c.name == "SF_GP_Collider_L");
            var right = _avatar.GetComponentsInChildren<VRCPhysBoneCollider>(true).First(c => c.name == "SF_GP_Collider_R");
            Assert.AreEqual(0.09f, left.radius, 1e-4f, "the manual shape");
            var pbs = _avatar.GetComponentsInChildren<VRCPhysBone>(true);
            CollectionAssert.Contains(pbs.First(pb => pb.parameter == "GP/P0L").colliders, right);
            CollectionAssert.DoesNotContain(pbs.First(pb => pb.parameter == "GP/P0L").colliders, left);
            CollectionAssert.Contains(pbs.First(pb => pb.parameter == "GP/P0R").colliders, left);
        }

        [Test]
        public void AutoDetect_MeasuresTheShapeFromTheMesh_AndFallsBackWithoutOne()
        {
            var glutes = GluteAvatarWithSizeSlider(out _); // a 0.05 m sphere weighted to the left glute
            glutes.limitRadiusToNeighbour = false;
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.AreEqual(0.075f, Receiver(_avatar, "SF_GP_Touch_L").radius, 0.012f, "1.5 x the measured 0.05 radius");
            Object.DestroyImmediate(_avatar);

            glutes = GluteAvatar(weighted: true, out _);
            glutes.colliderMode = ColliderMode.AutoDetect; // no target mesh: it still builds
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.AreEqual(2, _avatar.GetComponentsInChildren<VRCPhysBone>(true).Length);
        }

        [Test]
        public void ThighCapsules_HaveTheirOwnSizePerSide_WhenMirrorIsOff()
        {
            var glutes = GluteAvatar(weighted: true, out var hips);
            AssignThighs(glutes, hips);
            glutes.thighRadius = 0.03f;
            glutes.thighRadiusRight = 0.04f;
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.AreEqual(Thigh(_avatar, "L").radius, Thigh(_avatar, "R").radius, 1e-5f, "mirrored: the right uses the left value");
            Object.DestroyImmediate(_avatar);

            glutes = GluteAvatar(weighted: true, out hips);
            AssignThighs(glutes, hips);
            glutes.mirrorCollision = false;
            glutes.thighRadius = 0.03f;
            glutes.thighRadiusRight = 0.04f;
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.AreEqual(0.03f, Thigh(_avatar, "L").radius, 1e-4f);
            Assert.AreEqual(0.04f, Thigh(_avatar, "R").radius, 1e-4f);
        }

        [Test]
        public void ThighLength_ScalesTheCapsuleHeight()
        {
            var glutes = GluteAvatar(weighted: true, out var hips);
            AssignThighs(glutes, hips); // the knee is 0.4 m below the thigh bone
            glutes.thighRadius = 0.03f;
            glutes.thighLength = 0.5f;
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.AreEqual(0.2f, Thigh(_avatar, "L").height, 1e-4f);
        }

        [Test]
        public void RespectMySize_BuildsTheExactRadius_AndWarnsWhenItOverlaps()
        {
            var glutes = GluteAvatar(weighted: true, out var hips);
            AssignThighs(glutes, hips);
            glutes.thighRadius = 0.09f; // the glute is 0.1 m away with a 0.05 m PhysBone radius: 0.09 overlaps

            Assert.IsFalse(BreastValidation.ValidateGlutes(glutes).Any(i => i.key == "v.gluteThighForced"), "auto-fit: shrunk instead");
            glutes.thighKeepSize = true;
            var issues = BreastValidation.ValidateGlutes(glutes);
            Assert.AreEqual(2, issues.Count(i => i.key == "v.gluteThighForced" && i.level == IssueLevel.Warning), "one per side");
            Assert.IsFalse(issues.Any(i => i.key == "v.gluteThighShrunk"));

            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.AreEqual(0.09f, Thigh(_avatar, "L").radius, 1e-4f, "built exactly as asked");
        }

        [Test]
        public void ShapeAdjustment_ScalesTheThighCapsule_SoABiggerGluteStillHasRoom()
        {
            var plain = GluteAvatarWithSizeSlider(out _);
            plain.thighRadius = 0.09f;
            AvatarProcessor.ProcessAvatar(_avatar);
            float radiusPlain = Thigh(_avatar, "L").radius;
            Object.DestroyImmediate(_avatar);

            var adjusted = GluteAvatarWithSizeSlider(out _);
            adjusted.thighRadius = 0.09f;
            adjusted.shapeAdjustments.Add(new SoftformRegion.ShapeAdjust { shape = "Big", sizeScale = 1.2f });
            AvatarProcessor.ProcessAvatar(_avatar);

            Assert.Less(Thigh(_avatar, "L").radius, radiusPlain, "the adjustment makes the glute 20 % bigger at its largest size");
        }

        [Test]
        public void DependentColliderFieldsFollowTheirSettings()
        {
            var glutes = GluteAvatar(weighted: true, out _);
            glutes.thighColliders = true;
            glutes.mirrorCollision = true;
            Assert.IsTrue(InspectorLayout.IsVisible(glutes, "thighLength"));
            Assert.IsFalse(InspectorLayout.IsVisible(glutes, "thighRadiusRight"));
            glutes.mirrorCollision = false;
            Assert.IsTrue(InspectorLayout.IsVisible(glutes, "thighRadiusRight"));
            glutes.colliderMode = ColliderMode.AutoDetect; // the thigh radius is measured then
            Assert.IsFalse(InspectorLayout.IsVisible(glutes, "thighRadiusRight"));
            Assert.IsFalse(InspectorLayout.IsVisible(glutes, "thighRadius"));
            Assert.IsFalse(InspectorLayout.IsVisible(glutes, "manualRadius"));
            Assert.IsTrue(InspectorLayout.IsVisible(glutes, "thighLength"));
            glutes.colliderMode = ColliderMode.Manual;
            Assert.IsTrue(InspectorLayout.IsVisible(glutes, "manualRadius"));
            glutes.thighColliders = false;
            Assert.IsFalse(InspectorLayout.IsVisible(glutes, "thighRadiusRight"));
            Assert.IsFalse(InspectorLayout.IsVisible(glutes, "thighKeepSize"));
        }
    }
}
