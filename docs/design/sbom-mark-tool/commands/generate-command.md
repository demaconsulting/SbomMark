### GenerateCommand

![Commands Structure](CommandsView.svg)

#### Purpose

`GenerateCommand` implements `sbommark generate`: it writes the CycloneDX and SPDX SBOMs of a `.nupkg` package or of a
folder of files, or embeds them into the package, and writes the dependency report and the third-party notices. It is a
thin caller of `SbomGenerator`, `NupkgSbom` and `SbomDocument` in SbomMarkCore and holds no SBOM logic of its own. The
MSBuild extension runs this command out of process.

#### Data Model

**Name**: `string` constant — `generate`, the command word that `Program` dispatches on.

The command is stateless: a static class with no fields. Its input is the `Context`:

- `--nupkg <file>`, `--folder <dir>` or `--msi <file>` (exactly one is required),
  `--assets <file>[;tfm=<tfm>[,<tfm>]][;rid=<rid>][;bundled]` (repeatable and optional with `--nupkg`, see below;
  `bundled` marks the restore data of a project whose output the package bundles, decision D47), `--kind`, `--supplier`,
  `--author`, `--author-url`, `--author-email`, `--manufacturer-url`, `--published-project <id>[=<version>]`
  (repeatable), `--detector <name>` (repeatable; PR 12), `--package-folder <dir>` (repeatable),
  `--trust-assets-package-folders`, `--assembly-name <name>` (repeatable), `--timestamp`, `--deterministic-timestamp`,
  `--namespace-base` (values passed to `SbomGenerationOptions` unchanged); with `--folder` the options `--subject-name`
  and `--subject-version` (both required) name the subject, the optional `--subject-license`, `--subject-purl` and
  `--subject-url` give its license, package URL and home page (decision D74), and the options that describe a package
  (`--expected-name`, `--expected-version`, `--embed` and `--embed-notices`) are rejected, as are the five subject
  options with `--nupkg`,
  because an option that does not apply must not be ignored silently. The options of the restore graph, `--assets`,
  `--package-folder`, `--published-project` and `--trust-assets-package-folders`, are evidence and apply to a folder and
  an installer too (decision D45); the target frameworks of `--assets` are a list in one value or one value each;
- `--framework <tfm>[,<tfm>]` (repeatable; `,` and `;` separate the values) and `--runtime <rid>` (once) are the
  target frameworks and the runtime identifier of every `--assets` value, the separate form of its `tfm=` and `rid=`
  parts (decision D78): the command builds the same `SbomAssetsBinding` from either form, rejects the separate options
  together with a `tfm=` or `rid=` part of any value, rejects either option without `--assets`, a second `--runtime`
  and an empty value, and makes these checks before any work;
- with `--msi <file>` (PR 10), the same subject options (`--subject-license`, `--subject-purl` and `--subject-url`
  too) are accepted and the package options are rejected, and
  `--fallback-folder <dir>` names the payload folder that stands in for the administrative image when none can be made;
  `--folder <dir>` with the flag `--msi-payload` describes the payload that is bound into an installer that is not built
  yet; `--fallback-folder` needs `--msi` and `--msi-payload` needs `--folder`;
- `--packages-config <file>` (repeatable) and `--packages-dir <dir>` become `SbomGenerationOptions.PackagesConfigs` and
  `PackagesDirectory` (decisions D33 and D35). They are evidence and apply to every input, `--nupkg`, `--folder` and
  `--msi`, so a firmware package that has no dependencies in its nuspec gets them from the `packages.config` of its
  project; `--packages-dir` without `--packages-config` is an `ArgumentException`;
- `--detector <name>` (repeatable) becomes `SbomGenerationOptions.Detectors` (decision D31): the names of the detectors
  that find the dependencies, ignoring letter case. The standard detectors are `project-assets` (the restore graph),
  `packages-config` (the packages that `--packages-config` lists, decision D35), `nuspec` (the dependencies that the
  nuspec declares, decision D34) and `embedded-sbom` (the SBOMs of dependency
  packages, decision D32); without the option the detectors whose evidence exists run (the restore graph with
  `--assets`, `packages-config` with `--packages-config`, else for a package `nuspec`, and `embedded-sbom`), so for a
  package whose dependencies carry no SBOM the files are those
  of a call without the option. `--assets` is not required: without it the dependencies come from the nuspec of the
  package (a package that was packed by hand, decision D34; the one-liner after `nuget pack` is in the user guide), and
  naming `project-assets` without it is the error SBM3001. A name that no standard detector has is the error SBM3024
  that the generator throws, which the command prints with its code, exits 1 and writes no file. The tool loads no
  third-party detector (the plugin interface is for library users). With `--folder` or `--msi` the option is not
  rejected: the command passes the selection through and the generator ignores a detector that cannot apply to it (the
  nuspec, or the restore graph without `--assets`),
  continues and writes both SBOMs with the warning SBM3028 (decisions D31, D41 and D45);
- `--build-dependencies include|exclude` (default `include`), `--exclude-package <id>` (repeatable) and the flag
  `--exclude-implicit-packages` (`SbomGenerationOptions.ExcludedPackages` and `ExcludeImplicitPackages`, decision D75: a
  package that does not ship is left out and named in SBM3013, one that ships is kept with the warning SBM3052; both
  apply to a package, a folder and an MSI), `--conclude-from-declared`, `--random-identity` and
  `--conformance <profiles>|none` (default `bsi-tr-03183-2`, the profile names separated by `;` or `,`; they become
  `SbomGenerationOptions.ConformanceProfiles`, and the warnings of the failed rules are part of the diagnostics that the
  command prints), and the flag `--conformance-include-excluded` (`SbomGenerationOptions.ConformanceIncludeExcluded`,
  decision D54: by default the conformance rules skip the components that do not ship and one SBM7307 information says
  how many), and `--upstream-conformance warn|error|ignore` (default `warn`;
  `SbomGenerationOptions.UpstreamConformance`, decision D69: the failed rules of components that only an upstream SBOM
  describes are SBM7308 warnings, SBM7309 errors, which exit with 1, or one SBM7310 information;
  `CheckCommand.ParseUpstreamConformance` parses the value, shared with `check`, and another value is an
  `ArgumentException`), and the conformance output options (decision D80): the flag `--verbose` (each conformance
  finding is printed), `--conformance-report <file>` (the JSON report) and `--conformance-fail-on none|warning|error`
  (default `none`; the opt-in gate, SBM7311). They are read with the other options, before any work;
- `--decoration <file>`, `--variable-file <json>` and `--variable <name>=<value>` (all repeatable; decisions D37 and
  D43). The variables are those of the `--variable-file` files in order (`SbomDecoration.LoadVariables`, a later file
  wins), over which every `--variable` wins; each `--decoration` file is loaded with
  `SbomDecoration.Load(path, variables)` and the list becomes `SbomGenerationOptions.Decorations`, applied in the order
  of the options. An invalid decoration or variable file is a `SbomException` that is reported through
  `Context.WriteFailure` before any work, and a `--variable` that is not `name=value`, or a variable option without
  `--decoration`, is an `ArgumentException`;
- `--input-sbom <file>[;role=<role>][;scope=<scope>]` (repeatable; decisions D38 and D43) becomes an entry of
  `SbomGenerationOptions.InputSboms`. It is evidence and applies to every input, `--nupkg`, `--folder` and `--msi`. A
  value without a path, with a part that is not `role=` or `scope=`, or with a part twice is an `ArgumentException`; the
  generator checks the role, the scope and the file, and an error (SBM3041) is printed with its code and exits 1 without
  writing a file;
- `--conclude-license "id=<id>[&version=<v or range>][&declared=<expression>]&license=<expression>&reason=<text>"`
  (repeatable; decisions D54 and D55) becomes an
  entry of `SbomGenerationOptions.LicenseConclusions`. Every value is percent-encoded (the MSBuild task uses
  `Uri.EscapeDataString`) and decoded with `Uri.UnescapeDataString`, so that a reason may hold `;`, `&`, `=` and `%`;
  the value is split at `&` and each part at its first `=`. A part with another key than `id`, `version`, `declared`,
  `license` or `reason`, a part without `=`, an empty part (a leading, trailing or doubled `&`, or an empty value), or a
  key twice is
  an `ArgumentException`; a missing key stays empty and the generator
  checks the values (SBM3048 for an invalid conclusion, which is printed with its code and exits 1 without writing a
  file; SBM3046, SBM3047 and SBM3049 are warnings);
- `--waive "rule=<SBMnnnn>&component=<component>&reason=<text>[&reviewed-by=<name>][&until=<yyyy-MM-dd>]"` (repeatable;
  decision D82) becomes an entry of `SbomGenerationOptions.Waivers` (`CommandOptions.ParseWaiver`, shared with `check`),
  a waiver of one component-level conformance finding of one component that the run applies and records in the SBOM.
  Every value is percent-encoded and decoded like `--conclude-license` (`;`, `&`, `=` and `%` may appear in a reason);
  the value is split at `&` and each part at its first `=`. A part with another key than `rule`, `component`, `reason`,
  `reviewed-by` or `until` (letter case is not significant), a part without `=`, an empty part, or a key twice is an
  `ArgumentException`; a missing key stays empty and the generator checks the values: SBM4009 for an invalid waiver,
  SBM4005 for a component that is not found, SBM4006 for a duplicate, each printed with its code, exit code 1, and
  nothing written. The `component` is `subject`, the id of a decoration component, `purl:` and a full package URL, or a
  package id that names exactly one component (a package URL without its qualifiers, or a package id, that several
  components match is SBM4009, which names the candidates);
- `--project-license "name=<name>[&alias=<name>]&license=<expression>"` or `"name=<name>[&alias=<name>]&file=<path>"`
  (repeatable; decision D68) becomes an entry of `SbomGenerationOptions.ProjectLicenses` (`ParseProjectLicense`), the
  license of a project of the same build that is published in the same release. Every value is percent-encoded and
  decoded like `--conclude-license`; a part with another key than `name`, `alias`, `license`, `file`, `decoration`,
  `variable-file` or `variable`, a part without `=`, an empty part or a key twice (except the last three, which may
  repeat) is an `ArgumentException`, and a missing key stays empty, so that the generator rejects an entry without a
  name, or with neither or both of a license and a file, as an `ArgumentException` too (nothing is written). Since 0.1.6
  the parts `decoration=<path>`, `variable-file=<path>` and `variable=<name>%3D<value>` give the decorations of the
  project itself: the variables are built as those of `--decoration` are (`CommandOptions.BuildVariables`: the variable
  files in order, a later file wins, then the `variable=` entries, which win over every file), every `decoration=` file
  is loaded with them and becomes an element of `SbomProjectLicense.Decorations`, and the generator carries the
  conclusion that they state for the project. A `variable-file=` or `variable=` without a `decoration=`, or a
  `variable=` that is not `name=value`, is an `ArgumentException`; a decoration or a variable file that cannot be loaded
  is the error (SBM4001 to SBM4010) that names the file, printed with its code, exit code 1 and nothing written (the
  sibling's own pack would fail on the same file). The entries are parsed before the installer image is prepared, so
  such an error ends the command before any work;
- `--format cyclonedx|spdx|all` (default `all`) and `--output <folder>` (default the current folder, or no sidecar
  files with `--embed`);
- `--output-name <pattern>` (decision D79) names the files that `--output` receives: literal text and the fields
  `{subject}`, `{version}`, `{rid}` and `{format}` (`cdx.json` or `spdx.json`). The helper class `OutputName` (in
  `OutputName.cs`, folded into this unit like `MsiImage`) parses the pattern, expands it and checks the name. It does
  not apply to `extract` and does not rename the report and notices files;
- `--embed` and `--embed-notices` (embed the SBOMs, and the notices, into the package; `--embed-notices` needs
  `--embed`), `--expected-name` and `--expected-version` (the legacy identity that the nuspec is checked against);
- `--report-file <file>` and `--notices-file <file>` (write the dependency report and the notices), the report options
  `--report-group none|license|supplier`, `--report-dependencies direct|all`, `--report-third-party-only` and
  `--report-build-dependencies` and `--report-purl`, and `--notices-depth <1-6>`; the global `--depth` is the heading
  depth of the report.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — holds the options and receives the output.
- *Returns*: `void`.
- *Preconditions*: `context` is not null and names the `generate` command.
- *Postconditions*: One file per requested format is in the output folder, named after the package file without its
  `.nupkg` extension (for an MSI, after the MSI file; for a folder: `{subject name}.{subject version}`, with characters
  that a file name cannot hold replaced by `_`), with `.cdx.json` or `.spdx.json`; the folder was created when it did
  not exist. Each diagnostic of the generator and of the writers was reported through `Context.WriteDiagnostic`, and a
  line `Wrote {path}` was written per file. With `--output-name` the file of a format has the expanded pattern as its
  name instead (the same folder rules). When the generator throws a `SbomException`, its diagnostics are reported
  through `Context.WriteFailure`, so `Context.ExitCode` is 1, and no file is written.

The command reads and checks every option first, builds `SbomGenerationOptions`, calls `SbomGenerator.Generate`, and
reports the diagnostics. With `--embed` it then calls `NupkgSbom.Embed` with the formats, the notices options (depth 1,
or the global `--depth`) and a cancellation token that Ctrl+C and SIGTERM cancel; an embedding that fails is reported
(SBM5007 for a signed package, SBM5009 for a package in use) and ends the command, so that no sidecar file describes
a package that was not changed. It then writes the report and the notices files from the same document (UTF-8 without a
byte order mark, LF line endings, folders created, one `Wrote {path}` line each), and saves the document with
`SbomDocument.Save` once per format when an output folder is given. An `--assets` value is split at `;`: the first
part is the path, `tfm=` takes a comma-separated list and `rid=` one identifier. A value without `tfm=` gets an
empty list of target frameworks, which the generator reports as SBM3002 for a package and resolves to the only target
of the file for a folder or an installer (decision D45). `--framework` and `--runtime` replace the parts: each
`--assets` value is parsed as before, and its binding then takes the target frameworks of all `--framework` values (in
order) and the runtime identifier of `--runtime`; a value that has a `tfm=` or `rid=` part, even an empty one, is the
mixture that is rejected. `bundled` has no separate option and stays a part of the value.

**The conformance output** (decision D80). `ParseConformanceOutput` reads `--verbose`, `--conformance-report` and
`--conformance-fail-on` before any work and rejects a blank report file, a gate value that is not `none`, `warning` or
`error` (letter case is not significant), and a report or a gate other than `none` together with `--conformance none`,
because nothing would be evaluated. After `SbomGenerator.Generate` the command writes every diagnostic of the result as
before, except the conformance diagnostics that are warnings or information (the findings of the profiles and the notes
of `SbomGenerationResult.Conformance`, compared by reference) when `--verbose` is not given: an error finding is never
quieted, so the exit code, which `Context.WriteDiagnostic` sets for an error, is that of earlier versions. Then
`WriteConformance` writes the summary line of each profile through `ConformanceReport.Line`, writes the JSON report when
`--conformance-report` is given, and writes SBM7311 with `Context.WriteCodedError` when `ConformanceReport.Failing` is
not 0. `ConformanceReport` counts as `check` does: the errors, the warnings without SBM7308, and the SBM7308 warnings
apart; the gate counts the errors, and with `warning` the warnings too. The findings that the waivers of the run accept
(decision D82, `SbomProfileResult.Waived`) are not findings: they are counted apart, as `waived`, and never count toward
the gate, while the warnings SBM7312 and SBM7313 (a stale or an expired waiver) are ordinary warnings of the profile, so
they do. `ConformanceReport.Counts` builds the counts of the summary, which `check` shares: the text of a run without a
waived finding is `No findings.` or `N finding(s): E error(s), W warning(s).`, and with waived findings it ends with
`, K waived.` (`No findings, K waived.` when nothing else is reported), and `check` also adds
`, R recorded waiver(s) not applied` for the waivers that the SBOM records and the caller did not apply (a generation
applies every waiver that it records, so `generate` never has any); the hint sentence is added when anything is reported
or waived. With `--verbose` the command also writes one line for each waived finding, before the summary lines
(`ConformanceReport.WaivedLine`: `waived {code}: {title}: {component}; reason: {reason}`, and `; reviewed by {name}` and
`; until {date}` when the waiver has them); the line is not a warning, so the MSBuild task logs it as a message.
`ConformanceReport.Build` writes the report with `Utf8JsonWriter` (no reflection; `Indented`, two spaces, LF, relaxed
escaping because the file is not HTML) from the result, the options of the run and the tool version, and appends one
line feed. The command writes the bytes with `File.WriteAllBytes` after `PathHelpers.CreateParentDirectory`: **the path
is used as it is and no decision depends on its text**. The report is written before the gate is decided, and the gate
does not stop the command (the SBOMs are still written, as they are for any error diagnostic). The report lists the
waived findings of each profile (`waivedFindings`), the recorded waivers that were not applied (`recordedWaivers`, empty
for a generation) and the counts (`waived` of a profile and of the summary, and `recordedWaivers` of the summary); see
the *Conformance report* section of the user guide for the members. The schema `sbommark-conformance-report/1` was
extended in place for this, because it had not been released (decision D80, amended). The JSON Schema of the report,
`Commands/sbommark-conformance-report-1.schema.json`, is an embedded resource of the tool; the tests validate the
generated reports against it.

**The output file names.** `ParseOutputName` reads `--output-name` with the other options, before any work: it gives the
pattern to `OutputName.Parse` with the number of formats and the runtime identifier of the run (`--runtime`, else the
`rid=` of the first `--assets` value that has one, which is the same binding for both forms), and it rejects the option
with `--embed` and no `--output`. `OutputName.Parse` splits the pattern into literal text and fields (unknown fields, a
`{` without a `}` and a `}` without a `{` are errors that list the fields; the field names are not case sensitive) and
checks the pattern with a harmless text for each field, so that a literal `/`, `\`, the name `..` or an invalid
character fails before the generator runs; a name without `{format}` for two formats and `{rid}` without a runtime
identifier are errors too. After the generator ran, `PlanFiles` expands the pattern for each format, before anything is
embedded or written, so an expansion that is not a file name leaves the package and the output folder as they were. The
subject values are those of the options for a folder or an MSI and those of the document for a package. Each value is
made into a file name first (`_` for each separator of either platform and each character of
`Path.GetInvalidFileNameChars()` and NUL). The structural check of a name, applied to the pattern and to its expansions,
is in this order: empty or blank; rooted (`Path.IsPathRooted`); `/` or `\`; a character that a file name cannot hold;
exactly `.` or `..` (a name with dots in it, such as `a..b.json`, is a file name). The structural check looks at the
name only. No other check is made (no link check and no check of where the file lands): the host names both the output
folder and the pattern, and the tool trusts the paths that its host names (decision D79). The error of a name that fails
the structural check is an `ArgumentException`, exit code 1, and nothing is written. The path that is written is
`Path.Join(outputFolder, name)`, as it is for the default names, which are not checked and not changed.

For an MSI the command first makes the administrative image with the helper `MsiImage` (in `MsiImage.cs`): on Windows it
runs `msiexec /a "{msi}" /qn /norestart TARGETDIR="{temporary folder}"`, which extracts the files of the product
without a user interface and installs and registers nothing (it is not a sandbox: custom actions of the administrative
sequence of an MSI run, so only a trusted MSI is given to it), waits at most ten minutes per run and requires
exit code 0 (exit code 1618, another installation in progress, is retried up to six runs in all, after a
growing wait of five seconds times the attempt number, because Windows Installer runs one installation at a time; every
other failure, including the generic 1603, is final so that a failed MSI is not run again),
removes the copy of the MSI itself and the copies of its external cabinets from the root of the image, and
deletes the folder when the command ends. The generator then describes the image with
`SbomInstallerEvidence.InstalledBytes`, so the hashes are those of the installed bytes. When no image can be made (not
Windows, an unreadable MSI, a failed `msiexec`) and `--fallback-folder` is given, the command prints the reason and
describes that folder with `FallbackFolder`; without it the failure is an `IOException`. `--msi-payload` selects
`PayloadFolder`. The file paths of an image are relative to the image, so they start with the folder names that the
installer gives its directories (`PFiles64/...`).

#### Error Handling

A bad argument throws `ArgumentException`, which `Program.Main` prints as `Error: {message}` with exit code 1: a missing
input, an invalid `--format` or `--build-dependencies` value, an empty `--assets` path or an `--assets` part that is not
`tfm=` or `rid=`, `--framework` or `--runtime` without `--assets` or together with a `tfm=` or `rid=` part, a second
`--runtime` or an empty value of either, an `--output-name` that is not one file name or has an unknown, unclosed or
stray field, a name without `{format}` for two formats, `{rid}` without a runtime identifier, and `--output-name` with
`--embed` and no `--output`, and an unknown `--kind` (rejected by the generator), a `--waive` value with an empty part,
a key that is not one of its five keys or a key twice, a `--conformance-report` with a blank file or with
`--conformance none`, and a `--conformance-fail-on` value that is not `none`, `warning` or `error` or that is not `none`
with `--conformance none`. The conformance gate is not an argument error: it is the coded error SBM7311, written by
`Context.WriteCodedError` (exit code 1). An error of the generator is a `SbomException` with coded diagnostics, which
the command reports (in the MSBuild canonical format when requested) before it returns, leaving exit code 1. A file that
cannot be written throws an `IOException` or `UnauthorizedAccessException`, which `Program.Main` reports as an expected
error.

#### Dependencies

- **Context** — the options, `WriteLine`, `WriteDiagnostic`, `WriteCodedError` and `WriteFailure`.
- **SbomMarkCore** — `SbomGenerator`, `SbomGenerationOptions`, `SbomAssetsBinding`, `SbomWaiver`, `SbomDocument`,
  `SbomFormat` and the
  conformance result (`SbomGenerationResult.Conformance`, `SbomConformanceSummary`, `SbomProfileResult`,
  `SbomWaivedFinding`), all through
  the public API.
- **PathHelpers** — `CreateParentDirectory` creates the output folder and the folder of the report.
- **MsiImage** — the administrative image of an MSI (`msiexec /a`), for `--msi`.
- **OutputName** — the pattern of `--output-name`: its parsing, expansion and the structural check of the name.
- **ConformanceReport** — the summary line, the counts, the waived-finding and recorded-waiver lines, the gate count and
  the JSON report of
  the conformance output (in `ConformanceReport.cs`, with the `ConformanceFailOn` enumeration).
- **CommandOptions** — `ParseWaiver`, `LoadDecorations` and `BuildVariables`, shared with `CheckCommand`.

#### Callers

- **Program** — `Program.Run` calls `GenerateCommand.Run` when the command is `generate`.
