using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Softform.Core;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDKBase.Validation.Performance;

namespace Softform.Tests
{
    public class BreastModuleTests
    {
        readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned) if (go) Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        GameObject Spawn(string name, Transform parent = null, Vector3? pos = null)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos ?? Vector3.zero;
            return go;
        }

        // chest with Breast_L / Breast_R, each with one child, and a SoftformBreast pointing at them
        SoftformBreast Rig(out Transform chest, out Transform left, out Transform right)
        {
            chest = Spawn("Chest").transform;
            left = Spawn("Breast_L", chest, new Vector3(0.1f, 0f, 0f)).transform;
            right = Spawn("Breast_R", chest, new Vector3(-0.1f, 0f, 0f)).transform;
            Spawn("Tip_L", left, new Vector3(0f, 0.05f, 0f));
            Spawn("Tip_R", right, new Vector3(0f, 0.05f, 0f));
            var b = Spawn("Softform").AddComponent<SoftformBreast>();
            b.leftBase = left;
            b.rightBase = right;
            return b;
        }

        [Test]
        public void RankOf_LimitValueKeepsItsRank()
        {
            Assert.AreEqual(PerformanceRating.Excellent, PerfCounter.RankOf(4, 4, 8, 16, 32));
            Assert.AreEqual(PerformanceRating.Good, PerfCounter.RankOf(5, 4, 8, 16, 32));
            Assert.AreEqual(PerformanceRating.Poor, PerfCounter.RankOf(32, 4, 8, 16, 32));
            Assert.AreEqual(PerformanceRating.VeryPoor, PerfCounter.RankOf(33, 4, 8, 16, 32));
        }

        [Test]
        public void Compute_DefaultSinglePresetWithGravityOff()
        {
            var b = Rig(out _, out _, out _);
            b.gravityMode = GravityMode.Off;
            b.touchOthers = b.touchSelf = TouchMode.Off;
            var s = PerfCounter.Compute(b);
            Assert.AreEqual(2, s.physBones);       // one preset, one PhysBone per side
            Assert.AreEqual(4, s.transforms);      // 2 + 2 proxies
            Assert.AreEqual(2, s.constraints);     // one per side
            Assert.AreEqual(1, s.syncedBits);      // BP/On only: the preset is chosen in the component
            Assert.AreEqual(0, s.contacts);
        }

        [Test]
        public void Compute_PlumbWithSplay_AndAngleIsTheDefault()
        {
            var b = Rig(out _, out _, out _);      // defaults: Angle, splay, side receivers, touch others + self always on
            Assert.AreEqual(GravityMode.Angle, b.gravityMode);
            b.gravityMode = GravityMode.Plumb;
            var s = PerfCounter.Compute(b);
            Assert.AreEqual(3, s.physBones);       // 1 preset x 2 sides + plumb
            Assert.AreEqual(6, s.transforms);      // 4 proxies + plumb root and tip
            Assert.AreEqual(7, s.contacts);        // sender + Front, Back, Side_L, Side_R + 2 touch receivers (shared by both audiences)
            Assert.AreEqual(4, s.syncedBits);      // On + Gravity + TouchOthers + TouchSelf
        }

        [Test]
        public void Compute_TouchAudiencesShareReceiversAndCostOneBitEachInTheMenu()
        {
            var b = Rig(out _, out _, out _);
            b.gravityMode = GravityMode.Off;
            b.touchOthers = b.touchSelf = TouchMode.Off;
            var off = PerfCounter.Compute(b);
            b.touchOthers = TouchMode.Menu;
            var others = PerfCounter.Compute(b);
            Assert.AreEqual(2, others.contacts - off.contacts);     // one receiver per side
            Assert.AreEqual(1, others.syncedBits - off.syncedBits); // BP/TouchOthers
            b.touchSelf = TouchMode.Menu;
            var both = PerfCounter.Compute(b);
            Assert.AreEqual(others.contacts, both.contacts);        // the same receivers hear both audiences
            Assert.AreEqual(2, both.syncedBits - off.syncedBits);   // + BP/TouchSelf
            b.touchOthers = b.touchSelf = TouchMode.Always;
            var always = PerfCounter.Compute(b);
            Assert.AreEqual(both.contacts, always.contacts);
            Assert.AreEqual(off.syncedBits, always.syncedBits);     // Always is not synced and not in the radial
        }

        [Test]
        public void Plan_TouchOffForBothAudiencesBuildsNothing()
        {
            var b = Rig(out _, out _, out _);
            b.touchTop = b.touchImpact = b.touchMutual = true;
            b.touchOthers = b.touchSelf = TouchMode.Off;
            var plan = BreastPlan.Create(b, out _);
            Assert.IsFalse(plan.touch || plan.touchTop || plan.touchImpact || plan.touchMutual);
            b.touchSelf = TouchMode.Menu;                    // own hands only: no mutual (it listens to other avatars)
            plan = BreastPlan.Create(b, out _);
            Assert.IsTrue(plan.touch && plan.touchTop && plan.touchImpact);
            Assert.IsFalse(plan.touchMutual);
        }

        [Test]
        public void AudienceGate_PicksTheToggleBySenderType()
        {
            var tree = EffectGroup.AudienceGate("raw", "raw_Gated", "raw_SenderType", null, "BP/TouchOthers", "BP/TouchSelf");
            Assert.AreEqual(BlendTreeType.Direct, tree.blendType);
            Assert.AreEqual("raw", tree.children[0].directBlendParameter);          // weighted by the raw contact value
            var bySender = (BlendTree)tree.children[0].motion;
            Assert.AreEqual("raw_SenderType", bySender.blendParameter);
            Assert.AreEqual(5, bySender.children.Length);                          // none, self, other avatar, world, item
            Assert.AreEqual("BP/TouchOthers", ((BlendTree)bySender.children[0].motion).blendParameter);
            Assert.AreEqual("BP/TouchSelf", ((BlendTree)bySender.children[1].motion).blendParameter);
            Assert.AreEqual("BP/TouchOthers", ((BlendTree)bySender.children[2].motion).blendParameter);

            // an audience that is always on has no toggle: a constant "1" clip instead of a tree
            var always = (BlendTree)EffectGroup.AudienceGate("raw", "raw_Gated", "raw_SenderType", null, null, "BP/TouchSelf").children[0].motion;
            Assert.IsInstanceOf<AnimationClip>(always.children[0].motion);
        }

        [Test]
        public void Compute_HandCollidersAddCollisionChecks()
        {
            var b = Rig(out _, out _, out _);
            b.gravityMode = GravityMode.Off;
            b.breastColliders = false;
            Assert.AreEqual(0, PerfCounter.Compute(b).collisionChecks); // no hand colliders found
            b.handColliders.Add(Spawn("HandCollider").AddComponent<VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBoneCollider>());
            b.handColliders.Add(Spawn("FingerCollider").AddComponent<VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBoneCollider>());
            Assert.AreEqual(8, PerfCounter.Compute(b).collisionChecks); // 4 proxies x 2 colliders
        }

        [Test]
        public void Compute_CustomCollidersAddCollisionChecks()
        {
            var b = Rig(out _, out _, out _);
            b.gravityMode = GravityMode.Off;
            b.breastColliders = false;
            var custom = Spawn("Custom").AddComponent<VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBoneCollider>();
            b.customColliders.Add(custom);
            b.customColliders.Add(custom); // listed twice, counted once
            Assert.AreEqual(4, PerfCounter.Compute(b).collisionChecks); // 4 proxies x 1 collider
        }

        [Test]
        public void Compute_TouchExtrasCostContactsAndStayOffByDefault()
        {
            var b = Rig(out _, out _, out _);
            var baseline = PerfCounter.Compute(b);
            Assert.AreEqual(2, baseline.contacts); // default (Angle gravity, no contacts): 2 touch receivers

            b.touchTop = true;
            Assert.AreEqual(baseline.contacts + 2, PerfCounter.Compute(b).contacts);
            b.touchImpact = true;
            Assert.AreEqual(baseline.contacts + 4, PerfCounter.Compute(b).contacts);
            b.touchMutual = true;
            Assert.AreEqual(baseline.contacts + 7, PerfCounter.Compute(b).contacts); // 2 receivers + the chest sender
            Assert.AreEqual(baseline.syncedBits, PerfCounter.Compute(b).syncedBits);   // none of them is synced

            b.touchOthers = b.touchSelf = TouchMode.Off; // the extras need an audience
            Assert.AreEqual(baseline.contacts - 2, PerfCounter.Compute(b).contacts); // no touch receivers, and no extras either
            var plan = BreastPlan.Create(b, out _);
            Assert.IsFalse(plan.touchTop || plan.touchImpact || plan.touchMutual);
        }

        [Test]
        public void KickDelta_ShovesTowardTheBodyInTheParentsSpace()
        {
            var parent = Spawn("KickParent");
            parent.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            parent.transform.localScale = Vector3.one * 2f;
            var root = Spawn("KickRoot", parent.transform);
            var delta = TouchBuilder.KickDelta(root.transform, Vector3.back, 0.1f);
            Assert.AreEqual(0.05f, delta.magnitude, 1e-5f);                                   // 0.1 m in the world, half in a parent scaled x2
            Assert.AreEqual(0f, Vector3.Distance(parent.transform.TransformVector(delta), Vector3.back * 0.1f), 1e-5f);
            Assert.AreEqual(Vector3.zero, TouchBuilder.KickDelta(root.transform, Vector3.back, 0f));
        }

        [Test]
        public void SlapBounce_DefaultsToHalfAndBuildsNothingWithoutImpactOrAmount()
        {
            var b = Rig(out _, out _, out _);
            Assert.AreEqual(0.5f, b.slapBounce);
            var off = BreastPlan.Create(b, out _);                      // Impact is off by default
            Assert.IsNull(SlapFxBuilder.Bounce(off, null, null, RegionNames.Breast, 0.5f, null, null, Vector3.right));
            b.touchImpact = true;
            var on = BreastPlan.Create(b, out _);
            Assert.IsNull(SlapFxBuilder.Bounce(on, null, null, RegionNames.Breast, 0f, null, null, Vector3.right)); // bounce 0 = off
        }

        [Test]
        public void Compute_AllowOthersGrabDoublesTheChainSetsAndAddsOneBit()
        {
            var b = Rig(out _, out _, out _);
            b.gravityMode = GravityMode.Off;
            var off = PerfCounter.Compute(b);
            b.allowOthersGrab = true;
            var on = PerfCounter.Compute(b);
            Assert.AreEqual(off.physBones * 2, on.physBones);
            Assert.AreEqual(off.transforms * 2, on.transforms);
            Assert.AreEqual(off.collisionChecks * 2, on.collisionChecks);
            Assert.AreEqual(off.syncedBits + 1, on.syncedBits); // BP/GrabOthers
            Assert.AreEqual(2, BreastPlan.Create(b, out _).VirtualPresetCount); // the preset and its grab variant
        }

        [Test]
        public void Compute_BreastCollidersAreTwoAndEachProxyChecksTheOtherBreast()
        {
            var b = Rig(out _, out _, out _);
            b.gravityMode = GravityMode.Off;
            b.breastColliders = true; // off by default
            var s = PerfCounter.Compute(b);
            Assert.AreEqual(2, s.colliders);                // one capsule per breast
            Assert.AreEqual(4, s.collisionChecks);          // 4 proxies x the other breast's collider
            b.breastColliders = false;
            Assert.AreEqual(0, PerfCounter.Compute(b).colliders);
        }

        [Test]
        public void Compute_FloorPlaneIsOneColliderAndEachProxyChecksIt()
        {
            var b = Rig(out _, out _, out _);
            b.gravityMode = GravityMode.Off;
            b.breastColliders = false;
            b.floorPlane = true; // off by default
            var s = PerfCounter.Compute(b);
            Assert.AreEqual(1, s.colliders);
            Assert.AreEqual(4, s.collisionChecks); // 4 proxies x the floor
            b.floorPlane = false;
            Assert.AreEqual(0, PerfCounter.Compute(b).colliders);
        }

        [Test]
        public void BreastLayout_LimitRadiusNeverReachesTheOtherBreast()
        {
            Assert.AreEqual(0.045f, BreastLayout.LimitRadius(0.08f, 0.10f), 1e-6f); // clamped to 0.45 x distance
            Assert.AreEqual(0.03f, BreastLayout.LimitRadius(0.03f, 0.10f), 1e-6f);  // already smaller: untouched
            Assert.AreEqual(0.08f, BreastLayout.LimitRadius(0.08f, 0f), 1e-6f);     // single side: no neighbour to avoid
        }

        [Test]
        public void HandColliders_ManualListWins()
        {
            var b = Rig(out _, out _, out _);
            var manual = Spawn("Manual").AddComponent<VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBoneCollider>();
            b.handColliders.Add(manual);
            var found = HandColliders.Resolve(b);
            Assert.AreEqual(1, found.Count);
            Assert.AreSame(manual, found[0]);
            Assert.AreEqual(0, HandColliders.Resolve(Rig(out _, out _, out _)).Count); // nothing to detect without a humanoid avatar
        }

        [Test]
        public void PostureLayout_DominantAxisAndAxisScale()
        {
            Assert.AreEqual(0, PostureLayout.DominantAxis(new Vector3(-0.9f, 0.3f, 0.1f)));
            Assert.AreEqual(1, PostureLayout.DominantAxis(new Vector3(0.1f, -0.8f, 0.2f)));
            Assert.AreEqual(2, PostureLayout.DominantAxis(new Vector3(0.2f, 0.1f, 0.7f)));
            foreach (int axis in new[] { 0, 1, 2 })
            {
                var v = PostureLayout.VolumeScaleOnAxis(axis, 0.8f);
                Assert.AreEqual(1f, v.x * v.y * v.z, 1e-5f);
                Assert.AreEqual(0.8f, v[axis], 1e-6f);
            }
        }

        [Test]
        public void BreastFit_SphereShellRecoversRadiusAndCenter()
        {
            var center = new Vector3(0.1f, 0.2f, 0.3f);
            var points = new List<Vector3>();
            const int n = 400;
            for (int i = 0; i < n; i++) // Fibonacci sphere: evenly spread points on a shell of radius 0.05
            {
                float y = 1f - 2f * (i + 0.5f) / n;
                float r = Mathf.Sqrt(1f - y * y);
                float phi = i * 2.399963f;
                points.Add(center + 0.05f * new Vector3(Mathf.Cos(phi) * r, y, Mathf.Sin(phi) * r));
            }
            var fit = BreastFit.FitCapsule(points, null);
            Assert.IsTrue(fit.valid);
            Assert.AreEqual(0.05f, fit.radius, 0.003f);
            Assert.AreEqual(0.10f, fit.length, 0.004f);
            Assert.Less(Vector3.Distance(center, fit.center), 0.003f);
        }

        [Test]
        public void BreastFit_CylinderRecoversAxisRadiusAndLength()
        {
            var points = new List<Vector3>();
            for (int i = 0; i < 24; i++)
                for (int j = 0; j <= 20; j++)
                {
                    float angle = i * Mathf.PI * 2f / 24f;
                    points.Add(new Vector3(0.03f * Mathf.Cos(angle), -0.06f + 0.006f * j, 0.03f * Mathf.Sin(angle)));
                }
            var fit = BreastFit.FitCapsule(points, null);
            Assert.IsTrue(fit.valid);
            Assert.Greater(Mathf.Abs(Vector3.Dot(fit.axis, Vector3.up)), 0.99f);
            Assert.AreEqual(0.03f, fit.radius, 0.001f);
            Assert.AreEqual(0.12f, fit.length, 0.005f);
        }

        [Test]
        public void BreastFit_TooFewPointsIsInvalid()
        {
            Assert.IsFalse(BreastFit.FitCapsule(new List<Vector3> { Vector3.zero, Vector3.one }, null).valid);
        }

        [Test]
        public void BreastFit_LerpInterpolatesAndFlipsOppositeAxes()
        {
            var a = new CapsuleFit { valid = true, center = Vector3.zero, axis = Vector3.up, radius = 0.04f, length = 0.10f, count = 100 };
            var b = new CapsuleFit { valid = true, center = new Vector3(0f, 0.02f, 0f), axis = Vector3.down, radius = 0.08f, length = 0.20f, count = 80 };
            var mid = BreastFit.Lerp(a, b, 0.5f);
            Assert.AreEqual(0.06f, mid.radius, 1e-6f);
            Assert.AreEqual(0.15f, mid.length, 1e-6f);
            Assert.AreEqual(0.01f, mid.center.y, 1e-6f);
            Assert.AreEqual(1f, Vector3.Dot(mid.axis, Vector3.up), 1e-5f); // the opposite axis was flipped, not averaged to zero
        }

        static List<SizeKey> SizeKeys() => new List<SizeKey>
        {
            new SizeKey { parameter = 0f, weights = new Dictionary<string, float> { ["Breast -"] = 100f, ["Breast +"] = 0f } },
            new SizeKey { parameter = 0.5f, weights = new Dictionary<string, float> { ["Breast -"] = 0f, ["Breast +"] = 0f } },
            new SizeKey { parameter = 1f, weights = new Dictionary<string, float> { ["Breast -"] = 0f, ["Breast +"] = 100f } },
        };

        [Test]
        public void SizeSource_EvaluateIsPiecewiseLinearAndClamped()
        {
            var keys = SizeKeys();
            Assert.AreEqual(100f, SizeSource.Evaluate(keys, 0f)["Breast -"], 1e-4f);
            Assert.AreEqual(50f, SizeSource.Evaluate(keys, 0.25f)["Breast -"], 1e-4f);
            Assert.AreEqual(0f, SizeSource.Evaluate(keys, 0.5f)["Breast -"], 1e-4f);
            Assert.AreEqual(25f, SizeSource.Evaluate(keys, 0.75f)["Breast +"], 1e-4f);
            Assert.AreEqual(100f, SizeSource.Evaluate(keys, 2f)["Breast +"], 1e-4f);  // above the last key
            Assert.AreEqual(100f, SizeSource.Evaluate(keys, -1f)["Breast -"], 1e-4f); // below the first key
        }

        [Test]
        public void SizeGravity_FactorsAreRelativeToTheLargestMultiplier()
        {
            var g = SizeGravity.Compute("BoobaSize", 0f, 1f, 0.5f, 0.6f, 1.5f);
            Assert.AreEqual(1.5f, g.amountScale, 1e-6f);
            CollectionAssert.AreEqual(new[] { 0f, 0.5f, 1f }, g.thresholds);
            Assert.AreEqual(0.6f / 1.5f, g.factors[0], 1e-6f);
            Assert.AreEqual(1f / 1.5f, g.factors[1], 1e-6f); // neutral size = the configured amounts
            Assert.AreEqual(1f, g.factors[2], 1e-6f);
            Assert.AreEqual(1f / 1.5f, g.DefaultFactor, 1e-6f);
        }

        [Test]
        public void SizeGravity_NeutralAtAnEndAndNoChangeCases()
        {
            var g = SizeGravity.Compute("p", 0f, 1f, 0f, 0.2f, 0.8f); // loads at the smallest size
            Assert.AreEqual(2, g.thresholds.Length);
            Assert.AreEqual(1f, g.factors[0], 1e-6f);
            Assert.AreEqual(0.8f, g.factors[1], 1e-6f);
            Assert.IsNull(SizeGravity.Compute("p", 0f, 1f, 0.5f, 1f, 1f)); // both multipliers 1: nothing to animate
            Assert.IsNull(SizeGravity.Compute("p", 0.5f, 0.5f, 0.5f, 0.5f, 1.5f)); // no range
        }

        [Test]
        public void SizeSource_SegmentFindsTheKeyInterval()
        {
            var p = new[] { 0f, 0.5f, 1f };
            SizeSource.Segment(p, 0.75f, out int lower, out float t);
            Assert.AreEqual(1, lower);
            Assert.AreEqual(0.5f, t, 1e-6f);
            SizeSource.Segment(p, 5f, out lower, out t);
            Assert.AreEqual(1, lower);
            Assert.AreEqual(1f, t, 1e-6f);
        }

        [Test]
        public void EffectGroup_AsymSmoothPicksAttackAboveAndReleaseBelow()
        {
            var def = new SmoothDef { input = "in", output = "out", attack = 0.25f, release = 0.08f };
            var motions = EffectGroup.AsymSmooth(def);
            Assert.AreEqual(3, motions.Length);                       // diff, rate, smooth

            var rate = (UnityEditor.Animations.BlendTree)motions[1];
            Assert.AreEqual(def.DiffParam, rate.blendParameter);
            float ValueOf(int child) => AnimationUtility.GetEditorCurve((AnimationClip)rate.children[child].motion,
                EditorCurveBinding.FloatCurve("", typeof(Animator), def.FactorParam)).keys[0].value;
            Assert.AreEqual(0.08f, ValueOf(0), 1e-6f);                // input below output: release
            Assert.AreEqual(0.25f, ValueOf(3), 1e-6f);                // input above output: attack
            Assert.Less(rate.children[1].threshold, 0f);
            Assert.Greater(rate.children[2].threshold, 0f);

            var smooth = (UnityEditor.Animations.BlendTree)motions[2];
            Assert.AreEqual(def.FactorParam, smooth.blendParameter);  // the factor chosen by the rate tree drives the smoothing
        }

        [Test]
        public void AngleWeights_AreZeroInTheDeadZone_AndRiseLinearlyToTheEnds()
        {
            float dead = PostureLayout.AngleDeadZone;
            Assert.AreEqual((0f, 0f), PostureLayout.AngleWeights(0.5f), "standing");
            Assert.AreEqual(0f, PostureLayout.AngleWeights(0.5f + dead).positive, 1e-5f, "edge of the dead zone");
            Assert.AreEqual(0f, PostureLayout.AngleWeights(0.5f - dead).negative, 1e-5f);
            Assert.AreEqual((1f, 0f), PostureLayout.AngleWeights(1f), "positive posture");
            Assert.AreEqual((0f, 1f), PostureLayout.AngleWeights(0f), "negative posture");
            var mid = PostureLayout.AngleWeights(0.5f + dead + 0.5f * (0.5f - dead));
            Assert.AreEqual(0.5f, mid.positive, 1e-5f, "halfway between the dead zone and the end");
            Assert.AreEqual(0f, mid.negative, "never both above 0");
        }

        [Test]
        public void Compute_AngleModeHasNoGravityContacts_AndOnePhysBonePerAxis()
        {
            var b = Rig(out _, out _, out _);
            b.gravityMode = GravityMode.Angle;
            b.touchOthers = b.touchSelf = TouchMode.Off;
            var s = PerfCounter.Compute(b);
            Assert.AreEqual(0, s.contacts);
            Assert.AreEqual(4, s.physBones);       // 2 sides + front/back + left/right
            Assert.AreEqual(8, s.transforms);      // 4 proxies + 2 PhysBones x root and tip
            Assert.AreEqual(2, s.syncedBits);      // On + Gravity, as the other gravity modes
            b.sideReceivers = false;
            s = PerfCounter.Compute(b);
            Assert.AreEqual(3, s.physBones);
            Assert.AreEqual(6, s.transforms);
        }

        [Test]
        public void Plan_AngleModeHasPostureAndSplay_ButNoReceivers()
        {
            var b = Rig(out _, out _, out _);
            b.gravityMode = GravityMode.Angle;
            var plan = BreastPlan.Create(b, out _);
            Assert.IsTrue(plan.HasPosture);
            Assert.IsFalse(plan.Plumb);
            Assert.IsTrue(plan.splay);
            Assert.AreEqual(0, plan.ReceiverCount);
        }

        [Test]
        public void Compute_UprightOnlyHasNoSensors()
        {
            var b = Rig(out _, out _, out _);
            b.gravityMode = GravityMode.UprightOnly;
            b.touchOthers = b.touchSelf = TouchMode.Off;
            var s = PerfCounter.Compute(b);
            Assert.AreEqual(2, s.physBones);       // one PhysBone per side
            Assert.AreEqual(0, s.contacts);
            Assert.AreEqual(2, s.syncedBits);      // On + Gravity
        }

        [Test]
        public void Plan_TwoSidesAlwaysGetOnePhysBonePerSide()
        {
            var b = Rig(out _, out _, out _);
            var plan = BreastPlan.Create(b, out _);
            Assert.IsTrue(plan.splay);
            Assert.IsTrue(plan.splitSides);
            b.splayAngle = 0f;
            plan = BreastPlan.Create(b, out _);
            Assert.IsFalse(plan.splay);
            Assert.IsTrue(plan.splitSides);                    // still one per side: a grab on one breast must not move the other

            b.rightBase = null;                                // a lone side has nothing to separate and no breast collider
            plan = BreastPlan.Create(b, out _);
            Assert.IsFalse(plan.splitSides);
            Assert.IsFalse(plan.breastColliders);
        }

        [Test]
        public void Compute_PerSideValuesStillOnePhysBonePerSide()
        {
            var b = Rig(out _, out _, out _);
            b.gravityMode = GravityMode.Off;
            b.mirrorLR = false;
            b.presetRight.pull = 0.9f;             // the sides differ, but every preset is already split
            var s = PerfCounter.Compute(b);
            Assert.AreEqual(2, s.physBones);       // 1 preset x 2 sides
        }

        [Test]
        public void DataFor_FollowsTheMirrorToggle()
        {
            var b = Spawn("Softform").AddComponent<SoftformBreast>();
            b.preset = PresetData.Firm();
            b.presetRight = PresetData.Soft();
            b.asymmetry = 0f;
            Assert.IsTrue(b.preset.ValuesEqual(b.DataFor(false)));  // mirrored, no asymmetry: the right side uses the left values
            b.mirrorLR = false;
            b.asymmetry = 0.05f;                                    // ignored when the sides are set by hand
            Assert.AreSame(b.preset, b.DataFor(true));
            Assert.AreSame(b.presetRight, b.DataFor(false));
        }

        [Test]
        public void Asymmetry_VariesPullAndMomentumByThreeToFivePercentAndIsDeterministic()
        {
            var b = Spawn("Avatar").AddComponent<SoftformBreast>();
            var left = b.DataFor(true);
            var right = b.DataFor(false);
            foreach (var (l, r) in new[] { (left.pull, right.pull), (left.momentum, right.momentum), (left.spring, right.spring) })
            {
                float change = Mathf.Abs(r / l - 1f);
                Assert.GreaterOrEqual(change, 0.029f);
                Assert.LessOrEqual(change, 0.051f);
            }
            Assert.AreEqual(left.stiffness, right.stiffness);       // only Pull and Momentum vary
            Assert.AreEqual(left.maxPitch, right.maxPitch);
            Assert.IsTrue(right.ValuesEqual(b.DataFor(false)));     // the same on every call
            Assert.AreEqual(PresetData.SeedFromName("Avatar"), PresetData.SeedFromName("Avatar (Clone)")); // the build clone agrees with the source
            b.asymmetry = 0f;
            Assert.IsTrue(b.DataFor(false).ValuesEqual(left));
        }

        [Test]
        public void PresetJson_RoundTripsAndRejectsBadInput()
        {
            var soft = PresetData.Soft();
            Assert.IsTrue(PresetJson.TryParse(PresetJson.ToJson(soft, "note"), out var back, out string error), error);
            Assert.IsTrue(soft.ValuesEqual(back));
            Assert.AreEqual("Soft", back.name);

            Assert.IsFalse(PresetJson.TryParse("{\"schemaVersion\":2,\"physBone\":{},\"limits\":{}}", out _, out error));
            StringAssert.Contains("schemaVersion", error);
            Assert.IsFalse(PresetJson.TryParse("not json at all", out _, out _));
            Assert.IsFalse(PresetJson.TryParse("", out _, out _));

            Assert.IsTrue(PresetJson.TryParse("{\"schemaVersion\":1,\"physBone\":{\"pull\":5},\"limits\":{\"maxPitch\":999}}", out var clamped, out _));
            Assert.AreEqual(1f, clamped.pull);                      // clamped to the PhysBone range
            Assert.AreEqual(180f, clamped.maxPitch);
            Assert.AreEqual(PresetData.Natural().momentum, clamped.momentum); // a missing field keeps its default
        }

        [Test]
        public void Integration_DefaultsToAdvancedAndEachModeKeepsItsOwnValues()
        {
            Assert.AreEqual(VRCPhysBoneBase.IntegrationType.Advanced, new PresetData().integrationType);
            foreach (var p in PresetData.BuiltIns().Concat(PresetData.GluteBuiltIns()))
                Assert.AreEqual(VRCPhysBoneBase.IntegrationType.Advanced, p.integrationType, p.name);

            var advanced = PresetData.Natural();
            var other = advanced.Clone();
            other.spring = 0.9f;                                    // Simplified-only value: not built in Advanced, so it does not count
            Assert.IsTrue(advanced.ValuesEqual(other));
            other.momentum = 0.9f;
            Assert.IsFalse(advanced.ValuesEqual(other));

            var simplified = advanced.Clone();
            simplified.integrationType = VRCPhysBoneBase.IntegrationType.Simplified;
            var simplifiedOther = simplified.Clone();
            simplifiedOther.momentum = 0.9f; simplifiedOther.stiffness = 0.9f; // Advanced-only values
            Assert.IsTrue(simplified.ValuesEqual(simplifiedOther));
            simplifiedOther.spring = 0.9f;
            Assert.IsFalse(simplified.ValuesEqual(simplifiedOther));
            Assert.IsFalse(advanced.ValuesEqual(simplified), "the integration type is part of the preset");
            Assert.IsTrue(simplified.ValuesEqualIn(advanced, VRCPhysBoneBase.IntegrationType.Simplified), "the picker compares in the component's mode");

            // switching modes never touches the other mode's values or the shared ones
            var switched = advanced.Clone();
            switched.integrationType = VRCPhysBoneBase.IntegrationType.Simplified;
            Assert.AreEqual(advanced.momentum, switched.momentum);
            Assert.AreEqual(advanced.stiffness, switched.stiffness);
            Assert.AreEqual(advanced.spring, switched.spring);
            Assert.AreEqual(advanced.gravity, switched.gravity);
            Assert.AreEqual(advanced.maxStretch, switched.maxStretch);
        }

        [Test]
        public void PresetJson_KeepsTheIntegrationTypeAndSpringAndRefusesUnknownTypes()
        {
            var simplified = PresetData.Bouncy();
            simplified.integrationType = VRCPhysBoneBase.IntegrationType.Simplified;
            string json = PresetJson.ToJson(simplified);
            StringAssert.Contains("\"integrationType\": \"Simplified\"", json);
            Assert.IsTrue(PresetJson.TryParse(json, out var back, out string error), error);
            Assert.AreEqual(VRCPhysBoneBase.IntegrationType.Simplified, back.integrationType);
            Assert.AreEqual(simplified.spring, back.spring, 1e-4f);
            Assert.AreEqual(simplified.momentum, back.momentum, 1e-4f);   // the other mode's values travel too
            Assert.IsTrue(simplified.ValuesEqual(back));

            // a file written before integration types existed: Advanced, spring keeps its default
            Assert.IsTrue(PresetJson.TryParse("{\"schemaVersion\":1,\"physBone\":{\"momentum\":0.7},\"limits\":{}}", out var old, out _));
            Assert.AreEqual(VRCPhysBoneBase.IntegrationType.Advanced, old.integrationType);
            Assert.AreEqual(0.7f, old.momentum, 1e-4f);
            Assert.AreEqual(PresetData.Natural().spring, old.spring);

            Assert.IsTrue(PresetJson.TryParse("{\"schemaVersion\":1,\"integrationType\":\"simplified\",\"physBone\":{\"spring\":5},\"limits\":{}}", out var lower, out _));
            Assert.AreEqual(VRCPhysBoneBase.IntegrationType.Simplified, lower.integrationType);
            Assert.AreEqual(1f, lower.spring);                              // clamped like the other values

            Assert.IsFalse(PresetJson.TryParse("{\"schemaVersion\":1,\"integrationType\":\"Turbo\",\"physBone\":{},\"limits\":{}}", out _, out error));
            StringAssert.Contains("integrationType", error);
            Assert.IsFalse(PresetJson.TryParse("{\"schemaVersion\":1,\"integrationType\":\"7\",\"physBone\":{},\"limits\":{}}", out _, out _));
        }

        [Test]
        public void SimplifiedSprings_AreValidKeepTheCharacterOfEachPresetAndStayDistinct()
        {
            var all = PresetData.BuiltIns().Concat(PresetData.GluteBuiltIns()).ToList();
            foreach (var p in all)
            {
                Assert.That(p.spring, Is.InRange(0f, 1f), p.name);
                Assert.AreEqual(PresetData.SimplifiedSpring(p.momentum, p.stiffness), p.spring, 1e-5f, $"{p.name}: Spring follows the documented rule");
                Assert.LessOrEqual(p.spring, p.momentum + 1e-5f, $"{p.name}: Stiffness only ever removes motion in Simplified");
            }
            // Spring is its own value, but a bouncier preset still wobbles more in Simplified
            Assert.Greater(PresetData.Bouncy().spring, PresetData.Natural().spring);
            Assert.Greater(PresetData.SuperBouncy().spring, PresetData.Bouncy().spring);
            Assert.Greater(PresetData.Natural().spring, PresetData.Firm().spring);
            Assert.Greater(PresetData.GlutesBouncy().spring, PresetData.GlutesNatural().spring);
            Assert.Greater(PresetData.GlutesNatural().spring, PresetData.GlutesFirm().spring);
            var simplified = PresetData.BuiltIns().Select(p => { var c = p.Clone(); c.integrationType = VRCPhysBoneBase.IntegrationType.Simplified; return c; }).ToArray();
            for (int i = 0; i < simplified.Length; i++)
                for (int j = i + 1; j < simplified.Length; j++)
                    Assert.IsFalse(simplified[i].ValuesEqual(simplified[j]), $"{simplified[i].name} and {simplified[j].name} are the same in Simplified");
            foreach (var p in all)
            {
                Assert.IsTrue(PresetJson.TryParse(PresetJson.ToJson(p), out var back, out _), p.name);
                Assert.AreEqual(p.spring, back.spring, 1e-4f, $"{p.name} Spring does not survive the round trip");
            }
        }

        [Test]
        public void SamplePresets_ParseAndMatchTheBuiltInOfTheSameName()
        {
            var dir = System.IO.Path.Combine(
                UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(PresetData).Assembly).resolvedPath, "Presets");
            var files = System.IO.Directory.GetFiles(dir, "*.json");
            Assert.GreaterOrEqual(files.Length, 6, "the shipped sample presets");

            var builtIns = PresetData.BuiltIns().Concat(PresetData.GluteBuiltIns()).ToDictionary(p => p.name);
            foreach (var file in files)
            {
                Assert.IsTrue(PresetJson.TryParse(System.IO.File.ReadAllText(file), out var sample, out string error), $"{file}: {error}");
                Assert.IsTrue(builtIns.TryGetValue(sample.name, out var builtIn), $"{file}: no built-in preset named '{sample.name}'");
                Assert.IsTrue(sample.ValuesEqual(builtIn), $"{file} differs from the built-in preset");
                Assert.AreEqual(builtIn.spring, sample.spring, 1e-4f, $"{file}: Spring differs from the built-in preset");
                Assert.AreEqual(builtIn.notes, sample.notes, file);
            }
        }

        [Test]
        public void IntensityRawTree_PriorityIsAfkThenSeatedThenBraThenSpeed()
        {
            Motion all = IntensityBuilder.RawTree(0.5f, 0.3f, 0.8f, 3f, "Bra", 0.4f);
            var afk = (BlendTree)all;
            Assert.AreEqual("AFK", afk.blendParameter);
            var seated = (BlendTree)afk.children[0].motion;         // child 0 = the parameter is off
            Assert.AreEqual("Seated", seated.blendParameter);
            var bra = (BlendTree)seated.children[0].motion;
            Assert.AreEqual("Bra", bra.blendParameter);
            var speed = (BlendTree)bra.children[0].motion;
            Assert.AreEqual("VelocityMagnitude", speed.blendParameter);
            Assert.AreEqual(3f, speed.children[1].threshold);       // full intensity at Full Speed
            Assert.IsInstanceOf<AnimationClip>(afk.children[1].motion); // AFK on = a constant level

            // a level of 1 and no bra parameter add no branch
            Assert.IsInstanceOf<AnimationClip>(IntensityBuilder.RawTree(1f, 1f, 1f, 3f, null, 1f));
            var onlySeated = (BlendTree)IntensityBuilder.RawTree(0.5f, 1f, 1f, 3f, null, 1f);
            Assert.AreEqual("Seated", onlySeated.blendParameter);
            Assert.IsInstanceOf<AnimationClip>(onlySeated.children[0].motion);
        }

        [Test]
        public void SizeSource_ManualBuildsSortedKeysAndNeedsTwoValues()
        {
            var b = Spawn("Softform").AddComponent<SoftformBreast>();
            b.manualSizeSource = true;
            b.sizeParameter = "BoobaSize";
            b.sizeBlendshapes = new List<string> { "Breast +" };
            b.sizeMin = 0f; b.sizeDefault = 0.5f; b.sizeMax = 1f;
            b.manualSizeShapes.Add(new SoftformBreast.ManualSizeShape { shape = "Breast +", atMin = 0f, atDefault = 0f, atMax = 100f });

            var source = SizeSource.FromManual(b);
            Assert.IsTrue(source.Found);
            Assert.AreEqual("BoobaSize", source.parameter);
            Assert.AreEqual(0.5f, source.defaultValue);
            CollectionAssert.AreEqual(new[] { 0f, 0.5f, 1f }, source.keys.ConvertAll(k => k.parameter));
            Assert.AreEqual(50f, SizeSource.Evaluate(source.keys, 0.75f)["Breast +"], 1e-4f);

            b.sizeDefault = 0f;                                     // min and neutral are the same value: two keys remain
            Assert.AreEqual(2, SizeSource.FromManual(b).keys.Count);
            b.sizeMax = 0f;                                         // a single value is not a curve
            Assert.IsFalse(SizeSource.FromManual(b).Found);
            b.sizeMax = 1f; b.sizeParameter = " ";
            Assert.IsFalse(SizeSource.FromManual(b).Found);
        }

        [Test]
        public void BreastFit_NeedsMidpointOnlyWhenMoreThanTwoMillimetresOffTheLine()
        {
            CapsuleFit Fit(float radius, float length = 0.1f, float y = 0f) =>
                new CapsuleFit { valid = true, center = new Vector3(0f, y, 0f), axis = Vector3.up, radius = radius, length = length };
            Assert.IsFalse(BreastFit.NeedsMidpoint(Fit(0.04f), Fit(0.06f), Fit(0.08f)));         // exactly on the line
            Assert.IsFalse(BreastFit.NeedsMidpoint(Fit(0.04f), Fit(0.061f), Fit(0.08f)));        // 1 mm off
            Assert.IsTrue(BreastFit.NeedsMidpoint(Fit(0.04f), Fit(0.065f), Fit(0.08f)));         // 5 mm off in radius
            Assert.IsTrue(BreastFit.NeedsMidpoint(Fit(0.04f), Fit(0.06f, y: 0.01f), Fit(0.08f))); // 1 cm off in position
            Assert.IsTrue(BreastFit.NeedsMidpoint(Fit(0.04f, 0.1f), Fit(0.04f, 0.12f), Fit(0.04f, 0.1f))); // length 2 cm off = 1 cm of reach
        }

        [Test]
        public void BuiltInPresets_AreDistinctValidAndTheBouncyOnesBounceMore()
        {
            var all = PresetData.BuiltIns();
            Assert.AreEqual(16, all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                var p = all[i];
                Assert.IsFalse(string.IsNullOrEmpty(p.name) || string.IsNullOrEmpty(p.notes), $"preset {i} needs a name and a description");
                // a value outside the range the importer accepts would be clamped, so it would not survive the round trip
                Assert.IsTrue(PresetJson.TryParse(PresetJson.ToJson(p), out var back, out _), p.name);
                foreach (var (a, c) in new[] { (back.pull, p.pull), (back.momentum, p.momentum), (back.gravity, p.gravity), (back.maxPitch, p.maxPitch),
                             (back.maxStretch, p.maxStretch), (back.maxSquish, p.maxSquish), (back.splayFactor, p.splayFactor) })
                    Assert.AreEqual(c, a, 1e-4f, $"{p.name} has a value outside the allowed range");
                Assert.AreEqual(p.maxPitch / p.maxYaw, 1.5f, 0.2f, $"{p.name}: vertical motion should be about 1.5 x the sideways motion");
                for (int j = i + 1; j < all.Length; j++)
                {
                    Assert.IsFalse(all[i].ValuesEqual(all[j]), $"{all[i].name} and {all[j].name} have the same values");
                    Assert.AreNotEqual(all[i].name, all[j].name);
                }
            }
            foreach (var bouncy in all.Where(p => p.name.StartsWith("Bouncy") || p.name == "Super Bouncy" || p.name == "Jelly"))
                Assert.GreaterOrEqual(bouncy.momentum, 0.65f, bouncy.name); // wobble comes from Momentum
            foreach (var bouncy in all.Where(p => p.name.StartsWith("Bouncy") || p.name == "Super Bouncy" || p.name == "Jelly"))
                Assert.Less(bouncy.pull, PresetData.Perky().pull, bouncy.name); // a high Pull snaps back to rest and kills the bounce
            // Max Stretch is EXTRA length in VRChat (0 = none, 1 = double): a value like 1.1 would allow 2.1x the bone
            foreach (var p in all.Concat(PresetData.GluteBuiltIns()))
                Assert.Less(p.maxStretch, 0.5f, $"{p.name}: Max Stretch is extra length, not a multiple");
            // the four refined bouncy presets keep their identity
            var bn = PresetData.Bouncy(); var hv = PresetData.BouncyHeavy(); var pk = PresetData.BouncyPerky(); var jl = PresetData.BouncyJelly();
            Assert.Less(hv.pull, bn.pull); Assert.Greater(hv.momentum, bn.momentum); Assert.Greater(hv.gravity, bn.gravity); // heavier: slower, longer, hangs lower
            Assert.Greater(pk.pull, bn.pull); Assert.Greater(pk.stiffness, bn.stiffness); Assert.Less(pk.maxPitch, bn.maxPitch); // perky: faster recovery, smaller
            Assert.Less(jl.stiffness, Mathf.Min(bn.stiffness, hv.stiffness, pk.stiffness)); // jelly is the softest
            Assert.Greater(jl.stretchMotion, bn.stretchMotion);
            Assert.Greater(PresetData.Bouncy().momentum, PresetData.Natural().momentum);
            Assert.Greater(PresetData.SuperBouncy().momentum, PresetData.Bouncy().momentum);
            // weight: the heavy ones hang lower (Gravity) and return slower (Pull) than their lighter siblings
            Assert.Greater(PresetData.BouncyHeavy().gravity, PresetData.Bouncy().gravity);
            Assert.Less(PresetData.BouncyHeavy().pull, PresetData.Bouncy().pull);
            Assert.Greater(PresetData.Heavy().gravity, PresetData.Soft().gravity);
            Assert.Less(PresetData.Heavy().pull, PresetData.Natural().pull);
            // community tuning: gravity barely changes the rest pose (Falloff 0.9-1) and the body's walking must not whip the chest (Immobile)
            foreach (var p in all)
            {
                Assert.GreaterOrEqual(p.gravityFalloff, 0.9f, p.name);
                Assert.GreaterOrEqual(p.immobile, 0.35f, p.name);
            }
            Assert.AreEqual(all.Max(p => p.immobile), PresetData.Sport().immobile);   // the most supported one is the most immobile
            Assert.Less(PresetData.SuperBouncy().immobile, PresetData.Natural().immobile); // the exaggerated one lets the body's motion through
            foreach (var p in all.Where(p => p.name != "Anime" && !p.name.Contains("Bouncy") && p.name != "Jelly" && p.name != "Heavy"))
                Assert.LessOrEqual(p.momentum, 0.5f, p.name); // above 0.5 it wobbles like a spring and loses the plump feel
            Assert.Less(PresetData.Sport().maxPitch, PresetData.Firm().maxPitch); // the most supported moves the least
            Assert.IsTrue(PresetData.Natural().ValuesEqual(new PresetData()));   // Natural is the default
            var copy = all[0].Clone();
            copy.pull = 0.99f;
            Assert.AreNotEqual(copy.pull, all[0].pull);
        }

        [Test]
        public void MirrorError_SymmetricIsZeroAndOffsetIsInMeters()
        {
            Assert.AreEqual(0f, BreastValidation.MirrorErrorMeters(new Vector3(0.1f, 1f, 0f), new Vector3(-0.1f, 1f, 0f), Vector3.one), 1e-6f);
            float err = BreastValidation.MirrorErrorMeters(new Vector3(0.106f, 1f, 0f), new Vector3(-0.1f, 1f, 0f), Vector3.one);
            Assert.AreEqual(0.006f, err, 1e-5f);
            Assert.Greater(err, BreastValidation.SymmetryToleranceMeters);
            // 100x parent scale: 0.00006 local units is 6 mm
            float scaled = BreastValidation.MirrorErrorMeters(new Vector3(0.00106f, 0f, 0f), new Vector3(-0.001f, 0f, 0f), Vector3.one * 100f);
            Assert.AreEqual(0.006f, scaled, 1e-5f);
        }

        [Test]
        public void Validate_DifferentParentsIsAnError()
        {
            var b = Rig(out _, out _, out _);
            var other = Spawn("Other").transform;
            b.rightBase.SetParent(other, true);
            var issues = BreastValidation.Validate(b);
            Assert.IsTrue(issues.Exists(i => i.level == IssueLevel.Error && i.message.Contains("same parent")));
        }

        [Test]
        public void Validate_NoBonesIsAnError()
        {
            var b = Spawn("Softform").AddComponent<SoftformBreast>();
            Assert.IsTrue(BreastValidation.Validate(b).Exists(i => i.level == IssueLevel.Error && i.message.Contains("base bone")));
        }

        [Test]
        public void Chain_FollowsFirstChildUpToThreeBones()
        {
            var a = Spawn("A").transform;
            var c = a;
            for (int i = 0; i < 5; i++) c = Spawn("C" + i, c).transform;
            var chain = BreastPlan.ResolveChain(a, null, out var error);
            Assert.IsNull(error);
            Assert.AreEqual(3, chain.Count);
        }

        [Test]
        public void Chain_EndBeyondThreeBonesIsAnError()
        {
            var a = Spawn("A").transform;
            var c = a;
            for (int i = 0; i < 3; i++) c = Spawn("C" + i, c).transform;
            BreastPlan.ResolveChain(a, c, out var error);
            Assert.IsNotNull(error);
        }

        [Test]
        public void Chain_EndOutsideTheBoneIsAnError()
        {
            var a = Spawn("A").transform;
            var other = Spawn("Other").transform;
            BreastPlan.ResolveChain(a, other, out var error);
            Assert.IsNotNull(error);
        }

        [TestCase("Breast_L", BreastSide.Left)]
        [TestCase("Breast_R", BreastSide.Right)]
        [TestCase("Bust.L", BreastSide.Left)]
        [TestCase("breastR", BreastSide.Right)]
        [TestCase("Chest_L", BreastSide.Left)]
        [TestCase("Chest_Right", BreastSide.Right)]
        [TestCase("Mune_L", BreastSide.Left)]
        [TestCase("胸.R", BreastSide.Right)]
        [TestCase("Chest", BreastSide.None)]
        [TestCase("Breast", BreastSide.None)]
        [TestCase("Hips", BreastSide.None)]
        public void Classify_ByName(string name, BreastSide expected)
        {
            Assert.AreEqual(expected, BreastSuggest.Classify(name));
        }

        [Test]
        public void Suggest_PicksTheShallowestBonePerSide()
        {
            var root = Spawn("Root").transform;
            var chest = Spawn("Chest", root).transform;
            var l = Spawn("Breast_L", chest).transform;
            Spawn("Breast_L_end", l);
            var r = Spawn("Breast_R", chest).transform;
            BreastSuggest.Find(root, out var left, out var right);
            Assert.AreSame(l, left);
            Assert.AreSame(r, right);
        }

        [Test]
        public void Tag_IsDeterministicAndPerAvatar()
        {
            string a = PostureLayout.TagFor("Avatar", "Hips/Spine/Chest");
            Assert.AreEqual(a, PostureLayout.TagFor("Avatar", "Hips/Spine/Chest"));
            Assert.AreNotEqual(a, PostureLayout.TagFor("Other", "Hips/Spine/Chest"));
            StringAssert.IsMatch("^BP_Grav_[0-9a-f]{6}$", a);
        }

        [Test]
        public void SmoothingFactor_SettlesInAboutTheRequestedTime()
        {
            Assert.AreEqual(1f, PostureLayout.SmoothingFactor(0f));
            float f = PostureLayout.SmoothingFactor(0.5f, 72f);
            // after 0.5 s (36 frames) the output should have covered ~63 % of the gap (one time constant)
            Assert.AreEqual(0.632f, 1f - Mathf.Pow(1f - f, 36f), 0.01f);
            Assert.Less(PostureLayout.SmoothingFactor(0.5f), PostureLayout.SmoothingFactor(0.15f));
        }

        [Test]
        public void PostureDirections_DoNotDependOnWhichWorldAxisIsLeft()
        {
            var up = Vector3.up;
            var forward = Vector3.forward;
            // rig whose left bone sits on -X instead of +X
            var left = PostureLayout.LeftDirection(new Vector3(-0.1f, 1.3f, 0f), new Vector3(0.1f, 1.3f, 0f), up);
            Assert.AreEqual(-1f, left.x, 1e-5f);
            Assert.AreEqual(left, PostureLayout.Direction(PostureLayout.Posture.SideL, up, forward, left));
            Assert.AreEqual(-left, PostureLayout.Direction(PostureLayout.Posture.SideR, up, forward, left));
            Assert.AreEqual(-up, PostureLayout.Direction(PostureLayout.Posture.Down, up, forward, left));
            // the sign that turns forward toward left follows the rig, not an assumed axis
            Assert.AreEqual(-1f, PostureLayout.YawSignToLeft(up, forward, left));
            Assert.AreEqual(1f, PostureLayout.YawSignToLeft(up, forward, -left));
        }

        [Test]
        public void SplayCoefficients_FollowTheSpec()
        {
            var P = PostureLayout.Posture.Back;
            Assert.AreEqual(1f, PostureLayout.SplayCoefficient(true, P));    // face up: each to its own side
            Assert.AreEqual(-1f, PostureLayout.SplayCoefficient(false, P));
            Assert.AreEqual(1f, PostureLayout.SplayCoefficient(true, PostureLayout.Posture.SideL));   // lying on the left: both toward the ground
            Assert.AreEqual(1f, PostureLayout.SplayCoefficient(false, PostureLayout.Posture.SideL));
            Assert.AreEqual(-1f, PostureLayout.SplayCoefficient(true, PostureLayout.Posture.SideR));
            Assert.AreEqual(-1f, PostureLayout.SplayCoefficient(false, PostureLayout.Posture.SideR));
            Assert.AreEqual(0f, PostureLayout.SplayCoefficient(true, PostureLayout.Posture.Front));  // face down / bending: none
            Assert.AreEqual(0f, PostureLayout.SplayCoefficient(false, PostureLayout.Posture.Down));
        }

        [Test]
        public void VolumeScale_PreservesVolume()
        {
            foreach (float s in new[] { 0.6f, 0.9f, 1.2f, 1.4f })
            {
                var v = PostureLayout.VolumeScale(s);
                Assert.AreEqual(1f, v.x * v.y * v.z, 1e-5f);
                Assert.AreEqual(s, v.y, 1e-6f);
            }
        }

        [Test]
        public void SensorRegistry_CreatesOnce()
        {
            var registry = new SensorRegistry();
            int calls = 0;
            var a = registry.GetOrCreate("k", () => { calls++; return new object(); });
            var b = registry.GetOrCreate("k", () => { calls++; return new object(); });
            Assert.AreSame(a, b);
            Assert.AreEqual(1, calls);
        }

        [Test]
        public void EffectGroup_StoresDeltaInEffectAndRestInRestClip()
        {
            var binding = EditorCurveBinding.FloatCurve("A", typeof(Transform), "m_LocalScale.y");
            var effect = new EffectDef { name = "e", weightParam = "w" };
            effect.curves.Add((binding, 0.875f, 1f));

            var delta = (AnimationClip)EffectGroup.Effects("t", new[] { effect }).children[0].motion;
            Assert.AreEqual(-0.125f, AnimationUtility.GetEditorCurve(delta, binding).keys[0].value, 1e-5f);

            var rest = EffectGroup.RestClip(new[] { effect });
            Assert.AreEqual(1f, AnimationUtility.GetEditorCurve(rest, binding).keys[0].value, 1e-5f);
        }

        [Test]
        public void EffectGroup_ChainBlendsFromRestToTheAbsolutePose()
        {
            var binding = EditorCurveBinding.FloatCurve("A", typeof(Transform), "m_LocalRotation.w");
            var effect = new EffectDef { name = "e", weightParam = "w", absolute = true };
            effect.curves.Add((binding, 0.9f, 1f));

            var rest = EffectGroup.RestClip(new[] { effect });
            var tree = (UnityEditor.Animations.BlendTree)EffectGroup.Chain(new[] { effect }, rest);
            Assert.AreEqual("w", tree.blendParameter);
            Assert.AreSame(rest, tree.children[0].motion); // weight 0 = rest
            var pose = (AnimationClip)tree.children[1].motion; // weight 1 = the real value, not a delta
            Assert.AreEqual(0.9f, AnimationUtility.GetEditorCurve(pose, binding).keys[0].value, 1e-5f);
        }
    }

    /// <summary>The real measurement path: a skinned sphere with a blendshape of known size, baked and fitted.</summary>
    public class BreastFitMeshTests
    {
        const float Radius = 0.05f;
        const float Growth = 1.5f; // the blendshape at weight 100 makes the sphere 1.5 times larger
        GameObject _root;
        SkinnedMeshRenderer _smr;
        Transform _bone;
        Mesh _mesh;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("FitRoot");
            _bone = new GameObject("Bone").transform;
            _bone.SetParent(_root.transform, false);
            var body = new GameObject("Body");
            body.transform.SetParent(_root.transform, false);
            _smr = body.AddComponent<SkinnedMeshRenderer>();

            const int n = 400; // Fibonacci sphere: evenly spread vertices
            var vertices = new Vector3[n];
            var deltas = new Vector3[n];
            var weights = new BoneWeight[n];
            for (int i = 0; i < n; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / n;
                float r = Mathf.Sqrt(1f - y * y);
                float phi = i * 2.399963f;
                vertices[i] = Radius * new Vector3(Mathf.Cos(phi) * r, y, Mathf.Sin(phi) * r);
                deltas[i] = vertices[i] * (Growth - 1f);
                weights[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            }
            _mesh = new Mesh { name = "FitSphere", vertices = vertices, boneWeights = weights, triangles = new[] { 0, 1, 2 } };
            _mesh.bindposes = new[] { _bone.worldToLocalMatrix * body.transform.localToWorldMatrix };
            _mesh.AddBlendShapeFrame("Big", 100f, deltas, null, null);
            _smr.sharedMesh = _mesh;
            _smr.bones = new[] { _bone };
            _smr.rootBone = _bone;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_mesh);
        }

        [Test]
        public void Measure_RecoversTheKnownRadiusAtEveryBlendshapeWeightAndRestoresTheScene()
        {
            var bones = new[] { _bone };
            var before = _bone.localPosition;

            var small = BreastFit.Measure(_smr, bones, null)[0];
            var big = BreastFit.Measure(_smr, bones, new Dictionary<string, float> { ["Big"] = 100f })[0];
            var half = BreastFit.Measure(_smr, bones, new Dictionary<string, float> { ["Big"] = 50f })[0];

            Assert.AreEqual(FitStatus.Ok, small.status, small.message);
            Assert.AreEqual(FitStatus.Ok, big.status, big.message);
            Assert.AreEqual(Radius, small.capsule.radius, 0.03f * Radius);
            Assert.AreEqual(Radius * Growth, big.capsule.radius, 0.03f * Radius * Growth);
            Assert.AreEqual(Radius * (1f + 0.5f * (Growth - 1f)), half.capsule.radius, 0.03f * Radius * Growth); // linear in the weight

            Assert.AreEqual(0f, _smr.GetBlendShapeWeight(0));       // the weights the measurement set are put back
            Assert.AreEqual(before, _bone.localPosition);           // and so is the bone it displaced
        }
    }
}
