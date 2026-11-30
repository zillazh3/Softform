using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Softform
{
    /// <summary>
    /// Editor-only test sphere: a draggable ball you place in the Scene View to see which volumes of the selected module (or the other one
    /// on the same avatar) it overlaps. It is a geometric preview only: a real slap also needs a hand moving fast enough and VRChat's own
    /// contact rules, so the actual response has to be checked in VRChat. It is not an object: its state lives in the editor session.
    /// </summary>
    internal static class CollisionProbe
    {
        const string KeyOn = "Softform.Probe.On", KeyPos = "Softform.Probe.Pos", KeyRadius = "Softform.Probe.Radius", KeyTarget = "Softform.Probe.Target";

        internal static bool Enabled { get => SessionState.GetBool(KeyOn, false); set { SessionState.SetBool(KeyOn, value); SceneView.RepaintAll(); } }
        internal static Vector3 Position { get => SessionState.GetVector3(KeyPos, Vector3.zero); set => SessionState.SetVector3(KeyPos, value); }
        internal static float Radius { get => SessionState.GetFloat(KeyRadius, 0.04f); set => SessionState.SetFloat(KeyRadius, Mathf.Clamp(value, 0.005f, 0.5f)); }
        /// <summary>0 = the selected module, 1 = the other module of the avatar, 2 = both.</summary>
        internal static int Target { get => SessionState.GetInt(KeyTarget, 0); set => SessionState.SetInt(KeyTarget, value); }

        /// <summary>The modules the probe is tested against, for the selected one.</summary>
        internal static List<SoftformRegion> Regions(SoftformRegion selected)
        {
            var others = CollisionVolumes.AvatarRoot(selected).GetComponentsInChildren<SoftformRegion>(true).Where(x => x != selected).ToList();
            var list = new List<SoftformRegion>();
            if (Target != 1 || others.Count == 0) list.Add(selected);
            if (Target >= 1) list.AddRange(others);
            return list;
        }

        /// <summary>Every volume the probe overlaps, deepest first (the floor and Play Mode are not tested).</summary>
        internal static List<(Volume volume, float depth)> Overlaps(SoftformRegion selected)
        {
            var found = new List<(Volume, float)>();
            foreach (var region in Regions(selected))
                foreach (var v in CollisionVolumes.Collect(region))
                {
                    float gap = CollisionVolumes.Gap(Position, Radius, v);
                    if (gap < 0f) found.Add((v, -gap));
                }
            return found.OrderByDescending(x => x.Item2).ToList();
        }

        /// <summary>Puts the probe on a side's Hit receiver (a centered hit) or just outside it, along the way the hand comes from (a near miss).</summary>
        internal static bool Place(SoftformRegion r, bool left, bool nearMiss)
        {
            var hit = CollisionVolumes.Collect(r).FirstOrDefault(v => v.kind == VolumeKind.Hit && v.left == left);
            if (hit == null) return false;
            Position = nearMiss ? hit.center + CollisionVolumes.Approach(r, CollisionVolumes.AvatarRoot(r)) * (hit.radius + Radius + 0.02f) : hit.center;
            Enabled = true;
            return true;
        }

        /// <summary>
        /// Left/right coverage: with the probe centered on one side's Hit receiver, whether it also reaches the other side's Hit receiver
        /// (a hit on one glute or breast would then trigger both). Null when a Hit receiver is missing.
        /// </summary>
        internal static (bool reaches, float depth)? Opposite(SoftformRegion r, bool left)
        {
            var volumes = CollisionVolumes.Collect(r);
            var own = volumes.FirstOrDefault(v => v.kind == VolumeKind.Hit && v.left == left);
            var other = volumes.FirstOrDefault(v => v.kind == VolumeKind.Hit && v.left != left);
            if (own == null || other == null) return null;
            float gap = CollisionVolumes.Gap(own.center, Radius, other);
            return (gap < 0f, -gap);
        }
    }
}
