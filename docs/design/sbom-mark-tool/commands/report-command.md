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
- `--group none|license|supplier` (a grouped table leaves out the grouped-by column, decision D66),
  `--dependencies direct|all`, `--third-party-only`, `--build-dependencies` and
  `--purl` (the Purl column, off by default, decision D64), which become `SbomReportOptions`;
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

The command loads the SBOM, writes the report into memory, and then writes the memory to its destination, so that a
failure leaves no partial file. An input that ends in `.nupkg` is read with `NupkgSbom.ReadEmbedded`, which prefers the
CycloneDX SBOM under `_manifest/`, then SPDX, then any other SBOM of the folder.

#### Error Handling

A bad argument throws `ArgumentException`: anything but one input, an invalid `--group` or `--dependencies` value.
An output file that cannot be written throws an `IOException`; `Program.Main` reports it as an expected error with exit
code 1. An SBOM or package that is missing or unreadable is a `SbomException` with coded diagnostics (for example
SBM1001 for an SBOM file, SBM3007 for a package that does not exist or is not a zip archive), which the command reports
before it returns. A package that embeds no SBOM is reported by the command itself as the error SBM6001
(`Context.WriteCodedError`), the finding that `check`, `verify` and `extract` give for the same package, and
`Context.ExitCode` is 1.

#### Dependencies

- **Context** — the options and positional argument, `WriteText`, `WriteLine`, `WriteDiagnostic` and
  `WriteFailure`.
- **SbomMarkCore** — `SbomDocument.Load`, `WriteDependencyReport`, `WriteThirdPartyNotices` and the option types,
  all through the public API.
- **PathHelpers** — `CreateParentDirectory` creates the folder of the output file.

#### Callers

- **Program** — `Program.Run` calls `ReportCommand.Run` when the command is `report`.
