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

using DemaConsulting.SbomMark.Fuzz.Targets;

namespace DemaConsulting.SbomMark.Tests.Fuzz;

/// <summary>
///     Replays the committed seed corpora of the fuzz harness through its targets on every test run.
/// </summary>
/// <remarks>
///     <para>
///         The fuzz harness (<c>fuzz/DemaConsulting.SbomMark.Fuzz</c>) drives sixteen targets, each a real SbomMark
///         code path that reads untrusted input, with inputs that SharpFuzz instruments and libFuzzer mutates. This
///         class compiles the same target source files into the test assembly and runs every committed input once,
///         so a defect that the fuzzer once found (kept as a <c>regression-*.seed</c> file) cannot return unnoticed,
///         and the targets themselves cannot silently rot. Nothing here depends on SharpFuzz, libFuzzer, the network,
///         or the clock.
///     </para>
///     <para>
///         These tests are also the evidence of the SharpFuzz and LibFuzzer requirements: a seed is exactly the kind
///         of file that libFuzzer saves for a crashing, hanging, or memory-hungry input, and replaying it exercises
///         the code that the instrumentation makes visible to the fuzzer. An empty or missing corpus fails, so a
///         target without inputs is never a silent pass.
///     </para>
/// </remarks>
public class FuzzCorpusReplayTests
{
    /// <summary>
    ///     How long one seed may take in a target before the replay reports a hang. A seed is a few kilobytes and a
    ///     target handles it in well under a second, so the deadline is generous (the fuzzer itself calls a hang after
    ///     30 seconds) and only a real hang, never a slow machine, reaches it.
    /// </summary>
    private static readonly TimeSpan SeedDeadline = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     Verifies that every input of the CycloneDX corpus is handled by the SBOM target.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_CycloneDxTarget_EverySeed_IsHandled() => ReplayCorpus("cyclonedx");

    /// <summary>
    ///     Verifies that every input of the SPDX corpus is handled by the SBOM target.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_SpdxTarget_EverySeed_IsHandled() => ReplayCorpus("spdx");

    /// <summary>
    ///     Verifies that every input of the decoration corpus is handled by the decoration target.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_DecorationTarget_EverySeed_IsHandled() => ReplayCorpus("decoration");

    /// <summary>
    ///     Verifies that every input of the variable file corpus is handled by the variables target.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_VariablesTarget_EverySeed_IsHandled() => ReplayCorpus("variables");

    /// <summary>
    ///     Verifies that every input of the license policy corpus is handled by the license policy target.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_LicensePolicyTarget_EverySeed_IsHandled() => ReplayCorpus("license-policy");

    /// <summary>
    ///     Verifies that every input of the license expression corpus is handled by the license expression target.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_LicenseExpressionTarget_EverySeed_IsHandled() => ReplayCorpus("license-expression");

    /// <summary>
    ///     Verifies that every input of the package URL corpus is handled by the purl target.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_PurlTarget_EverySeed_IsHandled() => ReplayCorpus("purl");

    /// <summary>
    ///     Verifies that every input of the version range corpus is handled by the version range target.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_VersionRangeTarget_EverySeed_IsHandled() => ReplayCorpus("version-range");

    /// <summary>
    ///     Verifies that every input of the pattern corpus is handled by the glob target.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_GlobTarget_EverySeed_IsHandled() => ReplayCorpus("glob");

    /// <summary>
    ///     Verifies that every input of the package corpus is handled by the package operations target.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_NupkgTarget_EverySeed_IsHandled() => ReplayCorpus("nupkg");

    /// <summary>
    ///     Verifies that every input of the package generation corpus is handled by the generate target.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_GenerateTarget_EverySeed_IsHandled() => ReplayCorpus("generate");

    /// <summary>
    ///     Verifies that every input of the assets file corpus is handled by the assets target.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_AssetsTarget_EverySeed_IsHandled() => ReplayCorpus("assets");

    /// <summary>
    ///     Verifies that every input of the dependency manifest corpus is handled by the deps target.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_DepsTarget_EverySeed_IsHandled() => ReplayCorpus("deps");

    /// <summary>
    ///     Verifies that every input of the input SBOM corpus is handled by the input SBOM target.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_InputSbomTarget_EverySeed_IsHandled() => ReplayCorpus("input-sbom");

    /// <summary>
    ///     Verifies that every input of the embedded SBOM corpus is handled by the embedded SBOM target.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_EmbeddedSbomTarget_EverySeed_IsHandled() => ReplayCorpus("embedded-sbom");

    /// <summary>
    ///     Verifies that every input of the NuGet XML corpus is handled by the XML target.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_XmlTarget_EverySeed_IsHandled() => ReplayCorpus("xml");

    /// <summary>
    ///     Verifies that every target has at least one seed, so that no target is replayed over nothing.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_Seeds_EveryTarget_HasAtLeastOneSeed()
    {
        // Arrange - the targets without a seed
        var withoutSeed = FuzzTargets.Names.Where(name => Seeds(name).Count == 0).ToList();

        // Assert
        Assert.True(withoutSeed.Count == 0, $"Targets without a seed: {string.Join(", ", withoutSeed)}");
    }

    /// <summary>
    ///     Verifies that every corpus folder belongs to a registered target and every target has a corpus folder, so
    ///     a renamed target cannot silently leave its seeds out of the replay.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_Registry_CorpusFolders_MatchTargets()
    {
        // Arrange - the corpus folders that exist next to the tests
        var corpusRoot = Path.Join(AppContext.BaseDirectory, "Fuzz", "Corpus");
        var folders = Directory.Exists(corpusRoot)
            ? Directory.GetDirectories(corpusRoot).Select(folder => Path.GetFileName(folder)).Order(StringComparer.Ordinal).ToList()
            : [];

        // Assert - the registry and the corpus folders name the same targets, and the registry is not empty
        Assert.NotEmpty(FuzzTargets.Names);
        Assert.Equal(FuzzTargets.Names, folders);
    }

    /// <summary>
    ///     Verifies that a target reports an internal error that SbomMark contained as a defect, and accepts a coded
    ///     refusal of the input as its handled outcome.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_Target_InternalError_IsReportedAsCrash()
    {
        // Arrange - the containment of an unexpected failure, and an ordinary refusal of an input
        var contained = DiagnosticCatalog.Exception(DiagnosticCatalog.InternalError, "boom", null, new InvalidOperationException("boom"));
        var refused = DiagnosticCatalog.Exception("SBM1002", "not JSON", null, null);

        // Act
        var crash = Assert.Throws<FuzzCrashException>(() => TargetSupport.ThrowIfDefect(contained));
        TargetSupport.ThrowIfDefect(refused);

        // Assert - the crash names the contained failure and keeps it as its cause
        Assert.Contains("boom", crash.Message, StringComparison.Ordinal);
        Assert.Same(contained, crash.InnerException);
    }

    /// <summary>
    ///     Verifies that the replay deadline reports a target that never returns as a failure that names the seed,
    ///     and that a target that returns in time, or throws, is reported as before.
    /// </summary>
    [Fact]
    public void FuzzCorpusReplay_Deadline_HangingTarget_IsReportedAsFailure()
    {
        // Arrange - a seed file, a target that blocks until released, a quick target, and a throwing target
        using var release = new ManualResetEventSlim(false);
        var seed = Seeds("purl")[0];
        FuzzTargetAction hanging = _ => release.Wait();
        FuzzTargetAction quick = _ => { };
        FuzzTargetAction throwing = _ => throw new InvalidOperationException("boom");

        try
        {
            // Act
            var hangResult = Replay(hanging, seed, TimeSpan.FromMilliseconds(200));
            var quickResult = Replay(quick, seed, TimeSpan.FromSeconds(30));
            var throwResult = Replay(throwing, seed, TimeSpan.FromSeconds(30));

            // Assert - the hang names the seed and the deadline; the other two behave as without a deadline
            Assert.NotNull(hangResult);
            Assert.StartsWith(Path.GetFileName(seed), hangResult, StringComparison.Ordinal);
            Assert.Contains("did not finish within 0.2 seconds (a hang)", hangResult, StringComparison.Ordinal);
            Assert.Null(quickResult);
            Assert.Equal($"{Path.GetFileName(seed)}: InvalidOperationException: boom", throwResult);
        }
        finally
        {
            // Let the blocked thread finish; it is a background thread, so it could not hold the process either way
            release.Set();
        }
    }

    /// <summary>
    ///     Replays every seed of a target and fails with the name of each seed that exposed a defect.
    /// </summary>
    /// <param name="target">The name of the target.</param>
    private static void ReplayCorpus(string target)
    {
        // Arrange - an empty corpus would replay nothing and pass vacuously
        var seeds = Seeds(target);
        Assert.NotEmpty(seeds);
        var action = FuzzTargets.Get(target);

        // Act - every seed is replayed so that all defects are reported at once
        var failures = seeds.Select(seed => Replay(action, seed)).Where(failure => failure != null).ToList();

        // Assert
        Assert.True(failures.Count == 0, $"Seeds of target '{target}' that exposed a defect:{Environment.NewLine}{string.Join(Environment.NewLine, failures)}");
    }

    /// <summary>
    ///     Gets the seed files of a target, in ordinal order.
    /// </summary>
    /// <param name="target">The name of the target.</param>
    /// <returns>The paths of the seed files; empty when the corpus folder does not exist.</returns>
    private static List<string> Seeds(string target)
    {
        var folder = Path.Join(AppContext.BaseDirectory, "Fuzz", "Corpus", target);
        return Directory.Exists(folder)
            ? [.. Directory.EnumerateFiles(folder, "*.seed").Order(StringComparer.Ordinal)]
            : [];
    }

    /// <summary>
    ///     Runs one seed through a target.
    /// </summary>
    /// <param name="action">The target.</param>
    /// <param name="seed">The path of the seed file.</param>
    /// <returns>A description of the defect the seed exposed, or null when the target handled it.</returns>
    private static string? Replay(FuzzTargetAction action, string seed) => Replay(action, seed, SeedDeadline);

    /// <summary>
    ///     Runs one seed through a target on a background task and gives up on it after a deadline, so that a target
    ///     that hangs fails the test instead of hanging the whole test run.
    /// </summary>
    /// <remarks>
    ///     The task runs on a thread-pool thread, which is a background thread: a target that never returns keeps its
    ///     thread, but cannot keep the test process alive. Only a time deadline is enforced here; memory exhaustion is
    ///     found by the scheduled libFuzzer runs, which cap the memory of the process.
    /// </remarks>
    /// <param name="action">The target.</param>
    /// <param name="seed">The path of the seed file.</param>
    /// <param name="deadline">How long the target may take.</param>
    /// <returns>A description of the defect the seed exposed, or null when the target handled it.</returns>
    private static string? Replay(FuzzTargetAction action, string seed, TimeSpan deadline)
    {
        var name = Path.GetFileName(seed);
        var data = File.ReadAllBytes(seed);
        var task = Task.Run(() => action(data));
        try
        {
            return task.Wait(deadline)
                ? null
                : $"{name}: did not finish within {deadline.TotalSeconds:0.###} seconds (a hang)";
        }
        // Generic catch is justified: any exception that escapes a target is the defect this test reports. The task
        // wraps it in an AggregateException, whose base exception is the one the target threw.
        catch (AggregateException ex)
        {
            var inner = ex.GetBaseException();
            return $"{name}: {inner.GetType().Name}: {inner.Message}";
        }
    }
}
