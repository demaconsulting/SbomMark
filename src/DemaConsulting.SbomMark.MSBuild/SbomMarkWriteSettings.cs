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
using System.Text;
using Microsoft.Build.Framework;

namespace DemaConsulting.SbomMark.MSBuild;

/// <summary>
///     MSBuild task that writes the settings file of the SbomMark tool: one command-line argument per line, in the
///     response file format of the tool.
/// </summary>
/// <remarks>
///     The file is written only when its content changes, so that its time stamp is an input of the incremental
///     build: any changed property, a changed <c>SOURCE_DATE_EPOCH</c> or <c>DeterministicTimestamp</c> and a new
///     tool version all change the content and so regenerate the SBOMs. The task also reports the dead
///     <c>SBOMPackage*</c> properties (SBM5011). It does not run the tool and does not call the core library.
/// </remarks>
public sealed class SbomMarkWriteSettings : Microsoft.Build.Utilities.Task
{
    /// <summary>
    ///     The supplier prefixes of the SPDX convention that are removed from the supplier.
    /// </summary>
    private static readonly string[] SupplierPrefixes = ["Organization:", "Person:"];

    /// <summary>
    ///     The start of a comment line of the settings file that carries an argument for the command line (see
    ///     <see cref="AppendSetting"/>).
    /// </summary>
    internal const string LiteralPrefix = "#!literal ";

    /// <summary>
    ///     Gets or sets the path of the settings file to write.
    /// </summary>
    [Required]
    public string SettingsFile { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the SBOM formats, <c>CycloneDX</c> and <c>SPDX</c> separated by semicolons.
    /// </summary>
    public string? Formats { get; set; }

    /// <summary>
    ///     Gets or sets the pattern of the file names of the SBOMs that the tool writes to the sidecar folder, with the
    ///     fields <c>{subject}</c>, <c>{version}</c>, <c>{rid}</c> and <c>{format}</c>; empty for the names that the tool
    ///     chooses. The tool checks the pattern.
    /// </summary>
    public string? OutputName { get; set; }

    /// <summary>
    ///     Gets or sets the supplier of the subject, with or without an <c>Organization:</c> prefix.
    /// </summary>
    public string? Supplier { get; set; }

    /// <summary>
    ///     Gets or sets the name of the SBOM author organization.
    /// </summary>
    public string? Author { get; set; }

    /// <summary>
    ///     Gets or sets the URL of the SBOM author.
    /// </summary>
    public string? AuthorUrl { get; set; }

    /// <summary>
    ///     Gets or sets the email of the SBOM author.
    /// </summary>
    public string? AuthorEmail { get; set; }

    /// <summary>
    ///     Gets or sets the URL of the manufacturer of the subject.
    /// </summary>
    public string? ManufacturerUrl { get; set; }

    /// <summary>
    ///     Gets or sets the kind of the subject: <c>library</c> or <c>application</c>.
    /// </summary>
    public string? SubjectKind { get; set; }

    /// <summary>
    ///     Gets or sets the explicit SBOM timestamp.
    /// </summary>
    public string? Timestamp { get; set; }

    /// <summary>
    ///     Gets or sets the value of NuGet's <c>DeterministicTimestamp</c>.
    /// </summary>
    public string? DeterministicTimestamp { get; set; }

    /// <summary>
    ///     Gets or sets the base address of the SPDX document namespace.
    /// </summary>
    public string? NamespaceBase { get; set; }

    /// <summary>
    ///     Gets or sets whether random identifiers replace the derived ones.
    /// </summary>
    public string? RandomIdentity { get; set; }

    /// <summary>
    ///     Gets or sets whether build-time and development-only packages are recorded; the default is <c>true</c>.
    /// </summary>
    public string? IncludeBuildDependencies { get; set; }

    /// <summary>
    ///     Gets or sets the <c>SbomMarkExcludePackage</c> items (decision D75): the ids of the packages that are left out
    ///     of the SBOM when they do not ship. Each becomes one <c>--exclude-package</c> option, in ordinal order and
    ///     without repeats, so the settings do not depend on the order of the items.
    /// </summary>
    public ITaskItem[]? ExcludePackages { get; set; }

    /// <summary>
    ///     Gets or sets whether the implicit framework packages are left out of the SBOM (decision D75); the option is
    ///     written only when this is <c>true</c>.
    /// </summary>
    public string? ExcludeImplicitPackages { get; set; }

    /// <summary>
    ///     Gets or sets whether the declared license is copied to the concluded license.
    /// </summary>
    public string? ConcludeFromDeclared { get; set; }

    /// <summary>
    ///     Gets or sets the package ids of the projects that are published in the same release, separated by semicolons.
    /// </summary>
    public string? PublishedProjects { get; set; }

    /// <summary>
    ///     Gets or sets the names of the standard detectors that find the dependencies, separated by semicolons; none
    ///     runs every standard detector. The extension loads no other detector (decision D31).
    /// </summary>
    public string? Detectors { get; set; }

    /// <summary>
    ///     Gets or sets the package folders of the NuGet configuration (<c>NuGetPackageFolders</c> and
    ///     <c>NuGetPackageRoot</c>), separated by semicolons: the only package folders that the tool reads.
    /// </summary>
    public string? PackageFolders { get; set; }

    /// <summary>
    ///     Gets or sets whether the package folders that the assets file names are trusted as they are; the default is
    ///     <c>false</c>.
    /// </summary>
    public string? TrustAssetsPackageFolders { get; set; }

    /// <summary>
    ///     Gets or sets the <c>AssemblyName</c> of the project, which names its own binary in the package; several
    ///     names are separated by semicolons.
    /// </summary>
    public string? AssemblyName { get; set; }

    /// <summary>
    ///     Gets or sets whether the third-party notices are embedded into the package.
    /// </summary>
    public string? EmbedNotices { get; set; }

    /// <summary>
    ///     Gets or sets the heading depth of the notices.
    /// </summary>
    public string? NoticesDepth { get; set; }

    /// <summary>
    ///     Gets or sets the heading depth of the dependency report.
    /// </summary>
    public string? ReportDepth { get; set; }

    /// <summary>
    ///     Gets or sets how the dependency report groups its components: <c>none</c>, <c>license</c> or <c>supplier</c>.
    /// </summary>
    public string? ReportGrouping { get; set; }

    /// <summary>
    ///     Gets or sets which dependencies the report lists: <c>direct</c> or <c>all</c>.
    /// </summary>
    public string? ReportDependencies { get; set; }

    /// <summary>
    ///     Gets or sets whether the report leaves out the subject and the first-party components.
    /// </summary>
    public string? ReportThirdPartyOnly { get; set; }

    /// <summary>
    ///     Gets or sets whether the report lists the build-time components in a separate section.
    /// </summary>
    public string? ReportIncludeBuildDependencies { get; set; }

    /// <summary>
    ///     Gets or sets whether the report table has a Purl column. The default report leaves it out.
    /// </summary>
    public string? ReportPurl { get; set; }

    /// <summary>
    ///     Gets or sets the conformance profiles that are evaluated at generation, separated by semicolons, or <c>none</c>.
    /// </summary>
    public string? Conformance { get; set; }

    /// <summary>
    ///     Gets or sets whether the component rules of the conformance profiles also evaluate the components that do not
    ///     ship (<c>SbomMarkConformanceIncludeExcluded</c>); anything but <c>true</c> leaves them out (decision D54).
    /// </summary>
    public string? ConformanceIncludeExcluded { get; set; }

    /// <summary>
    ///     Gets or sets what the conformance findings do that only the SBOM of a dependency package causes
    ///     (<c>SbomMarkUpstreamConformance</c>): <c>warn</c> (SBM7308 warnings, the default), <c>error</c> (SBM7309
    ///     errors, which fail the pack) or <c>ignore</c> (one SBM7310 information); decision D69. Empty leaves the
    ///     default to the tool.
    /// </summary>
    public string? UpstreamConformance { get; set; }

    /// <summary>
    ///     Gets or sets whether the tool writes each conformance finding (<c>SbomMarkConformanceVerbose</c>, <c>--verbose</c>)
    ///     instead of one summary line for each profile; anything but <c>true</c> leaves the flag out. The targets default
    ///     it to <c>true</c>, so that the build logs one warning for each finding, which <c>NoWarn</c> can suppress
    ///     (decision D80).
    /// </summary>
    public string? ConformanceVerbose { get; set; }

    /// <summary>
    ///     Gets or sets the severity at which the conformance gate fails the run (<c>SbomMarkConformanceFailOn</c>,
    ///     <c>--conformance-fail-on</c>): <c>none</c>, <c>warning</c> or <c>error</c>. Empty leaves the default (<c>none</c>)
    ///     to the tool. The tool checks the value.
    /// </summary>
    public string? ConformanceFailOn { get; set; }

    /// <summary>
    ///     Gets or sets the file that receives the JSON conformance report (<c>SbomMarkConformanceReportFile</c>,
    ///     <c>--conformance-report</c>), or empty for none. The path is passed as it is.
    /// </summary>
    public string? ConformanceReportFile { get; set; }

    /// <summary>
    ///     Gets or sets the paths of the decoration files, separated by semicolons; they are applied in this order.
    /// </summary>
    public string? DecorationFile { get; set; }

    /// <summary>
    ///     Gets or sets the paths of the JSON files that give the decoration variables (a flat object or a VersionMark
    ///     capture), separated by semicolons; a later file wins over an earlier one.
    /// </summary>
    public string? VariableFile { get; set; }

    /// <summary>
    ///     Gets or sets the <c>SbomMarkInputSbom</c> items: SBOMs of other tools that are merged as evidence. The item
    ///     is the file, the <c>Role</c> metadata the role of its root (<c>contained</c> by default) and the <c>Scope</c>
    ///     metadata the dependency scope of a dependency role.
    /// </summary>
    public ITaskItem[]? InputSboms { get; set; }

    /// <summary>
    ///     Gets or sets the <c>SbomMarkConclude</c> items (decisions D54 and D55): the reviewed license conclusions of
    ///     single packages. The item is the package id; the <c>Version</c> metadata (optional) the reviewed version or
    ///     NuGet version range (a bare version is exactly that version), the <c>Declared</c> metadata (optional) the
    ///     SPDX expression that the package declared when it was reviewed, the <c>License</c> metadata the concluded SPDX
    ///     expression and the <c>Reason</c> metadata why. Each becomes one <c>--conclude-license</c> argument with
    ///     percent-encoded values; the library checks them and matches the range (SBM3046 to SBM3049).
    /// </summary>
    public ITaskItem[]? Conclusions { get; set; }

    /// <summary>
    ///     Gets or sets the <c>SbomMarkWaive</c> items (issue 101): targeted, recorded waivers of single conformance
    ///     findings. The item is the component (the package id, <c>subject</c> or <c>purl:</c> and a package URL) unless
    ///     the <c>Component</c> metadata names it; the <c>Rule</c> metadata is the code of the rule (for example
    ///     <c>SBM7001</c>), the <c>Reason</c> metadata why the finding is accepted, and the optional <c>ReviewedBy</c> and
    ///     <c>Until</c> metadata the reviewer and the last day (<c>yyyy-MM-dd</c>) the waiver holds. Each becomes one
    ///     <c>--waive</c> argument with percent-encoded values; the library checks them (SBM4005, SBM4006, SBM4009).
    /// </summary>
    public ITaskItem[]? Waivers { get; set; }

    /// <summary>
    ///     Gets or sets the <c>_SbomMarkProjectLicense</c> items (decision D68): the licenses of the projects of the
    ///     restore graph, which the build probed. The item is the project name (its package id, or its project name when
    ///     it has none); the <c>Alias</c> metadata (optional) is another name of the project, the <c>License</c> metadata
    ///     its SPDX license expression and the <c>LicenseFile</c> metadata the full path of its license file. The
    ///     <c>DecorationFile</c>, <c>VariableFile</c> and <c>Variables</c> metadata (optional) are the decorations of the
    ///     project itself as lists of percent-encoded values separated by semicolons: the full paths of its decoration
    ///     files and variable files, and its <c>name=value</c> variables. Each item
    ///     that states a license or a license file becomes one <c>--project-license</c> argument with percent-encoded
    ///     values; an item that states neither is skipped (the project declares no license, which the library reports for
    ///     a published project).
    /// </summary>
    public ITaskItem[]? ProjectLicenses { get; set; }

    /// <summary>
    ///     Gets or sets the variables of the decoration file as <c>name=value</c> entries separated by semicolons. An
    ///     entry with an empty value (<c>name=</c>) is skipped, so that the <c>variables</c> default of the decoration
    ///     file applies; use a <see cref="DecorationVariableItems"/> item to pass an empty value.
    /// </summary>
    public string? DecorationVariables { get; set; }

    /// <summary>
    ///     Gets or sets the <c>SbomMarkDecorationVariable</c> items: the item name is the variable name and the
    ///     <c>Value</c> metadata its value, which may contain semicolons.
    /// </summary>
    public ITaskItem[]? DecorationVariableItems { get; set; }

    /// <summary>
    ///     Gets or sets the facts that select what the tool describes but are not arguments of the settings file: the
    ///     payload folder, the files in it, the packages folder, the <c>packages.config</c> files and the subject. Each
    ///     item is written as a comment line, in ordinal order, so that a change of any of them (also a deleted payload
    ///     file) changes the content of the file and so its time stamp, which is an input of the incremental build.
    /// </summary>
    public ITaskItem[]? Selection { get; set; }

    /// <summary>
    ///     Gets or sets the name of the subject, from which <see cref="SidecarBaseName"/> is derived.
    /// </summary>
    public string? SubjectName { get; set; }

    /// <summary>
    ///     Gets or sets the version of the subject, from which <see cref="SidecarBaseName"/> is derived.
    /// </summary>
    public string? SubjectVersion { get; set; }

    /// <summary>
    ///     Gets or sets the file name, without its extension, that the tool gives the SBOM files of the subject: the same
    ///     name that the <c>generate</c> command makes of the subject name and version.
    /// </summary>
    [Output]
    public string? SidecarBaseName { get; set; }

    /// <summary>
    ///     Gets or sets the package id that the caller expects (a legacy name property); the nuspec wins.
    /// </summary>
    public string? ExpectedName { get; set; }

    /// <summary>
    ///     Gets or sets the package version that the caller expects (a legacy version property); the nuspec wins.
    /// </summary>
    public string? ExpectedVersion { get; set; }

    /// <summary>
    ///     Gets or sets the value of the dead <c>SBOMPackageName</c> property.
    /// </summary>
    public string? DeadPackageName { get; set; }

    /// <summary>
    ///     Gets or sets the value of the dead <c>SBOMPackageVersion</c> property.
    /// </summary>
    public string? DeadPackageVersion { get; set; }

    /// <summary>
    ///     Gets or sets the value of the dead <c>SBOMPackageSupplier</c> property.
    /// </summary>
    public string? DeadPackageSupplier { get; set; }

    /// <summary>
    ///     Gets or sets the value of the <c>TreatWarningsAsErrors</c> property of the project; <c>true</c> makes the
    ///     warnings of this task errors, as it does for the SbomMark warnings of <see cref="SbomMarkTask"/>.
    /// </summary>
    public bool TreatWarningsAsErrors { get; set; }

    /// <summary>
    ///     Gets or sets the <c>WarningsNotAsErrors</c> property of the project: the codes that stay warnings although
    ///     <see cref="TreatWarningsAsErrors"/> is set.
    /// </summary>
    public string? WarningsNotAsErrors { get; set; }

    /// <summary>
    ///     Gets or sets the <c>NoWarn</c> property of the project: the codes that are not promoted to errors, because
    ///     MSBuild turns them into messages.
    /// </summary>
    public string? NoWarn { get; set; }

    /// <summary>
    ///     Writes the settings file and reports the dead properties.
    /// </summary>
    /// <returns><see langword="true"/> when the file was written or already had the content and no error was logged (a
    /// dead property that <see cref="TreatWarningsAsErrors"/> promotes is an error).</returns>
    public override bool Execute()
    {
        ReportDeadProperties();
        SidecarBaseName = BaseName(SubjectName, SubjectVersion);

        var content = BuildContent(Environment.GetEnvironmentVariable("SOURCE_DATE_EPOCH"));
        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(SettingsFile));
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // Keep the file, and so its time stamp, when nothing changed
            if (!File.Exists(SettingsFile) || File.ReadAllText(SettingsFile, Encoding.UTF8) != content)
            {
                File.WriteAllText(SettingsFile, content, new UTF8Encoding(false));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.LogError(null, "SBM5005", null, SettingsFile, 0, 0, 0, 0, "The SbomMark settings file could not be written: {0}", ex.Message);
            return false;
        }

        return !Log.HasLoggedErrors;
    }

    /// <summary>
    ///     Builds the content of the settings file.
    /// </summary>
    /// <param name="sourceDateEpoch">The value of the <c>SOURCE_DATE_EPOCH</c> environment variable, or null.</param>
    /// <returns>The file content: comment lines for the inputs that are not arguments, then one argument per line.</returns>
    internal string BuildContent(string? sourceDateEpoch)
    {
        var builder = new StringBuilder();
        builder.Append("# SbomMark settings; a change regenerates the SBOMs\n");
        builder.Append("# tool-version=").Append(ToolVersion).Append('\n');
        builder.Append("# SOURCE_DATE_EPOCH=").Append(sourceDateEpoch).Append('\n');
        foreach (var fact in (Selection ?? []).Select(item => item.ItemSpec.Replace('\r', ' ').Replace('\n', ' ')).Order(StringComparer.Ordinal))
        {
            builder.Append("# selection: ").Append(fact).Append('\n');
        }
        foreach (var setting in BuildSettings())
        {
            AppendSetting(builder, setting);
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Decodes the literal-argument lines that the settings file holds: the options with the values that a response
    ///     file cannot carry (see <see cref="AppendSetting"/>), for the task that runs the tool to put on the command line.
    /// </summary>
    /// <param name="content">The content of the settings file.</param>
    /// <returns>The arguments, an option followed by its value, in file order.</returns>
    internal static IReadOnlyList<string> ReadLiteralArguments(string content)
    {
        var arguments = new List<string>();
        foreach (var line in content.Split('\n'))
        {
            if (!line.StartsWith(LiteralPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            var parts = line.Substring(LiteralPrefix.Length).Trim().Split(' ');
            if (parts.Length == 2)
            {
                arguments.Add(Uri.UnescapeDataString(parts[0]));
                arguments.Add(Uri.UnescapeDataString(parts[1]));
            }
        }

        return arguments;
    }

    /// <summary>
    ///     Writes one setting in the response file format of the tool: an option and its value on lines of their own.
    ///     The tool reads a line that starts with <c>#</c> as a comment, a line that starts with <c>@</c> as the name of
    ///     another response file (<c>@@</c> stands for a literal <c>@</c>), and a line break as the end of the argument,
    ///     and it has no escape for the first and the last. A value that starts with <c>@</c> is written with the escape.
    ///     A value that starts with <c>#</c> or holds a line break is not written as an argument: it is written as a comment
    ///     line, <see cref="LiteralPrefix"/> and the percent-encoded option and value, which the task that runs the tool
    ///     reads and puts on the command line after the response file (<see cref="ReadLiteralArguments"/>).
    /// </summary>
    /// <param name="builder">The file content.</param>
    /// <param name="setting">The setting.</param>
    private static void AppendSetting(StringBuilder builder, ToolSetting setting)
    {
        if (setting.Value == null)
        {
            builder.Append(setting.Option).Append('\n');
        }
        else if (setting.Value.StartsWith("#", StringComparison.Ordinal) || setting.Value.IndexOfAny(['\r', '\n']) >= 0)
        {
            builder.Append(LiteralPrefix).Append(Uri.EscapeDataString(setting.Option)).Append(' ')
                .Append(Uri.EscapeDataString(setting.Value)).Append('\n');
        }
        else
        {
            builder.Append(setting.Option).Append('\n');
            builder.Append(EscapeResponseValue(setting.Value)).Append('\n');
        }
    }

    /// <summary>
    ///     Escapes a value for the response file format of the tool, which reads an argument that starts with <c>@</c> as
    ///     the name of another response file and takes <c>@@</c> for a literal <c>@</c>. The rule holds for a line of a
    ///     response file and for an argument of the command line alike.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The value, with a second <c>@</c> in front when it starts with one.</returns>
    internal static string EscapeResponseValue(string value) =>
        value.StartsWith("@", StringComparison.Ordinal) ? "@" + value : value;

    /// <summary>
    ///     One setting of the tool: an option, with its value unless it is a flag.
    /// </summary>
    /// <param name="Option">The option name.</param>
    /// <param name="Value">The value, or null for a flag.</param>
    private readonly record struct ToolSetting(string Option, string? Value);

    /// <summary>
    ///     Builds the command-line arguments that the settings stand for.
    /// </summary>
    /// <returns>The arguments, in a fixed order.</returns>
    internal IReadOnlyList<string> BuildArguments() =>
        [.. BuildSettings().SelectMany(setting => setting.Value == null ? [setting.Option] : new[] { setting.Option, setting.Value })];

    /// <summary>
    ///     Builds the settings as options with their values, so that the response file can treat each value on its own.
    /// </summary>
    /// <returns>The settings, in a fixed order.</returns>
    private List<ToolSetting> BuildSettings()
    {
        var arguments = new List<ToolSetting>();
        Add(arguments, "--format", FormatArgument());
        Add(arguments, "--output-name", OutputName);
        Add(arguments, "--supplier", StripSupplierPrefix(Supplier));
        Add(arguments, "--author", Author);
        Add(arguments, "--author-url", AuthorUrl);
        Add(arguments, "--author-email", AuthorEmail);
        Add(arguments, "--manufacturer-url", ManufacturerUrl);
        Add(arguments, "--kind", SubjectKind);
        Add(arguments, "--timestamp", Timestamp);
        Add(arguments, "--deterministic-timestamp", DeterministicTimestamp);
        Add(arguments, "--namespace-base", NamespaceBase);
        Add(arguments, "--conformance", Conformance);
        AddFlag(arguments, "--conformance-include-excluded", IsTrue(ConformanceIncludeExcluded));
        Add(arguments, "--upstream-conformance", UpstreamConformance);
        AddFlag(arguments, "--verbose", IsTrue(ConformanceVerbose));
        Add(arguments, "--conformance-fail-on", ConformanceFailOn);
        Add(arguments, "--conformance-report", ConformanceReportFile);
        foreach (var file in Split(DecorationFile))
        {
            Add(arguments, "--decoration", file);
        }

        foreach (var file in Split(VariableFile))
        {
            Add(arguments, "--variable-file", file);
        }

        // An entry of the property whose value is empty is skipped, so that the default of the decoration file applies
        // (a property that a build leaves unset would otherwise force an empty value); the items below still pass an
        // explicit empty value, and so does --variable name= on the command line
        foreach (var variable in Split(DecorationVariables).Where(v => v.Length < 2 || v.IndexOf('=') != v.Length - 1))
        {
            Add(arguments, "--variable", variable);
        }

        // Item variables are passed as items, so that a semicolon in a value is not taken for a separator
        foreach (var item in DecorationVariableItems ?? [])
        {
            Add(arguments, "--variable", item.ItemSpec + "=" + item.GetMetadata("Value"));
        }

        foreach (var item in InputSboms ?? [])
        {
            Add(arguments, "--input-sbom", InputSbomArgument(item));
        }

        // The reviewed conclusions are passed as they are, valid or not: the library gives the one SBM3048 (decision D54)
        foreach (var item in Conclusions ?? [])
        {
            Add(arguments, "--conclude-license", ConclusionArgument(item));
        }

        // The waivers are passed as they are, valid or not: the library names what is wrong (SBM4005, SBM4006, SBM4009)
        foreach (var item in Waivers ?? [])
        {
            Add(arguments, "--waive", WaiverArgument(item));
        }

        // The licenses of the projects of the build; a project that states none is left out
        foreach (var argument in (ProjectLicenses ?? []).Select(ProjectLicenseArgument).Where(a => a is not null))
        {
            Add(arguments, "--project-license", argument);
        }

        Add(arguments, "--expected-name", ExpectedName);
        Add(arguments, "--expected-version", ExpectedVersion);
        foreach (var id in Split(PublishedProjects))
        {
            Add(arguments, "--published-project", id);
        }

        foreach (var name in Split(Detectors))
        {
            Add(arguments, "--detector", name);
        }

        foreach (var folder in Split(PackageFolders).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            Add(arguments, "--package-folder", folder);
        }

        AddFlag(arguments, "--trust-assets-package-folders", IsTrue(TrustAssetsPackageFolders));
        foreach (var name in Split(AssemblyName))
        {
            Add(arguments, "--assembly-name", name);
        }

        AddFlag(arguments, "--random-identity", IsTrue(RandomIdentity));
        AddFlag(arguments, "--conclude-from-declared", IsTrue(ConcludeFromDeclared));
        if (IsFalse(IncludeBuildDependencies))
        {
            Add(arguments, "--build-dependencies", "exclude");
        }

        foreach (var id in (ExcludePackages ?? []).Select(i => i.ItemSpec?.Trim()).Where(i => !string.IsNullOrEmpty(i))
                     .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(i => i, StringComparer.Ordinal))
        {
            Add(arguments, "--exclude-package", id);
        }

        AddFlag(arguments, "--exclude-implicit-packages", IsTrue(ExcludeImplicitPackages));
        AddFlag(arguments, "--embed-notices", IsTrue(EmbedNotices));
        Add(arguments, "--notices-depth", NoticesDepth);
        Add(arguments, "--depth", ReportDepth);
        Add(arguments, "--report-group", ReportGrouping);
        Add(arguments, "--report-dependencies", ReportDependencies);
        AddFlag(arguments, "--report-third-party-only", IsTrue(ReportThirdPartyOnly));
        AddFlag(arguments, "--report-build-dependencies", IsTrue(ReportIncludeBuildDependencies));
        AddFlag(arguments, "--report-purl", IsTrue(ReportPurl));
        return arguments;
    }

    /// <summary>
    ///     Builds the value of <c>--conclude-license</c> for an item:
    ///     <c>id=&lt;id&gt;[&amp;version=&lt;v&gt;][&amp;declared=&lt;d&gt;]&amp;license=&lt;l&gt;&amp;reason=&lt;r&gt;</c> with every value
    ///     percent-encoded, so that a reason may hold semicolons, equals signs, ampersands and line breaks, and a version
    ///     range its brackets, commas and spaces (decisions D54 and D55). The task only passes the text on; the library
    ///     parses the range.
    /// </summary>
    /// <param name="item">The <c>SbomMarkConclude</c> item.</param>
    /// <returns>The option value; the license and the reason are written even when empty, so that the library names them.</returns>
    private static string ConclusionArgument(ITaskItem item)
    {
        var builder = new StringBuilder("id=").Append(Uri.EscapeDataString(item.ItemSpec.Trim()));
        var version = item.GetMetadata("Version")?.Trim();
        if (!string.IsNullOrEmpty(version))
        {
            builder.Append("&version=").Append(Uri.EscapeDataString(version));
        }

        var declared = item.GetMetadata("Declared")?.Trim();
        if (!string.IsNullOrEmpty(declared))
        {
            builder.Append("&declared=").Append(Uri.EscapeDataString(declared));
        }

        builder.Append("&license=").Append(Uri.EscapeDataString(item.GetMetadata("License")?.Trim() ?? string.Empty));
        builder.Append("&reason=").Append(Uri.EscapeDataString(item.GetMetadata("Reason")?.Trim() ?? string.Empty));
        return builder.ToString();
    }

    /// <summary>
    ///     Builds the value of <c>--waive</c> for an item:
    ///     <c>rule=&lt;r&gt;&amp;component=&lt;c&gt;&amp;reason=&lt;t&gt;[&amp;reviewed-by=&lt;n&gt;][&amp;until=&lt;d&gt;]</c> with every value
    ///     percent-encoded, so that a reason may hold semicolons, equals signs, ampersands and line breaks. The task only
    ///     passes the text on; the library validates the values.
    /// </summary>
    /// <param name="item">The <c>SbomMarkWaive</c> item.</param>
    /// <returns>The option value; the rule, the component and the reason are written even when empty, so that the library names them.</returns>
    private static string WaiverArgument(ITaskItem item)
    {
        // The Component metadata wins over the item, which is the component when it is not set
        var component = item.GetMetadata("Component")?.Trim();
        if (string.IsNullOrEmpty(component))
        {
            component = item.ItemSpec?.Trim() ?? string.Empty;
        }

        var builder = new StringBuilder("rule=").Append(Uri.EscapeDataString(item.GetMetadata("Rule")?.Trim() ?? string.Empty));
        builder.Append("&component=").Append(Uri.EscapeDataString(component));
        builder.Append("&reason=").Append(Uri.EscapeDataString(item.GetMetadata("Reason")?.Trim() ?? string.Empty));
        var reviewedBy = item.GetMetadata("ReviewedBy")?.Trim();
        if (!string.IsNullOrEmpty(reviewedBy))
        {
            builder.Append("&reviewed-by=").Append(Uri.EscapeDataString(reviewedBy));
        }

        var until = item.GetMetadata("Until")?.Trim();
        if (!string.IsNullOrEmpty(until))
        {
            builder.Append("&until=").Append(Uri.EscapeDataString(until));
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Builds the value of <c>--project-license</c> for an item:
    ///     <c>name=&lt;name&gt;[&amp;alias=&lt;alias&gt;]&amp;license=&lt;l&gt;</c> or <c>...&amp;file=&lt;path&gt;</c>, followed by the
    ///     decorations of the project (<c>&amp;decoration=</c>, <c>&amp;variable-file=</c>, <c>&amp;variable=</c>) with every
    ///     value percent-encoded (decision D68). A project that declares an expression uses it; the license file is
    ///     used only when it declares none, as NuGet itself does not accept both.
    /// </summary>
    /// <remarks>
    ///     The <c>DecorationFile</c>, <c>VariableFile</c> and <c>Variables</c> metadata are lists of values that the probe
    ///     percent-encoded, separated by semicolons (a value never holds a semicolon itself), so each is passed on as it
    ///     is. The decorations are written only for a project that states a license: one that states none carries no
    ///     conclusion, and the variables only with a decoration, which is what the tool accepts.
    /// </remarks>
    /// <param name="item">The project license item.</param>
    /// <returns>The option value, or null when the item states neither a license nor a license file.</returns>
    private static string? ProjectLicenseArgument(ITaskItem item)
    {
        var license = item.GetMetadata("License")?.Trim();
        var file = item.GetMetadata("LicenseFile")?.Trim();
        var name = item.ItemSpec?.Trim();
        if (string.IsNullOrEmpty(name) || (string.IsNullOrEmpty(license) && string.IsNullOrEmpty(file)))
        {
            return null;
        }

        var builder = new StringBuilder("name=").Append(Uri.EscapeDataString(name));
        var alias = item.GetMetadata("Alias")?.Trim();
        if (!string.IsNullOrEmpty(alias))
        {
            builder.Append("&alias=").Append(Uri.EscapeDataString(alias));
        }

        if (string.IsNullOrEmpty(license))
        {
            builder.Append("&file=").Append(Uri.EscapeDataString(file!));
        }
        else
        {
            builder.Append("&license=").Append(Uri.EscapeDataString(license));
        }

        // The decorations of the project itself, with its variables (they have no use without a decoration)
        var decorations = EncodedList(item, "DecorationFile");
        if (decorations.Count > 0)
        {
            foreach (var (key, values) in new[]
                     {
                         ("decoration", decorations),
                         ("variable-file", EncodedList(item, "VariableFile")),
                         ("variable", EncodedList(item, "Variables")),
                     })
            {
                foreach (var value in values)
                {
                    builder.Append('&').Append(key).Append('=').Append(value);
                }
            }
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Reads a metadata value that holds percent-encoded values separated by semicolons.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="name">The metadata name.</param>
    /// <returns>The values as they are (still encoded), without the empty ones.</returns>
    private static List<string> EncodedList(ITaskItem item, string name) =>
        [.. (item.GetMetadata(name) ?? string.Empty).Split([';'], StringSplitOptions.RemoveEmptyEntries)
            .Select(v => v.Trim())
            .Where(v => v.Length > 0)];

    /// <summary>
    ///     Builds the value of <c>--input-sbom</c> for an item: the full path, then the <c>Role</c> and <c>Scope</c>
    ///     metadata when they are set.
    /// </summary>
    /// <param name="item">The <c>SbomMarkInputSbom</c> item.</param>
    /// <returns>The option value.</returns>
    private static string InputSbomArgument(ITaskItem item)
    {
        var path = item.GetMetadata("FullPath");
        var builder = new StringBuilder(string.IsNullOrEmpty(path) ? item.ItemSpec : path);
        foreach (var (key, name) in new[] { ("role", "Role"), ("scope", "Scope") })
        {
            var value = item.GetMetadata(name)?.Trim();
            if (!string.IsNullOrEmpty(value))
            {
                builder.Append(';').Append(key).Append('=').Append(value);
            }
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Makes the file name that the <c>generate</c> command gives the SBOM files of a folder subject: the trimmed name
    ///     and version joined by a dot, with every character that a file name cannot hold replaced by an underscore.
    /// </summary>
    /// <param name="name">The subject name.</param>
    /// <param name="version">The subject version.</param>
    /// <returns>The file name without extension, or null when the name or the version is blank.</returns>
    internal static string? BaseName(string? name, string? version)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(version))
        {
            return null;
        }

        var invalid = Path.GetInvalidFileNameChars();
        return string.Concat((name!.Trim() + "." + version!.Trim()).Select(c => Array.IndexOf(invalid, c) >= 0 ? '_' : c));
    }

    /// <summary>
    ///     Gets the version of the task assembly, which is the version of the package.
    /// </summary>
    private static string ToolVersion =>
        typeof(SbomMarkWriteSettings).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ??
        "unknown";

    /// <summary>
    ///     Removes the <c>Organization:</c> or <c>Person:</c> prefix of a supplier.
    /// </summary>
    /// <param name="supplier">The supplier, or null.</param>
    /// <returns>The supplier without prefix, or null.</returns>
    internal static string? StripSupplierPrefix(string? supplier)
    {
        var text = supplier?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var prefix = SupplierPrefixes.FirstOrDefault(p => text!.StartsWith(p, StringComparison.OrdinalIgnoreCase));
        return prefix == null ? text : text!.Substring(prefix.Length).Trim();
    }

    /// <summary>
    ///     Maps the formats property to the value of the <c>--format</c> option.
    /// </summary>
    /// <returns>The option value, or null for the tool default (both formats).</returns>
    private string? FormatArgument()
    {
        var tokens = Split(Formats).Select(t => t.ToLowerInvariant()).Distinct().OrderBy(t => t, StringComparer.Ordinal).ToList();
        return tokens.Count switch
        {
            0 => null,
            1 => tokens[0],
            2 when tokens[0] == "cyclonedx" && tokens[1] == "spdx" => "all",

            // Anything else is passed on as written, so that the tool reports it
            _ => string.Join(";", Split(Formats))
        };
    }

    /// <summary>
    ///     Logs SBM5011 for each dead <c>SBOMPackage*</c> property that the project sets.
    /// </summary>
    private void ReportDeadProperties()
    {
        foreach (var name in new[]
                 {
                     ("SBOMPackageName", DeadPackageName),
                     ("SBOMPackageVersion", DeadPackageVersion),
                     ("SBOMPackageSupplier", DeadPackageSupplier)
                 }.Where(p => !string.IsNullOrWhiteSpace(p.Item2)).Select(p => p.Item1))
        {
            var live = name.Replace("SBOMPackage", "SbomGenerationPackage");

            // Each text is true with or without Microsoft.Sbom.Targets: the name and the version of the template are
            // read by neither (SbomMark takes them from the nuspec and only compares them), the supplier is not read by
            // Microsoft.Sbom.Targets but still is the fallback of SbomMarkSupplier
            var text = name == "SBOMPackageSupplier"
                ? "The property {0} is not read by Microsoft.Sbom.Targets, which reads {1}; SbomMark still uses it as the supplier when SbomMarkSupplier is not set. Set SbomMarkSupplier, or remove {0} when the authors of the nuspec are the supplier."
                : "The property {0} does not set the package identity: Microsoft.Sbom.Targets reads {1}, and SbomMark takes the identity from the nuspec and only compares it. Remove {0}.";
            if (SbomMarkTask.IsPromotedToError("SBM5011", TreatWarningsAsErrors, WarningsNotAsErrors, NoWarn))
            {
                Log.LogError(null, "SBM5011", null, null, 0, 0, 0, 0, text, name, live);
            }
            else
            {
                Log.LogWarning(null, "SBM5011", null, null, 0, 0, 0, 0, text, name, live);
            }
        }
    }

    /// <summary>
    ///     Splits a semicolon-separated property.
    /// </summary>
    /// <param name="value">The property value, or null.</param>
    /// <returns>The non-empty trimmed parts.</returns>
    private static IEnumerable<string> Split(string? value) =>
        (value ?? string.Empty).Split(';').Select(p => p.Trim()).Where(p => p.Length > 0);

    /// <summary>
    ///     Adds an option and its value when the value is not empty.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    /// <param name="option">The option name.</param>
    /// <param name="value">The value, or null.</param>
    private static void Add(List<ToolSetting> arguments, string option, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            arguments.Add(new ToolSetting(option, value!.Trim()));
        }
    }

    /// <summary>
    ///     Adds a flag when it is set.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    /// <param name="option">The option name.</param>
    /// <param name="set">Whether the flag is set.</param>
    private static void AddFlag(List<ToolSetting> arguments, string option, bool set)
    {
        if (set)
        {
            arguments.Add(new ToolSetting(option, null));
        }
    }

    /// <summary>
    ///     Determines whether an MSBuild boolean is true.
    /// </summary>
    /// <param name="value">The property value.</param>
    /// <returns><see langword="true"/> for <c>true</c> in any letter case.</returns>
    private static bool IsTrue(string? value) => string.Equals(value?.Trim(), "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Determines whether an MSBuild boolean is false.
    /// </summary>
    /// <param name="value">The property value.</param>
    /// <returns><see langword="true"/> for <c>false</c> in any letter case; an empty value is not false.</returns>
    private static bool IsFalse(string? value) => string.Equals(value?.Trim(), "false", StringComparison.OrdinalIgnoreCase);
}
