### CheckCommand

![Commands Structure](CommandsView.svg)

#### Purpose

`CheckCommand` is the `check` command: it checks an SBOM against conformance profiles and a license policy and makes
the result usable by people (the findings, a Markdown report) and by pipelines (the exit code, decision D18). Its single
responsibility is to connect the command line to `SbomDocument.Check`; it contains no conformance rule.

#### Data Model

The unit is a static class and holds no state. `Name` is `check` and `DefaultProfile` is `bsi-tr-03183-2`.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — the options and the output channels.
- *Returns*: `void`; the result is the output and the exit code of the context.
- *Preconditions*: `context.Command` is `check`.
- *Postconditions*: The findings are on standard output; the exit code of the context is 1 when a finding reached the
  severity of `--fail-on`, or when the check could not run.

The method reads the one input and the options `--profile`, `--policy`, `--report`, `--fail-on`,
`--upstream-conformance` (decision D69, `warn`, `error` or `ignore`) and the flag
`--include-excluded` before any work.
It loads the input: a file with `SbomDocument.Load`, or for a `.nupkg` the first of the `.cdx.json`, the `.spdx.json`
and any other `.json` entry of the `_manifest/` folder. It builds the `SbomCheckOptions` (`IncludeExcluded` from the
flag, `UpstreamConformance` from the option), calls `Check`, and prints `Context.FormatDiagnostic` of each finding (the
SBM7307 information as an `info` line
among them), then `No findings.` or `{n} finding(s): {e} error(s), {w} warning(s).`; the summary counts only warnings
and errors, so a document whose only finding is the information reads `No findings.`. The upstream data-quality warning
SBM7308 is neither counted as a warning nor as failing: the summary names it apart (`{u} upstream data-quality
warning(s) (SBM7308) do not fail the check.`), because the default setting reports the gaps that only an upstream SBOM
causes without failing a consumer's check; SBM7309 is an error and is counted like any error.
With `--report` it writes the Markdown report. Finally it counts the findings at or above the `--fail-on` severity,
except SBM7308, and,
when there are any, writes `Check failed: {n} finding(s) at or above {severity}.` with `WriteError`, which sets the exit
code; the information never reaches that severity.

The findings go to standard output even when they are errors, because they are the result of the command and not a
failure of it; only the final line and the failures below go to standard error.

**BuildReport**: Builds the Markdown report: a title at the heading depth of `--depth`, the input name, the profiles, a
line `Components that do not ship: evaluated` when `--include-excluded` was given, and the policy, then `No findings.`
when there is no warning and no error, and a table of severity, code, finding and clause when there is any finding
(including the SBM7307 information). Pipes and line breaks in a cell are
escaped, the text has LF line endings, and the file is written as UTF-8 without a byte order mark.

#### Error Handling

An `SbomException` of the load or of the check (SBM1001 to SBM1004, SBM7305, SBM7306, SBM9001) is written with
`Context.WriteDiagnostic`, which sets the exit code to 1, and the command ends. A missing input, a second input, or a
`--fail-on` value other than `error` or `warning`, or an `--upstream-conformance` value other than `warn`, `error` or
`ignore`, throws `ArgumentException`; a missing package throws
`FileNotFoundException` and a package without an SBOM throws `InvalidDataException`. `Program.Main` reports these as
`Error: {message}` with exit code 1.

#### Dependencies

- **Context** — the options, `WriteLine`, `WriteError`, `WriteDiagnostic` and `FormatDiagnostic`.
- **PathHelpers** — creates the folder of the report file.
- **SbomMarkCore public API** — `SbomDocument`, `SbomCheckOptions`, `SbomDiagnostic` and `SbomException`.
- **.NET BCL** — `ZipFile` and `File`.

#### Callers

- **Program** — dispatches the command `check` to `Run`.
