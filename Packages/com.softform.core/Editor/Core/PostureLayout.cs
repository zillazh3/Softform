using UnityEngine;

namespace Softform.Core
{
    /// <summary>Pure math for the gravity module: contact layout, tag hash, smoothing rates and splay signs.</summary>
    public static class PostureLayout
    {
        /// <summary>Frame rate that per-frame smoothing rates are calibrated for (documented: rates depend on frame rate).</summary>
        public const float ReferenceFps = 72f;

        public enum Posture { Down, Front, Back, SideL, SideR }

        /// <summary>Deterministic tag unique per avatar: the same on every client because it is baked at build time.</summary>
        public static string TagFor(string avatarName, string chestPath)
        {
            uint h = 2166136261u; // FNV-1a
            foreach (char c in avatarName + "|" + chestPath)
            {
                h ^= c;
                h *= 16777619u;
            }
            return "BP_Grav_" + (h & 0xFFFFFFu).ToString("x6");
        }

        /// <summary>
        /// Direction toward the avatar's left, from the right base bone to the left one, flattened onto the horizontal plane.
        /// Avoids assuming which world axis is "left" for a given rig.
        /// </summary>
        public static Vector3 LeftDirection(Vector3 leftPos, Vector3 rightPos, Vector3 up)
        {
            var d = Vector3.ProjectOnPlane(leftPos - rightPos, up);
            return d.sqrMagnitude < 1e-10f ? Vector3.zero : d.normalized;
        }

        /// <summary>World direction a posture receiver sits in (where the plumb tip points in that pose).</summary>
        public static Vector3 Direction(Posture p, Vector3 up, Vector3 forward, Vector3 left)
        {
            switch (p)
            {
                case Posture.Down: return -up;
                case Posture.Front: return forward;
                case Posture.Back: return -forward;
                case Posture.SideL: return left;
                default: return -left;
            }
        }

        /// <summary>Per-frame exponential smoothing factor that settles in about <paramref name="seconds"/> at <paramref name="fps"/>.</summary>
        public static float SmoothingFactor(float seconds, float fps = ReferenceFps)
        {
            if (seconds <= 0f) return 1f;
            return 1f - Mathf.Exp(-1f / (seconds * fps));
        }

        /// <summary>
        /// Half-width, around 0.5, of the neutral band of a PhysBone <c>_Angle</c> value. Inside it the posture weights are 0: the plumb's
        /// equilibrium sits a few degrees off the ideal because of its Pull, and a standing avatar must show no posture effect. The same
        /// width as today's receivers (a weight starts about 54 degrees off the axis).
        /// </summary>
        public const float AngleDeadZone = 0.2f;

        /// <summary>
        /// Posture weights from a PhysBone angle parameter (0..1 = the end bone's angle from its rest direction over 180 degrees). The rest
        /// points opposite to the positive posture, so 0 = the negative posture, 0.5 = neither (standing) and 1 = the positive one. Both weights
        /// are 0 inside the dead zone and rise linearly to 1 at the ends; they are never both above 0.
        /// </summary>
        public static (float positive, float negative) AngleWeights(float angle)
        {
            float span = 0.5f - AngleDeadZone;
            float d = angle - 0.5f;
            if (d >= 0f) return (Mathf.Clamp01((d - AngleDeadZone) / span), 0f);
            return (0f, Mathf.Clamp01((-d - AngleDeadZone) / span));
        }

        /// <summary>
        /// Splay coefficient for one side in one posture: +1 = falls toward the avatar's left, -1 = toward its right, 0 = none.
        /// Back: opposite directions (each breast to its own side). Side: both toward the ground.
        /// </summary>
        public static float SplayCoefficient(bool leftSide, Posture p)
        {
            switch (p)
            {
                case Posture.Back: return leftSide ? 1f : -1f;
                case Posture.SideL: return 1f;
                case Posture.SideR: return -1f;
                default: return 0f; // standing, bending forward, face down
            }
        }

        /// <summary>+1 when a positive rotation about <paramref name="up"/> turns forward toward the avatar's left, otherwise -1.</summary>
        public static float YawSignToLeft(Vector3 up, Vector3 forward, Vector3 left)
        {
            return Vector3.Dot(Vector3.Cross(up, forward), left) >= 0f ? 1f : -1f;
        }

        /// <summary>Volume-preserving scale: Y x s, X and Z x 1/sqrt(s).</summary>
        public static Vector3 VolumeScale(float s)
        {
            float xz = 1f / Mathf.Sqrt(s);
            return new Vector3(xz, s, xz);
        }

        /// <summary>Index (0 = X, 1 = Y, 2 = Z) of the component of <paramref name="localDirection"/> with the largest magnitude.</summary>
        public static int DominantAxis(Vector3 localDirection)
        {
            float x = Mathf.Abs(localDirection.x), y = Mathf.Abs(localDirection.y), z = Mathf.Abs(localDirection.z);
            return x >= y && x >= z ? 0 : y >= z ? 1 : 2;
        }

        /// <summary>Volume-preserving scale along any local axis: that axis x s, the other two x 1/sqrt(s).</summary>
        public static Vector3 VolumeScaleOnAxis(int axis, float s)
        {
            var v = Vector3.one * (1f / Mathf.Sqrt(s));
            v[axis] = s;
            return v;
        }
    }
}
