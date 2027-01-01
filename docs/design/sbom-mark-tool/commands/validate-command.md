### ValidateCommand

![Commands Structure](CommandsView.svg)

#### Purpose

`ValidateCommand` is the `validate` command: it validates SBOM files against the official JSON schemas of their formats,
and optionally checks them against conformance profiles, and makes the result usable by people (the findings) and by
pipelines (three exit codes, decision D81). Its single responsibility is to connect the command line to `SbomValidator`
(a unit of this subsystem) and, for `--profile`, to `SbomDocument.Check`; it contains no schema logic and no conformance
rule.

`validate` is the command word. It is not the global flag `--validate`, which runs the self-tests of the tool
(*Validation Design*); the help cards, the user guide and the tests keep the two apart.

#### Data Model

The unit is a static class and holds no state. `Name` is `validate` and `UsageExitCode` is 2.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — the options and the output channels.
- *Returns*: `void`; the result is the output and the exit code of the context.
- *Preconditions*: `context.Command` is `validate`.
- *Postconditions*: One result on standard output per file, in the order given; the exit code of the context is 1 when a
  file is invalid.

The method reads the files (the positional arguments) and the `--profile` values before any work: a call without a file
is an `ArgumentException`; the profile values are split at `;` and `,` and trimmed; every name is tried on a minimal
CycloneDX document with `SbomDocument.Check` so that an unknown or blank name is an `ArgumentException` (the library is
the only place that knows the names, SBM7306); every file must exist, or the first missing one is an
`ArgumentException`; and then every file is read once with `SbomValidator.ReadFile` (bounded at 16 MiB, null for more)
and the bytes are kept. A file that cannot be read (`IOException` or `UnauthorizedAccessException`, for example a file
that is locked or that grew unreadable) propagates from this step, so it is a usage error, exit code 2. Nothing has been
validated or printed at that point, so a usage error prints no result, and no file is read a second time: a file that
grows afterwards cannot bypass the limit. Then for each file:

1. `SbomValidator.ValidateContent(bytes, file)`; a file of more than 16 MiB (null bytes) is the invalid result with
   SBM8002 as before, not a usage error. A `SchemaValidationException` (SBM8004, SBM9001) is written as an invalid file
   with `WriteCodedError`.
2. An invalid result prints `{file}: invalid ({format} {version})`, with `: {n} violation(s)` when there are schema
   violations, then one indented `error {code}: {message}` line per finding (the location of the finding in parentheses,
   when it has one), at most 100 schema violations (the validator lists at most 100), then
   `... and {n} more violation(s) not shown` when the total is larger. With `--profile` a line says that the
   profiles were not checked, because the document does not conform to its schema. The format is left out when the
   content is not a supported SBOM.
3. A valid result without `--profile` prints `{file}: valid ({format} {version})`.
4. A valid result with `--profile` loads the document with `SbomDocument.Load` from the same bytes (a stream over them,
   not the file) and calls `Check` with the profiles. No
   finding prints `{file}: valid (...), no findings for {profiles}`. A finding of warning severity or higher, except the
   upstream data-quality warning SBM7308 (decision D69, as in `check`), makes the file invalid: the line reads
   `{file}: invalid (...): {n} finding(s) for {profiles}`, followed by every finding (information included). A document
   that the schema accepts and the readers refuse (the parsers differ in corner cases) is invalid with the code of the
   load.

Finally, when a file is invalid, the method writes `Validation failed: {n} of {total} file(s) invalid.` with
`WriteError`, which sets the exit code of the context.

#### Error Handling

The exit code is decision D81: 0 when every file is valid (and clean for every profile), 1 when at least one is invalid,
and 2 for a usage error. The usage errors are `ArgumentException` (no file, an unknown option or profile name, a missing
file, an option without its value, thrown by the `Context` or here), `FileNotFoundException` and the other `IOException`
of reading a file; `Program.Main` reports each as `Error: {message}` and returns 2 for this command and 1 for every
other (see *Program Design*). The choice rests on the command word of the arguments and never on a path or an option
value.

#### Dependencies

- **Context** — the options, `WriteLine`, `WriteError`, `WriteCodedError` and `FormatDiagnostic`.
- **SbomValidator** — the validation against the schemas (see *SbomValidator Design*).
- **SbomMarkCore public API** — `SbomDocument`, `SbomCheckOptions`, `SbomDiagnostic`, `SbomException`, `SbomFormat` and
  `SbomSeverity`.

#### Callers

- **Program** — dispatches the command `validate` to `Run`, and chooses the exit code of an expected failure of the run.
