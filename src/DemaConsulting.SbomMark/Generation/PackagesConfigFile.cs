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

using System.Xml;
using System.Xml.Linq;

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     One <c>package</c> entry of a <c>packages.config</c> file.
/// </summary>
/// <param name="Id">The package id.</param>
/// <param name="Version">The version text as written.</param>
/// <param name="TargetFramework">The <c>targetFramework</c> attribute, or null.</param>
/// <param name="DevelopmentDependency">True when the entry carries <c>developmentDependency="true"</c>.</param>
/// <param name="UserInstalled">True when the entry carries <c>userInstalled="true"</c>.</param>
internal sealed record PackagesConfigEntry(
    string Id,
    string Version,
    string? TargetFramework,
    bool DevelopmentDependency,
    bool UserInstalled);

/// <summary>
///     The packages that a <c>packages.config</c> file lists (decision D35).
/// </summary>
/// <remarks>
///     The file is a flat list of what a project asked for. It is read namespace-agnostically with DTD processing
///     prohibited and no resolver, from a file of at most <see cref="MaxBytes"/>. An entry without a valid id or
///     version is reported and skipped; an entry that repeats an id with another version is reported and the first one
///     wins; an entry that repeats an id and version with another framework is kept (the node gets both frameworks).
///     Immutable after <see cref="Read"/>; stateless and thread-safe.
/// </remarks>
internal sealed class PackagesConfigFile
{
    /// <summary>
    ///     The largest file that is read, in bytes.
    /// </summary>
    internal const long MaxBytes = 4L * 1024 * 1024;

    /// <summary>
    ///     Gets the usable entries in file order.
    /// </summary>
    public IReadOnlyList<PackagesConfigEntry> Entries { get; private init; } = [];

    /// <summary>
    ///     Gets the number of entries that were skipped because they could not be used; a list with skipped entries is
    ///     not a complete statement of the packages of the project.
    /// </summary>
    public int SkippedEntries { get; private init; }

    /// <summary>
    ///     Reads a <c>packages.config</c> file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="diagnostics">Receives SBM3036 for a file or an entry that cannot be used.</param>
    /// <returns>The file, or null when it is missing, too large or not well-formed.</returns>
    public static PackagesConfigFile? Read(string path, DiagnosticList diagnostics)
    {
        if (LoadDocument(path, diagnostics) is not { } document)
        {
            return null;
        }

        var entries = new List<PackagesConfigEntry>();
        var skipped = 0;
        var byId = new Dictionary<string, PackagesConfigEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var element in (document.Root?.Elements() ?? []).Where(e => e.Name.LocalName == "package"))
        {
            var id = ((string?)element.Attribute("id"))?.Trim();
            var versionText = ((string?)element.Attribute("version"))?.Trim();
            if (id is not { Length: > 0 } || !IsPackageId(id))
            {
                diagnostics.Add(DiagnosticCatalog.PackagesConfigIncomplete, path + " (an entry has no valid id: '" + id + "')");
                skipped++;
                continue;
            }

            if (versionText is not { Length: > 0 } || !NuGetVersion.TryParse(versionText, out _))
            {
                diagnostics.Add(DiagnosticCatalog.PackagesConfigIncomplete, path + " (" + id + " has no valid version: '" + versionText + "')");
                skipped++;
                continue;
            }

            var framework = ((string?)element.Attribute("targetFramework"))?.Trim();
            var entry = new PackagesConfigEntry(
                id,
                versionText,
                framework is { Length: > 0 } ? framework : null,
                IsTrue(element, "developmentDependency"),
                IsTrue(element, "userInstalled"));
            if (byId.TryGetValue(id, out var first) &&
                !string.Equals(NuGetVersion.Normalize(first.Version), NuGetVersion.Normalize(versionText), StringComparison.OrdinalIgnoreCase))
            {
                diagnostics.Add(DiagnosticCatalog.PackagesConfigIncomplete, path + " (" + id + " is listed with " + first.Version + " and " + versionText + "; the first is used)");
                skipped++;
                continue;
            }

            byId.TryAdd(id, entry);
            entries.Add(entry);
        }

        return new PackagesConfigFile { Entries = entries, SkippedEntries = skipped };
    }

    /// <summary>
    ///     Loads the XML document of a <c>packages.config</c> file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="diagnostics">Receives SBM3036 for a file that cannot be used.</param>
    /// <returns>The document, or null when the file is missing, too large or not well-formed.</returns>
    private static XDocument? LoadDocument(string path, DiagnosticList diagnostics)
    {
        try
        {
            // The limit is enforced on the bytes of the opened stream (one byte more is read), not on a size that was
            // looked at before the open, so a file that grows cannot defeat it
            byte[]? bytes;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                bytes = BoundedReader.ReadBytes(stream, MaxBytes);
            }

            if (bytes == null)
            {
                diagnostics.Add(DiagnosticCatalog.PackagesConfigIncomplete, path + " (larger than " + (MaxBytes / (1024 * 1024)).ToString(System.Globalization.CultureInfo.InvariantCulture) + " MiB)");
                return null;
            }

            using var reader = XmlReader.Create(new MemoryStream(bytes, false), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            return XDocument.Load(reader);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            diagnostics.Add(DiagnosticCatalog.PackagesConfigIncomplete, path + " (the file does not exist)");
            return null;
        }
        catch (Exception ex) when (ex is XmlException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            diagnostics.Add(DiagnosticCatalog.PackagesConfigIncomplete, path + " (" + ex.Message + ")");
            return null;
        }
    }

    /// <summary>
    ///     Checks whether a text is a NuGet package id: letters, digits, <c>.</c>, <c>_</c> and <c>-</c>, with at least
    ///     one letter or digit. An id becomes a folder name, so nothing else is accepted.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <returns>True when the id is usable.</returns>
    internal static bool IsPackageId(string id) =>
        id.Any(char.IsAsciiLetterOrDigit) && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-');

    /// <summary>
    ///     Checks whether an attribute is <c>true</c>.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The attribute name.</param>
    /// <returns>True when the attribute is present with the value <c>true</c>, without regard to case.</returns>
    private static bool IsTrue(XElement element, string name) =>
        string.Equals(((string?)element.Attribute(name))?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
}
