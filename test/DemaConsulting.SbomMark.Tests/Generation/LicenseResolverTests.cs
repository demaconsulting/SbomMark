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
///     Unit tests of the <c>LicenseResolver</c> class.
/// </summary>
public class LicenseResolverTests
{
    /// <summary>
    ///     Proves the license rules: an expression is declared, a licenses.nuget.org URL is declared, an unknown URL
    ///     is unresolved, an invalid expression is reported and none gives a warning.
    /// </summary>
    [Fact]
    public void LicenseResolver_Resolve_Rules_DeclaredConcludedAndUnresolved()
    {
        // Arrange
        var model = new SbomModel();
        var diagnostics = new DiagnosticList();
        var resolver = new LicenseResolver(model, diagnostics);
        NuspecInfo Nuspec(string metadata)
        {
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(PackageFixture.Nuspec("X", "1.0.0", metadata)));
            return NuspecInfo.Parse(stream);
        }

        // Act
        var expression = resolver.Resolve(Nuspec("<license type=\"expression\">MIT OR Apache-2.0</license>"), "X", _ => null, false);
        var nugetUrl = resolver.Resolve(Nuspec("<licenseUrl>https://licenses.nuget.org/MIT</licenseUrl>"), "X", _ => null, false);
        var unknownUrl = resolver.Resolve(Nuspec("<licenseUrl>https://example.org/license</licenseUrl>"), "X", _ => null, false);
        var invalid = resolver.Resolve(Nuspec("<license type=\"expression\">NOT A LICENSE</license>"), "X", _ => null, false);
        var none = resolver.Resolve(Nuspec(string.Empty), "X", _ => null, false);

        // Assert
        Assert.Equal("MIT OR Apache-2.0", expression.Declared.ToString());
        Assert.Equal("MIT", nugetUrl.Declared.ToString());
        Assert.Null(nugetUrl.Provenance);
        Assert.Equal(LicenseValue.NoAssertion, unknownUrl.Declared);
        Assert.Equal(LicenseValue.NoAssertion, invalid.Declared);
        Assert.Equal(LicenseValue.NoAssertion, none.Declared);
        Assert.Equal(["SBM1104", "SBM3004"], diagnostics.ToList().Select(d => d.Code));
    }

    /// <summary>
    ///     Proves that the license URLs of the .NET Foundation repositories that point at the MIT license file are
    ///     concluded as MIT with the provenance of the URL table, whatever the case and the file extension, while the
    ///     shared Microsoft license link of old packages is not guessed at.
    /// </summary>
    [Fact]
    public void LicenseResolver_Resolve_DotNetFoundationUrls_ConcludedMit()
    {
        // Arrange
        var resolver = new LicenseResolver(new SbomModel(), new DiagnosticList());
        NuspecInfo Nuspec(string url)
        {
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(PackageFixture.Nuspec("X", "1.0.0", $"<licenseUrl>{url}</licenseUrl>")));
            return NuspecInfo.Parse(stream);
        }

        // Act
        var standard = resolver.Resolve(Nuspec("https://github.com/dotnet/standard/blob/master/LICENSE.TXT"), "NETStandard.Library", _ => null, false);
        var runtime = resolver.Resolve(Nuspec("http://github.com/dotnet/runtime/blob/main/LICENSE.TXT"), "Microsoft.NETCore.Platforms", _ => null, false);
        var shared = resolver.Resolve(Nuspec("http://go.microsoft.com/fwlink/?LinkId=329770"), "Microsoft.NETCore.Platforms", _ => null, false);

        // Assert
        Assert.Equal("MIT", standard.Concluded.ToString());
        Assert.Equal(LicenseProvenance.UrlTable, standard.Provenance);
        Assert.Equal("MIT", runtime.Concluded.ToString());
        Assert.Equal(LicenseValue.NoAssertion, shared.Concluded);
    }

    /// <summary>
    ///     Proves that an unresolved license of a component that does not ship is the information SBM3045 and not the
    ///     warning SBM3004, for an unknown URL and for no license information, and that the licenses stay NOASSERTION.
    /// </summary>
    [Fact]
    public void LicenseResolver_Resolve_UnresolvedWhenNotShipped_IsInformationSbm3045()
    {
        // Arrange
        var diagnostics = new DiagnosticList();
        var resolver = new LicenseResolver(new SbomModel(), diagnostics);
        NuspecInfo Nuspec(string metadata)
        {
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(PackageFixture.Nuspec("X", "1.0.0", metadata)));
            return NuspecInfo.Parse(stream);
        }

        // Act
        var url = resolver.Resolve(Nuspec("<licenseUrl>http://go.microsoft.com/fwlink/?LinkId=329770</licenseUrl>"), "Build.Only", _ => null, false, ships: false);
        var none = resolver.Resolve(Nuspec(string.Empty), "Build.Only", _ => null, false, ships: false);
        var shipped = resolver.Resolve(Nuspec(string.Empty), "Shipped", _ => null, false, ships: true);

        // Assert
        Assert.Equal(LicenseValue.NoAssertion, url.Declared);
        Assert.Equal(LicenseValue.NoAssertion, none.Concluded);
        Assert.Equal(LicenseValue.NoAssertion, shipped.Declared);
        var list = diagnostics.ToList();
        Assert.Equal(2, list.Count);
        var info = Assert.Single(list, d => d.Code == "SBM3045");
        var warning = Assert.Single(list, d => d.Code == "SBM3004");
        Assert.Equal(SbomSeverity.Info, info.Severity);
        Assert.Contains("Build.Only", info.Message, StringComparison.Ordinal);
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("Shipped", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the license reference id depends on the text: another text gives another id.
    /// </summary>
    [Fact]
    public void LicenseResolver_LicenseRefId_DependsOnText()
    {
        // Act
        var one = LicenseResolver.LicenseRefId("A.B", "text one");
        var two = LicenseResolver.LicenseRefId("A.B", "text two");

        // Assert
        Assert.NotEqual(one, two);
        Assert.StartsWith("LicenseRef-sbommark-A.B-", one, StringComparison.Ordinal);
    }
}
