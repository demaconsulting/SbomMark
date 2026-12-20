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
///     Fuzz target for the SBOM that a restored dependency package carries: generates the SBOM of a fixed publish
///     folder whose assets file references a package whose <c>_manifest/</c> folder holds the input.
/// </summary>
/// <remarks>
///     The input is placed where the embedded SBOM detector looks for it: at the standard SPDX 2.2 location when it
///     names SPDX 2.2, at the standard SPDX 2.3 location when it names another SPDX version, at the standard
///     CycloneDX location when it names CycloneDX, and in a non-standard sub-folder otherwise, which the glob search
///     finds. The detector checks the SBOM against the package (the package folder trust and the confined reads
///     apply), and the embedded SBOM merger merges what it describes. Handled by design: an
///     <see cref="SbomException"/> with any code except SBM9001; an SBOM that cannot be used is reported with the
///     returned information and warnings SBM3030 to SBM3033.
/// </remarks>
internal static class EmbeddedSbomTarget
{
    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the embedded SBOM.</param>
    /// <exception cref="FuzzCrashException">Thrown when SbomMark contained an unexpected failure or an invariant failed.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        using var scratch = new FuzzScratch();
        var dependency = FixedInputs.WriteRestoredDependency(scratch, "packages");
        scratch.Write($"{dependency}/{ManifestPath(TargetSupport.Decode(data))}", data);
        scratch.Write("publish/Fuzz.App.dll", FixedInputs.Binary);
        scratch.Write("publish/Fuzz.Dep.dll", FixedInputs.Binary);
        var packages = scratch.Folder("packages");
        var assets = scratch.Write("obj/project.assets.json", FixedInputs.AssetsJson(packages));
        TargetSupport.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = scratch.Folder("publish"),
            SubjectName = "Fuzz.App",
            SubjectVersion = "1.0.0",
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            PackageFolders = [packages],
            Timestamp = FixedInputs.Timestamp,
            ConcludeFromDeclared = true
        });
    }

    /// <summary>
    ///     Selects the location of the embedded SBOM in the package from its content.
    /// </summary>
    /// <param name="text">The input, decoded as UTF-8.</param>
    /// <returns>The package-relative path of the SBOM file.</returns>
    private static string ManifestPath(string text)
    {
        if (text.Contains("SPDX-2.2", StringComparison.Ordinal))
        {
            return "_manifest/spdx_2.2/manifest.spdx.json";
        }

        if (text.Contains("spdxVersion", StringComparison.Ordinal))
        {
            return "_manifest/spdx_2.3/manifest.spdx.json";
        }

        return text.Contains("bomFormat", StringComparison.Ordinal)
            ? "_manifest/cyclonedx_1.6/manifest.cdx.json"
            : "_manifest/vendor/sbom.cdx.json";
    }
}
