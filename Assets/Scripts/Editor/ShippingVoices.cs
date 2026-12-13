#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace HowToVibeCoder.Editor
{
    // One catalog for the registry, build report and offline provenance check.
    // The full recording archive stays in Assets/Audio/VO, outside Resources.
    internal static class ShippingVoices
    {
        internal static readonly string[] Languages = { "en", "ru" };
        private const string Catalog = "Development/Release/shipping_voice_ids.txt";

        internal static string[] ReadIds()
        {
            string[] ids = File.ReadAllLines(Catalog);
            if (ids.Length == 0 || ids.Any(id => !Regex.IsMatch(id, "^vo_[a-z0-9_]+$")) ||
                ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
                throw new InvalidDataException("Expected unique voice IDs, one per line in " + Catalog);
            return ids;
        }

        private static void Compare(string label, IEnumerable<string> expected, IEnumerable<string> found)
        {
            var actual = new HashSet<string>(found, StringComparer.Ordinal);
            if (!actual.SetEquals(expected))
                throw new InvalidDataException(label + " voice mismatch. Missing: " +
                    string.Join(", ", expected.Except(actual)) + "; extra: " +
                    string.Join(", ", actual.Except(expected)));
        }

        // Inspect the built Mono player, not the editor DLL containing test fixtures.
        // Includes static initializers as well as direct calls.
        internal static void VerifyPlayer(string dataRoot, IEnumerable<string> packedPaths)
        {
            var ids = ReadIds();
            var used = new HashSet<string>(StringComparer.Ordinal);
            using (var player = AssemblyDefinition.ReadAssembly(Path.Combine(dataRoot, "Managed", "Assembly-CSharp.dll")))
            {
                foreach (var method in player.MainModule.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody))
                foreach (var instruction in method.Body.Instructions)
                {
                    if (instruction.Operand is MethodReference call && call.Name == "PlayComicNarration" &&
                        call.DeclaringType.FullName == "HowToVibeCoder.Audio.StudioAudioSystem")
                        throw new InvalidDataException("Comic narration is in use again; review dynamic VO IDs.");
                    if (instruction.OpCode.Code != Code.Ldstr || !(instruction.Operand is string id) ||
                        !id.StartsWith("vo_", StringComparison.Ordinal)) continue;
                    // Legacy formatter has no player callers. Its use is guarded above.
                    if (method.Name == "PlayComicNarration" &&
                        method.DeclaringType.FullName == "HowToVibeCoder.Audio.StudioAudioSystem") continue;
                    used.Add(id);
                }
            }
            Compare("Player IL", ids, used);
            var expectedPaths = Languages.SelectMany(lang => ids.Select(id => $"Assets/Audio/VO/{lang}/{id}.wav"));
            Compare("Packed assets", expectedPaths, packedPaths.Where(p => !string.IsNullOrEmpty(p) &&
                (p.StartsWith("Assets/Audio/VO/", StringComparison.OrdinalIgnoreCase) ||
                 p.IndexOf("/Resources/Audio/VO/", StringComparison.OrdinalIgnoreCase) >= 0)));
            foreach (string folder in new[] { "Audio/VO", "StreamingAssets/Audio/VO" })
            {
                string path = Path.Combine(dataRoot, folder);
                if (Directory.Exists(path) && Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Any())
                    throw new InvalidDataException("Unexpected loose voice files in " + path);
            }
        }
    }
}
#endif
