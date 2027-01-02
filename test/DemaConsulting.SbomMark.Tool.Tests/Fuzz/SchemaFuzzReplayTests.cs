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

namespace DemaConsulting.SbomMark.Tool.Tests.Fuzz;

/// <summary>
///     Replays the committed seed corpus of the <c>schema</c> target of the fuzz harness on every test run.
/// </summary>
/// <remarks>
///     The fuzz harness (<c>fuzz/DemaConsulting.SbomMark.Fuzz</c>) drives the schema validation of the <c>validate</c>
///     command with the <c>schema</c> target, whose source file this assembly compiles (the core library tests compile
///     the other targets, which need the core library only). Every committed input runs once, so a defect that the
///     fuzzer once found (kept as a <c>regression-*.seed</c> file) cannot return unnoticed, and the target itself cannot
///     silently rot. An empty or missing corpus fails, so the target is never a silent pass. Nothing here depends on
///     SharpFuzz, libFuzzer, the network, or the clock.
/// </remarks>
public class SchemaFuzzReplayTests
{
    /// <summary>
    ///     How long one seed may take in the target before the replay reports a hang (the fuzzer itself calls a hang
    ///     after 30 seconds).
    /// </summary>
    private static readonly TimeSpan SeedDeadline = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     Verifies that every input of the schema corpus is handled by the schema target.
    /// </summary>
    [Fact]
    public void SchemaFuzzReplay_SchemaTarget_EverySeed_IsHandled()
    {
        // Arrange - an empty corpus would replay nothing and pass vacuously
        var folder = Path.Join(AppContext.BaseDirectory, "Fuzz", "Corpus", "schema");
        var seeds = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.seed").Order(StringComparer.Ordinal).ToList()
            : [];
        Assert.NotEmpty(seeds);

        // Act - every seed is replayed so that all defects are reported at once
        var failures = seeds.Select(Replay).Where(failure => failure != null).ToList();

        // Assert
        Assert.True(failures.Count == 0, $"Seeds of target 'schema' that exposed a defect:{Environment.NewLine}{string.Join(Environment.NewLine, failures)}");
    }

    /// <summary>
    ///     Runs one seed through the target on a background task and gives up on it after a deadline, so that a target
    ///     that hangs fails the test instead of hanging the whole test run.
    /// </summary>
    /// <param name="seed">The path of the seed file.</param>
    /// <returns>A description of the defect the seed exposed, or null when the target handled it.</returns>
    private static string? Replay(string seed)
    {
        var name = Path.GetFileName(seed);
        var data = File.ReadAllBytes(seed);
        var task = Task.Run(() => SchemaTarget.Run(data));
        try
        {
            return task.Wait(SeedDeadline)
                ? null
                : $"{name}: did not finish within {SeedDeadline.TotalSeconds:0.###} seconds (a hang)";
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
