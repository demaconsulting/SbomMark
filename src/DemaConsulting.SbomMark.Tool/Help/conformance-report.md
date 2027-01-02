---
title: Conformance of generate
summary: The summary line, JSON report and opt-in gate of generate's conformance check.
aliases:
  - conformance-gate
  - conformance-json
tags:
  - reference
order: 4
see-also:
  - generate
  - check
  - command-line
examples:
  - name: none
    kind: command
    language: shell
    description: A conformance report needs a profile. Exits 1.
    content: '{{tool}} generate --nupkg missing.nupkg --conformance none --conformance-report report.json'
    exit: 1
    expect: 'requires a conformance profile'
  - name: gate
    kind: snippet
    language: shell
    save-as: generate-conformance.sh
    description: Generate the SBOMs, write the JSON conformance report, and fail the build on an error finding.
    content: |
      {{tool}} generate --nupkg My.Lib.1.0.0.nupkg --output sbom \
        --assets "obj/project.assets.json;tfm=net10.0" \
        --conformance-report sbom/conformance.json --conformance-fail-on error
---
`{{tool}} generate` evaluates the profiles of `--conformance` (default `bsi-tr-03183-2`; the profiles and the rules are
in [[check]]) on the SBOM that it writes.

**Summary line.** Each profile gets one line on the standard output, and the findings are not printed:
`Conformance bsi-tr-03183-2: 6 finding(s): 0 error(s), 6 warning(s).` A profile without findings says `No findings.`.
As in `check`, only warnings and errors count, and the upstream data-quality warnings (`SBM7308`) are named apart.

**Findings.** `--verbose` prints every finding, `warning SBM7205: ...` as before the summary.
`--conformance-report <file>` writes them as JSON (below) and creates the folder of the file. An error finding, such as
`SBM7309` with `--upstream-conformance error`, is always printed and exits 1, with or without these options.

**Exit code.** Findings leave the exit code at 0. `--conformance-fail-on warning|error` (default `none`) makes a finding
of that severity or worse exit 1 with `SBM7311` after the report is written; `SBM7308` does not count.
`--conformance none` rejects the report and the gate, because nothing is evaluated ([[#none]]); [[#gate]] shows a build
step.

**MSBuild.** `SbomMarkConformanceVerbose` (default `true`, so the build keeps one warning per finding for `NoWarn`),
`SbomMarkConformanceReportFile` and `SbomMarkConformanceFailOn` pass the options.

**Scope and upstream.** Components that do not ship are skipped (`SBM7307`); `--conformance-include-excluded` evaluates
them. `--upstream-conformance warn|error|ignore` is the gate of upstream findings, as in `check`.

**Report.** `sbommark-conformance-report/1` has no time stamp, so the same inputs give the same file. Its members are
`schema`, `tool` (`name`, `version`), `subject` (`name`, `version`, or null), `options` (`includeExcluded`,
`upstreamConformance`, `failOn`), `profiles`, `notes` and `summary` (`errors`, `warnings`, `upstreamWarnings`, `failed`,
the last for the gate). A profile has `name`, `result` (`pass` or `fail`), `errors`, `warnings`, `upstreamWarnings` and
`findings`; a finding and a note have `code`, `severity` (`error`, `warning`, `info`), `message` and `clause` (or null).
The notes hold `SBM7307` and `SBM7310`. The user guide has the JSON Schema.
