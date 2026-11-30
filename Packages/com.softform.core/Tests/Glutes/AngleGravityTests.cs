using System.Linq;
using nadena.dev.ndmf;
using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using Object = UnityEngine.Object;

namespace Softform.Tests
{
    /// <summary>The Angle gravity mode: posture from two plumb PhysBones' angle parameters, with no contacts for it.</summary>
    public class AngleGravityTests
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

        SoftformBreast Rig(GravityMode mode)
        {
            _avatar = new GameObject("AngleAvatar");
            _avatar.AddComponent<Animator>();
            _avatar.AddComponent<VRCAvatarDescriptor>().ViewPosition = new Vector3(0f, 1.2f, 0f);
            var chest = Child(_avatar.transform, "Chest", new Vector3(0f, 1.2f, 0f));
            var left = Child(chest, "Breast_L", new Vector3(0.1f, 0f, 0f));
            var right = Child(chest, "Breast_R", new Vector3(-0.1f, 0f, 0f));
            Child(left, "Tip_L", new Vector3(0f, 0.05f, 0f));
            Child(right, "Tip_R", new Vector3(0f, 0.05f, 0f));
            var b = Child(_avatar.transform, "Softform", Vector3.zero).gameObject.AddComponent<SoftformBreast>();
            b.leftBase = left;
            b.rightBase = right;
            b.gravityMode = mode;
            return b;
        }

        static VRCPhysBone[] PhysBones(GameObject avatar, string prefix) =>
            avatar.GetComponentsInChildren<VRCPhysBone>(true).Where(p => p.name.StartsWith(prefix)).ToArray();

        [Test]
        public void Build_FloorPlane_IsOneSharedPlane_ThatEveryBreastPhysBoneLists()
        {
            var b = Rig(GravityMode.Off);
            b.floorPlane = true; // off by default
            b.floorOffset = 0.1f;
            AvatarProcessor.ProcessAvatar(_avatar);

            var floors = _avatar.GetComponentsInChildren<VRCPhysBoneCollider>(true)
                .Where(c => c.shapeType == VRC.Dynamics.VRCPhysBoneColliderBase.ShapeType.Plane).ToList();
            Assert.AreEqual(1, floors.Count, "one shared plane");
            Assert.AreEqual("SF_BP_Floor", floors[0].name);
            Assert.AreEqual(0.1f, floors[0].transform.position.y - _avatar.transform.position.y, 1e-4f, "at the floor height");
            var pbs = PhysBones(_avatar, "SF_BP_Preset");
            Assert.IsNotEmpty(pbs);
            foreach (var pb in pbs) CollectionAssert.Contains(pb.colliders, floors[0]);
        }

        [Test]
        public void Build_WithoutFloorPlane_BuildsNoPlane()
        {
            Rig(GravityMode.Off);
            AvatarProcessor.ProcessAvatar(_avatar);
            Assert.IsEmpty(_avatar.GetComponentsInChildren<VRCPhysBoneCollider>(true)
                .Where(c => c.shapeType == VRC.Dynamics.VRCPhysBoneColliderBase.ShapeType.Plane));
        }

        [Test]
        public void Build_AngleMode_MakesTwoPlumbPhysBones_AndNoPostureContacts()
        {
            Rig(GravityMode.Angle);
            AvatarProcessor.ProcessAvatar(_avatar);

            var fb = PhysBones(_avatar, "SF_BP_AngleFB").Single(p => p.name == "SF_BP_AngleFB");
            var lr = PhysBones(_avatar, "SF_BP_AngleLR").Single(p => p.name == "SF_BP_AngleLR");
            Assert.AreEqual("SF_BP_AngleFB", fb.parameter);
            Assert.AreEqual("SF_BP_AngleLR", lr.parameter);

            // the rest direction points opposite to the positive posture: back (-Z) for front/back, away from the left breast (the one at +X) for left/right
            var restFb = fb.transform.GetChild(0).position - fb.transform.position;
            Assert.Less(restFb.z, -0.01f, "toward the back");
            var restLr = lr.transform.GetChild(0).position - lr.transform.position;
            Assert.Less(restLr.x * (_avatar.transform.Find("Chest/Breast_L").position.x), 0f, "away from the left breast: toward the right");

            Assert.AreEqual(0, _avatar.GetComponentsInChildren<VRCContactSender>(true).Count(s => s.name.StartsWith("SF_BP_Plumb")), "no plumb sender");
            Assert.IsFalse(_avatar.GetComponentsInChildren<VRCContactReceiver>(true).Any(r => r.name.StartsWith("SF_BP_Prox_")), "no posture receivers");
        }

        [Test]
        public void Build_AngleMode_ControllerDeclaresTheAngleParameters_AndMapsThemToTheRawWeights()
        {
            Rig(GravityMode.Angle);
            AvatarProcessor.ProcessAvatar(_avatar);

            var fx = _avatar.GetComponent<VRCAvatarDescriptor>().baseAnimationLayers
                .Select(l => l.animatorController).OfType<AnimatorController>()
                .First(c => c.parameters.Any(p => p.name == "BP/On"));
            var parameters = fx.parameters.Select(p => p.name).ToList();
            foreach (var name in new[] { "SF_BP_AngleFB_Angle", "SF_BP_AngleLR_Angle", "BP/Prox/Front", "BP/Prox/Back", "BP/Prox/SideL", "BP/Prox/SideR" })
                Assert.Contains(name, parameters);
            Assert.AreEqual(0.5f, fx.parameters.First(p => p.name == "SF_BP_AngleFB_Angle").defaultFloat, "standing until the PhysBone reports");
        }

        [Test]
        public void Build_PlumbMode_StillBuildsTheSensors_WithoutTheDownReceiver()
        {
            Rig(GravityMode.Plumb);
            AvatarProcessor.ProcessAvatar(_avatar);

            var names = _avatar.GetComponentsInChildren<VRCContactReceiver>(true).Select(r => r.name).ToList();
            foreach (var name in new[] { "SF_BP_Prox_Front", "SF_BP_Prox_Back", "SF_BP_Prox_Side_L", "SF_BP_Prox_Side_R" }) Assert.Contains(name, names);
            Assert.IsFalse(names.Contains("SF_BP_Prox_Down"));
            Assert.AreEqual(0, PhysBones(_avatar, "SF_BP_Angle").Length, "no angle PhysBones in Plumb mode");
        }
    }
}
