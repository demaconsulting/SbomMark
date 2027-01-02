---
title: Check an SBOM
summary: Check an SBOM against conformance profiles and a license policy.
aliases:
  - conformance
  - bsi
  - ntia
  - license-policy
tags:
  - reference
order: 4
see-also:
  - validate
  - waivers
  - command-line
examples:
  - name: no-input
    kind: command
    language: shell
    description: The command needs one input. Without it the tool exits 1.
    content: '{{tool}} check'
    exit: 1
    expect: 'check requires one input'
  - name: gate
    kind: snippet
    language: shell
    save-as: check-gate.sh
    description: Check a package against all three profiles and the license policy, and fail the build on any finding.
    content: |
      {{tool}} check MyLibrary.1.0.0.nupkg \
        --profile bsi-tr-03183-2 --profile ntia-2021 --profile cisa-2025 \
        --policy license-policy.yaml --report check-report.md --fail-on warning
  - name: policy
    kind: snippet
    language: yaml
    save-as: license-policy.yaml
    description: A license policy that allows permissive licenses, denies copyleft licenses, and exempts one component.
    content: |
      schema: sbommark-license-policy/1
      allow: [MIT, Apache-2.0, BSD-3-Clause]
      deny: [GPL-3.0-only, AGPL-3.0-only]
      noassertion: warning
      exceptions:
        - match: "Legacy.*"
          reason: Reviewed by legal on the date of the review
---
`{{tool}} check <input>` checks an SBOM against conformance profiles and a license policy. The input is an SBOM file
(CycloneDX 1.4 to 1.7, SPDX 2.2 or 2.3) or a `.nupkg` package, whose embedded CycloneDX SBOM is checked.

| Option | Meaning |
| --- | --- |
| `--profile <name>` | A profile to evaluate; repeat it, or separate names with `;`. |
| `--policy <file>` | A license policy file; see below. |
| `--report <file>` | Also write the findings as a Markdown table. |
| `--fail-on <severity>` | `warning` (the default) fails on any finding; `error` fails only on errors. |
| `--include-excluded` | Also evaluate the components that do not ship (see below). |
| `--upstream-conformance <mode>` | `warn` (the default), `error` or `ignore`: the gate of upstream findings (below). |
| `--waive <spec>` | Apply a waiver; repeat it. See *Waivers* below. |
| `--decoration <file>` | Apply the `waivers:` of a decoration file; repeat it. With `--variable[-file]`. |

Without `--profile` and `--policy` the tool checks `bsi-tr-03183-2`. `generate` evaluates the same profiles on the SBOM
it writes (topic `conformance-report`).

**Scope of delivery.** The component rules evaluate the components that ship. A component is skipped only with positive
evidence: the subject reaches it, but through no runtime path (CycloneDX `scope: excluded`; SPDX `BUILD_TOOL_OF`,
`DEV_TOOL_OF`, `DEV_DEPENDENCY_OF`, `TEST_DEPENDENCY_OF` or `TEST_TOOL_OF`; or only components that do not ship reach
it). A component that any runtime path reaches, or that no path reaches, ships. A skipped component stays in the SBOM,
and one `SBM7307` information gives the count and up to five names. BSI TR-03183-2 describes the scope of delivery (5.1,
8.1.11), but 5.2.2 reads "each component included in an SBOM", so use `--include-excluded` for an audit. The information
does not count in the summary and does not fail the run; "No findings." means no warning and no error.

**Profiles.** `ntia-2021` holds the NTIA 2021 minimum elements, with known unknowns (SBM7001 to SBM7008).
`cisa-2025` holds the four elements that the CISA 2025 draft adds: hash, license, tool name and generation context
(SBM7101 to SBM7104). `bsi-tr-03183-2` holds BSI TR-03183-2 v2.1.0 (SBM7201 to SBM7216) and applies to CycloneDX only:
an SPDX 2.x document gets SBM7210, because the guideline requires SPDX 3.0.1 or later. Each finding names the number of
affected components and cites the clause of the specification behind the rule in square brackets.

**License policy.** The file is YAML with the schema `sbommark-license-policy/1` ([[#policy]]). `allow` and `deny` list
SPDX license identifiers. A license expression is evaluated over its tree: `OR` passes when any branch passes, and
`AND` needs every term. A denied license is SBM7301 and a license that is not allowed is SBM7302, both errors.
`noassertion` (`error`, `warning` or `ignore`) sets the severity of components without a license. An exception names
the components that it exempts with a pattern (`*` and `?`) and a reason.

**Upstream findings.** A component whose data comes from the SBOM of a dependency package alone (the detector
`embedded-sbom` is the only one that produced it) has the data that upstream gave it, which the consumer cannot change.
A component rule that fails for such components is reported once, as `SBM7308` instead of the rule code, with the rule,
the count, the examples and `upstream: <package URL> <path>` in the message. `--upstream-conformance warn` (the default)
prints `SBM7308` as a warning that does not fail the check, and the summary names these warnings apart; `error` makes
them `SBM7309` errors, which fail the check; `ignore` prints one `SBM7310` information with their number and the rules.
A finding about any other component keeps its rule code and the strict gate, and a decoration that fills the gap
resolves the finding in every mode.

**Waivers.** `check` applies only the waivers that you give it, with `--waive` and `--decoration` (topic `waivers`;
the rest of a decoration file is ignored). A waived finding prints as `waived SBM7001: ...` and is counted apart
(`3 finding(s): 0 error(s), 3 warning(s), 1 waived.`), and the report gets a "Waived findings" table. A stale waiver is
`SBM7312` and an expired one `SBM7313`, both warnings. The waivers that the SBOM records itself are only shown, as
`recorded waiver, not applied` (`..., 2 recorded waiver(s) not applied.`): they change no finding. Pass the decoration
of the build to get its result.

**Exit code.** 0 when no finding reaches the severity of `--fail-on` (the upstream warnings `SBM7308` and the waived
findings do not count); 1
when one does, and when the input, a profile
name or the policy file is invalid ([[#no-input]]). The findings are printed to the standard output, one per line, and
the pipeline step of [[#gate]] fails the build on them.
