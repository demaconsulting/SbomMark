### GenerateCommand

![Commands Structure](CommandsView.svg)

#### Purpose

`GenerateCommand` implements `sbommark generate`: it writes the CycloneDX and SPDX SBOMs of a `.nupkg` package. It
is a thin caller of `SbomGenerator` and `SbomDocument` in SbomMarkCore and holds no SBOM logic of its own.

#### Data Model

**Name**: `string` constant — `generate`, the command word that `Program` dispatches on.

The command is stateless: a static class with no fields. Its input is the `Context`:

- `--nupkg <file>` (required), `--assets <file>[;tfm=<tfm>[,<tfm>]][;rid=<rid>]` (repeatable), `--kind`,
  `--supplier`, `--author`, `--author-url`, `--author-email`, `--manufacturer-url`, `--published-project <id>`
  (repeatable), `--timestamp`, `--deterministic-timestamp`, `--namespace-base` (values passed to
  `SbomGenerationOptions` unchanged);
- `--build-dependencies include|exclude` (default `include`), `--conclude-from-declared`, `--random-identity` and
  `--conformance <profiles>|none` (default `bsi-tr-03183-2`, the profile names separated by `;` or `,`; they become
  `SbomGenerationOptions.ConformanceProfiles`, and the warnings of the failed rules are part of the diagnostics that the
  command prints);
- `--decoration <file>` and `--variable <name>=<value>` (repeatable), which the command loads with
  `SbomDecoration.Load(path, variables)` and passes as `SbomGenerationOptions.Decoration`; an invalid file is a
  `SbomException` that is reported through `Context.WriteFailure` before any work, and a `--variable` that is not
  `name=value`, or without `--decoration`, is an `ArgumentException`;
- `--format cyclonedx|spdx|all` (default `all`) and `--output <folder>` (default the current folder).

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — holds the options and receives the output.
- *Returns*: `void`.
- *Preconditions*: `context` is not null and names the `generate` command.
- *Postconditions*: One file per requested format is in the output folder, named after the package file without
  its `.nupkg` extension, with `.cdx.json` or `.spdx.json`; the folder was created when it did not exist. Each
  diagnostic of the generator and of the writers was reported through `Context.WriteDiagnostic`, and a line
  `Wrote {path}` was written per file. When the generator throws a `SbomException`, its diagnostics are
  reported through `Context.WriteFailure`, so `Context.ExitCode` is 1, and no file is written.

The command reads and checks every option first, builds `SbomGenerationOptions`, calls `SbomGenerator.Generate`,
and saves the document with `SbomDocument.Save` once per format. An `--assets` value is split at `;`: the first
part is the path, `tfm=` takes a comma-separated list and `rid=` one identifier. A value without `tfm=` gets an
empty list of target frameworks, which the generator reports as SBM3002.

#### Error Handling

A bad argument throws `ArgumentException`, which `Program.Main` prints as `Error: {message}` with exit code 1:
a missing `--nupkg`, an invalid `--format` or `--build-dependencies` value, an empty `--assets` path or an
`--assets` part that is not `tfm=` or `rid=`, and an unknown `--kind` (rejected by the generator). An error of
the generator is a `SbomException` with coded diagnostics, which the command reports (in the MSBuild canonical
format when requested) before it returns, leaving exit code 1. A file that cannot be written throws an
`IOException` or `UnauthorizedAccessException`, which `Program.Main` reports as an expected error.

#### Dependencies

- **Context** — the options, `WriteLine`, `WriteDiagnostic` and `WriteFailure`.
- **SbomMarkCore** — `SbomGenerator`, `SbomGenerationOptions`, `SbomAssetsBinding`, `SbomDocument` and
  `SbomFormat`, all through the public API.
- **PathHelpers** — `CreateParentDirectory` creates the output folder.

#### Callers

- **Program** — `Program.Run` calls `GenerateCommand.Run` when the command is `generate`.
