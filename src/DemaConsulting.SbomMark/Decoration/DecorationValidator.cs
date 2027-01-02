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


using System.Text.RegularExpressions;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Decoration;

/// <summary>
///     Validates the tree of a decoration file against schema v1 and turns it into <see cref="DecorationData"/>.
/// </summary>
/// <remarks>
///     The rules are those of the embedded JSON Schema <c>sbommark-decoration-1.schema.json</c> plus the checks that
///     a JSON Schema cannot express (license syntax, purl canonicalization, references between entries). Every
///     problem is reported with its line and column and validation continues, so one run reports all of them. Not
///     thread-safe: each validation uses its own instance.
/// </remarks>
/// <param name="errors">The error collector.</param>
/// <param name="baseDirectory">The folder that a relative <c>sha512-file</c> path is resolved against, or null for the current folder.</param>
internal sealed partial class DecorationValidator(DecorationErrors errors, string? baseDirectory = null)
{
    private const string HashFileKey = "sha512-file";
    private const string LicenseTextFileKey = "license-text-file";
    private const string CopyrightFileKey = "copyright-file";
    private const string CopyrightPatternKey = "copyright-pattern";
    private const string CopyrightLineKey = "copyright-line";

    /// <summary>
    ///     The longest <c>copyright-pattern</c>, in characters.
    /// </summary>
    private const int MaxPatternLength = 256;
    // The names of the keys that several entries share, and the path suffix of the match of an override
    private const string VersionKey = "version";
    private const string SupplierKey = "supplier";
    private const string ManufacturerKey = "manufacturer";
    private const string LicenseKey = "license";
    private const string ConcludedLicenseKey = "concluded-license";
    private const string DependenciesCompleteKey = "dependencies-complete";
    private const string FilesKey = "files";
    private const string LinkageKey = "linkage";
    private const string ScopeKey = "scope";
    private const string MatchKey = "match";
    private const string MatchPath = ".match";

    /// <summary>
    ///     The kind names of the schema.
    /// </summary>
    private static readonly Dictionary<string, ComponentKind> Kinds = new(StringComparer.Ordinal)
    {
        ["application"] = ComponentKind.Application,
        ["library"] = ComponentKind.Library,
        ["framework"] = ComponentKind.Framework,
        ["container"] = ComponentKind.Container,
        ["operating-system"] = ComponentKind.OperatingSystem,
        ["device"] = ComponentKind.Device,
        ["device-driver"] = ComponentKind.DeviceDriver,
        ["firmware"] = ComponentKind.Firmware,
        ["platform"] = ComponentKind.Platform,
        ["archive"] = ComponentKind.Archive,
        ["data"] = ComponentKind.Data,
        ["other"] = ComponentKind.Other,
    };

    /// <summary>
    ///     The keys of the root mapping.
    /// </summary>
    private static readonly string[] RootKeys = ["schema", "variables", "components", "overrides", "relationships", "waivers"];

    /// <summary>
    ///     The keys of a component entry.
    /// </summary>
    private static readonly string[] ComponentKeys =
    [
        "id", "name", VersionKey, "kind", SupplierKey, ManufacturerKey, "originator", LicenseKey, ConcludedLicenseKey,
        "license-text", LicenseTextFileKey, "copyright", CopyrightFileKey, CopyrightPatternKey, CopyrightLineKey,
        "description", "homepage", "download", "source", "purl", "cpe", "hashes",
        "filename", DependenciesCompleteKey, LinkageKey, FilesKey,
    ];

    /// <summary>
    ///     The keys of an override entry.
    /// </summary>
    private static readonly string[] OverrideKeys =
        [MatchKey, SupplierKey, ManufacturerKey, LicenseKey, ConcludedLicenseKey, DependenciesCompleteKey, ScopeKey, LinkageKey, "source", "description", FilesKey];

    /// <summary>
    ///     The keys of a relationship entry.
    /// </summary>
    private static readonly string[] RelationshipKeys = ["from", "type", ScopeKey, "to", "comment"];

    /// <summary>
    ///     The keys of a waiver entry.
    /// </summary>
    private static readonly string[] WaiverKeys = ["rule", "component", "reason", "reviewed-by", "until"];

    /// <summary>
    ///     The rule and component reference of the waivers read so far, to find a duplicate.
    /// </summary>
    private readonly HashSet<(string Rule, DecorationRef Component)> _waivers = [];

    /// <summary>
    ///     The ids of the components of the file.
    /// </summary>
    private readonly HashSet<string> _ids = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     Validates the root mapping.
    /// </summary>
    /// <param name="root">The root mapping, whose schema key was already checked.</param>
    /// <returns>The data; meaningful only when no error was collected.</returns>
    public DecorationData Validate(YamlMappingNode root)
    {
        var data = new DecorationData { SchemaVersion = 1 };
        CheckKeys(root, RootKeys, "the top level");
        // The queries are lazy: each item is read, and counted, before the next one, so the index of an item is the
        // number of the items accepted so far
        foreach (var component in Items(root.Find("components"), "components")
                     .Select(node => ReadComponent(node, data.Components.Count))
                     .OfType<DecoratedComponent>())
        {
            data.Components.Add(component);
        }

        foreach (var decorationOverride in Items(root.Find("overrides"), "overrides")
                     .Select(node => ReadOverride(node, data.Overrides.Count))
                     .OfType<DecorationOverride>())
        {
            data.Overrides.Add(decorationOverride);
        }

        foreach (var relationship in Items(root.Find("relationships"), "relationships")
                     .Select(node => ReadRelationship(node, data.Relationships.Count))
                     .OfType<DecorationRelationship>())
        {
            data.Relationships.Add(relationship);
        }

        foreach (var waiver in Items(root.Find("waivers"), "waivers")
                     .Select(node => ReadWaiver(node, data.Waivers.Count))
                     .OfType<DecorationWaiver>())
        {
            data.Waivers.Add(waiver);
        }

        return data;
    }

    /// <summary>
    ///     Reports the keys of a mapping that the schema does not know.
    /// </summary>
    /// <param name="map">The mapping.</param>
    /// <param name="allowed">The allowed keys.</param>
    /// <param name="where">Where the mapping is, for the message.</param>
    private void CheckKeys(YamlMappingNode map, string[] allowed, string where)
    {
        foreach (var key in map.Entries.Select(e => e.Key).Where(k => !allowed.Contains(k.Value, StringComparer.Ordinal)))
        {
            errors.Add(DiagnosticCatalog.DecorationUnknownKey, key, $"unknown key '{key.Value}' in {where}");
        }
    }

    /// <summary>
    ///     Gets the items of an optional sequence.
    /// </summary>
    /// <param name="node">The node, or null when the key is absent.</param>
    /// <param name="name">The key name.</param>
    /// <returns>The items; empty when the key is absent or not a sequence (which is reported).</returns>
    private List<YamlNode> Items(YamlNode? node, string name)
    {
        switch (node)
        {
            case null:
                return [];
            case YamlSequenceNode sequence:
                return sequence.Items;
            default:
                errors.Add(DiagnosticCatalog.InvalidDecorationValue, node, $"'{name}' must be a list");
                return [];
        }
    }

    /// <summary>
    ///     Reads one component entry.
    /// </summary>
    /// <param name="node">The entry.</param>
    /// <param name="index">The index of the entry, for messages.</param>
    /// <returns>The component, or null when the entry is not a mapping.</returns>
    private DecoratedComponent? ReadComponent(YamlNode node, int index)
    {
        var where = $"components[{index}]";
        if (!AsMapping(node, where, out var map))
        {
            return null;
        }

        CheckKeys(map, ComponentKeys, where);
        var component = new DecoratedComponent
        {
            Id = String(map, "id", where, required: true) ?? string.Empty,
            Name = String(map, "name", where, required: true) ?? string.Empty,
            Version = String(map, VersionKey, where),
            Kind = ReadKind(map, where),
            Supplier = ReadSupplier(map.Find(SupplierKey), where + ".supplier", allowUnknown: true),
            Manufacturer = ReadParty(map.Find(ManufacturerKey), where + ".manufacturer"),
            Originator = ReadParty(map.Find("originator"), where + ".originator"),
            Copyright = String(map, "copyright", where),
            Description = String(map, "description", where),
            Homepage = Url(map, "homepage", where),
            Download = Url(map, "download", where),
            Source = Url(map, "source", where),
            Purl = Purl(map.Find("purl"), where + ".purl"),
            Cpe = Cpe(map, where),
            FileName = String(map, "filename", where),
            DependenciesComplete = Bool(map, DependenciesCompleteKey, where),
            Linkage = ReadLinkage(map, where),
        };
        CheckId(map, component.Id, where);
        ReadHashes(map.Find("hashes"), component, where + ".hashes");
        ReadFiles(map.Find(FilesKey), component, where + ".files");
        ReadLicenses(map, component, where);
        return component;
    }

    /// <summary>
    ///     Checks the local id of a component: its syntax and uniqueness.
    /// </summary>
    /// <param name="map">The component mapping.</param>
    /// <param name="id">The id.</param>
    /// <param name="where">The location, for messages.</param>
    private void CheckId(YamlMappingNode map, string id, string where)
    {
        if (id.Length == 0)
        {
            return;
        }

        var node = map.Find("id")!;
        if (!id.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-') || id == "subject")
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, node, $"{where}.id '{id}' must use only a-z, 0-9 and '-', and 'subject' is reserved");
        }
        else if (!_ids.Add(id))
        {
            errors.Add("SBM4006", node, $"the component id '{id}' is defined more than once");
        }
    }

    /// <summary>
    ///     Reads the declared and concluded licenses and the license text of a component.
    /// </summary>
    /// <param name="map">The component mapping.</param>
    /// <param name="component">The component being filled.</param>
    /// <param name="where">The location, for messages.</param>
    private void ReadLicenses(YamlMappingNode map, DecoratedComponent component, string where)
    {
        component.License = License(map, LicenseKey, where);
        component.ConcludedLicense = License(map, ConcludedLicenseKey, where);
        component.LicenseText = String(map, "license-text", where);
        ReadTextFiles(map, component, where);

        var references = new[] { component.License, component.ConcludedLicense }
            .Where(l => l is { IsExpression: true })
            .SelectMany(l => l!.Expression!.GetLicenseRefs())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var textNode = map.Find("license-text");
        var fileNode = map.Find(LicenseTextFileKey);
        if (fileNode != null)
        {
            ReadLicenseTextId(map, component, references, where);
        }
        else if (references.Count > 0 && component.LicenseText == null)
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, map, $"{where}.license-text is required with the license {string.Join(", ", references)}");
        }
        else if (component.LicenseText != null && references.Count != 1)
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, textNode!, $"{where}.license-text needs exactly one LicenseRef- license in license or concluded-license");
        }
    }

    /// <summary>
    ///     Finds the license that <c>license-text-file</c> gives the text of: the one <c>LicenseRef-</c> license, as
    ///     <c>license-text</c> does, or the one listed SPDX license identifier of the component. Exactly one distinct
    ///     atomic identifier may occur across <c>license</c> and <c>concluded-license</c> together, so a listed license
    ///     next to a <c>LicenseRef-</c> one is refused.
    /// </summary>
    /// <param name="map">The component mapping.</param>
    /// <param name="component">The component being filled.</param>
    /// <param name="references">The distinct <c>LicenseRef-</c> identifiers of the component.</param>
    /// <param name="where">The location, for messages.</param>
    private void ReadLicenseTextId(YamlMappingNode map, DecoratedComponent component, List<string> references, string where)
    {
        var fileNode = map.Find(LicenseTextFileKey)!;
        if (map.Find("license-text") != null)
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, fileNode, $"{where}.{LicenseTextFileKey} cannot be combined with license-text; the text comes from one of them");
            return;
        }

        var listed = new[] { component.License, component.ConcludedLicense }
            .Where(l => l is { IsExpression: true })
            .Select(l => l!.Expression!)
            .ToList();

        // Exactly one distinct atomic identifier across both expressions: one LicenseRef- or one listed identifier
        var identifiers = listed
            .SelectMany(e => e.GetAtomicIds())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (identifiers.Count == 1 && references.Count == 1)
        {
            component.LicenseTextId = references[0];
        }
        else if (identifiers.Count == 1 && references.Count == 0 && listed.All(e => e.IsSingleListedId))
        {
            component.LicenseTextId = identifiers[0];
        }
        else
        {
            errors.Add(
                DiagnosticCatalog.InvalidDecorationValue,
                fileNode,
                $"{where}.{LicenseTextFileKey} needs exactly one license identifier in license or concluded-license: one LicenseRef- license or one SPDX license identifier, not an expression");
        }
    }

    /// <summary>
    ///     Reads the keys that take the license text and the copyright from files of the package.
    /// </summary>
    /// <remarks>
    ///     The files are not opened here: a decoration that is only loaded reads nothing. The paths are literal
    ///     package-relative paths (decision D77).
    /// </remarks>
    /// <param name="map">The component mapping.</param>
    /// <param name="component">The component being filled.</param>
    /// <param name="where">The location, for messages.</param>
    private void ReadTextFiles(YamlMappingNode map, DecoratedComponent component, string where)
    {
        component.LicenseTextFile = PackagePath(map, LicenseTextFileKey, where);
        component.CopyrightFile = PackagePath(map, CopyrightFileKey, where);
        var pattern = String(map, CopyrightPatternKey, where);
        var line = String(map, CopyrightLineKey, where);
        var fileNode = map.Find(CopyrightFileKey);
        if (fileNode != null && map.Find("copyright") != null)
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, fileNode, $"{where}.{CopyrightFileKey} cannot be combined with copyright; the copyright comes from one of them");
        }

        foreach (var key in new[] { CopyrightPatternKey, CopyrightLineKey }.Where(k => map.Find(k) != null && fileNode == null))
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find(key)!, $"{where}.{key} needs {CopyrightFileKey}");
        }

        if (map.Find(CopyrightPatternKey) != null && map.Find(CopyrightLineKey) != null)
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find(CopyrightLineKey)!, $"{where}.{CopyrightLineKey} cannot be combined with {CopyrightPatternKey}; name the line by one of them");
            return;
        }

        if (pattern != null)
        {
            component.CopyrightPattern = CopyrightRegex(map.Find(CopyrightPatternKey)!, pattern, where);
        }

        if (line != null)
        {
            if (int.TryParse(line, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number) && number >= 1)
            {
                component.CopyrightLine = number;
            }
            else
            {
                errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find(CopyrightLineKey)!, $"{where}.{CopyrightLineKey} must be a whole number from 1");
            }
        }
    }

    /// <summary>
    ///     Compiles the <c>copyright-pattern</c> expression.
    /// </summary>
    /// <remarks>
    ///     The non-backtracking engine matches in time linear in the line, so a pattern cannot make the application
    ///     slow; it does not support look-around assertions and back-references, which are reported as invalid here.
    /// </remarks>
    /// <param name="node">The node of the pattern, for the position.</param>
    /// <param name="pattern">The pattern text.</param>
    /// <param name="where">The location, for messages.</param>
    /// <returns>The expression, or null when the pattern is not valid.</returns>
    private System.Text.RegularExpressions.Regex? CopyrightRegex(YamlNode node, string pattern, string where)
    {
        if (pattern.Length > MaxPatternLength)
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, node, $"{where}.{CopyrightPatternKey} is longer than {MaxPatternLength} characters");
            return null;
        }

        try
        {
            return new System.Text.RegularExpressions.Regex(
                pattern,
                System.Text.RegularExpressions.RegexOptions.CultureInvariant | System.Text.RegularExpressions.RegexOptions.NonBacktracking,
                TimeSpan.FromSeconds(5));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, node, $"{where}.{CopyrightPatternKey} is not a valid regular expression (look-around assertions and back-references are not supported): {ex.Message}");
            return null;
        }
    }

    /// <summary>
    ///     Reads a literal package-relative path.
    /// </summary>
    /// <param name="map">The mapping.</param>
    /// <param name="key">The key.</param>
    /// <param name="where">The location, for messages.</param>
    /// <returns>The path with <c>/</c> separators and no leading <c>./</c>, or null when absent or not valid.</returns>
    private string? PackagePath(YamlMappingNode map, string key, string where)
    {
        var text = String(map, key, where);
        if (text == null)
        {
            return null;
        }

        var path = text.StartsWith("./", StringComparison.Ordinal) ? text[2..] : text;
        if (path.Length == 0 || path[0] == '/' || path.Contains('\\') || path.Any(c => c is '*' or '?' or < ' ') ||
            (path.Length >= 2 && path[1] == ':') || path.Split('/').Any(s => s is "" or "." or ".."))
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find(key)!, $"{where}.{key} must be a literal path inside the package with '/' separators (no wildcard, '..', drive or leading '/')");
            return null;
        }

        return path;
    }

    /// <summary>
    ///     Reads the kind of a component.
    /// </summary>
    /// <param name="map">The component mapping.</param>
    /// <param name="where">The location, for messages.</param>
    /// <returns>The kind; library when absent.</returns>
    private ComponentKind ReadKind(YamlMappingNode map, string where)
    {
        var text = String(map, "kind", where);
        if (text == null)
        {
            return ComponentKind.Library;
        }

        if (Kinds.TryGetValue(text, out var kind))
        {
            return kind;
        }

        errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find("kind")!, $"{where}.kind '{text}' is not one of {string.Join(", ", Kinds.Keys)}");
        return ComponentKind.Library;
    }

    /// <summary>
    ///     Reads the hashes of a component.
    /// </summary>
    /// <param name="node">The hashes node, or null.</param>
    /// <param name="component">The component being filled.</param>
    /// <param name="where">The location, for messages.</param>
    private void ReadHashes(YamlNode? node, DecoratedComponent component, string where)
    {
        if (node == null)
        {
            return;
        }

        if (!AsMapping(node, where, out var map))
        {
            return;
        }

        CheckKeys(map, ["sha256", "sha512", HashFileKey], where);
        foreach (var (algorithm, key) in new[] { (HashAlgorithmId.Sha256, "sha256"), (HashAlgorithmId.Sha512, "sha512") })
        {
            var text = String(map, key, where);
            if (text == null)
            {
                continue;
            }

            var probe = new ContentHashes();
            if (probe.TryAdd(algorithm, text))
            {
                component.Hashes[algorithm] = probe[algorithm]!;
            }
            else
            {
                errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find(key)!, $"{where}.{key} is not a valid hexadecimal {key} hash");
            }
        }

        ReadHashFile(map, component, where);
    }

    /// <summary>
    ///     Reads the <c>sha512-file</c> key: the path of a file whose SHA-256 and SHA-512 the engine computes when it
    ///     applies the decoration.
    /// </summary>
    /// <remarks>
    ///     The file is not opened here, so loading stays pure. A relative path is resolved against the base directory
    ///     (the folder of the decoration file) or, without one, the current directory.
    /// </remarks>
    /// <param name="map">The hashes mapping.</param>
    /// <param name="component">The component being filled.</param>
    /// <param name="where">The location, for messages.</param>
    private void ReadHashFile(YamlMappingNode map, DecoratedComponent component, string where)
    {
        var path = String(map, HashFileKey, where);
        if (path == null)
        {
            return;
        }

        if (map.Find("sha256") != null || map.Find("sha512") != null)
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find(HashFileKey)!, $"{where}.{HashFileKey} cannot be combined with sha256 or sha512; the file gives both");
            return;
        }

        try
        {
            component.HashFile = Path.GetFullPath(path, baseDirectory ?? Directory.GetCurrentDirectory());
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find(HashFileKey)!, $"{where}.{HashFileKey} is not a valid file path: {ex.Message}");
        }
    }

    /// <summary>
    ///     Reads the file globs of a component.
    /// </summary>
    /// <param name="node">The files node, or null.</param>
    /// <param name="component">The component being filled.</param>
    /// <param name="where">The location, for messages.</param>
    private void ReadFiles(YamlNode? node, DecoratedComponent component, string where) =>
        ReadFiles(node, component.Files, where);

    /// <summary>
    ///     Reads the file globs of a component or an override into a list.
    /// </summary>
    /// <param name="node">The files node, or null.</param>
    /// <param name="files">The list that receives the globs.</param>
    /// <param name="where">The location, for messages.</param>
    private void ReadFiles(YamlNode? node, List<string> files, string where)
    {
        foreach (var item in Items(node, where))
        {
            if (item is not YamlScalarNode scalar)
            {
                errors.Add(DiagnosticCatalog.InvalidDecorationValue, item, $"{where} entries must be strings");
            }
            else if (scalar.Value.Length == 0 || scalar.Value.Contains('\\') || scalar.Value.StartsWith('/'))
            {
                errors.Add(DiagnosticCatalog.InvalidDecorationValue, scalar, $"{where} entry '{scalar.Value}' must be a relative glob with '/' separators");
            }
            else if (!DecorationGlob.IsSupported(scalar.Value))
            {
                errors.Add(DiagnosticCatalog.InvalidDecorationValue, scalar, $"{where} entry is a glob with too many wildcards");
            }
            else
            {
                files.Add(scalar.Value);
            }
        }
    }

    /// <summary>
    ///     Reads one override entry.
    /// </summary>
    /// <param name="node">The entry.</param>
    /// <param name="index">The index of the entry, for messages.</param>
    /// <returns>The override, or null when the entry is not a mapping.</returns>
    private DecorationOverride? ReadOverride(YamlNode node, int index)
    {
        var where = $"overrides[{index}]";
        if (!AsMapping(node, where, out var map))
        {
            return null;
        }

        CheckKeys(map, OverrideKeys, where);
        var result = new DecorationOverride
        {
            Supplier = ReadSupplier(map.Find(SupplierKey), where + ".supplier", allowUnknown: true),
            Manufacturer = ReadParty(map.Find(ManufacturerKey), where + ".manufacturer"),
            License = License(map, LicenseKey, where),
            ConcludedLicense = License(map, ConcludedLicenseKey, where),
            DependenciesComplete = Bool(map, DependenciesCompleteKey, where),
            Scope = ReadScope(map, where),
            Linkage = ReadLinkage(map, where),
            Source = SourceUrl(map, "source", where),
            Description = String(map, "description", where),
        };
        ReadMatch(map, result, where);
        ReadFiles(map.Find(FilesKey), result.Files, where + ".files");
        if (map.Entries.All(e => e.Key.Value == MatchKey))
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, node, $"{where} changes nothing: give at least one value to set");
        }

        return result;
    }

    /// <summary>
    ///     Reads the <c>match</c> of an override: a purl, or a name with an optional exact version.
    /// </summary>
    /// <param name="map">The override mapping.</param>
    /// <param name="target">The override being filled.</param>
    /// <param name="where">The location, for messages.</param>
    private void ReadMatch(YamlMappingNode map, DecorationOverride target, string where)
    {
        var matchNode = map.Find(MatchKey);
        if (matchNode == null)
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, map, $"{where}.match is required");
            return;
        }

        if (!AsMapping(matchNode, where + MatchPath, out var match))
        {
            return;
        }

        CheckKeys(match, ["purl", "name", VersionKey], where + MatchPath);
        target.MatchPurl = Purl(match.Find("purl"), where + ".match.purl");
        target.MatchName = String(match, "name", where + MatchPath);
        if (target.MatchName != null && !DecorationGlob.IsSupported(target.MatchName))
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, match.Find("name")!, $"{where}.match.name is a pattern with too many wildcards");
        }
        target.MatchVersion = String(match, VersionKey, where + MatchPath);
        var byPurl = match.Find("purl") != null;
        var byName = match.Find("name") != null;
        if (byPurl == byName || (byPurl && match.Find(VersionKey) != null))
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, matchNode, $"{where}.match must be either a purl or a name with an optional version");
        }
    }

    /// <summary>
    ///     Reads the dependency scope of an override.
    /// </summary>
    /// <param name="map">The override mapping.</param>
    /// <param name="where">The location, for messages.</param>
    /// <returns>The scope, or null.</returns>
    private DependencyScope? ReadScope(YamlMappingNode map, string where)
    {
        var text = String(map, ScopeKey, where);
        return text switch
        {
            null => null,
            "runtime" => DependencyScope.Runtime,
            "development" => DependencyScope.Development,
            "build" => DependencyScope.Build,
            _ => ScopeError(map, where, text),
        };
    }

    /// <summary>
    ///     Reads the linkage of a component or an override (decision D36).
    /// </summary>
    /// <param name="map">The mapping that holds the linkage.</param>
    /// <param name="where">The location, for messages.</param>
    /// <returns><c>static</c>, <c>dynamic</c>, <c>embedded-source</c>, <c>none</c>, or null when the key is absent or invalid.</returns>
    private string? ReadLinkage(YamlMappingNode map, string where)
    {
        var text = String(map, LinkageKey, where);
        if (text is null or "static" or "dynamic" or "embedded-source" or "none")
        {
            return text;
        }

        errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find(LinkageKey)!, $"{where}.linkage '{text}' is not one of static, dynamic, embedded-source, none");
        return null;
    }

    /// <summary>
    ///     Reports an invalid scope.
    /// </summary>
    /// <param name="map">The mapping that holds the scope.</param>
    /// <param name="where">The location.</param>
    /// <param name="text">The invalid text.</param>
    /// <returns>Always null.</returns>
    private DependencyScope? ScopeError(YamlMappingNode map, string where, string text)
    {
        errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find(ScopeKey)!, $"{where}.scope '{text}' is not one of runtime, development, build");
        return null;
    }

    /// <summary>
    ///     Reads one relationship entry.
    /// </summary>
    /// <param name="node">The entry.</param>
    /// <param name="index">The index of the entry, for messages.</param>
    /// <returns>The relationship, or null when the entry is invalid.</returns>
    private DecorationRelationship? ReadRelationship(YamlNode node, int index)
    {
        var where = $"relationships[{index}]";
        if (!AsMapping(node, where, out var map))
        {
            return null;
        }

        CheckKeys(map, RelationshipKeys, where);
        var from = ReadRef(map, "from", where);
        var to = ReadRef(map, "to", where);
        var typeText = String(map, "type", where, required: true);
        var scope = ReadScope(map, where);
        var comment = String(map, "comment", where);
        RelationshipKind? kind = typeText switch
        {
            "contains" => RelationshipKind.Contains,
            "depends-on" => RelationshipKind.DependsOn,
            "derived-from" => RelationshipKind.DerivedFrom,
            null => null,
            _ => KindError(map, where, typeText),
        };
        if (kind is RelationshipKind.Contains or RelationshipKind.DerivedFrom && scope != null)
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find(ScopeKey)!, $"{where}.scope applies only to depends-on");
        }

        if (from == null || to == null || kind == null)
        {
            return null;
        }

        if (kind == RelationshipKind.DependsOn)
        {
            scope ??= DependencyScope.Runtime;
        }

        if (from.Equals(to))
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, node, $"{where} relates an element to itself");
        }

        return new DecorationRelationship(from, kind.Value, scope, to, comment);
    }

    /// <summary>
    ///     Reads one conformance waiver entry (issue 101).
    /// </summary>
    /// <remarks>
    ///     A waiver names one rule and one component: the <c>component</c> reference has the grammar of a relationship
    ///     reference (<c>subject</c>, a local id of the file or <c>purl:</c> and a purl), and no wildcard or list exists.
    ///     The rule must be a component-level rule of a conformance profile. A second waiver of the same rule for the same
    ///     reference is SBM4006. The expiry date is a plain string, so a YAML 1.2 loader that reads it as a date is not
    ///     needed (nor wanted).
    /// </remarks>
    /// <param name="node">The entry.</param>
    /// <param name="index">The index of the entry, for messages.</param>
    /// <returns>The waiver, or null when the entry is invalid.</returns>
    private DecorationWaiver? ReadWaiver(YamlNode node, int index)
    {
        var where = $"waivers[{index}]";
        if (!AsMapping(node, where, out var map))
        {
            return null;
        }

        CheckKeys(map, WaiverKeys, where);
        var rule = ReadWaiverRule(map, where);
        var component = ReadRef(map, "component", where);
        var reason = ReadOneLine(map, "reason", where, required: true);
        var reviewedBy = ReadOneLine(map, "reviewed-by", where, required: false);
        var until = ReadWaiverDate(map, where);
        if (rule == null || component == null || reason == null)
        {
            return null;
        }

        // A rule is waived once for a component; the same reference written twice is a duplicate
        if (!_waivers.Add((rule, component)))
        {
            errors.Add("SBM4006", node, $"{where} repeats the waiver of {rule} for '{component}'");
            return null;
        }

        return new DecorationWaiver(rule, component, reason, reviewedBy, until);
    }

    /// <summary>
    ///     Reads the rule of a waiver and checks that it can be waived.
    /// </summary>
    /// <param name="map">The waiver mapping.</param>
    /// <param name="where">The location, for messages.</param>
    /// <returns>The rule code, or null when it is missing or cannot be waived (which is reported).</returns>
    private string? ReadWaiverRule(YamlMappingNode map, string where)
    {
        var rule = String(map, "rule", where, required: true);
        if (rule == null)
        {
            return null;
        }

        if (Conformance.WaiverEngine.CheckRule(rule) is { } problem)
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find("rule")!, $"{where}.rule {problem}");
            return null;
        }

        return rule;
    }

    /// <summary>
    ///     Reads a text that is recorded on one line: a reason or a reviewer.
    /// </summary>
    /// <param name="map">The waiver mapping.</param>
    /// <param name="key">The key.</param>
    /// <param name="where">The location, for messages.</param>
    /// <param name="required">Whether the key is required.</param>
    /// <returns>The text on one line, or null when absent or blank (which is reported).</returns>
    private string? ReadOneLine(YamlMappingNode map, string key, string where, bool required)
    {
        var text = String(map, key, where, required);
        if (text == null)
        {
            return null;
        }

        var line = WaiverProperties.OneLine(text);
        if (line.Length == 0)
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find(key)!, $"{where}.{key} must not be blank");
            return null;
        }

        return line;
    }

    /// <summary>
    ///     Reads the optional expiry date of a waiver: a real calendar date as <c>yyyy-MM-dd</c>.
    /// </summary>
    /// <param name="map">The waiver mapping.</param>
    /// <param name="where">The location, for messages.</param>
    /// <returns>The date, or null when absent or invalid (which is reported).</returns>
    private DateOnly? ReadWaiverDate(YamlMappingNode map, string where)
    {
        var text = String(map, "until", where);
        if (text == null)
        {
            return null;
        }

        if (!WaiverProperties.TryParseDate(text, out var date))
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find("until")!, $"{where}.until '{text}' is not a date of the form yyyy-MM-dd");
            return null;
        }

        return date;
    }

    /// <summary>
    ///     Reports an invalid relationship type.
    /// </summary>
    /// <param name="map">The relationship mapping.</param>
    /// <param name="where">The location.</param>
    /// <param name="text">The invalid text.</param>
    /// <returns>Always null.</returns>
    private RelationshipKind? KindError(YamlMappingNode map, string where, string text)
    {
        errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find("type")!, $"{where}.type '{text}' is not one of contains, depends-on, derived-from");
        return null;
    }

    /// <summary>
    ///     Reads a relationship reference: <c>subject</c>, a local component id, or <c>purl:</c> and a purl.
    /// </summary>
    /// <param name="map">The relationship mapping.</param>
    /// <param name="key">The key (<c>from</c> or <c>to</c>).</param>
    /// <param name="where">The location, for messages.</param>
    /// <returns>The reference, or null when it is missing or invalid.</returns>
    private DecorationRef? ReadRef(YamlMappingNode map, string key, string where)
    {
        var text = String(map, key, where, required: true);
        if (text == null)
        {
            return null;
        }

        var node = map.Find(key)!;
        if (text == "subject")
        {
            return new DecorationRef(true, null, null);
        }

        if (text.StartsWith("purl:", StringComparison.Ordinal))
        {
            var purl = Purl(node, where + "." + key, text.Substring("purl:".Length));
            return purl == null ? null : new DecorationRef(false, null, purl);
        }

        if (!_ids.Contains(text))
        {
            errors.Add("SBM4005", node, $"{where}.{key} '{text}' is neither 'subject', a component id of this file, nor a purl: reference");
            return null;
        }

        return new DecorationRef(false, text, null);
    }

    /// <summary>
    ///     Reads a supplier: a party or the word <c>unknown</c>.
    /// </summary>
    /// <param name="node">The node, or null.</param>
    /// <param name="where">The location, for messages.</param>
    /// <param name="allowUnknown">Whether the word <c>unknown</c> is allowed.</param>
    /// <returns>The supplier decoration, or null.</returns>
    private DecorationSupplier? ReadSupplier(YamlNode? node, string where, bool allowUnknown)
    {
        if (node is YamlScalarNode scalar && allowUnknown)
        {
            if (scalar.Value == "unknown")
            {
                return new DecorationSupplier(null);
            }

            errors.Add(DiagnosticCatalog.InvalidDecorationValue, scalar, $"{where} must be a party (organization or person) or 'unknown'");
            return null;
        }

        var party = ReadParty(node, where);
        return party == null ? null : new DecorationSupplier(party);
    }

    /// <summary>
    ///     Reads a party: <c>organization</c> or <c>person</c>, with an optional email and URL.
    /// </summary>
    /// <param name="node">The node, or null.</param>
    /// <param name="where">The location, for messages.</param>
    /// <returns>The party, or null.</returns>
    private DecorationParty? ReadParty(YamlNode? node, string where)
    {
        if (node == null || !AsMapping(node, where, out var map))
        {
            return null;
        }

        CheckKeys(map, ["organization", "person", "email", "url"], where);
        var organization = String(map, "organization", where);
        var person = String(map, "person", where);
        if ((organization == null) == (person == null))
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, node, $"{where} must name exactly one of organization and person");
            return null;
        }

        var email = String(map, "email", where);
        if (email != null && !email.Contains('@'))
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find("email")!, $"{where}.email is not an email address");
        }

        return new DecorationParty(
            organization != null ? PartyKind.Organization : PartyKind.Person,
            organization ?? person!,
            email,
            Url(map, "url", where));
    }

    /// <summary>
    ///     Reads a string value.
    /// </summary>
    /// <param name="map">The mapping.</param>
    /// <param name="key">The key.</param>
    /// <param name="where">The location, for messages.</param>
    /// <param name="required">Whether the key is required.</param>
    /// <returns>The value, or null when absent or invalid (which is reported).</returns>
    private string? String(YamlMappingNode map, string key, string where, bool required = false)
    {
        var node = map.Find(key);
        if (node == null)
        {
            if (required)
            {
                errors.Add(DiagnosticCatalog.InvalidDecorationValue, map, $"{where}.{key} is required");
            }

            return null;
        }

        if (node is not YamlScalarNode scalar || scalar.Value.Trim().Length == 0)
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, node, $"{where}.{key} must be a non-empty string");
            return null;
        }

        return scalar.Value;
    }

    /// <summary>
    ///     Reads an absolute web address.
    /// </summary>
    /// <param name="map">The mapping.</param>
    /// <param name="key">The key.</param>
    /// <param name="where">The location, for messages.</param>
    /// <returns>The address, or null.</returns>
    private string? Url(YamlMappingNode map, string key, string where)
    {
        var text = String(map, key, where);
        if (text != null && (text.Any(char.IsWhiteSpace) || !Uri.TryCreate(text, UriKind.Absolute, out _)))
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find(key)!, $"{where}.{key} is not an absolute address");
            return null;
        }

        return text;
    }

    /// <summary>
    ///     Reads the address of a source repository: an absolute http, https or git address with a host.
    /// </summary>
    /// <param name="map">The mapping.</param>
    /// <param name="key">The key.</param>
    /// <param name="where">The location, for messages.</param>
    /// <returns>The address, or null when absent or invalid (which is reported).</returns>
    private string? SourceUrl(YamlMappingNode map, string key, string where)
    {
        var text = String(map, key, where);
        if (text == null)
        {
            return null;
        }

        if (text.Any(char.IsWhiteSpace)
            || !Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || uri.Host.Length == 0
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != "git"))
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find(key)!, $"{where}.{key} must be an absolute http, https or git address");
            return null;
        }

        return text;
    }

    /// <summary>
    ///     Reads a CPE 2.3 name.
    /// </summary>
    /// <param name="map">The mapping.</param>
    /// <param name="where">The location, for messages.</param>
    /// <returns>The CPE, or null.</returns>
    private string? Cpe(YamlMappingNode map, string where)
    {
        var text = String(map, "cpe", where);
        if (text != null && !IsCpe23(text))
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find("cpe")!, $"{where}.cpe must be a CPE 2.3 formatted string (cpe:2.3:part:vendor:product:version:update:edition:language:sw_edition:target_sw:target_hw:other)");
            return null;
        }

        return text;
    }

    /// <summary>
    ///     The attribute of a CPE 2.3 formatted string (the NIST CPE naming specification, section 6.2): the logical value <c>*</c> or
    ///     <c>-</c>, or a string of letters, digits, <c>-</c>, <c>.</c> and <c>_</c> and of backslash-quoted punctuation,
    ///     with at most one run of <c>?</c> or one <c>*</c> as an unquoted special character at either end.
    /// </summary>
    private const string CpeAttribute =
        @"(?:(?:(?:\?*|\*?)(?:[a-zA-Z0-9\-\._]|\\[\\\*\?!""#$%&'()\+,/:;<=>@\[\]\^`\{\|}~])+(?:\?*|\*?))|[\*\-])";

    /// <summary>
    ///     The CPE 2.3 formatted string: part, five attributes, the language tag (or a logical value), four attributes.
    /// </summary>
    private const string Cpe23Text =
        @"^cpe:2\.3:[aho\*\-]" +
        "(?::" + CpeAttribute + "){5}" +
        @"(?::(?:[a-zA-Z]{2,3}(?:-(?:[a-zA-Z]{2}|[0-9]{3}))?|[\*\-]))" +
        "(?::" + CpeAttribute + "){4}\\z";

    /// <summary>
    ///     Gets the expression of the CPE 2.3 formatted string (source generated).
    /// </summary>
    /// <returns>The expression.</returns>
    [GeneratedRegex(Cpe23Text, RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Cpe23Pattern();

    /// <summary>
    ///     Checks that a text is a CPE 2.3 formatted string, attribute by attribute.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>True when the text is a CPE 2.3 formatted string.</returns>
    internal static bool IsCpe23(string text) => Cpe23Pattern().IsMatch(text);

    /// <summary>
    ///     Reads a package URL and canonicalizes it per type (decision D27).
    /// </summary>
    /// <param name="node">The node, or null.</param>
    /// <param name="where">The location, for messages.</param>
    /// <param name="text">The text, when the node is a reference with a prefix; otherwise null to use the node.</param>
    /// <returns>The canonical purl, or null when absent or invalid (SBM4009).</returns>
    private string? Purl(YamlNode? node, string where, string? text = null)
    {
        if (node == null)
        {
            return null;
        }

        if (node is not YamlScalarNode scalar)
        {
            errors.Add(DiagnosticCatalog.InvalidDecorationValue, node, $"{where} must be a string");
            return null;
        }

        if (PackageUrl.TryParse(text ?? scalar.Value, out var purl))
        {
            return purl!.ToString();
        }

        errors.Add(DiagnosticCatalog.InvalidDecorationValue, scalar, $"{where} '{text ?? scalar.Value}' is not a valid package URL");
        return null;
    }

    /// <summary>
    ///     Reads a license expression.
    /// </summary>
    /// <param name="map">The mapping.</param>
    /// <param name="key">The key.</param>
    /// <param name="where">The location, for messages.</param>
    /// <returns>The license value, or null when absent or invalid.</returns>
    private LicenseValue? License(YamlMappingNode map, string key, string where)
    {
        var text = String(map, key, where);
        if (text == null)
        {
            return null;
        }

        if (LicenseValue.TryParse(text, out var value, out var problem))
        {
            return value;
        }

        errors.Add(DiagnosticCatalog.InvalidDecorationValue, map.Find(key)!, $"{where}.{key} is not a valid SPDX license expression: {problem}");
        return null;
    }

    /// <summary>
    ///     Reads a boolean: only the plain scalars <c>true</c> and <c>false</c> are accepted.
    /// </summary>
    /// <param name="map">The mapping.</param>
    /// <param name="key">The key.</param>
    /// <param name="where">The location, for messages.</param>
    /// <returns>The value, or null when absent or invalid.</returns>
    private bool? Bool(YamlMappingNode map, string key, string where)
    {
        var node = map.Find(key);
        switch (node)
        {
            case null:
                return null;
            case YamlScalarNode { IsPlain: true, Value: "true" }:
                return true;
            case YamlScalarNode { IsPlain: true, Value: "false" }:
                return false;
            default:
                errors.Add(DiagnosticCatalog.InvalidDecorationValue, node, $"{where}.{key} must be true or false");
                return null;
        }
    }

    /// <summary>
    ///     Requires a node to be a mapping.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="where">The location, for messages.</param>
    /// <param name="map">The mapping when successful.</param>
    /// <returns>True when the node is a mapping.</returns>
    private bool AsMapping(YamlNode node, string where, out YamlMappingNode map)
    {
        if (node is YamlMappingNode mapping)
        {
            map = mapping;
            return true;
        }

        errors.Add(DiagnosticCatalog.InvalidDecorationValue, node, $"{where} must be a mapping");
        map = null!;
        return false;
    }
}
