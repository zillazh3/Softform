using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;

namespace Softform.Core
{
    /// <summary>The PhysBone colliders of the user's own hands and fingers, which push the breasts and glutes.</summary>
    public static class HandColliders
    {
        /// <summary>
        /// The manual list when it has entries, otherwise every VRCPhysBoneCollider under the humanoid left and right hand bones
        /// (fingers are children of the hand). Empty when the avatar is not humanoid or no collider is found.
        /// </summary>
        public static List<VRCPhysBoneColliderBase> Resolve(SoftformRegion b)
        {
            var manual = b.handColliders.Where(c => c).ToList();
            if (manual.Count > 0) return manual;

            var avatar = b.GetComponentInParent<VRCAvatarDescriptor>();
            var animator = avatar ? avatar.GetComponent<Animator>() : null;
            var found = new List<VRCPhysBoneColliderBase>();
            if (!animator || !animator.isHuman) return found;

            foreach (var bone in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
            {
                var hand = animator.GetBoneTransform(bone);
                if (hand) found.AddRange(hand.GetComponentsInChildren<VRCPhysBoneColliderBase>(true));
            }
            return found.Distinct().ToList();
        }
    }
}
