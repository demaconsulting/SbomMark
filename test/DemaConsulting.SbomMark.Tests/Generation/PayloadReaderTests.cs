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
///     Unit tests of the <c>PayloadReader</c> class.
/// </summary>
public class PayloadReaderTests
{
    /// <summary>
    ///     Proves that the payload reader applies the exclusion list, hashes the files and reads the nuspec.
    /// </summary>
    [Fact]
    public void PayloadReader_Read_Package_ExcludesPartsHashesAndReadsNuspec()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var (package, _) = GenerationScenarios.DeclaredDependencies(fixture);

        // Act
        var diagnostics = new DiagnosticList();
        var payload = PayloadReader.Read(package, diagnostics);

        // Assert: the library and the nuspec are the payload; the nuspec yields the identity
        Assert.Equal(["Fixture.Lib.nuspec", "lib/net10.0/Fixture.Lib.dll"], payload.Entries.Select(e => e.Path).OrderBy(p => p, StringComparer.Ordinal));
        Assert.Equal("Fixture.Lib", payload.Nuspec?.Id);
        Assert.Equal(["Declared.Pkg"], payload.Nuspec!.Dependencies.Select(d => d.Id));
        Assert.All(payload.Entries, e => Assert.Equal(3, e.Hashes.Count));
        Assert.True(diagnostics.IsEmpty);
    }

    /// <summary>
    ///     Proves that a package with only its nuspec is reported as an empty payload (SBM3008).
    /// </summary>
    [Fact]
    public void PayloadReader_Read_OnlyNuspec_WarnsEmptyPayload()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var package = fixture.WriteNupkg("empty.nupkg", PackageFixture.Nuspec("Empty", "1.0.0"), new Dictionary<string, byte[]>(), "Empty.nuspec");

        // Act
        var diagnostics = new DiagnosticList();
        PayloadReader.Read(package, diagnostics);

        // Assert
        Assert.Equal(["SBM3008"], diagnostics.ToList().Select(d => d.Code));
    }
}
