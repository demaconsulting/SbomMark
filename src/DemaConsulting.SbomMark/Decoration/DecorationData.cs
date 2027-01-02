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

namespace DemaConsulting.SbomMark.Decoration;

/// <summary>
///     The validated content of a decoration file: what <see cref="DecorationFileReader"/> produces and
///     <see cref="DecorationEngine"/> applies.
/// </summary>
/// <remarks>
///     Plain data with every variable already substituted and every value validated, so the engine never parses.
///     Not thread-safe for writes; the reader creates it and nothing changes it afterwards.
/// </remarks>
internal sealed class DecorationData
{
    /// <summary>
    ///     Gets or sets the schema version of the file (1).
    /// </summary>
    public int SchemaVersion { get; set; }

    /// <summary>
    ///     Gets the components to add, in file order.
    /// </summary>
    public List<DecoratedComponent> Components { get; } = [];

    /// <summary>
    ///     Gets the overrides, in file order.
    /// </summary>
    public List<DecorationOverride> Overrides { get; } = [];

    /// <summary>
    ///     Gets the relationships to add, in file order.
    /// </summary>
    public List<DecorationRelationship> Relationships { get; } = [];

    /// <summary>
    ///     Gets the conformance waivers to record, in file order (issue 101).
    /// </summary>
    public List<DecorationWaiver> Waivers { get; } = [];
}

/// <summary>
///     A party of a decoration: an organization or a person with its contact data.
/// </summary>
/// <param name="Kind">Whether the party is an organization or a person.</param>
/// <param name="Name">The name.</param>
/// <param name="Email">The email address, or null.</param>
/// <param name="Url">The web address, or null.</param>
internal sealed record DecorationParty(PartyKind Kind, string Name, string? Email, string? Url);

/// <summary>
///     The decoration of a supplier: a party, or the statement that it is unknown.
/// </summary>
/// <param name="Party">The party, or null when the decoration declares the value unknown.</param>
internal sealed record DecorationSupplier(DecorationParty? Party);

/// <summary>
///     A component that a decoration adds.
/// </summary>
internal sealed class DecoratedComponent
{
    /// <summary>
    ///     Gets or sets the local id, unique within the file.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the component name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the version, or null.
    /// </summary>
    public string? Version { get; set; }

    /// <summary>
    ///     Gets or sets the kind.
    /// </summary>
    public ComponentKind Kind { get; set; } = ComponentKind.Library;

    /// <summary>
    ///     Gets or sets the supplier decoration, or null when the file does not mention a supplier.
    /// </summary>
    public DecorationSupplier? Supplier { get; set; }

    /// <summary>
    ///     Gets or sets the manufacturer, or null.
    /// </summary>
    public DecorationParty? Manufacturer { get; set; }

    /// <summary>
    ///     Gets or sets the originator, or null.
    /// </summary>
    public DecorationParty? Originator { get; set; }

    /// <summary>
    ///     Gets or sets the declared license, or null.
    /// </summary>
    public LicenseValue? License { get; set; }

    /// <summary>
    ///     Gets or sets the concluded license, or null.
    /// </summary>
    public LicenseValue? ConcludedLicense { get; set; }

    /// <summary>
    ///     Gets or sets the text of the local <c>LicenseRef-</c> license, or null.
    /// </summary>
    public string? LicenseText { get; set; }

    /// <summary>
    ///     Gets or sets the package-relative path of the file that the license text is read from when the decoration is
    ///     applied (<c>license-text-file</c>), or null.
    /// </summary>
    public string? LicenseTextFile { get; set; }

    /// <summary>
    ///     Gets or sets the identifier that <see cref="LicenseTextFile"/> gives the text of: the one <c>LicenseRef-</c>
    ///     license or the one listed SPDX license identifier of the component; null without a license text file.
    /// </summary>
    public string? LicenseTextId { get; set; }

    /// <summary>
    ///     Gets or sets the copyright text, or null.
    /// </summary>
    public string? Copyright { get; set; }

    /// <summary>
    ///     Gets or sets the package-relative path of the file that the copyright is read from when the decoration is
    ///     applied (<c>copyright-file</c>), or null.
    /// </summary>
    public string? CopyrightFile { get; set; }

    /// <summary>
    ///     Gets or sets the expression that selects the line of <see cref="CopyrightFile"/> that is the copyright
    ///     (<c>copyright-pattern</c>), or null.
    /// </summary>
    public System.Text.RegularExpressions.Regex? CopyrightPattern { get; set; }

    /// <summary>
    ///     Gets or sets the number, from 1, of the line of <see cref="CopyrightFile"/> that is the copyright
    ///     (<c>copyright-line</c>), or null. With neither it nor the pattern the whole file is the copyright.
    /// </summary>
    public int? CopyrightLine { get; set; }

    /// <summary>
    ///     Gets or sets the description, or null.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    ///     Gets or sets the home page, or null.
    /// </summary>
    public string? Homepage { get; set; }

    /// <summary>
    ///     Gets or sets the download address, or null.
    /// </summary>
    public string? Download { get; set; }

    /// <summary>
    ///     Gets or sets the source repository address, or null.
    /// </summary>
    public string? Source { get; set; }

    /// <summary>
    ///     Gets or sets the canonical package URL, or null.
    /// </summary>
    public string? Purl { get; set; }

    /// <summary>
    ///     Gets or sets the CPE, or null.
    /// </summary>
    public string? Cpe { get; set; }

    /// <summary>
    ///     Gets the hashes, by algorithm.
    /// </summary>
    public Dictionary<HashAlgorithmId, string> Hashes { get; } = [];

    /// <summary>
    ///     Gets or sets the full path of the file whose SHA-256 and SHA-512 the engine computes when it applies the
    ///     decoration (<c>hashes.sha512-file</c>), or null. The file is read only and never embedded.
    /// </summary>
    public string? HashFile { get; set; }

    /// <summary>
    ///     Gets or sets the file name of the deployable form, or null.
    /// </summary>
    public string? FileName { get; set; }

    /// <summary>
    ///     Gets or sets whether the dependencies are complete, or null when the file does not say.
    /// </summary>
    public bool? DependenciesComplete { get; set; }

    /// <summary>
    ///     Gets or sets the declared linkage (<c>static</c>, <c>dynamic</c>, <c>embedded-source</c> or <c>none</c>), or null.
    /// </summary>
    public string? Linkage { get; set; }

    /// <summary>
    ///     Gets the payload path globs of the files that the component contains.
    /// </summary>
    public List<string> Files { get; } = [];
}

/// <summary>
///     An override that changes components which already exist.
/// </summary>
internal sealed class DecorationOverride
{
    /// <summary>
    ///     Gets or sets the canonical purl to match, or null when the match is by name.
    /// </summary>
    public string? MatchPurl { get; set; }

    /// <summary>
    ///     Gets or sets the name glob to match, or null when the match is by purl.
    /// </summary>
    public string? MatchName { get; set; }

    /// <summary>
    ///     Gets or sets the exact version to match, or null for any version.
    /// </summary>
    public string? MatchVersion { get; set; }

    /// <summary>
    ///     Gets or sets the supplier decoration, or null.
    /// </summary>
    public DecorationSupplier? Supplier { get; set; }

    /// <summary>
    ///     Gets or sets the manufacturer, or null.
    /// </summary>
    public DecorationParty? Manufacturer { get; set; }

    /// <summary>
    ///     Gets or sets the declared license, or null.
    /// </summary>
    public LicenseValue? License { get; set; }

    /// <summary>
    ///     Gets or sets the concluded license, or null.
    /// </summary>
    public LicenseValue? ConcludedLicense { get; set; }

    /// <summary>
    ///     Gets or sets whether the dependencies are complete, or null.
    /// </summary>
    public bool? DependenciesComplete { get; set; }

    /// <summary>
    ///     Gets or sets the new dependency scope (reclassification), or null.
    /// </summary>
    public DependencyScope? Scope { get; set; }

    /// <summary>
    ///     Gets or sets the declared linkage (<c>static</c>, <c>dynamic</c>, <c>embedded-source</c> or <c>none</c>, which
    ///     removes a linkage), or null.
    /// </summary>
    public string? Linkage { get; set; }

    /// <summary>
    ///     Gets or sets the absolute http, https or git address of the source repository, which replaces the detected
    ///     one, or null to leave it as is.
    /// </summary>
    public string? Source { get; set; }

    /// <summary>
    ///     Gets or sets the description, which replaces the detected one, or null to leave it as is.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    ///     Gets the payload path globs of the files that the first matched component contains (the files move to it from
    ///     whatever contained them).
    /// </summary>
    public List<string> Files { get; } = [];

    /// <summary>
    ///     Describes the match, for messages.
    /// </summary>
    /// <returns>The text.</returns>
    public string Describe()
    {
        if (MatchPurl != null)
        {
            return "purl " + MatchPurl;
        }

        return MatchVersion == null ? "name " + MatchName : $"name {MatchName}, version {MatchVersion}";
    }
}

/// <summary>
///     A reference to an element in a decoration relationship.
/// </summary>
/// <param name="Subject">True for the subject of the document.</param>
/// <param name="Id">The local id of a component of the file, or null.</param>
/// <param name="Purl">The canonical purl of a component of the document, or null.</param>
internal sealed record DecorationRef(bool Subject, string? Id, string? Purl)
{
    /// <summary>
    ///     Describes the reference in the form it has in the file.
    /// </summary>
    /// <returns>The text.</returns>
    public override string ToString() => Subject ? "subject" : Id ?? "purl:" + Purl;
}

/// <summary>
///     A relationship that a decoration adds.
/// </summary>
/// <param name="From">The source.</param>
/// <param name="Kind">The kind.</param>
/// <param name="Scope">The scope of a depends-on relationship, or null.</param>
/// <param name="To">The target.</param>
/// <param name="Comment">The comment, or null.</param>
internal sealed record DecorationRelationship(
    DecorationRef From,
    RelationshipKind Kind,
    DependencyScope? Scope,
    DecorationRef To,
    string? Comment);

/// <summary>
///     A conformance waiver that a decoration states (issue 101): one rule, for one component, with its reason.
/// </summary>
/// <param name="Rule">The code of the waived rule; a component-level rule of a conformance profile.</param>
/// <param name="Component">The component: <c>subject</c>, a local id of the file, or a purl of the document.</param>
/// <param name="Reason">Why the finding is accepted, on one line; never empty.</param>
/// <param name="ReviewedBy">The reviewer, on one line, or null.</param>
/// <param name="Until">The last day (UTC, inclusive) on which the waiver holds, or null.</param>
internal sealed record DecorationWaiver(
    string Rule,
    DecorationRef Component,
    string Reason,
    string? ReviewedBy,
    DateOnly? Until);
