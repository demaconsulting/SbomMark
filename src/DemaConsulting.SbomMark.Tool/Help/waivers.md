---
title: Conformance waivers
summary: Accept an unavoidable conformance finding for one component, and record it.
aliases:
  - waiver
  - waive
tags:
  - tutorial
order: 5
see-also:
  - generate
  - check
  - conformance-report
  - command-line
examples:
  - name: decoration
    kind: snippet
    language: yaml
    save-as: waivers.decoration.yaml
    description: Waive the missing supplier of a bundled system library, with the reviewer and an expiry date.
    content: |
      schema: sbommark-decoration/1
      components:
        - id: system-libs
          name: System libraries
          version: "1.0"
          kind: library
      relationships:
        - { from: subject, type: contains, to: system-libs }
      waivers:
        - rule: SBM7001
          component: system-libs
          reason: System library of the build image; its supplier cannot be identified.
          reviewed-by: build-team
          until: 2027-06-30
  - name: generate
    kind: snippet
    language: shell
    save-as: generate-waivers.sh
    description: Generate the SBOMs with the waiver, and fail the build on any finding that is not waived.
    content: |
      {{tool}} generate --nupkg My.Tool.1.0.0.nupkg --output sbom \
        --assets "obj/project.assets.json;tfm=net10.0" \
        --decoration waivers.decoration.yaml \
        --timestamp 2027-01-15T00:00:00Z \
        --conformance-report sbom/conformance.json --conformance-fail-on warning
  - name: waive
    kind: snippet
    language: shell
    save-as: waive-option.sh
    description: Waive the missing supplier of one NuGet package without a decoration file. Every value is percent-encoded.
    content: |
      {{tool}} generate --nupkg My.Tool.1.0.0.nupkg --output sbom \
        --assets "obj/project.assets.json;tfm=net10.0" \
        --waive "rule=SBM7001&component=Contoso.Native&reason=Vendor%20cannot%20be%20identified&reviewed-by=build-team&until=2027-06-30" \
        --timestamp 2027-01-15T00:00:00Z
  - name: check
    kind: snippet
    language: shell
    save-as: check-waivers.sh
    description: Check the written SBOM with the same decoration, so that the result agrees with generate.
    content: |
      {{tool}} check sbom/My.Tool.1.0.0.cdx.json --profile ntia-2021 \
        --decoration waivers.decoration.yaml
---
A conformance finding that cannot be avoided, such as the supplier of a system library that nobody can identify, would
fail a `--conformance-fail-on` gate forever. A waiver accepts that one finding for that one component, says why, and
stays visible. It is not a way to lower the bar: a waiver names exactly one rule and one component, and there are no
wildcards, no lists and no global waivers.

**Decoration.** `waivers:` is a list in a decoration file (`{{tool}} help generate`; [[#decoration]] shows one). An
entry has these keys, and any other key is `SBM4003`:

| Key | Meaning |
| --- | --- |
| `rule` | Required. The code of a component-level rule of a profile, such as `SBM7001`. |
| `component` | Required. `subject`, the `id` of a component of the file, or `purl:` and a package URL. |
| `reason` | Required. Why the finding is accepted. |
| `reviewed-by` | The person or team that reviewed the waiver. |
| `until` | The last day the waiver holds, as `yyyy-MM-dd` (UTC, inclusive). |

An unknown or non-waivable rule, a missing `reason`, a bad date and a component that matches nothing are errors
(`SBM4009`, `SBM4005`); a rule waived twice for one component is `SBM4006`. Only the rules that examine components can
be waived: the rules about the whole document (such as the SBOM author or timestamp) and the license policy findings
(`SBM7301` to `SBM7304`, which have `exceptions` in the policy file) cannot.

**Option.** `--waive "rule=<SBMnnnn>&component=<component>&reason=<text>[&reviewed-by=<name>][&until=<yyyy-MM-dd>]"` on
`{{tool}} generate` and `{{tool}} check` (repeatable; quote it, and percent-encode every value so that `&`, `=`, `;` and
`%` may appear in a reason) waives the same way without a decoration file ([[#waive]]). The `component` is `subject`,
the `id` of a decoration component, `purl:` and a package URL, or a package id that names exactly one component. A
`purl:` names the component by its full package URL, qualifiers and subpath included; it may leave them out only when
one component has that base identity. A reference that several components match is `SBM4009`, which names them. No
match is `SBM4005`, a bad value `SBM4009`, a rule waived twice for one component `SBM4006`. In MSBuild, the
`SbomMarkWaive` item does the same: `Include` is the component, and the metadata `Rule`, `Reason`, `ReviewedBy` and
`Until` are the other keys (`Component` overrides `Include`).

**Summary and gate.** A waived finding leaves the count: the summary says
`Conformance ntia-2021: 3 finding(s): 0 error(s), 3 warning(s), 1 waived.`, `check` and `generate --verbose` print
`waived SBM7001: ...: system-libs; reason: ...; reviewed by build-team; until 2027-06-30`, and the JSON report lists it
under `waivedFindings` (topic `conformance-report`). A waived finding never fails `--conformance-fail-on` or `check
--fail-on`.

**Stale and expired.** A waiver that matches no finding of an evaluated profile is `SBM7312`, a warning: remove it. A
waiver whose `until` day has passed is `SBM7313`, a warning, and the finding it excused is reported again. Both count in
the summary and fail a `warning` gate, so waivers cannot pile up. A waiver for a rule of a profile that the run does not
evaluate is ignored.

**Which date.** The day is compared with the creation time of the SBOM (its UTC date), never with the wall clock: the
same inputs and `--timestamp` (or `SOURCE_DATE_EPOCH`) give the same result on every day. `check` uses the time recorded
in the SBOM, so a waiver that expires after an SBOM was created still holds for it; regenerating it enforces the expiry.
An SBOM without a timestamp cannot show that a waiver with an `until` day is current, so that waiver is expired.

**Recorded, not applied.** `generate` records its waivers in the SBOM: CycloneDX component properties
`sbommark:waiver:<rule>` (with `:reviewed-by` and `:until`), and one SPDX `REVIEW` annotation per waiver. A record is
the statement of whoever produced the SBOM, so `{{tool}} check` only shows it (`recorded waiver, not applied, ...`) and
never applies it: the finding stays, and it is neither stale nor expired. A check applies only the waivers that you give
it, so pass the decoration and `--waive` options of the build ([[#check]]) to get the result of `generate`. Waivers of a
dependency's own SBOM are never imported.
