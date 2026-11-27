using System.Text.RegularExpressions;
using UnityEngine;

namespace Softform
{
    public enum BreastSide { None, Left, Right }

    /// <summary>Name heuristics for finding breast bones. Only proposes: the inspector assigns after the user confirms.</summary>
    public static class BreastSuggest
    {
        static readonly string[] Keywords = { "breast", "boob", "bust", "mune", "胸" };
        static readonly string[] SizeShapeKeywords = { "breast", "boob", "bust", "chest", "mune", "胸" };
        static readonly Regex ChestSide = new Regex(@"^chest[_.\- ]?(l|r|left|right)$", RegexOptions.IgnoreCase);
        static readonly Regex LeftToken = new Regex(@"(^|[^a-z])l([^a-z]|$)");
        static readonly Regex RightToken = new Regex(@"(^|[^a-z])r([^a-z]|$)");

        static readonly string[] GluteBoneKeywords = { "glute", "butt", "booty", "bum" };

        /// <summary>Classifies a bone name as a left/right breast candidate, or None.</summary>
        public static BreastSide Classify(string boneName) => Classify(boneName, Keywords, true);

        /// <summary>Classifies a bone name as a left/right glute candidate, or None.</summary>
        public static BreastSide ClassifyGlute(string boneName) => Classify(boneName, GluteBoneKeywords, false);

        static BreastSide Classify(string boneName, string[] keywords, bool allowChestSide)
        {
            if (string.IsNullOrEmpty(boneName)) return BreastSide.None;
            string n = boneName.ToLowerInvariant();

            string rest = null;
            var cs = allowChestSide ? ChestSide.Match(n) : Match.Empty;
            if (cs.Success) rest = cs.Groups[1].Value;
            else
            {
                foreach (var k in keywords)
                {
                    if (!n.Contains(k)) continue;
                    rest = n.Replace(k, "|");
                    break;
                }
            }
            if (rest == null) return BreastSide.None;

            if (rest.Contains("left") || rest.Contains("左")) return BreastSide.Left;
            if (rest.Contains("right") || rest.Contains("右")) return BreastSide.Right;
            if (LeftToken.IsMatch(rest)) return BreastSide.Left;
            if (RightToken.IsMatch(rest)) return BreastSide.Right;
            return BreastSide.None;
        }

        /// <summary>Shallowest matching bone per side under <paramref name="avatarRoot"/> (tip bones are deeper, so they lose).</summary>
        public static void Find(Transform avatarRoot, out Transform left, out Transform right) => FindBones(avatarRoot, Classify, out left, out right);

        /// <summary>Shallowest glute bone per side (names with glute / butt / booty / bum and a left or right token).</summary>
        public static void FindGlutes(Transform avatarRoot, out Transform left, out Transform right) => FindBones(avatarRoot, ClassifyGlute, out left, out right);

        static void FindBones(Transform avatarRoot, System.Func<string, BreastSide> classify, out Transform left, out Transform right)
        {
            left = null;
            right = null;
            int leftDepth = int.MaxValue, rightDepth = int.MaxValue;
            foreach (var t in avatarRoot.GetComponentsInChildren<Transform>(true))
            {
                var side = classify(t.name);
                if (side == BreastSide.None) continue;
                int depth = Depth(t);
                if (side == BreastSide.Left && depth < leftDepth) { left = t; leftDepth = depth; }
                else if (side == BreastSide.Right && depth < rightDepth) { right = t; rightDepth = depth; }
            }
        }

        /// <summary>Blendshapes of the mesh whose name suggests they change the breast size (Breast +, Boob -, Flat Chest...).</summary>
        static readonly string[] GluteSizeKeywords = { "glute", "butt", "booty", "bum" };
        static readonly string[] GluteEffectShapes = { "Glute_Squash", "Glute_Spread" }; // Softform's own optional effect shapes, not size shapes

        /// <summary>Blendshapes whose name looks like a glute size shape (not Softform's own Glute_Squash / Glute_Spread).</summary>
        public static System.Collections.Generic.List<string> FindGluteSizeShapes(Mesh mesh)
        {
            var found = new System.Collections.Generic.List<string>();
            if (!mesh) return found;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string name = mesh.GetBlendShapeName(i);
                if (System.Array.IndexOf(GluteEffectShapes, name) >= 0) continue;
                string lower = name.ToLowerInvariant();
                foreach (var k in GluteSizeKeywords)
                    if (lower.Contains(k)) { found.Add(name); break; }
            }
            return found;
        }

        public static System.Collections.Generic.List<string> FindSizeShapes(Mesh mesh)
        {
            var found = new System.Collections.Generic.List<string>();
            if (!mesh) return found;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string name = mesh.GetBlendShapeName(i);
                string lower = name.ToLowerInvariant();
                foreach (var k in SizeShapeKeywords)
                    if (lower.Contains(k)) { found.Add(name); break; }
            }
            return found;
        }

        /// <summary>
        /// The body mesh: the SkinnedMeshRenderer weighted to a breast base bone, else the one with the most breast-size blendshapes.
        /// Null when no mesh scores. Only proposes (the inspector's fix button assigns it).
        /// </summary>
        public static SkinnedMeshRenderer FindBodyMesh(Transform avatarRoot, Transform left, Transform right) =>
            FindBodyMesh(avatarRoot, left, right, FindSizeShapes);

        /// <summary>The body mesh for the glutes: weighted to a glute base bone, else the one with the most glute-size blendshapes.</summary>
        public static SkinnedMeshRenderer FindGluteBodyMesh(Transform avatarRoot, Transform left, Transform right) =>
            FindBodyMesh(avatarRoot, left, right, FindGluteSizeShapes);

        static SkinnedMeshRenderer FindBodyMesh(Transform avatarRoot, Transform left, Transform right, System.Func<Mesh, System.Collections.Generic.List<string>> sizeShapes)
        {
            SkinnedMeshRenderer best = null;
            int bestScore = 0;
            foreach (var smr in avatarRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!smr.sharedMesh) continue;
                int score = sizeShapes(smr.sharedMesh).Count;
                var bones = smr.bones;
                if ((left && System.Array.IndexOf(bones, left) >= 0) || (right && System.Array.IndexOf(bones, right) >= 0)) score += 1000;
                if (score > bestScore) { best = smr; bestScore = score; }
            }
            return best;
        }

        static int Depth(Transform t)
        {
            int d = 0;
            for (; t.parent; t = t.parent) d++;
            return d;
        }
    }
}
