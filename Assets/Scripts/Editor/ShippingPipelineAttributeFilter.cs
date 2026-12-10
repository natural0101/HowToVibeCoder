#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using UnityEditor;
using UnityEditor.Build;

namespace HowToVibeCoder.Editor
{
    /// <summary>Excludes the unused CLI/reload attribute assembly from release build inputs.</summary>
    public sealed class ShippingPipelineAttributeFilter : IFilterBuildAssemblies
    {
        private const string AttributeAssembly = "Unity.Pipeline.Attributes";
        public int callbackOrder => int.MaxValue;

        public string[] OnFilterAssemblies(BuildOptions buildOptions, string[] assemblies)
        {
            return FilterForShipping(buildOptions, assemblies);
        }

        public static string[] FilterForShipping(BuildOptions options, string[] assemblies)
        {
            if (assemblies == null) throw new ArgumentNullException(nameof(assemblies));
            // Development builds retain the original Pipeline QA configuration.
            if ((options & BuildOptions.Development) != 0) return assemblies;
            if (assemblies.Any(string.IsNullOrWhiteSpace))
                throw new BuildFailedException("Shipping assembly inputs contain a missing path.");
            var candidates = assemblies.Where(path => string.Equals(
                Path.GetFileName(path), AttributeAssembly + ".dll", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (candidates.Length == 0) return assemblies;
            if (candidates.Length != 1)
                throw new BuildFailedException("Ambiguous Pipeline attribute assembly inputs; shipping refused.");
            string excluded = candidates[0];
            // Read PE metadata only. Never load or execute product assemblies.
            using (var candidate = AssemblyDefinition.ReadAssembly(excluded))
                if (!string.Equals(candidate.Name.Name, AttributeAssembly, StringComparison.Ordinal))
                    throw new BuildFailedException("Pipeline attribute filename/assembly identity mismatch.");
            var kept = assemblies.Where(path => path != excluded).ToArray();
            foreach (string path in kept)
            {
                using (var assembly = AssemblyDefinition.ReadAssembly(path))
                {
                    if (assembly.Modules.SelectMany(module => module.AssemblyReferences).Any(reference =>
                        string.Equals(reference.Name, AttributeAssembly, StringComparison.OrdinalIgnoreCase)))
                        throw new BuildFailedException("Cannot exclude Pipeline attributes: " +
                            assembly.Name.Name + " references " + AttributeAssembly + ".");
                }
            }
            return kept;
        }
    }
}
#endif
