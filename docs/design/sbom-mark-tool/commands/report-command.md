### ReportCommand

![Commands Structure](CommandsView.svg)

#### Purpose

`ReportCommand` implements `sbommark report`: it writes the Markdown dependency report, or the third-party
notices, of an SBOM or of the SBOM embedded in a package. It is a thin caller of the report writers of
`SbomDocument` in SbomMarkCore and holds no report logic of its own.

#### Data Model

**Name**: `string` constant — `report`, the command word that `Program` dispatches on.

The command is stateless: a static class with no instance state. Its input is the `Context`:

- the one positional argument: an SBOM file (CycloneDX or SPDX JSON), or a `.nupkg` package;
- `--output <file>` (default standard output), `--title <text>`, and the global `--depth` (the heading depth of the
  title, default 1);
- `--group none|license|supplier`, `--dependencies direct|all`, `--third-party-only` and `--build-dependencies`,
  which become `SbomReportOptions`;
- `--notices`, which selects `SbomNoticesOptions` (depth and title only) instead.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — holds the options and receives the output.
- *Returns*: `void`.
- *Preconditions*: `context` is not null and names the `report` command.
- *Postconditions*: The text is on the output of the context (`Context.WriteText`) or in the `--output` file,
  written as UTF-8 without a byte order mark with LF line endings; the folder of the file was created. The
  diagnostics of the load were written to standard error, so that standard output holds only the Markdown. When the
  SBOM cannot be loaded, the diagnostics of the `SbomException` are reported through `Context.WriteFailure`,
  `Context.ExitCode` is 1 and nothing is written.

The command loads the SBOM, writes the report into memory, and then writes the memory to its destination, so that
a failure leaves no partial file. An input that ends in `.nupkg` is opened as a zip archive and the SBOM is the
entry under `_manifest/` that ends in `.cdx.json`, else `.spdx.json`, else any other `.json` (entries in ordinal
order). This is the reader of this change; the package reader of the Packaging subsystem replaces it later.

#### Error Handling

A bad argument throws `ArgumentException`: anything but one input, an invalid `--group` or `--dependencies` value.
A package that does not exist throws `FileNotFoundException`, one that is not a zip archive or holds no SBOM throws
`InvalidDataException`, and an output file that cannot be written throws an `IOException`; `Program.Main` reports
all of them as expected errors with exit code 1. An SBOM that is missing or invalid is a `SbomException` with coded
diagnostics (for example SBM1001), which the command reports before it returns.

#### Dependencies

- **Context** — the options and positional argument, `WriteText`, `WriteLine`, `WriteDiagnostic` and
  `WriteFailure`.
- **SbomMarkCore** — `SbomDocument.Load`, `WriteDependencyReport`, `WriteThirdPartyNotices` and the option types,
  all through the public API.
- **PathHelpers** — `CreateParentDirectory` creates the folder of the output file.

#### Callers

- **Program** — `Program.Run` calls `ReportCommand.Run` when the command is `report`.
