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
///     Fuzz target for NuGet assets files: generates the SBOM of a fixed publish folder with the input as its
///     <c>project.assets.json</c>.
/// </summary>
/// <remarks>
///     The fixed folder holds the assembly of the project and of a restored dependency, and a fixed package folder
///     holds that dependency as a NuGet restore leaves it. The assets file is bound for <c>net10.0</c> and the package
///     folders that it records are not trusted, so the reads stay inside the scratch folder. The assets reader, the
///     assets detector, the dependency graph, the classification, the metadata of the restored package and the folder
///     engine all read data of the input. Handled by design: an <see cref="SbomException"/> with any code except
///     SBM9001, for example SBM3001 (unreadable assets file) and SBM3002 (framework not in the file).
/// </remarks>
internal static class AssetsTarget
{
    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the assets file.</param>
    /// <exception cref="FuzzCrashException">Thrown when SbomMark contained an unexpected failure or an invariant failed.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        using var scratch = new FuzzScratch();
        FixedInputs.WriteRestoredDependency(scratch, "packages");
        scratch.Write("publish/Fuzz.App.dll", FixedInputs.Binary);
        scratch.Write("publish/Fuzz.Dep.dll", FixedInputs.Binary);
        var assets = scratch.Write("obj/project.assets.json", data);
        TargetSupport.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = scratch.Folder("publish"),
            SubjectName = "Fuzz.App",
            SubjectVersion = "1.0.0",
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            PackageFolders = [scratch.Folder("packages")],
            Timestamp = FixedInputs.Timestamp,
            ConcludeFromDeclared = true
        });
    }
}
