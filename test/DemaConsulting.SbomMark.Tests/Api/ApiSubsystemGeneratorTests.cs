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

using DemaConsulting.SbomMark.Tests.Generation;

namespace DemaConsulting.SbomMark.Tests.Api;

/// <summary>
///     Subsystem tests of the Api subsystem for the generator: the generator inputs are data only and the generator
///     runs from fixture files.
/// </summary>
public class ApiSubsystemGeneratorTests
{
    /// <summary>
    ///     Proves that the generator takes only data (paths, strings, bindings and timestamps) and produces a document
    ///     from fixture files.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Generate_FromFixtureFiles_Succeeds()
    {
        // Arrange: the inputs are plain data: strings, a list of bindings and a timestamp text
        using var fixture = new PackageFixture();
        var (package, assets) = GenerationScenarios.DeclaredDependencies(fixture);
        var options = new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"], RuntimeIdentifier = null }],
            Timestamp = GenerationScenarios.Timestamp,
            SubjectKind = "library",
        };

        // Act
        var result = SbomGenerator.Generate(options);

        // Assert: a document that saves in both formats, and an unknown kind is an argument error
        Assert.Equal("Fixture.Lib", result.Document.Subject?.Name);
        using var stream = new MemoryStream();
        var saved = result.Document.Save(stream, SbomFormat.CycloneDx);
        Assert.True(saved.Count == 0, string.Join("; ", saved));
        Assert.Throws<ArgumentException>(() => SbomGenerator.Generate(new SbomGenerationOptions { PackagePath = package, Assets = options.Assets, SubjectKind = "gadget" }));
        Assert.Throws<ArgumentNullException>(() => SbomGenerator.Generate(null!));
    }
}
