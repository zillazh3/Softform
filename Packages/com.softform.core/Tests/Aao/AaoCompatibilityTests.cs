#if AVATAR_OPTIMIZER
using System.Linq;
using Anatawa12.AvatarOptimizer;
using nadena.dev.ndmf;
using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace Softform.Tests
{
    /// <summary>
    /// Builds a small avatar with Softform and Avatar Optimizer's Trace and Optimize and checks that what Softform generated survives.
    /// Compiled only when Avatar Optimizer (1.7 to 2.0, the range that has the component scripting API) is installed.
    /// </summary>
    public class AaoCompatibilityTests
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

        [Test]
        public void TraceAndOptimize_KeepsWhatSoftformGeneratedAndTheComponentIsGone()
        {
            _avatar = new GameObject("AaoAvatar");
            _avatar.AddComponent<Animator>();
            _avatar.AddComponent<VRCAvatarDescriptor>().ViewPosition = new Vector3(0f, 1.2f, 0f);
            var chest = Child(_avatar.transform, "Chest", new Vector3(0f, 1.2f, 0f));
            var left = Child(chest, "Breast_L", new Vector3(0.1f, 0f, 0f));
            var right = Child(chest, "Breast_R", new Vector3(-0.1f, 0f, 0f));
            Child(left, "Tip_L", new Vector3(0f, 0.05f, 0f));
            Child(right, "Tip_R", new Vector3(0f, 0.05f, 0f));
            var softform = Child(_avatar.transform, "Softform", Vector3.zero).gameObject.AddComponent<SoftformBreast>();
            softform.leftBase = left;
            softform.rightBase = right;
            _avatar.AddComponent<TraceAndOptimize>(); // default configuration is all the scripting API supports

            AvatarProcessor.ProcessAvatar(_avatar);

            Assert.AreEqual(0, _avatar.GetComponentsInChildren<SoftformBreast>(true).Length, "the Softform component is removed before Avatar Optimizer runs");
            Assert.AreEqual(3, _avatar.GetComponentsInChildren<VRCPhysBone>(true).Length, "two preset PhysBones and the plumb sensor");
            Assert.AreEqual(2, _avatar.GetComponentsInChildren<VRCRotationConstraint>(true).Length, "one constraint per breast bone");
            Assert.GreaterOrEqual(_avatar.GetComponentsInChildren<VRCContactReceiver>(true).Length, 2, "the touch receivers");
            Assert.GreaterOrEqual(_avatar.GetComponentsInChildren<VRCContactSender>(true).Length, 1, "the plumb sender");

            var fx = _avatar.GetComponent<VRCAvatarDescriptor>().baseAnimationLayers
                .Select(l => l.animatorController).OfType<AnimatorController>()
                .FirstOrDefault(c => c.parameters.Any(p => p.name == "BP/On"));
            Assert.IsNotNull(fx, "the Softform layer was merged into FX and its BP/ parameters were kept");
        }
    }
}
#endif
