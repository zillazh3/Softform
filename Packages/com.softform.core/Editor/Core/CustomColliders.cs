using System.Collections.Generic;
using System.Linq;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;

namespace Softform.Core
{
    /// <summary>The user's extra PhysBone colliders (<see cref="SoftformRegion.customColliders"/>) that every generated PhysBone also lists.</summary>
    public static class CustomColliders
    {
        /// <summary>The entries the build uses: not empty, under the same avatar, each once, in list order.</summary>
        public static List<VRCPhysBoneColliderBase> Resolve(SoftformRegion r)
        {
            var avatar = r.GetComponentInParent<VRCAvatarDescriptor>(true);
            return r.customColliders.Where(c => c && Inside(avatar, c)).Distinct().ToList();
        }

        /// <summary>Non-blocking warnings: empty slots and colliders that are not under the avatar (both are skipped by the build).</summary>
        public static List<ValidationIssue> Issues(SoftformRegion r)
        {
            var issues = new List<ValidationIssue>();
            int empty = r.customColliders.Count(c => !c);
            if (empty > 0) issues.Add(new ValidationIssue(IssueLevel.Warning, "v.ccEmpty", new object[] { empty }));
            var avatar = r.GetComponentInParent<VRCAvatarDescriptor>(true);
            foreach (var c in r.customColliders.Where(c => c && !Inside(avatar, c)).Distinct())
                issues.Add(new ValidationIssue(IssueLevel.Warning, "v.ccOutside", new object[] { c.name }));
            return issues;
        }

        // no avatar descriptor: nothing to compare against, so nothing is outside (the missing avatar is reported elsewhere)
        static bool Inside(VRCAvatarDescriptor avatar, VRCPhysBoneColliderBase c) => !avatar || c.transform.IsChildOf(avatar.transform);
    }
}
