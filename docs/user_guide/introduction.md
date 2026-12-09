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

SbomMark is in early development: the packages are scaffolded and SBOM generation is not implemented
yet. This guide describes the command-line tool as it is today.

## Scope

This user guide covers:

- Installation instructions
- Usage examples for common tasks
- The built-in `sbommark help` command
- Command-line options reference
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
core library it uses and a note that SBOM generation is not implemented yet:

```bash
sbommark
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
