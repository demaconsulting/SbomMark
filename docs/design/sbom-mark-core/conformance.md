## Conformance

![Conformance Structure](ConformanceView.svg)

### Overview

The `Conformance` subsystem checks an SBOM against a conformance profile and against a license policy. A profile is a
named set of rules from a published minimum-elements specification: `ntia-2021`, `cisa-2025` (the CISA 2025 draft; the
name changes if the final differs) and `bsi-tr-03183-2` (BSI TR-03183-2 v2.1.0, the de facto baseline for the EU Cyber
Resilience Act). Each rule has a diagnostic code, so that a user can find the requirement behind a finding.

The subsystem is used in two places: the `check` command and `SbomDocument.Check`, which evaluate any documents the
caller supplies, and the end of the generation pipeline, which evaluates the profiles named in the generation options
and reports the findings as build warnings. Both use the same rules [D22].

The subsystem is planned to hold these units: `RuleEngine`, the three profiles (NTIA, CISA and BSI) and
`LicensePolicy`. They are documented under *Units* below until the implementing pull request (PR 8) adds a design file
per unit. `Conformance` is one of the two subsystems that reference YamlDotNet (the other is *Decoration*), for the
license policy file.

### Interfaces

**SbomDocument.Check**: Evaluates profiles and a license policy over a document.

- *Type*: In-process .NET instance method of the public API (PR 8).
- *Role*: Provider.
- *Contract*: Accepts an `SbomCheckOptions` with `Profiles` (a list of profile names) and `LicensePolicyPath`, and
  returns the diagnostics of the failed rules. It backs `sbommark check <sbom|nupkg> [--profile ...] [--policy <file>]
  [--report <md>] [--fail-on error|warning]`.
- *Constraints*: Does not modify the document. An unknown profile name is an error. Whether a finding is an error or a
  warning in `check` output, and how `--fail-on` maps to the exit code, is designed in PR 8; at generation, the
  findings are warnings.

**Generation-time conformance**: The call that the generation pipeline makes.

- *Type*: In-process internal .NET call.
- *Role*: Provider.
- *Contract*: Evaluates the profiles of `SbomGenerationOptions.ConformanceProfiles` (default `bsi-tr-03183-2`; the
  MSBuild property `SbomMarkConformance` takes a `;`-separated list or `none`) and returns the aggregated findings
  as warnings.
- *Constraints*: See *Aggregation*.

**Diagnostic codes**: Each rule reports a code from its profile's range. The Api subsystem's Diagnostic Catalog holds
the complete catalog.

- SBM7001 to SBM7008: NTIA 2021.
- SBM7101 to SBM7104: CISA 2025.
- SBM7201 to SBM7213: BSI TR-03183-2.
- SBM73xx: license policy; the codes are fixed in PR 8.

### Design

#### Rule evaluation

`RuleEngine` evaluates a profile as a list of rules. A rule examines a document and returns the components or
elements that fail it. The engine evaluates the **model plus the CycloneDX projection**, which is the field placement
that the CycloneDX writer would produce. The BSI rules therefore check what is actually written, for example the
`bsi:component:*` properties, the distribution reference and the compositions. A generated document has no source
format, so the projection is computed from the model; a loaded CycloneDX document is evaluated from its model, in
the same way.

A profile that applies to CycloneDX only reports a format finding for input in another format (see *BSI profile*).
Every rule documents its clause reference in the specification. Interpretations of the specification are flagged in
the rule documentation.

#### Aggregation

At generation, one diagnostic is reported per failed rule, with the count of the failing elements and up to five
component names, so that a rule that fails for every component does not flood the build log [D22]. For example:

```text
SBM7207: 14 components have no distribution (concluded) license: YamlDotNet, … — set SbomMarkConcludeFromDeclared or
decorate
```

Users can escalate the warnings with `WarningsAsErrors`. The BSI rules do not flag fields that the generator
populates (see *Field population* in *Generation Design*). The distribution (concluded) license is the notable case
(D23): for third-party packages it is set only from a decoration, the curated URL table, or the opt-in
`SbomMarkConcludeFromDeclared`. By default SBM7207 therefore reports once for those packages, and the generated
document is otherwise BSI conformant except for the documented fields that cannot be derived.

#### NTIA 2021 profile

The profile follows the NTIA minimum elements and includes known unknowns:

- SBM7001: supplier.
- SBM7002: component name.
- SBM7003: version.
- SBM7004: unique identifier.
- SBM7005: dependency relationship.
- SBM7006: SBOM author.
- SBM7007: timestamp.
- SBM7008: known unknowns.

Files carry the version, supplier and manufacturer of their container, which satisfies checkers that iterate every
component [D22].

#### CISA 2025 profile

The CISA 2025 draft adds four rules, and the profile is named `cisa-2025`:

- SBM7101: hash.
- SBM7102: license.
- SBM7103: tool name.
- SBM7104: generation context (recorded in the creation info; see *Generation Design*).

#### BSI profile

The BSI TR-03183-2 v2.1.0 profile applies to CycloneDX only. SPDX 2.x input is reported as non-conformant by format
(SBM7210), because BSI requires SPDX 3.0.1 or later, so an SPDX 2.3 document can never conform [D22]. The rules are:

- SBM7201: SBOM creator email or URL.
- SBM7202: timestamp.
- SBM7203: component creator email or URL.
- SBM7204: component name and version.
- SBM7205: file name.
- SBM7206: dependency and containment completeness.
- SBM7207: distribution (concluded) license.
- SBM7208: SHA-512 of the deployable component.
- SBM7209: executable, archive and structured properties.
- SBM7210: format or version not accepted (SPDX 2.x, or CycloneDX before 1.6).
- SBM7211: vulnerability data present (a MUST NOT).
- SBM7212: source URI (if it exists).
- SBM7213: deployable URI (if it exists).

The clause reference of every rule is added in PR 8, confirmed against the technical guideline when the pull request
starts. A component with a SHA-512 but without a distribution URL (for a feed other than nuget.org, where no URL can
be derived offline) is flagged by the deployable-URI rule, and a decoration can supply the URL. Whether file
components need a distribution URI is an interpretation that PR 8 flags for the owner's review.

#### License policy

A license policy is a YAML file that the `check` command reads with `--policy`:

```yaml
schema: sbommark-license-policy/1
allow: [ <license-id>, … ]
deny: [ <license-id>, … ]
noassertion: error|warning|ignore
exceptions:
  - match: <component match>
    reason: <string>
```

`noassertion` sets the severity of a component whose license is `NOASSERTION`. Each entry of `exceptions` names the
component that it exempts and a reason. The form of `match` is fixed in PR 8.

The policy is evaluated over the SPDX expression tree of each license, not over its text:

- An `OR` expression passes if any branch passes.
- An `AND` expression needs every term to pass.

The license policy's own diagnostics use the SBM73xx range.

#### Units

The units are planned and get their own design files in PR 8.

- **RuleEngine**: evaluates a profile over the model and the CycloneDX projection, aggregates the findings per rule
  (the count and up to five examples), and returns the diagnostics.
- **NTIA profile**: the rules SBM7001 to SBM7008.
- **CISA profile**: the rules SBM7101 to SBM7104.
- **BSI profile**: the rules SBM7201 to SBM7213, each with a clause reference, including the format rule for SPDX 2.x
  input.
- **LicensePolicy**: reads the policy file with YamlDotNet, validates its schema, and evaluates allow, deny,
  `noassertion` and exceptions over the SPDX expression tree. It reports the SBM73xx diagnostics.
