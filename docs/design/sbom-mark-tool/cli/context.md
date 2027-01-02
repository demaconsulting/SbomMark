### Context

![Cli Structure](CliView.svg)

#### Purpose

`Context` handles command-line argument parsing and program output for one tool invocation. Its
single responsibility is to parse the argument list, expose the parsed flags as read-only
properties, own the two output channels (console and log file), and derive the exit code from
whether any errors were reported.

#### Data Model

**_logWriter**: `StreamWriter?` — Log file writer; `null` when logging is not active.

**_hasErrors**: `bool` — Set to `true` on the first `WriteError` call; once set, cannot return
to `false` within the same invocation.

**Version**: `bool` — `true` when `-v` or `--version` was present in the argument list.

**Help**: `bool` — `true` when `-?`, `-h`, or `--help` was present in the argument list.

**Silent**: `bool` — `true` when `--silent` was present in the argument list.

**Validate**: `bool` — `true` when `--validate` was present in the argument list.

**ResultsFile**: `string?` — Path supplied after `--results` or `--result`, or `null` if
neither flag was present.

**HeadingDepth**: `int` — Heading depth for markdown output; valid range 1–6, default 1;
supplied via `--depth`.

**MsbuildDiagnostics**: `bool` — `true` when `--msbuild-diagnostics` was present; diagnostics are
then written in the MSBuild canonical format.

**Command**: `string?` — The command (`generate`, `report`, `check`, `validate`, `verify` or `extract`), or `null` when
the arguments name none. The command is the first argument that is neither an option nor the value of a global option
(`--log`, `--results`, `--result`, `--depth`); any other word is an `ArgumentException` ("Unknown command '{word}'").

**Arguments**: `IReadOnlyList<string>` — The positional arguments after the command; `report`, `check`, `verify` and
`extract` take one (their input), and `validate` takes one or more (its files).

**_optionValues**: dictionary of option name to the values given, in order, and **_flags**: the set of
options given without a value. They hold the options of the command, which the parser accepts only for the
command that defines them (`--build-dependencies` takes a value for `generate` and none for `report`).
`GetOption` returns the last value of an option, `GetOptions` every value, and `HasFlag` tells whether a
flag was given. The option `--waive` (decision D82) is one of the value options of `generate` and of `check`, and
repeats like `--conclude-license`; `--decoration`, `--variable` and `--variable-file` are value options of `check` as
well as of `generate`; every occurrence is kept in order.

**ExitCode**: `int` (derived) — Returns 1 if `_hasErrors` is true; returns 0 otherwise.

#### Key Methods

**Create**: Factory method that parses arguments and returns a fully initialized `Context`.

- *Parameters*: `string[] args` — raw command-line argument array.
- *Returns*: `Context` — a new instance with all flags set.
- *Preconditions*: `args` is not null.
- *Postconditions*: All flag properties reflect the parsed argument state; the log file is open
  if `--log` was supplied.

First replaces every argument that starts with `@` by the arguments of the response file it names (see
*Response files* below), then delegates to the private `ArgumentParser` helper to parse flags, then opens the
log file by
calling `OpenLogFile` if `--log` was present. `OpenLogFile` first calls
`PathHelpers.CreateParentDirectory` so that a log file in a folder that does not exist yet can
be written. Throws `ArgumentException` for unknown or
malformed arguments or a missing response file; throws `InvalidOperationException` if the folder cannot be
created or the log file cannot be opened.

**TryFindCommand**: Finds the command that arguments name, without a context and without failing.

- *Parameters*: `string[] args` — raw command-line argument array.
- *Returns*: `string?` — the command, or null when the arguments name none or cannot be read.
- *Preconditions*: `args` is not null.
- *Postconditions*: None; nothing is opened or written.

Expands the response files and runs the same search as the parser (the first argument that is neither an option nor the
value of a global option), and returns null for an unknown command, an option before the command that is not a global
option, and a missing or unreadable response file; `Create` reports why. `Program.Main` uses it to choose the exit code
of an expected failure (decision D81): the choice rests on the command word and not on a path or an option value.

**Response files**: A response file holds one argument per line, exactly as the line reads after leading
and trailing blanks are removed, so values with blanks need no quoting. Empty lines and lines that start with
`#` are ignored. A line that starts with `@` names another response file, relative to the folder of the file
that names it; nesting is limited to 8 levels, which stops a file that includes itself. An argument that
starts with `@@` is the literal argument without its first `@`. The text is UTF-8.

**WriteLine**: Writes a message to standard output and to the log file.

- *Parameters*: `string message` — the message to write.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: Message is on stdout (unless `Silent`) and in the log file (if open).

**WriteText**: Writes text, with its own line endings, to standard output and to the log file; used for
generated documents.

- *Parameters*: `string text` — the text to write.
- *Returns*: `void`.
- *Postconditions*: Text is on stdout (unless `Silent`) and in the log file (if open), unchanged.

**WriteError**: Writes an error message, sets the error state, and records to the log file.

- *Parameters*: `string message` — the error message.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: `_hasErrors` is true; message is on stderr in red (unless `Silent`) and in
  the log file (if open).

**WriteDiagnostic**: Writes a diagnostic of an SBOM operation.

- *Parameters*: `SbomDiagnostic diagnostic`; `bool useErrorStream` — write a warning or information line to
  standard error.
- *Returns*: `void`.
- *Postconditions*: The line is `{severity} {code}: {message}`, with `({location})` after the message when there is one
  and `[{clause}]` after that for a conformance finding, and the severity is `error`, `warning` or `info`. With
  `--msbuild-diagnostics` the line starts with `SbomMark : `, the MSBuild canonical form that MSBuild logs as an error
  or a warning with its code (an `info` line as a message). An error goes through `WriteError`, so `ExitCode` becomes 1;
  a warning or information line goes to standard output, or to standard error when `useErrorStream` is set, and does not
  change `ExitCode`.

**WriteFailure**: Writes the diagnostics of a `SbomException`, or its message when it carries none, so that
`ExitCode` becomes 1.

**WriteCodedError**: Writes an error that has an SBM code but no `SbomDiagnostic`, because the tool found it itself (the
package without an embedded SBOM of `check` and `report`, SBM6001).

- *Parameters*: `string code`, `string message` (`ArgumentNullException` when null).
- *Returns*: `void`.
- *Postconditions*: The line is `error {code}: {message}`, with the origin `SbomMark : ` in front with
  `--msbuild-diagnostics`, as for an error of `WriteDiagnostic`; it goes through `WriteError`, so `ExitCode` becomes 1.

**FormatDiagnostic** (static): Formats a diagnostic as `severity CODE: message`, then ` (location)` when it has a
location and ` [clause]` when it has a clause, without the MSBuild origin.

**Dispose**: Disposes the log file writer.

- *Parameters*: None.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: `_logWriter` is disposed and set to null; any buffered log content is
  flushed.

#### Error Handling

`Create` throws `ArgumentException` for any unrecognized flag ("Unsupported argument '{arg}'"),
an unknown command ("Unknown command '{word}'"), a command option outside its command, or missing
required value ("{option} requires {description}"). A token that is one of the
tool's own option names (an exact match against the parser's list of known options) is treated
as a missing value, so `--log --silent` is an error rather than a log file named `--silent`;
any other value, including one that starts with `-`, is accepted. A response file that does not exist
("Response file '{path}' was not found"), is nested too deeply, or an `@` without a name is also an
`ArgumentException`. The exception is created
without a parameter name, so its message is exactly the text above with no
`(Parameter 'args')` suffix. It throws `InvalidOperationException`
("Failed to open log file '{path}': {detail}") when the folder of the `--log` file cannot be
created or the file cannot be opened. Both
exceptions propagate to `Program.Main`.

`WriteLine`, `WriteText`, `WriteDiagnostic` and `WriteError` do not throw; they write to whichever output
channels are available.

The parser also throws `ArgumentException` for a first word that is not a known command ("Unknown command '{word}'"),
for an option of a command before the command word or for another command ("Unsupported argument '{arg}'"), and for a
command option without its value ("{option} requires a value"). The command decides which options are valid, so the
command is found before any option is parsed.

`Dispose` does not throw; any disposal errors are silently ignored.

#### Dependencies

- **PathHelpers** — `CreateParentDirectory` creates the folder of the log file.
- **SbomMarkCore** — `SbomDiagnostic`, `SbomSeverity` and `SbomException`, for the diagnostic output.
- **.NET BCL** — `Console`, `StreamWriter`, and `Path`.

#### Callers

- **Program** — creates `Context` via `Context.Create` and calls `WriteLine` and `WriteError`, and calls
  `TryFindCommand` to choose the exit code of an expected failure.
- **CheckCommand** — reads the command, its input and options, and calls `WriteLine`, `WriteError`, `WriteDiagnostic`
  and `FormatDiagnostic`.
- **ValidateCommand** — reads the command, its files and `--profile` values, and calls `WriteLine`, `WriteError`,
  `WriteFailure` and `FormatDiagnostic`.
- **Validation** — receives `Context` from `Program` and calls `WriteLine` and `WriteError`.
- **GenerateCommand** and **ReportCommand** — read the command's options and positional arguments, and call
  `WriteLine`, `WriteText`, `WriteDiagnostic` and `WriteFailure`.
