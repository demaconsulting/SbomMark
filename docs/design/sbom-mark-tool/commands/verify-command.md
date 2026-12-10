### VerifyCommand

![Commands Structure](CommandsView.svg)

#### Purpose

`VerifyCommand` is the `verify` command: it checks that the SBOMs of a package still describe its payload, and makes the
result usable by people (the findings) and by pipelines (the exit code). Its single responsibility is to connect the
command line to `NupkgSbom.Verify`; it contains no comparison logic.

#### Data Model

The unit is a static class and holds no state. `Name` is `verify`.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — the options and the output channels.
- *Returns*: `void`; the result is the output and the exit code of the context.
- *Preconditions*: `context.Command` is `verify`.
- *Postconditions*: Each finding is printed with `Context.WriteDiagnostic`, which sets the exit code to 1 for an error,
  which every discrepancy is; when no error was found the command prints `{package} matches its embedded SBOM.` (or
  `matches {file}.` with `--sbom`).

The method reads the one input and the option `--sbom` before any work. Without `--sbom` it calls
`NupkgSbom.Verify(package)`; with it, `NupkgSbom.Verify(package, SbomDocument.Load(file))`. The package is only read.

#### Error Handling

An `SbomException` (SBM3007 for a missing package or a file that is not a package, SBM1001 to SBM1004 for the SBOM file
or an invalid embedded SBOM, SBM9001) is written with `Context.WriteFailure`, which sets the exit code to 1. A call
without exactly one input throws `ArgumentException`, which `Program.Main` reports as `Error: {message}` with exit
code 1.

#### Dependencies

- **Context** — the options, `WriteLine`, `WriteDiagnostic` and `WriteFailure`.
- **SbomMarkCore public API** — `NupkgSbom`, `SbomDocument`, `SbomDiagnostic` and `SbomException`.

#### Callers

- **Program** — dispatches the command `verify` to `Run`.
