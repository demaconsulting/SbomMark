### ExtractCommand

![Commands Structure](CommandsView.svg)

#### Purpose

`ExtractCommand` is the `extract` command: it writes the SBOMs of a final package as standalone files that carry the
hash of the package (decision D19). Its single responsibility is to connect the command line to `NupkgSbom.Extract`; it
contains no SBOM logic.

#### Data Model

The unit is a static class and holds no state. `Name` is `extract`.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — the options and the output channels.
- *Returns*: `void`; the result is the files and the exit code of the context.
- *Preconditions*: `context.Command` is `extract`.
- *Postconditions*: One file per requested format is in the folder of `--output`, and the command has printed
  `Wrote {path}` for each; or nothing was written and the exit code is 1.

The method reads the one input and the options `--output` (required), `--format` (`cyclonedx`, `spdx` or `all`, the
default) and `--namespace-base` (optional) before any work, with the same parser as the `generate` command for the
format. It calls `NupkgSbom.Extract` with an `SbomExtractOptions` whose `NamespaceBase` is the value of
`--namespace-base`, writes the diagnostics of the writers with `Context.WriteDiagnostic`, and names the files after the
package as `generate` does. The core library writes the SPDX file under the namespace base of `--namespace-base`, or
else under the base of the embedded document (decision D72); the option has the name and the rule of
`generate --namespace-base`.

#### Error Handling

An `SbomException` (SBM3011 for an invalid `--namespace-base`, SBM3007 for a missing package, a file that is not a
readable package, an embedded SBOM larger than 16 MiB, or more than 32 SBOMs or 32 MiB of SBOMs to read, SBM6001 when
the package has no SBOM of a requested format, SBM1002 to SBM1004, SBM9001) is written with `Context.WriteFailure`,
which sets the exit code to 1. A call without exactly one input, without `--output` or with an invalid `--format`
throws `ArgumentException`, which `Program.Main` reports as `Error: {message}` with exit code 1.

#### Dependencies

- **Context** — the options, `WriteLine`, `WriteDiagnostic` and `WriteFailure`.
- **GenerateCommand** — the parser of the `--format` value.
- **SbomMarkCore public API** — `NupkgSbom`, `SbomFormat`, `SbomDiagnostic` and `SbomException`.

#### Callers

- **Program** — dispatches the command `extract` to `Run`.
