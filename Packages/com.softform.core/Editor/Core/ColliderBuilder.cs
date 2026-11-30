using System.Collections.Generic;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace Softform.Core
{
    /// <summary>The two breast (or glute) colliders. Each side's PhysBone lists the other side's collider.</summary>
    internal sealed class BreastColliders
    {
        public VRCPhysBoneCollider left, right;
        /// <summary>The holder objects (children of the deform bones), animated later to follow the size blendshape.</summary>
        public readonly List<Transform> holders = new List<Transform>();
    }

    /// <summary>One capsule collider per breast, fitted to the body mesh (<see cref="BreastLayout"/>).</summary>
    internal static class ColliderBuilder
    {
        /// <param name="namePrefix">Name of the holder objects up to the side letter ("SF_BP_Collider_" for the breasts, "SF_GP_Collider_" for the glutes).</param>
        internal static BreastColliders Build(BreastLayout layout, string namePrefix = "SF_BP_Collider_")
        {
            var result = new BreastColliders();
            result.left = AddSide(layout.left, namePrefix + "L", result);
            result.right = AddSide(layout.right, namePrefix + "R", result);
            return result;
        }

        static VRCPhysBoneCollider AddSide(SideLayout side, string name, BreastColliders result)
        {
            if (side == null) return null;
            var holder = ProxyChainBuilder.NewChild(name, side.bone);
            holder.SetPositionAndRotation(side.CenterWorld, Quaternion.FromToRotation(Vector3.up, side.AxisWorld)); // capsule axis = local Y

            var collider = holder.gameObject.AddComponent<VRCPhysBoneCollider>();
            collider.shapeType = side.sphere ? VRCPhysBoneColliderBase.ShapeType.Sphere : VRCPhysBoneColliderBase.ShapeType.Capsule;
            collider.radius = side.ToLocal(side.colliderRadius);
            collider.height = side.ToLocal(side.height);
            collider.position = Vector3.zero;
            collider.globalCollision = VRCPhysBoneBase.AdvancedBool.False; // only the other breast's PhysBone lists it
            result.holders.Add(holder);
            return collider;
        }
    }
}
