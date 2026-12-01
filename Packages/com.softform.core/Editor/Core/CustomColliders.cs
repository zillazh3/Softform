using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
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

        static readonly Regex SideWord = new Regex("left|right|左|右", RegexOptions.IgnoreCase);
        static readonly Regex SideToken = new Regex("(?<![a-z])(l|r)(?![a-z])", RegexOptions.IgnoreCase);

        /// <summary>
        /// Reads the side out of a collider name: "left"/"right" anywhere, or a lone L/R token ("Arm L", "UpperArm.R"). <paramref name="key"/> is
        /// the name with the side taken out, so "Arm L" and "Arm R" share a key.
        /// </summary>
        internal static bool SideKey(string name, out string key, out bool left)
        {
            key = null;
            left = false;
            if (string.IsNullOrEmpty(name)) return false;
            var m = SideWord.Match(name);
            if (!m.Success) m = SideToken.Match(name);
            if (!m.Success) return false;
            string side = m.Value.ToLowerInvariant();
            left = side == "l" || side == "left" || side == "左";
            key = name.Remove(m.Index, m.Length).Insert(m.Index, "\u0001").ToLowerInvariant();
            return true;
        }

        /// <summary>The collider of the other side with the same name (Arm L / Arm R) among the ones the build uses, or null when there is none or it is ambiguous.</summary>
        internal static VRCPhysBoneColliderBase Mirror(SoftformRegion r, VRCPhysBoneColliderBase c)
        {
            if (!c || !SideKey(c.name, out string key, out bool left)) return null;
            var found = Resolve(r).Where(o => o != c && SideKey(o.name, out string k, out bool l) && k == key && l != left).Take(2).ToList();
            return found.Count == 1 ? found[0] : null;
        }

        // no avatar descriptor: nothing to compare against, so nothing is outside (the missing avatar is reported elsewhere)
        static bool Inside(VRCAvatarDescriptor avatar, VRCPhysBoneColliderBase c) => !avatar || c.transform.IsChildOf(avatar.transform);
    }
}
