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
using DemaConsulting.SbomMark.Formats;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Tests.Formats;

/// <summary>
///     Unit tests for the <see cref="FormatDetector"/> class.
/// </summary>
public class FormatDetectorTests
{
    /// <summary>
    ///     Proves that a CycloneDX 1.5 document is detected with its family and version, with or without a byte
    ///     order mark.
    /// </summary>
    [Fact]
    public void FormatDetector_Detect_CycloneDx15_ReturnsFamilyAndVersion()
    {
        // Arrange: a CycloneDX 1.5 document with a byte order mark
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }
            .Concat(Encoding.UTF8.GetBytes("{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"1.5\"}"))
            .ToArray();

        // Act: detect the format
        var detected = FormatDetector.Detect(bytes);

        // Assert: CycloneDX 1.5, with the text decoded without the mark
        Assert.Equal(new FormatId(FormatFamily.CycloneDx, "1.5"), detected.Format);
        Assert.StartsWith("{", detected.Json, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an SPDX 2.2 document is detected from its raw spdxVersion.
    /// </summary>
    [Fact]
    public void FormatDetector_Detect_Spdx22_ReturnsFamilyAndVersion()
    {
        // Act: detect the format of an SPDX 2.2 document
        var detected = FormatDetector.Detect(Encoding.UTF8.GetBytes("{\"spdxVersion\":\"SPDX-2.2\"}"));

        // Assert: SPDX 2.2
        Assert.Equal(new FormatId(FormatFamily.Spdx, "2.2"), detected.Format);
    }

    /// <summary>
    ///     Proves that an SPDX 3 JSON-LD document is rejected with SBM1004 naming SPDX and its version.
    /// </summary>
    [Fact]
    public void FormatDetector_Detect_Spdx30JsonLd_Sbm1004NamesSpdx30()
    {
        // Arrange: an SPDX 3.0 JSON-LD document
        var bytes = Encoding.UTF8.GetBytes("{\"@context\":\"https://spdx.org/rdf/3.0.0/spdx-context.jsonld\",\"@graph\":[]}");

        // Act: detect the format
        var exception = Assert.Throws<SbomException>(() => FormatDetector.Detect(bytes));

        // Assert: SBM1004 names SPDX 3.0.0
        Assert.Equal("SBM1004", exception.Diagnostics[0].Code);
        Assert.Contains("SPDX 3.0.0", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that CycloneDX versions outside 1.4 to 1.6 are rejected with SBM1004 naming the version.
    /// </summary>
    [Fact]
    public void FormatDetector_Detect_UnsupportedCycloneDxVersion_Sbm1004()
    {
        foreach (var version in new[] { "1.3", "1.8" })
        {
            // Arrange: a CycloneDX document of the version
            var bytes = Encoding.UTF8.GetBytes("{\"bomFormat\":\"CycloneDX\",\"specVersion\":\"" + version + "\"}");

            // Act: detect the format
            var exception = Assert.Throws<SbomException>(() => FormatDetector.Detect(bytes));

            // Assert: SBM1004 names the version
            Assert.Equal("SBM1004", exception.Diagnostics[0].Code);
            Assert.Contains("CycloneDX " + version, exception.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that JSON that is not an SBOM is rejected with SBM1003.
    /// </summary>
    [Fact]
    public void FormatDetector_Detect_PlainJson_Sbm1003()
    {
        foreach (var json in new[] { "{\"name\":\"x\"}", "[1,2,3]" })
        {
            // Act: detect the format of JSON without SBOM markers
            var exception = Assert.Throws<SbomException>(() => FormatDetector.Detect(Encoding.UTF8.GetBytes(json)));

            // Assert: SBM1003
            Assert.Equal("SBM1003", exception.Diagnostics[0].Code);
        }
    }

    /// <summary>
    ///     Proves that content that is not JSON, including empty content, is rejected with SBM1002.
    /// </summary>
    [Fact]
    public void FormatDetector_Detect_NotJson_Sbm1002()
    {
        foreach (var content in new[] { "SPDXVersion: SPDX-2.3", string.Empty, "<bom/>" })
        {
            // Act: detect the format
            var exception = Assert.Throws<SbomException>(() => FormatDetector.Detect(Encoding.UTF8.GetBytes(content)));

            // Assert: SBM1002 with error severity
            Assert.Equal("SBM1002", exception.Diagnostics[0].Code);
            Assert.Equal(SbomSeverity.Error, exception.Diagnostics[0].Severity);
        }
    }
}
