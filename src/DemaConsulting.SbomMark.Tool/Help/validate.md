---
title: Validate SBOM files against the schemas
summary: Validate CycloneDX and SPDX JSON files against the official schemas, offline.
aliases:
  - schema
  - schema-validation
tags:
  - reference
order: 5
see-also:
  - check
  - verify
  - command-line
examples:
  - name: no-input
    kind: command
    language: shell
    description: The command needs at least one file. Without it the tool exits 2.
    content: '{{tool}} validate'
    exit: 2
    expect: 'validate requires at least one SBOM file'
  - name: missing
    kind: command
    language: shell
    description: A file that does not exist is a usage error. Exits 2.
    content: '{{tool}} validate missing.cdx.json'
    exit: 2
    expect: "SBOM file 'missing.cdx.json' was not found"
  - name: unknown-profile
    kind: command
    language: shell
    description: A profile name that is not known is a usage error, found before any file is read. Exits 2.
    content: '{{tool}} validate good.cdx.json --profile no-such-profile'
    exit: 2
    expect: 'conformance profile is not known'
  - name: valid
    kind: command
    language: shell
    description: A document that conforms to its schema. Exits 0.
    content: '{{tool}} validate good.cdx.json'
    expect: 'good.cdx.json: valid (CycloneDX 1.6)'
  - name: invalid
    kind: command
    language: shell
    description: A component with an unknown type breaks the schema. Exits 1.
    content: '{{tool}} validate bad.cdx.json'
    exit: 1
    expect: 'error SBM8001'
  - name: gate
    kind: snippet
    language: shell
    save-as: validate-sboms.sh
    description: Fail a release step when an SBOM does not conform to its schema or to a conformance profile.
    content: |
      {{tool}} validate sbom/*.cdx.json sbom/*.spdx.json --profile bsi-tr-03183-2
---
`{{tool}} validate <file>...` validates SBOM files against the official JSON schemas of their formats. The format and
version come from the content, never from the file name. The schemas ship inside the tool, so the command works
without a network. It checks what the schema says (members, types, allowed values), and that is all: whether an SBOM
has the data that a standard asks for is the job of [[check]]. `--validate` (two dashes) is the self-test of the tool,
a different thing ([[self-validation]]).

| Format | Versions validated |
| --- | --- |
| CycloneDX JSON | 1.4, 1.5, 1.6, 1.7 |
| SPDX JSON | 2.2, 2.3 |

Any other version (CycloneDX 1.3 or older, SPDX 3) is invalid with `SBM1004`, which names the versions above. The
input is a JSON file, not a `.nupkg`; a file over 16 MiB is not validated (`SBM8002`).

`--profile <name>` also checks a valid document against a profile of [[check]]: `ntia-2021`, `cisa-2025` or
`bsi-tr-03183-2`. Repeat the option, or separate names with `;`. With it, a finding of warning severity or higher
makes the document invalid; upstream data-quality warnings (`SBM7308`) do not, as in `check`. A document that does
not conform to its schema is not checked against profiles, and the output says so.

**Output.** One line per file on the standard output: `<file>: valid (CycloneDX 1.6)` ([[#valid]]), or
`<file>: invalid (CycloneDX 1.6): 1 violation(s)` followed by one line per violation ([[#invalid]]). A violation is
`error SBM8001` with the place in the document, for example `#/components[0].type`, the kind of violation and the line.
At most 100 violations are printed per file, followed by the number of the others. `SBM1002` (not JSON), `SBM1003`
(not an SBOM) and `SBM1004` (unsupported version) are reported the same way as for `check`.

**Exit code.** 0 when every file is valid (and clean for every profile); 1 when at least one file is invalid; 2 for a
usage error: no file ([[#no-input]]), an unknown option or profile ([[#unknown-profile]]), or a file that is missing
or cannot be read ([[#missing]]).

Every other command exits 1 for its errors; only `validate` separates an invalid document (1) from a wrong call (2).
[[#gate]] shows a release pipeline step.
