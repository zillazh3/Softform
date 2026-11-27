using System.Collections.Generic;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Constraint.Components;

namespace Softform.Core
{
    /// <summary>Makes the real bones follow the active proxy chain through VRC rotation constraints.</summary>
    internal static class ConstraintWiring
    {
        /// <summary>
        /// One constraint per constrained bone. Source 0 is the static rest pose, source k+1 is preset k's proxy.
        /// Weights always sum to 1 (preset 0 active by default); the animator switches them one-hot.
        /// </summary>
        /// <param name="chain">Real bones of one side.</param>
        /// <param name="rest">Static rest transforms, one per constrained bone.</param>
        /// <param name="presetProxies">Per preset: this side's proxy chain.</param>
        internal static List<VRCRotationConstraint> Wire(List<Transform> chain, List<Transform> rest, List<List<Transform>> presetProxies)
        {
            var constraints = new List<VRCRotationConstraint>();
            int constrained = BreastPlan.ConstrainedCount(chain);
            for (int i = 0; i < constrained; i++)
            {
                var bone = chain[i];
                var c = bone.gameObject.AddComponent<VRCRotationConstraint>();
                c.Sources.Add(new VRCConstraintSource(rest[i], 0f));
                for (int k = 0; k < presetProxies.Count; k++)
                    c.Sources.Add(new VRCConstraintSource(presetProxies[k][i], k == 0 ? 1f : 0f));
                c.RotationAtRest = bone.localEulerAngles;
                c.RotationOffset = Vector3.zero; // proxies and rest sources share the bone's world rotation
                c.SolveInLocalSpace = false;
                c.GlobalWeight = 1f;
                c.IsActive = true;
                c.Locked = true;
                constraints.Add(c);
            }
            return constraints;
        }
    }
}
