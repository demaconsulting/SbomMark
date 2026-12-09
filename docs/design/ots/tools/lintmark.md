## LintMark

This document describes the integration and usage design for the `LintMark` OTS software item.

### Purpose

LintMark (`DemaConsulting.LintMark`) is chosen to lint and auto-fix the Markdown files of the repository,
keeping the documentation compiled into the release documents, and the built-in help cards, in a
consistent structure and format.

### Features Used

- Linting of Markdown files against the rules in `.lintmark.yaml`
- In-place rewriting of fixable problems to the canonical form
- Built-in self-validation suite (`--validate`)

### Integration Pattern

LintMark is consumed as a dotnet tool restored from the tool manifest. `lint.ps1` runs it and fails the
lint gate on any finding; CI never repairs files. `fix.ps1`, a local step that developers run before
submitting a change, runs it in fix mode on the changed Markdown files, or on the whole repository. Tool
qualification evidence is produced in the quality-checks job by
`dotnet lintmark --validate --results artifacts/lintmark-self-validation.trx`. Each invocation is a single
process call with no persistent state.
