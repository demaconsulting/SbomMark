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


using System.Reflection;

namespace DemaConsulting.SbomMark.Model;

/// <summary>
///     The SPDX License List identifiers that SbomMark accepts in license expressions.
/// </summary>
/// <remarks>
///     <para>
///         The identifiers come from the embedded resource <c>spdx-license-list.tsv</c>, generated from the SPDX
///         License List data release 3.27.0 (<c>spdx/license-list-data</c>). Every identifier on it is also in the
///         license enumeration of the official CycloneDX <c>spdx.schema.json</c>, so every identifier that SbomMark
///         accepts is valid in the CycloneDX output. Lookups ignore letter case and return the canonical spelling,
///         because SPDX matches identifiers case-insensitively.
///     </para>
///     <para>
///         The list is loaded once, on first use, and is read-only afterwards; all members are thread-safe.
///     </para>
/// </remarks>
internal static class SpdxLicenseList
{
    /// <summary>
    ///     The logical name of the embedded list.
    /// </summary>
    internal const string ResourceName = "DemaConsulting.SbomMark.Model.spdx-license-list.tsv";

    /// <summary>
    ///     The lazily loaded list.
    /// </summary>
    private static readonly Lazy<ListData> Data = new(Load);

    /// <summary>
    ///     Gets the version of the embedded list (for example <c>3.27.0</c>).
    /// </summary>
    public static string Version => Data.Value.ListVersion;

    /// <summary>
    ///     Gets the number of license identifiers in the list.
    /// </summary>
    public static int LicenseCount => Data.Value.Licenses.Count;

    /// <summary>
    ///     Gets the number of exception identifiers in the list.
    /// </summary>
    public static int ExceptionCount => Data.Value.Exceptions.Count;

    /// <summary>
    ///     Looks up a license identifier.
    /// </summary>
    /// <param name="id">The identifier in any letter case.</param>
    /// <param name="canonical">The canonical spelling when found; otherwise null.</param>
    /// <param name="deprecated">True when the identifier is deprecated in the list.</param>
    /// <returns>True when the identifier is on the list.</returns>
    public static bool TryGetLicense(string id, out string? canonical, out bool deprecated) =>
        TryGet(Data.Value.Licenses, id, out canonical, out deprecated);

    /// <summary>
    ///     Looks up a license exception identifier.
    /// </summary>
    /// <param name="id">The identifier in any letter case.</param>
    /// <param name="canonical">The canonical spelling when found; otherwise null.</param>
    /// <param name="deprecated">True when the identifier is deprecated in the list.</param>
    /// <returns>True when the identifier is on the list.</returns>
    public static bool TryGetException(string id, out string? canonical, out bool deprecated) =>
        TryGet(Data.Value.Exceptions, id, out canonical, out deprecated);

    /// <summary>
    ///     Looks up an identifier in one of the two tables.
    /// </summary>
    /// <param name="table">The table to search.</param>
    /// <param name="id">The identifier in any letter case.</param>
    /// <param name="canonical">The canonical spelling when found; otherwise null.</param>
    /// <param name="deprecated">True when the identifier is deprecated.</param>
    /// <returns>True when found.</returns>
    private static bool TryGet(
        Dictionary<string, (string Id, bool Deprecated)> table,
        string id,
        out string? canonical,
        out bool deprecated)
    {
        if (table.TryGetValue(id, out var entry))
        {
            canonical = entry.Id;
            deprecated = entry.Deprecated;
            return true;
        }

        canonical = null;
        deprecated = false;
        return false;
    }

    /// <summary>
    ///     Reads the embedded list.
    /// </summary>
    /// <returns>The parsed list.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the embedded resource is missing or malformed.</exception>
    private static ListData Load()
    {
        var assembly = typeof(SpdxLicenseList).GetTypeInfo().Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
                           ?? throw new InvalidOperationException($"The embedded resource {ResourceName} is missing.");
        using var reader = new StreamReader(stream);

        var data = new ListData();
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            // Skip comments and blank lines; every other line is tab-separated
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            var fields = line.Split('\t');
            if (fields.Length == 2 && fields[0] == "list-version")
            {
                data.ListVersion = fields[1];
                continue;
            }

            if (fields.Length != 3)
            {
                throw new InvalidOperationException($"The embedded resource {ResourceName} has a malformed line.");
            }

            var table = fields[0] == "exception" ? data.Exceptions : data.Licenses;
            table[fields[1]] = (fields[1], fields[2] == "true");
        }

        return data;
    }

    /// <summary>
    ///     The parsed content of the embedded list.
    /// </summary>
    private sealed class ListData
    {
        /// <summary>
        ///     Gets or sets the list version.
        /// </summary>
        public string ListVersion { get; set; } = string.Empty;

        /// <summary>
        ///     Gets the license identifiers, keyed case-insensitively.
        /// </summary>
        public Dictionary<string, (string Id, bool Deprecated)> Licenses { get; } =
            new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        ///     Gets the exception identifiers, keyed case-insensitively.
        /// </summary>
        public Dictionary<string, (string Id, bool Deprecated)> Exceptions { get; } =
            new(StringComparer.OrdinalIgnoreCase);
    }
}
