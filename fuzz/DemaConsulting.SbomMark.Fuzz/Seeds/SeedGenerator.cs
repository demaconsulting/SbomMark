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

using System.Text;
using DemaConsulting.SbomMark.Fuzz.Targets;

namespace DemaConsulting.SbomMark.Fuzz.Seeds;

/// <summary>
///     Generates the seed corpora: small, valid inputs that give the fuzzer a start inside every reader, and a few
///     hostile probes at the known limits.
/// </summary>
/// <remarks>
///     <para>
///         A seed is written as <c>{folder}/{target}/{name}.seed</c>. The extension is deliberate: the seeds are
///         binary or hostile-looking by design and must not be picked up by the spell checker, the YAML linter, the
///         Markdown linter, the formatters or the review tracking, which select files by extension.
///     </para>
///     <para>
///         The SBOM seeds are copies of the test fixtures of the core library, and the decoration and policy seeds are
///         the YAML examples of the user guide, read from the repository that holds the corpus folder, so the seeds
///         follow the formats as they evolve. Every seed is small (at most a few tens of kilobytes) and contains no
///         secret; the package seeds are built in memory with SbomMark itself.
///     </para>
/// </remarks>
internal static class SeedGenerator
{
    /// <summary>
    ///     Writes every seed of every target under a folder, replacing the generated seeds that are already there.
    /// </summary>
    /// <param name="folder">The corpus folder (<c>fuzz/corpus</c> of a repository); a subfolder is created for each target.</param>
    /// <returns>The number of seed files written.</returns>
    /// <exception cref="DirectoryNotFoundException">Thrown when the folder is not inside a SbomMark repository.</exception>
    internal static int Generate(string folder)
    {
        var repository = FindRepository(folder);
        var seeds = TextSeeds.All(repository).Concat(PackageSeeds.All()).ToList();

        // Replace the generated seeds of every target, so a renamed or removed seed does not linger. Seeds that
        // were added by hand are kept: regressions (regression-*.seed) and the inputs that the fuzz campaign found
        // interesting (found-*.seed).
        foreach (var targetFolder in seeds.Select(seed => Path.Join(folder, seed.Target)).Distinct())
        {
            Directory.CreateDirectory(targetFolder);
            Directory.EnumerateFiles(targetFolder, "*.seed")
                .Where(path => !IsKeptSeed(Path.GetFileName(path)))
                .ToList()
                .ForEach(File.Delete);
        }

        seeds.ForEach(seed => File.WriteAllBytes(Path.Join(folder, seed.Target, seed.Name + ".seed"), seed.Data));
        return seeds.Count;
    }

    /// <summary>
    ///     Finds the root of the repository that holds a folder: the nearest folder upward with <c>SbomMark.slnx</c>.
    /// </summary>
    /// <param name="folder">The corpus folder.</param>
    /// <returns>The full path of the repository root.</returns>
    /// <exception cref="DirectoryNotFoundException">Thrown when no such folder exists.</exception>
    private static string FindRepository(string folder)
    {
        for (var current = new DirectoryInfo(Path.GetFullPath(folder)); current != null; current = current.Parent)
        {
            if (File.Exists(Path.Join(current.FullName, "SbomMark.slnx")))
            {
                return current.FullName;
            }
        }

        throw new DirectoryNotFoundException($"'{folder}' is not inside a SbomMark repository (no SbomMark.slnx above it)");
    }

    /// <summary>
    ///     Tells whether a seed file was added by hand and must survive the regeneration of the generated seeds.
    /// </summary>
    /// <param name="fileName">The file name of the seed.</param>
    /// <returns>True for a regression seed and for a seed that the fuzz campaign found.</returns>
    private static bool IsKeptSeed(string fileName) =>
        fileName.StartsWith("regression-", StringComparison.Ordinal) ||
        fileName.StartsWith("found-", StringComparison.Ordinal);

    /// <summary>
    ///     A seed: the target it belongs to, its file name without extension, and its bytes.
    /// </summary>
    /// <param name="Target">The name of the target.</param>
    /// <param name="Name">The file name without the extension.</param>
    /// <param name="Data">The bytes of the seed.</param>
    internal readonly record struct Seed(string Target, string Name, byte[] Data);

    /// <summary>
    ///     Creates a seed from text.
    /// </summary>
    /// <param name="target">The name of the target.</param>
    /// <param name="name">The file name without the extension.</param>
    /// <param name="text">The text, written as UTF-8 without a byte order mark.</param>
    /// <returns>The seed.</returns>
    internal static Seed FromText(string target, string name, string text) =>
        new(target, name, new UTF8Encoding(false).GetBytes(text));

    /// <summary>
    ///     Checks that the registry knows a target, so that a seed cannot be written for a target that does not exist.
    /// </summary>
    /// <param name="target">The name of the target.</param>
    /// <returns>The name.</returns>
    /// <exception cref="ArgumentException">Thrown when no target has the name.</exception>
    internal static string Known(string target) =>
        FuzzTargets.IsRegistered(target) ? target : throw new ArgumentException($"Unknown fuzz target '{target}'", nameof(target));
}
