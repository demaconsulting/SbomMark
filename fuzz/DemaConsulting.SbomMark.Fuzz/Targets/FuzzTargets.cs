// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

namespace DemaConsulting.SbomMark.Fuzz.Targets;

/// <summary>
///     The registry of fuzz targets, by name.
/// </summary>
/// <remarks>
///     The name of a target is the name of its corpus folder (<c>fuzz/corpus/{name}</c>), of its dictionary
///     (<c>fuzz/dict/{name}.dict</c>), and of the value of the <c>SBOMMARK_FUZZ_TARGET</c> environment variable that
///     selects it in the libFuzzer mode. The targets of this folder drive the public and internal code of the core
///     library and are compiled into the core library tests too; the targets of the tool (the <c>ToolTargets</c>
///     folder, for the <c>validate</c> command, which the core library does not contain) register themselves through
///     <see cref="AddToolTargets"/> in the harness, and are compiled into the tool tests.
/// </remarks>
internal static partial class FuzzTargets
{
    /// <summary>
    ///     The targets, by name.
    /// </summary>
    private static readonly Dictionary<string, FuzzTargetAction> Registry = CreateRegistry();

    /// <summary>
    ///     Gets the names of all targets, in ordinal order.
    /// </summary>
    internal static IReadOnlyList<string> Names { get; } = [.. Registry.Keys.Order(StringComparer.Ordinal)];

    /// <summary>
    ///     Determines whether a target is registered under a name.
    /// </summary>
    /// <param name="name">The name of the target.</param>
    /// <returns>True when a target is registered under <paramref name="name"/>.</returns>
    internal static bool IsRegistered(string name) => Registry.ContainsKey(name);

    /// <summary>
    ///     Gets the target registered under a name.
    /// </summary>
    /// <param name="name">The name of the target.</param>
    /// <returns>The target.</returns>
    /// <exception cref="ArgumentException">Thrown when no target is registered under <paramref name="name"/>.</exception>
    internal static FuzzTargetAction Get(string name)
    {
        return Registry.TryGetValue(name, out var target)
            ? target
            : throw new ArgumentException($"Unknown fuzz target '{name}'; known targets: {string.Join(", ", Names)}", nameof(name));
    }

    /// <summary>
    ///     Adds the targets of the tool to the registry; implemented only in the harness, so an assembly that compiles
    ///     this file without the <c>ToolTargets</c> folder has none.
    /// </summary>
    /// <param name="registry">The registry to add the targets to.</param>
    static partial void AddToolTargets(Dictionary<string, FuzzTargetAction> registry);

    /// <summary>
    ///     Creates the registry of the targets of the core library and, in the harness, of the tool.
    /// </summary>
    /// <returns>The registry.</returns>
    private static Dictionary<string, FuzzTargetAction> CreateRegistry()
    {
        var registry = new Dictionary<string, FuzzTargetAction>(StringComparer.Ordinal)
        {
            ["cyclonedx"] = SbomTarget.Run,
            ["spdx"] = SbomTarget.Run,
            ["decoration"] = DecorationTarget.Run,
            ["variables"] = VariablesTarget.Run,
            ["license-policy"] = LicensePolicyTarget.Run,
            ["license-expression"] = LicenseExpressionTarget.Run,
            ["purl"] = PackageUrlTarget.Run,
            ["version-range"] = VersionRangeTarget.Run,
            ["glob"] = GlobTarget.Run,
            ["nupkg"] = NupkgTarget.Run,
            ["generate"] = GenerateTarget.Run,
            ["assets"] = AssetsTarget.Run,
            ["deps"] = DepsTarget.Run,
            ["input-sbom"] = InputSbomTarget.Run,
            ["embedded-sbom"] = EmbeddedSbomTarget.Run,
            ["xml"] = XmlTarget.Run
        };
        AddToolTargets(registry);
        return registry;
    }
}
