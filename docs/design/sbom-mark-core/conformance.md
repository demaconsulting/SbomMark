## Conformance

![Conformance Structure](ConformanceView.svg)

### Overview

The `Conformance` subsystem checks an SBOM against a conformance profile and against a license policy. A profile is a
named set of rules from a published minimum-elements specification: `ntia-2021`, `cisa-2025` (the CISA 2025 draft; the
name changes if the final differs) and `bsi-tr-03183-2` (BSI TR-03183-2 v2.1.0, the de facto baseline for the EU Cyber
Resilience Act). Each rule has a diagnostic code and cites the clause of its specification, so that a user can find the
requirement behind a finding.

The subsystem is used in two places: the `check` command and `SbomDocument.Check`, which evaluate any documents the
caller supplies, and the end of the generation pipeline, which evaluates the profiles named in the generation options
and reports the findings as build warnings. Both use the same rules [D22]. `SbomDocument.Check` and the `check` command
are implemented (PR 8). The generation-time call, `RuleEngine.EvaluateForGenerationDetailed` (which evaluates like
`EvaluateForGeneration` and groups the findings by profile), is made by `SbomGenerator.Generate` after the model is
complete, and its warnings are part of the diagnostics of the generation result, which the `generate` command summarizes
for each profile (or prints with `--verbose`, decision D80). The MSBuild extension surfaces those diagnostics as build
warnings, one per failed rule, and its `SbomMarkConformance` property chooses the profiles (requirement
`SbomMarkMsbuild-System-ConformanceDiagnostics`).

The subsystem holds these units: `RuleEngine`, the three profiles (`NtiaProfile`, `CisaProfile` and `BsiProfile`),
`WaiverEngine` and `LicensePolicy`. `Conformance` reads the license policy file through the `YamlLoader` unit of
*Decoration*, the only code of the library that references SharpYaml (decision D71). Waivers (decision D82) let a
component record that one of its component-level findings is accepted; see *Waivers*.

### Interfaces

**SbomDocument.Check**: Evaluates profiles and a license policy over a document.

- *Type*: In-process .NET instance method of the public API.
- *Role*: Provider.
- *Contract*: Accepts an `SbomCheckOptions` with `Profiles` (a list of profile names, matched in any letter case),
  `LicensePolicyPath`, `IncludeExcluded` (default false) and `UpstreamConformance` (default `Warn`, decision D69), and
  returns one diagnostic per failed rule, ordered by
  code, and one SBM7307 information when components that do not ship were skipped. It backs
  `sbommark check <sbom|nupkg> [--profile ...] [--policy <file>] [--report <md>] [--fail-on error|warning] [--include-excluded] [--upstream-conformance warn|error|ignore] [--waive <spec>]... [--decoration <file>]...`.
- *Constraints*: Does not modify the document. An unknown profile name is SBM7306 and an invalid or missing policy file
  is SBM7305, both errors that the call throws as an `SbomException`. A check lists every failing component by name.
  Every rule finding has the fixed severity *warning* and the license policy findings that a policy forbids are
  *errors* (see *Severities*); how `--fail-on` maps to the exit code is designed in the *Commands* subsystem. A finding
  that a waiver of the caller accepts is not in the result (see *Waivers*); a waiver that the document records accepts
  nothing.

**SbomDocument.CheckDetailed**: Evaluates like `Check` and also returns the findings that the caller's waivers accept
and the waivers that the document records (decision D82).

- *Type*: In-process .NET instance method of the public API.
- *Role*: Provider.
- *Contract*: Accepts the same `SbomCheckOptions`, whose `Waivers` and `Decorations` are the waivers that the caller
  applies, and returns an `SbomCheckResult`: `Findings`, exactly what `Check` returns, `Waived`, the
  `SbomWaivedFinding` list ordered by code and then by component name, and `RecordedWaivers`, the `SbomRecordedWaiver`
  list of the waivers that the document records and the caller did not apply. `check` calls it.
- *Constraints*: As `Check`, and a waiver of the caller that cannot be applied is SBM4005, SBM4006 or SBM4009.

**Generation-time conformance**: The call that the generation pipeline makes.

- *Type*: In-process internal .NET call (`RuleEngine.EvaluateForGenerationDetailed`).
- *Role*: Provider.
- *Contract*: Evaluates the profiles of `SbomGenerationOptions.ConformanceProfiles` (default `bsi-tr-03183-2`; the
  MSBuild property `SbomMarkConformance` takes a `;`-separated list or `none`) over the model and returns the aggregated
  findings, which are warnings, and the SBM7307 information, grouped by profile (decision D80: the findings of each
  profile, and the notes that belong to no profile, which the generation result returns as `Conformance`), and the
  findings that waivers accept, which each profile lists apart (decision D82).
  `SbomGenerationOptions.ConformanceIncludeExcluded` (MSBuild property `SbomMarkConformanceIncludeExcluded`, default
  false) also evaluates the components that do not ship. `SbomGenerationOptions.UpstreamConformance` (MSBuild property
  `SbomMarkUpstreamConformance`, default `warn`) decides what the findings do that only the SBOM of a dependency package
  causes (see *Upstream findings*).
- *Constraints*: See *Aggregation*.

**Diagnostic codes**: Each rule reports a code from its profile's range. The Api subsystem's Diagnostic Catalog holds
the complete catalog.

- SBM7001 to SBM7008: NTIA 2021.
- SBM7101 to SBM7104: CISA 2025.
- SBM7201 to SBM7216: BSI TR-03183-2.
- SBM7301 to SBM7306: license policy and options (see *License policy*).
- SBM7307: information that the component rules skipped components that do not ship (see *Delivery scope*).
- SBM7308 to SBM7310: the findings that only the SBOM of a dependency package causes, as a warning, an error, or one
  information (see *Upstream findings*).
- SBM7311: the error of the opt-in conformance gate of `generate`, written by the tool (decision D80).
- SBM7312 and SBM7313: a waiver that matches no finding (stale) and a waiver that has expired, both warnings (see
  *Waivers*, decision D82).

### Design

#### Rule evaluation

`RuleEngine` evaluates a profile as a list of rules. A rule (`ConformanceRule`) examines the model and returns the
components or elements that fail it. The engine evaluates the **model**, whose fields map one to one to the CycloneDX
field placement that the CycloneDX writer produces. The BSI rules therefore check what is actually written, for example
the `bsi:component:*` properties, the distribution reference and the compositions. A generated document has no source
format, and a loaded CycloneDX document is evaluated from its model in the same way; a test saves a conformant document
as CycloneDX, loads it and checks that it passes every profile, which pins the correspondence.

A profile that applies to CycloneDX only reports a format finding for input in another format (see *BSI profile*).
Every rule carries the clause of its specification. Interpretations of a specification are flagged in the rule
documentation of the profile.

#### Delivery scope

By default every component-level rule of every profile examines the components that ship only (decision D54). A
component does not ship when the delivered roots reach it through some path but through no runtime path (skipping
requires positive evidence). The traversals start at the described components and at every component that no
relationship reaches. A runtime path follows the contains and derived-from relationships and the depends-on
relationships with a runtime or no scope, from the dependent to the dependency; a path of any kind follows every
relationship, from every component that it reaches, including one that does not ship. In the formats the excluded scopes
are CycloneDX `scope: excluded` on a component that a `dependencies` entry reaches, and SPDX `BUILD_TOOL_OF`,
`DEV_TOOL_OF`, `DEV_DEPENDENCY_OF`, `TEST_DEPENDENCY_OF` and `TEST_TOOL_OF`. So a component that only build or
development relationships reach does not ship, and neither does one that only a component that does not ship reaches (a
runtime dependency of a build tool, or what a build tool contains); a component that any runtime path from a root
reaches ships, and so does one that no root reaches at all (a cycle that nothing reaches), because there is no evidence
that it does not ship. The model keeps the scope on the relationships, so a generated model and a loaded CycloneDX or
SPDX document give the same decision. The rule engine computes the set once (`RuleText.NotShipped`) and the component
rules skip it; the document-level rules, the license policy and the SBOM itself are not affected, and the rule codes are
unchanged. One SBM7307 information reports the number of skipped components and up to five names, so the default cannot
hide a finding silently. `SbomCheckOptions.IncludeExcluded`, `SbomGenerationOptions.ConformanceIncludeExcluded`,
`check --include-excluded`, `generate --conformance-include-excluded` and the MSBuild property
`SbomMarkConformanceIncludeExcluded` evaluate every listed component instead. The default is an interpretation: BSI
TR-03183-2 describes the scope of delivery (5.1, 8.1.11) but 5.2.2 reads "each component included in an SBOM". This
replaces the rule-specific exemption of build-only components in SBM7001 and SBM7008 (decision D48). A CycloneDX
component with `scope: excluded` that no dependency entry reaches has no relationship, so it is evaluated; a model field
for the scope would close that gap.

#### Upstream findings

A component that only the SBOM of a dependency package describes (the detector `embedded-sbom` is its only detector, and
it names its source SBOM, decision D69) has the data that the upstream SBOM gave it, which the consumer cannot change. A
component rule that fails for such components is therefore reported apart, once for each failed rule, by
`SbomUpstreamConformance`: SBM7308 (a warning, the default), SBM7309 (an error) or one SBM7310 (information, with the
number of findings and the rules). The message names the rule and its title, the components, and the source SBOMs
(`upstream: {package URL} {path}`). The engine evaluates each component rule twice, once for every other component (the
rule code and the strict gate) and once for the upstream-only components, after the scope of delivery has been applied,
on the final decorated model: a decoration or another detector that fills the gap resolves the finding in every mode.
The classification uses only properties of the model, so a check of a loaded document or a package classifies as
generation does. The tool's `check` does not count SBM7308 as failing and names the upstream warnings apart in its
summary, so a check of a consumer with `--fail-on warning` passes while it prints the gaps; the MSBuild task never
promotes SBM7xxx under `TreatWarningsAsErrors`, and SBM7309 is an error, so it fails the pack.

#### Waivers

A conformance finding that cannot be avoided, for example the supplier of a system library that nobody can identify,
would fail a `--conformance-fail-on` gate for ever. A waiver (decision D82) accepts one component-level finding for one
component, says why, and stays visible. The waivers that the caller supplies are applied; a waiver that an SBOM merely
records is shown and never applied, because a record in an SBOM is the statement of whoever produced it (an SBOM from
outside must not be able to excuse its own gaps). `generate` records the waivers that it applies in the SBOM it writes,
and a `check` that is given the same waivers agrees with it.

**What can be waived.** The component-level rules of the three profiles, the rules that the delivery scope applies to.
The document-level rules (they name no component) and the license policy findings SBM7301 to SBM7304 (the policy has its
own `exceptions`) cannot be waived, and a waiver that names one is an SBM4009 error. A waiver names one rule and one
component: there is no wildcard, list or global waiver. `WaiverEngine` holds the table of the waivable rules, built from
the profile files.

**Where a waiver comes from.** For a generation: the `waivers` list of a decoration file (`DecorationFileReader`
validates it, `DecorationEngine` applies and records it), and the waivers of `SbomGenerationOptions.Waivers` (`--waive`,
the MSBuild item `SbomMarkWaive`), which `SbomGenerator` validates at the start of the run and applies after the
decorations. Each is recorded on the component as properties (see *SbomModel Design*): CycloneDX writes them as
component properties and SPDX as one `REVIEW` annotation per waiver of the package (see *Formats Design*). For a check:
`SbomCheckOptions.Waivers` (`check --waive`) and the `waivers` of `SbomCheckOptions.Decorations` (`check --decoration`),
which `SbomDocument.CheckDetailed` resolves against the loaded model with `WaiverEngine.Supplied` without recording
anything; a decoration waiver names `subject`, a `purl:` reference or the id of a decoration component, which is found
in the property `sbommark:decorationId` that the generation recorded, and the rest of a decoration file is ignored. The
rule engine evaluates the list of applied waivers that it is given and never reads the waivers from the component
properties, so a loaded SBOM does not evaluate with the waivers of its producer. The waivers of the SBOM of a dependency
package are never imported (the embedded SBOM merger copies fields and never component properties), and are not applied
either.

**Evaluation.** For each component-level rule, in both passes of the rule engine (the first-party components and the
upstream-only components, see *Upstream findings*), the failing components are split by `WaiverEngine.Split`:

- a component with a valid waiver of the caller leaves the finding (the count of affected components is the active ones,
  and a rule whose every failing component is waived gives no diagnostic) and is listed as a waived finding of the
  profile;
- a component with an expired waiver stays in the finding, so the finding is reported again, and the waiver gets one
  SBM7313 warning;
- after all rules of all profiles ran, a supplied waiver whose rule is a component rule that was evaluated, and that met
  no failing component, gets one SBM7312 warning (stale): the finding is gone, or the component is not evaluated because
  it does not ship (the message says so, see *Delivery scope*; `IncludeExcluded` evaluates it). A waiver of a rule that
  no evaluated profile ran is not considered, so one decoration can serve several profiles without noise.

A waiver that is stale is a warning, so it counts in the summary and fails a `warning` gate: waivers cannot pile up. A
waiver for an SBM7008 finding (known unknowns) should rarely be needed, because a component that states that its
dependencies are complete or incomplete satisfies the rule, and a waiver for a component that states completeness is
stale (SBM7312).

**Which date.** A waiver with an `until` date is valid while the UTC date of the creation time of the SBOM
(`SbomModel.Timestamp`) is not after it; the day itself is included. At generation the creation time is the resolved
timestamp of decision D7 (`--timestamp`, `DeterministicTimestamp`, `SOURCE_DATE_EPOCH`, else the time of generation),
and in a check it is the time recorded in the SBOM. The waiver logic never reads the wall clock, so a result is a
function of the SBOM alone. Consequently a waiver that expires after an SBOM was created still holds for that SBOM when
it is checked later, and regenerating the SBOM enforces the expiry. An SBOM without a timestamp cannot show that a
waiver with an `until` date is current, so that waiver counts as expired; a waiver without `until` never expires.

**Results.** The waived findings are not diagnostics, because a diagnostic has one fixed severity per code and every
consumer counts them: they are `SbomWaivedFinding` objects in `SbomProfileResult.Waived` and `SbomCheckResult.Waived`.
`SbomProfileResult.Errors` and `Warnings` exclude them. SBM7312 and SBM7313 are ordinary warnings of the profile of the
rule, in `Findings` and in the diagnostics of the generation result. An expired waiver therefore counts twice: the
finding that returns and the SBM7313 warning. The waivers that the SBOM records and that the caller did not supply are
`SbomRecordedWaiver` objects in `SbomCheckResult.RecordedWaivers` (and `SbomConformanceSummary.RecordedWaivers`, which
is empty for a generation, whose waivers are all applied): they are listed with their rule, component, reason, reviewer
and expiry as recorded, change no finding, count for no gate, and are never stale or expired.

#### Severities

The catalog fixes one severity per code (D13). Every rule finding is a *warning*, because generation reports them as
warnings (D22) and a consumer escalates them with `WarningsAsErrors` or `--fail-on warning`. SBM7307 is the one
information of the range: it never fails a gate and is not counted as a finding; SBM7310 is the other. SBM7308 is a
warning, and SBM7309 the error of the same finding. The license policy
findings that a policy can forbid are *errors*: SBM7301 (denied license), SBM7302 (license not on the allow list) and
SBM7303 (a license of NOASSERTION that the policy treats as an error). SBM7304 is the same finding as a warning, so the
`noassertion` setting of the policy chooses between two codes. SBM7305 (the policy file) and SBM7306 (the profile name)
are errors of the options that make the check impossible. SBM7311 is an error that no rule produces: the tool writes it
when the opt-in gate of `generate --conformance-fail-on` fails (decision D80), so the library never returns it. SBM7312
and SBM7313, the stale and the expired waiver, are warnings (decision D82).

#### Aggregation

One diagnostic is reported per failed rule, with the number of failing elements and their names, so that a rule that
fails for every component does not flood the build log [D22]. At generation the diagnostic names up to five components
and counts the rest; a check names every component, because the user needs the list to fix them. For example:

```text
SBM7207: Components have no distribution (concluded) license: 14 affected (YamlDotNet, …, and 9 more)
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
- SBM7004: unique identifier (a package URL or a CPE).
- SBM7005: dependency relationship (a component that no relationship includes, except the subject).
- SBM7006: SBOM author.
- SBM7007: timestamp.
- SBM7008: known unknowns (a component that lists no dependency and does not state that its dependencies are complete
  or incomplete).

Files carry the version, supplier and manufacturer of their container, which satisfies checkers that iterate every
component [D22]; the rules therefore examine components only.

#### CISA 2025 profile

The CISA 2025 draft adds four rules to the NTIA elements, and the profile is named `cisa-2025`; it holds only the four,
and a caller that wants the whole draft names `ntia-2021` as well:

- SBM7101: hash (of the component or of its distribution reference).
- SBM7102: license (a declared or concluded license expression; NOASSERTION and NONE are not a license).
- SBM7103: tool name.
- SBM7104: generation context (the lifecycle phase or the context text of the creation information; see *Generation
  Design*).

#### BSI profile

The BSI TR-03183-2 v2.1.0 profile applies to CycloneDX only. SPDX 2.x input is reported as non-conformant by format
(SBM7210), and no other BSI rule is evaluated for it, because BSI requires SPDX 3.0.1 or later, so an SPDX 2.3 document
can never conform [D22]. A CycloneDX document before 1.6 gets SBM7210 too, and its other rules are evaluated as for 1.6.
The rules, with their clauses of the guideline, are:

- SBM7201: SBOM creator email or URL (5.2.1).
- SBM7202: timestamp (5.2.1).
- SBM7203: component creator email or URL (5.2.2).
- SBM7204: component name and version (5.2.2).
- SBM7205: file name (5.2.2).
- SBM7206: dependency and containment completeness (5.2.2).
- SBM7207: distribution (concluded) license (5.2.2).
- SBM7208: SHA-512 of the deployable component (5.2.2).
- SBM7209: executable, archive and structured properties (5.2.2).
- SBM7210: format or version not accepted (4): SPDX 2.x, or CycloneDX before 1.6.
- SBM7211: vulnerability data present (3.1, a MUST NOT).
- SBM7212: source URI, if it exists (5.2.4).
- SBM7213: deployable URI, if it exists (5.2.4).
- SBM7214: original (declared) license, if it exists (5.2.4).
- SBM7215: other unique identifier, a package URL or a CPE, if it exists (5.2.4).
- SBM7216: SBOM URI, the serial number, if it exists (5.2.3).

The clause numbers are those of v2.1.0 of 20 August 2025, verified against BSI TR-03183-2 v2.1.0 (official PDF). Every
requirement of the clauses that the rules cite is a MUST (3.1: a MUST NOT), and the guideline has no SHOULD among the
data fields, so no rule has a lower severity than another (see *Severities*).

Interpretations, flagged for the owner's review:

1. SBM7206: the guideline requires whether a dependency list is complete to be indicated clearly. The model holds an
   absent statement and an `unknown` one as the same state, and an unknown statement is not a clear indication, so the
   rule flags a component whose dependency completeness is unknown, and a container whose content completeness is
   unknown. The CycloneDX mapping of the guideline lists `unknown` among the values of a composition, because the format
   has it; the requirement text is what the rule follows.
2. SBM7212: the source URI is required "if it exists". It is taken as existing when the home page of a component is on
   a source hosting site (GitHub, GitLab, Bitbucket or Codeberg) and no repository is recorded, so a package without
   any repository address is not flagged.
3. SBM7213: the deployable URI is taken as existing for every component that has a SHA-512 of its deployable form,
   because the hash comes from the package that was downloaded. A component with a SHA-512 but without a distribution
   URL (for a feed other than nuget.org, where no URL can be derived offline) is therefore flagged, and a decoration
   can supply the URL.
4. SBM7214 and SBM7215: the original license and the other unique identifier are taken as existing for every
   component, because a package has both. A project that the build compiled has no package identity (D28), so a
   generated model does not ask it for a package URL; a loaded document is never exempt, because its properties are
   not trusted.
5. SBM7216: the SBOM URI is the serial number. A generated document always gets one (D8); a loaded document is flagged
   when its source has none.
6. Files need no distribution URI and are not examined: they are payload of their container, and the writer gives them
   the version, supplier and manufacturer of the container.
7. The subject of a generated document is exempt from SBM7208 and SBM7213, because its hash and address cannot exist
   before the package does (D19: `extract` adds them); the subject of a loaded document is not exempt.
8. The guideline lets a *logical component* (3.2.2: an operating system, application, framework or container that groups
   other components) carry only the creator, name, version, dependencies, licenses and identifiers. A model has no
   reliable marker of a logical component, so none is told apart and every component is expected to carry the data of a
   deployable one.
9. Assembled content is exempt from SBM7205, SBM7208 and SBM7209 (D59, D60): a component that has no file name, hash
   or contained file and that a *contains* or *derived-from* edge reaches from a component with a file (or from such
   content) has no file of its own, and BSI TR-03183-2 v2.1.0, 3.2.1, says that information which is unavailable
   because of the way a component is assembled is omitted even if required (the hash or file name are its examples).
   The evidence is structural and positive, as in D54, and holds for a loaded document as well, because the edges and
   the missing hash survive a CycloneDX round trip. A component that states a `filename` or `hashes` in a decoration, or
   that only a depends-on edge reaches, keeps every rule; the other rules (creator, licenses, completeness, identifiers)
   always apply.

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

Each `allow` and `deny` entry is one license term that parses as an SPDX license expression without `AND` or `OR`: an
identifier, an identifier with `+`, a `WITH` exception or a `LicenseRef-`. `noassertion` (default `warning`) sets the
severity of a component whose license is `NOASSERTION` or `NONE`. Each entry of `exceptions` names the components that
it exempts and a reason. The `match` is a pattern with `*` and `?` wildcards, compared case-insensitively with the
component name, with `name@version` and with the package URL.

The policy is evaluated over the SPDX expression tree of the license of each component, which is its concluded license
when it has one and otherwise its declared license, not over its text:

- An `OR` expression passes if any branch passes.
- An `AND` expression needs every term to pass.
- A term passes if it is not on the deny list and, when the allow list is not empty, is on the allow list. A `WITH`
  term also matches the entry of its license without the exception, and a `+` term also matches the `-or-later`
  identifier.

An expression that fails because a term is denied is SBM7301; one that fails only because no allowed term satisfies it
is SBM7302. The license policy's own diagnostics use the SBM73xx range (SBM7301 to SBM7306, see *Severities*).

#### Units

- **RuleEngine**: evaluates a profile over the model, aggregates the findings per rule (the count and the names, up to
  five at generation), applies the waivers that the caller supplied, and returns the diagnostics, the waived findings
  and the recorded waivers. See *RuleEngine Design*.
- **WaiverEngine**: the waivable rules, the validation, resolution and recording of the waivers that a caller states,
  the split of failing components by the waivers that the caller supplied, and the list of the waivers that a model
  records. See *WaiverEngine Design*.
- **NtiaProfile**: the rules SBM7001 to SBM7008. See *NtiaProfile Design*.
- **CisaProfile**: the rules SBM7101 to SBM7104. See *CisaProfile Design*.
- **BsiProfile**: the rules SBM7201 to SBM7216, each with a clause reference, including the format rule for SPDX 2.x
  input. See *BsiProfile Design*.
- **LicensePolicy**: reads the policy file through `YamlLoader` (YAML 1.2 within fixed bounds), validates its schema,
  and evaluates allow, deny,
  `noassertion` and exceptions over the SPDX expression tree. It reports the SBM73xx diagnostics. See *LicensePolicy
  Design*.
