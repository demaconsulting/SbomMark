# Introduction

The workflow below is a placeholder: replace its TODO boxes to show how users prepare inputs, run your
tool locally or in a CI pipeline, get its outputs, and use them.

![Placeholder workflow diagram: replace the TODO boxes to show how users prepare inputs, run your tool, get
its outputs, and use them](workflow.svg)

## Purpose

SbomMark generates CycloneDX and SPDX software bills of materials (SBOMs) during .NET builds and embeds
them in NuGet packages and installers. It is delivered as three packages that share one engine:

- **DemaConsulting.SbomMark**: the core library, for tools that embed SBOM generation.
- **DemaConsulting.SbomMark.MSBuild**: the MSBuild extension, which generates the SBOMs of a project
  during `dotnet pack`.
- **DemaConsulting.SbomMark.Tool**: the command-line tool, `sbommark`.

SbomMark is in early development. The core library loads CycloneDX and SPDX SBOMs and saves them in either format
(see *Core Library*); SBOM generation, the SBOMs of the MSBuild extension and the SBOM commands of the tool are not
implemented yet. This guide describes the command-line tool and the core library as they are today.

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

Install the tool globally using the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.SbomMark.Tool
```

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
for; repeat it for more files, and quote the value because `;` ends a shell command. The files are named after the
package: `My.Lib.1.0.0.cdx.json` and `My.Lib.1.0.0.spdx.json`. Further options:

- `--format cyclonedx|spdx|all` (default `all`) and `--output <folder>` (default: the current folder)
- `--kind`, `--supplier`, `--author`, `--author-url`, `--author-email` and `--manufacturer-url` describe the package
- `--published-project <id>` (repeatable) names projects that are published as packages in the same release
- `--build-dependencies include|exclude` (default `include`) and `--conclude-from-declared`
- `--decoration <file>` applies a decoration file to the generated SBOMs, and `--variable <name>=<value>` (repeatable)
  gives its `${name}` variables (see *Decoration* below)
- `--timestamp`, `--deterministic-timestamp`, `--namespace-base` and `--random-identity` control the identity of the
  document; the same inputs and the same time stamp give identical files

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
lists build-time and development-only components in a separate section. `--notices` writes the third-party notices
instead (every redistributed component, without versions); only `--depth`, `--title` and `--output` apply to it.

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

The `--result` option is an accepted alias for `--results`.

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

Total Tests: 2
Passed: 2
Failed: 0
```

### Validation Tests

Each test proves specific functionality works correctly:

- **`SbomMarkTool_VersionDisplay`** - `--version` outputs a valid version string.
- **`SbomMarkTool_HelpDisplay`** - `--help` outputs usage and options information.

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

Unrecognized arguments cause the tool to print an error message to standard error and exit
with a non-zero exit code. For example:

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
| `-?`, `-h`, `--help` | Display help message |
| `--silent` | Suppress console output |
| `--validate` | Run self-validation |
| `--results <file>`, `--result <file>` | Write validation results to file (TRX or JUnit format) |
| `--depth <#>` | Set heading depth for markdown output (default: 1) |
| `--log <file>` | Write output to log file |

# Core Library

The core library, package `DemaConsulting.SbomMark`, is the engine that the tool and the MSBuild extension share, and
other tools can embed it. It targets `netstandard2.0`, `net10.0` and `net11.0`, so it also runs on .NET Framework.
Add it to a project with the .NET CLI:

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
```

Components are added with their files (matched case-sensitively; `*` stays within a folder, `**` crosses folders),
overrides change the components they match by purl or by name glob (and optional exact version), and relationships
join the subject, the components of the file and, by `purl:`, the components of the document. Applying the same
decoration twice gives the same result as once, and a decoration that cannot be applied (a component that collides
with an existing one, SBM4006; a reference that matches nothing, SBM4005) changes nothing.

During generation, set `SbomGenerationOptions.Decoration` (or give `--decoration` and `--variable` to
`sbommark generate`) so that the decoration is applied before the document is written. When build-time packages are
left out of the SBOM, an override that names one by purl (or by name together with a `scope`), or a relationship that
names it by `purl:`, keeps that package so that the decoration can promote it to shipped. The decoration properties of
the MSBuild extension arrive with the MSBuild integration.

## Formats

- **Read**: CycloneDX 1.4 to 1.7 JSON, and SPDX 2.2 and 2.3 JSON.
- **Written**: CycloneDX 1.6 JSON and SPDX 2.3 JSON. Each format is written directly from the document's content, so
  both files of one document list the same components, versions, identifiers, hashes, licenses, suppliers,
  dependencies and completeness statements; no format is converted into the other.
- **Detection**: the format and version are detected from the content, never from the file name, so a misnamed file
  still loads.
- **Not supported**: CycloneDX 1.3 and earlier, SPDX 2.1 and earlier, and SPDX 3.0 are rejected with SBM1004, which
  names the detected format and version.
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
`Error`), a message and, when known, a location. Its text form is `CODE: message`, followed by the location in
parentheses. A load that fails throws an `SbomException` whose `Diagnostics` hold the error. The codes reported today:

- **SBM1001 to SBM1004** (errors, thrown by `Load`): the file was not found, the input is not valid JSON, the input is
  not an SBOM, or the format or version is not supported.
- **SBM1101, SBM1102 and SBM1104** (warnings, in `LoadDiagnostics`): dangling references were dropped, duplicate
  element references were renamed, or invalid license expressions were replaced by `NOASSERTION`.
- **SBM1103, SBM1105 and SBM1106** (information, returned by `Save`): an SPDX 2.2 source was written as SPDX 2.3, or
  a CycloneDX 1.4, 1.5 or 1.7 source was written as CycloneDX 1.6.
- **SBM2001 to SBM2018** (warnings, returned by `Save`): one warning per kind of data that the target
  format cannot carry, with a count. Examples are relationship types (SBM2001), source data that the model does not
  carry (SBM2006), hash algorithms that the format does not support (SBM2009) and files without a SHA-1 in SPDX
  (SBM2011). SBM2016 reports restored data whose element is gone, and SBM2017 a signature that a revision removed.
- **SBM4001 to SBM4009** (decoration): errors thrown by `SbomDecoration.Load` and `Parse` (with the file, line and
  column) and by `SbomDocument.Apply`, and the warnings SBM4007 (an override matched nothing) and SBM4008 (a file
  pattern matched nothing) that `Apply` returns. See *Decoration* below.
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
- **Generated SBOMs** (generation arrives in a later release): the serial number and the namespace are derived from the
  artifact type and the package identity, including its version, and both files of one package share the same UUID.
  This deliberately deviates from the CycloneDX recommendation of a unique serial number for every generated BOM: a
  rebuild of the same package version gives the same identity, which keeps builds reproducible. A published package id
  and version cannot be published again on nuget.org, so two different SBOMs with the same identity do not ship
  together. An opt-in for random identifiers comes with generation.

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

N/A
