## Program

![SbomMark Structure](SbomMarkToolView.svg)

### Purpose

`Program` is the entry point and execution orchestrator for SbomMarkTool. Its single
responsibility is to hand the `help` command to `HelpCommand`, otherwise create a `Context`
from the command-line arguments, dispatch to the appropriate handler based on the parsed flags,
and return the exit code.

### Data Model

**Version**: `string` (static property) — The tool version read from
`AssemblyInformationalVersionAttribute` on every access, falling back to `AssemblyVersion`, then
`"0.0.0"`. No caching is applied; callers that need the value more than once should store it
locally.

### Key Methods

**Main**: Entry point for the tool process.

- *Parameters*: `string[] args` — command-line arguments from the host environment.
- *Returns*: `int` — exit code; 0 for success, 1 for expected errors (2 for an expected error of the `validate`
  command, see **ExitCodeOfExpectedError**); for the `help` command, the exit code of `HelpCommand` (see *Help Command*
  in the system design).
- *Preconditions*: None.
- *Postconditions*: Exit code reflects whether any errors were reported during execution.

First calls `HelpCommand.Default.TryRun(args, out exitCode)`. The `help` command is not an option, so `Context.Create`
would reject it; when the help command answers, `Main` returns its exit code. Otherwise creates a `Context` using
`Context.Create(args)`, calls `Run(context)`, and returns `context.ExitCode`. Catches any exception for which
`IsExpectedError` returns true — writes `"Error: {message}"` to stderr and returns `ExitCodeOfExpectedError(args)`.
Catches any other `Exception` — writes `"Unexpected error: {message}"` to stderr and re-throws so the runtime can record
it.

**IsExpectedError**: Classifies an exception that reached `Main`.

- *Parameters*: `Exception ex` — the exception; not null.
- *Returns*: `bool` — true for `ArgumentException`, `InvalidOperationException`, `IOException`
  (and its subclasses, such as `FileNotFoundException`), `UnauthorizedAccessException`,
  `NotSupportedException` (an unsupported path format), `FormatException`, and
  `InvalidDataException`; false otherwise.
- *Preconditions*: None.
- *Postconditions*: None; the method has no side effects.

The listed failures are caused by what the user supplied (arguments, files, or data), so they
are reported as a plain error rather than as a defect. The template parses no JSON, XML, or
YAML and has no network code; a tool that does adds the parser exceptions it uses and
`HttpRequestException` to this single list.

**ExitCodeOfExpectedError**: Chooses the exit code of an expected failure (decision D81).

- *Parameters*: `string[] args` — the arguments of the run that failed; not null.
- *Returns*: `int` — 2 when `Context.TryFindCommand(args)` is `validate`, otherwise 1.
- *Preconditions*: None.
- *Postconditions*: None; the method has no side effects.

The `validate` command has three outcomes (valid, invalid, usage error), so an expected failure of it is a usage error:
no file, an option that the command does not have, an unknown profile, a file that does not exist or cannot be read. The
choice rests on the command word that `TryFindCommand` finds in the arguments (global options and response files
followed, never failing) and on nothing else; a path or an option value never decides it. Every other command, the
self-test flag and arguments that name no command keep exit code 1. An invalid document is not a failure of the run: it
is reported by the command through the context, and the exit code of the context is 1.

**Run**: Dispatches execution based on parsed flags.

- *Parameters*: `Context context` — the parsed context.
- *Returns*: `void`.
- *Preconditions*: `context` is not null.
- *Postconditions*: Exactly one handler has been called.

Refuses a results file without self-validation first: if `context.ResultsFile` is set and `context.Validate` is not, it
throws an `ArgumentException` ("--results (--result) can only be used with --validate"), which `Main` reports as
`Error:` with exit code 1 (D61); nothing else runs. Then inspects flags in priority order: (1) if `context.Version` is
true, calls `context.WriteLine(Version)` and returns; (2) calls `PrintBanner`, unless a command was given without
`--help` or `--validate` (a command may write a document to standard output); (3) if `context.Help` is true, calls
`PrintHelp` and returns; (4) if `context.Validate` is true, calls `Validation.Run(context)`; (5) if `context.Command` is
set, calls the `Run` method of the command that it names (`GenerateCommand`, `ReportCommand`, `CheckCommand`,
`ValidateCommand`, `VerifyCommand` or `ExtractCommand`); (6) otherwise calls `RunToolLogic(context)`.

**PrintBanner**: Writes the tool name, version, and copyright line to `context`.

- *Parameters*: `Context context` — output target.
- *Returns*: `void`.

**PrintHelp**: Writes the usage synopsis (including the commands and `sbommark help [topic]`), the options
table and the list of commands to `context`, and ends with `HelpCommand.Default.Footer`, the pointer to the
help command. When the arguments name a command (`sbommark check --help`), it writes the help card of that
command instead, through `HelpCommand.RenderTopic`, so the text is the same as `sbommark help check`.

- *Parameters*: `Context context` — output target.
- *Returns*: `void`.

**RunToolLogic**: Reached when no command or other action was requested; writes the SbomMarkCore version, read
from `SbomMarkLibrary.Version`, and a line that points to `sbommark help` to `context`.

- *Parameters*: `Context context` — output target.
- *Returns*: `void`.

### Error Handling

`Main` handles errors at two levels. Expected errors (those for which `IsExpectedError` returns
true: argument, operation, file-system, and bad-data exceptions) are written to stderr as
`"Error: {message}"` and cause exit code 1 (2 for the `validate` command) without a stack trace. Unexpected errors
(`Exception`) are written to stderr as `"Unexpected error: {message}"` and re-thrown so the
runtime can record them in event logs.
`Run`, `PrintBanner`, `PrintHelp`, and `RunToolLogic` do not catch exceptions; all errors
propagate to `Main`.

### Dependencies

- **HelpCommand** — `Program.Main` offers the arguments to `HelpCommand.Default.TryRun` before
  the options are parsed, and `PrintHelp` writes `HelpCommand.Default.Footer`.
- **SbomMarkLibrary** (SbomMarkCore) — `RunToolLogic` reads `SbomMarkLibrary.Version`.
- **Context** — `Program` reads parsed flags from `Context` and calls `Context.WriteLine` and
  `Context.WriteError` for all output.
- **Validation** — `Program.Run` calls `Validation.Run(context)` when the `--validate` flag is
  set.
- **GenerateCommand**, **ReportCommand**, **CheckCommand**, **VerifyCommand** and **ExtractCommand** — `Program.Run`
  calls them for the `generate`, `report`, `check`, `verify` and `extract` commands.

### Callers

N/A - entry point, called by the host environment.
