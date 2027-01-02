---
title: Self-validation
summary: Prove that the installed tool works, and save the evidence as test results.
aliases:
  - self-test
tags:
  - reference
order: 8
see-also:
  - command-line
  - validate
examples:
  - name: run
    kind: command
    language: shell
    description: Run the self-tests. Prints one line per test and exits 0 when all pass.
    content: '{{tool}} --validate'
    expect: 'Failed: 0'
  - name: trx
    kind: command
    language: shell
    description: Also write the results as a TRX file.
    content: '{{tool}} --validate --results validation.trx'
  - name: junit
    kind: command
    language: shell
    description: Write the results as JUnit XML instead.
    content: '{{tool}} --validate --results validation.xml'
  - name: depth
    kind: command
    language: shell
    description: Start the report at heading level 2 to embed it in a larger document.
    content: '{{tool}} --validate --depth 2'
    expect: '## '
  - name: bad-extension
    kind: command
    language: shell
    description: Any other extension is an error. Exits 1.
    content: '{{tool}} --validate --results validation.txt'
    exit: 1
    expect: 'Unsupported results file format'
  - name: results-alone
    kind: command
    language: shell
    description: A results file without `--validate` is an error, not ignored. Exits 1.
    content: '{{tool}} --results validation.trx'
    exit: 1
    expect: 'can only be used with --validate'
---
`--validate` runs a set of tests of the tool itself in a temporary
folder, so a regulated project can show that the installed version works on
its build machine.

**Report.** The output is Markdown. It starts with a heading and a table of
the tool version, machine name, operating system, .NET runtime, and time
stamp. Each test prints one line marked `Passed`, or `Failed` with a
reason, and the report ends with `Total Tests`, `Passed`, and `Failed`
lines. The exit code is 0 only when every test passes. `--depth` sets the
level of the first heading, as [[#depth]] shows.

**Results files.** `--results <file>` (or `--result`) also writes the
outcome; the
extension chooses the format. `.trx` writes a Visual Studio TRX file and
`.xml` writes JUnit XML, both readable by CI test-report tasks. Any other
extension is an error after the tests ran ([[#bad-extension]]). A missing
folder of the file is created. The option works only with `--validate`;
without it the tool exits 1 ([[#results-alone]]).

**Evidence.** The tests have stable names, such as
`SbomMarkTool_VersionDisplay`, so a requirements file can list them as the
tests that prove the tool works in its environment. They cover the version
and help output, generation of both SBOM formats, and of each alone, from a
small package that the tests build, identical files from two generations with
a fixed time stamp, and the dependency report. They also cover the failure
paths: a package that verifies until a file is added, replaced or removed, the
extracted SBOMs that verify against their package, a package without an
embedded SBOM (`SBM6001` from `verify`, `check`, `report` and `extract`), a
`check` that fails (exit 1) or passes (exit 0) on a license policy, bad input to
`check`, both formats, a `validate` that accepts the generated SBOMs and rejects a corrupted one, and command lines
that are refused as usage errors. `validate` is the command ([[validate]]); `--validate` is this self-test.
