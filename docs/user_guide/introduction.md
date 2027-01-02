# Introduction

The workflow below follows a package from `dotnet pack` to verification: SbomMark reads the package identity, the
dependencies and the payload, generates the SBOMs, embeds them in the package, and later verifies the package against
them and extracts sidecar SBOMs.

![Workflow of SbomMark in four steps: build the package, generate the CycloneDX and SPDX SBOMs, embed them with the
dependency report and notices, and verify the package and extract sidecar SBOMs](workflow.svg)

## Purpose

SbomMark generates CycloneDX and SPDX software bills of materials (SBOMs) during .NET builds and embeds
them in NuGet packages and installers. It is delivered as three packages that share one engine:

- **DemaConsulting.SbomMark**: the core library, for tools that embed SBOM generation.
- **DemaConsulting.SbomMark.MSBuild**: the MSBuild extension, which generates the SBOMs of a project
  during `dotnet pack`.
- **DemaConsulting.SbomMark.Tool**: the command-line tool, `sbommark`.

.NET 10 is needed on the build system to run the tool, but SbomMark builds SBOMs for essentially anything: .NET
Framework applications, native programs, firmware, installers and more. The MSBuild extension runs the bundled tool,
so the project that it packs can target any framework.

SbomMark 0.1.0 is the first stable release, and this guide describes what it delivers. The core library loads
CycloneDX and SPDX SBOMs and saves them in either format (see *Core Library*); the MSBuild extension embeds the SBOMs
of a project in its package during `dotnet pack` and describes WiX installers (see *MSBuild Extension*); the tool
generates the SBOMs of a built package, a folder or an installer, writes the dependency report and the notices, checks
SBOMs for conformance, and verifies packages and extracts sidecar SBOMs from them. The decoration of SBOMs is covered
below. The `decorate`, `merge` and `diff` commands, writing CycloneDX 1.7, SPDX 3.0.1 output, signing of SBOMs and
generation from a project file with the tool are planned for later releases and are not current behavior (the
repository roadmap separates what 0.1.0 delivers from what is planned). This guide describes the command-line tool, the
MSBuild extension and the core library as they are in 0.1.0.

## Scope

This user guide covers:

- Installation instructions
- Usage examples for common tasks
- The built-in `sbommark help` command
- Command-line options reference
- Loading and saving SBOMs with the core library
- Practical examples for various scenarios

# Continuous Compliance

SbomMark follows the
[Continuous Compliance](https://github.com/demaconsulting/ContinuousCompliance) methodology, which ensures
compliance evidence is generated automatically on every CI run.

## Key Practices

- **Requirements Traceability**: Every requirement is linked to passing tests, and a trace matrix is
  auto-generated on each release
- **Linting Enforcement**: LintMark, TextLint, and YamlLint are enforced before any build proceeds
- **Automated Audit Documentation**: Each release ships with generated requirements, justifications,
  trace matrix, and quality reports
- **CodeQL and SonarCloud**: Security and quality analysis runs on every build
- **Continuous Integration**: GitHub Actions workflows run the quality checks on Linux, and the builds
  and integration tests on Windows, Linux, and macOS

# Installation

## Prerequisites

- **Build machine**: the **.NET 10 SDK** or later (.NET 11 works too), on Windows, Linux or macOS. It installs the
  tool, and its runtime runs `sbommark` and the bundled tool of the MSBuild extension.
- **MSBuild extension**: MSBuild 17.8 or later (the task targets `netstandard2.0`, so Visual Studio MSBuild and
  `dotnet msbuild` both load it), and the .NET 10 runtime for the bundled tool (`SBM5004` when the `dotnet` host
  has no .NET 10 or later runtime).
- **Core library**: a process on .NET 10 or .NET 11, because the library targets `net10.0` and `net11.0`.
- **The software that you describe**: anything. SBOMs describe packages, folders and installers of any target, such as
  .NET Framework, native programs and firmware; only the build machine needs .NET 10.
- **Windows Installer (MSI)**: the administrative image of an installer needs Windows; other systems describe the
  payload folder as fallback evidence (`SBM3022`) or write no SBOM (`SBM5012`).
- **Network**: not needed. Generation reads the package, the assets file and the local NuGet package folders.

## Install the Tool

Install the tool globally using the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.SbomMark.Tool
```

## Quick Start

The path from a project to a verified, signed package with release SBOMs has five steps:

```bash
# 1. Reference the MSBuild extension from the project that you pack (a development dependency)
dotnet add package DemaConsulting.SbomMark.MSBuild

# 2. Pack: the CycloneDX and the SPDX SBOM are generated and embedded in the package under _manifest/
dotnet pack -c Release -o artifacts

# 3. Verify that the embedded SBOMs describe the files of the package, and check them for conformance
sbommark verify artifacts/My.Lib.1.0.0.nupkg
sbommark check artifacts/My.Lib.1.0.0.nupkg --fail-on error

# 4. Sign the package (SbomMark refuses a signed package, so embed first and sign last)
dotnet nuget sign artifacts/My.Lib.1.0.0.nupkg --certificate-path cert.pfx

# 5. Extract the sidecar SBOMs, which carry the SHA-512 of the signed package, for the release
sbommark extract artifacts/My.Lib.1.0.0.nupkg --output release
```

Make sure that the reference is a development dependency
(`<PackageReference Include="DemaConsulting.SbomMark.MSBuild" Version="x.y.z" PrivateAssets="all" />`) and set
`SbomMarkSupplier` to the organization that ships the package. A project that is not packed by MSBuild uses
`sbommark generate` on the package, a folder or an installer instead of step 1 and 2; see *Generate SBOMs*. The first
`check` findings tell you what the SBOM lacks (licenses of dependencies, for example); see *Checking an SBOM* and
*Starting a New Project*.

# Usage

## Display Version

Display the tool version:

```bash
sbommark --version
```

## Default Behavior

When invoked with no arguments, the tool displays the banner and copyright notice, then the version of the
core library it uses and a pointer to the commands:

```bash
sbommark
```

## Generate SBOMs

The `generate` command writes the CycloneDX and the SPDX SBOM of a built `.nupkg` package. It reads the package, the
`project.assets.json` of its project and the local NuGet package folders, and needs no network access:

```bash
sbommark generate --nupkg artifacts/My.Lib.1.0.0.nupkg --assets "obj/project.assets.json;tfm=net10.0" --output sbom
```

`--assets <file>[;tfm=<tfm>[,<tfm>]][;rid=<rid>]` binds an assets file to the target frameworks the package is built
for; repeat it for more files, and quote the value because `;` ends a shell command. Add `;bundled` for the assets file
of a project whose output the package ships (a tool published into `tools/`): that project becomes a component of the
package, with its packages and projects beneath it, and the files that it ships belong to them. The files are named
after the package: `My.Lib.1.0.0.cdx.json` and `My.Lib.1.0.0.spdx.json`. A package that was packed by hand has no assets
file; leave `--assets` out (see *SBOMs of a Hand-Packed Package*). Instead of the `tfm=` and `rid=` parts,
`--framework <tfm>[,<tfm>]` (repeatable) and `--runtime <rid>` give the target frameworks and the runtime identifier to
every `--assets` value, so that a call that repeats `--assets` names them once:

```bash
sbommark generate --nupkg artifacts/My.Tool.1.0.0.nupkg --assets obj/project.assets.json \
  --framework net10.0 --runtime win-x64 --output sbom
```

Use one form: `--framework` or `--runtime` together with a `tfm=` or `rid=` part of any `--assets` value is an argument
error, and so is either option without `--assets`. Assets files that need different frameworks keep the combined form,
which also has the `bundled` part. Further options:

- `--format cyclonedx|spdx|all` (default `all`) and `--output <folder>` (default: the current folder)
- `--output-name <pattern>` names the files that `--output` receives, for a script that wants its own names (see
  *File Names of the SBOMs* below)
- `--kind`, `--supplier`, `--author`, `--author-url`, `--author-email` and `--manufacturer-url` describe the package;
  without `--kind` the package is an application when its nuspec declares the package type `DotnetTool`, else a library
- `--subject-license`, `--subject-purl` and `--subject-url` describe the subject of a folder or an installer, which
  has no nuspec (see *SBOMs of a Folder*); with `--nupkg` they are an argument error
- `--published-project <id>[=<version>]` (repeatable) names projects that are published as packages in the same release;
  a published project that the package bundles has the version of the package unless the entry names another
- `--assets <file>` also works with `--folder` and `--msi` (see *The Restore Graph of a Folder or an Installer*)
- `--detector <name>` (repeatable) chooses the detectors that find the dependencies of the package (see *Detectors*
  below); the default runs the standard detectors whose evidence exists: `project-assets` with `--assets`,
  `packages-config` with `--packages-config`, else `nuspec`, and `embedded-sbom`
- `--packages-config <file>` (repeatable) and `--packages-dir <folder>` name the `packages.config` of the project that
  built the package, a folder or an installer, and the folder of the packages that its restore installed (see
  *SBOMs of a Firmware Application*)
- `--package-folder <folder>` (repeatable) names a package folder of the NuGet configuration (the MSBuild extension
  passes the global packages folder and the fallback folders); package files are read only from these folders, from the
  `NUGET_PACKAGES` folder and from `~/.nuget/packages`, and a package folder that only the assets file names is skipped
  with the warning `SBM3021`. `--trust-assets-package-folders` trusts the folders of the assets files instead; use it
  only for files that you control
- `--assembly-name <name>` (repeatable) names an output assembly of the packaged project when its `AssemblyName`
  differs from the package id, so that its binary is not reported as unattributed (`SBM3016`); the MSBuild extension
  passes the `AssemblyName` of the project
- `--build-dependencies include|exclude` (default `include`) and `--conclude-from-declared`, which copies the declared
  license of third-party packages to the concluded license: a policy assertion, not a review (see *Reviewed License
  Conclusions*)
- `--exclude-package <id>` (repeatable) and `--exclude-implicit-packages` leave packages out of the SBOM when they do
  not ship: the named packages, and the packages that the SDK adds to the project (`NETStandard.Library`, and what only
  it brings) as the restore data marks them. A package that ships is kept (`SBM3052` for a named one); see *A Repackaged
  Tool*. They apply to a package, a folder and an installer
- `--conclude-license "id=<id>[&version=<v>]&license=<spdx>&reason=<text>[&declared=<spdx>]"` (repeatable) records the
  license that a person concluded for one package after reviewing it (see *Reviewed License Conclusions*). `version`
  is a version or a NuGet version range, and the optional `declared` is the license that the package declared when it
  was reviewed: it is compared with the declared license of the package before any decoration, and a mismatch means
  the review is stale, so the conclusion is not applied and `SBM3049` says what changed. Percent-encode every value
  (`;`, `&`, `=` and `%` in a reason become `%3B`, `%26`, `%3D` and `%25`) and quote the argument, because `&` ends a
  shell command
- `--waive "rule=<SBMnnnn>&component=<component>&reason=<text>[&reviewed-by=<name>][&until=<yyyy-MM-dd>]"`
  (repeatable) waives one conformance finding of one component and records the waiver in the SBOM, like a `waivers:`
  entry of a decoration (topic `waivers` of `sbommark help`); `sbommark check` takes the same option. The `component` is
  `subject`, the `id` of a decoration
  component, `purl:` and a full package URL, or a package id that names exactly one component (several versions of one
  package need the package URL). Percent-encode every value and quote the argument, as for `--conclude-license`; the
  MSBuild extension passes it for you (see *Waivers*)
- `--project-license "name=<id>[&alias=<name>]&license=<spdx>"` (or `...&file=<path>`; repeatable) states the license of
  a project of the same build that is published in the same release (see *Licenses of Sibling Projects*). Percent-encode
  every value and quote the argument, as for `--conclude-license`; the MSBuild extension passes it for you. Add
  `&decoration=<path>` (with `&variable-file=<path>` and `&variable=<name>%3D<value>`, each repeatable) to carry the
  concluded license that the project states in its own decoration
- `--decoration <file>` (repeatable, applied in order) applies decoration files to the generated SBOMs, and
  `--variable <name>=<value>` and `--variable-file <json>` (both repeatable) give their `${name}` variables, the file
  from a flat JSON object or a VersionMark capture (see *Decoration* below and
  *Vendored Code, Toolchains and Variables*)
- `--input-sbom <file>[;role=<role>][;scope=<scope>]` (repeatable) merges an SBOM that another tool wrote, such as the
  manifest of vendored code (see *Vendored Code, Toolchains and Variables*)
- `--conformance <profiles>|none` (default `bsi-tr-03183-2`) names the profiles that are evaluated on the generated
  SBOM. The tool prints one summary line for each profile (`Conformance bsi-tr-03183-2: 6 finding(s): 0 error(s), 6
  warning(s).`); `--verbose` prints each finding, and `--conformance-report <file>` writes them as JSON (see
  *Conformance Output of generate*). The component rules skip the components that do not ship, and one information
  `SBM7307` counts them; `--conformance-include-excluded` evaluates them as well. `--upstream-conformance
  warn|error|ignore` (default `warn`) sets what the findings do that only the SBOM of a dependency package causes:
  `SBM7308` warnings, `SBM7309` errors that fail the run, or one `SBM7310` information (see *Upstream Findings*)
- `--verbose` prints every conformance finding as `check` does; `--conformance-report <file>` writes the JSON report of
  the conformance findings and creates its folder; `--conformance-fail-on none|warning|error` (default `none`) fails the
  run with `SBM7311` when a finding reaches that severity (see *Conformance Output of generate*)
- `--expected-name <id>` and `--expected-version <version>` cross-check the identity of the package. The identity
  always comes from the nuspec inside the package, so these options never set it: a value that differs from the nuspec
  is the warning `SBM5003` (the nuspec wins), which a build that passes the id and version it expects, as the MSBuild
  extension does, uses to find a stale or mismatched package. They apply only with `--nupkg`; with `--folder` or
  `--msi` they are an argument error (name those subjects with `--subject-name` and `--subject-version`)
- `--timestamp`, `--deterministic-timestamp`, `--namespace-base` and `--random-identity` control the identity of the
  document; the same inputs and the same time stamp give identical files
- `--embed` embeds the SBOMs into the package instead of writing files (add `--output` to also write byte copies), and
  `--embed-notices` adds the third-party notices; the package is replaced atomically, so a failure or Ctrl+C leaves it
  as it was. Embed before signing: a signed package is refused (`SBM5007`)
- `--report-file <file>` and `--notices-file <file>` write the dependency report and the notices, with
  `--report-group`, `--report-dependencies`, `--report-third-party-only`, `--report-build-dependencies`,
  `--report-purl`, `--depth` (the report) and `--notices-depth`

### File Names of the SBOMs

By default the files are named after the package (`My.Lib.1.0.0.cdx.json`, `My.Lib.1.0.0.spdx.json`), or after the
subject of a folder or an installer (`MyApp.1.2.3.cdx.json`). `--output-name <pattern>` chooses the names, so that a
release script needs no step that renames the files. The pattern is literal text and these fields:

| Field | Value |
| :---------- | :----------------------------------------------------------------------------------------------------- |
| `{subject}` | The name of the subject: the package id, or `--subject-name` |
| `{version}` | The version of the subject |
| `{rid}` | The runtime identifier: `--runtime`, else the `rid=` of the first `--assets` value that has one |
| `{format}` | The format and the extension: `cdx.json` for CycloneDX, `spdx.json` for SPDX |

```bash
sbommark generate --nupkg artifacts/My.Tool.1.0.0.nupkg --assets obj/project.assets.json \
  --framework net10.0 --runtime win-x64 --output sbom --output-name "{subject}-{version}-{rid}.{format}"
```

writes `sbom/My.Tool-1.0.0-win-x64.cdx.json` and `sbom/My.Tool-1.0.0-win-x64.spdx.json`. Use `{format}` when both
formats are written, which is the default: a name without it names one file, so it needs `--format cyclonedx` or
`--format spdx`, and `--output-name bom.json` with both formats is an error that says so. `{rid}` without a runtime
identifier is an error, not an empty text. The field names are not case sensitive, and another `{...}`, a `{` without
a `}` and a `}` without a `{` are errors that list the fields. With `--embed` the option needs `--output`, because it
names only the files that are written.

The name must be a file name inside the `--output` folder (the option names the folder). It is checked by its
structure, before anything is written, and rejected when it is empty or blank, rooted, has a `/` or `\` (on every
platform), is exactly `.` or `..`, or has a character that a file name cannot hold. A name with dots in it, such as
`a..b.json`, is a file name. The values of the fields are made into file names first, with `_` for those characters, so
a package id `a/b` gives `a_b` and an id `../x` gives `.._x`; a name that is exactly `..` after the expansion is
rejected. Nothing else about the name is checked: the host names both the `--output` folder and the name, and the tool
trusts the paths that its host names (decision D79). The report and the notices files are
named with `--report-file` and `--notices-file`, and `extract` keeps naming its files after the package. The MSBuild
property `SbomMarkOutputName` does the same for the sidecar files (see *Properties*).

### Conformance Output of generate

`generate` evaluates the profiles of `--conformance` (see *Profiles*) on the SBOM that it writes. Since a build can have
many findings that nobody reads, the output is short by default:

```text
Conformance bsi-tr-03183-2: 6 finding(s): 0 error(s), 6 warning(s). Use --verbose or --conformance-report <file> for the findings.
```

There is one such line for each profile, in the order of `--conformance`. A profile without a finding says
`No findings.`. As in `check`, the counts are warnings and errors only: the information `SBM7307` is not counted, and
the upstream data-quality warnings (`SBM7308`, decision D69) are named apart in the line and count as neither warnings
nor failures. The findings themselves are not printed, with two exceptions: an error finding (`SBM7309`, from
`--upstream-conformance error`) is always printed and exits 1, as it did before, and every other diagnostic of the run
(`SBM1xxx` to `SBM5xxx`) is printed as before. A finding that a waiver accepts (see *Waivers*) is not a finding: it is
counted apart, `Conformance ntia-2021: No findings, 1 waived.` or
`Conformance ntia-2021: 3 finding(s): 0 error(s), 3 warning(s), 1 waived.`, and a run without a waiver prints the text
that it always did.

- `--verbose` prints every finding, `warning SBM7205: ...`, in front of the summary lines, as earlier versions did, and
  one line for each waived finding (`waived SBM7001: Components have no supplier: System libraries; reason: ...`, with
  the reviewer and the last day when the waiver states them).
- `--conformance-report <file>` writes the JSON report below and creates the folder of the file; the path is used as it
  is.
- `--conformance-fail-on none|warning|error` is the opt-in gate. `none` (default) leaves the exit code alone; `warning`
  exits 1 when a profile has a warning or an error finding; `error` only on an error finding. A waived finding is not
  a finding and never counts, while a stale or an expired waiver (`SBM7312`, `SBM7313`) is a warning and does.

**The exit code does not change unless you ask.** A run with findings exits 0, with or without `--verbose`, and an
error finding exits 1, as before. With `--conformance-fail-on warning` or `error` the tool prints
`error SBM7311: Conformance failed: N finding(s) at or above warning.`, exits 1 and still writes the report and the
SBOMs (the report is written before the gate decides, so that a failed build leaves the file that explains it). The
upstream warnings `SBM7308` never count toward the gate. `--conformance none` evaluates nothing, so it rejects
`--conformance-report` and `--conformance-fail-on` (other than `none`) with an error instead of writing an empty report
or a gate that cannot fail.

```bash
sbommark generate --nupkg artifacts/My.Lib.1.0.0.nupkg --assets obj/project.assets.json --output sbom \
  --conformance bsi-tr-03183-2 --conformance-report sbom/conformance.json --conformance-fail-on error
```

The MSBuild extension keeps its per-finding warnings: it passes `--verbose` unless `SbomMarkConformanceVerbose` is
`false`, because `NoWarn` and `WarningsAsErrors` work on the warning of each finding (see *Properties*). The properties
`SbomMarkConformanceReportFile` and `SbomMarkConformanceFailOn` pass the other two options.

#### The Conformance Report

The report is a JSON object with the schema name `sbommark-conformance-report/1`. It has no time stamp, so the same
inputs give the same bytes: UTF-8 without a byte order mark, two-space indentation, LF line ends, a final line feed,
the members in the order of this list and the arrays in the order of the library (profiles in the order of
`--conformance`, findings by code). A change that is not compatible would be the schema `/2`. The members for waivers
(`waived`, `waivedFindings`, `recordedWaivers` and `summary.waived` and `summary.recordedWaivers`) were added to `/1`
before it was released, so `/1` has them everywhere.

- `schema` (string): always `sbommark-conformance-report/1`.
- `tool` (object): `name` (`SbomMark`) and `version` of the tool that wrote the report.
- `subject` (object or null): `name` and `version` (a string or null) of the subject of the SBOM; null when it has none.
- `options` (object): `includeExcluded` (boolean), `upstreamConformance` (`warn`, `error` or `ignore`) and `failOn`
  (`none`, `warning` or `error`) of the run.
- `profiles` (array): one object for each evaluated profile, below.
- `notes` (array): the findings that belong to no single profile, `SBM7307` and `SBM7310` (information).
- `recordedWaivers` (array): the waivers that the SBOM records and that the run did not apply, each with `rule`,
  `component`, `reason`, `reviewedBy` (a string or null) and `until` (`yyyy-MM-dd` or null), shown and never applied.
  `generate` applies every waiver that it records, so the array is empty in its report; it is there so that the shape
  is the same for every run.
- `summary` (object): `errors`, `warnings` and `upstreamWarnings`, the totals over all profiles, `waived`, the total
  number of waived findings, `recordedWaivers`, the number of entries of `recordedWaivers`, and `failed`, whether the
  opt-in gate of `--conformance-fail-on` failed the run.

A profile object has `name`, `result` (`pass` when the profile has no error and no counted warning, else `fail`),
`errors`, `warnings` (without the upstream warnings), `upstreamWarnings`, `findings`, `waived` (the number of waived
findings) and `waivedFindings`. A finding, and a note, has
`code` (`SBM7205`), `severity` (`error`, `warning` or `info`), `message` and `clause` (the clause of the specification
as a string, or null). A waived finding, in `waivedFindings` ordered by code and then by component, has `code`,
`severity` (the severity that the finding would have had), `message` (the title of the rule), `clause`, `component` (the
name of the waived component), `reason`, `reviewedBy` (a string, or null when the waiver names no reviewer) and `until`
(the last day as `yyyy-MM-dd`, or null). A waived finding is not in `findings`, is not counted in `errors` or
`warnings`, and never sets `failed`; the warnings about a stale or an expired waiver (`SBM7312`, `SBM7313`) are ordinary
entries of `findings`. `summary.failed` describes the opt-in gate only: an error finding that fails the run by
default (`SBM7309`) does not set it, because the default gate is `none`.

```json
{
  "schema": "sbommark-conformance-report/1",
  "tool": { "name": "SbomMark", "version": "0.4.0" },
  "subject": { "name": "Contoso.Widgets", "version": "1.2.0" },
  "options": { "includeExcluded": false, "upstreamConformance": "warn", "failOn": "none" },
  "profiles": [
    {
      "name": "bsi-tr-03183-2",
      "result": "fail",
      "errors": 0,
      "warnings": 1,
      "upstreamWarnings": 0,
      "findings": [
        { "code": "SBM7205", "severity": "warning", "message": "2 affected (Contoso.Widgets.Native, Contoso.Widgets.Data)", "clause": "BSI TR-03183-2 v2.1.0, 5.2.2" }
      ],
      "waived": 1,
      "waivedFindings": [
        { "code": "SBM7205", "severity": "warning", "message": "Components have no file name", "clause": "BSI TR-03183-2 v2.1.0, 5.2.2", "component": "Contoso.Widgets.Resources", "reason": "A data folder; it has no file of its own.", "reviewedBy": "build-team", "until": "2027-06-30" }
      ]
    }
  ],
  "notes": [],
  "recordedWaivers": [],
  "summary": { "errors": 0, "warnings": 1, "upstreamWarnings": 0, "waived": 1, "recordedWaivers": 0, "failed": false }
}
```

The JSON Schema (draft-07, `additionalProperties: false` for every object) is the file
`src/DemaConsulting.SbomMark.Tool/Commands/sbommark-conformance-report-1.schema.json` of the repository; the tool embeds
it as the resource `DemaConsulting.SbomMark.Tool.Commands.sbommark-conformance-report-1.schema.json`, and the tests
validate every report that they generate against it. A consumer validates a report with any draft-07 validator, for
example to fail a pipeline on a malformed file before it reads the counts.

## Dependency Report and Notices

The `report` command writes Markdown from an SBOM file, or from the SBOM embedded in a `.nupkg` package. By default
it lists the direct dependencies of the package; the text goes to standard output, or to the file named by
`--output`:

```bash
sbommark report My.Lib.1.0.0.cdx.json --depth 2 --output dependencies.md
sbommark report My.Lib.1.0.0.cdx.json --notices --output notices.md
```

`--depth <n>` sets the heading level of the title and the other headings follow it. Options: `--title <text>`,
`--group none|license|supplier`, `--third-party-only`, `--dependencies direct|all` and `--build-dependencies`, which
lists build-time and development-only components in a separate section. The tables have the columns Name, Version,
License and Supplier; `--purl` adds a Purl column (the purl of every component is in the SBOM itself). `--notices`
writes the third-party notices instead (every redistributed component, without versions); only `--depth`, `--title` and
`--output` apply to it. A package that embeds no SBOM is the error `SBM6001`, and a package that is missing or is not a
zip archive is `SBM3007`. For each license the notices print each distinct license text once, followed by the components
that use it: the license text that the SBOM holds (the text of a `LicenseRef-` license, or the text that a component has
of its own, from `license-text-file`), else the standard text of the five embedded licenses, else a link to the license
list. When components of one license identifier have different texts, the heading names the components
(`### MIT (Alice Lib)`), and a component without a text of its own keeps the standard text. A text that belongs to no
component (it comes from an SPDX document of SbomMark 0.4.0, see *A Repackaged Tool*) is printed once under its
identifier as `### MIT (text not attributed to a component)`, without a list of components. For each license exception
of a `WITH` expression (`Apache-2.0 WITH LLVM-exception`) the notices also print the text of the exception, under its
own heading (`### LLVM-exception`) after the licenses, with its own "Used by" list: the library embeds the text of every
exception on the SPDX License List, so the notices of `report --notices`, `generate --notices-file`,
`generate --embed-notices` and `SbomMarkEmbedNotices` carry them without network access. An exception that is not on the
list makes the license expression invalid (`SBM1104`, and the license is `NOASSERTION`), as an unknown license does.
**Change after 0.3.0**: before, the notices left the exception text out.

With `--group license` or `--group supplier` the report has one table per license or per supplier, under a heading that
names it, and the tables leave out the column of the grouped-by field: no License column when you group by license, and
no Supplier column when you group by supplier. The heading already shows the value, so a column that repeated it in
every row would only widen the table. The Purl column, when you ask for it with `--purl`, stays the last column. The
same holds for `sbommark generate --report-group`, the MSBuild property `SbomMarkReportGrouping` and the report option
`SbomReportOptions.GroupBy`. A report that you do not group keeps the four columns. For example, `sbommark report
My.Lib.1.0.0.cdx.json --dependencies all --group license` writes:

```markdown
## Shipped Components

### MIT

| Name | Version | Supplier |
| --- | --- | --- |
| GraphQL.Client | 6.1.0 | Contoso, Alexander Rose, graphql-dotnet |
| GraphQL.Client.Abstractions | 6.1.0 | Contoso, Alexander Rose, graphql-dotnet |
| System.Reactive | 6.0.0 | .NET Foundation and Contributors |
```

The supplier of a dependency is inferred from the authors of its nuspec (the package metadata). NuGet writes several
authors as one comma-separated text, often without a space (`Contoso,Alexander Rose,graphql-dotnet`), which a table
cannot wrap at the comma. SbomMark splits the authors at the commas, trims each name, drops empty names and joins the
names with a comma and one space (`Contoso, Alexander Rose, graphql-dotnet`), for the supplier and the manufacturer, in
the SBOM and in the report. The text is plain: no zero-width or non-breaking character is added. A single author stays
as it is. A supplier that you give is never changed: a decoration file, the SBOM of a dependency, the MSBuild
properties and `--supplier` keep their text exactly.
**Change in 0.1.3**: the tables of a grouped report no longer repeat the grouped-by value in a column, and the supplier
and manufacturer that are inferred from comma-separated nuspec authors have a space after each comma. A document that
includes a grouped report, and a committed SBOM of a package whose dependencies have several authors, change when they
are generated again; the heading of a report grouped by supplier changes the same way. An ungrouped report, the
notices and a supplier that you set are unchanged. To keep the old text of a supplier, set it in a decoration file.

## Command Diagnostics

The commands print every finding with its severity and code, such as `warning SBM3010: ...`, and exit with code 1
when there is an error. `--msbuild-diagnostics` prints `SbomMark : warning SBM3010: ...`, the MSBuild canonical
format that MSBuild logs as a warning or an error with its code. `report` prints its findings to standard error, so
that standard output holds only the Markdown.

## Response Files

An argument that starts with `@` is replaced by the arguments in the file it names, one argument per line, so long
command lines need no quoting. Empty lines and lines that start with `#` are ignored, a line may name another
response file, and `@@` stands for a literal `@`:

```bash
sbommark @generate.rsp
```

## Display Help

Display usage information:

```bash
sbommark --help
```

The usage information ends with a pointer to the built-in help.

## Built-in Help

The `help` command prints help topics that explain each task with worked examples, for people and
for AI agents that have only the installed tool. List the topics, then print one with its examples:

```bash
sbommark help
sbommark help getting-started
```

Add `--search <words>` to find a topic, `--example <name>` to print one example of a topic, and
`--json` to get any help answer as JSON. `help` is a command, not an option: it must be the first
argument, and `--silent` and `--log` do not apply to it. It exits with code 0 on success, and with
code 2 after printing a hint for an unknown topic or a wrong help argument.

## Self-Validation

Self-validation produces a report demonstrating that SbomMark is functioning
correctly. This is useful in regulated industries where tool validation evidence is required.

### Running Validation

To perform self-validation:

```bash
sbommark --validate
```

To save validation results to a file:

```bash
sbommark --validate --results results.trx
```

The `--result` option is an accepted alias for `--results`. The option works only together with `--validate`; without
it the tool stops with an error and exit code 1.

When a validation test fails, the tool exits with a non-zero exit code, so a CI step that runs the
validation fails with it.

The results file format is determined by the file extension: `.trx` for TRX (MSTest) format,
or `.xml` for JUnit format. The folder of the results file is created when it does not exist.

### Heading Depth

Use `--depth <#>` to control the heading level of the validation output (default: `1`).
This is useful when embedding the validation report into a larger markdown document:

```bash
# Embed validation at heading level 2
sbommark --validate --depth 2
```

### Validation Report

The validation report contains the tool version, machine name, operating system version,
.NET runtime version, timestamp, and test results.

Example validation report:

```text
# DEMA Consulting SbomMark

| Information         | Value                                              |
| :------------------ | :------------------------------------------------- |
| Tool Version        | 1.0.0                                              |
| Machine Name        | BUILD-SERVER                                       |
| OS Version          | Ubuntu 22.04.3 LTS                                 |
| DotNet Runtime      | .NET 10.0.0                                        |
| Time Stamp          | 2024-01-15 10:30:00 UTC                            |

✓ SbomMarkTool_VersionDisplay - Passed
✓ SbomMarkTool_HelpDisplay - Passed
✓ SbomMarkTool_GenerateBothFormats - Passed
✓ SbomMarkTool_GenerateDeterminism - Passed
✓ SbomMarkTool_ReportDependencies - Passed
✓ SbomMarkTool_VerifyPackage - Passed
✓ SbomMarkTool_ExtractSidecars - Passed
✓ SbomMarkTool_GenerateSingleFormats - Passed
✓ SbomMarkTool_VerifyDetectsModifiedFile - Passed
✓ SbomMarkTool_VerifyDetectsRemovedFile - Passed
✓ SbomMarkTool_ExtractRoundTrip - Passed
✓ SbomMarkTool_NoEmbeddedSbom - Passed
✓ SbomMarkTool_CheckFailsOnFinding - Passed
✓ SbomMarkTool_CheckPassesCleanDocument - Passed
✓ SbomMarkTool_CheckRejectsBadInput - Passed
✓ SbomMarkTool_CheckAndReportBothFormats - Passed
✓ SbomMarkTool_UsageErrors - Passed
✓ SbomMarkTool_ValidateCommand - Passed

Total Tests: 18
Passed: 18
Failed: 0
```

### Validation Tests

Each test proves specific functionality works correctly. The generation, report, verify and extract tests build a
small fixture package in a temporary folder, so they need no network access and leave nothing behind:

- **`SbomMarkTool_VersionDisplay`** - `--version` outputs a valid version string.
- **`SbomMarkTool_HelpDisplay`** - `--help` outputs usage and options information.
- **`SbomMarkTool_GenerateBothFormats`** - `generate` writes a CycloneDX and an SPDX SBOM of the fixture package, and
  both load.
- **`SbomMarkTool_GenerateDeterminism`** - two `generate` runs with the same inputs and time stamp write
  byte-identical files.
- **`SbomMarkTool_ReportDependencies`** - `report` names the dependency of the fixture package.
- **`SbomMarkTool_VerifyPackage`** - after `generate --embed`, `verify` passes on the package, and fails after the
  package is changed.
- **`SbomMarkTool_ExtractSidecars`** - `extract` writes the sidecar SBOMs, the CycloneDX file carries the SHA-512
  of the package, and the SPDX file keeps the namespace base of the embedded SBOM.
- **`SbomMarkTool_GenerateSingleFormats`** - `generate --format cyclonedx` and `--format spdx` each write only the
  requested format.
- **`SbomMarkTool_VerifyDetectsModifiedFile`** and **`SbomMarkTool_VerifyDetectsRemovedFile`** - `verify` fails with an
  error code and exit code 1 after a file of the embedded package was replaced, and after one was removed.
- **`SbomMarkTool_ExtractRoundTrip`** - the package verifies against each extracted SBOM file, and the extracted file
  can be reported on.
- **`SbomMarkTool_NoEmbeddedSbom`** - `verify`, `check`, `report` and `extract` on a package without an embedded SBOM
  each fail with `SBM6001` and exit code 1, and `extract` writes no file.
- **`SbomMarkTool_CheckFailsOnFinding`** - `check` against a license policy that denies the license of the package
  exits with 1 and reports `SBM7301`.
- **`SbomMarkTool_CheckPassesCleanDocument`** - `check` against a policy that allows the license exits with 0 and has
  no findings.
- **`SbomMarkTool_CheckRejectsBadInput`** - `check` with a missing SBOM file, an unknown profile and a missing policy
  file exits with 1 and reports `SBM1001`, `SBM7306` and `SBM7305`.
- **`SbomMarkTool_CheckAndReportBothFormats`** - `check` and `report` work on the CycloneDX and the SPDX SBOM alike.
- **`SbomMarkTool_UsageErrors`** - an unknown command, an unknown option, a command without its input, a missing
  option value, an unknown format and `--results` without `--validate` are refused as argument errors, and a refused
  command line leaves no file behind.
- **`SbomMarkTool_ValidateCommand`** - `validate` accepts the generated CycloneDX and SPDX SBOMs (exit code 0), rejects
  a copy with a component of an unknown type with `SBM8001` (exit code 1), and a call without a file and a missing file
  are usage errors that exit with 2, while another command exits with 1. The test is skipped, and reported as skipped
  (`Skipped: 1` in the summary), by a copy of the tool that has no schema engine, such as the tool that the MSBuild
  package bundles.

The failure tests check the exit code and the code of the error that the run logged, so a command that fails for
another reason does not pass.

The coverage boundary is these eighteen tests: the main paths and the failure paths of `generate`, `verify`, `extract`,
`check`, `validate` and `report` for a package, in both formats. They do not exercise folder and installer generation,
the Windows Installer fallback, response files or the help-card catalog; the test suite of the repository covers those
(decision D61), so cite it where you need them. A passing run shows that the installed tool works for the package
workflow and fails where it should. This list changes with the validation suite; the report of your installed version is
the authority.

## Silent Mode

Suppress console output:

```bash
sbommark --silent
```

## Logging

Write output to a log file:

```bash
sbommark --log output.log
```

The folder of the log file is created when it does not exist, for example with
`--log artifacts/logs/tool.log`.

## Error Handling

The exit code is 0 for success and 1 for an error, with one exception: the `validate` command exits with 2 for a usage
error (see *Validating an SBOM*). Unrecognized arguments cause the tool to print an error message to standard error and
exit with a non-zero exit code. For example:

```text
Error: Unsupported argument '--unknown'
```

This behavior enables automated scripts and CI/CD pipelines to detect and surface
misconfiguration failures automatically. Argument errors are found before `--silent` and `--log`
take effect, so they are always printed and never logged. Errors found later, such as a results
file that cannot be written, follow `--silent` and `--log`: they are hidden from the console by
`--silent`, written to the log file by `--log`, and still give exit code 1.

# Command-Line Options

The following command-line options are supported:

| Option | Description |
| ------------------------------------- | ------------------------------------------------------------ |
| `-v`, `--version` | Display version information |
| `-?`, `-h`, `--help` | Display help message; after a command (`sbommark check --help`) the help of that command |
| `--silent` | Suppress console output |
| `--validate` | Run self-validation |
| `--results <file>`, `--result <file>` | Write validation results to file (TRX or JUnit format) |
| `--depth <#>` | Set heading depth for markdown output (default: 1) |
| `--log <file>` | Write output to log file |

The `check` command takes its own options after the command; see *Checking an SBOM*. The `validate` command, which
validates SBOM files against the official schemas, is described in *Validating an SBOM*; it is not the flag
`--validate`, which runs the self-validation. The `verify` and `extract` commands are described in *Verifying and
Extracting*.

# Verifying and Extracting

`sbommark verify <nupkg>` checks that the SBOMs embedded in a package still describe its files, which is the vendor hash
list verification that assessors of off-the-shelf software ask for. It compares every payload file of the package (not
the OPC parts, the signature or `_manifest/**`) with the files that the SBOM lists, by SHA-1, SHA-256 and SHA-512:

```bash
sbommark verify My.Lib.1.0.0.nupkg
sbommark verify My.Lib.1.0.0.nupkg --sbom release/My.Lib.1.0.0.cdx.json
```

Every discrepancy is an error with its code, naming the number of files and up to five of them: `SBM6001` (the package
embeds no SBOM), `SBM6002` (a hash does not match), `SBM6003` (a file that the SBOM does not list), `SBM6004` (a listed
file that the package lacks) and `SBM6005` (the embedded CycloneDX and SPDX SBOMs disagree). The exit code is 0 when
nothing differs and 1 otherwise. With `--sbom` the payload is compared with that SBOM file instead. A signed package
verifies like any other, and the package is never modified.

`sbommark extract <nupkg> --output <folder>` writes the SBOMs that a package embeds as standalone files, named like the
package, with the SHA-512 of the package as the hash of the subject. That is the hash of the deployable component that
an embedded SBOM cannot contain, so extract after signing:

```bash
dotnet nuget sign My.Lib.1.0.0.nupkg --certificate-path cert.pfx
sbommark extract My.Lib.1.0.0.nupkg --output release --format all
```

Each file is a revision of the embedded SBOM: a CycloneDX file keeps its serial number and increments its version, and
an SPDX file gets a new namespace. A requested format that the package does not embed is an error (`SBM6001`).

The new SPDX namespace stays under the namespace base of the embedded SBOM: the embedded namespace without its last
path segment. A package built with `SbomMarkNamespaceBaseUri` (or `generate --namespace-base`) set to
`https://github.com/demaconsulting/FileScope/sbom` embeds a namespace such as
`https://github.com/demaconsulting/FileScope/sbom/DemaConsulting.FileScope-1.2.3-{uuid}`, and its SPDX sidecar gets
`https://github.com/demaconsulting/FileScope/sbom/DemaConsulting.FileScope-1.2.3-{another uuid}`. For an SPDX document
that another tool embedded, the sidecar goes under the parent of its namespace. When the embedded namespace has no
valid `http` or `https` base (no path, another scheme, a query or a fragment), the default base
`https://spdx.org/spdxdocs` applies. Extracting the same package always gives the same bytes.

**Change in 0.2.0**: Before 0.2.0, `extract` wrote the SPDX file under the default base `https://spdx.org/spdxdocs`
whatever the base of the embedded SBOM, so the SPDX file of a package built with a namespace base now has other bytes.

`--namespace-base <uri>` sets the base of the SPDX file instead, for example the address of the release assets. It has
the name and the rule of `generate --namespace-base`: an absolute `http` or `https` URI without a query or a fragment
(`SBM3011` otherwise, before the package is read, so no file is written). An empty value keeps the base of the embedded
SBOM, and the option does not change the CycloneDX file:

```bash
sbommark extract My.Lib.1.0.0.nupkg --output release --namespace-base https://example.com/releases/1.0.0
```

# SBOMs of a Folder

`sbommark generate --folder <dir>` describes a folder of files, such as the output of `dotnet publish`, instead of a
package. The subject needs a name and a version, and the components come from the `*.deps.json` files in the folder:

```bash
dotnet publish -c Release -o publish
sbommark generate --folder publish --subject-name MyApp --subject-version 1.2.3 --supplier "My Company" --output sbom
```

Every file is hashed. The packages and runtime packs of the deps files become NuGet components with their package hash
and dependencies, the referenced projects become first-party components, and each file is contained by the component
that contributes it. A binary that no component accounts for is reported (`SBM3016`). A deps file records no license or
supplier, so give the supplier with `--supplier`, the license, package URL and home page of the subject with the options
below, and the rest with `--decoration`. Links in the folder are not followed. The files are named
`MyApp.1.2.3.cdx.json` and `MyApp.1.2.3.spdx.json`.

## The Subject of a Folder or an Installer

A product that ships as a folder or a zip has no nuspec, so its subject has no license (`SBM3010`, and `SBM7207` and
`SBM7214` when conformance is checked), a `pkg:generic` package URL and no home page. Three options of `generate`
describe it, for `--folder` and for `--msi`, without a decoration file:

```bash
sbommark generate --folder publish --subject-name DotnetToolWrapper --subject-version 1.0.0 \
  --supplier "DEMA Consulting" --subject-license MIT \
  --subject-purl pkg:github/demaconsulting/dotnettoolwrapper@1.0.0 \
  --subject-url https://github.com/demaconsulting/DotnetToolWrapper \
  --assets "obj/project.assets.json;tfm=net8.0,net10.0" --output sbom
```

- `--subject-license <SPDX expression>` is the declared and the concluded license of the subject (first-party, as the
  license of a package), and `SBM3010` is not reported.
- `--subject-purl <purl>` replaces `pkg:generic/<name>@<version>` as the package URL, and so as the identity, of the
  subject. Other packages that merge this SBOM then find the subject under the address that you publish it at.
- `--subject-url <url>` is the home page of the subject. It is also the URL of the manufacturer and of the SBOM author
  unless `--manufacturer-url` and `--author-url` give them.
- **A decoration wins.** A decoration override that states the license of the subject (state both `license` and
  `concluded-license`) replaces `--subject-license`, with no message, so a script can pass a default license that the
  decoration of a product refines. The package URL and the home page have no decoration key.
- A value that is not valid is the error `SBM3051` and nothing is generated: the license must be an SPDX license
  expression, the package URL a purl and the home page an absolute `http` or `https` URL.
- A package takes all three from its nuspec, so the options are an argument error with `--nupkg`. When none is given the
  SBOM is exactly what it was before the options existed.

The result passes `sbommark check --profile ntia-2021` with no finding and no decoration file when the folder has a
supplier and its dependencies are known (here from the restore graph).

The packages of a native build come from its `packages.config` instead: `--packages-config packages.config` lists them,
`--packages-dir` names the folder that holds them, and a static library of the folder is an ordinary file (see
*SBOMs of a Firmware Application*). A `--detector` that cannot apply to a folder
(`nuspec` reads a package, and `project-assets` needs `--assets`) is ignored with the warning `SBM3028`; a plugin
detector of the library API runs for a folder like for a package.

## The Restore Graph of a Folder or an Installer

A deps file records no license, supplier or scope, and a single-file publish or the output of a native project has none
at all. The `project.assets.json` of the project that the folder was built from does: `--assets <file>` adds its restore
graph, for a folder and for an installer (`--msi`), exactly as for a package:

```bash
dotnet publish -c Release -o publish
sbommark generate --folder publish --subject-name MyApp --subject-version 1.2.3 --supplier "My Company" \
  --assets obj/project.assets.json --output sbom
```

The packages of the graph replace the packages of the deps file that have the same package URL, so a component is listed
once, with the licenses, authors and hashes of its package in the local package folders (`--package-folder`,
`--trust-assets-package-folders` and `--published-project` work as they do for a package). The same classification
applies: a package that the application ships is a runtime dependency, one that the project only builds with is a
build-time or development dependency (`SBM3013` when `--build-dependencies exclude` leaves it out), and every component
says in `sbommark:detector` that the restore graph found it.

- **The target framework** is optional here. A file with one target needs no `tfm=`; a publish for a runtime identifier
  has the targets `net10.0` and `net10.0/win-x64`, and `;rid=win-x64` (or `--runtime win-x64`) chooses the second.
  Several targets without a choice are the error `SBM3002`: name one, for example
  `"obj/project.assets.json;tfm=net10.0"` or `--framework net10.0`. The assets file is restore output of one project, so
  a stale file gives a wrong graph; restore before you publish.
- **Several frameworks.** A project that targets several frameworks (a wrapper that is released as one zip for each) has
  one target for each in its one `project.assets.json`. Name the frameworks in one value,
  `--assets "obj/project.assets.json;tfm=net8.0,net10.0"` (or
  `--assets obj/project.assets.json --framework net8.0,net10.0`), or repeat `--assets` with one framework each; the SBOM
  lists the packages of all the named targets, once each. Name one framework to describe one zip.
- **Without a deps file** the graph is the only statement of what ships, so a package that the project references
  directly and does not mark as a development dependency is a runtime dependency, and so are its dependencies.
- **Native projects** that restore with `PackageReference` have the target `native,Version=v0.0` (the tool treats
  `native`, `native0.0` and that name as one); the linkage of their packages is inferred from their content as for
  `packages.config` (see *SBOMs of a Firmware Application*).

### Single-File Publish

`dotnet publish -p:PublishSingleFile=true` leaves only the executable and its symbols in the folder: the deps file is
inside the bundle, where SbomMark does not read it, so the SBOM of the folder has no dependencies. When the tool finds
such an executable (the host that carries the bundle marker) and no `--assets` is named, it says so with the information
`SBM3043`, and the remedy is the assets file of the project (`--assets obj/project.assets.json`), which also adds the
licenses. A host that was never bundled (a plain `apphost` next to its deps file) and libraries give no message.

# SBOMs of a Hand-Packed Package

A native library, a firmware application or any other package that is packed with `nuget pack` from a handwritten
nuspec has no restore, so it has no `project.assets.json`. Its dependencies are declared in its nuspec, and
SbomMark describes it from that, with the SBOMs that the packages it depends on carry. Run the command after
`nuget pack` and before signing, and leave `--assets` out:

```bash
nuget pack pack/My.Platform.windows/My.Platform.windows.nuspec -Version $VERSION
sbommark generate --nupkg pack/My.Platform.windows/My.Platform.windows.$VERSION.nupkg \
  --embed --embed-notices --supplier "My Company" --output artifacts
dotnet nuget sign pack/My.Platform.windows/My.Platform.windows.$VERSION.nupkg --certificate-path cert.pfx
```

The `nuspec` detector (see *Detectors* below) reads the dependencies of the produced nuspec, in every dependency group,
for example the `native0.0` group of a native package. A version range such as `[2.0.0-beta.9, )` is resolved to the
lowest version of that package that the trusted package folders hold (`~/.nuget/packages`, `NUGET_PACKAGES` and the
folders that `--package-folder` names), as NuGet does, so the package folder, its license and its own SBOM can be found;
a dependency that no folder holds is the warning `SBM3003`, and the SBOM lists it with its version range instead of a
version. The static libraries of the package (`.lib` and `.a` files, recognized by their `!<arch>` signature) are files
of the package under its `lib/` folder like any other payload file, and raise no warning there.

A nuspec lists what its author declared, not what the package holds: vendored headers or sources are common, and an
empty dependency group proves nothing. So the dependencies of the package and of the packages found this way have
unknown completeness (stated by no SPDX relationship and by an `unknown` CycloneDX composition), and the information
`SBM3035` says so, next to `SBM3034`, which
says that the restore graph was skipped because no assets file was given. A decoration states what you know:

```yaml
schema: sbommark-decoration/1
overrides:
  - match: { name: My.Platform.headers }
    dependencies-complete: true
```

The tools that built the package (the compiler, NuGet, MSBuild) are not dependencies and no evidence names them: declare
them in the decoration with `relationships` of the scope `build` (see *Decoration* below). The build tools of a
dependency are not merged from its SBOM, because they do not flow to a consumer of your package.

# SBOMs of a Firmware Application

A firmware application is often shipped as a content-only package: flash images and scripts, and a nuspec without
dependencies. Its libraries are linked into the images at build time, and the project that built it lists them in a
`packages.config` (an IAR or Make project runs `nuget install -o packages -x` in a pre-build step, a Visual Studio
project restores them). Name that file with `--packages-config`; it works with a package, a folder and an installer:

```bash
nuget pack pack/My.Firmware/My.Firmware.nuspec -Version $VERSION
sbommark generate --nupkg pack/My.Firmware/My.Firmware.$VERSION.nupkg --kind firmware \
  --packages-config firmware/packages.config --supplier "My Company" --embed --output artifacts
```

The same evidence describes the output folder of the build, or the payload of an installer, instead of the package:

```bash
sbommark generate --folder firmware/Release/Exe --subject-name My.Firmware --subject-version $VERSION \
  --kind firmware --packages-config firmware/packages.config --supplier "My Company" --output artifacts
sbommark generate --msi bin/Release/My.Tool.msi --subject-name My.Tool --subject-version $VERSION \
  --packages-config src/Native/packages.config --packages-dir src/packages --supplier "My Company" --output bin/Release
```

**The packages.** The `packages-config` detector (see *Detectors* below) is on exactly when a file is named; a file is
never discovered. Every listed entry is a direct dependency, because the real files have no `userInstalled` attribute
and list the headers packages that the libraries also depend on; when some entry has `userInstalled="true"`, only those
are direct. The folder of a package is `packages/{id}.{version}` (a `packages.config` restore) or `packages/{id}`
(`nuget install -x`, accepted only when its nuspec has the listed version, else `SBM3037`), found without regard to
case. The packages folder is the one that `--packages-dir` names, else the first that exists of: the `repositoryPath` of
the nearest `nuget.config`, the `packages` folder of the solution above the file, the `packages` folder beside the file
and the one beside its folder (`SBM3040` says which was used). A folder that was not named is trusted only inside the
repository of the file (the nearest folder with a `.git` entry, else with a solution); a `nuget.config` that points
outside is refused with `SBM3021`.

**The edges.** The dependencies of each package are read from its nuspec in the packages folder, in the group of the
framework of its entry (`native`, `native0.0` and `native,Version=v0.0` are one name), else the dependencies outside any
group, else all groups together (`SBM3038`, and the package has unknown completeness). The walk goes into the packages
folder, also for a package that was installed as a dependency and is not listed. A dependency that is not installed is
the warning `SBM3003`; the SBOM lists it without a version, with its range, and with unknown completeness. A listed
package whose folder is missing is also `SBM3003`: it stays a component with its listed version and unknown
completeness. The SBOMs
that the packages carry (a restore extracts `_manifest/` with every other file) are merged beneath them as for any
dependency, so a platform package brings its vendored code. A package that its entry or its nuspec marks as a
development dependency is development, not shipped, unless a file of the output proves that it ships.

**Linkage.** A native package is mostly linked into the binary at build time, so a payload match is rare, and SbomMark
infers how a package that ships is used from what it holds, and says so:

| The package holds | Linkage | Basis |
| ------------------- | --------- | ------- |
| A shared library below a native folder that equals a file of the output | `dynamic` | `payload` |
| `.lib` or `.a` files below `lib/native` | `static` | `package-content` |
| Headers and nothing compiled | `embedded-source` | `package-content` |

The linkage is the component property `sbommark:linkage` with the basis in `sbommark:linkageBasis`; SPDX writes
`STATIC_LINK` and `DYNAMIC_LINK` instead of `DEPENDS_ON` on the edges to such a component, and CycloneDX writes
`dependsOn` and the property. The information `SBM3039` counts the packages whose linkage was inferred. An inference can
be wrong (a static library that the project does not link), which is why the basis is recorded; linker maps will be
stronger evidence later. A managed assembly that is copied to the output gets no linkage.

**Completeness.** The dependencies of the subject are complete when the list was read and every package of it could be
read; a missing folder (`SBM3003`, `SBM3036`), another version (`SBM3037`) or a dependency that is not installed makes
them unknown. A file that is missing or malformed is `SBM3036`, and the run goes on with the others. As for a
hand-packed package, the build tools (IAR, NuGet, MSBuild) are declared in a decoration.

# Vendored Code, Toolchains and Variables

Two kinds of facts cannot be read from a build: the code that a library vendors (an RTOS, a TCP/IP stack, a vendor SDK
that sits in the repository), and the tools that built it (a compiler, NuGet, a packager). SbomMark takes both from
files that you declare once, instead of typed per release: the SBOM that sits next to the vendored code, shared
decoration files for the toolchain, and the versions of the tools from a capture. Nothing is fetched and no tool is run:
a file is read only because you named it.

## Vendored Code

Vendored code usually has an SBOM of its own, next to it (`thirdparty/vendor-sdk/manifest.spdx.json`): the bundle
`VendorSdk 1.17.1` that contains an RTOS and a TCP/IP stack, each with its license. Name it with `--input-sbom`, and the
bundle becomes a component that your package contains, with its tree:

```bash
sbommark generate --nupkg pack/Contoso.Platform.arm/Contoso.Platform.arm.$VERSION.nupkg \
  --embed --embed-notices --supplier "Contoso Ltd." \
  --input-sbom "thirdparty/vendor-sdk/manifest.spdx.json;role=contained"
```

```text
Contoso.Platform.arm 2.0.0   library
├─ CONTAINS  files: lib/native/lib/Release/*.a, *.icf, LICENSE.md
└─ CONTAINS  VendorSdk 1.17.1  BSD-3-Clause                            {input-sbom}
    ├─ CONTAINS  Vendored RTOS 11.2.0  MIT
    └─ CONTAINS  Vendored TCP-IP Stack 2.2.1  BSD-3-Clause
```

The files stay under the package, because a static library holds the code of both and no file can be attributed to the
bundle. `--embed-notices` writes the notices of the bundle and its parts from the SBOM, so the hand-written `NOTICES.md`
can go. The role `contained` is the default; the merge follows the rules of the SBOMs that dependency packages carry
(see *Embedded SBOMs of Dependencies* below): components unify by package URL, what the build knows wins and a different
value is reported (`SBM3027`), declared licenses come in and concluded licenses do not (the exception is the root of an
embedded SBOM of a published package, see *Licenses of Sibling Projects*), build-only parts (a flasher that
is a build tool of the bundle) are left out and counted, and each merged component records the detector `input-sbom` and
the file in `sbommark:sourceSbom` (the file name, the format, the file name again as the path and the identity of the
document, without a time). An input SBOM carries no completeness statement and no supplier source onto its root. One
information (`SBM3042`) names what was merged.

The role defines what the root of the document is, so SbomMark cannot check that the file matches your package; a wrong
role gives a wrong edge, and the messages name the file and the root.

| Role | The root is... | Result |
| ------------------------ | ----------------------------------------- | --------------------------------------------- |
| `contained` (default) | a part of the subject, such as vendored code | the subject contains the root, with its tree |
| `subject` | the subject itself, from another generator | its tree is added under the subject |
| `depends-on` | a runtime dependency | a dependency of the subject, scope runtime |
| `static-link`, `dynamic-link` | a library that the subject links | as `depends-on`, with the linkage `declared` |
| `build-tool` | a tool of the build | a dependency with the scope build |

`;scope=runtime|development|build` applies to a dependency role (`depends-on` takes any scope, `build-tool` takes
`build` or `development`, the link roles take `runtime`); `contained` and `subject` take no scope. The dependency edges
inside a build tool take its scope, so its parts do not look like shipped code. In the MSBuild extension the same is an
item, relative to the project folder:

```xml
<ItemGroup>
  <SbomMarkInputSbom Include="thirdparty/vendor-sdk/manifest.spdx.json" Role="contained" />
</ItemGroup>
```

A file that is named but cannot be used (missing, larger than 16 MiB, not a CycloneDX or SPDX document, without exactly
one root, a root that is the subject under another role, or an invalid role) is the error `SBM3041`, and nothing is
written: a release must not silently lack the code that you declared. `--input-sbom` works with `--nupkg`, `--folder`
and `--msi`. In the library, it is `SbomGenerationOptions.InputSboms` (a list of `SbomInputSbom` with a path, a role and
a scope).

## A Repackaged Tool

A tool that repackages another one (a NuGet package of a third-party executable, for example) can use the SBOM that the
upstream or another generator wrote for that very artifact. Its root is the package, so the role is `subject`: the
components and edges of the document are added under your subject, and its identity, license and hashes stay yours:

```bash
sbommark generate --nupkg pack/Contoso.RepackagedTool.$VERSION.nupkg --embed \
  --input-sbom "upstream/tool.spdx.json;role=subject" --decoration repackaged-tool.yaml
```

**Packing only a nuspec.** A project that only points at a nuspec has no source file, yet the SDK restores
`NETStandard.Library` and `Microsoft.NETCore.Platforms` for it, which are not part of what the package ships.
SbomMark leaves them out of the SBOM when the project sets `NuspecFile` and has no source file, with no workaround
property (the old `DisableImplicitFrameworkReferences` with `GenerateAssemblyInfo=false` compiles an empty assembly and
warns with CS2008 and CS8021):

```xml
<PropertyGroup>
  <TargetFramework>netstandard2.0</TargetFramework>
  <NuspecFile>Contoso.RepackagedTool.nuspec</NuspecFile>
</PropertyGroup>
```

The source files are the `Compile` items of the project except what the build generated below the intermediate folders;
a multi-targeting project is asked for each target framework. Only what does not ship is left out, the packages that
you reference yourself (the SbomMark package, for example) stay, and the SBOM of a project with source files does not
change. Set `SbomMarkExcludeImplicitPackages` to `true` or `false` to decide for yourself, and name other packages with
`SbomMarkExcludePackage` items (`--exclude-package` on the command line).

**A .NET tool packed from a nuspec.** A nuspec that declares the package type `DotnetTool` makes the subject of the
SBOM an application (CycloneDX type `application`, SPDX `primaryPackagePurpose` `APPLICATION`), with no property in
the project. Set `SbomMarkSubjectKind` (or pass `--kind`) to name another kind; a kind that you name always wins:

```xml
<package>
  <metadata>
    <id>Contoso.RepackagedTool</id>
    <packageTypes>
      <packageType name="DotnetTool" />
    </packageTypes>
  </metadata>
</package>
```

**A bundled native component.** The native program that the package carries is declared in a decoration. Its hashes
come from the upstream download that you already have in the build, so CI does not hash the archive and pass the
digests in: `sha512-file` gives the component the SHA-256 and the SHA-512 of the file, read when the SBOM is generated.
The file may lie outside the package, it is only read and never embedded, `${name}` variables work in the path, and a
relative path is relative to the decoration file. A missing file is the error `SBM4011`, which fails the pack.

The license text and the copyright come from the files that the upstream download ships, which you put in the package:
`license-text-file` and `copyright-file` name files of the package (literal paths with `/`, no wildcard and no `..`),
and `copyright-pattern` (a regular expression) or `copyright-line` (a line number from 1) selects the line of the
copyright file; with neither, the whole file is the copyright. SbomMark reads the files from the package after it has
read it, and only uses a file whose SHA-256 is the one that the SBOM records for it, so the notices carry the text that
the package really ships and the copyright cannot drift from the shipped file. A file that starts with `{\rtf` is
stripped to its text (the Windows download of Pandoc ships `COPYING.rtf`); any other file is UTF-8 text of at most 4
MiB. The license text belongs to the component that names the file, and to that component only: it is the text of the
one `LicenseRef-` license or the one SPDX identifier (`GPL-2.0-or-later` here) that `license` and `concluded-license`
name. The identifier stays as you wrote it (a policy or an allow-list still sees `MIT`), and other components with the
same identifier keep the standard text of the license. In CycloneDX only the `license.text` of that component carries
the text. SPDX 2.3 has no field for it, so each distinct text is an extracted-licensing entry named
`LicenseRef-sbommark-text-<identifier>-<12 hex digits>` (the first 12 hexadecimal digits of the SHA-256 of the text),
and the package of the component names it in the comment line `sbommark:licenseText=<entry>`; components with an
identical text share the entry. The text goes with the license: an `overrides` entry that replaces the license of the
component (for example by `Apache-2.0`) ends it, so no output carries the text of the old license, and a component whose
license is an expression (`MIT OR Apache-2.0`) carries no text. The notices that `report --notices` and
`--embed-notices` write print each text once with its components instead of the link to the license list. **Change after
0.4.0**: 0.4.0 gave the text to every component with that identifier, the subject included (one
`LicenseRef-sbommark-text-<identifier>` entry in SPDX), so the MIT text of one author, with that author's copyright
line, was stated for unrelated components. An SPDX document of 0.4.0 that you load keeps that entry, but it does not say
which component the text belongs to, so no component is given it: SPDX saves it again unchanged, the notices print it
once as not attributed to a component, and a save as CycloneDX reports it (`SBM2006`,
`license texts without a component`). A CycloneDX document of 0.4.0 has the text on every component it was copied to,
and each keeps its own. Generate the SBOM again to get the text on the right component. A file that the package does not
hold, that differs from its hash, is empty or is not text, a pattern that matches no line and a line that does not exist
are the error `SBM4012`:

```yaml
# native.decoration.yaml
schema: sbommark-decoration/1
variables:
  native-version: "3.9"
components:
  - id: native-core
    name: Native Core
    version: ${native-version}
    kind: application
    supplier: { organization: Sample Upstream, url: "https://example.org/upstream" }
    license: GPL-2.0-or-later
    concluded-license: GPL-2.0-or-later
    license-text-file: docs/COPYING.rtf
    copyright-file: docs/COPYRIGHT.txt
    copyright-pattern: "^Copyright"
    purl: pkg:generic/native-core@${native-version}
    hashes:
      sha512-file: ../downloads/native-core-${native-version}-windows-x86_64.zip
    dependencies-complete: true
    files: [ "tools/win-x64/**", "docs/**" ]
relationships:
  - { from: subject, type: contains, to: native-core }
```

```xml
<PropertyGroup>
  <SbomMarkDecorationFile>native.decoration.yaml</SbomMarkDecorationFile>
  <SbomMarkDecorationVariables>native-version=$(NativeVersion)</SbomMarkDecorationVariables>
</PropertyGroup>
```

```xml
<files>
  <file src="payload/docs/COPYING.rtf" target="docs" />
  <file src="payload/docs/COPYRIGHT.txt" target="docs" />
  <file src="payload/win-x64/native-core.exe" target="tools/win-x64" />
</files>
```

The `files` list accounts for the native binaries, so they are not reported as unattributed (`SBM3016`). The property
entry `native-version=` is skipped while `NativeVersion` is not set, and the default `3.9` of the file applies; give the
property on the command line (`-p:NativeVersion=3.10`) for a release. Two components that give one `LicenseRef-` license
different texts are the error `SBM4006`, because one reference names one text; two components that give one SPDX
identifier (`MIT`) different texts each keep their own. The keys are read while an SBOM is generated;
`SbomDocument.Apply` of the library has no package, so a component that uses them is `SBM4012` there.

## Declaring the Toolchain Once

A compiler or a packager is not a dependency that any file lists, and the build tools of a dependency do not flow to
your package, so every product declares its own. The facts of a tool (name, supplier, license, package URL) are static
and belong in a decoration file that every product of a line shares, with `${name}` where the version goes. These
samples are a start; check the facts against your own contracts. A generic compiler, and NuGet:

```yaml
# build-tools/arm-compiler.yaml
schema: sbommark-decoration/1
components:
  - id: arm-compiler
    name: Example ARM Compiler
    version: ${arm}
    kind: application
    supplier: { organization: Example Tools AB }
    license: LicenseRef-example-eula
    license-text: The Example ARM Compiler is licensed under the Example Tools end user license agreement.
  - id: nuget
    name: NuGet
    version: ${nuget}
    kind: application
    supplier: { organization: Microsoft Corporation, url: "https://www.nuget.org" }
    license: Apache-2.0
    purl: pkg:nuget/NuGet.CommandLine@${nuget}
relationships:
  - { from: subject, type: depends-on, to: arm-compiler, scope: build }
  - { from: subject, type: depends-on, to: nuget, scope: build }
```

The MSVC toolset of a Visual Studio build, and the WiX SDK of an installer, in files of their own:

```yaml
# build-tools/msvc.yaml
schema: sbommark-decoration/1
components:
  - id: msvc
    name: Microsoft Visual C++ Toolset
    version: ${msvc}
    kind: application
    supplier: { organization: Microsoft Corporation }
    license: LicenseRef-visual-studio-license
    license-text: The toolset is licensed under the license terms of the Visual Studio edition that built the package.
relationships:
  - { from: subject, type: depends-on, to: msvc, scope: build }
```

```yaml
# build-tools/wix.yaml
schema: sbommark-decoration/1
components:
  - id: wix
    name: WiX Toolset SDK
    version: ${wix}
    kind: application
    supplier: { organization: .NET Foundation }
    license: MS-RL
    purl: pkg:nuget/WixToolset.Sdk@${wix}
relationships:
  - { from: subject, type: depends-on, to: wix, scope: build }
```

**The versions are never typed.** `versionmark --capture` records the version of each tool that `.versionmark.yaml`
names, and `--variable-file` reads that capture, so `${arm}`, `${nuget}` and the others are the versions of the build
that produced the package (the names of the variables are those of the tools in `.versionmark.yaml`):

```yaml
# .versionmark.yaml
tools:
  arm:
    command: example-armcc --version
    regex: (?i)Example ARM Compiler\s+(?<version>\d+\.\d+\.\d+(?:\.\d+)?)
  nuget:
    command: nuget help
    regex: (?i)NuGet Version:\s+(?<version>\d+\.\d+\.\d+(?:\.\d+)?)
```

```bash
versionmark --capture --job-id build --output versions.json    # {"JobId": "build", "Versions": {"arm": "9.60.2", "nuget": "7.3.1"}}
sbommark generate --nupkg pack/Contoso.Platform.arm/Contoso.Platform.arm.$VERSION.nupkg --embed --embed-notices \
  --input-sbom "thirdparty/vendor-sdk/manifest.spdx.json;role=contained" \
  --decoration build-tools/arm-compiler.yaml --decoration product.yaml --variable-file versions.json
```

`--decoration` repeats and the files apply in order: a component `id` that two files declare is `SBM4006`, an override
in a later file sees what an earlier file added, and a relationship refers to a component of another file by `purl:`
(the full package URL, with the qualifiers and the subpath; see *Decoration*).
`--variable-file` reads a flat JSON object of names to strings (`{"arm": "9.60.2"}`) or a VersionMark capture (the
members of its `Versions` object); a name has letters, digits, `.`, `_` and `-`. Several files merge, a later one
winning, and `--variable name=value` wins over every file (`--variable name=` passes the empty string). A UTF-8 byte
order mark at the start of a file is skipped, so the capture of VersionMark 2.1.1, which starts with one, works as it
is. A file that is not valid is `SBM4010`, and a variable that a
decoration uses and nothing defines is `SBM4004`. In the MSBuild extension `SbomMarkDecorationFile` and
`SbomMarkVariableFile` take a list separated by semicolons. An entry of the `SbomMarkDecorationVariables` property with
an empty value is skipped, so a build can pass `channel=$(Channel)` and the default of the decoration file applies while
the property is unset; an `SbomMarkDecorationVariable` item with an empty `Value` passes the empty value. SbomMark
never runs a compiler to find its version.

## Embedded and Derived Data

A library can compile data files into its assembly as embedded resources (a lexicon, a model, a table of weights), and
such data often derives from third-party data sources with attribution licenses. The files have no file of their own in
the package, so a decoration models them as components with the kind `data` that the package contains, and the
upstream sources as components that they derive from. These are neutral names:

```yaml
# sbom-decoration.yaml
schema: sbommark-decoration/1
components:
  - id: lexicon
    name: Contoso.Lexicon.Data
    version: "1.0.0"
    kind: data
    purl: pkg:generic/contoso.lexicon.data@1.0.0
    manufacturer: { organization: Contoso, url: "https://www.contoso.example" }
    license: MIT
    concluded-license: MIT
    dependencies-complete: true
  - id: wordlist
    name: Contoso.Wordlist
    version: "2024"
    kind: data
    purl: pkg:generic/contoso.wordlist@2024
    manufacturer: { organization: Contoso Research, url: "https://research.contoso.example" }
    license: CC-BY-4.0
    concluded-license: CC-BY-4.0
    dependencies-complete: true
relationships:
  - { from: subject, type: contains, to: lexicon, comment: Compiled into the assembly as the embedded resource lexicon.bin }
  - { from: lexicon, type: derived-from, to: wordlist, comment: Adapted and compiled into the binary lexicon format }
```

**The kind `data`** is the CycloneDX component type `data`. SPDX 2.3 has no data purpose (`FILE` is one file that can be
distributed on its own and `ARCHIVE` a bundle of files, and an embedded resource is neither), so SPDX gets the purpose
`OTHER` with the line `sbommark:kind=data` in the package comment. SbomMark reads that line back, so a document that
goes through SPDX and back is still `data`. The loss of the purpose is inherent in the format and the kind is kept, so
it is the information `SBM2019` and not a warning, and the pack passes under `TreatWarningsAsErrors`. The other kinds
that SPDX cannot represent (`device-driver`, `platform` and so on) stay the warning `SBM2018`.

**Relationships.** `type` is one of:

- `contains`: `from` physically includes `to` (a resource, a bundled library). SPDX `CONTAINS`; CycloneDX `dependsOn`
  and `sbommark:containedBy`.
- `depends-on`: `from` needs `to`, with a `scope` of `runtime`, `development` or `build`. SPDX `DEPENDS_ON` and the
  types of the scopes; CycloneDX `dependsOn`, and `scope: excluded` for build or development. SPDX writes
  `BUILD_TOOL_OF` and `DEV_DEPENDENCY_OF` only toward a component that ships; what a build tool or a development
  dependency itself needs is `DEPENDS_ON` from it, and a dependency that only such components reach carries the comment
  line `sbommark:dependencyScope=build` (or `development`), so that its scope survives SPDX (decision D70). A component
  whose dependencies are complete and that needs nothing at run time states `DEPENDS_ON NONE` in SPDX even when build
  tools or development dependencies relate to it, as CycloneDX lists it in a `complete` composition.
- `derived-from`: `from` was adapted or compiled from `to`. SPDX `DESCENDANT_OF`, from the derived component to its
  origin; CycloneDX `dependsOn` and `sbommark:derivedFrom`.

`contains` says that the bytes are in the file, which is not true of data that was adapted into a different form, so
use `derived-from` for the upstream source of derived data. SPDX 2.3 has no `DERIVED_FROM` (that is SPDX 3);
`DESCENDANT_OF` is its lineage type for a derivative work, where `GENERATED_FROM` describes the output of a generator
and `VARIANT_OF` leaves the order open. CycloneDX has `pedigree.ancestors`, whose members are components and not
references, so an origin that is also a top-level component cannot be named there; SbomMark writes a dependency entry
(so that CycloneDX tools see the origin) and the `sbommark:derivedFrom` property, which the reader turns back into the
relationship. A derived-from source **ships**: it is on a runtime path like a contained component, so the conformance
rules and the license policy evaluate its license, and the report lists it as redistributed, because the attribution of
the source applies to the derived data.

**Relationship comments.** `comment` is free text on every relationship type. SPDX writes it as the `comment` of the
relationship. A CycloneDX dependency has no comment field, so the comments of the relationships that start at a
component are kept in its property `sbommark:relationshipComments` (a JSON array of `kind`, `to` and `comment`), and
the reader applies them to the relationships again. Nothing is dropped, so a comment no longer fails the pack
with `SBM2002`, which is not returned any more.

**BSI rules for content without a file.** BSI TR-03183-2 asks for the file name (`SBM7205`), the SHA-512 of the
deployable component (`SBM7208`) and the executable, archive and structured properties (`SBM7209`) of a component, but
clause 3.2.1 says that information that is not available because of the way a component is assembled has to be omitted
even if it is a required field, and names the hash and the file name. An embedded resource has no file, and neither
has the data that it was adapted from. SbomMark therefore does not examine **assembled content** with these three rules:
a component that has no file name, no hash and no contained file of its own, and that a `contains` or `derived-from`
relationship reaches from a component that has a file (the package, or a library with its payload) or from such
content. The evidence is positive and structural, like the scope of delivery: a component that only a `depends-on`
reaches, or whose container has no file, is evaluated in full, and the result is the same for a document that was saved
and loaded again. The other rules still apply, because the data exists for such content: the creator (`SBM7203`, so give
the component a `manufacturer` with an address, which is the entity that created the data), the completeness of its
dependencies (`SBM7206`, `dependencies-complete: true` when it has none), the distribution and original licenses
(`SBM7207`, `SBM7214`) and the identifiers (`SBM7215`, a `purl`).

**The strict path.** A component that states a `filename` or `hashes` in the decoration claims a file of its own, so it
is evaluated by every rule: give a `filename`, a SHA-512 (and a `download` address for `SBM7213`) when the data really
is a file that is delivered. Without these, the exemption applies. An audit that wants every listed component examined,
build-only ones included, uses `--include-excluded` (see *Scope of Delivery*), which does not change this exemption.

## Declared Linkage

The decoration key `linkage` (`static`, `dynamic`, `embedded-source` or `none`) on a component or an override states how
a component is linked into the subject, with the basis `declared`, and it wins over what SbomMark inferred from the
content of a package (see *SBOMs of a Firmware Application*). `none` removes a linkage
that was inferred, for a static library that the project does not link:

```yaml
overrides:
  - match: { name: Contoso.Unused.Native }
    linkage: none
  - match: { name: Contoso.Radio.Driver }
    linkage: dynamic
```

# SBOMs of an Installer

`sbommark generate --msi <file>` describes a Windows Installer package. The tool makes the administrative image of the
installer with `msiexec /a`, which extracts the files into a temporary folder: no user interface, nothing is
installed or registered, no elevation is needed. It is not a sandbox: an MSI can carry custom actions in its
administrative sequence, which run with your rights, so give the tool only an installer that you built or trust. The
files of the image are the bytes that the installer installs, so the hashes of the SBOM are those:

```bash
sbommark generate --msi bin/Release/MyApp.msi --subject-name MyApp --subject-version 1.2.3 \
  --supplier "My Company" --output bin/Release
```

The components come from the `*.deps.json` files that the installer installs, the runtime packs of a self-contained
application among them; the packages of a native part come from `--packages-config` (see
*SBOMs of a Firmware Application*), and `--assets` adds the restore graph of the
project that the installer packages (see
*The Restore Graph of a Folder or an Installer*). The files are named
after the installer, `MyApp.cdx.json` and `MyApp.spdx.json`, and their paths are those of the administrative image
(`PFiles64/MyApp/...`). Only Windows can make the image. Elsewhere, or when `msiexec` fails, `--fallback-folder <dir>`
names the payload that the installer was built from and the tool describes that folder; the SBOM then says in its
creation context that its hashes are **fallback evidence**, not verified against the installed bytes (`SBM3022`).
`--folder <dir> --msi-payload` describes a payload before the installer is built, to produce SBOMs that the installer
carries itself (`SBM3023`). `--subject-license`, `--subject-purl` and `--subject-url` give the subject of an installer
its license, package URL and home page, as for a folder (see *The Subject of a Folder or an Installer*).

# Checking an SBOM

`sbommark check <sbom|nupkg>` checks an SBOM against conformance profiles and a license policy. The input is an SBOM
file (CycloneDX 1.4 to 1.7, SPDX 2.2 or 2.3), or a `.nupkg` package, whose embedded CycloneDX SBOM is checked. The
subject of an embedded SBOM is not asked for the SHA-512 of its own package (SBM7208, and SBM7101 of the CISA profile):
a package cannot contain its own hash, and `sbommark extract` writes the sidecar files that carry it. A sidecar file or
any other SBOM file whose subject has no hash is still reported.

```bash
sbommark check MyLibrary.1.0.0.nupkg --profile bsi-tr-03183-2 --profile ntia-2021 \
  --policy license-policy.yaml --report check-report.md --fail-on warning
```

| Option | Description |
| ------------------------ | ------------------------------------------------------------------------------ |
| `--profile <name>` | A profile to evaluate; repeat it, or separate names with `;`. Default: `bsi-tr-03183-2` |
| `--policy <file>` | A license policy file (YAML) |
| `--report <file>` | Also write the findings as a Markdown table, at the heading depth of `--depth` |
| `--fail-on <severity>` | `warning` (default) fails on any finding; `error` fails only on errors |
| `--include-excluded` | Also evaluate the components that do not ship (see *Scope of Delivery*) |
| `--upstream-conformance <mode>` | `warn` (default), `error` or `ignore` (see *Upstream Findings*) |
| `--waive <spec>` | Apply a conformance waiver, as for `generate`; repeat it (see *Waivers*) |
| `--decoration <file>` | Apply the `waivers` of a decoration file; repeat it, with `--variable` and `--variable-file` |

With only `--policy`, no profile is checked. The tool prints one line per finding, as `severity CODE: message [clause]`,
then a summary, and exits with 0 when no finding reaches the severity of `--fail-on`, and with 1 otherwise. (`generate`
prints only the summary of each profile by default, and takes `--verbose`, `--conformance-report` and
`--conformance-fail-on`; see *Conformance Output of generate*.) It also
exits with 1, with the reason, when the input cannot be loaded, a profile name is unknown (SBM7306) or the policy file
is invalid (SBM7305). The information `SBM7307` is listed but is not a finding: the summary counts warnings and errors
only, and "No findings." means that there is none of them. The upstream data-quality warning `SBM7308` is printed but
does not fail the check, unless `--upstream-conformance error` makes it the error `SBM7309`; the summary names these
warnings apart. `check` applies only the waivers that you give it with `--waive` and `--decoration` (see *Waivers*): a
finding that one of them accepts is printed as a `waived` line, is counted apart in the summary
(`No findings, 1 waived.`), is listed in a second table of the Markdown report, and never fails the check. A waiver
that the SBOM itself records is not applied: it is printed as a `recorded waiver, not applied` line, counted apart
(`..., 1 recorded waiver(s) not applied.`), listed in a third table of the report, and changes no finding.

## Scope of Delivery

The component rules of every profile (`ntia-2021`, `cisa-2025` and `bsi-tr-03183-2`) evaluate the components that
**ship**. Skipping requires positive evidence: a component is not shipped when the traversal from the subject reaches it
through some path, but through no runtime path. The runtime traversal starts at the subject (and at every
component that no relationship reaches, so a flat document without relationships skips nothing) and follows the runtime
and unscoped dependencies, the contains relationships and the derived-from relationships (see *Embedded and Derived
Data*), from the dependent to the dependency. The other traversal
starts at the same components and follows every relationship, build and development dependencies included, from every
component that it reaches. A component does not ship when only the second traversal reaches it, which is the case when
only build or development dependencies reach it (in CycloneDX a component with `scope: excluded` that a `dependencies`
entry reaches, and in SPDX a component that `BUILD_TOOL_OF`, `DEV_TOOL_OF`, `DEV_DEPENDENCY_OF`, `TEST_DEPENDENCY_OF`
or `TEST_TOOL_OF` names), or when only a component that does not ship reaches it: a library that only a build tool
needs at run time, or a component that only a build tool contains, is not shipped either. Analyzers, SourceLink and the
SbomMark extension itself, with what only they need, are such components. A component that any runtime or unscoped path
from the subject reaches (`BUILD_DEPENDENCY_OF` is a runtime dependency) ships, so does one of mixed scope (`SBM2008`),
and so does one that no path from the subject reaches at all, such as a cycle that nothing reaches: there is no evidence
that it does not ship. The rules that concern the document as a whole are not affected.

Such a component stays in the SBOM, unchanged, and is only left out of the component rules, so its missing license or
hash is not reported. The skip is visible: one information `SBM7307` gives the number of skipped components and up to
five names, in the build log of the pack, in the output and the report of `check`, and in the result of the API. A
check of an SPDX 2.x document against `bsi-tr-03183-2` applies only the format rule, so it skips nothing and prints no
`SBM7307`. The same rule applies at pack time and in `check`, in both formats.

BSI TR-03183-2 v2.1.0 asks for the dependencies of "each component included in the scope of delivery" (5.1) and defines
that scope as the parts that are delivered with the product (8.1.11). Its 5.2.2, however, says "for each component
included in an SBOM", and the guideline defines no exemption for `scope: excluded` or `BUILD_TOOL_OF`. Skipping the
components that do not ship is therefore an interpretation of the scope of delivery (decision D54). To evaluate every
listed component, for a conformance audit or for a consumer that reads the whole SBOM, use `check --include-excluded`,
`generate --conformance-include-excluded` or the property `SbomMarkConformanceIncludeExcluded`.

Component-level scope of an SBOM from another tool: the scope belongs to the relationships of the SbomMark model, so
when a CycloneDX document marks a component `scope: excluded` and no `dependencies` entry reaches it, loading adds one
build depends-on relationship from the subject (a development one when the component has the property
`sbommark:dependencyScope` with the value `development`). The component is then skipped like any other build-only
component, and a save writes it as `scope: excluded` with a dependency entry in CycloneDX and as `BUILD_TOOL_OF` (or
`DEV_DEPENDENCY_OF`) in SPDX, which has no scope on a component, so the conversion keeps the meaning (decision D58).
`scope: optional` is not evidence that a component does not ship and is treated as runtime. A document without a
subject, an excluded component that another component contains (a contained component ships with its container) and a
`file` component marked excluded have no relationship that could carry the scope: the scope is not kept and a save
reports it in `SBM2006` as `component scope`.

## Profiles

Each profile is a set of rules, and each rule has a code and cites the clause of the specification behind it.

- **`ntia-2021`** (SBM7001 to SBM7008): the NTIA 2021 minimum elements: supplier, component name, version, unique
  identifier, dependency relationship, author, timestamp, and known unknowns (a component that lists no dependency must
  state whether that is complete). A component that lists a contained component counts as listing a dependency, in
  CycloneDX and in SPDX alike (see *Completeness in CycloneDX and SPDX*).
- **`cisa-2025`** (SBM7101 to SBM7104): the four elements that the CISA 2025 draft adds: hash, license, tool name and
  generation context. Name `ntia-2021` as well to check the whole draft. The name changes if the final version differs.
- **`bsi-tr-03183-2`** (SBM7201 to SBM7216): BSI TR-03183-2 v2.1.0, the baseline for the EU Cyber Resilience Act:
  the SBOM creator, timestamp and SBOM URI, and for each component the creator, name and version, file name,
  completeness of the dependencies, distribution (concluded) license, SHA-512 of the deployable form, the executable,
  archive and structured properties, the source and deployable URIs, the original (declared) license, the package URL
  or CPE, and no vulnerability data. The profile applies to CycloneDX
  only: an SPDX 2.x document gets SBM7210, because BSI requires SPDX 3.0.1 or later. A rule that fails for many
  components gives one finding with the number of components and their names. The rules flag information that is
  missing; SbomMark does not invent it, so a third-party package has no distribution license until a decoration, the
  license table, a reviewed `SbomMarkConclude` item or the opt-in `SbomMarkConcludeFromDeclared` provides it. The
  component rules evaluate the components that ship (see *Scope of Delivery*).

All rule findings are warnings. Use `--fail-on warning` (the default) to gate a pipeline on them. The findings that only
the SBOM of a dependency package causes are the exception (see *Upstream Findings*), and a finding that cannot be
avoided for one component can be accepted with a waiver (see *Waivers*).

## Upstream Findings

When your SBOM merges the SBOM of a dependency package (see *Embedded SBOMs of Dependencies*), some of its components
are described by that SBOM alone: the detector `embedded-sbom` is the only one that produced them, and the property
`sbommark:sourceSbom` names the SBOM. A gap in such a component (no supplier, for example) is the upstream's, and you
cannot change it. A component rule that fails for those components is therefore reported once for each failed rule as
`SBM7308`, with the rule and its title, the number and the names of the components, and `upstream: {package URL} {path}`
in the message, and with the clause of the rule; the rule code itself (`SBM7001`) is reserved for your own components,
so the strict gate stays strict for them. What the finding does is your choice:

| Setting | Finding | Effect |
| :------ | :------ | :----- |
| `warn` (default) | `SBM7308`, warning | printed; does not fail `check` (`--fail-on warning` passes) |
| `error` | `SBM7309`, error | fails `check`, `generate` and the pack |
| `ignore` | `SBM7310`, information | one line with the number of findings and the rules |

The setting is the property `SbomMarkUpstreamConformance` of the MSBuild extension, `--upstream-conformance` of
`generate` and `check`, and `UpstreamConformance` of `SbomGenerationOptions` and `SbomCheckOptions`.
`TreatWarningsAsErrors` does not promote `SBM7308` (it is a conformance finding), while `WarningsAsErrors=SBM7308` does.
A gap that a decoration fills (a supplier for the component, for example), or that another detector fills, is resolved
in every mode, because the rules run on the final SBOM; the scope of delivery applies first. The classification uses
only the properties that the SBOM carries, so `check` classifies a saved SBOM or a package the same way as the
generation did.

## License Policy

The policy file is YAML:

```yaml
schema: sbommark-license-policy/1
allow: [MIT, Apache-2.0, BSD-3-Clause]
deny: [GPL-3.0-only, AGPL-3.0-only]
noassertion: warning
exceptions:
  - match: "Legacy.*"
    reason: Reviewed by legal on the date of the review
```

- `allow` and `deny` list SPDX license identifiers. An empty or missing `allow` list allows every license that is not
  denied.
- A license expression is evaluated over its tree: `OR` passes when any branch passes, and `AND` needs every term to
  pass. A GPL component in an MIT package is a finding, while a component licensed `GPL-3.0-only OR MIT` passes a
  policy that allows MIT.
- A denied license is SBM7301 and a license that the allow list does not permit is SBM7302; both are errors.
- `noassertion` (`error`, `warning` or `ignore`; default `warning`) sets the severity (SBM7303 or SBM7304) of a
  component with no license assertion.
- An exception exempts the components that its `match` names (`*` and `?` wildcards, compared case-insensitively with
  the name, with `name@version` and with the package URL), and a `reason` says why.
- The file is read as YAML 1.2 within fixed bounds (at most 64 levels of nesting, aliases that expand to at most
  100,000 nodes, no repeated key, no tag outside the YAML 1.2 Core schema, one document); a file beyond them is
  `SBM7305` with its line and column. See *YAML Version and Limits*.

The concluded license of a component is checked when it has one, and its declared license otherwise.

## Waivers

Some findings cannot be fixed. A native tool that bundles a copy of a system library cannot say who supplies it, so the
supplier rule fails for ever, and a `--conformance-fail-on` gate is either off or red. A **waiver** accepts one such
finding: one rule, for one component, with a reason, and optionally the reviewer and the last day it holds. It is not a
way to lower the bar. There is no wildcard, no list of components and no global waiver, and the waiver is recorded in
the SBOM, counted in the summary and the report, and reported again when it is stale or has expired.

**Which rules.** The component-level rules of the three profiles can be waived, as listed under *Profiles*: the rules
that examine one component after another (SBM7001 to SBM7005 and SBM7008, SBM7101 and SBM7102, and the component rules
of the BSI profile such as SBM7203 to SBM7209 and SBM7212 to SBM7215). The rules about the document as a whole (for
example the SBOM author, the timestamp and the format) name no component, and the license policy findings (`SBM7301` to
`SBM7304`) have the `exceptions` of the policy file, so a waiver for them is `SBM4009`. Note the codes: the rule for a
missing **supplier** is `SBM7001`; `SBM7004` is the rule for a missing unique identifier (package URL or CPE).

### A System Library Without a Supplier

The package `Contoso.Docs.Tool` ships a documentation generator and a copy of the system libraries that it needs. A
decoration describes the libraries as one component, and nobody can name their supplier (the example sets the other
facts of the package, so that this one is the only finding):

```yaml
# docs-tool.decoration.yaml
schema: sbommark-decoration/1
components:
  - id: system-libs
    name: System libraries
    version: "1.0"
    kind: library
    purl: pkg:generic/system-libs@1.0
    files: [ "system/**" ]
    dependencies-complete: true
relationships:
  - { from: subject, type: contains, to: system-libs }
```

```bash
sbommark generate --folder payload --subject-name Contoso.Docs.Tool --subject-version 2.1.0 \
  --supplier Contoso --author Contoso --subject-purl pkg:generic/contoso.docs.tool@2.1.0 --subject-license MIT \
  --decoration docs-tool.decoration.yaml --conformance ntia-2021 --conformance-fail-on warning --verbose
```

```text
warning SBM7001: Components have no supplier: 1 affected (System libraries) [NTIA 2021, Data Fields: Supplier Name]
Conformance ntia-2021: 1 finding(s): 0 error(s), 1 warning(s).
error SBM7311: Conformance failed: 1 finding(s) at or above warning.
```

The finding is real and stays real (the other lines of the run are left out above), so the gate fails the build. Accept
it with a waiver in the decoration, which is the same file that describes the component:

```yaml
waivers:
  - rule: SBM7001
    component: system-libs
    reason: System libraries of the build image; their supplier cannot be identified.
    reviewed-by: build-team
    until: 2027-06-30
```

```text
waived SBM7001: Components have no supplier: System libraries; reason: System libraries of the build image; their supplier cannot be identified.; reviewed by build-team; until 2027-06-30
Conformance ntia-2021: No findings, 1 waived.
```

The run passes the gate. The summary says `No findings, 1 waived.` (with other findings, for example
`3 finding(s): 0 error(s), 3 warning(s), 1 waived.`), and `--verbose` prints the `waived` line. The same waiver without
a decoration file is the option `--waive`, which is repeatable; quote it, and percent-encode every value so that `&`,
`=`, `;` and `%` may appear in a reason:

```bash
sbommark generate --folder payload --subject-name Contoso.Docs.Tool --subject-version 2.1.0 \
  --decoration docs-tool.decoration.yaml --conformance ntia-2021 \
  --waive "rule=SBM7001&component=system-libs&reason=System%20libraries%20of%20the%20build%20image&reviewed-by=build-team&until=2027-06-30"
```

In an MSBuild project the same waiver is an `SbomMarkWaive` item. The item is the component, and the metadata are the
other keys (`Rule` and `Reason` are required; the `Component` metadata replaces the item when it is set):

```xml
<ItemGroup>
  <SbomMarkWaive Include="system-libs" Rule="SBM7001"
                 Reason="System libraries of the build image; their supplier cannot be identified."
                 ReviewedBy="build-team" Until="2027-06-30" />
  <SbomMarkWaive Include="Contoso.Native.Runtime" Rule="SBM7001" Reason="The vendor cannot be identified." />
</ItemGroup>
```

**Naming the component.** A decoration names the component as `subject`, the local `id` of a component of the file, or
`purl:` and a package URL (a NuGet package is `purl:pkg:nuget/Contoso.Native.Runtime@1.2.3`). `--waive` and
`SbomMarkWaive` accept those too, and also the id of a component that a decoration adds, and a package id (or any name)
that exactly one component has, compared without regard to letter case, as the second item above does. A `purl:`
reference names the component by its **full** package URL: the type, namespace and name (lower-cased where the type
prescribes it), the version, the qualifiers and the subpath, so two components that differ only in a qualifier or a
subpath are two components. A reference may leave the qualifiers and the subpath out only when exactly one component has
that package URL apart from them. The same rule names the component in every `purl:` reference of a decoration, a
relationship end and the `match.purl` of an override included (see *Decoration*). A reference that several components
match (a package URL without the qualifiers that two components differ in, or a name that several components share, such
as two versions of one package) is `SBM4009`, which names the candidates and asks for the full package URL or the
decoration id; a name that matches nothing is `SBM4005`. An invalid value is an error before anything is generated: a
rule that cannot be waived or is not a rule, no reason, a blank reviewer, or an `until` that is not a calendar date of
the form `yyyy-MM-dd` is `SBM4009`, and the same rule for the same component twice, also once in a decoration and once
as an option, is `SBM4006` (the same waiver again is not an error). Reasons and reviewers are put on one line, so that a
reason cannot start a line of its own in the SBOM or in the output.

**Known unknowns (`SBM7008`).** A waiver for the known-unknowns rule of the NTIA profile, `SBM7008`, should rarely be
needed: a component that lists no dependency must say whether that is complete, and `dependencies-complete: false`
(the dependencies are not all listed) or `true` (there are none, or they are all listed) already satisfies the rule, as
does a component that lists a contained component (see *Completeness in CycloneDX and SPDX*). A waiver for a component
that states completeness is stale (`SBM7312`), as the waiver of `SBM7008` for `system-libs` above would be, and is
reported so that it is removed.

### What Is Recorded in the SBOM

A waiver that a generation applies is also recorded on the component that it excuses, so that the SBOM carries who
accepted what and why. CycloneDX gets component properties:

```json
{ "name": "sbommark:waiver:SBM7001", "value": "System libraries of the build image; their supplier cannot be identified." },
{ "name": "sbommark:waiver:SBM7001:reviewed-by", "value": "build-team" },
{ "name": "sbommark:waiver:SBM7001:until", "value": "2027-06-30" }
```

SPDX has no component property, so each waiver is one `REVIEW` annotation of the package, whose annotator is
`Person: <reviewer>` (or `Tool: SbomMark` without a reviewer), whose date is the creation time of the SBOM, and whose
comment holds the same lines:

```json
{
  "annotationType": "REVIEW",
  "annotator": "Person: build-team",
  "annotationDate": "2027-01-15T00:00:00Z",
  "comment": "sbommark:waiver:SBM7001=System libraries of the build image; their supplier cannot be identified.\nsbommark:waiver:SBM7001:reviewed-by=build-team\nsbommark:waiver:SBM7001:until=2027-06-30"
}
```

The reader takes an annotation as a recorded waiver only in exactly this form: the type `REVIEW`, an annotator that is a
`Tool:`, `Person:` or `Organization:` with a name, a date of the form `yyyy-MM-ddTHH:mm:ssZ`, and a comment that starts
with `sbommark:waiver:`. Any other annotation, for example an `OTHER` annotation with such a comment, is an ordinary
foreign annotation that is kept and is not a waiver, and a waiver line in a package comment is not a waiver either.
Two records of one rule and component that say different things are the warning `SBM1108` in the load diagnostics
(the first is read, the other is kept as it was); an identical repeat is silent.

**A recorded waiver is shown, not applied.** A waiver in an SBOM is the statement of whoever produced the SBOM, not a
decision of the party that checks it. If `check` honored it, an SBOM from outside could excuse its own gaps and pass a
gate. So `sbommark check` applies only the waivers that **you give it**: `--waive` (the syntax of `generate`) and the
`waivers:` of `--decoration` files, with `--variable` and `--variable-file` for the variables of the file. The rest of a
decoration file is ignored, so you can pass the decoration that generated the SBOM unchanged. The waivers that the SBOM
records are read and shown as `recorded waiver, not applied`, counted apart in the summary, and listed in the Markdown
report and in the library result (`SbomCheckResult.RecordedWaivers`). They change no finding, do not affect the exit
code, and are never stale or expired. Without the decoration, the check of the SBOM that the run wrote fails on the
finding that the run waived:

```text
$ sbommark check Contoso.Docs.Tool.2.1.0.cdx.json --profile ntia-2021
warning SBM7001: Components have no supplier: 1 affected (System libraries) [NTIA 2021, Data Fields: Supplier Name]
recorded waiver, not applied, SBM7001: System libraries; reason: System libraries of the build image; their supplier cannot be identified.; reviewed by build-team; until 2027-06-30
1 finding(s): 0 error(s), 1 warning(s), 1 recorded waiver(s) not applied.
Check failed: 1 finding(s) at or above warning.
```

Give it the decoration (or the same `--waive` option) and the result is the result of the run that wrote the SBOM:

```text
$ sbommark check Contoso.Docs.Tool.2.1.0.cdx.json --profile ntia-2021 --decoration docs-tool.decoration.yaml
waived SBM7001: Components have no supplier: System libraries; reason: System libraries of the build image; their supplier cannot be identified.; reviewed by build-team; until 2027-06-30
No findings, 1 waived.
```

A summary has only the parts that are not zero:
`3 finding(s): 0 error(s), 3 warning(s), 1 waived, 2 recorded waiver(s) not applied.` A record that the caller replaced
with a waiver of the same rule for the same component is not listed again. In a decoration, a waiver names the component
as `subject`, a `purl:` reference, or the local `id` of a component of the file; `check` finds that id in the property
`sbommark:decorationId`, which the generation recorded on the component that the decoration added (an id that the SBOM
does not record is `SBM4005`). A waiver that the caller gives and cannot be applied is an error with its code
(`SBM4005`, `SBM4006`, `SBM4009`), and the same waiver stated twice, for example by a decoration and by an option, is
accepted once. A waiver survives a conversion between the formats, so the records of an SBOM can be shown after the SBOM
was converted. A recorded waiver that is not valid (an unreadable `until`) is not read. The waivers of the SBOM of a
dependency package are never imported into yours, and are never applied: only the waivers of the run, or of the check,
count. The `waivers` of a sibling project's own decoration are not applied either, because that decoration is read only
for the license conclusion of the sibling.

### Stale and Expired Waivers

A waiver that is no longer needed, or that is overdue, is reported instead of piling up. Both are warnings, so they show
in the summary and count toward `--conformance-fail-on warning` and `check --fail-on warning`:

- `SBM7312`, **stale**: the waiver matches no finding of an evaluated rule, because the finding is gone (the component
  now has a supplier, or states its completeness), or because the component is not evaluated. A component that does not
  ship is skipped by default (see *Scope of Delivery*), and the message says so; `--conformance-include-excluded`
  evaluates it. A waiver for a rule of a profile that this run does not evaluate is not considered, so one decoration
  can serve `--conformance ntia-2021` and the default profile alike.
- `SBM7313`, **expired**: the waiver has an `until` date that is before the date of the SBOM. The finding that it
  excused is reported again, next to the warning, so an expired waiver counts twice:

```text
warning SBM7001: Components have no supplier: 1 affected (System libraries) [NTIA 2021, Data Fields: Supplier Name]
warning SBM7313: A conformance waiver has expired and its finding is reported again: SBM7001 for 'System libraries' expired on 2027-06-30 (SBOM created 2027-07-01); the finding is reported again [NTIA 2021, Data Fields: Supplier Name]
Conformance ntia-2021: 2 finding(s): 0 error(s), 2 warning(s).
```

**Which date.** The last day is included: a waiver with `until: 2027-06-30` holds for an SBOM created at any time on
2027-06-30 (UTC) and has expired for one created on 2027-07-01. The date that it is compared with is the **creation time
of the SBOM**, in UTC, never the wall clock of the machine. At generation that time is `--timestamp` (or the property
`SbomMarkTimestamp`), else NuGet's `DeterministicTimestamp`, else `SOURCE_DATE_EPOCH` (for example
`SOURCE_DATE_EPOCH=1814400000` is 2027-07-01), else the time of the generation; `check` uses the timestamp that the SBOM
records. So the same inputs and timestamp give the same result on every day, and a build that sets `SOURCE_DATE_EPOCH`
is reproducible with waivers too. Two consequences follow. A waiver that expires after an SBOM was created still holds
in that SBOM when it is checked later, because the SBOM records the state at its creation; regenerating the SBOM, as
every CI build does, enforces the expiry. An SBOM without a timestamp cannot show that a waiver with an `until` date is
current, so that waiver counts as expired (a waiver without `until` is not affected).

**The gate and the report.** A waived finding never counts toward `--conformance-fail-on` or `check --fail-on`, and the
JSON report lists it apart: under `waivedFindings` of its profile, with `waived` and `summary.waived` counting them, and
not under `findings` (see *The Conformance Report*):

```json
"waived": 1,
"waivedFindings": [
  { "code": "SBM7001", "severity": "warning", "message": "Components have no supplier", "clause": "NTIA 2021, Data Fields: Supplier Name", "component": "System libraries", "reason": "System libraries of the build image; their supplier cannot be identified.", "reviewedBy": "build-team", "until": "2027-06-30" }
]
```

In the library, `SbomGenerationOptions.Waivers` takes `SbomWaiver` items (`Rule`, `Component`, `Reason`, `ReviewedBy`
and `Until`), `SbomProfileResult.Waived` lists the waived findings of a run, and `SbomDocument.CheckDetailed` returns
the findings, the waived findings and the recorded waivers of a document; the waivers that a check applies are
`SbomCheckOptions.Waivers` and `SbomCheckOptions.Decorations` (see *Checking a Document*).

# Validating an SBOM

`sbommark validate <file>...` validates SBOM files against the official JSON schemas of their formats, without a
network: the schemas are part of the tool. It answers a different question from `check`: a schema says whether a
document is well formed (its members, types and allowed values), and a profile says whether it has the data that a
standard asks for. `validate` is the command word; `--validate` (two dashes) is the self-validation of the tool.

```bash
sbommark validate My.Lib.1.0.0.cdx.json My.Lib.1.0.0.spdx.json
```

The format and the version come from the content, never from the file name. These versions are validated, each against
the unmodified official schema that ships in the tool:

| Format | Versions |
| ------ | -------- |
| CycloneDX JSON | 1.4, 1.5, 1.6, 1.7 |
| SPDX JSON | 2.2, 2.3 |

Any other version (CycloneDX 1.3 and earlier, SPDX 3) is reported as invalid with `SBM1004`, which names the version
that was found and the versions above. The input is an SBOM file, not a `.nupkg` (use `check` or `report` for the SBOM
that a package embeds), and a file of more than 16 MiB is not validated (`SBM8002`).

The tool prints one line per file on the standard output. A valid file gives `{file}: valid (CycloneDX 1.6)`. An invalid
file gives `{file}: invalid (CycloneDX 1.6): 2 violation(s)`, then one indented line per violation: `error SBM8001`, the
location in the document (`#/components[0].type`), the kind of violation (`NotInEnumeration`) and the line. At most 100
violations are printed for a file, followed by the number of the others. A file that is not JSON (`SBM1002`), not an
SBOM (`SBM1003`) or of another version (`SBM1004`) is invalid in the same way, and the last line says how many files
were invalid.

`--profile <name>` also checks each file that conforms to its schema against a conformance profile of `check`
(`ntia-2021`, `cisa-2025` or `bsi-tr-03183-2`); repeat the option, or separate the names with `;` or `,`. A finding of
warning severity or higher then makes the file invalid, except the upstream data-quality warning `SBM7308`, as in
`check`. A file that does not conform to its schema is not checked against the profiles, and the output says so. The
options and the license policy of `check` (`--fail-on`, `--policy` and the others) are not available: use `check` for a
gate of that kind.

```bash
sbommark validate sbom/*.cdx.json --profile bsi-tr-03183-2
```

The exit code is 0 when every file is valid and clean for every profile, and 1 when at least one file is invalid (not
JSON, not an SBOM, an unsupported version, a schema violation or a profile finding). It is 2 for a usage error: no file,
an unknown option, an unknown or blank profile name, or a file that does not exist or cannot be read; nothing is
validated then, because every file is read once (at most 16 MiB, the same limit as for every SBOM; a larger file is an
invalid document, `SBM8002`, not a usage error) before the first result is printed.

Every other command exits with 1 for its errors; only `validate` keeps a document that does not conform (1) apart from a
wrong call (2). The validation is a command of the tool only: the core library has no validator (its package depends on
DemaConsulting.FileScope and SharpYaml alone), and the tool package carries the schema engine (NJsonSchema with
Newtonsoft.Json, Namotion.Reflection and NJsonSchema.Annotations) and the schemas. The copy of the tool that the
`DemaConsulting.SbomMark.MSBuild` package bundles leaves the schema engine out, so it runs the other commands but not
`validate` (it fails with `SBM9001`, which names the missing assembly): install the tool package to validate. Its
self-test (`--validate`) skips the test of the `validate` command there: the test is listed as skipped and not as
failed, and the exit code stays 0.

# MSBuild Extension

The `DemaConsulting.SbomMark.MSBuild` package makes `dotnet pack` embed a CycloneDX 1.6 and an SPDX 2.3 SBOM in the
package it produces, at `_manifest/cyclonedx_1.6/manifest.cdx.json` and `_manifest/spdx_2.3/manifest.spdx.json`. It
is a development dependency and needs a .NET 10 or later runtime, because it runs the bundled `sbommark` tool:

```xml
<PackageReference Include="DemaConsulting.SbomMark.MSBuild" Version="x.y.z" PrivateAssets="all" />
```

`dotnet add package` writes `PrivateAssets="all"` by itself, because the package is a development dependency. A
reference that you write by hand must carry it: without it, NuGet makes the extension a dependency of the package that
you pack, and every consumer of that package restores it. If the .NET host has no .NET 10 or later runtime, the pack
fails with `SBM5004` and names the runtimes that it found. Projects of one solution are packed in parallel without a
problem; two builds of one checkout at the same time are not supported (use one checkout per build).

The SBOM describes the package that NuGet reports as the output of the pack, so it is correct for single-target,
multi-target, `PackAsTool` (also with a runtime identifier per package) and `NuspecFile` projects, for
`GeneratePackageOnBuild` and for `dotnet pack --no-build`. The identity of the package (id and version) always comes
from its nuspec. A project that packs several packages gets the SBOMs in each non-symbol package; symbol packages
(`.snupkg`) are never changed. Other `_manifest/` entries, such as the SPDX 2.2 manifest of
`Microsoft.Sbom.Targets`, are kept with the warning `SBM5006`.

## Properties

- `SbomMarkEnabled` (default: `true`): `false` turns SbomMark off (`GenerateSBOM=false` does too)
- `SbomMarkFormats` (default: `CycloneDX;SPDX`): the formats to embed
- `SbomMarkTimestamp` (default: none): the SBOM time stamp; else NuGet's `DeterministicTimestamp`, then
  `SOURCE_DATE_EPOCH`, then now
- `SbomMarkSupplier` (default: the authors, as a comma-and-space list when the nuspec has several): the supplier of
  the package (`SbomGenerationPackageSupplier` is accepted); a value that you set is used exactly as written
- `SbomMarkAuthor`, `SbomMarkAuthorUrl`, `SbomMarkAuthorEmail` (default: supplier, project URL, none): the SBOM creator
  (BSI TR-03183-2)
- `SbomMarkManufacturerUrl` (default: project URL, else repository URL): the manufacturer URL of the package
- `SbomMarkSubjectKind` (default: `application` for tools and executables and for a nuspec with the package type
  `DotnetTool`, else `library`): the kind of the package; a value that you set always wins
- `SbomMarkPublishedProjects` (default: none): the ids of the projects that are published in the same release, each
  optionally `id=version`; a bundled one has the version of the package unless the entry names another
- `SbomMarkKeepPackageOnError` (default: `false`): by default a pack whose SbomMark task failed (an error, also a
  warning that `TreatWarningsAsErrors` promoted) deletes the package and its symbol package from the output folder, with
  a message, so that a pipeline that ignores the exit code cannot publish a package without its SBOMs; `true` keeps them
  for inspection. A signed package is never deleted
- `SbomMarkTaskHost` (default: `false`): `true` runs the two SbomMark tasks in a task host process of their own, so that
  a reused MSBuild node does not keep the task assembly locked; only a build that rebuilds the task assembly between two
  builds needs it (SbomMark's own build does)
- `SbomMarkDetectors` (default: none, which runs every standard detector): the names of the detectors that find the
  dependencies, separated by semicolons; the standard detectors are `project-assets` and `embedded-sbom` (see
  *Detectors*). The extension loads no other detector; a name that is not known fails the pack with `SBM3024`
- `SbomMarkTrustAssetsPackageFolders` (default: `false`): trust the package folders that `project.assets.json` names.
  By default only the package folders of the NuGet configuration of the build (`NuGetPackageFolders`) are read, and
  another folder in the assets file is skipped with the warning `SBM3021`; the `AssemblyName` of the project is passed
  to the tool, so that a custom assembly name causes no `SBM3016`
- `SbomMarkIncludeBuildDependencies` (default: `true`): `false` leaves build-time and development-only packages out of
  the SBOM
- `SbomMarkExcludePackage` (item, default: none): the id of a package to leave out of the SBOM, for example
  `<SbomMarkExcludePackage Include="NETStandard.Library;Microsoft.NETCore.Platforms" />`. The package is left out only
  when it does not ship; a package that your nuspec declares or whose files are in the package is kept and `SBM3052`
  warns. A name that no package of the project has is ignored, so one list in `Directory.Build.props` can serve many
  projects
- `SbomMarkExcludeImplicitPackages` (default: `true` for a project that sets `NuspecFile` and has no source file,
  otherwise `false`): leave out the packages that the SDK adds to the project (`NETStandard.Library` and what only it
  brings) when they do not ship. A project that only packs a nuspec needs neither this property nor the workaround
  `DisableImplicitFrameworkReferences` with `GenerateAssemblyInfo=false`. Set it to `false` to keep the implicit
  packages in such a project, or to `true` to leave them out of a project that has source (see *A Repackaged Tool*)
- `SbomMarkConcludeFromDeclared` (default: `false`): copy the declared license of third-party packages to the concluded
  license, for every package and without a review: a policy assertion ("we redistribute our dependencies under their
  declared licenses"), not an independent review. The license of a single package that a person reviewed is an
  `SbomMarkConclude` item (see *Reviewed License Conclusions*)
- `SbomMarkNamespaceBaseUri`, `SbomMarkRandomIdentity` (default: SPDX default, `false`): the identity of the documents;
  `sbommark extract` keeps the namespace base in the SPDX sidecar
- `SbomMarkSidecarDirectory` (default: none; for a project that is not SDK-style see *Visual C++ and Other Non-SDK
  Projects*): write byte copies of the embedded SBOMs to this folder
- `SbomMarkOutputName` (default: none, so the files are named after the package): the pattern of the file names in
  `SbomMarkSidecarDirectory`, for example `{subject}-{version}-{rid}.{format}`, with the fields and the rules of
  `sbommark generate --output-name` (see *File Names of the SBOMs*); `{rid}` is the `RuntimeIdentifier` of the project.
  The tool chooses the names, so the build keeps the list of the files that the tool wrote (`written.txt` in the
  `obj/sbommark/` folder of the project) as the outputs of the pack: a change of the pattern regenerates the files, and
  so does a sidecar file that you delete. The property does nothing without a sidecar folder. A name that is not a file
  name (a path, or exactly `.` or `..`) fails the pack with the message of the tool
- `SbomMarkEmbedNotices` (default: `false`): also embed `_manifest/notices/THIRD-PARTY-NOTICES.md`
- `SbomMarkReportFile`, `SbomMarkNoticesFile` (default: none): write the dependency report and the notices to these
  files
- `SbomMarkReportDepth`, `SbomMarkNoticesDepth` (default: `1`): the heading depth of the report and of the notices
- `SbomMarkReportGrouping`, `SbomMarkReportThirdPartyOnly` (default: `none`, `false`): how the report groups and filters
- `SbomMarkReportDependencies` (default: `direct`): `all` adds the transitive dependencies
- `SbomMarkReportIncludeBuildDependencies` (default: `false`): list build-time components in a separate section
- `SbomMarkReportPurl` (default: `false`): `true` adds a Purl column to the tables of the report
- `SbomMarkConformance` (default: `bsi-tr-03183-2`): the conformance profiles that are evaluated on the generated SBOM,
  separated by semicolons (`ntia-2021`, `cisa-2025`, `bsi-tr-03183-2`), or `none` to turn the check off
- `SbomMarkConformanceIncludeExcluded` (default: `false`): `true` also evaluates the components that do not ship (build
  and development dependencies); by default the component rules skip them and one information `SBM7307` counts them
  (see *Scope of Delivery*)
- `SbomMarkConformanceVerbose` (default: `true`): `true` passes `--verbose`, so the build logs one warning with its
  `SBM7xxx` code for each finding, which `NoWarn` and `WarningsAsErrors` can name; `false` logs the summary line of each
  profile only (decision D80). The default differs from that of the tool, whose output is quiet without `--verbose`,
  because a build that names a code in `NoWarn` needs the warning of each finding
- `SbomMarkConformanceReportFile` (default: none): the file that receives the JSON conformance report (see *The
  Conformance Report*). A relative path is relative to the project folder; its folder is created. The file is an output
  of the incremental build: deleting it regenerates the SBOMs. With an installer (`SbomMarkMsiInstallSboms`) the run for
  the installer writes the last report
- `SbomMarkConformanceFailOn` (default: empty, which is `none`): `warning` or `error` fails the pack with `SBM7311` when
  a finding reaches that severity, after the report is written; `SbomMarkConformance=none` rejects it.
  `TreatWarningsAsErrors` does not promote conformance findings, so this is the gate of the build itself
  (`sbommark check --fail-on` gates a package that is already built)
- `SbomMarkUpstreamConformance` (default: `warn`): what the findings do that only the SBOM of a dependency package
  causes (the components that no other detector produced): `warn` reports one `SBM7308` warning for each failed rule,
  which does not fail the pack (`TreatWarningsAsErrors` does not promote it) or `sbommark check`; `error` reports
  `SBM7309` errors, which fail the pack; `ignore` reports one `SBM7310` information with their number. A finding about
  the components of the project keeps its rule code (see *Upstream Findings*)
- `SbomMarkDecorationFile` (default: none): a decoration file, or several separated by semicolons that are applied in
  order, such as a shared toolchain file and a product file (see *Decoration*). A relative path is relative to the
  **project folder**, not to the file that sets the property: a file that several projects share, set in a
  `Directory.Build.props`, needs `$(MSBuildThisFileDirectory)`:

  ```xml
  <!-- src/Directory.Build.props -->
  <Project>
    <PropertyGroup>
      <SbomMarkDecorationFile>$(MSBuildThisFileDirectory)sbom-decoration.yaml</SbomMarkDecorationFile>
    </PropertyGroup>
  </Project>
  ```
- `SbomMarkVariableFile` (default: none): a JSON file, or several separated by semicolons, that give the `${name}`
  variables: a flat object or a VersionMark capture; a later file wins
- `SbomMarkDecorationVariables` (default: none): the `${name}` variables of the decoration files, as `name=value`
  entries separated by semicolons; an entry whose value is empty (`name=`, for example from a property that the build
  leaves unset) is skipped, so that the default in the `variables:` section of the decoration file applies (earlier
  versions passed the empty value, so no default ever applied; use an item with an empty `Value`, or the default `""`
  in the file, to get an empty value on purpose); `SbomMarkDecorationVariable` items (`Include` is the name, `Value` the
  value) give
  one variable each, for a value that contains a semicolon, and pass an empty `Value` as it is; they win over the
  variable files
- `SbomMarkInputSbom` items (default: none): SBOMs of other tools to merge, such as the manifest of vendored code;
  `Include` is the file, relative to the project folder, `Role` the role of its root (`contained` by default) and
  `Scope` the scope of a dependency role (see
  *Vendored Code, Toolchains and Variables*)
- `SbomMarkConclude` items (default: none): the reviewed license conclusion of one package (see
  *Reviewed License Conclusions*); `Include` is the package id, the metadata are `Version` (a version or a NuGet version
  range; a bare version means exactly that version), `Declared`, `License` and `Reason`
- `SbomMarkWaive` items (default: none): the waiver of one conformance finding of one component, recorded in the SBOMs
  (topic `waivers` of `sbommark help`); `Include` is the component (a package id that names exactly one component,
  `subject`, the id of a decoration component or `purl:` and a package URL), and the `Component` metadata replaces it
  when it is set; the metadata are `Rule` (for example `SBM7001`), `Reason` (both required), `ReviewedBy` and `Until`
  (the last day, `yyyy-MM-dd`, UTC, inclusive)

Each failed conformance rule is one build warning with its `SBM7xxx` code, naming the number of affected components (the
default `SbomMarkConformanceVerbose=true`; `false` keeps the summary line of each profile only); the
build still succeeds, unless the project promotes a code with `WarningsAsErrors` or `-warnaserror` or sets
`SbomMarkConformanceFailOn`; the property
`TreatWarningsAsErrors` does not promote conformance findings, and `sbommark check --fail-on` is the gate of a pipeline
(see the chapter *Migrating to SbomMark*). A profile name that is not known fails the pack
(SBM7306). The decoration files, the variable files and the input SBOMs are inputs of the incremental build, so changing
one or a variable regenerates the SBOMs, and an invalid file fails the pack with its `SBM30xx` or `SBM40xx` code.

The report and the notices are generated from the SBOM, so they are written by `dotnet pack`, after the package; a
documentation build that includes them runs after the pack. The notices cover every redistributed component and name no
version, so a dependency update cannot make them stale, and they carry the text of each license exception of a `WITH`
expression next to the license texts (see *Dependency Report and Notices*). Several packages from one project give one
report, from the
package that is named after the project (otherwise the first). The same properties work in a `Directory.Build.props`.

Projects of one repository that bundle each other (a tool that ships an internal library and a published library, for
example) list the published ones in `SbomMarkPublishedProjects`: a bundled project that is published keeps its package
identity (`pkg:nuget/...`) in the SBOM of the tool, an internal one becomes a first-party component, and every shipped
binary is recorded under the component that brought it. The list is not required for a valid SBOM. Without it a bundled
first-party project is `pkg:generic/{name}@{release version}`, the pack still succeeds and `ntia-2021` is clean, but a
vulnerability or inventory tool cannot match the component to the package on nuget.org, and the conformance profile
prints `SBM7205` and `SBM7209` for it (it has no file name and no executable, archive or structured property) unless it
ships its own assembly (see *Bundled Project Components*). List the siblings that are published to get `pkg:nuget`.
Leave the list out for a library that is never published. A library that merely references a published sibling gets its
`pkg:nuget` purl from the nuspec of the sibling without the list; only a *bundled* project needs it.

A package that ships the output of a project without a reference to its assembly (a task package that bundles a tool
under `tools/`, with a project reference that only orders the build) has no restore graph for it. Name the restore data
of that project, with the target framework that the package ships, and mark it as bundled:

```xml
<ItemGroup>
  <SbomMarkAssetsFile Include="..\My.Tool\obj\project.assets.json" TargetFramework="net10.0" Bundled="true" />
</ItemGroup>
```

The tool, the libraries that it references and the packages of both then become components of the package, each with
the files that it ships; list the published ones in `SbomMarkPublishedProjects`. The project that the file belongs to
must have been restored before the pack.

### Bundled Project Components

A project of the same build that ships in the package (a `ProjectReference` that the package bundles, published in the
same release or not, or a bundled tool) is the build's own component, so the SBOM states what the build knows about it
instead of leaving the BSI findings `SBM7206` (no statement of completeness) and `SBM7208` (no SHA-512 of the deployable
form):

- **Completeness.** Its dependencies are `complete` on the basis of the restore graph, and its contents are `complete`
  on the basis of the payload: the files of the project are those that the build attributed to it (its assembly, the
  documentation, the symbols, the manifests and its satellite assemblies in the culture folders next to the assembly),
  and every other binary is owned by another
  component or reported (`SBM3016`). The claim is decided on the final graph, after the plugins and the decorations,
  with the rule that the SBOMs of *Embedded SBOMs of Dependencies* use: a decoration that adds a dependency, a component
  or a file to the project, or a plugin that gives it a dependency, drops the claim for that list (the component stays
  `unknown`), and a decoration that states `dependencies-complete` (true or false) wins.
- **Hashes.** Its deployable form is the assembly that the package ships: the one `.dll` that has the name of one of its
  assemblies, or identical copies of it (the same assembly in the folder of each target framework of a tool). The
  component carries every hash of that file (SHA-1, SHA-256 and SHA-512 in CycloneDX `hashes` and SPDX `checksums`), its
  file name (`Contoso.Core.dll`) and the classification of the assembly. The hash of the sibling `.nupkg` is not used:
  that package is built separately and may not exist yet. When the copies differ (a library that is built separately
  for each target framework) no single hash describes it, so it has none and `SBM7208` stays for it. The documentation,
  the symbols, the satellite assemblies and the apphost keep their own hashes as files.
- **Provenance.** Two properties say where the statements come from: `sbommark:completenessSource` with the value
  `build` (written when the build's statement was applied to the component) and `sbommark:hashSource` with the value
  `payload` (the hashes are those of the file in the package). `sbommark:provenance=built-from-source` stays the
  identity of the first-party component. They are CycloneDX properties and `name=value` lines of the SPDX package
  comment.

| Property | Value | Written when |
| :------- | :---- | :----------- |
| `sbommark:completenessSource` | `build` | a statement of the build was applied |
| `sbommark:hashSource` | `payload` | the hashes are those of the assembly |

Nothing changes for a third-party package (its contents stay `unknown` unless its own SBOM or a decoration states them,
so `SBM7206` still names for example `YamlDotNet`), a packable sibling that is a NuGet dependency, a project reference
that ships nothing (a build-only reference is not a component), or the statements that an embedded SBOM makes. A folder
or an installer gives the first-party projects of its `*.deps.json` files the same statements and hashes.

`sbommark check` of the written package lists a bundled project under `SBM7213` (it has a hash and no distribution
address), because a property of a loaded document is not trusted, while the pack log does not; see the notes on
`SBM7213` in *From Microsoft.Sbom.Targets*.

**Change in 0.1.4**: a bundled project of the build, published or internal, states complete dependencies and contents
and carries the hashes of its assembly, with the two properties above. The SBOM of every package that bundles a sibling
project changes when it is generated again (the project's file name, classification, hashes, compositions and satellite
assemblies), and listing a sibling in `SbomMarkPublishedProjects` no longer costs `SBM7208`. `SBM7206` and `SBM7208` no
longer name the bundled library of a tool package; they still name the packages of third parties and the project whose
per-framework copies differ. SbomMark's own MSBuild package is an example: the tool and the core library are no longer
findings, and the tool package no longer names the core library for `SBM7206`, but it keeps `SBM7208` for it because the
core library is built once per target framework.

### Licenses of Sibling Projects

A project of the same build that your package depends on or bundles has a license of its own, which can differ from the
license of the package (a code library under MIT next to a library whose data has other licenses). The SBOM states the
license of the project, never the license of the package, for a project that is published in the same release: a
packable sibling that becomes a package dependency, and a bundled project that you list in `SbomMarkPublishedProjects`.

- **The MSBuild extension reads it from the project.** The pack evaluates the projects of the restore graph (without
  restoring or building them, and whether or not they use SbomMark): the project that you reference, the projects that
  it references, and the project that a bound `SbomMarkAssetsFile` belongs to. It takes the `PackageLicenseExpression`,
  or the text of the file that `PackageLicenseFile` names (the `None` or `Content` item that packs it, or a file of that
  name in the project folder). An expression is declared and, as for your own package, concluded as a first-party
  license; a license file becomes a `LicenseRef-sbommark-...` with its text and is not concluded until you review it
  with an `SbomMarkConclude` item, as for a package with a license file. The license files are inputs of the incremental
  build, so a changed license regenerates the SBOMs.
- **A published sibling with no license of its own has none in the SBOM.** The license is `NOASSERTION` and the
  warning `SBM3004` names the project, which is better than a wrong license. Declare the license in the project, or
  conclude it with an `SbomMarkConclude` item or a decoration override. This is the change that a repository sees whose
  sibling projects declare no license and whose SBOMs used to repeat the license of the package.
- **An internal project that is published nowhere else keeps the license of the package.** It is part of the package, so
  it is licensed with it, unless its own project declares a license.
- **A sibling that you consume as a restored package** (a feed that the same run built) has the license of its own
  nuspec, as every package does. Its *concluded* license follows the rule below.
- **The tool and the library.** `sbommark generate --project-license "name=<id>[&alias=<name>]&license=<spdx>"` (or
  `...&file=<path>`; repeatable, percent-encoded) states it yourself, and `SbomGenerationOptions.ProjectLicenses` takes
  `SbomProjectLicense` objects (`Name`, optional `Alias`, and exactly one of `License` and `LicenseFile`). The name is
  the package id of the project, or its project name; the alias is another name of the same project (its project file
  name). An entry that has no name, or neither or both of a license and a file, is an argument error.

**The sibling concludes its own license.** A sibling that has a license file is never concluded by the build (a
license that needs a review is not guessed), so the SBOM of the package that bundles or depends on it used to show it
with no concluded license, and the BSI profile reported `SBM7207`. The sibling already concludes its own license in
its own SBOM, in an override of its own decoration:

```yaml
schema: sbommark-decoration/1
overrides:
  - match: { name: Contoso.Data }
    concluded-license: "MIT AND CC-BY-4.0"
```

SbomMark carries that conclusion into the SBOM of every package that references the sibling, with the provenance
`decoration` and the component property `sbommark:concludedSource=sibling-decoration`, so you no longer need an override
of your own for each sibling (the override that was keyed on the `LicenseRef-sbommark-...` hash of its license file,
which changes with every edit of the file, can go).

- **Where it is read.** The MSBuild extension reads the `SbomMarkDecorationFile`, `SbomMarkVariableFile`,
  `SbomMarkDecorationVariables` and `SbomMarkDecorationVariable` of the sibling project (the sibling need not use
  SbomMark: the properties are read from its project file) and the tool loads the decoration with the variables of the
  sibling. Only the overrides that name the sibling and set `concluded-license` are read, as the SBOM of the sibling
  would: the last matching override wins, and `NOASSERTION` clears the conclusion. Nothing else of that decoration
  reaches your SBOM (its added components stay in the sibling's own SBOM). A sibling that declares no license, or that
  no override concludes, keeps what it had: an expression concluded as first-party, a license file not concluded. The
  files and variables are inputs of the incremental build, so a changed conclusion regenerates the SBOMs. A decoration
  that cannot be loaded is an error that names the file (the sibling's own pack would fail on it too).
- **`SbomMarkConclude` items conclude the dependencies of a sibling, never the sibling itself** (naming the package that
  you build is `SBM3047`), so a sibling's own conclusion is always its decoration.
- **A `LicenseRef-` in the conclusion** is carried only when its text is known: the text of the sibling's own license
  file, or the `license-text` of a component of the same decoration. A reference without a text means that the
  conclusion is not carried, silently; the sibling then keeps what it had, and `SBM7207` still shows it.
- **Your own conclusion wins.** The order is: the conclusion carried from the sibling, then your `SbomMarkConclude`
  item, then your decoration. Either of yours replaces the carried one and removes the property, so an override that you
  already have keeps working; it only becomes unnecessary.
- **A sibling that you consume as a restored package** from a feed that the same run built carries its embedded SBOM,
  which holds its own conclusion for its own root. List the package in `SbomMarkPublishedProjects` (the setting that
  names the projects that are published in the same release) and the package takes the concluded license and the
  provenance of the root of its own SBOM, with `sbommark:concludedSource=embedded-sbom`. A package that you do not list
  is a third party: the concluded license of its SBOM is never copied.
- **In the library**, `SbomProjectLicense.Decorations` takes the decorations of the project, loaded with the
  variables of the project (`SbomDecoration.LoadVariables` and `SbomDecoration.Load(path, variables)`); on the command
  line the parts `&decoration=<path>`, `&variable-file=<path>` and `&variable=<name>%3D<value>` of `--project-license`
  (each repeatable) give them.

**Change in 0.1.5**: before it, every project of the build took the license of the package that was built, so a
published sibling with another license was described with a wrong one. The supplier, the homepage and the source
repository of a project component still come from the package that is built.

**Fixed in 0.1.6**: a published sibling also carries its own concluded license, from its own decoration, as described
above.

## Reviewed License Conclusions

BSI TR-03183-2 asks for the distribution license of every shipped component (`SBM7207`), which SPDX calls the concluded
license and CycloneDX `acknowledgement: concluded`: the license that the SBOM creator has concluded after analyzing the
package. SbomMark never invents it. When you have reviewed a package (its nuspec license expression and its license
file), state the result with an `SbomMarkConclude` item and the reason:

```xml
<ItemGroup>
  <SbomMarkConclude Include="YamlDotNet" Version="[18.0.0, 19.0.0)" Declared="MIT"
                    License="MIT" Reason="nuspec MIT expression and LICENSE file (MIT text) reviewed 2026-12-13" />
</ItemGroup>
```

This is the recommended pattern: the review covers a major-version range, and the `Declared` guard makes it end by
itself if the package changes the license it declares. The attributes are:

- `Include`: the package id; letter case is ignored.
- `Version` (optional): which versions were reviewed. Without it the item covers every resolved version of the package
  (several target frameworks can resolve more than one). With it, the item covers the versions that it names, in NuGet
  version-range notation (see *Version Ranges* below). **A bare version means exactly that version.**
- `Declared` (optional): the SPDX expression that the package declared when you reviewed it (see *The Declared
  Guard* below). Without it, the item does not look at what the package declares.
- `License` (required): an SPDX license expression such as `MIT` or `Apache-2.0 OR MIT`. A `LicenseRef-` is refused,
  because it needs license text: use a decoration for that. It is independent of `Declared`: a review may conclude
  `Apache-2.0 AND BSD-3-Clause` for a package that declares `Apache-2.0`.
- `Reason` (required, not empty): what you reviewed. Line breaks, other control characters and runs of white space
  become one space; a reason of nothing but those is missing (`SBM3048`).

The component then has the concluded license with the provenance `review` (`sbommark:licenseProvenance`), the reason
(`sbommark:licenseReason`) and, when the item has `Declared`, the declared license that was reviewed
(`sbommark:licenseReviewedDeclared`), so that an auditor sees what the review was based on. In CycloneDX the license is
`acknowledgement: concluded` and the properties are component properties; in SPDX it is `licenseConcluded`, the reason
is the sentence "Concluded license reviewed by the SBOM creator: ..." in `licenseComments`, which is where SPDX 2.3
(7.13) says that an explanation SHOULD be given when the concluded license differs from the declared one, and the
properties are lines of the package `comment`. The conclusion is applied even when it differs from the declared license:
a review may find that the declared license is wrong, and the reason says why. The item applies to the NuGet components
of the SBOM except the package itself, in a package, a folder or an installer, and the same item is available to the
tool as
`--conclude-license "id=Example.Library&version=%5B2.0.0%2C%203.0.0%29&declared=MIT&license=MIT&reason=Reviewed%20the%20license%20file"`
(every value percent-encoded) and to the library as `SbomGenerationOptions.LicenseConclusions` (a list of
`SbomLicenseConclusion`).

### Conclusions That Combine Licenses

A review may conclude that several licenses apply, such as `Apache-2.0 AND BSD-3-Clause` for a package that declares
`Apache-2.0`. CycloneDX 1.6 allows either one `expression` or a list of license objects in `licenses`, so SbomMark
writes a conjunction of license identifiers as license objects: the declared license (`acknowledgement: declared`)
and each concluded identifier (`acknowledgement: concluded`, with the provenance `review`). The declared license stays
in the document, so `SBM7214` has nothing to report, and `SBM2003` does not occur: do not suppress it for such
conclusions. An identifier that is both declared and concluded appears twice, once with each acknowledgement. SbomMark
reads the objects back as the `AND` of the concluded identifiers and the declared ones, so `check` and `verify` see
what the build saw. SPDX has separate `licenseDeclared` and `licenseConcluded` fields and is not affected.

Only a conjunction of identifiers (`AND`, without `WITH` exceptions or `+`) can be written this way. A conclusion with
`OR`, or with an exception, is written as one concluded `expression` and the declared license is left out of the
CycloneDX document with the warning `SBM2003` (the SPDX SBOM keeps both). For such a conclusion, accept the warning
with `WarningsNotAsErrors` if you build with `TreatWarningsAsErrors`.

### Version Ranges

A license usually changes with a major version, so a review of a major-version range stays valid across the routine
updates that a dependency bot makes, and ends when the next major version arrives and has to be reviewed again.
`Version` accepts NuGet's version-range notation:

| `Version` | Versions covered |
| --- | --- |
| `[1.0.0, 2.0.0)` | 1.0.0 up to, but not including, 2.0.0 |
| `[1.0,)` | 1.0 and every later version |
| `(,2.0]` | every version up to and including 2.0 |
| `[1.2.3]` | exactly 1.2.3 |
| `1.2.3` | exactly 1.2.3 (a bare version) |

> **A bare version means exactly that version.** This deliberately differs from NuGet, where `1.2.3` in a version
> range means "1.2.3 or higher". A review of one version must not silently extend to every later one; write
> `[1.2.3,)` for "or higher".

Versions are compared as NuGet compares them: `1.0` equals `1.0.0`, build metadata is ignored, and a pre-release sorts
before its release, so `2.0.0-beta` is inside `[1.0.0, 2.0.0)`. To leave the pre-releases of the next major version out,
end the range with its lowest pre-release: `[1.0.0, 2.0.0-0)`. The syntax is checked strictly, and a mistake is
`SBM3048` and not a guess: a floating `*`, a range without a bound (`(,)`), an inclusive bracket next to a missing bound
(`[,2.0]`), a lower bound above the upper bound, a range that holds no version, text after the closing bracket, and
more than two bounds are errors. Two ranges of one package must not share a version, because the winner would depend on
the order of the items; an exact version inside a range is allowed and wins, and a range wins over an item without
`Version`. The winner of a component is chosen first, among the items whose `Version` matches it: if the winner has a
`Declared` license that the package no longer declares, nothing is applied to that component (`SBM3049`) and it does
not fall back to a less specific item; an item whose `Version` does not match the component is not a candidate, so the
next less specific item that matches applies as usual.

### The Declared Guard

Licenses do change in minor versions too (the license changes of Elasticsearch 7.11 and Terraform 1.6 are well-known
examples), and a range that covers them would conclude a license that nobody reviewed. `Declared` closes that gap: the
item is applied to a component only when the license that the package declares in its metadata, before any
decoration, is the same SPDX expression as `Declared`. The comparison ignores white space, the letter case of license
identifiers and operators, and redundant parentheses (`(MIT)` equals `mit`); it does not ignore the order of the
operands (`MIT OR Apache-2.0` differs from `Apache-2.0 OR MIT`), because when in doubt two licenses are different. If
the declared license differs, or the package declares no license expression, the item is **not** applied to that
component and `SBM3049` says what changed ("declared license changed since review: was X, now Y"); the package then
has to be reviewed again. The other components of a range, whose declared license is still the reviewed one, are
concluded. `Declared` may name a `LicenseRef-` that a package with a license file declares (the identifier holds the
hash of the license text, so a changed text is a change).

The conclusion of a component comes from the first source of this list that has one:

1. a decoration (`concluded-license`, see *Decoration*), which also removes the reason of a reviewed conclusion that it
   replaces;
2. an `SbomMarkConclude` item;
3. the license table of SbomMark (for a license URL that it knows);
4. `SbomMarkConcludeFromDeclared`, the copy of the declared license;
5. none: `NOASSERTION`, which is `SBM7207` for a component that ships.

Choose between the two ways to conclude with the evidence in mind. `SbomMarkConcludeFromDeclared` says that you
redistribute all your dependencies under their declared licenses: that is a policy that you assert for the whole
project, and the provenance `declared-copy` records that nobody reviewed the package. A reviewed item says that a
person looked at this package, and keeps the reason. Do not conclude a license that you have not reviewed, in
particular for a package that names only a license URL or none, for a `LicenseRef` without text, for conflicting
notices or for embedded third-party code; keep a dual license (`A OR B`) as it is unless a choice was made.

The checks are strict, because a stale review misleads:

- `SBM3046` (warning): the item names a version or a version range that the dependency graph does not resolve (the
  message lists the resolved ones, and says "outside the reviewed version range" for a range). The item is not applied,
  and the package has to be reviewed again at its new version.
- `SBM3047` (warning): the package is not in the dependency graph, for example after it was removed. A
  `Directory.Build.props` that lists reviews for several projects gives `SBM3047` in each project that does not use a
  package, so list the items in the project that uses it.
- `SBM3048` (error): the item has no package id, no `License` or no `Reason`, the license is not an SPDX expression or
  is a `LicenseRef-`, `Declared` is not an SPDX expression, `Version` is neither a package version nor a valid version
  range, the same package id and version (range) is listed twice, or two version ranges of one package overlap. The
  pack fails before anything is generated.
- `SBM3049` (warning): the package no longer declares the license in `Declared`, so the item was not applied to that
  component (see *The Declared Guard*).

Under `TreatWarningsAsErrors` the warnings `SBM3046`, `SBM3047` and `SBM3049` fail the pack like the other generation
warnings (see *From Microsoft.Sbom.Targets*); `NoWarn` and `WarningsNotAsErrors` work for single codes. In a repository
where Dependabot or another bot bumps packages, a stale review should be a visible warning in the pull request, not a
failed bump, so we recommend keeping the two codes that a bump can cause as warnings:

```xml
<PropertyGroup>
  <WarningsNotAsErrors>$(WarningsNotAsErrors);SBM3046;SBM3049</WarningsNotAsErrors>
</PropertyGroup>
```

This is a recommendation, not a default: without it the build stays strict, and a repository that wants every review to
be current at every build keeps that. A reviewer must then read the warnings of the pull request.

Because a reviewed conclusion resolves the license, it also resolves `SBM3004` for a package with a license URL or no
license information. The items are part of the settings of the generation, so changing one regenerates the SBOMs. Do not
put a condition on `TargetFramework` on an item of a multi-targeted project: the outer build, in which the pack runs,
does not see it; an item without `Version` covers every framework. The usual escaping rules of MSBuild apply to the
attribute values.

## WiX Installers

A WiX project (`WixToolset.Sdk`, version 5 or 6) that references the package gets SBOMs next to the `.msi` that it
builds, written after the MSI is bound from its administrative image (see *SBOMs of an Installer*):

```xml
<PropertyGroup>
  <SbomMarkMsiVersion>1.2.3</SbomMarkMsiVersion>
  <SbomMarkMsiPayloadDirectory>$(PublishDir)</SbomMarkMsiPayloadDirectory>
  <SbomMarkSupplier>My Company</SbomMarkSupplier>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="DemaConsulting.SbomMark.MSBuild" Version="..." PrivateAssets="all" />
</ItemGroup>
```

- `SbomMarkMsiName` (default: `OutputName`) and `SbomMarkMsiVersion` (default: `Version`) name the subject; a missing
  version is `SBM5013`
- `SbomMarkMsiPayloadDirectory` (default: none): the folder that the installer harvests its files from; the stand-in
  for the administrative image where none can be made (fallback evidence, `SBM3022`). Without it, a build on another
  operating system than Windows writes no SBOM and warns (`SBM5012`)
- `SbomMarkMsiInstallSboms` (default: `false`): also writes SBOMs of the payload before the installer is bound and
  defines `SbomMarkSbomDirectory` for the WiX source, which includes them with
  `<Files Include="$(var.SbomMarkSbomDirectory)\*" />` into a folder such as `_manifest`. They describe the payload
  files that the installer is built to install and cannot list themselves; the SBOMs next to the MSI are the authority
- `SbomMarkMsiSubjectKind` (default: `application`); the other `SbomMark*` properties of the package hook (formats,
  supplier, timestamp, decoration, conformance) apply too
- `SbomMarkOutputName` (default: none, so the SBOMs are named after the installer): the file name pattern of the
  sidecar SBOMs next to the MSI and of the payload SBOMs (see *File Names of the SBOMs*); `{subject}` and `{version}`
  are `SbomMarkMsiName` and `SbomMarkMsiVersion`, and `{rid}` is `SbomMarkMsiAssetsRuntimeIdentifier`. With a pattern
  the files are not predicted as outputs: a stamp file and the list of the files that the tool wrote, both in the
  intermediate folder, stand in for them, so that a deleted SBOM file is written again
- `SbomMarkMsiAssetsFile` (default: none): the `project.assets.json` of the project that the payload was published from,
  relative to the WiX project, for example `..\App\obj\project.assets.json`. Its restore graph adds the licenses,
  suppliers, scopes and dependencies of the packages to the SBOMs of the installer (see *The Restore Graph of a Folder
  or an Installer*). SbomMark does not look for the assets file of a harvested project: name it. A file with several
  targets (a multi-targeting application, or a publish for a runtime identifier) needs
  `SbomMarkMsiAssetsTargetFramework` and, for a runtime-specific publish, `SbomMarkMsiAssetsRuntimeIdentifier`;
  `SbomMarkMsiPackageFolders` adds package folders to those of NuGet

Sign the MSI after the build. A build of an installer needs the .NET 10 runtime for the tool, as a package build does.

## Visual C++ and Other Non-SDK Projects

A project that is not SDK-style has no `dotnet pack`: a Visual C++ project (`vcxproj`) builds an executable or a
library, and the packages that it links come from a `packages.config`. Install the extension as a package of that
`packages.config` (it is a development dependency, so NuGet records `developmentDependency="true"`, and the SBOM lists
it as a build-time component), and the build writes the SBOMs of the output folder after `Build`:

```xml
<!-- packages.config -->
<package id="DemaConsulting.SbomMark.MSBuild" version="x.y.z" targetFramework="native" developmentDependency="true" />
```

```xml
<!-- the .vcxproj, or a Directory.Build.props above it -->
<PropertyGroup>
  <SbomMarkSubjectVersion>1.2.3</SbomMarkSubjectVersion>
  <SbomMarkSupplier>My Company</SbomMarkSupplier>
</PropertyGroup>
```

The hook is on when SbomMark is enabled, the project is not SDK-style and not a WiX project, and a `packages.config`
sits in the project folder (or `SbomMarkPackagesConfig` names files), or the project uses `PackageReference` and has
been restored (see *Native Projects with PackageReference* below); there is no second switch. It describes the output
folder as `sbommark generate --folder` does (see *SBOMs of a Firmware Application*):
the files that the build wrote are the subject, attributed by the name of the project, and the packages of
`packages.config` are its dependencies, with their linkage inferred from their content.

- `SbomMarkPackagesConfigSbom` (default: `true`): `false` turns the hook off (`SbomMarkEnabled` and `GenerateSBOM` do
  too)
- `SbomMarkPackagesConfig` (default: the `packages.config` of the project folder): the files to read, separated by
  semicolons and relative to the project folder; naming files turns the hook on for a project that has none beside it
- `SbomMarkPackagesDirectory` (default: found by the tool): the folder of the installed packages; the tool looks at the
  `repositoryPath` of `nuget.config`, the `packages` folder of the solution, and the `packages` folder beside the file
  and the one beside its folder, without using `SolutionDir` (see the rules of the firmware section)
- `SbomMarkPayloadDirectory` (default: `OutDir`): the folder to describe. When projects share one output folder (a
  solution-wide `$(SolutionDir)$(Configuration)\`), the binaries of the others are not attributed and give `SBM3016`;
  give each project its own `OutDir` or set this property
- `SbomMarkSubjectName` (default: `TargetName`, then `ProjectName`) and `SbomMarkSubjectVersion` (default: `Version`): a
  Visual C++ project has no version of its own, so one of them must be set; a missing version is `SBM5013`
- `SbomMarkSubjectKind` (default: `application` for `ConfigurationType` `Application`, `library` for `DynamicLibrary`
  and `StaticLibrary`); use `firmware` for a firmware image
- `SbomMarkSidecarDirectory` (default: `$(IntDir)sbommark\`): the folder of the SBOMs, never inside the folder that they
  describe, because the next build would hash them. A single-project solution often has one folder for `OutDir` and
  `IntDir`; the default then moves to `obj\sbommark\{Configuration}\{Platform}\` of the project, and a folder that you
  name inside the output folder is the error `SBM5014`. An installer project harvests the SBOMs from this folder
- `SbomMarkOutputName` (default: none): the file name pattern of the SBOMs in the sidecar folder, as for the pack hook
  (`{subject}` is `SbomMarkSubjectName`, `{version}` is `SbomMarkSubjectVersion`; a C++ project has no runtime
  identifier, so `{rid}` is an error there). With a pattern the files are not predicted as outputs: the list of the
  files that the tool wrote stands in for them, so the hook runs when an input or the settings changed, or when one of
  those files is missing
- `SbomMarkRecordBuildTools` (default: `false`): records the MSBuild version and the toolset of the build (the
  `VCToolsVersion`, else the `PlatformToolset`, of a C++ project) as build-time components of the subject, from the
  properties of the build, without typing a version. A property that the build does not define records nothing
- the formats, supplier, timestamp, decoration, variable file, input SBOM, report, notices and conformance properties of
  the package hook apply too

The hook runs after `Build` in each configuration with the `OutDir` of that configuration, and is skipped when no file
of the output, no `packages.config`, no setting and no decoration, variable or input SBOM file changed. Like the other
hooks, it runs the tool with the .NET 10 runtime, which a build image for C++ may lack (`SBM5004`: install the runtime
or set `DOTNET_HOST_PATH`). The hook is verified with a stub project that has the shape of a `vcxproj`; the behavior of
a real Visual Studio build (the values of `OutDir`, `IntDir` and `VCToolsVersion`) is confirmed in a pilot, so check the
SBOM of your first build.

Projects that are not built by MSBuild (an IAR or Makefile project, a CMake build) and a hand-written `nuget pack` use
the command line instead: run `sbommark generate --folder` or `--nupkg` as a post-build step (see
*SBOMs of a Firmware Application* and
*SBOMs of a Hand-Packed Package*).

### Native Projects with PackageReference

A Visual C++ project can restore its packages with `PackageReference` instead of `packages.config`. NuGet then writes
`obj/project.assets.json`, with the single target `native,Version=v0.0`, and sets `ProjectAssetsFile`. The hook uses
that file when the project has no `packages.config` evidence (no file in the project folder and no
`SbomMarkPackagesConfig`) and the file exists, so the packages of the restore graph are the dependencies of the output,
with their licenses, scopes and dependencies and the linkage that their content shows (a static library, headers only):

- `SbomMarkProjectAssets` (default: `true`): `false` turns the automatic use of the assets file off
- `SbomMarkProjectAssetsFile` (default: `ProjectAssetsFile`): another assets file, relative to the project folder
- `SbomMarkAssetsTargetFramework` (default: none): the target of the file when it has several; a native project has one,
  which the tool finds

A direct package that the project does not mark as a development dependency (`PrivateAssets="all"`) ships with the
output, because a native build has no deps file to say so. The hook is verified with a stub that sets
`ProjectAssetsFile` as a restore does; the values of a real Visual Studio build are confirmed in a pilot, so check the
SBOM of your first build. A project that has both files gets the packages of `packages.config` only.

## Migrating from Microsoft.Sbom.Targets

Replace the `PackageReference` of `Microsoft.Sbom.Targets` by the one above; the chapter *Migrating to SbomMark* lists
what to remove, what each property becomes and what changes in the
package.

## Build Order, Signing and Local Feeds

SbomMark embeds after `Pack` and before anything that signs the package, because a signed package is refused with
`SBM5007` (a changed package would invalidate its signature). Sign afterward, for example with `dotnet nuget sign`;
`dotnet nuget verify` then reads the package as usual. Only a NuGet package signature gives the embedded SBOMs
integrity.

A package that is consumed from a local feed before the SBOMs are embedded has a different content hash from the
embedded one. A project with a NuGet lock file (`packages.lock.json`) that restored the earlier package gets the error
`NU1403` for the later one; delete the cached package or the lock entry, or restore only the final package.

Every diagnostic reaches the build log as a warning or an error with its code, such as `SBM3004`, so `NoWarn`,
`WarningsAsErrors` and `-warnaserror:SBM3004` work, and so does `TreatWarningsAsErrors` for the generation and packaging
warnings (`SBM1xxx` to `SBM6xxx`): with it they are errors, except the codes in `WarningsNotAsErrors` or `NoWarn`. The
conformance findings (`SBM7xxx`) are not promoted by `TreatWarningsAsErrors`; name a code in `WarningsAsErrors` to gate
it, or gate the package with `sbommark check --fail-on`.

# Migrating to SbomMark

SbomMark replaces the tools that most .NET projects use today to make an SBOM: the `Microsoft.Sbom.Targets` package (or
the `sbom-tool` command), and the SpdxTool workflows that enhance its output. This chapter takes you from either
starting point, or from nothing, to SBOMs that SbomMark writes and checks.

| You have today | Read the section |
| ------------------------------------------------ | ------------------------------------------------------ |
| `Microsoft.Sbom.Targets` in a project file | *From Microsoft.Sbom.Targets* |
| `sbom-tool` and an SpdxTool workflow | *From SpdxTool Workflows* |
| No SBOM yet | *Starting a New Project* |

All three end the same way: the package carries a CycloneDX 1.6 and an SPDX 2.3 SBOM (two formats of the same model),
`sbommark verify` checks that they describe its files, and `sbommark check` evaluates them against the conformance
profiles that you need. `verify` and `extract` apply to a package; the SBOMs that `generate --folder` or `--msi` write
are standalone files, and `check` and `report` work on those as well.

## From Microsoft.Sbom.Targets

**1. Swap the package reference.** Remove `Microsoft.Sbom.Targets` and add the SbomMark extension (see the chapter
*MSBuild Extension*):

```xml
<ItemGroup>
  <!-- <PackageReference Include="Microsoft.Sbom.Targets" Version="..." PrivateAssets="all" /> -->
  <PackageReference Include="DemaConsulting.SbomMark.MSBuild" Version="x.y.z" PrivateAssets="all" />
</ItemGroup>
```

A project may keep both packages for a while: SbomMark runs after `Microsoft.Sbom.Targets`, keeps its `_manifest/`
entries with the warning `SBM5006`, and warns that two generators are active (`SBM5002`) while `GenerateSBOM` is `true`.
That is a way to compare the two results, not a state to ship in.

**2. Map the properties.** SbomMark reads the properties below, and nothing else of `Microsoft.Sbom.Targets`:

- `GenerateSBOM` set to `true`: remove it. SbomMark generates whenever the package is referenced, while
  `Microsoft.Sbom.Targets` defaults to `false`.
- `GenerateSBOM` set to `false`: still turns SbomMark off for the project, as does `SbomMarkEnabled` set to `false`.
- `SbomGenerationPackageName` and `SbomGenerationPackageVersion`: remove them. The id and the version come from the
  nuspec of the package; a value that differs is the warning `SBM5003`, and the nuspec wins.
- `SbomGenerationPackageSupplier`: becomes `SbomMarkSupplier` (default: the authors); the old name is still read.
- `SbomGenerationNamespaceBaseUri`: becomes `SbomMarkNamespaceBaseUri`; the old name is still read.
- `SBOMPackageName`, `SBOMPackageVersion` and `SBOMPackageSupplier`: these names of the DEMA template were never read
  by `Microsoft.Sbom.Targets`, which is why older SBOMs say `1.0.0` or `0.0.0`, or carry a second, stale root. Delete
  all three (`SBM5011` names each one that remains, and `SBM5003` a version that differs from the nuspec). The
  supplier needs no replacement when it equals the authors of the nuspec, which is the default; otherwise set
  `SbomMarkSupplier` to the bare name, because a value such as `Organization: Contoso Ltd.` loses its `Organization:`
  prefix.
- `SbomGenerationBuildComponentPath` and a target that stages restore graphs into it: remove both (see step 3).
- Any other `SbomGeneration*` property: not read; remove it.

The properties that SbomMark adds (formats, supplier, author, decoration, conformance, report and notices) are listed
in the section *Properties* of the chapter *MSBuild Extension*. A repository that has several packable projects sets
the shared ones once, in a `Directory.Build.props`, for example `SbomMarkSupplier` and
`SbomMarkPublishedProjects` (see step 3). A repository without a `nuget.config` needs one that names the feed of the
extension, such as a local or pre-release feed; leave out `<clear />` when the machine-level sources must stay.

**3. Replace staging targets by bundled assets.** `Microsoft.Sbom.Targets` scans the folder that
`SbomGenerationBuildComponentPath` names, which holds the restore graph of the packed project only. A project that ships
the output of other projects (a tool under `tools/`, an internal library) therefore copies their `project.assets.json`
files into a staging folder with a target of its own, and lists the projects in an item. SbomMark reads the restore
graphs directly, so the staging target goes and the item list becomes one item per project that the package ships
without a reference to it. A project that the packed project references normally (a `ProjectReference` of a library,
or of the libraries that a `PackAsTool` project bundles) needs nothing: its restore graph, its packages and its files
come from the restore graph of the packed project. Only a project that is published into the package without a
reference to its assembly (a task package that ships a tool under `tools/`, with a project reference that only orders
the build) needs the item:

```xml
<!-- Before: a staging target that copies obj/project.assets.json files and sets SbomGenerationBuildComponentPath -->
<ItemGroup>
  <ContosoSbomProject Include="..\Contoso.Tool\Contoso.Tool.csproj" />
</ItemGroup>

<!-- After -->
<ItemGroup>
  <SbomMarkAssetsFile Include="..\Contoso.Tool\obj\project.assets.json" TargetFramework="net10.0" Bundled="true" />
</ItemGroup>
<PropertyGroup>
  <SbomMarkPublishedProjects>Contoso.Core</SbomMarkPublishedProjects>
</PropertyGroup>
```

A `Bundled` project becomes a component of the package, with the packages and projects that it references beneath it and
the files that it ships attributed to them. One such item replaces a whole staging target, however many projects the
bundled tool references, because the restore graph of the tool already holds them. List the projects that are also
published as packages in `SbomMarkPublishedProjects`, so that they keep their package identity and the version of the
package; a repository with more than one published project does this for every one of them, once, in a
`Directory.Build.props`. A bundled project that is not listed is a first-party component with the package URL
`pkg:generic/{name}@{version}` (the version of the release), so that every component has a unique identifier; it is not
looked up in any feed. Without the list the pack still succeeds and `ntia-2021` passes, but the conformance profile
prints `SBM7205` and `SBM7209` for each such component, and a vulnerability or inventory tool cannot match it to its
package.

*When a bundled first-party component has a SHA-512.* The hash of a component is the hash of its deployable form. A
bundled project, whether it is listed in `SbomMarkPublishedProjects` or not, ships in this package, so its deployable
form is its assembly: it gets the SHA-512 (and the SHA-1 and SHA-256) of that assembly when the payload holds one `.dll`
of it, or only identical copies (the same assembly in the folder of each target framework of a tool). It gets none, and
`SBM7208`, when the copies differ, as for a library that is built separately for each target framework, because no
single hash describes it. A published sibling that a package only references (it does not ship the assembly) has its
own package, built separately, so the hash can only come from that package and `SBM7208` names it. The statements
and the properties are described in *Bundled Project Components*. This is the same in the MSBuild extension and in
`sbommark generate`. **Change in 0.1.4**: before it, a bundled project that was listed in `SbomMarkPublishedProjects`
never got the hash of its assembly and always showed `SBM7208`.
A list entry names a project by its project name (for a packable
project the package id, which is what the restore data calls it), by the name of its project file or by its assembly
name. The restore of a CI build often runs before the version is known, so the assets files then say `0.0.0` for the
projects of the repository; the entries of `SbomMarkPublishedProjects` give those projects the version of the release.
The project of the assets file must have been restored before the pack (a restore of the solution does it, and so does a
project reference), and a changed `BaseIntermediateOutputPath` changes the path of the file. A package project that
publishes the tool through the `MSBuild` task and has no `ProjectReference` to it does not restore it: `dotnet restore`
or `dotnet build` of that one project fails with `NETSDK1004` (the assets file of the tool is not found). Restore the
solution first (`dotnet restore Contoso.slnx`, which is what a CI pipeline does), or restore the tool project as well
(`dotnet restore src/Contoso.Tool`) before the package project; a project-level restore of the package project alone
cannot know the tool. The files of the tool need no further setting: the tool owns its assembly, its apphost, its
manifest and its runtime configuration under every name that the project has, which matters when the package id of the
tool differs from its project file name, as it does for most packable tools. Name the target framework that the package
ships (`net10.0`), also for a tool that is built for `net10.0` and `net11.0`. A shipped binary that no component
accounts for is reported as `SBM3016`, which replaces the completeness test that a staging target needed.

**4. Know what changes in the package.**

- **SBOM files**: `_manifest/spdx_2.2/manifest.spdx.json` becomes `_manifest/cyclonedx_1.6/manifest.cdx.json` and
  `_manifest/spdx_2.3/manifest.spdx.json`. They are two formats of the same model, not copies of each other; each is
  deterministic, so the same inputs and time stamp give the same bytes again in the same format. A test or a script
  that parses the SPDX 2.2 path must move to one of the two new paths; element identifiers are generated, so look an
  element up by its package URL or name.
- **Identity**: the name and the version came from properties; SbomMark takes the id and the version from the nuspec,
  always. The stale second root (`1.0.0` or `0.0.0`) of the old SBOM is gone.
- **Dependencies**: component detection read one folder; SbomMark reads the restore graph, the nuspec files and the
  SBOMs that the dependencies carry. A library that depends on native runtime packages lists the packages, not their
  files; a package that ships a native binary has it attributed to the runtime package that holds it, per runtime
  identifier, with the linkage `dynamic`. The targeting packs of the compiler (`Microsoft.NETCore.App.Ref` and its
  kin) are no longer components: they are references of the compilation, not dependencies.
- **Target frameworks**: a multi-targeting library, or a tool with several frameworks, needs no setting. The SBOM lists
  the binary of every framework, and records the framework of each dependency in `sbommark:targetFrameworks`.
- **Content**: every file of the package that is not packaging metadata is listed with its hashes (a packed `api/` tree
  of several hundred files too), and `verify` covers all of them.
- **Build tools**: the SPDX 2.2 file marks no package as build-time; SbomMark gives them the scope `build`, written as
  `BUILD_TOOL_OF` in SPDX, and can leave build-time packages out. The extension itself is such a package. A subject
  therefore has `dependsOn` edges to build-time packages that its nuspec does not declare: they carry the scope
  `excluded`, and a consumer must honor the scope.
- **Release files**: SbomMark writes no `.sha256` sidecar; `extract` records the SHA-512 of the package.

A consumer that reads the SPDX 2.2 file by its path must read `_manifest/spdx_2.3/manifest.spdx.json` or the CycloneDX
file instead. SbomMark itself still reads the SPDX 2.2 SBOM that a dependency carries (see the section *Embedded SBOMs
of Dependencies*), so a package that has not migrated yet loses
nothing in yours.

**5. Verify and change the pipeline.** Pack as before; SbomMark embeds after `Pack` and before the signature (a signed
package is refused, `SBM5007`). Then check the result in the pipeline, and extract the sidecar files from the signed
package for the release:

```bash
dotnet pack -c Release -o artifacts
sbommark verify artifacts/Contoso.Platform.1.2.3.nupkg
sbommark check artifacts/Contoso.Platform.1.2.3.nupkg --profile bsi-tr-03183-2 --profile ntia-2021
dotnet nuget sign artifacts/Contoso.Platform.1.2.3.nupkg --certificate-path cert.pfx
sbommark extract artifacts/Contoso.Platform.1.2.3.nupkg --output release
```

`verify` fails with `SBM6002` to `SBM6005` when the package and its SBOMs disagree, which is the check that a bundled
project was not forgotten. Conformance findings are warnings during the pack (`SbomMarkConformance`), and `check` turns
them into a gate with `--fail-on`. A step that ran `sbom-tool generate` or read `_manifest/spdx_2.2` can go. Delete a
cached copy of an earlier package if a lock file reports `NU1403` (see the section *Build Order, Signing and Local
Feeds*). The pipeline that packs after a separate build (`dotnet build`, then `dotnet pack --no-build`) needs no change,
and a multi-targeting library must have every target framework built before the pack (`NU5026` otherwise), not only the
frameworks that the project referencing it needs.

A package that a pipeline step **changes after `dotnet pack`** (a prune of unused runtime folders, a repack, a signature
that changes the layout) no longer matches the SBOMs that the pack embedded: `sbommark verify` fails with `SBM6004`
for the files that the SBOM lists and the package does not contain. Embed after the last change. Either move the change
before the pack (exclude the files in the project, so that the extension sees the final content), or run
`sbommark generate --nupkg <package> --embed` again after the last change; it replaces the embedded SBOMs without a
warning. The command needs everything that the extension knew: the `--assets` file of the project (for a `PackAsTool`
project `obj/project.assets.json` with the shipped target framework, `;tfm=net10.0`), and every `SbomMark*` property of
the project repeated as an option (`--supplier`, `--published-project`, `--decoration`, and the others in the section
*Generate SBOMs*). For a tool package that bundles its libraries through project references, with a decoration file and
the published siblings, the whole re-embedding step of a CI pipeline is one command:

```bash
sbommark generate --nupkg artifacts/Contoso.Tool.$VERSION.nupkg --embed \
  --assets "src/Contoso.Tool/obj/project.assets.json;tfm=net10.0" \
  --decoration src/sbom-decoration.yaml \
  --published-project Contoso.Core --published-project Contoso.Core.Pdf \
  --supplier "Contoso Ltd." --timestamp "$SOURCE_TIMESTAMP"
```

The version of a published project is the version of the package unless an entry says
`--published-project Contoso.Core=1.2.3`; `--timestamp` gives the same time stamp as the pack, so that nothing but the
content differs. Run `verify` after it. A project that is not packed by MSBuild at all, such as a package that is staged
by hand and has nothing to restore, uses the same command as its only step. Hand-staged packages with a `NuspecFile`
project and no restore graph (a repackaged binary) get a cleaner result from the command line than from the extension,
which adds the empty restore graph of the project; the extension works too, but needs `SbomMarkSupplier` and a license
in the nuspec for the license of the subject, because the build cannot know them. Decorate a bundled binary that no
package accounts for (`SBM3016`) with a decoration component, as in the section *A Repackaged Tool*; an override of a
decoration file may also carry `files`, the payload patterns that move to the component that it matches, so that the
files that a merged component ships (for example the assemblies of a wrapper that arrived from an input SBOM) belong to
it and not to the subject.

**Pitfalls of a migration.** Four things that cost time in repositories that migrated early:

- **A comment in a project file cannot contain two hyphens.** XML forbids `--` inside a comment, so the comment
  `<!-- verify with: sbommark check --profile ntia-2021 -->` makes MSBuild reject the whole project (`MSB4025`), not
  only the comment. Write the option without its dashes, or keep the command line in the pipeline file or the
  README, and when you comment out an element that holds `--`, delete it instead.
- **The old property blocks can be deleted.** A block of `SBOMPackageName`, `SBOMPackageVersion`,
  `SBOMPackageSupplier`, `SbomGeneration*` and `GenerateSBOM` properties (in a project file, a `Directory.Build.props`
  or a template) has no replacement beyond the ones that step 2 names: delete the block as a whole. Keep only
  `GenerateSBOM` set to `false` where a project must not get SBOMs.
- **Two packages whose ids are prefixes of each other need exact names.** A repository that packs
  `DemaConsulting.TextLint` and `DemaConsulting.TextLint.Tool` has the files `DemaConsulting.TextLint.1.2.3.nupkg` and
  `DemaConsulting.TextLint.Tool.1.2.3.nupkg`, so the pattern `artifacts/DemaConsulting.TextLint.*.nupkg` selects both,
  and a `verify`, a `check` or a FileAssert rule written for one fails or passes for the wrong package. Iterate over the
  packages and let each one be checked as itself, or use the exact file name; where only a glob is possible, let a
  digit follow the id, which only the version starts with:

  ```bash
  # Every package of the build, each checked as itself
  for package in artifacts/*.nupkg; do
    sbommark verify "$package"
    sbommark check "$package" --profile bsi-tr-03183-2
  done

  # One package by its exact name, or by a glob that the other id cannot match
  sbommark verify "artifacts/DemaConsulting.TextLint.$VERSION.nupkg"
  ls artifacts/DemaConsulting.TextLint.[0-9]*.nupkg
  ```

  The pattern `artifacts/*.nupkg` does not select the `.snupkg` symbol packages, which carry no SBOMs.
- **A product that is its own checker evidences itself with the new build.** When FileAssert is the product of the
  repository, the FileAssert of the tool manifest (`.config/dotnet-tools.json`) is the previous release, and the
  assertions about the freshly packed package must run with the one that was just built. Install the new tool from the
  build output, for example `dotnet tool install DemaConsulting.FileAssert --version $VERSION --add-source artifacts
  --tool-path .tools`, and run `.tools/fileassert` for the package that carries the SBOMs of SbomMark, so that the
  evidence describes the artifact that is released and not its predecessor.

**Warnings of the first pack.** The default conformance profile (`SbomMarkConformance`, `bsi-tr-03183-2`) prints a
handful of warnings on the first pack of a project that used to build silently. They are findings about the SBOM, not
about the migration, and none of them fails the pack. The expected ones, in the order that the log prints them:

- `SBM7205`: a first-party component (a project that the build compiled, or a bundled tool) has no file name. A bundled
  project that ships its own assembly has one since 0.1.4 (see *Bundled Project Components*); one that has no assembly
  of its own, or whose copies differ, has none. A published project that you list in `SbomMarkPublishedProjects` has the
  name of its package when it has no assembly hash.
- `SBM7206`: a component does not say whether its dependencies and contents are complete. A bundled project of the
  build states it since 0.1.4 (see *Bundled Project Components*). Every tool pack still shows it for its native and
  third-party components. A library that carries an SBOM of SbomMark and states its own completeness no
  longer causes it (see *Embedded SBOMs of Dependencies*). Otherwise nothing to do, or state it in a decoration.
- `SBM7207`: a third-party component that ships has no concluded (distribution) license. Review the package (its nuspec
  license expression and its license file) and state the result with an `SbomMarkConclude` item and a reason (see
  *Reviewed License Conclusions*); the SBOM then records the provenance `review`. `SbomMarkConcludeFromDeclared` copies
  the declared license of every package at once: a policy assertion that you redistribute your dependencies under their
  declared licenses, and not an independent review, so use it only when that is the policy that you mean.
- `SBM7208`: a component has no SHA-512 of its deployable form: a published sibling that a package only references, or
  a bundled project whose per-framework copies differ (see step 3). `extract` adds the hash of the package for the
  subject.
- `SBM7209`: a first-party component has no executable, archive or structured property. A bundled project that ships its
  own assembly has them since 0.1.4; list a published project in `SbomMarkPublishedProjects` to avoid it otherwise.
- `SBM7212`: a component points at a source host but records no source repository (often a source-only package such
  as `Polyfill`, or a native runtime package). A decoration override with `source` (see *Decoration*), or nothing.
- `SBM7213`: a package from a local or pre-release feed has no distribution URI. Nothing to do; a package from nuget.org
  has one. `check` on the embedded SBOM also names the first-party components that have a hash (see below), which the
  pack log does not.
- `SBM7214`: a component that ships declares no license expression, for example a package that names only a license
  link that SbomMark does not know. A decoration override with `license`, or nothing. A build-time component such as
  `Microsoft.NETCore.Platforms` of a netstandard2.0 project does not ship, so it is not in this list by default.
- `SBM7307` (information, not a warning): the number of components that were not evaluated because they do not ship,
  such as analyzers, SourceLink and the SbomMark extension, with up to five names. They are in the SBOM, only the
  component rules skip them (see *Scope of Delivery*); set `SbomMarkConformanceIncludeExcluded` to `true` to evaluate
  them as well, and expect the `SBM72xx` lists to grow by them.

The pack log and `check` can differ in the count of `SBM7213`, by design (decision D51). The pack evaluates the SBOM
that it has just generated and trusts the provenance of its first-party components (`built-from-source`), which have no
distribution of their own, so it leaves them out; `check` reads an SBOM from a file or a package, where a property
cannot be trusted (any document can carry the property), and counts a first-party component that has a SHA-512 (a
bundled project, published or internal, since 0.1.4 for the published ones) as a component without a distribution URI.
The two inputs differ, so the counts differ; both are correct for what they read. The difference is exactly the
first-party components that the SBOM lists with a hash: gate on `check` for a release, and treat those entries as
expected.

`SBM3004` (a license of a shipped component that could not be resolved) is a generation warning, not a conformance
finding; the same finding for a build-only or development component is the information `SBM3045`. A package
with embedded SBOMs always shows `SBM7208` and `SBM7101` for its subject in `check`, so `extract` the SBOMs before a
check that must be clean. `SBM2008` ("mixed dependency scopes were collapsed") means that one component is both shipped
and build-only in the graph and the SBOM keeps one scope for it; look at that component in the SBOM and check that it
is, or is not, shipped, because a package of that name that only the build uses can hide behind it. To work through the
findings one by one, keep the profile and gate nothing; to leave them for later, set `SbomMarkConformance` to `none` in
the project, or silence single codes with `NoWarn`. A warning is only logged when the SBOMs are generated, so a pack
that is up to date is silent.

A repository that sets `TreatWarningsAsErrors` for its compiler and uses SbomMark therefore meets two generation
warnings in practice. `SBM3016` is a shipped binary that no component accounts for: a tool that a package bundles needs
the `Bundled` assets item of step 3, and any other binary needs a decoration component with `files`. `SBM3004` is a
license of a shipped component that no rule could resolve (a package that names only a license link that SbomMark does
not know, or a project that declares no license): state it in a decoration file, which is applied before the finding is
reported, so a `license` or a `concluded-license` of an override resolves it, for a dependency and for the package
itself. The message of `SBM3004` names the decoration files that are in use, or says that a decoration file
(`SbomMarkDecorationFile`, `--decoration`) is the place to state the license. A decoration file that a
`Directory.Build.props` sets for several projects needs the absolute path
`$(MSBuildThisFileDirectory)sbom-decoration.yaml` (see the property `SbomMarkDecorationFile`), because a relative path
is relative to each project folder:

```yaml
schema: sbommark-decoration/1
overrides:
  - match: { name: Contoso.Legacy.Codec }
    license: MIT
  - match: { name: Contoso.Platform }       # the package itself
    license: Apache-2.0
```

A decoration file that several projects of a repository share (the `SbomMarkDecorationFile` in a
`Directory.Build.props`) matches different components in each of them, so an override that matches nothing in one
project is expected: it is the information `SBM4007`, not a warning. A glob of `files` that matches no file is still the
warning `SBM4008`.

`TreatWarningsAsErrors` set to `true` makes the generation and packaging warnings of SbomMark errors, as it does for
compiler warnings: the problems with the SBOM itself, such as an unresolved license (`SBM3004`), a stale or unused
reviewed license conclusion (`SBM3046`, `SBM3047`, `SBM3049`), a stale restore or a
property that has no effect (`SBM5011`). It does **not** promote the conformance findings (`SBM7xxx`), so a repository
that sets `TreatWarningsAsErrors` for its compiler, as the fleet repositories do, keeps packing with the default
profile. A conformance finding is gated by the profile that you choose (`SbomMarkConformance`) and, in the pipeline, by
`sbommark check --fail-on` (by default any finding fails; `--fail-on error` fails only on findings of the severity
error). `WarningsAsErrors` for single codes
and `-warnaserror:SBM7207` on the command line still promote a conformance finding that you decide to gate;
`WarningsNotAsErrors` and `NoWarn` name the codes that stay warnings or are not reported, in any letter case. If a
generation warning is a known gap in a build that you cannot fix, list its code in `WarningsNotAsErrors`: the warning
stays in the log. A pack that fails for any such error deletes its package from the output folder, because a package
without SBOMs must not be published by a pipeline that ignores the exit code; the log says so, and
`SbomMarkKeepPackageOnError` set to `true` keeps the package for inspection.

**Differences to expect.** The first SBOM of a project often differs from the old one in ways that are corrections: a
package version that was `0.0.0` is the real one, a shipped binary that was not listed is attributed, and a dependency
that the nuspec does not list is found through its own SBOM. Review the first SBOM and the first `check` findings before
you rely on them, and set what a build cannot know (suppliers, licenses of vendored code) in a decoration file.

## From SpdxTool Workflows

A pipeline that runs `sbom-tool generate` and then an SpdxTool workflow (`spdx-tool run-workflow spdx-tool.yaml`) makes
an SPDX 2.2 document in steps: generate, rename the root, add the build tools and relationships, copy the SBOMs of the
dependencies, validate, and write Markdown. SbomMark makes the same document in one command from the package itself, so
most steps become unnecessary and the rest become declarations. SbomMark is offline: it fetches no workflow file and
runs no tool.

| SpdxTool step | With SbomMark |
| ---------------------------------------- | ------------------------------------------------------------ |
| `sbom-tool generate` | `generate --nupkg <package> --embed`, or the extension |
| `rename-id` of the root package | Not needed (note 1) |
| `query`, `get-version` of a tool | VersionMark capture and `--variable-file` (note 2) |
| `add-package`, `BUILD_TOOL_OF` | Decoration component, relationship scope `build` (note 3) |
| `add-relationship` `STATIC_LINK` | Inferred linkage, `linkage:` or an input role (note 4) |
| `add-package`, `copy-package` (vendored) | `--input-sbom <file>;role=contained` (note 5) |
| `EnhancePackageFromNugetSpdx` | The `embedded-sbom` detector (note 6) |
| `find-package`, `update-package` | `overrides` entry of a decoration file |
| `hash generate`, `hash verify` | `verify` and `extract` (note 7) |
| `validate` | The conformance check of `generate`, and `check` |
| `validate --ntia` | `check <file> --profile ntia-2021` |
| `to-markdown` | `report <sbom or package> --output <file>` (note 8) |
| `diagram` | No counterpart |
| `print`, `set-variable`, `run-workflow` | The shell of your pipeline |

1. **Root identity.** The subject is the package: its name and version come from the nuspec, `--supplier` and
   `--namespace-base` replace the `-ps` and `-nsb` of `sbom-tool`, and the package URL is `pkg:nuget/{id}@{version}`.
   There is no root element to rename.
2. **Tool versions.** `versionmark --capture` records the versions that `.versionmark.yaml` names, and `--variable-file`
   hands them to the `${name}` places of a decoration file (see the section *Declaring the Toolchain Once*).
3. **Build tools.** The decoration file declares the tool as a component, with a `depends-on` relationship of scope
   `build` from the subject; SPDX writes `BUILD_TOOL_OF`. In an MSBuild build `SbomMarkRecordBuildTools` records MSBuild
   and the toolset of a Visual C++ build from the build itself.
4. **Linkage.** SbomMark infers it from what a package holds (`.lib` and `.a` files, headers only, a shared library that
   the output also holds) and records the basis; SPDX writes `STATIC_LINK` or `DYNAMIC_LINK`. State it yourself with
   `linkage:` in a decoration file, or with an input SBOM of the role `static-link` or `dynamic-link`.
5. **Vendored code.** The SBOM that sits next to the vendored code is merged with its tree and licenses, and the package
   contains it (see the section *Vendored Code*); the `CONTAINED_BY` step is the role `contained`.
6. **SBOMs of dependencies.** The detector is on by default. It reads the SBOM in the `_manifest/` folder of each
   dependency, SPDX 2.2 included, and merges it beneath the dependency, so no workflow has to find the package in the
   NuGet cache.
7. **Hashes.** The SBOM lists the SHA-1, SHA-256 and SHA-512 of every file; `sbommark verify` compares them with the
   package, and `sbommark extract` records the SHA-512 of the package. SbomMark writes no `.sha256` file for a release
   artifact; keep using `sha256sum` or `Get-FileHash` for that.
8. **Markdown.** The third-party notices are `report --notices`, or `--embed-notices` to put them in the package.

Not every SpdxTool operation has a counterpart. SbomMark writes CycloneDX 1.6 and SPDX 2.3, not SPDX 2.2, and edits to a
finished document are made by decoration before it is written, not by commands on the file afterward.

### Example: Before and After

A content-only native package `Contoso.Platform.arm` bundles a vendored SDK and is built with a compiler and NuGet.
Before, the pipeline runs `sbom-tool` over the package contents, a workflow adds the rest, and the package is packed and
signed afterward:

```yaml
# spdx-tool.yaml (before)
parameters:
  spdx: contents/_manifest/spdx_2.2/manifest.spdx.json
  version: ''
  arm-version: ''
  nuget-version: ''

steps:
  - command: rename-id
    inputs: { spdx: "${{ spdx }}", old: SPDXRef-RootPackage, new: SPDXRef-Contoso-Platform-arm }
  - command: add-package
    inputs:
      spdx: ${{ spdx }}
      package:
        id: SPDXRef-Package-Arm
        name: Example ARM Compiler
        version: ${{ arm-version }}
        license: LicenseRef-example-eula
        supplier: 'Organization: Example Tools AB'
      relationships:
        - type: BUILD_TOOL_OF
          element: SPDXRef-Contoso-Platform-arm
  - command: add-package
    inputs:
      spdx: ${{ spdx }}
      package:
        id: SPDXRef-Package-Nuget
        name: NuGet Command Line Interface
        version: ${{ nuget-version }}
        license: Apache-2.0
      relationships:
        - type: BUILD_TOOL_OF
          element: SPDXRef-Contoso-Platform-arm
  - command: copy-package
    inputs:
      from: thirdparty/vendor-sdk/manifest.spdx.json
      to: ${{ spdx }}
      package: SPDXRef-VendorSdk
      recursive: true
      relationships:
        - type: CONTAINED_BY
          element: SPDXRef-Contoso-Platform-arm
  - command: validate
    inputs: { spdx: "${{ spdx }}", ntia: true }
```

```bash
dotnet sbom-tool generate -b contents -bc contents -pn Contoso.Platform.arm -pv $VERSION -ps "Contoso Ltd." \
  -nsb https://contoso.example/sbom -li true -pm true
dotnet spdx-tool run-workflow spdx-tool.yaml
nuget pack pack/Contoso.Platform.arm/Contoso.Platform.arm.nuspec -Version $VERSION
nuget sign Contoso.Platform.arm.$VERSION.nupkg -CertificatePath cert.pfx
```

After, the declarations move into one decoration file that every product of the line shares, and the pipeline packs
first, because the SBOM describes the package that it is embedded in:

```yaml
# build-tools/arm-compiler.yaml (after)
schema: sbommark-decoration/1
components:
  - id: arm-compiler
    name: Example ARM Compiler
    version: ${arm}
    kind: application
    supplier: { organization: Example Tools AB }
    license: LicenseRef-example-eula
    license-text: The Example ARM Compiler is licensed under the Example Tools end user license agreement.
  - id: nuget
    name: NuGet
    version: ${nuget}
    kind: application
    supplier: { organization: Microsoft Corporation, url: "https://www.nuget.org" }
    license: Apache-2.0
    purl: pkg:nuget/NuGet.CommandLine@${nuget}
relationships:
  - { from: subject, type: depends-on, to: arm-compiler, scope: build }
  - { from: subject, type: depends-on, to: nuget, scope: build }
```

```bash
versionmark --capture --job-id build --output versions.json
nuget pack pack/Contoso.Platform.arm/Contoso.Platform.arm.nuspec -Version $VERSION
sbommark generate --nupkg Contoso.Platform.arm.$VERSION.nupkg --embed --embed-notices \
  --supplier "Contoso Ltd." --namespace-base https://contoso.example/sbom \
  --input-sbom "thirdparty/vendor-sdk/manifest.spdx.json;role=contained" \
  --decoration build-tools/arm-compiler.yaml --variable-file versions.json
sbommark verify Contoso.Platform.arm.$VERSION.nupkg
sbommark check Contoso.Platform.arm.$VERSION.nupkg --profile ntia-2021 --profile bsi-tr-03183-2
nuget sign Contoso.Platform.arm.$VERSION.nupkg -CertificatePath cert.pfx
sbommark extract Contoso.Platform.arm.$VERSION.nupkg --output release
```

The workflow file, the rename, the `sbom-tool` step and the downloaded workflow YAML are gone. The versions of the
compiler and NuGet are those of the build that made the package, the vendored SBOM is merged with its licenses, and
`--embed-notices` replaces a hand-written notices file. A package of a project that builds with MSBuild needs neither
the `nuget pack` nor the `generate` line: the extension runs at `dotnet pack`. A step that uploads
`pack/_manifest/...` as a separate artifact becomes `sbommark extract` or nothing at all, because the SBOMs are in the
package. A package that a later step changes (a prune, a repack) gets the `generate --embed` line after that step, not
before it (see the section *From Microsoft.Sbom.Targets*).

**Differences to expect.** The generated SBOM is SPDX 2.3 and CycloneDX 1.6, with the package URL of the package as the
identity. Element identifiers are generated and not named by you, so a consumer that looked up
`SPDXRef-Contoso-Platform-arm` must look up the package URL or the name instead. An SBOM that was validated with
`validate --ntia` is checked with the profile of the same name, and the BSI TR-03183-2 profile that SbomMark evaluates
by default adds rules that the SpdxTool never checked.

## Starting a New Project

A new project needs three steps, and nothing else:

1. Add the extension to each packable project, as a `PackageReference` with `PrivateAssets="all"` (see the chapter
   *MSBuild Extension*). A project that is not packed by MSBuild uses `sbommark generate` on the package, a folder or
   an installer (see the section *Generate SBOMs*).
2. Set the facts that the build cannot know: `SbomMarkSupplier` and, for a product that bundles other projects,
   `SbomMarkAssetsFile` items and `SbomMarkPublishedProjects`. Put vendored code, bundled third-party binaries and
   build tools in a decoration file (see the sections *Decoration* and *Vendored Code, Toolchains and Variables*).
3. Gate the pipeline: `dotnet pack`, then `sbommark verify` and `sbommark check` on the package, then sign, then
   `sbommark extract` for the release files. A folder or an installer has no embedded SBOM: `check` the SBOM files that
   `generate` wrote.

Read the first dependency report (`SbomMarkReportFile`) and the first conformance findings before you ship: each finding
names what the SBOM lacks, and SbomMark never invents it.

# Core Library

The core library, package `DemaConsulting.SbomMark`, is the engine that the tool and the MSBuild extension share, and
other tools can embed it. It targets `net10.0` and `net11.0`, so the process that embeds it needs .NET 10 or later,
while the SBOMs that it builds can describe any kind of software. Its package depends on DemaConsulting.FileScope and
SharpYaml only; the validation against the JSON schemas is a command of the tool (see *Validating an SBOM*), not part
of the library. Add it to a project with the .NET CLI:

```bash
dotnet add package DemaConsulting.SbomMark
```

## Loading and Saving SBOMs

`SbomDocument.Load` reads an SBOM from a file path or a stream, and `Save` writes it to a file path or a stream in
either format. A loaded document gives a read-only view of its format and format version, its timestamp, its authors,
its subject (the component it describes) and its components. Each component (`ComponentInfo`) gives its name,
version, supplier, purl, CPE, license expression and the components it depends on; dependencies are references, so
cyclic graphs are safe to walk when the visited components are tracked.

```csharp
using DemaConsulting.SbomMark;

try
{
    // The format is detected from the content, not from the file name
    var document = SbomDocument.Load("manifest.spdx.json");
    Console.WriteLine($"{document.Format} {document.FormatVersion}: {document.Subject?.Name}");
    foreach (var component in document.Components)
    {
        Console.WriteLine($"{component.Name} {component.Version} {component.Purl} {component.License}");
    }

    // Save in the other format; the result names every kind of data that the format cannot carry
    foreach (var diagnostic in document.Save("manifest.cdx.json", SbomFormat.CycloneDx))
    {
        Console.WriteLine(diagnostic);
    }
}
catch (SbomException ex)
{
    // A file that cannot be loaded gives one coded error
    foreach (var diagnostic in ex.Diagnostics)
    {
        Console.Error.WriteLine(diagnostic);
    }
}
```

`Save` to a path replaces an existing file; the folder must exist. The diagnostics of the load (for example renamed
duplicate references) are in `LoadDiagnostics`.

## Decoration

A decoration file states what cannot be derived from the build inputs: a bundled third-party binary such as Pandoc,
a corrected supplier or manufacturer, a license conclusion, or an extra relationship. `SbomDecoration.Load` reads the
file, and `SbomDocument.Apply` applies it to a generated or a loaded document, so the same file can correct either. A
loaded document that a decoration changes is a revision when it is saved.

```csharp
var variables = new Dictionary<string, string> { ["pandoc-version"] = "3.9" };
var decoration = SbomDecoration.Load("pandoc.decoration.yaml", variables);
foreach (var warning in document.Apply(decoration))
{
    Console.WriteLine(warning); // SBM4007: an override matched nothing, SBM4008: a pattern matched no file
}
```

The file is YAML (JSON is accepted) under a strict profile, so that it means one thing only: every value is a string
(the version `1.10` stays `1.10`, and only `true` and `false` are booleans); duplicate keys, anchors and aliases, tags,
merge keys, complex keys and several documents are rejected, and so is every key that the schema does not define.
It starts with `schema: sbommark-decoration/1`. Values may contain `${name}`, which is replaced by the variable of that
name (the caller's value, or the default in the file's `variables` section) inside the value only; `$${` writes a
literal `${`. A published JSON Schema, `sbommark-decoration-1.schema.json`, is embedded in the library.

```yaml
schema: sbommark-decoration/1
variables:
  pandoc-version: "0.0.0"
components:
  - id: pandoc
    name: Pandoc
    version: ${pandoc-version}
    kind: application
    supplier: { person: John MacFarlane, url: "https://pandoc.org/" }
    license: GPL-2.0-or-later
    concluded-license: GPL-2.0-or-later   # recorded with the provenance "decoration"
    purl: pkg:github/jgm/pandoc@${pandoc-version}
    dependencies-complete: false
    files: [ "win-x64/**" ]               # payload files that Pandoc contains
relationships:
  - { from: subject, type: depends-on, scope: runtime, to: pandoc }
overrides:
  - match: { name: "Microsoft.*" }
    supplier: { organization: Microsoft Corporation }
  - match: { purl: "pkg:nuget/Some.SourceGenerator@1.0.0" }
    scope: runtime                        # a build-only package that actually ships
  - match: { name: Contoso.Wrapper }      # a component that an input SBOM described, whose files the SBOM did not
    files: [ "tools/**/Contoso.Wrapper.dll" ]
  - match: { name: Polyfill }             # a source-only package: credit the author, say what it does
    supplier: { organization: Contoso Source Authors, url: "https://github.com/contoso" }
    source: https://github.com/contoso/Polyfill
    description: >-
      Source-only package that adds newer APIs to older target frameworks;
      it is compiled into the assembly and not shipped as a separate binary.
```

Components are added with their files (matched case-sensitively; `*` stays within a folder, `**` crosses folders),
overrides change the components they match by purl or by name glob (and optional exact version), and relationships
(`contains`, `depends-on` or `derived-from`, with an optional `comment`; see *Embedded and Derived Data*)
join the subject, the components of the file and, by `purl:`, the components of the document.

A `purl:` reference, and the `purl` of an override `match`, names a component by its **full** package URL, wherever it
is used: the type, namespace and name (lower-cased where the type prescribes it), the version, the qualifiers and the
subpath, so two components that differ only in a qualifier or a subpath are two components (for example the archives
`pkg:generic/tool@3.0.0?os=windows` and `pkg:generic/tool@3.0.0?os=linux`, or
`pkg:github/doxygen/doxygen@Release_1_19_0#deps/parser`). The component with exactly that package URL is the one named,
also when others share its type, name and version. A reference that has neither qualifiers nor a subpath may leave them
out only when exactly one component has that package URL apart from them (so `pkg:nuget/Foo@1.0.0` names the package
whose purl also carries a `repository_url`). A reference that several components match is `SBM4009`, which names the
candidates (write the full package URL, or give the component an `id`), and a reference that no component has is
`SBM4005`, or the information `SBM4007` for an override; no component is ever taken because it comes first. The rule is
the same as for a waiver (see *Waivers*). **Change after 0.4.0**: 0.4.0 compared a relationship end and an override
`match.purl` without the qualifiers and the subpath and took the first component that matched, so a relationship to
`pkg:generic/tool@3.0.0?os=windows` could land on `pkg:generic/tool@3.0.0`; a decoration that relied on that now fails
with `SBM4009` and needs the full package URL or the `id`. A decoration component also no longer collides with an
existing component that differs only in a qualifier or the subpath: `SBM4006` is for the same full package URL.

The `source` of an override is the absolute http, https or git address of the source repository (`git@host:path` is not
accepted; write `git://host/path` or the https address), and its `description` is a text that is not empty; each
replaces the value that was detected, for example from the package metadata, and an override without the key leaves the
value as it is. A source address clears the BSI finding `SBM7212` for the component. CycloneDX writes the `source` as a
`vcs` and a `source-distribution` reference and SPDX writes it in the comment line `sbommark:sourceRepository=`; both
write the `description`. An invalid `source` or an empty `description` is `SBM4009`, with the file, line and column of
the value. **Change in 0.1.2**: the keys `source` and `description` were accepted on a decoration component but not on
an override, where they were `SBM4003` (an unknown key); a file that uses them on an override is rejected by 0.1.1 and
older. Also fixed in 0.1.2: a supplier that a decoration sets (on an override or a component) now carries the property
`sbommark:supplierSource=decoration` (the same line in the SPDX package comment), which 0.1.1 did not write, so a
supplier that you set in a decoration file is told apart from one that was inferred or declared. The `files` of an
override move the payload files that match to the first component that the override matches (a `match.purl` names one
component; a name glob may match several, and the files go to the first of them, so name the one that should own them),
from whatever contained them, so a component that arrived from another SBOM can own the files that it ships. A shipped
binary that a `files` glob of a component or an override matches is not reported as unattributed (`SBM3016`). Applying
the same decoration twice gives the same result as once, and a decoration that cannot be applied (a component that
collides with an existing one, SBM4006; a reference that matches nothing, SBM4005 or several components, SBM4009; a hash
file that cannot be read, SBM4011) changes nothing.

A `waivers` list accepts conformance findings that cannot be avoided, one rule for one component, with a reason
(see *Waivers* for the worked example, the rules, and what is recorded in the SBOM):

```yaml
waivers:
  - rule: SBM7001                         # a component-level rule of a conformance profile (required)
    component: system-libs                # subject, a local id of this file, or purl:<purl> (required)
    reason: System libraries of the build image; their supplier cannot be identified.   # required
    reviewed-by: build-team               # optional
    until: 2027-06-30                     # optional: the last day the waiver holds, yyyy-MM-dd (UTC, inclusive)
```

The keys are exactly these five; any other key is `SBM4003`. A `rule` that is not a component-level rule of a profile, a
blank `reason` or `reviewed-by`, and an `until` that is not a calendar date are `SBM4009`, a local id that the file does
not declare and a `purl:` that matches no component are `SBM4005`, and a rule waived twice for one component is
`SBM4006`. The date is a string like every other value, so it needs no quotes. `${name}` variables work in every value.
The waivers are applied and recorded last, so that a waiver can name a component that the same file adds.
`sbommark check --decoration <file>` applies the `waivers` of the file and ignores the rest, so the file that generated
an SBOM can be given to the check unchanged.

A component can take its hashes from a file: `hashes: { sha512-file: <path> }` gives it the SHA-256 and the SHA-512 of
that file, read when the decoration is applied, so the digests of a downloaded archive need not be typed or passed in
(see *A Repackaged Tool*). `${name}` variables work in the path; a relative path is relative to the folder of the
decoration file when it comes from `SbomDecoration.Load`, and to the current folder when it comes from
`SbomDecoration.Parse`. The file may lie outside the package, is only read and never embedded, and the key cannot be
combined with `sha256` or `sha512` (`SBM4009`).

A component can take its license text and copyright from files of the package: `license-text-file`, `copyright-file` and
`copyright-pattern` or `copyright-line` (see *A Repackaged Tool* for the rules). Generation reads them from the package
(`PackagePath`) or the payload folder (`PayloadDirectory`) after it has read it, and uses a file only when its SHA-256
is the recorded one; RTF is stripped to text. The text of a listed license identifier belongs to the component that
names the file: the CycloneDX `license.text` of that component, and an SPDX
`LicenseRef-sbommark-text-<identifier>-<hash>` entry that the package of the component names in its comment; it is read
back, so `WriteThirdPartyNotices` of a loaded document prints it once with the components that use it.
`SbomDocument.Apply` has no package: a component that uses these keys is `SBM4012` there.

During generation, set `SbomGenerationOptions.Decoration` (or give `--decoration` and `--variable` to
`sbommark generate`) so that the decoration is applied before the document is written. A shared toolchain file and the
file of a product combine in `SbomGenerationOptions.Decorations`, a list that is applied in order after `Decoration` (a
component `id` that two files declare is `SBM4006`), and `SbomDecoration.LoadVariables` reads the variables from a flat
JSON object or a VersionMark capture, which `Load` takes as its `variables`. The key `linkage` (`static`, `dynamic`,
`embedded-source` or `none`) on a component or an override declares how a component is linked, with the basis
`declared`. When build-time packages are left out of the SBOM, an override that names one by purl (or by name together
with a `scope`), or a relationship that names it by `purl:`, keeps that package so that the decoration can promote it to
shipped. The decoration properties of the MSBuild extension arrive with the MSBuild integration.

### Completeness in CycloneDX and SPDX

The key `dependencies-complete` sets one of three states for the dependencies of a component, and both formats write
and read the same three:

- **`true` (complete)**: CycloneDX lists the component in a `complete` composition; SPDX writes
  `DEPENDS_ON NONE` for a component without a runtime dependency (a component with dependencies states them and nothing
  more, because SPDX has no statement for complete dependencies that are listed).
- **`false` (incomplete)**: CycloneDX lists it in an `incomplete` composition; SPDX writes `DEPENDS_ON NOASSERTION`,
  the explicit SPDX statement of known unknowns, whether or not the component has other dependencies.
- **Not set (unknown)**: CycloneDX lists it in an `unknown` composition; SPDX writes no statement, because nothing was
  stated. A file that SbomMark reads gives the same states back: `NOASSERTION` is incomplete, `NONE` is complete, and
  a component with neither statement is unknown, with or without listed dependencies (SPDX clause 11.1: omitting both
  asserts neither the presence nor the absence of more relationships), so SbomMark never reads more completeness than
  the file states.

The NTIA 2021 check (`SBM7008`) therefore agrees for the two formats of one SBOM: it reports a component of unknown
completeness that has no dependency and contains nothing, and it does not report an incomplete one, in CycloneDX and in
SPDX alike. **Change after 0.3.0**: before, SbomMark wrote `DEPENDS_ON NOASSERTION` for an unknown component as well, so
an SPDX file said "incomplete" where the source said nothing, and a component that you declared `false` with no
dependency of its own read back as unknown and failed `SBM7008` in SPDX only. One case is lost in SPDX, in the safe
direction: a complete component that lists dependencies is written as those relationships alone and reads back
unknown from the SPDX file (the CycloneDX file keeps it complete), so a check that requires complete dependencies
(BSI `SBM7206`) reports it on the SPDX form.

### YAML Version and Limits

Decoration files and license policy files are read as YAML 1.2, and JSON is accepted. Both kinds of file may come from
authors that you do not control, such as a shared toolchain repository or a pull request, so SbomMark reads them within
fixed bounds and reports a file beyond them as an ordinary error that names its line and column:

- A file may be nested at most 64 levels deep (mappings and sequences). A deeper decoration file is `SBM4001` and a
  deeper license policy file is `SBM7305`, both at the level that exceeds the limit.
- A character that YAML 1.2 does not allow, such as a NUL or another control character (`U+0001`, `U+007F`, quoted or
  not), is `SBM4001` or `SBM7305` at its position. A byte that is not UTF-8 is read as the replacement character
  `U+FFFD`, so a stray byte does not make a file unreadable.
- In a decoration file an alias is rejected (`SBM4003`, as before) and never expanded, so an alias bomb is only a list
  of findings.
- In a license policy file anchors and aliases may be used to reuse a value, and the aliases may expand to at most
  100,000 nodes. A repeated key, a key that is not a text, a tag outside the YAML 1.2 Core schema (for example
  `!custom` or `!!binary`), an alias before its anchor, and a second document are `SBM7305`.
- The message of a YAML error in a decoration file is the reason that the parser gives, with the position in the
  location (`file(line,column)`); the message of a YAML error in a license policy file ends with
  `(line L, column C)`.

Every value is still read as text, so the YAML 1.2 rules for booleans and numbers (`yes` and `no` are not booleans,
`010` is not octal) change nothing in these files.

**Change in 0.2.0**: SbomMark reads YAML with SharpYaml instead of YamlDotNet. Before 0.2.0 a file nested deeper than 64
levels was accepted, and a file nested a few thousand levels deep ended the process with a stack overflow; it is now
`SBM4001` or `SBM7305`. A control character other than NUL was accepted and is now `SBM4001` or `SBM7305`. In a license
policy file, a tag outside the Core schema and aliases that expand to more than 100,000 nodes were accepted and are now
`SBM7305`. The reason text of a YAML syntax error can differ from 0.1.x, and a YAML error in a license policy file now
names its line and column. A decoration text given to `SbomDecoration.Parse` that starts with a byte order mark is now
read; before, the mark became part of the first key and the file was `SBM4002`.

## Detectors

A detector turns one kind of evidence about the dependencies of a package into components and dependency edges. The
standard detector `project-assets` reads the restore graph of the bound `project.assets.json` files and the project
references of the packaged project; it is what SbomMark has always done, so the SBOM of a package is the same as before
except that every dependency now records the detector that found it in the component property `sbommark:detector`
(a CycloneDX property, and a `sbommark:detector=project-assets` line in the SPDX package comment). When several
detectors found a component, the value lists them sorted and separated by commas.

The standard detector `nuspec` reads the dependencies that the nuspec of the package declares, for a package without an
assets file (see *SBOMs of a Hand-Packed Package*); its dependencies record `nuspec` in
`sbommark:detector`.

The standard detector `packages-config` reads the packages of the `packages.config` files that you name, with the
dependencies of their nuspec files, for a package, a folder and an installer (see
*SBOMs of a Firmware Application*); its packages record `packages-config`.

The standard detector `input-sbom` merges the SBOMs that you name in `SbomGenerationOptions.InputSboms` (the option
`--input-sbom`, the MSBuild item `SbomMarkInputSbom`), each with the role of its root (see
*Vendored Code, Toolchains and Variables*); what it merges records
`input-sbom`. It runs when SBOMs are named. A list of detectors that leaves it out gives the warning `SBM3028` and the
SBOMs are not read.

By default the standard detectors whose evidence exists run: `project-assets` when an assets file is bound,
`packages-config` when a `packages.config` file is named, else for a package `nuspec` (the restore graph is skipped with
the information `SBM3034`), and `embedded-sbom` (for a folder only with `packages-config` or an assets file).
`SbomGenerationOptions.Detectors` (the MSBuild property `SbomMarkDetectors`,
the option `--detector`) names the detectors that run instead; naming only `project-assets` gives the SBOM of a package
whose dependencies carry no SBOM, naming it without an assets file fails with `SBM3001` for a package, and a name that
no detector has fails with `SBM3024`. A named detector that cannot apply (`nuspec` for a folder, `project-assets` for a
folder without an assets file, `packages-config` without a file) is ignored with the warning `SBM3028`. In the library,
`SbomGenerationOptions.Assets` applies to a folder (`PayloadDirectory`) as it does to a package, and a
`SbomAssetsBinding` without `TargetFrameworks` stands for the only target of the file there.

### Embedded SBOMs of Dependencies

The standard detector `embedded-sbom` merges the SBOM that a dependency package carries into the SBOM that you generate.
A dependency knows what NuGet cannot: the native binaries, vendored code and repackaged tools that it bundles. For each
dependency that flows to a consumer of your package, from a trusted package folder, the detector reads the SBOM in the
`_manifest/` folder of the package: SbomMark's CycloneDX 1.6 (`_manifest/cyclonedx_1.6/manifest.cdx.json`), SbomMark's
SPDX 2.3 (`_manifest/spdx_2.3/manifest.spdx.json`) or the SPDX 2.2 of `Microsoft.Sbom.Targets`
(`_manifest/spdx_2.2/manifest.spdx.json`), and any other file that the globs `_manifest/**/*.cdx.json` and
`_manifest/**/*.spdx.json` find, which are tried after these standard locations in path order. It uses one per package,
in that order, and falls back to the next when a document is not usable. The detector is on by default and changes
nothing for a dependency without such an SBOM; name `--detector project-assets` to turn it off. It reads the packages
that `project-assets` or `nuspec` finds, so name one of them when you restrict the set.

The components of the SBOM are added beneath the dependency, with their relationships, and appear in the dependency
report and the notices like any other component. The rules:

- **Licenses**: the declared license of a merged component is copied; its concluded license is not, because a
  conclusion is not made for components of another document. The one exception (0.1.6) is the root of the SBOM of a
  package that you list in `SbomMarkPublishedProjects`: it is your own release, so its own statement of its own
  conclusion is carried (see *Licenses of Sibling Projects*).
- **Build-only components are not merged**: only the components that the SBOM's root reaches through contains and
  runtime dependency relationships come in. Components that the SBOM marks as build or development tools (a CycloneDX
  scope `excluded`, an SPDX `BUILD_TOOL_OF`, `DEV_TOOL_OF`, `DEV_DEPENDENCY_OF`, `TEST_DEPENDENCY_OF` or
  `TEST_TOOL_OF`) are left out, with everything that only they reach. So is a package that the SBOM's root depends on
  directly and whose dependency in the nuspec of the package leaves no `Compile`, `Runtime` or `Native` asset (its
  `include` and `exclude` attributes): that package does not flow to your consumer as a run-time component, for every
  kind of SBOM. The attribute `exclude="Build,Analyzers"` alone is no such evidence: NuGet writes it on every ordinary
  dependency, so a dependency that has it is declared and merged. The SPDX 2.2 of `Microsoft.Sbom.Targets` marks
  nothing, so there a NuGet package that the dependency uses but does not declare in its nuspec (a private asset such as
  `Microsoft.Sbom.Targets` itself) is left out. For any other SBOM a package that the nuspec does not declare is kept,
  because the closure of an SBOM lists transitive packages that a nuspec never does. The left-out components are counted
  in the information `SBM3031`, in two messages for each package: the build-only ones, and the ones that no relationship
  of the SBOM reaches from its root at all (the entries of the files that the package ships, for example), which are
  not merged either.
- **Delivery** (the property `sbommark:delivery`): a component that the nuspec of the dependency declares, or that your
  restore graph also knows, is *declared* and carries no label, as before. A component that only the SBOM lists, and
  that nothing proves is not delivered, is **kept** and labeled `sbommark:delivery=upstream-asserted`: the upstream SBOM
  asserts it, and neither a nuspec nor your restore graph confirms it. It is never dropped on a guess: SbomMark cannot
  prove from the files that a package is absent, so a label is the honest answer. The label applies to every ecosystem
  (NuGet, npm, binaries without a package URL), to an embedded SBOM only (an input SBOM that you name is not
  classified), and it is removed from a component that another detector also produced. The information `SBM3050` counts
  the kept components for each package, after all the detectors and decorations have run, so a component that another
  detector also produced is not counted.
- **Supplier from the authors**: a merged component that states no supplier gets one from its authors, as the supplier
  of a NuGet package is inferred from the authors of its nuspec: the CycloneDX 1.6 and 1.7 author objects (or the
  deprecated `author` text) are normalized to a list of names joined by a comma and a space, an author that is only an
  email address is ignored, and the supplier is recorded as `sbommark:supplierSource=inferred`. A component without
  authors gets no supplier: none is invented. A supplier that the SBOM states always wins over the authors.
- **Your build evidence wins**: a component that the restore graph also found keeps its data; gaps are filled from the
  SBOM (a supplier too, but a different supplier is never a conflict, because every author names it differently), and a
  different value (another declared license, for example) is kept as it is, reported as the information
  `SBM3027` and recorded in the component property `sbommark:conflict` (`declaredLicense=Apache-2.0`). The SBOM is
  authoritative only for the components that nothing else describes.
- **Supplier**: a supplier that the SBOM states is taken from it and recorded with the source `embedded-sbom`
  (`sbommark:supplierSource=embedded-sbom`; the same value in the SPDX package comment). It replaces a supplier that the
  build only inferred from the authors of the nuspec or of the SBOM (`sbommark:supplierSource=inferred`), but never the
  supplier that
  you set (`SbomMarkSupplier`, the tool options or a decoration). A supplier that the SBOM itself marks as inferred
  stays `inferred`, because that is what the SBOM says. The values of `sbommark:supplierSource` are `inferred`,
  `embedded-sbom` and `decoration` (a supplier that a decoration file set, on a component or an override); a supplier
  without the property is declared or set by you through `SbomMarkSupplier` or the tool options.
- **Upstream data-quality findings**: the data of a component that only the SBOM of a dependency describes is as good as
  that SBOM made it, and you cannot change it. A conformance rule that fails for such components (the detector
  `embedded-sbom` is the only one that produced them) is therefore reported once for each rule as `SBM7308`, not as
  `SBM7001` and the like, with the rule, the components and `upstream: {package URL} {path}` in the message, and the
  gate `SbomMarkUpstreamConformance` (`--upstream-conformance`, `SbomGenerationOptions.UpstreamConformance`,
  `SbomCheckOptions.UpstreamConformance`) decides what that finding does: `warn` (the default) reports `SBM7308`
  warnings, and `sbommark check` does not count them as failing, so the NTIA check of your package passes while it
  prints the gaps; `error` reports `SBM7309` errors, which fail the check, the generation and the pack; `ignore` reports
  one `SBM7310` information with the number of findings. A finding about your own components keeps its rule code and the
  strict gate, and a supplier that a decoration states for a component resolves its finding in every mode (see *Scope of
  Delivery* and *Diagnostics Reference*).
- **Change in 0.1.6**: before 0.1.6 every component of an embedded SBOM was treated as shipped and, lacking a supplier,
  failed `SBM7001`; the build-only components were counted together with the components that no relationship reaches
  (`SBM3031`). 0.1.6 labels the components that only the upstream SBOM asserts, infers suppliers from authors, counts
  the left-out components apart, and reports the gaps that it cannot fill as `SBM7308`. The output changes for every
  consumer of an embedded SBOM: the new property `sbommark:delivery`, inferred suppliers, and `SBM7308` in place of
  `SBM7001` or `SBM7008` for those components. A consumer that set `SbomMarkDetectors=project-assets` only to avoid
  these findings can remove it.
- **Completeness of the dependency** (the guidance for the BSI finding `SBM7206`): when the SBOM states that the
  dependencies or the contents (the assemblies) of its own package are complete, the component of the dependency in
  your SBOM carries that statement instead of `unknown`, so `SBM7206` no longer reports a library that states what it
  is made of. Only a statement of the SBOM is carried, an unknown carries nothing, and only when the root of the SBOM is
  the package with exactly its id and version (the `0.0.0` placeholder root of a `Microsoft.Sbom.Targets` manifest makes
  no statement about this version, so it carries none). What you stated yourself, or what the restore graph made
  complete, is never replaced or downgraded. A *complete* statement is carried only while your merged graph adds nothing
  to the list that the SBOM called complete: if the restore graph (or a decoration) gives the dependency a dependency or
  a contained component that the SBOM does not list, the list is no longer the one that the library called complete, and
  the component stays unknown (state it in a decoration when you have verified it). An *incomplete* statement is carried
  as it is. Files that your build attributed to the dependency by their bytes do not count against a complete statement
  about the assemblies. Components that only the SBOM lists keep their own statement, as before. The decision is made
  once, after the decorations are applied (and after any plugin), on the graph as it is then: a decoration that adds a
  dependency or a contained component to the library takes the *complete* statement back (the component stays
  unknown), and a decoration that states `dependencies-complete` itself always wins, whichever way it says.
  The version of the package and the version that the SBOM names are compared as NuGet does, so a pre-release such as
  `1.0.0-beta.01` is the package `1.0.0-beta.1`.
  Dependencies without an SBOM of their own, such as a plain third-party package, stay unknown for the contents.
- **Provenance**: every component that the SBOM contributed to, the dependency included, lists `embedded-sbom` in
  `sbommark:detector` and the source in `sbommark:sourceSbom`. The value of `sbommark:sourceSbom` is one entry per
  source SBOM, sorted and separated by `; `, each four fields separated by single spaces: the package URL of the
  dependency (the file name of an input SBOM), the format (`cyclonedx-1.6`, `spdx-2.3`, `spdx-2.2`), the path of the
  document inside the package, and the stable identity of the document: its CycloneDX `serialNumber` or SPDX
  `documentNamespace`, or `sha256:` and the hash of the document when it has neither. For example
  `pkg:nuget/Contoso.Widgets@1.2.0 cyclonedx-1.6 _manifest/cyclonedx_1.6/manifest.cdx.json urn:uuid:7a1c...`. The entry
  holds no time, so it does not change when the dependency's SBOM is rebuilt with the same identity; a space, a
  semicolon, a percent sign or a control character inside a field is written as percent-encoded UTF-8, exactly `%XX` for
  each byte of the character (a no-break space is `%C2%A0`; accented letters and other characters stay as they are).
  **Change in 0.1.1**: 0.1.0 wrote a sentence with the creation time of the SBOM
  (`pkg:nuget/Contoso.Widgets@1.2.0 (CycloneDX 1.6, 2026-01-02T03:04:05Z)`), which changed on every rebuild of the
  dependency; a tool that read that sentence must read the four fields now. Packages and documents that 0.1.0 wrote
  still load, verify and extract as before: the readers and `check` and `verify` carry the property as text. Both are
  CycloneDX properties and `name=value` lines in the SPDX package comment, and both are read back when the document is
  loaded. Which fields of a component came from the SBOM is not recorded per field: the supplier source and the
  completeness say it for those two, and the rest follows the precedence above.
- **Trust and fallback**: an SBOM is read only from a package in a trusted package folder, with a size limit of 16 MiB.
  A document that is malformed, not supported or too large is the warning `SBM3029`; one that does not describe the
  package (no or several roots, another package, a package hash or a file hash that differs from the restored package)
  is the warning `SBM3030`; a root that has a package URL is identified by it, so a URL of another type than NuGet never
  matches. The spec version must be the one that the path says (SPDX 2.3 in `spdx_2.3`, for example). For these
  warnings generation continues as if the dependency carried no SBOM. A document that is used is still merged when its
  format reader had something to report; the findings are only reported with the package: a warning as `SBM3032`,
  information and the kinds of data that are not merged as `SBM3033`. A root
  of a `Microsoft.Sbom.Targets` manifest is the package when its name is the package id and its version is the
  unresolved `0.0.0` or `1.0.0` or the version of the package (a swid package URL with the real version, as a workflow
  that passes the version to the tool writes it), or when the manifest lists the package itself among its dependencies.

The component properties that the merge writes (CycloneDX properties, and `name=value` lines in the SPDX package
comment):

| Property | Value |
| :------- | :---- |
| `sbommark:detector` | the sorted, comma-separated detectors, for example `embedded-sbom,project-assets` |
| `sbommark:sourceSbom` | entries `{source} {format} {path} {id}` separated by `; ` (see *Provenance*); no time |
| `sbommark:supplierSource` | `inferred` (authors), `embedded-sbom` (the SBOM) or `decoration` (a decoration) |
| `sbommark:delivery` | `upstream-asserted`, for a component that only the SBOM lists |
| `sbommark:conflict` | entries `fact=value`, the values of the SBOM that differ from what the build kept |

Library users can add their own detector by implementing `ISbomDetector` and passing it in
`SbomGenerationOptions.DetectorPlugins`. The MSBuild extension and the tool never load plugins from assemblies; they
select standard detectors by name only.

```csharp
public sealed class ThirdPartyListDetector : ISbomDetector
{
    public string Name => "third-party-list";

    public SbomDetection Detect(SbomDetectionContext context)
    {
        var path = Path.Join(Path.GetDirectoryName(context.Options.PackagePath), "third-party.txt");
        var components = File.Exists(path)
            ? File.ReadAllLines(path).Select(line => new SbomDetectedComponent { Purl = line.Trim() }).ToList()
            : [];
        return new SbomDetection { Components = components };
    }
}

var result = SbomGenerator.Generate(new SbomGenerationOptions
{
    PackagePath = "bin/Release/MyLib.1.0.0.nupkg",
    Assets = [new SbomAssetsBinding { Path = "obj/project.assets.json", TargetFrameworks = ["net10.0"] }],
    DetectorPlugins = [new ThirdPartyListDetector()],
});
```

The components of a plugin are combined with the others by their canonical package URL. The data of the standard
detector wins, because it comes from the package folders that the build restored; among plugins the earlier one wins. A
gap is filled from the other detector, and a value that loses and differs is reported as the information `SBM3027`;
nothing is overwritten silently. The edges are the union of all detectors. A plugin reports runtime dependencies with
unknown dependency completeness, and its warnings are reported as `SBM3025`; an exception that a plugin throws fails
the generation with `SBM3026`.

## Checking a Document

`SbomDocument.Check` evaluates the profiles and the license policy that an `SbomCheckOptions` names, and returns one
`SbomDiagnostic` per failed rule, ordered by code. It does not modify the document.

```csharp
var findings = document.Check(new SbomCheckOptions
{
    Profiles = ["bsi-tr-03183-2", "ntia-2021"],
    LicensePolicyPath = "license-policy.yaml",
});
foreach (var finding in findings)
{
    Console.WriteLine($"{finding.Severity} {finding.Code}: {finding.Message} [{finding.Clause}]");
}
```

An unknown profile name throws an `SbomException` with SBM7306, and a policy file that is missing or invalid one with
SBM7305. The profiles and the policy file are described under *Checking an SBOM*.

`SbomDocument.CheckDetailed` takes the same options and returns an `SbomCheckResult`: `Findings`, exactly what `Check`
returns, `Waived`, the findings that the waivers of the caller accept, and `RecordedWaivers`, the waivers that the
document records and that nobody applied (see *Waivers*). A check applies only the waivers that the caller gives it:
`SbomCheckOptions.Waivers` (`SbomWaiver` items, as for a generation) and `SbomCheckOptions.Decorations` (the `waivers`
of the decorations, and nothing else of them); a waiver that the document records accepts nothing, because a record is
the statement of whoever produced the document. A waived finding is not in `Findings`; a waiver of the caller that
matches no finding is the warning `SBM7312` and one that has expired is `SBM7313`, both in `Findings`. A waiver of the
caller that cannot be applied throws an `SbomException` (`SBM4005`, `SBM4006` or `SBM4009`). Each `SbomWaivedFinding`
has the `Code`, the `Severity` that the finding would have had, the `Message` (the title of the rule), the `Clause`, the
`Component` (its name), the `Reason`, and the `ReviewedBy` and `Until` of the waiver (null when it has none); each
`SbomRecordedWaiver` has the `Rule`, the `Component`, the `Reason`, and the `ReviewedBy` and `Until` as recorded. A
recorded waiver for which the caller supplied a waiver of the same rule for the same component is not listed. The expiry
is compared with `SbomDocument.Timestamp`, never with the wall clock, and a document without a timestamp counts a waiver
with an `until` date as expired.

```csharp
var result = document.CheckDetailed(new SbomCheckOptions
{
    Profiles = ["ntia-2021"],
    Decorations = [SbomDecoration.Load("docs-tool.decoration.yaml")],
});
foreach (var waived in result.Waived)
{
    Console.WriteLine($"{waived.Code} for {waived.Component}: {waived.Reason} (until {waived.Until})");
}
foreach (var recorded in result.RecordedWaivers)
{
    Console.WriteLine($"recorded, not applied: {recorded.Rule} for {recorded.Component}: {recorded.Reason}");
}
var failed = result.Findings.Any(f => f.Severity == SbomSeverity.Error);
```

The component rules evaluate the components that ship; a document that has components that do not ship (build and
development dependencies) also gets one information `SBM7307` with their number, so an empty result means no finding
and no skipped component. Set `SbomCheckOptions.IncludeExcluded` to `true` to evaluate every listed component (see
*Scope of Delivery*); `SbomGenerationOptions.ConformanceIncludeExcluded` does the same for the profiles that are
evaluated on a generated SBOM.

The findings of a rule that fail only for components that the SBOM of a dependency package alone describes are reported
apart (see *Embedded SBOMs of Dependencies*): `SbomCheckOptions.UpstreamConformance` (the enum
`SbomUpstreamConformance`: `Warn`, the default, gives one `SBM7308` warning for each failed rule; `Error` gives
`SBM7309` errors; `Ignore` gives one `SBM7310` information) and `SbomGenerationOptions.UpstreamConformance` choose what
they do. The components are recognized by the properties of the document, so a loaded document or a package is
classified the same way as a generation does.

## Reviewed Conclusions in the Library

`SbomGenerationOptions.ProjectLicenses` takes `SbomProjectLicense` objects for the licenses of the sibling projects of
the build, with their own `Decorations` for the concluded license (see *Licenses of Sibling Projects*).

`SbomGenerationOptions.LicenseConclusions` takes `SbomLicenseConclusion` objects (`PackageId`, optional `Version` and
`Declared`, `License` and `Reason`), the equivalent of the `SbomMarkConclude` item (see *Reviewed License Conclusions*,
which also gives the version-range syntax, the declared-license guard, the precedence and the diagnostics). An invalid
entry makes `SbomGenerator.Generate` throw an `SbomException` with `SBM3048` before anything is generated; `SBM3046`,
`SBM3047` and `SBM3049` are returned as warnings.

```csharp
var result = SbomGenerator.Generate(new SbomGenerationOptions
{
    PackagePath = "bin/Release/Contoso.Widgets.1.0.0.nupkg",
    LicenseConclusions =
    [
        new SbomLicenseConclusion
        {
            PackageId = "Example.Library",
            Version = "2.1.0",
            License = "MIT",
            Reason = "Reviewed the license file of the package; it is the MIT license.",
        },
    ],
});
```

## Formats

- **Read**: CycloneDX 1.4 to 1.7 JSON, and SPDX 2.2 and 2.3 JSON.
- **Written**: CycloneDX 1.6 JSON and SPDX 2.3 JSON. Each format is written directly from the document's content, so
  both files of one document list the same components, versions, identifiers, hashes, licenses, suppliers,
  dependencies and completeness statements; no format is converted into the other.
- **Detection**: the format and version are detected from the content, never from the file name, so a misnamed file
  still loads.
- **Not supported**: CycloneDX 1.3 and earlier, SPDX 2.1 and earlier, and SPDX 3.0 are rejected with SBM1004, which
  names the detected format and version.
- **Validation**: every supported version can be validated against its official JSON schema with the `validate`
  command of the tool (see *Validating an SBOM*); the library has no validator.
- **Round trip**: a loaded document that is saved in its own format keeps the data that the library does not
  interpret (services, vulnerabilities, annotations, pedigree, properties, relationship types and similar). A save in
  the other format reports what that format cannot carry.
- **Revisions**: saving a loaded document unchanged, in its own format and version, keeps its identity (the CycloneDX
  serial number and version, or the SPDX namespace). A modified document, and a document of another version (SPDX 2.2
  as 2.3, CycloneDX 1.4, 1.5 and 1.7 as 1.6), is a revision: CycloneDX keeps the serial number and increments the
  version, and SPDX gets a new namespace that depends on the content. A CycloneDX signature is removed from a revised
  document (SBM2017). CycloneDX 1.7 data that 1.6 cannot hold is reported (SBM2006).
- **SPDX 2.3 and BSI**: SPDX 2.3 does not meet BSI TR-03183-2, which requires SPDX 3.0.1 or later. Use the CycloneDX
  output where BSI TR-03183-2 conformance is needed.

## Diagnostics

Every finding is an `SbomDiagnostic` with a code (`SBM` plus four digits), a fixed severity (`Info`, `Warning` or
`Error`), a message and, when known, a location. A conformance finding also has the clause of its specification in
`Clause`. Its text form is `CODE: message`, followed by the location in parentheses. A load that fails throws an
`SbomException` whose `Diagnostics` hold the error. The summary below groups the codes by area; the chapter
*Diagnostics Reference* lists every code with its severity, meaning and remedy:

- **SBM7001 to SBM7310**: conformance and license policy findings, returned by `SbomDocument.Check` (see below). The
  information `SBM7307` says that the component rules skipped components that do not ship, and `SBM7308` to `SBM7310`
  are the findings that only an upstream SBOM causes. `SbomGenerationResult.Conformance` groups the conformance
  diagnostics of a generation by profile (`SbomConformanceSummary`, `SbomProfileResult`); `SBM7311` is written by the
  tool when its opt-in conformance gate fails and is not returned by the library.
- **SBM8001 to SBM8004**: schema validation findings of the `validate` command of the tool, never returned by the
  library: a violation of the official schema (`SBM8001`), a document that is too large or cannot be read for
  validation (`SBM8002`), no schema for the version (`SBM8003`), and a missing schema resource (`SBM8004`, which stops
  the command).
- **SBM1001 to SBM1004** (errors, thrown by `Load`): the file was not found, the input is not valid JSON, the input is
  not an SBOM, or the format or version is not supported.
- **SBM1101, SBM1102, SBM1104, SBM1107 and SBM1108** (warnings, in `LoadDiagnostics`): dangling references were dropped,
  duplicate element references were renamed, invalid license expressions were replaced by `NOASSERTION`, the
  `licenses` of a CycloneDX component or file mix license objects with an expression, hold several expressions, or hold
  both in one entry, which CycloneDX 1.6 does not allow, or recorded conformance waivers of one component conflict
  (`SBM1108`, see below). A component still keeps every entry (the objects and the
  expressions of one acknowledgement are joined with AND), so no license is dropped and `check` sees all of them; a
  file has one license, so it keeps its first and a save reports the others in `SBM2006` as `additional file licenses`.
  The source is not valid CycloneDX: a later save writes a valid form, and `SBM2003` tells you when the declared and the
  concluded license cannot both be written in it (the SPDX output keeps both). Ask the producer of the file to fix it
  (decision D57).
- **SBM1103, SBM1105 and SBM1106** (information, returned by `Save`): an SPDX 2.2 source was written as SPDX 2.3, or
  a CycloneDX 1.4, 1.5 or 1.7 source was written as CycloneDX 1.6.
- **SBM2001 to SBM2018** (warnings, returned by `Save`): one warning per kind of data that the target
  format cannot carry, with a count. Examples are relationship types (SBM2001), source data that the model does not
  carry (SBM2006), hash algorithms that the format does not support (SBM2009) and files without a SHA-1 in SPDX
  (SBM2011). SBM2016 reports restored data whose element is gone, and SBM2017 a signature that a revision removed.
  SBM2002 (relationship comments) is no longer returned: CycloneDX keeps the comments in a component property.
- **SBM2019** (information, returned by `Save`): data components were written to SPDX as the purpose `OTHER`, because
  SPDX 2.3 has no data purpose; the kind is kept in the package comment and read back, so nothing is lost and a build
  that treats warnings as errors is not affected. See *Embedded and Derived Data*.
- **SBM4001 to SBM4012** (decoration): errors thrown by `SbomDecoration.Load` and `Parse` (with the file, line and
  column), by `SbomDecoration.LoadVariables` (SBM4010, a variable file) and by `SbomDocument.Apply` (which also reads
  the file of a `hashes.sha512-file`, SBM4011, and refuses a component that takes its license text or copyright from a
  file of the package, SBM4012, because a document has no package), and the warnings SBM4007 (an override matched
  nothing) and SBM4008 (a file pattern matched nothing) that `Apply` returns. See *Decoration* below.
- **SBM3041 and SBM3042** (input SBOMs): the error that a named input SBOM or its role cannot be used, thrown by
  `SbomGenerator.Generate`, and the information that says what a merged input SBOM added.
- **SBM3043** (information): a folder or an installer holds a single-file bundle and no assets file was named, so its
  dependencies are not listed; see *Single-File Publish* above.
- **SBM3044** (error): an entry of the published projects (`--published-project`, `SbomMarkPublishedProjects`) has no id
  or names a version that is not a package version, for example `My.Lib=latest`.
- **SBM3045** (information): the license of a build-only or development component could not be resolved. Nothing of such
  a component ships, so it is not the warning `SBM3004`, which stays for components that ship.
- **SBM3046 to SBM3049** (reviewed license conclusions): the warnings that a conclusion names a version or version range
  that the graph does not resolve (`SBM3046`, not applied), a package that is not in it (`SBM3047`) or a declared
  license that the package no longer declares (`SBM3049`, not applied to that component), and the error, thrown by
  `SbomGenerator.Generate` before anything is generated, that a conclusion is not valid (`SBM3048`).
- **SBM9001** (error): an internal error.

**Unmapped data is restored in the same format**: data of a loaded SBOM that has no place in SbomMark's model (for
example CycloneDX services or vulnerabilities, or SPDX annotations or snippets) is kept with its element and written
back when the document is saved in its own format. A save in the other format cannot carry it and reports each kind as
an SBM2006 warning, with the count. Nothing is dropped silently.

## Deterministic Output

Saving the same content gives byte-identical files on Windows, Linux and macOS and on every target framework:

- The content is written in a canonical order, independent of the input order and of the current culture.
- Files are UTF-8 without a byte order mark, with LF line endings and one final newline.
- Timestamps are written in UTC with whole seconds; fractions of seconds of a loaded timestamp are dropped.

## Document Identity

The CycloneDX serial number and the SPDX document namespace identify an SBOM.

- **Loaded SBOMs**: saving in the same format family keeps the source identity (the CycloneDX serial number and
  version, or the SPDX document namespace). Saving in the other family derives the identity from the source identity,
  so repeated saves give the same result.
- **Generated SBOMs**: the serial number and the namespace are derived from the
  artifact type and the package identity, including its version, and both files of one package share the same UUID.
  This deliberately deviates from the CycloneDX recommendation of a unique serial number for every generated BOM: a
  rebuild of the same package version gives the same identity, which keeps builds reproducible. A published package id
  and version cannot be published again on nuget.org, so two different SBOMs with the same identity do not ship
  together. `--random-identity` (the tool) and `SbomGenerationOptions.RandomIdentity` opt in to random identifiers.

## Embedding SBOMs in a Package

`NupkgSbom.Embed` embeds the SBOMs of a package, and optionally its third-party notices, into the package itself:

```csharp
var result = SbomGenerator.Generate(new SbomGenerationOptions { PackagePath = package, Assets = [assets] });
var diagnostics = NupkgSbom.Embed(package, result.Document, new SbomEmbedOptions
{
    Notices = new SbomNoticesOptions(),
});
```

The call replaces only the SbomMark entries (`_manifest/cyclonedx_1.6/manifest.cdx.json`,
`_manifest/spdx_2.3/manifest.spdx.json` and `_manifest/notices/THIRD-PARTY-NOTICES.md`), keeps every other entry
byte for byte, and replaces the package atomically under an exclusive lock: a failure or a cancelled
`SbomEmbedOptions.CancellationToken` leaves the original package intact. A package that another process holds is
`SBM5009`, a signed package is `SBM5007`, and foreign `_manifest/` entries are kept with `SBM5006`.

## Reading, Verifying and Extracting

`NupkgSbom.ReadEmbedded` reads the SBOM that a package embeds (the CycloneDX one, else the SPDX one, else another SBOM
of the `_manifest/` folder), or returns `null`. `NupkgSbom.Verify` checks the payload of the package against the
embedded SBOMs, or against a document that you pass, and returns the findings `SBM6001` to `SBM6005`; an empty list
means that the SBOMs describe the package. `NupkgSbom.Extract` writes the embedded SBOMs of a final package as files
with the SHA-512 of the package, and the SPDX file under the namespace base of the embedded SBOM (see *Verifying and
Extracting*):

```csharp
var findings = NupkgSbom.Verify(package);
NupkgSbom.Extract(package, "release", [SbomFormat.CycloneDx, SbomFormat.Spdx]);
var site = new SbomExtractOptions { NamespaceBase = "https://example.com/releases/1.0.0" };
NupkgSbom.Extract(package, "site", [SbomFormat.Spdx], site);
```

`SbomExtractOptions.NamespaceBase` writes the SPDX file under that base instead of the base of the embedded SBOM; `null`
(the default) or a blank value keeps the embedded base, and an invalid base throws `SBM3011` before the package is read.

All three only read the package, so they work on a signed package. `Embed` and `Extract` throw
`ArgumentOutOfRangeException` for a format that is not a defined `SbomFormat`. The options copy the lists that you give
them when you set them, so a later change of your list has no effect on the run. To describe a folder instead of a
package, set `SbomGenerationOptions.PayloadDirectory`, `SubjectName` and `SubjectVersion`; the components come from the
`*.deps.json` files of the folder and from the `packages.config` files that `PackagesConfigs` names (with
`PackagesDirectory`), which also work for a package and for an installer.

## Damaged and Hostile Input

SbomMark reads files that you may not control: the SBOMs and packages of your suppliers, the restore files of a build,
and decoration, variable and license policy files from a shared repository or a pull request. A damaged or hostile file
is reported with the diagnostic code of its problem, like any other invalid input, and never ends the process; patterns
cannot stall a run. The reads from packages and trusted package folders, and the restore, variable and input SBOM
files, are limited in size, and the nesting of JSON and YAML is limited (see *Fixed Limits*). An SBOM that you load, a
decoration file, a license policy file and the `*.deps.json` files of a folder that you describe are read whole and are
not size-limited yet: check the size of such a file from an untrusted source before you pass it to SbomMark. The
internal error `SBM9001` means a defect of SbomMark, never a property of your input; report it with the file that
caused it. The readers are fuzz tested with SharpFuzz and libFuzzer, and every input that once broke them is part of
the tests (see `fuzz/README.md` in the repository).

- An SBOM whose strings escape a surrogate without its pair (`"\uD800"`, which JSON allows but which is not text) is
  `SBM1002`; an SBOM with a null element in an array that its format defines, or a CycloneDX timestamp that is not a
  date and time, is `SBM1003`. A null element in a member that the format does not define (an extension of another
  tool) is kept and written back.
- A license expression nested deeper than the limit below is an invalid license: a loaded SBOM replaces it by
  `NOASSERTION` with `SBM1104`, and a decoration or a license policy refuses it. An expression may join any number of
  licenses.
- A package whose entries the zip reader cannot decode (an encryption or compression method that .NET does not
  support), whose embedded SBOM is larger than the limit below, or whose SBOMs to read are more than 32 files or 32 MiB
  in total, is `SBM3007`. Only the SBOMs that are used are read: the two that SbomMark embeds when the package has
  either, else the other SBOMs of its `_manifest/` folder.
- An assets file whose library key is not `name/version`, or whose dependency has no id, is `SBM3001`; a `*.deps.json`
  file whose library has no name is `SBM3019`. NuGet never writes either.
- A variable file whose name or value escapes a surrogate without its pair is `SBM4010`.
- The wildcards of decoration globs and license policy exceptions are matched in time linear in the name or path, so
  a pattern with many wildcards cannot stall a run; a pattern with so many wildcards (about a thousand) that it cannot
  be compiled is an invalid value, `SBM4009` in a decoration and `SBM7305` in a license policy.
- A package URL subpath segment that decodes to `.` or `..` (`%2E`) is dropped like a plain `.` segment.

**Change in 0.2.0**: before 0.2.0, a license expression nested many thousands of levels deep, or a chain of about ten
thousand licenses, ended the process with a stack overflow; an embedded SBOM that expands to more than 2 GiB, an entry
that the zip reader of .NET 11 cannot decode, and a variable file with an unpaired surrogate escaped as an exception
that the API does not document; and the other inputs of the list above, and a pattern whose match timed out, were
the internal error `SBM9001`. A package URL subpath segment `%2E` was kept.

### Fixed Limits

The limits are fixed and cannot be configured. Each is checked on the data that is actually read (never on a size that
a file or an archive header claims), and input beyond it is reported with the code in the table:

| Input | Limit | Beyond the limit |
| :---- | :---- | :--------------- |
| JSON nesting of an SBOM, an assets file or a `*.deps.json` file | 64 levels | `SBM1002`, `SBM3001`, `SBM3019` |
| YAML nesting of a decoration or license policy file | 64 levels | `SBM4001`, `SBM7305` |
| Aliases of a license policy file, expanded | 100,000 nodes | `SBM7305` |
| Parentheses of a license expression | 64 levels | invalid license (`SBM1104` in an SBOM) |
| Variable file | 1 MiB | `SBM4010` |
| Assets file | 128 MiB | `SBM3001` |
| Nuspec | 4 MiB | the nuspec is treated as missing (`SBM3007` for the package that is generated) |
| `packages.config` | 4 MiB | `SBM3036` |
| License or notice file in a package | 4 MiB | the text is ignored |
| SBOM of a dependency package, input SBOM | 16 MiB | `SBM3029`, `SBM3041` |
| SBOM embedded in a package that is read, verified or extracted | 16 MiB | `SBM3007` |
| SBOMs read from one package that is read, verified or extracted | 32 files, 32 MiB in total | `SBM3007` |

The files that you name directly (an SBOM that you load, a decoration file, a license policy file, and the `*.deps.json`
files of a folder that you describe) have no size limit yet, only the nesting limits of the table. See *YAML Version and
Limits* for the rules of the YAML files and *Embedded SBOMs of Dependencies* for the search of a dependency package.

**Change in 0.2.0**: the limits of license expressions and of the SBOMs embedded in a package that is read, verified or
extracted are new, and an SBOM of such a package that is not used is no longer read.

# Diagnostics Reference

This chapter lists every diagnostic code of the catalog, in order, with its severity, what it means and what to do. A
code has one fixed severity, so you can filter and gate by code:

- **Info** is not a failure: the operation completed and the tool exits with 0. Most information means that nothing was
  lost, but some information says that data was left out or could not be merged (for example `SBM3033` for data that
  the model has no place for, or `SBM3031` for build-only components of a dependency SBOM), so read the message when
  the data matters. MSBuild logs it as a message.
- **Warning** means that the operation completed, but data was dropped or changed, or the SBOM lacks something. The
  tool prints `warning CODE: message` and still exits with 0 (`check --fail-on warning`, the default, exits with 1 on
  any warning or error). MSBuild logs a warning, and `TreatWarningsAsErrors` turns the generation and packaging
  warnings (not the conformance findings `SBM7xxx`) into errors; list a code in `WarningsNotAsErrors` or `NoWarn` to
  keep or silence it.
- **Error** has two forms, and the form decides what happens:
  - An error that **stops the operation** (most errors of the 1xxx, 3xxx, 4xxx, 5xxx and 9xxx ranges): the library
    throws an `SbomException` that carries the diagnostic, the tool exits with 1, and MSBuild fails the build. No
    result is produced.
  - An error that is **returned as a finding** (the license policy errors `SBM7301` to `SBM7303` from
    `SbomDocument.Check`, and the errors `SBM6001` to `SBM6005` that `NupkgSbom.Verify` returns): the call completes and
    gives you the list, so a caller of the library must inspect the severity of the findings and decide; nothing is
    thrown. The tool turns them into exit code 1: `verify` on any finding, and `check` when a finding reaches the
    severity of `--fail-on`. `NupkgSbom.Extract` throws `SBM6001`, where `Verify` returns it. Every other error stops
    the operation.

`SBM2002` is reserved: it was a warning for relationship comments that CycloneDX cannot hold, and it is no longer
raised, because the CycloneDX writer keeps them in a component property (decision D59). The code is never reused. The
code `SBM5008` was never assigned.

## Reading and Loading (SBM1xxx)

- **SBM1001** (error): the SBOM file was not found. Remedy: check the path and the working directory.
- **SBM1002** (error): the input is not valid JSON, or a string escapes a surrogate without its pair, which is not
  text. Remedy: the file is truncated or is not JSON (SbomMark reads JSON only); regenerate or download it again.
- **SBM1003** (error): the input is valid JSON, but it is not a CycloneDX or an SPDX SBOM: it lacks the members of a
  format, a value has the wrong type (for example a timestamp that is not a date), or an array that the format defines
  has a null element.
  Remedy: check that the file is an SBOM and not another JSON document; the message names what is missing or wrong.
- **SBM1004** (error): the format or the version is not supported (CycloneDX 1.3 and earlier, SPDX 2.1 and earlier,
  SPDX 3.0). Remedy: produce the SBOM in CycloneDX 1.4 to 1.7 or SPDX 2.2 or 2.3.
- **SBM1101** (warning): dangling references were dropped: a relationship or dependency named an element that the
  document does not have. Remedy: nothing in SbomMark; ask the producer of the SBOM to fix it.
- **SBM1102** (warning): duplicate element references (`bom-ref` or SPDX identifiers) were renamed so that each is
  unique. Remedy: ask the producer of the SBOM to fix it; the message names the renamed elements.
- **SBM1103** (info): an SPDX 2.2 source was written as SPDX 2.3; the save is a revision with a new namespace. Remedy:
  none.
- **SBM1104** (warning): an invalid license expression was replaced by `NOASSERTION`. Remedy: write a valid SPDX license
  expression in the source, or state the license in a decoration.
- **SBM1105** (info): a CycloneDX 1.4 or 1.5 source was written as CycloneDX 1.6. Remedy: none.
- **SBM1106** (info): a CycloneDX 1.7 source was written as CycloneDX 1.6; data that 1.6 cannot hold is reported as
  `SBM2006`. Remedy: none.
- **SBM1107** (warning): the `licenses` of a CycloneDX component or file mix license objects with an expression, hold
  several expressions, or both in one entry, which CycloneDX 1.6 does not allow. A component still keeps every license,
  and a file keeps its first. Remedy: ask the producer of the file to write either license objects or exactly one
  expression; a later save writes a valid form (decision D57).
- **SBM1108** (warning): a loaded SBOM records conflicting conformance waivers for one rule and component: two CycloneDX
  properties of one name with different values, or two SPDX `REVIEW` annotations of the waiver form that say different
  things. The first record is read and shown; the other is kept as unmapped data, so nothing is lost. A recorded waiver
  is never applied by a check, so the conflict changes no finding. Remedy: ask the producer of the file to record one
  waiver for each rule and component (see *Waivers*).

## Saving and Converting (SBM2xxx)

These warnings come from `Save`, one per kind of data with a count, when the target format cannot carry data of the
source. Saving in the format of the source keeps the data, so the remedy for the warnings below is to save in the
source format when the data matters, or to accept the loss.

- **SBM2001** (warning): relationship types that the model cannot represent were dropped. Remedy: save in the source
  format to keep them.
- **SBM2002** (warning, reserved): not raised any more; see above.
- **SBM2003** (warning): the declared license was dropped, because CycloneDX allows one license expression and the
  concluded license is kept. Remedy: use a single identifier or a conjunction of identifiers (`AND`), which is written
  as license objects and keeps both (decision D56), or read the SPDX output, which keeps both.
- **SBM2004** (warning): `LicenseRef` texts inside compound expressions were dropped, because CycloneDX 1.6 cannot carry
  them. Remedy: use a single license for the component, or read the SPDX output.
- **SBM2005** (warning): extra described elements are not marked as described in CycloneDX, which has one subject.
  Remedy: describe one element, or accept.
- **SBM2006** (warning): source data that the model does not carry was dropped (the message names the kind and the
  count, such as `services`, `annotations` or `component scope`). Remedy: save in the source format to keep it.
- **SBM2007** (warning): files with more than one container were nested under the first one, because CycloneDX nests a
  file in one component. Remedy: accept; the SPDX output keeps every containment.
- **SBM2008** (warning): mixed dependency scopes were collapsed to one scope per component: one component is both
  shipped and build-only in the graph. Remedy: look at that component and check whether it ships; a package that only
  the build uses can hide behind it.
- **SBM2009** (warning): hash algorithms that the target format does not support were dropped. Remedy: provide SHA-1,
  SHA-256 or SHA-512, which both formats carry.
- **SBM2010** (warning): extra originators were dropped, because SPDX holds one. Remedy: accept; CycloneDX keeps them.
- **SBM2011** (warning): files without a SHA-1 hash were dropped, because SPDX requires one for a file. Remedy: provide
  a SHA-1 for the files, or accept.
- **SBM2012** (warning): packages were written with `filesAnalyzed` false, so their file containment is not written.
  Remedy: accept, or save in the source format.
- **SBM2013** (warning): extra creating organizations were dropped, because CycloneDX holds one. Remedy: accept.
- **SBM2014** (warning): the creation comment was dropped, because CycloneDX has no field for it. Remedy: accept.
- **SBM2015** (warning): file types were dropped, because CycloneDX has no field for them. Remedy: accept.
- **SBM2016** (warning): restored source data was dropped because the element that it refers to is gone, for example
  after a decoration removed it. Remedy: none, or keep the element.
- **SBM2017** (warning): a CycloneDX signature was removed, because the document was modified and the signature no
  longer matches. Remedy: sign after the last change (SbomMark does not sign SBOMs in 0.1.0).
- **SBM2018** (warning): component kinds that SPDX cannot represent were written as `primaryPackagePurpose` `OTHER`.
  Remedy: accept, or use a kind that SPDX has a purpose for.
- **SBM2019** (info): data components were written as `primaryPackagePurpose` `OTHER`, because SPDX 2.3 has no data
  purpose; the kind is kept in the package comment and read back. Remedy: none (decision D59).

## Generation (SBM3xxx)

- **SBM3001** (error): the restore graph runs, because the `project-assets` detector is selected or by default for a
  package with `--assets`, and no assets file is bound, or the file is missing, not a supported version, or malformed
  (for example a library key that is not `name/version`). Remedy: restore the project and pass
  `--assets obj/project.assets.json`.
- **SBM3002** (error): an assets file is not bound to a target framework, or the bound target is not in the file.
  Remedy: name a target that the file has, for example `"obj/project.assets.json;tfm=net10.0"`.
- **SBM3003** (warning): packages were not found in the local package folders, so their license and supplier are
  unknown; the SBOM lists the dependency with its version range. Remedy: restore first, or add the folder with
  `--package-folder`.
- **SBM3004** (warning): the license of a component that ships could not be resolved. Remedy: state it in a decoration
  override (`license` or `concluded-license`), or review the package and add an `SbomMarkConclude` item. For a sibling
  project of your build that is published in the same release, declare its license in its own project
  (`PackageLicenseExpression`, or a `PackageLicenseFile` that it packs), or pass `--project-license` to the tool (see
  *Licenses of Sibling Projects*).
- **SBM3005** (info): licenses were mapped from known license URLs, as concluded licenses. Remedy: none; correct it with
  a decoration if the mapping is wrong.
- **SBM3006** (warning): the supplier is missing, or repeats the package id or the project name of the assets file,
  which is a name and not an organization (the SDK defaults the authors to the assembly name, which is usually one of
  the two). Remedy: set the supplier (`--supplier`, `SbomMarkSupplier`) to the organization that ships the package.
- **SBM3007** (error): the package or folder is missing, the package is not a readable zip archive (including an entry
  that the zip reader cannot decode) or has no nuspec with an id and a version, an SBOM embedded in the package is
  larger than 16 MiB or the SBOMs that it embeds are more than 32 files or 32 MiB, or a folder lacks its subject name
  and version. The commands that read a package (`verify`,
  `check`, `extract` and `report`) report a missing or broken package with this code. Remedy: check the path and that
  the file is a complete `.nupkg`; give a folder `--subject-name` and `--subject-version`.
- **SBM3008** (warning): the payload is empty. Remedy: check that you named the right package or folder and that it was
  built; it is expected when a decoration supplies all the content.
- **SBM3009** (error): the timestamp is invalid. Remedy: use an ISO 8601 date and time in UTC, or whole epoch seconds.
- **SBM3010** (warning): the package does not declare a license. Remedy: declare one in the project
  (`PackageLicenseExpression`) or set it with a decoration override on the subject; for a folder or an installer pass
  `--subject-license`.
- **SBM3011** (error): the namespace base is invalid (`generate --namespace-base`, `SbomMarkNamespaceBaseUri`,
  `SbomGenerationOptions.NamespaceBase`, `extract --namespace-base` or `SbomExtractOptions.NamespaceBase`).
  Remedy: use an absolute `http` or `https` URI without a query or a fragment.
- **SBM3012** (error): a payload path is unsafe (it leaves the package) or differs from another only by case. Remedy:
  fix the package; treat a package from an untrusted source with care.
- **SBM3013** (info): build-only packages were left out of the SBOM, because of `--build-dependencies exclude`, or
  because `--exclude-package`, `--exclude-implicit-packages` or the MSBuild items and properties for them name them.
  Remedy: none, or use `include` (the default) and remove the exclusions to list them.
- **SBM3014** (warning): the assets graph does not match the packed nuspec: the restore is stale, the assets file
  belongs to another project, or the nuspec is hand-written. Remedy: restore again, pack, and bind the right assets
  file.
- **SBM3015** (warning): license file texts were not found. Remedy: restore the packages so that their license files are
  in the package folders, or state the license in a decoration.
- **SBM3016** (warning): shipped binaries and static libraries cannot be attributed to a component. Remedy: name the
  output assemblies with `--assembly-name`, bind the project of a bundled tool with `;bundled`, or add a decoration
  component whose `files` glob matches the binaries.
- **SBM3017** (warning): components have no resolvable version. Remedy: give the project a version, or name it with
  `--published-project id=version`.
- **SBM3018** (info): reduced file-access guarantees were used for package folders on a file system that is not
  classified as local. Remedy: none; use a local disk for the strongest guarantees.
- **SBM3019** (warning): a `*.deps.json` file of the folder could not be read, so its components are missing. Remedy:
  repair or rebuild the file, or add the dependencies with `--assets` or `--packages-config`.
- **SBM3020** (warning): links in the folder were not followed and are not part of the payload. Remedy: put the real
  files into the folder, as `dotnet publish` does.
- **SBM3021** (warning): a package folder that only the assets file names is not trusted and was skipped. Remedy: add
  the NuGet folder with `--package-folder`, or use `--trust-assets-package-folders` for a file that you control.
- **SBM3022** (warning): the SBOM of an installer hashes the payload files, which are not verified against the
  installed bytes (fallback evidence). Remedy: build on Windows, where the administrative image of the installer is
  made and hashed.
- **SBM3023** (info): the SBOM of an installer describes the payload folder that is bound into the installer. Remedy:
  none.
- **SBM3024** (error): a detector is not known, or the name of a plugin is not valid, is used twice or is the name of a
  standard detector. Remedy: use `project-assets`, `packages-config`, `nuspec` or `embedded-sbom` (or `input-sbom` for
  merged files), each once.
- **SBM3025** (warning): a detector reported a problem, or returned a component without a valid package URL or a
  dependency that is not a component; that data was skipped. Remedy: read the message and fix the evidence or the
  plugin.
- **SBM3026** (error): a detector plugin threw an exception; the message names the detector. Remedy: fix the plugin, or
  leave it out.
- **SBM3027** (info): a detector reported a value (a license, a description or a home page) that differs from the one
  that the SBOM keeps; the message names both and the component property `sbommark:conflict` records it. Remedy: none,
  or correct the value with a decoration.
- **SBM3028** (warning): a detector that you named cannot apply and was ignored (`nuspec` needs a package,
  `project-assets` needs a package or an assets file, `packages-config` needs a file). Remedy: remove it from the
  `--detector` list, or supply its evidence.
- **SBM3029** (warning): an SBOM that a dependency package carries could not be read or is too large and was not merged;
  generation uses the other evidence. Remedy: ask the owner of that package for a valid SBOM.
- **SBM3030** (warning): an SBOM that a dependency package carries does not describe that package (no root, several
  roots, another package as root, or another hash) and was not merged. Remedy: ask the owner of that package.
- **SBM3031** (info): components of the SBOMs that dependency packages carry were left out, in two messages for each
  package: the build-only ones (an upstream scope of `excluded` or a build relationship, or a nuspec dependency whose
  assets do not flow to a consumer as run-time assets), which do not flow to a consumer, and the ones that no
  relationship of the SBOM reaches from its root (the entries of the files that the package ships, for example), which
  are not merged. Remedy: none.
- **SBM3032** (warning): reading an SBOM that a dependency package carries, or an input SBOM, reported a warning of the
  format reader (an invalid license, dangling references); the message names the document and the reader code. Remedy:
  see the code in this chapter (`SBM1101`, `SBM1102`, `SBM1104`, `SBM1107`) and fix the source.
- **SBM3033** (info): reading such an SBOM reported information, or data that the model has no place for was not
  merged. Remedy: none.
- **SBM3034** (info): a standard detector was skipped because the evidence that it reads was not supplied (the restore
  graph without an assets file; the `nuspec` detector runs in its place). Remedy: pass `--assets` for the complete
  graph.
- **SBM3035** (info): the dependencies of the package come from its nuspec alone, so their completeness is unknown.
  Remedy: pass `--assets`, or assert `dependencies-complete` in a decoration.
- **SBM3036** (warning): a `packages.config` file or the folder of its packages could not be used completely (a file
  that is missing, too large or malformed, an entry without a valid id or version, a packages folder that does not
  exist). Remedy: fix the file or the `--packages-dir` folder; the run goes on with the others.
- **SBM3037** (warning): the folder of a package of `packages.config` holds another version than the file lists, so it
  was not used for that entry. Remedy: restore the packages again.
- **SBM3038** (info): no dependency group of the nuspec of a package matches the target framework of its
  `packages.config` entry, so all groups were combined and the completeness is unknown. Remedy: none.
- **SBM3039** (info): how packages are linked was inferred from their content or payload and not declared; each
  component says the basis in `sbommark:linkageBasis`. Remedy: declare the linkage in a decoration where the inference
  is wrong.
- **SBM3040** (info): the folder of the packages of a `packages.config` file that the run read, and how it was found.
  Remedy: none.
- **SBM3041** (error): an input SBOM that you named cannot be used: its role or scope is not valid, the file is missing,
  too large or not a supported SBOM, it describes no component or several, or its root is the subject under another
  role. Remedy: fix the `--input-sbom` value or the file; a named file is evidence, so it never falls back silently.
- **SBM3042** (info): an input SBOM was merged; the message names the file, its root, its role and the components that
  it added. Remedy: none.
- **SBM3043** (info): a folder or an installer holds a single-file bundle, which keeps its dependency manifest inside
  the executable, so its dependencies are not listed. Remedy: pass the `project.assets.json` of the project with
  `--assets`.
- **SBM3044** (error): an entry of the published projects has no id, or names a version that is not a package version
  (for example `My.Lib=latest`). Remedy: write `id` or `id=version` with a real version.
- **SBM3045** (info): the license of a build-only or development component could not be resolved; nothing of it ships.
  Remedy: none; the same finding for a component that ships is `SBM3004`.
- **SBM3046** (warning): a reviewed license conclusion names a version or a version range that the dependency graph does
  not resolve, so the review is stale and it was not applied. Remedy: review the new version and update the item.
- **SBM3047** (warning): a reviewed license conclusion names a package that is not in the dependency graph. Remedy:
  remove the item, or ignore it in a project that does not use the package.
- **SBM3048** (error): a reviewed license conclusion is not valid: no package id, no license, a license that is not an
  SPDX expression (or is a `LicenseRef-`), no reason, a version that is neither a version nor a range, a duplicate, or
  overlapping ranges. Remedy: fix the item that the message names; nothing is generated.
- **SBM3049** (warning): a reviewed license conclusion names a declared license that the package no longer declares, so
  the review is stale and the conclusion was not applied to that component. Remedy: review the package again and update
  the `Declared` and `License` values.
- **SBM3050** (info): components that only the SBOM of a dependency package lists (neither the nuspec of the dependency
  nor your restore graph does) were kept and labeled `sbommark:delivery=upstream-asserted`, counted for each package
  after all the detectors and decorations have run.
  The upstream SBOM asserts them and nothing proves that they are not delivered. Remedy: none; a decoration can state
  their data, and `SBM7308` reports what is still missing.
- **SBM3051** (error): the subject license, package URL or home page of a folder or an installer is not valid:
  `--subject-license` is not an SPDX license expression (`NOASSERTION` and `NONE` are not), `--subject-purl` is not a
  package URL, or `--subject-url` is not an absolute `http` or `https` URL. The message names the option and the value.
  Remedy: fix the value; nothing is generated.
- **SBM3052** (warning): a package that an exclusion list names (`--exclude-package`, `SbomMarkExcludePackage`) ships
  with your package, because the nuspec declares it or reaches it through a dependency, or a payload file belongs to it,
  so it was kept in the SBOM. Remedy: remove the name from the list, or stop shipping the package; the SBOM never
  leaves out what ships.

## Decoration (SBM4xxx)

- **SBM4001** (error): the decoration file was not found or is not valid YAML 1.2, including a file nested deeper than
  64 levels and a NUL or another control character. Remedy: check the path and the YAML; the location gives the line
  and column, and the message the reason (see *YAML Version and Limits*).
- **SBM4002** (error): the schema is missing or is not `sbommark-decoration/1`. Remedy: start the file with
  `schema: sbommark-decoration/1`.
- **SBM4003** (error): an unknown key or a forbidden YAML construct (an anchor, an alias, a tag, a merge key, a
  duplicate key or a second document). Remedy: remove or correct what the message names.
- **SBM4004** (error): a `${name}` variable is not defined. Remedy: define it with `--variable` or a variable file.
- **SBM4005** (error): a relationship reference or the component of a waiver matches nothing (a local id that the file
  does not declare, or that the checked SBOM does not record in `sbommark:decorationId`, a `purl:` that no component
  has (the full package URL, with its qualifiers and subpath), a name or id that an option waiver cannot find), or
  `subject` is used in a document without a subject. Remedy: name an element that exists.
- **SBM4006** (error): a component id is used twice, or a component collides with an element of the document (the same
  key or the same full package URL; a purl that differs only in a qualifier or the subpath is another package); also two
  different texts for one `LicenseRef-` license (two components that each give it their own `license-text-file`; a
  listed identifier such as `MIT` may have a different text for each component); also a rule that is waived twice for
  one component (in a decoration, in the options, or in both with different reasons). Remedy: give the component a
  unique id, give one `LicenseRef-` one text, or keep one waiver.
- **SBM4007** (info): an override matched no component (an override with a `match.purl` that no component has, too).
  Expected in a decoration file that several projects share. Remedy: none, or correct the `match` if it should have
  matched.
- **SBM4008** (warning): a `files` pattern matched no file. Remedy: correct the glob, or remove it.
- **SBM4009** (error): a value is invalid; the message names the key. For a waiver (`waivers:`, `--waive`,
  `SbomMarkWaive`) it is a rule that cannot be waived (a rule about the whole document, a license policy finding or a
  code that is not a rule), a missing or blank reason or reviewer, an `until` that is not a date of the form
  `yyyy-MM-dd`. It is also a name or a package URL that several components match, in a waiver, a relationship end or
  the `match.purl` of an override (the message names the candidates; use the full package URL with its qualifiers and
  subpath, or the decoration id). Remedy: correct the value (see *Waivers* and *Decoration*).
- **SBM4010** (error): a variable file is missing, too large, not valid JSON or not one of its two shapes, or has an
  invalid name, a value that is not a string, or a name or value that is not valid text. Remedy: write a flat JSON
  object of strings, or a VersionMark capture.
- **SBM4011** (error): a file that a component reads its hashes from (`hashes.sha512-file`) is missing, is a folder or
  cannot be read. The message names the component and the resolved path. Remedy: put the file where the path says (a
  relative path is relative to the decoration file), or correct the path.
- **SBM4012** (error): a file that a component takes its license text or copyright from (`license-text-file`,
  `copyright-file`) cannot be used. The message names the component, the key, the path and the reason: the file is not a
  file of the package, differs from the hash that the SBOM records for it, is larger than 4 MiB, is not text (a NUL
  byte), is RTF that cannot be read (unbalanced or nested deeper than 64 groups), has no text, no line matches the
  `copyright-pattern`, the `copyright-line` does not exist, or the decoration is applied to a document, which has no
  package to read the file from. Remedy: ship the file in the package (the `files` of the nuspec), correct the path,
  pattern or line number, or give the text as a literal `license-text` or `copyright`.

## MSBuild and Packaging (SBM5xxx)

- **SBM5001** (error): the pack produced no `.nupkg` package. Remedy: check that the project is packable and the pack
  succeeded.
- **SBM5002** (warning): `Microsoft.Sbom.Targets` is also active in the project (`GenerateSBOM` is `true`). Remedy:
  remove `Microsoft.Sbom.Targets` and the `GenerateSBOM` property once you have compared the results (see *Migrating
  to SbomMark*).
- **SBM5003** (warning): a name or version that you expect (`--expected-name`, `--expected-version`, or a legacy
  property) differs from the nuspec. The nuspec wins. Remedy: fix the property, or the package that was packed.
- **SBM5004** (error): the `dotnet` host that runs the SbomMark tool was not found, or it has no .NET 10 or later
  runtime (`Microsoft.NETCore.App`); the message names the runtimes that it found. The task checks before it starts the
  tool. A host that cannot list its runtimes is not rejected, and a failure of the tool is then `SBM5005`. Remedy:
  install the .NET 10 runtime on the build machine, or run the build with a host that has it.
- **SBM5005** (error): the SbomMark tool failed. Remedy: read the diagnostics before it in the build log.
- **SBM5006** (warning): foreign `_manifest/` entries of the package were kept, such as the SPDX 2.2 manifest of
  `Microsoft.Sbom.Targets`. Remedy: none, or remove the other generator.
- **SBM5007** (error): the package is signed. Remedy: embed the SBOMs before signing.
- **SBM5009** (error): the package is in use by another process. Remedy: close what holds it, and retry.
- **SBM5010** (info): a stale temporary file of an earlier run was removed. Remedy: none.
- **SBM5011** (warning): a dead `SBOMPackage*` property is set, which `Microsoft.Sbom.Targets` ignores. Remedy: remove
  it, or set the matching `SbomMark*` property.
- **SBM5012** (warning): no SBOM was written for the installer: the administrative image needs Windows and no payload
  folder was given. Remedy: build on Windows, or set `SbomMarkMsiPayloadDirectory` (the tool: `--fallback-folder`).
- **SBM5013** (error): the SBOM of an installer or of the output of a project has no subject version, or no payload
  folder. Remedy: for an installer (WiX), set `SbomMarkMsiVersion` or the `Version` of the project, and, when
  `SbomMarkMsiInstallSboms` is `true`, `SbomMarkMsiPayloadDirectory` (the folder that the installer harvests its files
  from). For the output of a project (Visual C++ and other non-SDK-style projects), set `SbomMarkSubjectVersion` or
  the `Version` of the project, and `SbomMarkPayloadDirectory` or `OutDir` for the folder to describe.
- **SBM5014** (error): the SBOMs of the output of a project would be written inside the folder that they describe.
  Remedy: write them to another folder.

## Verification (SBM6xxx)

All are errors that `NupkgSbom.Verify` **returns** as findings (not thrown; a library caller inspects the list, and an
empty list means that the SBOMs describe the package), and `verify` exits with 1 on any of them. `Extract` throws
`SBM6001` instead.

- **SBM6001** (error): the package has no embedded SBOM. `verify`, `check`, `report` and `extract` all report it, with
  exit code 1, and `extract` writes no file. Remedy: embed one (`generate --embed`, or pack with the extension), or
  verify against a file with `--sbom`.
- **SBM6002** (error): the hash of a file does not match the SBOM, so the package changed after the SBOM was made.
  Remedy: rebuild the package, or investigate the change.
- **SBM6003** (error): the package contains files that the SBOM does not list. Remedy: regenerate the SBOMs.
- **SBM6004** (error): the SBOM lists files that the package does not contain. Remedy: regenerate the SBOMs.
- **SBM6005** (error): the embedded CycloneDX and SPDX SBOMs disagree. Remedy: regenerate both from the same run.

## Conformance and License Policy (SBM7xxx)

The rule findings of the profiles are warnings, and they name the number of affected components. SbomMark flags
information that is missing and never invents it. The component rules evaluate the components that ship (see *Scope
of Delivery*). A rule that fails only for components that the SBOM of a dependency package alone describes is reported
as `SBM7308` (see *Upstream Findings*) instead of its own code.

- **SBM7001** to **SBM7008** (warning), profile `ntia-2021`: **SBM7001** components have no supplier (set the supplier,
  or a decoration `supplier`); **SBM7002** no name (fix the source SBOM); **SBM7003** no version (give the component
  a `version`); **SBM7004** no unique identifier (give it a `purl` or a `cpe`); **SBM7005** a component that no
  dependency relationship includes (add a `depends-on` relationship from the subject); **SBM7006** the SBOM names no
  author (set the author); **SBM7007** the SBOM has no timestamp (set the timestamp); **SBM7008** a component has no
  dependencies and no statement whether that is complete (set `dependencies-complete` in a decoration).
- **SBM7101** to **SBM7104** (warning), profile `cisa-2025`: **SBM7101** components have no hash (give added
  components `hashes`; for the package itself, `extract` writes SBOMs that carry its hash); **SBM7102** no license (set
  `license` in a decoration); **SBM7103** the SBOM names no generation tool (SBOMs that SbomMark generates name it);
  **SBM7104** the SBOM records no generation context (SBOMs that SbomMark generates record it).
- **SBM7201** to **SBM7216** (warning), profile `bsi-tr-03183-2`: **SBM7201** the creator has neither an email address
  nor a URL (set the author email or URL); **SBM7202** no timestamp (set it); **SBM7203** components have no creator
  with an email address or a URL (set the manufacturer URL, or a decoration `manufacturer`); **SBM7204** no name or no
  version (fix the source); **SBM7205** no file name (set `filename` in a decoration); **SBM7206** no statement of
  whether the dependencies and contents are complete (set `dependencies-complete`; a dependency that carries an SBOM of
  SbomMark with such a statement passes it on); **SBM7207** no distribution
  (concluded) license (set `concluded-license`, add a reviewed `SbomMarkConclude` item, or use
  `SbomMarkConcludeFromDeclared` as a policy); **SBM7208** no SHA-512 of the deployable form (set `hashes.sha512`, or
  `extract` for the package); **SBM7209** no executable, archive or structured property (no decoration key sets it:
  leave the profile out when it does not apply); **SBM7210** the format or version is not accepted (an SPDX 2.x
  document always gets it; use CycloneDX); **SBM7211** the SBOM contains vulnerability data, which the guideline
  excludes (remove it); **SBM7212** a source repository that is not recorded as the source URI (set `source`, on a
  decoration component or override);
  **SBM7213** a deployable form without a distribution URI (set `download`); **SBM7214** no original (declared) license
  expression (set `license`); **SBM7215** no other unique identifier (set `purl` or `cpe`); **SBM7216** no SBOM URI,
  which `Save` writes, so it appears for a loaded document that lacks one.
- **SBM7301** (error, returned by `Check` as a finding): components use a denied license. Remedy: replace the component,
  or add an `exceptions` entry with a reason to the license policy.
- **SBM7302** (error, returned as a finding): components use a license that the allow list does not permit. Remedy:
  replace the component, add the license to `allow`, or add an exception with a reason.
- **SBM7303** (error, returned as a finding): components have no license assertion, which the policy forbids
  (`noassertion: error`). Remedy: set the license in a decoration.
- **SBM7304** (warning): components have no license assertion (the default of `noassertion`). Remedy: set the license in
  a decoration.
- **SBM7305** (error): the license policy file is missing or invalid, including YAML beyond the bounds of *YAML Version
  and Limits* (nesting deeper than 64 levels, aliases that expand beyond 100,000 nodes, a repeated key, a tag outside
  the YAML 1.2 Core schema, a second document); a YAML error names its line and column. Remedy: fix the path or the
  YAML of the policy.
- **SBM7306** (error): the conformance profile is not known; the message lists the known names. Remedy: use
  `ntia-2021`, `cisa-2025`, `bsi-tr-03183-2` or `none`.
- **SBM7307** (info): the component rules did not evaluate components that do not ship (build and development
  dependencies, CycloneDX `scope: excluded`); the message gives the count and up to five names. Remedy: none, or
  evaluate them with `--include-excluded` (`check`) or `--conformance-include-excluded` (`generate`).
- **SBM7308** (warning): a conformance rule fails for components that only the SBOM of a dependency package describes
  (their only detector is `embedded-sbom`), so the data is missing upstream and SbomMark cannot fill it in. One finding
  for each failed rule replaces the rule code (`SBM7001` and the like): the message names the rule and its title, the
  number and the names of the components, and `upstream: {package URL} {path}`; the clause is the clause of the rule. It
  is the default of `SbomMarkUpstreamConformance` (`--upstream-conformance warn`), it does not fail `sbommark check`
  (the summary names these warnings apart), and `TreatWarningsAsErrors` does not promote it. Remedy: set the supplier or
  the other data in a decoration for the component (the finding is then resolved), ask the owner of the upstream package
  to fix its SBOM, or set the mode to `ignore`.
- **SBM7309** (error): the same finding when `SbomMarkUpstreamConformance` or `--upstream-conformance` is `error`; it
  fails `check`, `generate` and the pack. Remedy: as for `SBM7308`.
- **SBM7310** (info): with `ignore` the upstream findings are not reported, and this information gives their number and
  the codes of the rules, so nothing is dropped without a trace. Remedy: none.
- **SBM7311** (error, written by the tool): the conformance gate failed: `generate --conformance-fail-on warning|error`
  (the MSBuild property `SbomMarkConformanceFailOn`) found that many findings at or above the severity, the upstream
  warnings `SBM7308` not counted. The report file is written first and the SBOMs are written too. Remedy: fix the
  findings (see the report or `--verbose`), or leave the gate at `none`.
- **SBM7312** (warning): a conformance waiver that you gave (`--waive`, a decoration, `SbomCheckOptions`) is stale: it
  names a rule and a component, but the rule produced no
  finding for the component (it has since been fixed, or states its completeness), or the component is not evaluated
  because it does not ship (the message says so). The message names the rule, the component, the reviewer and the
  reason. It counts as a warning in the summary and fails a `warning` gate; `TreatWarningsAsErrors` does not promote it.
  A waiver that the SBOM only records is never stale. Remedy: remove the waiver, or evaluate the component
  (`--conformance-include-excluded`) if that was meant (see *Waivers*).
- **SBM7313** (warning): a conformance waiver that you gave has expired: its `until` date is before the UTC date of the
  creation time
  of the SBOM (or the SBOM has no timestamp to compare it with). The finding that it excused is reported again, so the
  expiry counts twice. Remedy: fix the finding, or review the waiver and give it a later `until` date (see *Waivers*).

## Schema Validation (SBM8xxx)

The findings of `sbommark validate`, written by the tool and never returned by the library. `SBM8001` to `SBM8003` are
printed for the file, and the tool exits with 1 for a file with one of them; `SBM8004` stops the command.

- **SBM8001** (error): the document violates the official JSON schema of its format and version. One finding for each
  violation, with the location in the document (`#/components[0].type`), the kind of violation and the line; the tool
  prints at most 100 for a file. Remedy: fix the producer of the document; the location says which member is wrong.
- **SBM8002** (error): the document is larger than 16 MiB, or cannot be read for validation: the schema engine cannot
  parse it (for example it is nested more than 64 levels deep) or cannot convert a number (for example an integer
  beyond 64 bits). Remedy: validate a smaller document, or fix the producer.
- **SBM8003** (error): no schema is embedded for the format or version. A guard: a version that SbomMark does not read
  is refused earlier with `SBM1004`. Remedy: none; report it.
- **SBM8004** (error): an embedded schema resource is missing, which means that the package is damaged. Remedy:
  reinstall the package, or report it as an issue.

## Internal (SBM9xxx)

- **SBM9001** (error): an internal error occurred; the inner exception has the cause. Remedy: report it, with the
  command and the message, as an issue of the SbomMark repository.

# Examples

## Example 1: Basic Usage

```bash
sbommark
```

## Example 2: Self-Validation with Results

```bash
sbommark --validate --results validation-results.trx
```

## Example 3: Silent Mode with Logging

```bash
sbommark --silent --log tool-output.log
```

## References

External specifications and guidelines that this guide relies on:

- CycloneDX Specification, version 1.6 (ECMA-424), OWASP CycloneDX: <https://cyclonedx.org/docs/1.6/json/>. SbomMark
  reads versions 1.4 to 1.7 and writes 1.6.
- SPDX Specification, version 2.3, The Linux Foundation: <https://spdx.github.io/spdx-spec/v2.3/>. SbomMark reads
  versions 2.2 and 2.3 and writes 2.3.
- The Minimum Elements For a Software Bill of Materials (SBOM), U.S. Department of Commerce, National
  Telecommunications and Information Administration (NTIA), July 2021:
  <https://www.ntia.gov/report/2021/minimum-elements-software-bill-materials-sbom>.
- 2025 Minimum Elements for a Software Bill of Materials (SBOM), draft for comment, Cybersecurity and Infrastructure
  Security Agency (CISA), August 2025:
  <https://www.cisa.gov/resources-tools/resources/2025-minimum-elements-software-bill-materials-sbom>.
- BSI TR-03183-2: Cyber Resilience Requirements for Manufacturers and Products, Part 2: Software Bill of Materials
  (SBOM), version 2.1.0, German Federal Office for Information Security (BSI):
  <https://www.bsi.bund.de/DE/Themen/Unternehmen-und-Organisationen/Standards-und-Zertifizierung/Technische-Richtlinien/TR-nach-Thema-sortiert/tr03183/TR-03183_node.html>.
- NuGet license expressions (the `license` element of the nuspec and `PackageLicenseExpression`), Microsoft:
  <https://learn.microsoft.com/en-us/nuget/reference/nuspec#license>, built on the SPDX license expression syntax
  (SPDX Specification 2.3, Annex D).
