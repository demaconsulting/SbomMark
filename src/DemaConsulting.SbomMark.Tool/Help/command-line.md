---
title: Command-line options
summary: Every option and command of the tool, and the order in which a run handles them.
aliases:
  - options
  - flags
  - response-files
tags:
  - reference
order: 7
see-also:
  - generate
  - report
  - self-validation
  - check
  - validate
  - verify
  - extract
examples:
  - name: usage
    kind: command
    language: shell
    description: Print the short usage text. It ends with a pointer to this help.
    content: '{{tool}} --help'
    expect: "Run '{{tool}} help' for topics and examples."
  - name: silent-log
    kind: command
    language: shell
    description: Hide the console output and keep it in a log file.
    content: '{{tool}} --silent --log output.log --version'
  - name: unknown-option
    kind: command
    language: shell
    description: An unknown argument is an error, printed even with --silent. Exits 1.
    content: '{{tool}} --silent --unknown'
    exit: 1
    expect: "Error: Unsupported argument '--unknown'"
  - name: response-file
    kind: snippet
    language: shell
    save-as: response-file.sh
    description: Read the arguments of a command from a response file.
    content: '{{tool}} @generate.rsp'
  - name: missing-response-file
    kind: command
    language: shell
    description: A response file that does not exist is an error. Exits 1.
    content: '{{tool}} @missing.rsp'
    exit: 1
    expect: "Response file 'missing.rsp' was not found"
---
Options start with `--` (or a single letter after `-`) and may be given in
any order. A command (see [[generate]], [[report]], [[check]], [[validate]], [[verify]] and [[extract]]) comes first,
after any global option, and has options of its own.

| Option | Meaning |
| --- | --- |
| `-v`, `--version` | Print only the version. |
| `-?`, `-h`, `--help` | Print the short usage text. |
| `--silent` | Hide console output. Errors still set exit code 1. |
| `--log <file>` | Also write the output to a file. A missing folder is created. |
| `--validate` | Run the self-tests; see [[self-validation]]. |
| `--results <file>` | Write the self-test results as `.trx` or `.xml`. `--result` also works. Only with `--validate`. |
| `--depth <n>` | First heading level of Markdown output, 1 to 6; default 1. |
| `--msbuild-diagnostics` | Print diagnostics as `SbomMark : <severity> <code>: <message>`. |
| `@<file>` | Read arguments from a response file. |

**Order.** `--version`, when all arguments are valid, prints only the
version and skips everything else. Without it, the tool prints a banner
(except for a command, whose output may be a document), then handles the
first of `--help`, `--validate`, a command, or its main function.
The command that [[#silent-log]] prints writes the version to the log
file only.

**Response files.** An argument that starts with `@` is replaced by the
arguments in the file it names, as [[#response-file]] shows. The file holds
one argument per line, with leading and trailing blanks removed, so a
value with blanks needs no quotes. Empty lines and lines that start
with `#` are ignored. A line may name another response file; a relative
path is relative to the folder of the file that names it, up to 8 levels.
An argument that starts with `@@` is the literal argument without its
first `@`. A missing file is an error ([[#missing-response-file]]).

**Errors.** An unknown argument, an option without its value, or `--results`
without `--validate` prints `Error: ...` and exits 1 ([[#unknown-option]]); the `validate` command exits 2 for these.
These errors are found
before `--silent` and `--log` take effect, so they are always printed and
never logged. Errors found later, such as a results file that cannot be
written, follow `--silent` and `--log`, and also exit 1.

**Diagnostics.** The commands print each finding of an operation with its
code, as `<severity> <code>: <message>`. An error finding sets exit code

1. `--msbuild-diagnostics` adds the origin `SbomMark :` in front, which
is the format that MSBuild logs as a warning or an error with its code.
Information lines have the severity `info`, which MSBuild logs as messages.

**Validate.** `--validate` (two dashes) is the self-test. The command `validate` ([[validate]]) validates SBOM files.

**Help.** `help` is a command, not an option, and must be the first
argument. `--silent` and `--log` do not apply to it, and an unknown topic
exits 2.
