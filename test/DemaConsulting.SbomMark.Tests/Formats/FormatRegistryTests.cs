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


using DemaConsulting.SbomMark.Formats;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Corpus;
using static DemaConsulting.SbomMark.Tests.Formats.FormatsTestSupport;

namespace DemaConsulting.SbomMark.Tests.Formats;

/// <summary>
///     Unit tests for the <see cref="FormatRegistry"/> class and its adapters <see cref="CycloneDxJsonFormat"/> and
///     <see cref="SpdxJsonFormat"/>.
/// </summary>
public class FormatRegistryTests
{
    /// <summary>
    ///     Proves that every supported family and version has a reader of that family.
    /// </summary>
    /// <param name="family">The name of the format family.</param>
    /// <param name="version">The format version.</param>
    [Theory]
    [InlineData("CycloneDx", "1.4")]
    [InlineData("CycloneDx", "1.5")]
    [InlineData("CycloneDx", "1.6")]
    [InlineData("CycloneDx", "1.7")]
    [InlineData("Spdx", "2.2")]
    [InlineData("Spdx", "2.3")]
    public void FormatRegistry_FindReader_SupportedVersion_ReturnsReaderOfFamily(string family, string version)
    {
        // Act: find the reader
        var reader = FormatRegistry.FindReader(new FormatId(Family(family), version));

        // Assert: a reader of the family that lists the version
        Assert.NotNull(reader);
        Assert.Equal(Family(family), reader.Family);
        Assert.Contains(version, reader.Versions);
    }

    /// <summary>
    ///     Proves that an unsupported family and version has no reader.
    /// </summary>
    /// <param name="family">The name of the format family.</param>
    /// <param name="version">The format version.</param>
    [Theory]
    [InlineData("CycloneDx", "1.3")]
    [InlineData("CycloneDx", "1.8")]
    [InlineData("CycloneDx", "2.3")]
    [InlineData("Spdx", "2.1")]
    [InlineData("Spdx", "3.0.1")]
    [InlineData("Spdx", "1.6")]
    public void FormatRegistry_FindReader_UnsupportedVersion_ReturnsNull(string family, string version)
    {
        // Act / Assert: no reader
        Assert.Null(FormatRegistry.FindReader(new FormatId(Family(family), version)));
    }

    /// <summary>
    ///     Proves that each public format value has a writer that writes the latest supported version of its family.
    /// </summary>
    /// <param name="format">The public format value.</param>
    /// <param name="family">The name of the expected family.</param>
    /// <param name="version">The expected version.</param>
    [Theory]
    [InlineData(SbomFormat.CycloneDx, "CycloneDx", "1.6")]
    [InlineData(SbomFormat.Spdx, "Spdx", "2.3")]
    public void FormatRegistry_GetWriter_DefinedFormat_WritesLatestVersion(SbomFormat format, string family, string version)
    {
        // Act: get the writer
        var writer = FormatRegistry.GetWriter(format);

        // Assert: the writer of the format and its output version
        Assert.Equal(format, writer.Format);
        Assert.Equal(new FormatId(Family(family), version), writer.Output);
    }

    /// <summary>
    ///     Proves that an undefined public format value has no writer.
    /// </summary>
    [Fact]
    public void FormatRegistry_GetWriter_UndefinedFormat_ThrowsArgumentOutOfRange()
    {
        // Act / Assert: an undefined value is rejected
        Assert.Throws<ArgumentOutOfRangeException>(() => FormatRegistry.GetWriter((SbomFormat)42));
    }

    /// <summary>
    ///     Proves that the adapters read and write their own family: the CycloneDX adapter writes CycloneDX 1.6 and
    ///     reads it back, and the SPDX adapter writes SPDX 2.3 and reads it back.
    /// </summary>
    /// <param name="format">The public format value.</param>
    /// <param name="versionMember">The JSON member that holds the written version.</param>
    /// <param name="writtenVersion">The written version text.</param>
    [Theory]
    [InlineData(SbomFormat.CycloneDx, "specVersion", "1.6")]
    [InlineData(SbomFormat.Spdx, "spdxVersion", "SPDX-2.3")]
    public void FormatRegistry_Adapters_WriteAndReadTheirFamily(SbomFormat format, string versionMember, string writtenVersion)
    {
        // Arrange: a canonical model and the writer of the format
        var model = CorpusModels.Minimal("1.0.0");
        ModelOrdering.Canonicalize(model);
        var writer = FormatRegistry.GetWriter(format);

        // Act: write with the adapter, then read with the reader of the written version
        var json = writer.Write(model, Identity, new DiagnosticList());
        var reader = FormatRegistry.FindReader(writer.Output)!;
        var loaded = reader.Read(new DetectedFormat(writer.Output, json), new DiagnosticList());

        // Assert: the written version and the subject read back
        Assert.Equal(writtenVersion, System.Text.Json.JsonDocument.Parse(json).RootElement.GetProperty(versionMember).GetString());
        Assert.Equal(writer.Output, loaded.SourceFormat);
        Assert.Equal("Demo.Minimal", Assert.Single(loaded.Components.Values).Name);
    }

    /// <summary>
    ///     Parses the name of a format family.
    /// </summary>
    /// <param name="name">The name, for example <c>Spdx</c>.</param>
    /// <returns>The family.</returns>
    private static FormatFamily Family(string name) => (FormatFamily)Enum.Parse(typeof(FormatFamily), name);
}
