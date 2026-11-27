using nadena.dev.ndmf;
using Softform.Ndmf;

[assembly: ExportsPlugin(typeof(SoftformPlugin))]

namespace Softform.Ndmf
{
    public class SoftformPlugin : Plugin<SoftformPlugin>
    {
        public override string QualifiedName => "com.softform.core";
        public override string DisplayName => "Softform";

        protected override void Configure()
        {
            // Generating runs before Modular Avatar's Transforming passes, which merge what we add here. The pass also removes the
            // Softform components, so they are gone before Avatar Optimizer (Optimizing) looks at the avatar.
            InPhase(BuildPhase.Generating).Run("Softform: build modules", BuildModulesPass.Execute);
        }
    }
}
