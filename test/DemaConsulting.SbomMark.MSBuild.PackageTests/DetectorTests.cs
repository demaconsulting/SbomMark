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

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     Package tests of the <c>SbomMarkDetectors</c> property, which selects the standard detectors that find the
///     dependencies of the package (decision D31).
/// </summary>
public class DetectorTests
{
    /// <summary>
    ///     Proves that the default and the explicit standard detector both succeed, and that the dependencies
    ///     record the detector that found them.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_DetectorsStandard_ProvenanceWithDefaultAndNamed()
    {
        // Arrange: the same project, packed with and without the property
        using var byDefault = PackageTestHarness.Prepare("Direct");
        using var named = PackageTestHarness.Prepare("Direct");

        // Act
        byDefault.Pack("SampleLib.csproj", "-p:SbomMarkTimestamp=2026-01-02T03:04:05Z").Succeeded();
        named.Pack("SampleLib.csproj", "-p:SbomMarkTimestamp=2026-01-02T03:04:05Z", "-p:SbomMarkDetectors=project-assets").Succeeded();
        var defaultSbom = PackageTestHarness.EntryText(byDefault.OnlyPackage("SampleLib.*.nupkg"), SbomJson.CycloneDxEntry);
        var namedSbom = PackageTestHarness.EntryText(named.OnlyPackage("SampleLib.*.nupkg"), SbomJson.CycloneDxEntry);

        // Assert: the provenance is there with the default and with the named standard detector
        Assert.Contains("sbommark:detector", defaultSbom, StringComparison.Ordinal);
        Assert.Contains("project-assets", defaultSbom, StringComparison.Ordinal);
        Assert.Contains("project-assets", namedSbom, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a detector name that no standard detector has fails the pack with SBM3024, because the
    ///     extension loads no other detector and a typo must not silently find no dependencies.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_DetectorsUnknown_FailsWithDetectorCode()
    {
        // Arrange
        using var workspace = PackageTestHarness.Prepare("Direct");

        // Act
        var result = workspace.Pack("SampleLib.csproj", "-p:SbomMarkDetectors=vendor-list");

        // Assert
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("SBM3024", result.Output, StringComparison.Ordinal);
    }
}
