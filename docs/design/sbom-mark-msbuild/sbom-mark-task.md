## SbomMarkTask

### Purpose

The `SbomMarkTask` unit is the pair of MSBuild tasks that generate and embed the SBOMs of the packages that
`dotnet pack` produces. `SbomMarkWriteSettings` writes the settings file of the tool and reports the dead properties;
`SbomMarkTask`, a `ToolTask`, runs the bundled `sbommark` tool out of process for one package. The targets in
`buildCommon/` call them (see *SbomMarkMsbuild*); neither task references the core library.

### Data Model

**SbomMarkWriteSettings** derives from `Microsoft.Build.Utilities.Task`. Its inputs are strings, one per SbomMark
property, so that an empty property needs no special case:

- `SettingsFile` (required) and the settings `Formats`, `OutputName` (decision D79; in all three calls of the targets),
  `Supplier`, `Author`, `AuthorUrl`, `AuthorEmail`,
  `ManufacturerUrl`, `SubjectKind`, `Timestamp`, `DeterministicTimestamp`, `NamespaceBase`, `RandomIdentity`,
  `IncludeBuildDependencies`, `ExcludePackages` (the `SbomMarkExcludePackage` items: one `--exclude-package` per
  distinct id, in ordinal order) and `ExcludeImplicitPackages` (`--exclude-implicit-packages`, written only when it is
  `true`; both in all three calls of the targets; decision D75), `ConcludeFromDeclared`, `Conformance`,
  `ConformanceIncludeExcluded` (the flag `--conformance-include-excluded`, written only when it is `true`, in all three
  calls of the targets: pack, installer and packages.config; decision D54), `UpstreamConformance`
  (`--upstream-conformance`, written when it is not empty, in the same three calls; the targets default it to `warn`;
  decision D69), `PublishedProjects`, `Detectors`, `EmbedNotices` and `NoticesDepth`;
- the decoration settings `DecorationFile` and `VariableFile` (lists separated by semicolons of full paths),
  `DecorationVariables` and `DecorationVariableItems`, and the items `InputSboms` (the `SbomMarkInputSbom` items with
  their `Role` and `Scope` metadata) and `Conclusions` (the `SbomMarkConclude` items with their `Version`, `Declared`,
  `License` and `Reason` metadata, decisions D54 and D55), `Waivers` (the `SbomMarkWaive` items with their `Component`,
  `Rule`, `Reason`, `ReviewedBy` and `Until` metadata, decision D82) and `ProjectLicenses` (the
  `_SbomMarkProjectLicense` items that the probe of the restore graph returns, with their `Alias`, `License`,
  `LicenseFile`, `DecorationFile`, `VariableFile` and `Variables` metadata, decision D68);
- the report settings `ReportDepth`, `ReportGrouping`, `ReportDependencies`, `ReportThirdPartyOnly`,
  `ReportIncludeBuildDependencies` and `ReportPurl`;
- the cross-check values `ExpectedName` and `ExpectedVersion`, the dead properties `DeadPackageName`,
  `DeadPackageVersion` and `DeadPackageSupplier`, and the warning controls `TreatWarningsAsErrors`,
  `WarningsNotAsErrors` and `NoWarn`.

**SbomMarkTask** derives from `Microsoft.Build.Utilities.ToolTask` (`netstandard2.0`). Its inputs are `ToolDllPath` and
`SettingsFile` (required), exactly one of `Package`, `Msi` and `PayloadFolder` (an installer, PR 10, with
`FallbackFolder`, `SubjectName` and `SubjectVersion`; `InstallerPayload` says that the folder is the payload of an
installer that is not built yet, and its absence that it is the output of a project, PR 14d), `PackagesConfig` (items,
one `--packages-config` each) and `PackagesDirectory` (`--packages-dir`), `AssetsFile`, `TargetFrameworks`,
`RuntimeIdentifier`, `ExtraAssets` (items with `TargetFramework` and `RuntimeIdentifier` metadata), `SidecarDirectory`,
`ReportFile`, `NoticesFile` and `DotNetHostPath`, the warning controls `TreatWarningsAsErrors`,
`WarningsNotAsErrors` and `NoWarn`, and `DeletePackageOnFailure`. Its output `WrittenFiles` lists the file of each
`Wrote {path}` line that the tool printed in the run (decision D79), which the targets keep as the outputs of the
incremental build when `SbomMarkOutputName` names the sidecar files. The path is the text after the fixed `Wrote `
prefix, exactly as printed: only the line terminator is removed, so a literal output name that ends in white space is
tracked under the path that was written. Everything else reaches the tool through the
settings file.

### Key Methods

**SbomMarkWriteSettings.Execute**: reports each dead `SBOMPackage*` property that is not blank as the warning SBM5011,
which says, for the name and the version, that they do not set the package identity (Microsoft.Sbom.Targets reads the
`SbomGenerationPackage*` name, and SbomMark takes the identity from the nuspec and only compares it) and, for the
supplier, that Microsoft.Sbom.Targets does not read it but SbomMark still uses it when `SbomMarkSupplier` is not set
(the texts hold whether or not Microsoft.Sbom.Targets is still referenced), and writes the settings file. The warning is
an error when the warning controls say so (see *SbomMarkTask output handling*), and the task then fails. The file has
three comment lines (the version of the task assembly, which is the package version, and the effective
`SOURCE_DATE_EPOCH`) and then the settings, one option and one value per line in a fixed order, the response file format
of the tool. The format cannot carry every value, so the task writes the exceptions as the format allows (decision D62):
a value that starts with `@` is written with the escape `@@`; a value that starts with `#` (a line that the tool drops
as a comment) or holds a line break (which ends an argument) is not written as an argument but as the comment line
`#!literal {option} {value}`, both percent-encoded, which `SbomMarkTask` puts on the command line after the response
file. The file is written, with its folder, only when it does not exist or its content differs, so its time stamp stays
an input of the incremental build. A file that cannot be written is the error SBM5005. `Formats` maps to `--format`
(`all` for both formats, the single format, or the text as written when it is not a known format, which the tool then
reports); `OutputName` (the property `SbomMarkOutputName`) becomes `--output-name` with its trimmed text, and nothing
when it is blank, so that the tool's own names apply; the task does not parse the pattern, the tool checks it (decision
D79); `ConformanceVerbose=true` becomes the flag `--verbose`, and `ConformanceFailOn` and `ConformanceReportFile` become
`--conformance-fail-on` and `--conformance-report` with their trimmed text, and nothing when blank (the tool checks the
values and uses the path as it is, decision D80); a supplier loses its `Organization:` or `Person:` prefix;
`IncludeBuildDependencies=false` becomes `--build-dependencies exclude`; each distinct id of `ExcludePackages` (letter
case ignored, blank ids dropped) becomes `--exclude-package`, sorted in ordinal order so that the order of the items
does not change the settings, and `ExcludeImplicitPackages=true` becomes `--exclude-implicit-packages` (decision D75);
`Detectors` (the property `SbomMarkDetectors`, a list separated by semicolons) becomes one `--detector` option per
non-blank name, in order, and none when it is empty, so the standard detectors `project-assets` and `embedded-sbom` all
run; a name that no standard detector has is not checked here: the tool fails the pack with SBM3024 (decision D31).
`DecorationFile` becomes one `--decoration` option per file and `VariableFile` one `--variable-file` option per file, in
order, then the `--variable` options (an entry of the `DecorationVariables` property whose value is empty is left out,
so that the default of the decoration file applies, while a `DecorationVariableItems` item with an empty value is passed
with the empty value; decision D76); each `InputSboms` item becomes `--input-sbom` with its full path and the `;role=`
and `;scope=` parts that its metadata sets (decisions D37 and D38); each `Conclusions` item becomes `--conclude-license`
with the value `id=<id>[&version=<v>][&declared=<d>]&license=<l>&reason=<r>`, in which the item name and the `Version`,
`Declared`, `License` and `Reason` metadata are each percent-encoded with `Uri.EscapeDataString` (the version and the
declared license are left out when they are empty; a version range keeps its brackets, comma and space through the
encoding, and the task does not parse it), so that a reason with `;`, `&`, `=`, `%` or a line break reaches the tool
unchanged and the value has no blank or line break to split the settings file; an item without a license or a reason is
passed on with an empty value, so that the library reports the one SBM3048 (decisions D54 and D55). The settings file is
the input of the incremental build, so a changed item generates the SBOMs again, and the targets pass
`Conclusions="@(SbomMarkConclude)"` in the pack, installer and packages.config calls alike, in the outer build of a
multi-targeted project as well. Each `Waivers` item (decision D82) becomes `--waive` with the value
`rule=<r>&component=<c>&reason=<t>[&reviewed-by=<n>][&until=<d>]`: the component is the `Component` metadata when it is
set and the item name otherwise, and every value is percent-encoded with `Uri.EscapeDataString`, so that a reason with
`;`, `&`, `=`, `%` or a line break reaches the tool unchanged (`WaiverArgument`). The rule, the component and the reason
are written even when empty, so that the library names the one problem (SBM4009, SBM4005 or SBM4006); the reviewer and
the expiry are left out when empty. The task does not parse or validate the items. As for `Conclusions`, the settings
file is the input of the incremental build, so a changed item generates the SBOMs again, and the targets pass
`Waivers="@(SbomMarkWaive)"` in the pack, installer and packages.config calls alike. Each `ProjectLicenses` item that
states a `License` or a `LicenseFile` becomes `--project-license` with the value `name=<name>[&alias=<a>]&license=<l>`
or `...&file=<path>` (the expression wins when both are set), every part percent-encoded, so that a path with `;`
reaches the tool unchanged; an item with no name or with neither is left out (a project that declares no license gives
the library nothing to state, and a published project then has NOASSERTION and SBM3004; decision D68). Since 0.1.6 an
item that states a license also passes the decorations of its project: the metadata `DecorationFile`, `VariableFile` and
`Variables` are lists of values that the probe percent-encoded, separated by semicolons (a value never holds one), and
each value is appended unchanged as a part `&decoration=`, `&variable-file=` or `&variable=` in that order; the
variables only when there is a decoration, which is what the tool accepts. The targets pass the items in the pack call
only. The `Selection` items become `# selection:` comment lines in ordinal order (PR 14d, decision D44), so that a
change of what is described changes the file; `SubjectName` and `SubjectVersion` give the output `SidecarBaseName`, the
trimmed name and version joined by a dot with every character that a file name cannot hold replaced by an underscore, as
`generate` names the files of a folder subject.

**SbomMarkTask.Execute**: finds the `dotnet` host (the `DotNetHostPath` override, `DOTNET_HOST_PATH`, `DOTNET_ROOT`,
then `PATH`); none is the error SBM5004. It then asks the host for its runtimes (`dotnet --list-runtimes`, at most 30
seconds); a host that lists no `Microsoft.NETCore.App` runtime of version 10 or later is the error SBM5004 too, with the
versions that it has, and the tool is not started (decision D62). A host that cannot answer (it does not start, fails or
is too slow) is not rejected: the tool is started, and its failure is SBM5005. Otherwise it runs
`dotnet {ToolDllPath} generate --nupkg {Package} --embed --msbuild-diagnostics --assets ... --output ... --report-file ... --notices-file ... @{SettingsFile} [literal settings]`,
with each argument quoted when it has blanks, quotes, semicolons or line breaks, and every value that the task hands to
the tool (the package, installer, payload folder, subject, assets, folders and the literal settings) written with a
second `@` when it starts with one. The literal settings are the `#!literal` lines of the settings file (see
`SbomMarkWriteSettings`). The `--assets` value of the project is
`{AssetsFile};tfm={TargetFrameworks joined by commas}[;rid={RuntimeIdentifier}]`, and each extra assets item adds one
with its own metadata.

`Msi` and `PayloadFolder` change the command: `dotnet {ToolDllPath} generate --msi {Msi} [--fallback-folder ...]
--subject-name ... --subject-version ... --msbuild-diagnostics [--output ...] @{SettingsFile}`, or `generate --folder
{PayloadFolder} [--msi-payload]` with the same subject options (`--msi-payload` only with `InstallerPayload`; the
folder of a project output is described as it is). Each `PackagesConfig` item adds `--packages-config {full path}` and
`PackagesDirectory` adds `--packages-dir`, before `--output`. The assets of the project apply to every input (decision
D45): the `--assets` option follows `--msbuild-diagnostics`, so an installer or an output folder gets the restore graph
of the project that it was built from, and a binding without frameworks (the empty `TargetFrameworks`) stands for the
only target of the file in the tool; the embedding of a package does not apply.
A task that has none or more than one of the three inputs fails with SBM5005 before it looks for the host.

**SbomMarkTask output handling**: the tool prints its diagnostics as `SbomMark : {severity} {code}: {message}`, which
`ToolTask` logs as an MSBuild warning or error with the code. A line that starts with `Error:` is an error of the tool
without a code (a bad argument, a file problem) and is logged as SBM5005. When the tool exits with a non-zero code and
logged no error, the task logs SBM5005 with the exit code.

MSBuild applies `WarningsAsErrors` (as `MSBuildWarningsAsErrors`), `NoWarn` and `-warnaserror` to the warnings that a
task logs, because the logged line carries the code, but it applies `TreatWarningsAsErrors` to the compiler only. The
targets therefore pass `TreatWarningsAsErrors`, `WarningsNotAsErrors` and `NoWarn` to both tasks. A warning line of the
tool with a generation or packaging code (`SBM1xxx` to `SBM6xxx`) is logged as an error line (the word `warning` becomes
`error`, nothing else changes) when `TreatWarningsAsErrors` is `true` and the code is in neither `WarningsNotAsErrors`
nor `NoWarn` (read in any letter case, separated by semicolons, commas or white space); a code in `NoWarn` stays a
warning so that MSBuild turns it into a message. A conformance finding (`SBM7xxx`) is never promoted this way: the
profile setting and `sbommark check --fail-on` gate it, and `WarningsAsErrors` still promotes a named code (decision
D49). The upstream data-quality warning SBM7308 (decision D69) is such a finding, so it stays a warning under
`TreatWarningsAsErrors`, while the error SBM7309 that `SbomMarkUpstreamConformance=error` gives is an error line and
fails the pack, and so does the error SBM7311 of the opt-in gate `SbomMarkConformanceFailOn` (decision D80). The tool
also prints one summary line for each profile, which is plain text that is not in the canonical format (its `error(s)`
counts are not a diagnostic), so MSBuild logs it as a message; so is a `waived` line (decision D82), which is not
a diagnostic line, while the warnings SBM7312 and SBM7313 about a stale or an expired waiver are conformance warnings
that stay warnings. `SbomMarkWriteSettings` makes SBM5011 an error under the
same rule, and the targets do so for the warnings SBM5002 and SBM5012 that they log themselves. A task that logged an
error fails although the tool succeeded.

**SbomMarkTask failure handling** (decision D51): `Execute` runs the tool as described and, when it fails (any error,
including the warnings that `TreatWarningsAsErrors` promoted) and `DeletePackageOnFailure` is `true`, deletes the
package that it was given and its `.snupkg` and `.symbols.nupkg`, and logs a message that says so, because a pipeline
that ignores the exit code would publish a package without the SBOMs that the build promised. The targets set it unless
the project sets `SbomMarkKeepPackageOnError` to `true`. A package with the signature entry `.signature.p7s` is kept: it
is a finished artifact, and the failure (SBM5007) is that the tool refused to change it. A file that cannot be deleted
is a message, not another error. A failure before the tool starts (SBM5001, SBM5002 from the targets, SBM5005 for a
wrong input and SBM5004 for a missing host from the task) leaves the package, which generation has not touched.

**SbomMarkTask.Cancel**: the `ToolTask` base class ends the tool process. The tool's own cleanup of its temporary file
cannot run then, so the next run removes it (SBM5010), and the original package is intact in every case (decision D19).

### Error Handling

`SbomMarkWriteSettings` fails only when the file cannot be written. `SbomMarkTask` reports a missing `dotnet` host
(SBM5004) and a failed tool run (SBM5005) as errors, and logs every diagnostic that the tool prints with its own code
and severity, so the usual warning controls apply. Library exceptions never reach MSBuild because the tool process
isolates them.

### Dependencies

- `Microsoft.Build.Utilities.Task` and `Microsoft.Build.Utilities.ToolTask`, for the base classes and the logging
  helpers.
- The bundled `sbommark` tool (SbomMarkTool), run through the `dotnet` host.

### Callers

- The targets `_SbomMarkPrepare` (the settings task) and `SbomMarkGenerate` (the tool task) in
  `buildCommon/DemaConsulting.SbomMark.MSBuild.targets`.
