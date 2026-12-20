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
///     Fuzz target for .NET dependency manifests: generates the SBOM of a fixed publish folder with the input as its
///     <c>Fuzz.App.deps.json</c>.
/// </summary>
/// <remarks>
///     The fixed folder holds the assembly of the application and of a dependency that the seeds name. The folder
///     engine reads every <c>*.deps.json</c> file of the folder, so the dependency manifest reader, the attribution
///     of the payload files to the libraries, the single-file bundle check and the runtime dependency edges all read
///     data of the input. Handled by design: an <see cref="SbomException"/> with any code except SBM9001.
/// </remarks>
internal static class DepsTarget
{
    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the dependency manifest.</param>
    /// <exception cref="FuzzCrashException">Thrown when SbomMark contained an unexpected failure or an invariant failed.</exception>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        using var scratch = new FuzzScratch();
        scratch.Write("publish/Fuzz.App.dll", FixedInputs.Binary);
        scratch.Write("publish/Fuzz.Dep.dll", FixedInputs.Binary);
        scratch.Write("publish/runtimes/linux-x64/native/native.so", [0x7F, 0x45, 0x4C, 0x46, 0x02]);
        scratch.Write("publish/Fuzz.App.deps.json", data);
        TargetSupport.Generate(new SbomGenerationOptions
        {
            PayloadDirectory = scratch.Folder("publish"),
            SubjectName = "Fuzz.App",
            SubjectVersion = "1.0.0",
            Timestamp = FixedInputs.Timestamp,
            ConcludeFromDeclared = true
        });
    }
}
