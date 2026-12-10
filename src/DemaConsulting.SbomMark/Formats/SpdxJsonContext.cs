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


using System.Text.Json.Serialization;

namespace DemaConsulting.SbomMark.Formats;

/// <summary>
///     The System.Text.Json source-generated serialization context of SbomMark's own SPDX JSON types.
/// </summary>
/// <remarks>
///     <para>
///         The options produce the SPDX JSON text that SbomMark writes: two-space indentation, camel-case property
///         names (explicit names for <c>SPDXID</c>), members with a null value omitted, the default JavaScript encoder
///         (non-ASCII and HTML-sensitive characters escaped as upper-case <c>\uXXXX</c>), and the ISO 8601 date and
///         time format of System.Text.Json. Reading is strict JSON and matches property names case-sensitively; members
///         that the types do not declare are kept in their <c>Extensions</c>.
///     </para>
///     <para>
///         Source generation keeps the serializer free of reflection, so the same code runs on every target framework,
///         including <c>netstandard2.0</c> with the System.Text.Json package. <see cref="Default"/> is immutable and
///         thread-safe.
///     </para>
/// </remarks>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(SpdxJsonDocument))]
[JsonSerializable(typeof(List<SpdxJsonRelationship>))]
[JsonSerializable(typeof(List<SpdxJsonExternalRef>))]
[JsonSerializable(typeof(List<SpdxJsonChecksum>))]
internal sealed partial class SpdxJsonContext : JsonSerializerContext
{
}

/// <summary>
///     The relationship types of the SPDX 2.3 schema (<c>relationshipType</c>).
/// </summary>
/// <remarks>
///     Read in any letter case; the specification spells them with underscores, and a hyphen is not accepted.
///     Stateless and thread-safe.
/// </remarks>
internal sealed class SpdxRelationshipTypeConverter() : EnumeratedStringConverter(Values, false)
{
    /// <summary>
    ///     The relationship types in their specification spelling.
    /// </summary>
    public static readonly string[] Values =
    [
        "VARIANT_OF", "COPY_OF", "PATCH_FOR", "TEST_DEPENDENCY_OF", "CONTAINED_BY", "DATA_FILE_OF",
        "OPTIONAL_COMPONENT_OF", "ANCESTOR_OF", "GENERATES", "CONTAINS", "OPTIONAL_DEPENDENCY_OF", "FILE_ADDED",
        "DEV_DEPENDENCY_OF", "DEPENDENCY_OF", "BUILD_DEPENDENCY_OF", "DESCRIBES", "PREREQUISITE_FOR",
        "HAS_PREREQUISITE", "PROVIDED_DEPENDENCY_OF", "DYNAMIC_LINK", "DESCRIBED_BY", "METAFILE_OF",
        "DEPENDENCY_MANIFEST_OF", "PATCH_APPLIED", "RUNTIME_DEPENDENCY_OF", "TEST_OF", "TEST_TOOL_OF", "DEPENDS_ON",
        "FILE_MODIFIED", "DISTRIBUTION_ARTIFACT", "DOCUMENTATION_OF", "GENERATED_FROM", "STATIC_LINK", "OTHER",
        "BUILD_TOOL_OF", "TEST_CASE_OF", "PACKAGE_OF", "AMENDS", "DESCENDANT_OF", "FILE_DELETED",
        "EXPANDED_FROM_ARCHIVE", "DEV_TOOL_OF", "EXAMPLE_OF", "REQUIREMENT_DESCRIPTION_FOR", "SPECIFICATION_FOR",
    ];
}

/// <summary>
///     The primary package purposes of the SPDX 2.3 schema (<c>primaryPackagePurpose</c>).
/// </summary>
/// <remarks>
///     Read in any letter case; the specification spells them with underscores, and a hyphen is not accepted.
///     Stateless and thread-safe.
/// </remarks>
internal sealed class SpdxPurposeConverter() : EnumeratedStringConverter(Values, false)
{
    /// <summary>
    ///     The purposes in their specification spelling.
    /// </summary>
    public static readonly string[] Values =
    [
        "APPLICATION", "FRAMEWORK", "LIBRARY", "CONTAINER", "OPERATING_SYSTEM", "DEVICE", "FIRMWARE", "SOURCE",
        "ARCHIVE", "FILE", "INSTALL", "OTHER",
    ];
}

/// <summary>
///     The file types of the SPDX 2.3 schema (<c>fileTypes</c>).
/// </summary>
/// <remarks>
///     Read in any letter case. Stateless and thread-safe.
/// </remarks>
internal sealed class SpdxFileTypeConverter() : EnumeratedStringConverter(Values, false)
{
    /// <summary>
    ///     The file types in their specification spelling.
    /// </summary>
    public static readonly string[] Values =
        ["OTHER", "DOCUMENTATION", "IMAGE", "VIDEO", "ARCHIVE", "SPDX", "APPLICATION", "SOURCE", "BINARY", "TEXT", "AUDIO"];
}

/// <summary>
///     The list of file types of an SPDX file, each one an SPDX 2.3 file type.
/// </summary>
/// <remarks>
///     Stateless and thread-safe.
/// </remarks>
internal sealed class SpdxFileTypeListConverter() : EnumeratedStringListConverter(new SpdxFileTypeConverter());

/// <summary>
///     The checksum algorithms of the SPDX 2.3 schema (<c>checksum.algorithm</c>).
/// </summary>
/// <remarks>
///     Read in any letter case, with a hyphen or an underscore (SPDX 2.2 documents use both). Stateless and
///     thread-safe.
/// </remarks>
internal sealed class SpdxChecksumAlgorithmConverter() : EnumeratedStringConverter(Values, true)
{
    /// <summary>
    ///     The checksum algorithms in their specification spelling.
    /// </summary>
    public static readonly string[] Values =
    [
        "SHA1", "BLAKE3", "SHA3-384", "SHA256", "SHA384", "BLAKE2b-512", "BLAKE2b-256", "SHA3-512", "MD2", "ADLER32",
        "MD4", "SHA3-256", "BLAKE2b-384", "SHA512", "MD6", "MD5", "SHA224",
    ];
}

/// <summary>
///     The external reference categories of the SPDX 2.3 schema (<c>referenceCategory</c>).
/// </summary>
/// <remarks>
///     Read in any letter case, with a hyphen or an underscore (SPDX 2.2 documents use <c>PACKAGE_MANAGER</c>); written
///     in the SPDX 2.3 spelling, for example <c>PACKAGE-MANAGER</c>. Stateless and thread-safe.
/// </remarks>
internal sealed class SpdxReferenceCategoryConverter() : EnumeratedStringConverter(Values, true)
{
    /// <summary>
    ///     The categories in their specification spelling.
    /// </summary>
    public static readonly string[] Values = ["OTHER", "PERSISTENT-ID", "SECURITY", "PACKAGE-MANAGER"];
}
