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


using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Tests.Model;

/// <summary>
///     Unit tests for the <see cref="SpdxLicenseList"/> class.
/// </summary>
public class SpdxLicenseListTests
{
    /// <summary>
    ///     Proves that a license identifier in any letter case returns its canonical spelling.
    /// </summary>
    [Fact]
    public void SpdxLicenseList_TryGetLicense_MixedCase_ReturnsCanonicalId()
    {
        // Act: look up a mixed-case identifier
        var found = SpdxLicenseList.TryGetLicense("aPaChE-2.0", out var canonical, out var deprecated);

        // Assert: the canonical spelling of a current license
        Assert.True(found);
        Assert.Equal("Apache-2.0", canonical);
        Assert.False(deprecated);
        Assert.False(SpdxLicenseList.TryGetLicense("Not-A-License", out _, out _));
    }

    /// <summary>
    ///     Proves that exception identifiers are found in their own table.
    /// </summary>
    [Fact]
    public void SpdxLicenseList_TryGetException_KnownException_Found()
    {
        // Act: look up an exception and a license in the exception table
        var exception = SpdxLicenseList.TryGetException("classpath-exception-2.0", out var canonical, out _);
        var license = SpdxLicenseList.TryGetException("MIT", out _, out _);

        // Assert: only the exception is found
        Assert.True(exception);
        Assert.Equal("Classpath-exception-2.0", canonical);
        Assert.False(license);
    }

    /// <summary>
    ///     Proves that a deprecated identifier is found and flagged.
    /// </summary>
    [Fact]
    public void SpdxLicenseList_TryGetLicense_DeprecatedId_ReportsDeprecated()
    {
        // Act: look up a deprecated identifier
        var found = SpdxLicenseList.TryGetLicense("GPL-2.0", out _, out var deprecated);

        // Assert: found and deprecated
        Assert.True(found);
        Assert.True(deprecated);
    }

    /// <summary>
    ///     Proves that the embedded list reports its version and holds the full list.
    /// </summary>
    [Fact]
    public void SpdxLicenseList_Version_EmbeddedList_Reported()
    {
        // Act: read the list version and sizes
        var version = SpdxLicenseList.Version;

        // Assert: the SPDX License List data release of the data file, with every license and exception
        Assert.Equal("3.27.0", version);
        Assert.Equal(699, SpdxLicenseList.LicenseCount);
        Assert.Equal(79, SpdxLicenseList.ExceptionCount);
    }
}
