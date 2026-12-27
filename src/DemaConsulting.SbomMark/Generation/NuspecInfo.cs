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
///     A dependency declared in a nuspec.
/// </summary>
/// <param name="Id">The package id.</param>
/// <param name="Range">The version range text, or null.</param>
/// <param name="Include">The <c>include</c> attribute (the asset types that flow to the consumer), or null.</param>
/// <param name="Exclude">The <c>exclude</c> attribute (the asset types that do not flow), or null.</param>
internal sealed record NuspecDependency(string Id, string? Range, string? Include = null, string? Exclude = null)
{
    /// <summary>
    ///     The asset types whose flow makes a dependency a dependency of the consumer at run time: the assets that the
    ///     consumer compiles against, runs, or links.
    /// </summary>
    private static readonly string[] RuntimeAssets = ["compile", "runtime", "native"];

    /// <summary>
    ///     Gets whether any compile, runtime or native asset of the dependency flows to the consumer. NuGet writes
    ///     <c>exclude="Build,Analyzers"</c> on every ordinary dependency, so that attribute alone is no evidence; a
    ///     dependency is build-only only when its <c>include</c> and <c>exclude</c> leave none of the three asset types
    ///     (decision D69). Without either attribute every asset flows.
    /// </summary>
    public bool FlowsToConsumer
    {
        get
        {
            var included = Tokens(Include);
            var excluded = Tokens(Exclude);
            if (excluded.Contains("all"))
            {
                return false;
            }

            var allIncluded = included.Count == 0 || included.Contains("all");
            return RuntimeAssets.Any(asset => (allIncluded || included.Contains(asset)) && !excluded.Contains(asset));
        }
    }

    /// <summary>
    ///     Splits an asset list into its lowercase tokens.
    /// </summary>
    /// <param name="text">The attribute text, or null.</param>
    /// <returns>The tokens; empty for no text.</returns>
    private static HashSet<string> Tokens(string? text) =>
        text == null
            ? []
            : text.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries)
                .Select(token => token.Trim().ToLowerInvariant())
                .Where(token => token.Length > 0)
                .ToHashSet(StringComparer.Ordinal);
}

/// <summary>
///     A dependency group of a nuspec: the dependencies of one target framework, or the dependencies that no group holds.
/// </summary>
/// <param name="TargetFramework">The target framework text of the group as written, or null for the dependencies outside any group.</param>
/// <param name="Dependencies">The dependencies of the group, in file order; empty for an empty group.</param>
internal sealed record NuspecDependencyGroup(string? TargetFramework, IReadOnlyList<NuspecDependency> Dependencies);

/// <summary>
///     The metadata of a package read from its <c>.nuspec</c> file.
/// </summary>
/// <remarks>
///     Parsed namespace-agnostically (nuspec files exist in several schema versions) with DTD processing
///     prohibited. Immutable after <see cref="Parse"/>.
/// </remarks>
internal sealed class NuspecInfo
{
    /// <summary>
    ///     The largest nuspec that is parsed, in bytes.
    /// </summary>
    internal const long MaxBytes = 4L * 1024 * 1024;

    /// <summary>
    ///     Gets the package id, or an empty string when the nuspec has none.
    /// </summary>
    public string Id { get; private set; } = string.Empty;

    /// <summary>
    ///     Gets the version text as written, or an empty string.
    /// </summary>
    public string Version { get; private set; } = string.Empty;

    /// <summary>
    ///     Gets the authors text as written (trimmed), or null. Use <see cref="NormalizeAuthors"/> to infer a supplier.
    /// </summary>
    public string? Authors { get; private set; }

    /// <summary>
    ///     Gets the description, or null.
    /// </summary>
    public string? Description { get; private set; }

    /// <summary>
    ///     Gets the copyright statement, or null.
    /// </summary>
    public string? Copyright { get; private set; }

    /// <summary>
    ///     Gets the project URL, or null.
    /// </summary>
    public string? ProjectUrl { get; private set; }

    /// <summary>
    ///     Gets the type of the license element (<c>expression</c> or <c>file</c>), or null.
    /// </summary>
    public string? LicenseType { get; private set; }

    /// <summary>
    ///     Gets the content of the license element (an expression or a package-relative file path), or null.
    /// </summary>
    public string? License { get; private set; }

    /// <summary>
    ///     Gets the deprecated license URL, or null.
    /// </summary>
    public string? LicenseUrl { get; private set; }

    /// <summary>
    ///     Gets the repository URL, or null.
    /// </summary>
    public string? RepositoryUrl { get; private set; }

    /// <summary>
    ///     Gets whether the package marks itself as a development dependency.
    /// </summary>
    public bool DevelopmentDependency { get; private set; }

    /// <summary>
    ///     Gets the names of the package types that the <c>packageTypes</c> element declares, each once (compared without
    ///     regard to case, the first spelling kept), in file order; empty when the nuspec declares none.
    /// </summary>
    public IReadOnlyList<string> PackageTypes { get; private set; } = [];

    /// <summary>
    ///     Gets whether the package declares the <c>DotnetTool</c> package type, which makes the package an application
    ///     (decision D76).
    /// </summary>
    public bool IsDotnetTool => PackageTypes.Contains("DotnetTool", StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     Gets the dependencies of all dependency groups, each package id once (the first range wins).
    /// </summary>
    public IReadOnlyList<NuspecDependency> Dependencies { get; private set; } = [];

    /// <summary>
    ///     Gets the dependency groups in file order: one per <c>group</c> element, and one without a target framework
    ///     for the dependencies that stand outside any group. The flat <see cref="Dependencies"/> is the union.
    /// </summary>
    public IReadOnlyList<NuspecDependencyGroup> DependencyGroups { get; private set; } = [];

    /// <summary>
    ///     Parses a nuspec.
    /// </summary>
    /// <param name="content">The readable stream of the nuspec.</param>
    /// <returns>The parsed metadata.</returns>
    /// <exception cref="XmlException">Thrown when the content is not well-formed XML or is larger than <see cref="MaxBytes"/>.</exception>
    public static NuspecInfo Parse(Stream content)
    {
        // The nuspec of a package cache is untrusted data: read at most one byte more than the limit
        var bytes = BoundedReader.ReadBytes(content, MaxBytes) ??
                    throw new XmlException("the nuspec is larger than " + (MaxBytes / (1024 * 1024)).ToString(System.Globalization.CultureInfo.InvariantCulture) + " MiB");
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        using var reader = XmlReader.Create(new MemoryStream(bytes, false), settings);
        var document = XDocument.Load(reader);
        var metadata = document.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "metadata");
        var info = new NuspecInfo();
        if (metadata == null)
        {
            return info;
        }

        string? Text(string name) =>
            metadata.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value is { } value && value.Trim().Length > 0
                ? value.Trim()
                : null;

        info.Id = Text("id") ?? string.Empty;
        info.Version = Text("version") ?? string.Empty;
        info.Authors = Text("authors");
        info.Description = Text("description");
        info.Copyright = Text("copyright");
        info.ProjectUrl = Text("projectUrl");
        info.LicenseUrl = Text("licenseUrl");
        info.DevelopmentDependency = string.Equals(Text("developmentDependency"), "true", StringComparison.OrdinalIgnoreCase);

        var license = metadata.Elements().FirstOrDefault(e => e.Name.LocalName == "license");
        if (license != null && license.Value.Trim().Length > 0)
        {
            info.LicenseType = (string?)license.Attribute("type") ?? "expression";
            info.License = license.Value.Trim();
        }

        info.RepositoryUrl = metadata.Elements().FirstOrDefault(e => e.Name.LocalName == "repository") is { } repository
            ? (string?)repository.Attribute("url")
            : null;

        info.PackageTypes = [.. metadata.Elements().Where(e => e.Name.LocalName == "packageTypes")
            .SelectMany(e => e.Elements().Where(t => t.Name.LocalName == "packageType"))
            .Select(t => ((string?)t.Attribute("name"))?.Trim())
            .OfType<string>()
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)];

        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var dependencies = new List<NuspecDependency>();
        foreach (var dependency in metadata.Descendants().Where(e => e.Name.LocalName == "dependency"))
        {
            var id = (string?)dependency.Attribute("id");
            if (id is null || id.Trim().Length == 0)
            {
                continue;
            }

            var read = new NuspecDependency(
                id,
                (string?)dependency.Attribute("version"),
                (string?)dependency.Attribute("include"),
                (string?)dependency.Attribute("exclude"));
            if (!seen.TryGetValue(id, out var index))
            {
                seen[id] = dependencies.Count;
                dependencies.Add(read);
            }
            else if (read.FlowsToConsumer && !dependencies[index].FlowsToConsumer)
            {
                // The first range wins, but a group in which the assets flow is the evidence that they do (decision D69)
                dependencies[index] = dependencies[index] with { Include = read.Include, Exclude = read.Exclude };
            }
        }

        info.Dependencies = dependencies;
        info.DependencyGroups = ReadGroups(metadata);
        return info;
    }

    /// <summary>
    ///     Normalizes the comma-separated authors of a nuspec to a list of names joined by a comma and a space
    ///     (decision D66), for the supplier and the manufacturer that decision D11 infers from the authors.
    /// </summary>
    /// <param name="authors">The authors text, or null.</param>
    /// <returns>
    ///     The names, each trimmed, empty names dropped, joined by a comma and a space; the text of a single author
    ///     unchanged; or null when there is no name.
    /// </returns>
    internal static string? NormalizeAuthors(string? authors)
    {
        if (authors == null)
        {
            return null;
        }

        var names = authors.Split(',')
            .Select(name => name.Trim())
            .Where(name => name.Length > 0)
            .ToList();
        return names.Count == 0 ? null : string.Join(", ", names);
    }

    /// <summary>
    ///     Reads the dependency groups of the <c>dependencies</c> element.
    /// </summary>
    /// <param name="metadata">The <c>metadata</c> element.</param>
    /// <returns>The groups in file order; the dependencies outside any group form one group without a framework.</returns>
    private static List<NuspecDependencyGroup> ReadGroups(XElement metadata)
    {
        static NuspecDependency? Read(XElement dependency) =>
            (string?)dependency.Attribute("id") is { } id && id.Trim().Length > 0
                ? new NuspecDependency(
                    id,
                    (string?)dependency.Attribute("version"),
                    (string?)dependency.Attribute("include"),
                    (string?)dependency.Attribute("exclude"))
                : null;

        var groups = new List<NuspecDependencyGroup>();
        var ungrouped = new List<NuspecDependency>();
        foreach (var container in metadata.Elements().Where(e => e.Name.LocalName == "dependencies"))
        {
            foreach (var child in container.Elements())
            {
                if (child.Name.LocalName == "group")
                {
                    var framework = ((string?)child.Attribute("targetFramework"))?.Trim();
                    groups.Add(new NuspecDependencyGroup(
                        framework is { Length: > 0 } ? framework : null,
                        [.. child.Elements().Where(e => e.Name.LocalName == "dependency").Select(Read).OfType<NuspecDependency>()]));
                }
                else if (child.Name.LocalName == "dependency" && Read(child) is { } dependency)
                {
                    ungrouped.Add(dependency);
                }
            }
        }

        if (ungrouped.Count > 0)
        {
            groups.Add(new NuspecDependencyGroup(null, ungrouped));
        }

        return groups;
    }
}
