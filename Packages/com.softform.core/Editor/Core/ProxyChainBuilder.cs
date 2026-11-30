using System.Collections.Generic;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace Softform.Core
{
    /// <summary>Builds the invisible proxy chains that carry the PhysBones.</summary>
    internal static class ProxyChainBuilder
    {
        internal static Transform NewChild(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        /// <summary>
        /// Creates one proxy per real bone under <paramref name="root"/> as a nested chain, matching each bone's
        /// world pose. Single-bone chains get a fallback tip proxy so the PhysBone has something to swing toward.
        /// </summary>
        internal static List<Transform> BuildSide(string prefix, Transform root, List<Transform> chain)
        {
            var proxies = new List<Transform>();
            var parent = root;
            int count = BreastPlan.ProxyCount(chain);
            for (int i = 0; i < count; i++)
            {
                var proxy = NewChild($"{prefix}_{i}", parent);
                if (i < chain.Count) proxy.SetPositionAndRotation(chain[i].position, chain[i].rotation);
                else proxy.SetPositionAndRotation(chain[0].position + chain[0].up * BreastPlan.FallbackTipLength, chain[0].rotation);
                proxies.Add(proxy);
                parent = proxy;
            }
            return proxies;
        }

        /// <summary>Static rest-pose transforms, one per constrained bone: the constraint's source 0 (null when the side is not assigned).</summary>
        internal static List<Transform> RestSources(string side, Transform restRoot, List<Transform> chain)
        {
            if (chain == null) return null;
            var list = new List<Transform>();
            for (int i = 0; i < BreastPlan.ConstrainedCount(chain); i++)
            {
                var t = NewChild($"Rest_{side}_{i}", restRoot);
                t.SetPositionAndRotation(chain[i].position, chain[i].rotation);
                list.Add(t);
            }
            return list;
        }

        /// <summary>Scale VRChat applies to a PhysBone radius under <paramref name="t"/>: its largest absolute lossy scale (never 0).</summary>
        internal static float ProxyScale(Transform t)
        {
            var s = t.lossyScale;
            return Mathf.Max(1e-5f, Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        }

        /// <summary>The value to store in <c>VRCPhysBone.radius</c> so the volume is <paramref name="meters"/> in the world: the SDK multiplies it by the proxy scale.</summary>
        internal static float ToProxyLocal(float meters, Transform proxyRoot) => meters / ProxyScale(proxyRoot);

        /// <summary>
        /// Adds the preset's PhysBone on <paramref name="owner"/>. Two chains under the owner use it as an ignored root
        /// (multi-child Ignore); a single chain uses its first proxy as the root. <paramref name="radius"/> is in world meters.
        /// </summary>
        internal static VRCPhysBone AddPhysBone(GameObject owner, Transform root, bool multiChild, PresetData d, string parameterPrefix,
            float radius, List<VRCPhysBoneColliderBase> colliders, bool grabOthers = false, SoftformRegion.CollisionSide collision = null)
        {
            var pb = owner.AddComponent<VRCPhysBone>();
            pb.version = VRCPhysBoneBase.Version.Version_1_1;
            pb.integrationType = d.integrationType;
            pb.rootTransform = root;
            pb.multiChildType = VRCPhysBoneBase.MultiChildType.Ignore;
            pb.pull = d.pull;
            // One SDK field: "Spring" in the Simplified inspector, "Momentum" in the Advanced one. Softform keeps a value for each mode.
            pb.spring = d.integrationType == VRCPhysBoneBase.IntegrationType.Simplified ? d.spring : d.momentum;
            pb.stiffness = d.stiffness; // Advanced only: the SDK ignores it in Simplified
            pb.gravity = d.gravity;
            pb.gravityFalloff = d.gravityFalloff;
            pb.immobileType = VRCPhysBoneBase.ImmobileType.AllMotion;
            pb.immobile = d.immobile;
            pb.limitType = VRCPhysBoneBase.LimitType.Polar;
            pb.maxAngleX = d.maxPitch;
            pb.maxAngleZ = d.maxYaw;
            pb.maxStretch = d.maxStretch;
            pb.maxSquish = d.maxSquish;
            pb.stretchMotion = d.stretchMotion;
            pb.parameter = parameterPrefix; // outputs: <prefix>_IsGrabbed, _IsPosed, _Angle, _Stretch, _Squish

            // Own hands push the proxies; other players cannot (they interact through the touch receivers) and cannot grab.
            pb.radius = ToProxyLocal(radius, root); // meters in the world; without a radius the colliders would not touch the chain
            if (collision != null && !collision.CurveIsFlat()) pb.radiusCurve = new AnimationCurve(collision.radiusCurve.keys); // a flat curve adds nothing
            pb.colliders = new List<VRCPhysBoneColliderBase>(colliders);
            pb.allowCollision = VRCPhysBoneBase.AdvancedBool.Other;
            pb.collisionFilter = SelfOnly(pb.collisionFilter);
            // Grab: yourself only, unless this is the "others can grab" variant (the Allow Grab menu toggle picks which set is live).
            pb.allowGrabbing = VRCPhysBoneBase.AdvancedBool.Other;
            pb.grabFilter = grabOthers ? Everyone(pb.grabFilter) : SelfOnly(pb.grabFilter);
            return pb;
        }

        static VRCPhysBoneBase.PermissionFilter Everyone(VRCPhysBoneBase.PermissionFilter f)
        {
            f.allowSelf = true;
            f.allowOthers = true;
            return f;
        }

        static VRCPhysBoneBase.PermissionFilter SelfOnly(VRCPhysBoneBase.PermissionFilter f)
        {
            f.allowSelf = true;
            f.allowOthers = false;
            return f;
        }
    }
}
