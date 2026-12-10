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

using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of the <c>DependencyClassifier</c> class.
/// </summary>
public class DependencyClassifierTests
{
    /// <summary>
    ///     Proves that a package file name in the assets file that escapes the package folder is not opened: a file
    ///     outside the folder with the same bytes as a payload file does not attribute that payload file to the package.
    /// </summary>
    [Fact]
    public void DependencyClassifier_Classify_FileNameEscapesPackageFolder_NotAttributed()
    {
        // Arrange: the payload DLL is byte-identical to a file outside the package cache that the assets file names
        // through a traversal, and the package folder itself holds no such file
        using var fixture = new PackageFixture();
        File.WriteAllBytes(Path.Combine(fixture.Root, "outside.dll"), PackageFixture.Binary("outside"));
        fixture.AddCachedPackage("Evil.Pkg", "1.0.0", "<authors>Evil</authors><license type=\"expression\">MIT</license>");
        var assets = fixture.Assets("Fixture.Evil")
            .Package("Evil.Pkg", "1.0.0", ["../../../outside.dll"], direct: true, suppress: true)
            .Write();
        var package = fixture.WriteNupkg(
            "fixture.evil.1.0.0.nupkg",
            PackageFixture.Nuspec("Fixture.Evil", "1.0.0", "<authors>DEMA Consulting</authors>"),
            new Dictionary<string, byte[]> { ["lib/net10.0/outside.dll"] = PackageFixture.Binary("outside") },
            "Fixture.Evil.nuspec");

        // Act
        var result = SbomGenerator.Generate(GenerationScenarios.Options(package, assets));
        var model = GenerationScenarios.ModelOf(result);

        // Assert: the payload file stays with the subject, is reported as unattributed, and the package is build-only
        var evil = GenerationScenarios.Find(model, "Evil.Pkg");
        Assert.False(GenerationScenarios.ContainsFile(model, evil, "lib/net10.0/outside.dll"));
        Assert.Contains(result.Diagnostics, d => d.Code == "SBM3016");
        Assert.Equal([DependencyScope.Development], GenerationScenarios.Scopes(model, evil));
    }
}
