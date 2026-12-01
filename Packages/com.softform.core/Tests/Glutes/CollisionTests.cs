using System.Linq;
using nadena.dev.ndmf;
using NUnit.Framework;
using Softform.Core;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using Object = UnityEngine.Object;

namespace Softform.Tests
{
    /// <summary>The collision settings shared by Chest and Glutes: per-side values, mirroring, the Hit volume, the edit conversions and the probe.</summary>
    public class CollisionTests
    {
        GameObject _avatar;

        [TearDown]
        public void TearDown()
        {
            CollisionProbe.Enabled = false;
            if (_avatar) Object.DestroyImmediate(_avatar);
        }

        static Transform Child(Transform parent, string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            return go.transform;
        }

        /// <summary>An avatar with symmetric glute bones (0.2 m apart) weighted by a one-triangle mesh, and a glutes component on it.</summary>
        SoftformGlutes Rig()
        {
            _avatar = new GameObject("CollisionAvatar");
            _avatar.AddComponent<Animator>();
            _avatar.AddComponent<VRCAvatarDescriptor>().ViewPosition = new Vector3(0f, 1.2f, 0f);
            var hips = Child(_avatar.transform, "Hips", new Vector3(0f, 0.9f, 0f));
            var left = Child(hips, "Glute_L", new Vector3(0.1f, -0.05f, -0.1f));
            var right = Child(hips, "Glute_R", new Vector3(-0.1f, -0.05f, -0.1f));
            var tipLeft = Child(left, "Tip_L", new Vector3(0f, -0.05f, 0f));
            var tipRight = Child(right, "Tip_R", new Vector3(0f, -0.05f, 0f));

            var body = new GameObject("Body");
            body.transform.SetParent(_avatar.transform, false);
            var smr = body.AddComponent<SkinnedMeshRenderer>();
            var mesh = new Mesh { vertices = new[] { Vector3.zero, Vector3.right, Vector3.up }, triangles = new[] { 0, 1, 2 } };
            mesh.boneWeights = new[]
            {
                new BoneWeight { boneIndex0 = 0, weight0 = 1f }, new BoneWeight { boneIndex0 = 1, weight0 = 1f }, new BoneWeight { boneIndex0 = 0, weight0 = 1f },
            };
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

        static BreastLayout Layout(SoftformRegion r) => BreastLayout.Compute(r, CollisionVolumes.Plan(r));

        static void AssertNear(Vector3 expected, Vector3 actual, float tolerance, string message = null) =>
            Assert.Less((expected - actual).magnitude, tolerance, $"{message} expected {expected} but was {actual}");

        [Test]
        public void CollisionFor_RightUsesTheLeftValuesUntilMirrorCollisionIsOff()
        {
            var g = Rig();
            g.colliderOffset = new Vector3(0.02f, 0f, 0f);
            g.collisionRight.colliderOffset = new Vector3(0.05f, 0f, 0f);
            Assert.AreEqual(0.02f, g.CollisionFor(false).colliderOffset.x, 1e-6f, "mirrored: the right uses the left value");

            g.mirrorCollision = false;
            Assert.AreEqual(0.02f, g.CollisionFor(true).colliderOffset.x, 1e-6f);
            Assert.AreEqual(0.05f, g.CollisionFor(false).colliderOffset.x, 1e-6f, "per side: the right has its own");
        }

        [Test]
        public void SavedPerSideComponent_KeepsItsSidesWhenItLoads()
        {
            var g = Rig();
            g.mirrorLR = false;
            g.manualRadius = 0.07f;
            g.collisionVersion = 0; // saved before Mirror collision existed
            g.OnAfterDeserialize();
            Assert.IsFalse(g.mirrorCollision, "the per-side setup stays per side");
            Assert.AreEqual(0.07f, g.collisionRight.manualRadius, 1e-6f, "the right side starts equal to the left");
            Assert.AreEqual(1, g.collisionVersion);

            var mirrored = Rig();
            mirrored.mirrorLR = true;
            mirrored.collisionVersion = 0;
            mirrored.OnAfterDeserialize();
            Assert.IsTrue(mirrored.mirrorCollision);
        }

        [Test]
        public void Defaults_KeepTheShapeAndTheHitReceiverWhereTheyWere()
        {
            var g = Rig();
            var side = Layout(g).left;
            var approach = CollisionVolumes.Approach(g, CollisionVolumes.AvatarRoot(g));
            AssertNear(side.CenterWorld + approach * (0.5f * side.fitRadius), side.HitCenter(approach), 1e-5f, "hit center");
            Assert.AreEqual(side.touchRadius, side.HitRadius, 1e-6f, "hit radius");
            Assert.AreEqual(0.09f, side.colliderRadius, 1e-5f);
            Assert.IsFalse(side.sphere);
        }

        [Test]
        public void RightOffset_MovesOnlyTheRightSide_OutwardIsMirrored()
        {
            var g = Rig();
            g.mirrorCollision = false;
            var before = Layout(g);
            g.collisionRight.colliderOffset = new Vector3(0.05f, 0.02f, 0f); // X outward
            var after = Layout(g);

            AssertNear(before.left.CenterWorld, after.left.CenterWorld, 1e-5f, "left unchanged");
            AssertNear(before.right.CenterWorld + new Vector3(-0.05f, 0.02f, 0f), after.right.CenterWorld, 1e-4f, "right moved outward (-X) and up");
        }

        [Test]
        public void MirrorCopy_PutsTheOtherSideAtTheMirrorImage_ForPositionAndRotation()
        {
            var g = Rig();
            g.colliderOffset = new Vector3(0.03f, 0.02f, -0.01f);
            g.colliderRotation = new Vector3(10f, 20f, 30f);
            g.CopyCollision(true);
            g.mirrorCollision = false;
            var layout = Layout(g);

            Vector3 Mirror(Vector3 v) => new Vector3(-v.x, v.y, v.z);
            AssertNear(Mirror(layout.left.CenterWorld), layout.right.CenterWorld, 1e-4f, "center");
            AssertNear(Mirror(layout.left.AxisWorld), layout.right.AxisWorld, 1e-4f, "capsule axis");

            // either side can be fine-tuned afterwards, and the other keeps its value
            g.collisionRight.colliderRotation = Vector3.zero;
            Assert.AreEqual(30f, g.CollisionFor(true).colliderRotation.z, 1e-5f);
        }

        [Test]
        public void MirrorCopy_RightToLeft_CopiesTheRightValuesOntoTheLeftFields()
        {
            var g = Rig();
            g.mirrorCollision = false;
            g.collisionRight.manualRadius = 0.11f;
            g.collisionRight.hitSizeScale = 2f;
            g.CopyCollision(false);
            Assert.AreEqual(0.11f, g.manualRadius, 1e-6f);
            Assert.AreEqual(2f, g.hitSizeScale, 1e-6f);
        }

        [Test]
        public void SphereShape_ForgetsTheStretch_AndBuildsASphereCollider()
        {
            var g = Rig();
            g.gluteColliders = true;
            g.manualStretch = 1f;
            g.colliderShape = ColliderShape.Sphere;
            var side = Layout(g).left;
            Assert.IsTrue(side.sphere);
            Assert.AreEqual(2f * side.colliderRadius, side.height, 1e-6f);

            AvatarProcessor.ProcessAvatar(_avatar);
            var collider = _avatar.GetComponentsInChildren<VRCPhysBoneCollider>(true).First(c => c.name == "SF_GP_Collider_L");
            Assert.AreEqual(VRC.Dynamics.VRCPhysBoneColliderBase.ShapeType.Sphere, collider.shapeType);
        }

        [Test]
        public void PhysBoneRadius_IsPerSide_AndFollowsTheColliderWhenAsked()
        {
            var g = Rig();
            g.limitRadiusToNeighbour = false;
            g.mirrorCollision = false;
            g.radius = 0.05f;
            g.collisionRight.radius = 0.08f;
            Assert.AreEqual(0.05f, BreastLayout.PhysBoneRadius(g, true, null), 1e-6f);
            Assert.AreEqual(0.08f, BreastLayout.PhysBoneRadius(g, false, null), 1e-6f);

            g.physBoneRadiusMode = PhysBoneRadiusMode.FollowCollider;
            var layout = Layout(g);
            Assert.AreEqual(layout.left.radius, BreastLayout.PhysBoneRadius(g, true, layout.left), 1e-6f);
        }

        [Test]
        public void Build_UsesPerSideRadius_AndCurveOnlyWhenItChangesSomething()
        {
            var g = Rig();
            g.limitRadiusToNeighbour = false;
            g.mirrorCollision = false;
            g.radius = 0.05f;
            g.collisionRight.radius = 0.08f;
            g.collisionRight.radiusCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.5f));
            AvatarProcessor.ProcessAvatar(_avatar);

            var pbs = _avatar.GetComponentsInChildren<VRCPhysBone>(true).Where(p => p.parameter.StartsWith("GP/P0L") || p.parameter.StartsWith("GP/P0R")).ToList();
            var left = pbs.First(p => p.parameter == "GP/P0L");
            var right = pbs.First(p => p.parameter == "GP/P0R");
            Assert.AreEqual(0.05f, left.radius * left.rootTransform.lossyScale.x, 1e-4f);
            Assert.AreEqual(0.08f, right.radius * right.rootTransform.lossyScale.x, 1e-4f);
            Assert.IsTrue(left.radiusCurve == null || left.radiusCurve.length == 0, "a flat curve adds nothing");
            Assert.AreEqual(2, right.radiusCurve.length, "the tapered curve is passed on");
        }

        [Test]
        public void Build_HitReceiver_HasItsOwnOffsetAndSize_AndTheTouchReceiverIsUntouched()
        {
            var g = Rig();
            g.touchImpact = true;
            AvatarProcessor.ProcessAvatar(_avatar);
            var hit = Receiver("SF_GP_Hit_L");
            var touch = Receiver("SF_GP_Touch_L");
            var hitPosition = hit.transform.position;
            float hitRadius = hit.radius, touchRadius = touch.radius;
            Object.DestroyImmediate(_avatar);

            g = Rig();
            g.touchImpact = true;
            g.hitOffset = new Vector3(0f, 0.1f, 0f);
            g.hitSizeScale = 2f;
            AvatarProcessor.ProcessAvatar(_avatar);
            AssertNear(hitPosition + new Vector3(0f, 0.1f, 0f), Receiver("SF_GP_Hit_L").transform.position, 1e-3f, "hit moved up");
            Assert.AreEqual(2f * hitRadius, Receiver("SF_GP_Hit_L").radius, 1e-4f, "hit twice as big");
            Assert.AreEqual(touchRadius, Receiver("SF_GP_Touch_L").radius, 1e-5f, "touch receiver untouched");
        }

        [Test]
        public void Build_ColliderLists_HaveNoDuplicates()
        {
            var g = Rig();
            g.gluteColliders = true;
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.AreEqual(2, _avatar.GetComponentsInChildren<VRCPhysBoneCollider>(true).Count(c => c.name.StartsWith("SF_GP_Collider_")));
            foreach (var pb in _avatar.GetComponentsInChildren<VRCPhysBone>(true))
                Assert.AreEqual(pb.colliders.Count, pb.colliders.Distinct().Count(), "no collider listed twice");
        }

        // ---- the edit conversions

        [Test]
        public void MovedOffset_RoundTripsThroughTheLayout_OnBothSides()
        {
            var g = Rig();
            g.mirrorCollision = false;
            var root = CollisionVolumes.AvatarRoot(g);
            foreach (bool left in new[] { true, false })
            {
                var stored = left ? g.colliderOffset : g.collisionRight.colliderOffset;
                var side = left ? Layout(g).left : Layout(g).right;
                var delta = new Vector3(0.012f, -0.007f, 0.02f); // a world drag
                var moved = CollisionVolumes.MovedOffset(stored, root, left, delta);
                if (left) g.colliderOffset = moved; else g.collisionRight.colliderOffset = moved;
                var after = left ? Layout(g).left : Layout(g).right;
                AssertNear(side.CenterWorld + delta, after.CenterWorld, 0.001f, left ? "left" : "right");
            }
        }

        [Test]
        public void StoredRotation_RoundTripsTheHandleRotation_OnBothSides()
        {
            var g = Rig();
            var root = CollisionVolumes.AvatarRoot(g);
            var stored = new Vector3(10f, 20f, -30f);
            foreach (bool left in new[] { true, false })
            {
                var again = CollisionVolumes.StoredRotation(root, left, CollisionVolumes.HandleRotation(root, left, stored));
                AssertNear(stored, again, 0.2f, left ? "left" : "right");
            }
        }

        [Test]
        public void StretchFor_GivesTheHeightBack()
        {
            Assert.AreEqual(1f, CollisionVolumes.StretchFor(0.36f, 0.09f), 0.01f, "height = 2r(1 + stretch)");
            Assert.AreEqual(0f, CollisionVolumes.StretchFor(0.1f, 0.09f), 1e-6f, "never below a sphere");
        }

        // ---- editing at the previewed size

        /// <summary>The rig with a size blendshape "Big" on the body mesh, shown at <paramref name="weight"/> (what the preview bar sets).</summary>
        SoftformGlutes RigAt(float weight)
        {
            var g = Rig();
            var smr = _avatar.GetComponentInChildren<SkinnedMeshRenderer>();
            smr.sharedMesh.AddBlendShapeFrame("Big", 100f, new Vector3[3], null, null);
            smr.SetBlendShapeWeight(0, weight);
            g.targetMesh = smr;
            g.sizeBlendshapes.Add("Big");
            g.followBlendshapes = false;
            return g;
        }

        static SoftformRegion.ShapeAdjust Big(SoftformRegion g) => g.shapeAdjustments.Find(a => a.shape == "Big");

        [Test]
        public void SolveMath_GivesTheEditedValueAtTheShownWeight()
        {
            // additive: shown at 50 %, moved 0.02 -> the adjustment (at 100 %) grows by 0.04
            AssertNear(new Vector3(0.04f, 0f, 0f), ShapeState.SolveAdditive(Vector3.zero, new Vector3(0.02f, 0f, 0f), 0.5f), 1e-6f);
            // multiplicative: shown at 50 %, 1.2 times bigger -> adjustment 1.4 (1 + 0.4 x 0.5 = 1.2); at 100 % it is simply 1.2
            Assert.AreEqual(1.4f, ShapeState.SolveMultiplier(1f, 1.2f, 0.5f), 1e-5f);
            Assert.AreEqual(1.2f, ShapeState.SolveMultiplier(1f, 1.2f, 1f), 1e-5f);
        }

        [Test]
        public void Edit_AtFullWeight_IsStoredAsTheAdjustment_AndTheBaseIsUntouched()
        {
            var g = RigAt(100f);
            var layout = Layout(g);
            ShapeState.Move(g, true, OffsetKind.Collider, new Vector3(0.03f, 0f, 0f), layout);

            Assert.AreEqual(Vector3.zero, g.colliderOffset, "base untouched");
            AssertNear(new Vector3(0.03f, 0f, 0f), Big(g).offset, 1e-5f, "adjustment");
            AssertNear(layout.left.CenterWorld + new Vector3(0.03f, 0f, 0f), Layout(g).left.CenterWorld, 1e-4f, "collider moved at this size");
            Assert.AreEqual(layout.right.CenterWorld.x - 0.03f, Layout(g).right.CenterWorld.x, 1e-4f, "mirror on: the right side follows the same adjustment, mirrored");
        }

        [Test]
        public void Edit_AtHalfWeight_ShowsExactlyWhatWasSet()
        {
            var g = RigAt(50f);
            var before = Layout(g);
            ShapeState.Move(g, true, OffsetKind.Collider, new Vector3(0.02f, 0f, 0f), before);
            AssertNear(before.left.CenterWorld + new Vector3(0.02f, 0f, 0f), Layout(g).left.CenterWorld, 1e-4f, "at 50 % the shown collider is the edit");
            AssertNear(new Vector3(0.04f, 0f, 0f), Big(g).offset, 1e-4f, "stored for weight 100");

            ShapeState.Scale(g, true, SizeKind.Collider, 1.2f, Layout(g));
            Assert.AreEqual(before.left.colliderRadius * 1.2f, Layout(g).left.colliderRadius, 1e-4f, "size edit at 50 %");
        }

        [Test]
        public void Edit_WithEveryBlendshapeAtZero_WritesTheBase_AndKeepsNoAdjustment()
        {
            var g = RigAt(0f);
            var layout = Layout(g);
            ShapeState.Move(g, true, OffsetKind.Hit, new Vector3(0f, 0.01f, 0f), layout);
            ShapeState.Scale(g, true, SizeKind.Collider, 1.5f, layout);
            AssertNear(new Vector3(0f, 0.01f, 0f), g.hitOffset, 1e-6f);
            Assert.AreEqual(0.135f, g.manualRadius, 1e-4f, "0.09 x 1.5");
            Assert.IsEmpty(g.shapeAdjustments);
        }

        [Test]
        public void Edit_OfTheRightSide_WithMirrorCollisionOff_GoesToItsOwnAdjustment()
        {
            var g = RigAt(100f);
            g.mirrorCollision = false;
            ShapeState.Move(g, false, OffsetKind.Collider, new Vector3(0.02f, 0f, 0f), Layout(g));
            Assert.AreEqual(Vector3.zero, Big(g).offset, "the left adjustment is untouched");
            AssertNear(new Vector3(0.02f, 0f, 0f), Big(g).right.offset, 1e-5f, "the right adjustment");
        }

        [Test]
        public void ResettingAnAdjustment_RemovesIt()
        {
            var g = RigAt(100f);
            ShapeState.Move(g, true, OffsetKind.Collider, new Vector3(0.03f, 0f, 0f), Layout(g));
            ShapeState.Reset(g, "Big");
            Assert.IsEmpty(g.shapeAdjustments);
        }

        // ---- the slap (Hit) radius

        [Test]
        public void HitRadius_Explicit_IgnoresTheNeighbourCapAndContactSize_AutoKeepsTodaysRadius()
        {
            var g = Rig();
            var auto = Layout(g).left;
            Assert.AreEqual(auto.touchRadius, auto.HitRadius, 1e-6f, "0 = automatic");
            Assert.AreEqual(0.09f, auto.touchRadius, 1e-4f, "capped by the 0.2 m between the glutes");

            g.hitRadius = 0.2f;
            Assert.AreEqual(0.2f, Layout(g).left.HitRadius, 1e-5f, "explicit: not capped");
            g.hitSizeScale = 2f;
            Assert.AreEqual(0.4f, Layout(g).left.HitRadius, 1e-5f, "the size multiplier still applies on top");
        }

        [Test]
        public void HitRadius_FromTheHandleAtBase_IsAnAbsoluteRadius()
        {
            var g = Rig();
            ShapeState.Scale(g, true, SizeKind.Hit, 2f, Layout(g));
            Assert.AreEqual(0.18f, g.hitRadius, 1e-4f, "twice the automatic 0.09");
            Assert.AreEqual(0.18f, Layout(g).left.HitRadius, 1e-4f);
        }

        [Test]
        public void HitVolume_FollowsTheBlendshape_OffsetAndSize()
        {
            var g = RigAt(100f);
            g.touchImpact = true;
            var baseSide = Layout(g).left;
            g.shapeAdjustments.Add(new SoftformRegion.ShapeAdjust { shape = "Big", hitSizeScale = 2f, hitOffset = new Vector3(0f, 0.05f, 0f) });
            var shown = Layout(g).left;
            Assert.AreEqual(2f * baseSide.HitRadius, shown.HitRadius, 1e-5f);
            var approach = CollisionVolumes.Approach(g, CollisionVolumes.AvatarRoot(g));
            AssertNear(baseSide.HitCenter(approach) + new Vector3(0f, 0.05f, 0f), shown.HitCenter(approach), 1e-4f);
        }

        [Test]
        public void SavedAdjustment_WithOnlyOffsetAndSize_BehavesAsBefore()
        {
            var g = RigAt(50f);
            var plain = Layout(g).left.colliderRadius;
            g.shapeAdjustments.Add(new SoftformRegion.ShapeAdjust { shape = "Big", sizeScale = 1.2f }); // no new fields set
            Assert.AreEqual(plain * Mathf.Lerp(1f, 1.2f, 0.5f), Layout(g).left.colliderRadius, 1e-5f);
        }

        // ---- the touch contact

        [Test]
        public void TouchRadius_Auto_IsTodaysRadius_Explicit_IgnoresTheNeighbourCapAndContactSize()
        {
            var g = Rig();
            var auto = Layout(g).left;
            Assert.AreEqual(auto.touchRadius, auto.TouchVolumeRadius, 1e-6f, "0 = automatic");

            g.touchRadius = 0.2f;
            Assert.AreEqual(0.2f, Layout(g).left.TouchVolumeRadius, 1e-5f, "explicit: not capped");
            Assert.AreEqual(auto.HitRadius, Layout(g).left.HitRadius, 1e-6f, "the automatic Hit radius does not follow the Touch radius");
        }

        [Test]
        public void TouchRadius_FromTheHandleAtBase_IsAnAbsoluteRadius()
        {
            var g = Rig();
            ShapeState.Scale(g, true, SizeKind.Touch, 2f, Layout(g));
            Assert.AreEqual(0.18f, g.touchRadius, 1e-4f, "twice the automatic 0.09");
            Assert.AreEqual(0.18f, Layout(g).left.TouchVolumeRadius, 1e-4f);
        }

        [Test]
        public void TouchContact_AtFullWeight_IsStoredAsTheAdjustment_AndTheBaseIsUntouched()
        {
            var g = RigAt(100f);
            var before = Layout(g).left;
            var approach = CollisionVolumes.Approach(g, CollisionVolumes.AvatarRoot(g));
            ShapeState.Move(g, true, OffsetKind.Touch, new Vector3(0f, 0.03f, 0f), Layout(g));
            ShapeState.Scale(g, true, SizeKind.Touch, 1.5f, Layout(g));
            Assert.AreEqual(Vector3.zero, g.touchOffset, "base offset untouched");
            Assert.AreEqual(0f, g.touchRadius, "base radius untouched");
            AssertNear(new Vector3(0f, 0.03f, 0f), Big(g).touchOffset, 1e-5f, "stored as the adjustment");
            Assert.AreEqual(1.5f, Big(g).touchSizeScale, 1e-4f);
            var shown = Layout(g).left;
            AssertNear(before.TouchCenter(approach) + new Vector3(0f, 0.03f, 0f), shown.TouchCenter(approach), 1e-4f, "shown at the edited place");
            Assert.AreEqual(1.5f * before.TouchVolumeRadius, shown.TouchVolumeRadius, 1e-4f, "shown at the edited size");
        }

        [Test]
        public void TouchContact_AtHalfWeight_ShowsExactlyWhatWasSet()
        {
            var g = RigAt(50f);
            var before = Layout(g).left;
            ShapeState.Scale(g, true, SizeKind.Touch, 1.2f, Layout(g));
            Assert.AreEqual(1.2f * before.TouchVolumeRadius, Layout(g).left.TouchVolumeRadius, 1e-4f);
        }

        // ---- custom colliders

        [Test]
        public void CustomColliders_BecomeWorldVolumes_SkipOutsideOnes_AndKnowTheOtherModuleThatUsesThem()
        {
            var g = Rig();
            var holder = Child(_avatar.transform, "Holder", new Vector3(0f, 1f, 0f));
            holder.localScale = Vector3.one * 2f;
            var sphere = holder.gameObject.AddComponent<VRCPhysBoneCollider>();
            sphere.shapeType = VRCPhysBoneColliderBase.ShapeType.Sphere;
            sphere.radius = 0.05f;
            sphere.position = new Vector3(0.1f, 0f, 0f);
            sphere.rotation = Quaternion.identity;
            var capsule = Child(_avatar.transform, "Capsule", Vector3.zero).gameObject.AddComponent<VRCPhysBoneCollider>();
            capsule.shapeType = VRCPhysBoneColliderBase.ShapeType.Capsule;
            capsule.radius = 0.1f;
            capsule.height = 0.5f;
            capsule.position = Vector3.zero;
            capsule.rotation = Quaternion.identity;
            var outsideObject = new GameObject("OtherAvatarCollider");
            try
            {
                g.customColliders.AddRange(new VRCPhysBoneColliderBase[] { sphere, capsule, outsideObject.AddComponent<VRCPhysBoneCollider>() });
                var customs = CollisionVolumes.Collect(g).Where(v => v.kind == VolumeKind.Custom).ToList();

                Assert.AreEqual(2, customs.Count, "the collider outside the avatar is not drawn");
                AssertNear(new Vector3(0.2f, 1f, 0f), customs[0].center, 1e-4f, "center follows the parent's scale");
                Assert.AreEqual(0.1f, customs[0].radius, 1e-5f, "radius follows the parent's scale");
                Assert.AreEqual(0.5f, customs[1].height, 1e-5f);
                Assert.IsFalse(customs[0].Is(customs[1]), "two customs are two selections");

                var other = Child(_avatar.transform, "OtherModule", Vector3.zero).gameObject.AddComponent<SoftformGlutes>();
                other.customColliders.Add(capsule);
                Assert.AreSame(other, CollisionVolumes.OtherUser(customs[1]), "the capsule is listed by both");
                Assert.IsNull(CollisionVolumes.OtherUser(customs[0]), "the sphere is only in this module");
            }
            finally { Object.DestroyImmediate(outsideObject); }
        }

        [Test]
        public void CustomColliders_SideKeyReadsLeftAndRightNames()
        {
            foreach (var pair in new[] { ("Arm L", "Arm R"), ("UpperArm.L", "UpperArm.R"), ("LeftHand", "RightHand"), ("arm_left", "arm_right") })
            {
                Assert.IsTrue(CustomColliders.SideKey(pair.Item1, out string kl, out bool l), pair.Item1);
                Assert.IsTrue(CustomColliders.SideKey(pair.Item2, out string kr, out bool r), pair.Item2);
                Assert.AreEqual(kl, kr, $"{pair.Item1} and {pair.Item2} share a key");
                Assert.IsTrue(l && !r, "left is the first one");
            }
            CustomColliders.SideKey("Arm L", out string armL, out _);
            CustomColliders.SideKey("Leg R", out string legR, out _);
            Assert.AreNotEqual(armL, legR, "different parts do not pair");
            Assert.IsFalse(CustomColliders.SideKey("Collar", out _, out _), "letters next to the l are not a side");
        }

        [Test]
        public void CustomColliders_MirrorFindsTheOtherSide_AndNothingWhenAmbiguous()
        {
            var g = Rig();
            VRCPhysBoneCollider Make(string name) => Child(_avatar.transform, name, Vector3.zero).gameObject.AddComponent<VRCPhysBoneCollider>();
            var armL = Make("Arm L");
            var armR = Make("Arm R");
            var legR = Make("Leg R");
            var collar = Make("Collar");
            g.customColliders.AddRange(new VRCPhysBoneColliderBase[] { armL, armR, legR, collar });

            Assert.AreSame(armR, CustomColliders.Mirror(g, armL));
            Assert.AreSame(armL, CustomColliders.Mirror(g, armR));
            Assert.IsNull(CustomColliders.Mirror(g, legR), "no Leg L");
            Assert.IsNull(CustomColliders.Mirror(g, collar), "no side in the name");

            g.customColliders.Add(Make("Arm R"));
            Assert.IsNull(CustomColliders.Mirror(g, armL), "two Arm R: which one is not known");
        }

        [Test]
        public void MirrorPointAndRotation_ReflectAcrossTheAvatarCenterPlane()
        {
            Rig();
            var root = _avatar.transform;
            AssertNear(new Vector3(-0.2f, 1f, 0f), CollisionVolumes.MirrorPoint(root, new Vector3(0.2f, 1f, 0f)), 1e-5f);

            var tilted = CollisionVolumes.MirrorRotation(root, Quaternion.Euler(0f, 0f, -30f)) * Vector3.up; // up tilted toward +X
            AssertNear(new Vector3(-0.5f, Mathf.Cos(30f * Mathf.Deg2Rad), 0f), tilted, 1e-4f, "tilted toward -X after the mirror");

            root.rotation = Quaternion.Euler(0f, 90f, 0f); // the avatar's X axis is now world -Z
            AssertNear(new Vector3(0f, 1f, -0.3f), CollisionVolumes.MirrorPoint(root, new Vector3(0f, 1f, 0.3f)), 1e-5f, "the mirror follows the avatar's own frame");
        }

        [Test]
        public void CustomCollidersList_Place_FillsEmptySlots_ThenAppends_AndReplacesTheRowDroppedOn()
        {
            var a = new GameObject("A");
            var b = new GameObject("B");
            var c = new GameObject("C");
            try
            {
                CollectionAssert.AreEqual(new Object[] { a, b, c }, CustomCollidersList.Place(new Object[] { a, null, null }, new Object[] { b, c }, -1, out int s1));
                Assert.AreEqual(0, s1);
                CollectionAssert.AreEqual(new Object[] { a, b, c }, CustomCollidersList.Place(new Object[] { null, null }, new Object[] { a, b, c }, -1, out _), "empty slots first, then one more row");
                CollectionAssert.AreEqual(new Object[] { c, b }, CustomCollidersList.Place(new Object[] { a, b }, new Object[] { c }, 0, out _), "a drop on a used row replaces it");
                CollectionAssert.AreEqual(new Object[] { a, c }, CustomCollidersList.Place(new Object[] { a, null }, new Object[] { c }, 1, out _), "a drop on an empty row fills it");
                CollectionAssert.AreEqual(new Object[] { a }, CustomCollidersList.Place(new Object[] { a }, new Object[] { a }, -1, out int s2));
                Assert.AreEqual(1, s2, "already listed: skipped and counted");
                CollectionAssert.AreEqual(new Object[] { a }, CustomCollidersList.Place(new Object[] { a }, new Object[] { a }, 0, out int s3), "back on its own row: nothing changes");
                Assert.AreEqual(0, s3);
            }
            finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); Object.DestroyImmediate(c); }
        }

        // ---- the probe

        [Test]
        public void Probe_CenteredHitOverlapsTheHit_NearMissDoesNot_AndTheOppositeSideIsNotReached()
        {
            var g = Rig();
            g.touchImpact = true;
            CollisionProbe.Radius = 0.04f;
            CollisionProbe.Target = 0;

            Assert.IsTrue(CollisionProbe.Place(g, true, false));
            Assert.IsTrue(CollisionProbe.Overlaps(g).Any(h => h.volume.kind == VolumeKind.Hit && h.volume.left), "centered hit");

            Assert.IsTrue(CollisionProbe.Place(g, true, true));
            Assert.IsFalse(CollisionProbe.Overlaps(g).Any(h => h.volume.kind == VolumeKind.Hit), "near miss");

            Assert.IsFalse(CollisionProbe.Opposite(g, true).Value.reaches, "the 0.2 m apart glutes do not share a hit");
            g.hitSizeScale = 4f;
            Assert.IsTrue(CollisionProbe.Opposite(g, true).Value.reaches, "an oversized Hit volume reaches the other side");
        }

        [Test]
        public void Probe_ChecksTheOtherModuleOnTheSameAvatar()
        {
            var g = Rig();
            var chest = Child(_avatar.transform, "Chest", new Vector3(0f, 1.2f, 0f));
            var l = Child(chest, "Breast_L", new Vector3(0.1f, 0f, 0f));
            var r = Child(chest, "Breast_R", new Vector3(-0.1f, 0f, 0f));
            Child(l, "Tip_L", new Vector3(0f, 0.05f, 0f));
            Child(r, "Tip_R", new Vector3(0f, 0.05f, 0f));
            var breast = Child(_avatar.transform, "SoftformBreast", Vector3.zero).gameObject.AddComponent<SoftformBreast>();
            breast.leftBase = l;
            breast.rightBase = r;

            CollisionProbe.Position = l.position;
            CollisionProbe.Target = 0;
            Assert.IsFalse(CollisionProbe.Overlaps(g).Any(h => h.volume.region == breast), "this module only");
            CollisionProbe.Target = 1;
            Assert.IsTrue(CollisionProbe.Overlaps(g).All(h => h.volume.region == breast) && CollisionProbe.Overlaps(g).Count > 0, "the other module only");
            CollisionProbe.Target = 0;
        }

        VRCContactReceiver Receiver(string name) => _avatar.GetComponentsInChildren<VRCContactReceiver>(true).First(c => c.name == name);
    }
}
