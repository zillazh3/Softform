using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using Object = UnityEngine.Object;

namespace Softform.Tests
{
    /// <summary>Tools > Softform > Setup: finding bones by name, and adding or updating the component. Only public APIs are used.</summary>
    public class SetupTests
    {
        GameObject _avatar;

        [TearDown]
        public void TearDown()
        {
            if (_avatar) Object.DestroyImmediate(_avatar);
        }

        static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>Hips with Glute_L / Glute_R (each with a tip), Chest with Breast_L / Breast_R, and a body mesh weighted to the glute bones with a "Butt +" blendshape.</summary>
        VRCAvatarDescriptor Avatar(out Transform glutL, out Transform glutR, out Transform breastL, out Transform breastR, out SkinnedMeshRenderer body)
        {
            _avatar = new GameObject("SetupAvatar");
            _avatar.AddComponent<Animator>();
            var descriptor = _avatar.AddComponent<VRCAvatarDescriptor>();
            var hips = Child(_avatar.transform, "Hips");
            var chest = Child(hips, "Chest");
            glutL = Child(hips, "Glute_L");
            glutR = Child(hips, "Glute_R");
            Child(glutL, "Glute_L_End");
            Child(glutR, "Glute_R_End");
            breastL = Child(chest, "Breast_L");
            breastR = Child(chest, "Breast_R");

            body = Child(_avatar.transform, "Body").gameObject.AddComponent<SkinnedMeshRenderer>();
            var mesh = new Mesh { vertices = new[] { Vector3.zero, Vector3.right, Vector3.up }, triangles = new[] { 0, 1, 2 } };
            mesh.AddBlendShapeFrame("Butt +", 100f, new Vector3[3], new Vector3[3], new Vector3[3]);
            mesh.boneWeights = new[]
            {
                new BoneWeight { boneIndex0 = 0, weight0 = 1f }, new BoneWeight { boneIndex0 = 1, weight0 = 1f }, new BoneWeight { boneIndex0 = 0, weight0 = 1f },
            };
            mesh.bindposes = new[] { Matrix4x4.identity, Matrix4x4.identity };
            body.sharedMesh = mesh;
            body.bones = new[] { glutL, glutR };
            return descriptor;
        }

        [Test]
        public void ClassifyGlute_ReadsTheSideFromTheName_AndIgnoresOtherBones()
        {
            Assert.AreEqual(BreastSide.Left, BreastSuggest.ClassifyGlute("Glute_L"));
            Assert.AreEqual(BreastSide.Right, BreastSuggest.ClassifyGlute("butt.R"));
            Assert.AreEqual(BreastSide.Right, BreastSuggest.ClassifyGlute("Booty_Right"));
            Assert.AreEqual(BreastSide.None, BreastSuggest.ClassifyGlute("Glute"), "no side");
            Assert.AreEqual(BreastSide.None, BreastSuggest.ClassifyGlute("Hips_L"), "not a glute name");
            Assert.AreEqual(BreastSide.None, BreastSuggest.ClassifyGlute("Chest_L"), "the chest rule belongs to the breasts only");
            Assert.AreEqual(BreastSide.Left, BreastSuggest.Classify("Chest_L"));
        }

        [Test]
        public void Propose_FindsTheBasesNotTheTips_TheMeshAndTheSizeShapes()
        {
            var avatar = Avatar(out var glutL, out var glutR, out var breastL, out var breastR, out var body);

            var glutes = ModuleSetup.Propose(avatar.transform, true);
            Assert.AreSame(glutL, glutes.left, "the shallowest bone wins, so the tip loses");
            Assert.AreSame(glutR, glutes.right);
            Assert.AreSame(body, glutes.mesh, "weighted to the glute bones");
            CollectionAssert.AreEqual(new[] { "Butt +" }, glutes.sizeShapes);
            Assert.IsTrue(glutes.IsComplete(avatar.transform));

            var breasts = ModuleSetup.Propose(avatar.transform, false);
            Assert.AreSame(breastL, breasts.left);
            Assert.AreSame(breastR, breasts.right);
        }

        [Test]
        public void Propose_OnAnAvatarWithoutTheBones_ProposesNothingAndIsNotComplete()
        {
            _avatar = new GameObject("Bare");
            _avatar.AddComponent<VRCAvatarDescriptor>();
            var p = ModuleSetup.Propose(_avatar.transform, true);
            Assert.IsNull(p.left);
            Assert.IsNull(p.right);
            Assert.IsNull(p.mesh);
            Assert.IsFalse(p.IsComplete(_avatar.transform));
        }

        [Test]
        public void IsComplete_NeedsTwoDifferentBonesInsideTheAvatar()
        {
            var avatar = Avatar(out var glutL, out var glutR, out _, out _, out _);
            var outsider = new GameObject("Outsider").transform;
            try
            {
                Assert.IsTrue(new SetupProposal { left = glutL, right = glutR }.IsComplete(avatar.transform));
                Assert.IsFalse(new SetupProposal { left = glutL, right = glutL }.IsComplete(avatar.transform), "the same bone twice");
                Assert.IsFalse(new SetupProposal { left = glutL, right = null }.IsComplete(avatar.transform));
                Assert.IsFalse(new SetupProposal { left = glutL, right = outsider }.IsComplete(avatar.transform), "outside the avatar");
            }
            finally { Object.DestroyImmediate(outsider.gameObject); }
        }

        [Test]
        public void Apply_AddsTheComponentOnOneSharedHolder_AndTheSecondModuleReusesIt()
        {
            var avatar = Avatar(out var glutL, out var glutR, out var breastL, out var breastR, out var body);

            var glutes = ModuleSetup.Apply<SoftformGlutes>(avatar, ModuleSetup.Propose(avatar.transform, true));
            Assert.AreSame(glutL, glutes.leftBase);
            Assert.AreSame(glutR, glutes.rightBase);
            Assert.AreSame(body, glutes.targetMesh);
            CollectionAssert.AreEqual(new[] { "Butt +" }, glutes.sizeBlendshapes);
            Assert.AreEqual(ModuleSetup.HolderName, glutes.gameObject.name);
            Assert.AreSame(avatar.transform, glutes.transform.parent);

            var breast = ModuleSetup.Apply<SoftformBreast>(avatar, ModuleSetup.Propose(avatar.transform, false));
            Assert.AreSame(breastL, breast.leftBase);
            Assert.AreSame(glutes.gameObject, breast.gameObject, "both modules share one Softform object");
            Assert.AreEqual(1, avatar.GetComponentsInChildren<Transform>(true).Count(t => t.name == ModuleSetup.HolderName));
        }

        [Test]
        public void Apply_OnAnExistingComponent_UpdatesInsteadOfDuplicating_AndKeepsWhatTheProposalLeavesEmpty()
        {
            var avatar = Avatar(out var glutL, out var glutR, out _, out _, out var body);
            var first = ModuleSetup.Apply<SoftformGlutes>(avatar, ModuleSetup.Propose(avatar.transform, true));
            first.sizeBlendshapes = new List<string> { "My shape" };

            var again = ModuleSetup.Apply<SoftformGlutes>(avatar, new SetupProposal { left = glutR, right = glutL });
            Assert.AreSame(first, again);
            Assert.AreEqual(1, avatar.GetComponentsInChildren<SoftformGlutes>(true).Length);
            Assert.AreSame(glutR, again.leftBase, "the proposal's bones are written");
            Assert.AreSame(body, again.targetMesh, "no mesh in the proposal: the existing one stays");
            CollectionAssert.AreEqual(new[] { "My shape" }, again.sizeBlendshapes, "no shapes in the proposal: the existing ones stay");
        }
    }
}
