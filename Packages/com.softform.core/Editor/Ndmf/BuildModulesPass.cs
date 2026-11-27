using nadena.dev.ndmf;
using Softform.Core;
using UnityEngine;

namespace Softform.Ndmf
{
    /// <summary>
    /// The one Generating pass: builds every Softform module on the avatar (breasts, glutes) and removes their components.
    /// When there are several modules it also adds the master toggle (SF/On, "Softform > All").
    /// </summary>
    internal static class BuildModulesPass
    {
        internal static void Execute(BuildContext ctx)
        {
            var breasts = ctx.AvatarRootObject.GetComponentsInChildren<SoftformBreast>(true);
            var glutes = ctx.AvatarRootObject.GetComponentsInChildren<SoftformGlutes>(true);
            int total = breasts.Length + glutes.Length;
            if (total == 0) return;

            // The components only configure the build. They are removed here, in Generating, so they are already gone when Avatar Optimizer's
            // Trace and Optimize runs (Optimizing): AAO would otherwise treat them as unknown users of the bones, mesh and colliders they reference.
            try
            {
                if (breasts.Length > 1)
                {
                    SoftformError.Report(IssueLevel.Error, "Only one Softform Breast component is supported per avatar.");
                    return;
                }
                if (glutes.Length > 1)
                {
                    SoftformError.Report(IssueLevel.Error, "Only one Softform Glutes component is supported per avatar.");
                    return;
                }

                bool master = total > 1;
                if (breasts.Length == 1) BuildBreastPass.Build(ctx, breasts[0], master);
                if (glutes.Length == 1) BuildGlutesPass.Build(ctx, glutes[0], master);

                if (master)
                {
                    var state = ctx.GetState<SoftformBuildState>();
                    MenuBuilder.AddMasterToggle(state, MenuBuilder.GetMenuRoot(state, ctx.AvatarRootTransform), ctx.AvatarRootTransform);
                }
            }
            finally
            {
                foreach (var b in breasts) Object.DestroyImmediate(b);
                foreach (var g in glutes) Object.DestroyImmediate(g);
            }
        }
    }
}
