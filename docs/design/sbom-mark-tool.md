# SbomMarkTool

![SbomMarkTool Structure](SbomMarkToolView.svg)

## Architecture

SbomMarkTool is the command-line tool of SbomMark, delivered as the `DemaConsulting.SbomMark.Tool` .NET
tool package with the command `sbommark`. It is structured as one system containing one top-level unit
(`Program`) and four subsystems (`Cli`, `Commands`, `SelfTest`, `Utilities`). `Commands` holds the SBOM
commands (`generate`, `check`, `report`, `validate`, `verify` and `extract`), each a thin caller of the public API of
SbomMarkCore; all six (`generate`, `check`, `report`, `validate`, `verify` and `extract`) are implemented
(see the roadmap). The tool is also the engine of the MSBuild extension:
the MSBuild package bundles it and runs it out of process.

```mermaid
flowchart TD
    Program
    subgraph Cli
        Context
        HelpCommand
    end
    subgraph Commands
        GenerateCommand
        ReportCommand
        CheckCommand
        ValidateCommand
        SbomValidator
        SchemaValidator
        VerifyCommand
        ExtractCommand
    end
    subgraph SelfTest
        Validation
    end
    subgraph Utilities
        PathHelpers
    end
    Core["SbomMarkCore public API"]
    Program --> HelpCommand
    Program --> Context
    Program --> GenerateCommand
    Program --> ReportCommand
    Program --> CheckCommand
    Program --> ValidateCommand
    Program --> VerifyCommand
    Program --> ExtractCommand
    Program --> Validation
    Validation --> Program
    Validation --> PathHelpers
    Context --> PathHelpers
    GenerateCommand --> Context
    ReportCommand --> Context
    CheckCommand --> Context
    ValidateCommand --> Context
    VerifyCommand --> Context
    ExtractCommand --> Context
    GenerateCommand --> PathHelpers
    ReportCommand --> PathHelpers
    CheckCommand --> PathHelpers
    GenerateCommand -->|"SbomGenerator, NupkgSbom.Embed, SbomDecoration"| Core
    ReportCommand -->|"SbomDocument reports"| Core
    CheckCommand -->|"SbomDocument.Check"| Core
    ValidateCommand -->|"SbomDocument.Check"| Core
    ValidateCommand --> SbomValidator
    SbomValidator --> SchemaValidator
    SbomValidator -->|"SbomFormat"| Core
    VerifyCommand -->|"NupkgSbom.Verify"| Core
    ExtractCommand -->|"NupkgSbom.Extract"| Core
```

`Program` is the entry point. It first offers the arguments to `HelpCommand`, which answers the `help` command from the
built-in help cards; otherwise it creates a `Context` from the `Cli` subsystem (which also expands response files),
dispatches to `Validation` when `--validate` is passed, to the command unit (`GenerateCommand`, `ReportCommand`,
`CheckCommand`, `ValidateCommand`, `VerifyCommand` or `ExtractCommand`) when the arguments name that command, and
returns the exit code from `Context`; an expected failure of the `validate` command returns 2 instead of 1 (decision
D81). Each command unit calls the public API of SbomMarkCore: `generate` the generator (`SbomGenerator`), the embedding
of `NupkgSbom` and the decoration, `report` the dependency report and the notices of `SbomDocument`, `check`
`SbomDocument.Check` (the Conformance subsystem), `validate` the `SbomValidator` unit of its own `Commands` subsystem
(the official schemas and NJsonSchema belong to the tool, decision D81) and, for `--profile`, `SbomDocument.Check`, and
`verify` and `extract` `NupkgSbom` (the Packaging subsystem). `Validation` calls `Program.Run` recursively to exercise
the tool during self-testing, and uses `PathHelpers` to construct safe temporary file paths. `Context`, `Validation` and
the commands that write files (`generate`, `report` and `check`) use `PathHelpers` to create the folder of an output
file before writing it. The commands `generate`, `report`, `check`, `validate`, `verify` and `extract` are units of the
`Commands` subsystem.

## External Interfaces

**Command-Line Interface**: The primary input interface for tool invocation.

- *Type*: CLI.
- *Role*: Consumer (the host environment invokes the system with command-line arguments).
- *Contract*: Accepts the `help` command as the first argument (see Help Command below), the `generate`, `report`,
  `check`, `validate`, `verify` and `extract` commands (see SBOM Commands below), or the
  arguments `-v`/`--version`, `-?`/`-h`/`--help`, `--silent`, `--validate`,
  `--results <file>`, `--result <file>` (legacy alias for `--results`), `--depth <n>`,
  `--log <file>` and `--msbuild-diagnostics`. An argument that starts with `@` is replaced by the arguments
  of the response file it names. Returns exit code 0 for success and 1 for failures; the `validate` command returns 2
  for a usage error and 1 for a document that is invalid (decision D81).
- *Constraints*: Unknown arguments cause exit code 1 and an error message on stderr.
  *Error reporting and `--silent`/`--log`*: argument errors, and a log file that cannot be
  opened, are found while the `Context` is being created, before `--silent` and `--log` take
  effect, so they are always printed to stderr and never logged. Every error found after that
  is reported through `Context.WriteError`: `--silent` hides it from the console, `--log`
  records it, and the exit code is 1 either way. An exception that escapes to `Program.Main` is
  printed to stderr like an argument error.

**Help Command**: Built-in help, answered from help cards embedded in the tool assembly.

- *Type*: CLI.
- *Role*: Provider.
- *Contract*: `sbommark help` prints the topic index and `sbommark help <topic>` prints a
  topic card with its examples; HelpCards adds `--example`, `--search`, and `--json`. Returns exit
  code 0 for success, 2 for a wrong help argument or an unknown topic, and 70 for a defective card
  catalog.
- *Constraints*: `help` must be the first argument. It is answered before the options are parsed,
  so `--silent` and `--log` do not apply and no banner is printed.

**SBOM Commands**: The SBOM commands, answered by the `Commands` subsystem (`generate`, `report`, `check`, `validate`,
`verify` and `extract`).

- *Type*: CLI.
- *Role*: Consumer (the host environment or the MSBuild extension invokes them).
- *Contract*: The first argument names the command; the options of each command are listed in the design of
  the `Commands` subsystem. Exit code 0 means pass, 1 means an error or a failed gate (decision D18), and
  diagnostics are printed with their SBM codes, optionally in the MSBuild canonical format
  (`--msbuild-diagnostics`). Arguments may also come from a response file (`@file`).
- *Constraints*: The commands use only the public API of SbomMarkCore, and generation needs no network access.

**Standard Output**: Normal program output written to `Console.Out`.

- *Type*: Standard I/O.
- *Role*: Provider.
- *Contract*: Writes version, banner, help text, validation summary, or demo message depending
  on the flags provided. Suppressed when `--silent` is active; the log file still receives all
  output.
- *Constraints*: Human-readable text; no machine-parseable format contract.

**Standard Error**: Error message output written to `Console.Error`.

- *Type*: Standard I/O.
- *Role*: Provider.
- *Contract*: Writes error messages in red when a failure occurs. Errors reported through the
  context are suppressed when `--silent` is active, but the exit code is still set to 1;
  argument errors are always written (see *Error reporting* under Command-Line Interface).
- *Constraints*: Color output requires a terminal that supports `ConsoleColor`.

**Log File**: Optional persistent output file.

- *Type*: File.
- *Role*: Provider.
- *Contract*: When `--log <file>` is supplied, all `Context.WriteLine` and `Context.WriteError`
  output is written to the file regardless of `--silent`. The file is truncated at open, and its
  folder is created when it does not exist.
- *Constraints*: The path must be writable; failure to create the folder or open the file raises
  an `InvalidOperationException` and causes exit code 1.

**Results File**: Optional self-validation results file.

- *Type*: File.
- *Role*: Provider.
- *Contract*: When `--results <file>` is supplied alongside `--validate`, self-validation results
  are serialized to the file. Extension `.trx` selects MSTest TRX format; `.xml` selects JUnit
  XML format. The folder of the file is created when it does not exist.
- *Constraints*: Any other extension causes an error message and exit code 1; no file is written.
  A folder that cannot be created, or a file that cannot be written, is reported through
  `Context.WriteError` and causes exit code 1.

## Dependencies

- **SbomMarkCore**: the core library, used through its public API only (no `InternalsVisibleTo`);
  `Program` reads `SbomMarkLibrary.Version`, and the `Commands` subsystem calls the generator, the check, the
  report, the verify and the extract capabilities. The tool package bundles it. The MSBuild extension in turn
  bundles this tool (see *SbomMarkMsbuild*).
- **DemaConsulting.TestResults**: provides `TestResults`, `TestResult`, and `TestOutcome` for
  accumulating self-validation results, and `TrxSerializer` and `JUnitSerializer`
  (`DemaConsulting.TestResults.IO`) for writing results files (see *TestResults*, the OTS
  integration design).
- **DemaConsulting.HelpCards**: loads, validates, and serves the built-in help cards for the
  `help` command (see *HelpCards*, the OTS integration design).
- **Embedded third-party material**: the tool package redistributes the assemblies of the core library dependencies
  (FileScope and SharpYaml), the JSON Schema engine of its `validate` command (NJsonSchema and its libraries
  NJsonSchema.Annotations, Namotion.Reflection and Newtonsoft.Json, an OTS item of this tool, decision D81) and no SBOM
  format library (SbomMarkCore uses its own CycloneDX and SPDX JSON types, decision D29); the tool assembly embeds the
  official CycloneDX and SPDX JSON schemas (decision D81) and the core library assembly the SPDX License List
  identifiers. The core library package and the MSBuild extension contain and depend on neither the engine nor the
  schemas. The package carries `THIRD-PARTY-NOTICES.md` at its
  root for them: an interim, hand-written and version-free file that names each component with its license and copyright
  and reproduces the required license texts. The SBOM embedded in the package gives the exact versions, and the notices
  generated from that SBOM replace the file in PR 6 (decision D25).

## Risk Control Measures

N/A - not a safety-classified software item.

## Data Flow

1. The host environment starts the tool process and passes command-line arguments to
   `Program.Main`.
2. `Program.Main` offers the arguments to `HelpCommand.TryRun`. When the first argument is
   `help`, the help command builds the card catalog, writes its answer to the console, and
   `Program.Main` returns its exit code. Any other first argument returns at once without
   building the catalog.
3. `Program.Main` calls `Context.Create(args)`, which parses the arguments and opens the log
   file if `--log` was specified. An `ArgumentException` or `InvalidOperationException` at
   this point is caught, written to stderr, and causes exit code 1.
4. `Program.Run(context)` inspects the parsed flags and dispatches to one handler:
   - `--version` flag → `context.WriteLine(Version)`, then return.
   - Otherwise, `PrintBanner` is called first (not for a command, whose standard output may be a document); then:
     - `--help` flag → `PrintHelp(context)`, which ends with the pointer to the help command,
       then return.
     - `--validate` flag → `Validation.Run(context)`.
     - An SBOM command as the first argument → `GenerateCommand.Run`, `ReportCommand.Run`, `CheckCommand.Run`,
       `ValidateCommand.Run`, `VerifyCommand.Run` or `ExtractCommand.Run`, which calls the public API of SbomMarkCore
       (the generator, the report, the conformance check, or the packaging capability) and reports its diagnostics
       through the `Context`.
     - No flags → `RunToolLogic(context)`.
5. `Program.Main` returns `context.ExitCode` (0 if no errors were reported, 1 otherwise). An
   expected failure that escapes to `Program.Main` (an argument, operation, file-system, or
   bad-data exception) is written to stderr as `Error: {message}` and causes exit code 1 (2 for the `validate` command,
   see `Program.ExitCodeOfExpectedError`); any
   other exception is written as `Unexpected error: {message}` and re-thrown.

## Design Constraints

- Platform: multi-targets net10.0 and net11.0 framework compatibility specifications on Windows, Linux, and macOS.
- Bundling: the MSBuild extension ships a framework-dependent publish of this tool and runs it with `dotnet`, so the
  tool must run from a package folder and must not rely on being installed as a .NET tool.
- Threading: single-threaded console application; no shared mutable state between invocations.
- Immutability: `Context` properties are set once at construction via `init` accessors and are
  read-only thereafter.
- Resource lifecycle: `Context` implements `IDisposable`; callers must dispose it to flush and
  close any open log file handle.
- Path safety: fixed, known-relative path pieces are joined with `Path.Join` (never `Path.Combine`), and a
  caller-supplied path component joined under a base directory is validated by `PathHelpers.SafePathCombine`.
- Output folders: every output file path is passed to `PathHelpers.CreateParentDirectory`
  before the file is written, so a missing folder is created the same way for every output. Each
  caller reports the failures of that call and of the write (`IOException`,
  `UnauthorizedAccessException`, `NotSupportedException`, and `ArgumentException` for a malformed
  path, such as one with a NUL character) as an expected `Error:` with exit code 1.
