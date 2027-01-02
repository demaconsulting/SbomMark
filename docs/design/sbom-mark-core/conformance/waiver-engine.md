### WaiverEngine

![Conformance Structure](ConformanceView.svg)

#### Purpose

`WaiverEngine` decides which conformance waivers are valid and what they excuse (decision D82, GitHub issue #101). Its
single responsibility is the waiver logic over the model: which rules can be waived, how the waivers that a caller
states are validated, resolved to a component and recorded, and how the waivers that a component records are matched
against the components that fail a rule. It holds no rule and produces no aggregate diagnostic of a rule; `RuleEngine`
calls it while it evaluates, and `DecorationEngine` and `SbomGenerator` call it to record waivers.

#### Data Model

**WaiverRecord** (internal record of the `SbomModel` unit, file `Model/WaiverProperties.cs`): `Rule` (the code,
`SBM` and four digits), `Reason` (one line, never empty), `ReviewedBy` (one line, or null) and `Until` (`DateOnly`, or
null). A component records a waiver as component properties, so no other state exists: `sbommark:waiver:<rule>` (the
reason), `sbommark:waiver:<rule>:reviewed-by` and `sbommark:waiver:<rule>:until` (`yyyy-MM-dd`); see *SbomModel
Design*.

**WaiverMatch** (internal record): a `Component` and the `WaiverRecord` that it records.

**WaiverSplit** (internal record): the failing components of one rule after the waivers were applied: `Active` (the
components whose finding stays, in the order of the model, the components with an expired waiver included), `Waived` (a
list of `WaiverMatch`: the components that a valid waiver excuses) and `Expired` (a list of `WaiverMatch`: the
components whose waiver has expired, which are also in `Active`).

**WaiverEngine** (internal static, stateless, thread-safe):

- `StaleCode` and `ExpiredCode`: `SBM7312` and `SBM7313`.
- `WaivableCodes`: the codes that a waiver may name, in code order. They are the component-level rules
  (`ConformanceRule.ComponentLevel`) of `NtiaProfile.Rules`, `CisaProfile.Rules` and `BsiProfile.Rules`, each kept with
  the name of its profile, so the table is built once from the profile files and cannot drift from them.
- The codes that are not waivable: the document-level rules (SBM7006, SBM7007, SBM7103, SBM7104, SBM7201, SBM7202,
  SBM7210, SBM7211 and SBM7216, which name no component) and the license policy findings SBM7301 to SBM7304 (the policy
  file has its own `exceptions`). The codes SBM7307 to SBM7311 are not rules.

#### Key Methods

**CheckRule**: Checks the rule code that a waiver names.

- *Parameters*: `string? rule`.
- *Returns*: null when the rule can be waived, otherwise the problem in words, for an SBM4009 message: the text is not
  a rule code, the rule is about the document as a whole, it is a license policy finding, or it is not a component-level
  rule (the message then lists the waivable codes).
- *Preconditions*: None. *Postconditions*: None; no state is changed.

**ProfileOf** and **RuleOf**: the name of the profile and the `ConformanceRule` of a waivable code; null for a code that
is not waivable.

**AsOf**: The date that every expiry is compared with.

- *Parameters*: `SbomModel model`.
- *Returns*: `DateOnly.FromDateTime(model.Timestamp.UtcDateTime)`, the UTC calendar date of the creation time of the
  SBOM, or null when the model has no timestamp.
- *Postconditions*: The wall clock is never read. At generation the timestamp is the resolved timestamp of decision D7
  (`--timestamp`, the NuGet `DeterministicTimestamp`, `SOURCE_DATE_EPOCH`, else the time of generation); in a loaded
  document it is the CycloneDX `metadata.timestamp` or the SPDX `creationInfo.created`.

**ValidateOptions**: Validates the waivers of `SbomGenerationOptions.Waivers` before anything is generated.

- *Parameters*: `IReadOnlyList<SbomWaiver?> waivers`.
- *Returns*: nothing; it throws when a problem exists.
- *Algorithm*: for each waiver, at the location `SbomGenerationOptions.Waivers[i]`: a null element, a missing rule, a
  rule that `CheckRule` rejects, a blank component, a reason that is empty after `WaiverProperties.OneLine`, a reviewer
  that is blank after the same normalization, and an `until` that is not a real date of the form `yyyy-MM-dd` are each
  SBM4009; a repeated rule and component (the component compared ignoring case) is SBM4006. Every problem is collected.
- *Postconditions*: One `SbomException` carries all the problems.

**ApplyOptions**: Resolves and records the validated option waivers.

- *Parameters*: `SbomModel model`, `IReadOnlyList<SbomWaiver> waivers`.
- *Algorithm*: each component text is resolved by `ResolveOption` (below); the waiver becomes a `WaiverRecord` with the
  reason and reviewer on one line. A waiver whose rule and component were already planned in this call, or that differs
  from the waiver that the component already records for the rule (from a decoration, or from a loaded SBOM), is
  SBM4006; recording the same waiver again is not an error, so that applying a decoration twice, or to an SBOM that it
  wrote earlier, changes nothing. All waivers are resolved and planned before the first one is written.
- *Postconditions*: The model is unchanged when any waiver fails; otherwise the properties of every waiver are written.

**ResolveOption** (private): Resolves the component text of a waiver that the caller states, in this order: `subject`
(SBM4005 when the document has no subject); `purl:` and a package URL, compared by identity without the qualifiers and
the subpath (`PackageUrl.SameIdentity`; a text that is not a package URL is SBM4009, no match is SBM4005); the
component that carries the decoration id (`DecorationEngine.IdProperty`); the one component whose name equals the text,
ignoring letter case, which is the package id of a NuGet package. No match is SBM4005 and a name that several components
share is SBM4009, which names `purl:` as the remedy. There is no wildcard, list or global form.

**Conflicts** and **Attach**: `Conflicts` is true when a component records a waiver of the same rule that differs from
the one to record, and `DecorationEngine` uses it in its checks before it changes the model; `Attach` writes a
`WaiverRecord` on the component of a key. A decoration resolves its references itself (they are the relationship
references, see *DecorationEngine Design*) and only calls these two methods.

**Split**: Splits the failing components of a rule by their recorded waivers.

- *Parameters*: `ConformanceRule rule`, `IReadOnlyList<Component> failing`, `DateOnly? asOf`.
- *Returns*: a `WaiverSplit`.
- *Algorithm*: for each failing component the waiver with the code of the rule is read with `WaiverProperties.Read`. A
  component without one stays `Active`. A waiver without `until` is valid. A waiver with `until` is valid when `asOf`
  is not null and `asOf <= until`, so the last day is included; it is expired otherwise, including when the SBOM has no
  timestamp (it cannot show that the waiver is current, so it fails safe). A valid waiver puts the component in
  `Waived`; an expired one puts it in `Active` and in `Expired`.

**Expired**, **Stale** and **ToFinding**: build the SBM7313 warning for an expired waiver (it names the rule, the
component, the expiry and the date of the SBOM, or says that the SBOM has no timestamp), the SBM7312 warning for a
waiver that matches nothing (it names the rule, the component, the reviewer and the reason, and says that the component
is not evaluated because it does not ship, see SBM7307, when that is the case), and the `SbomWaivedFinding` of a waived
component (the code, the severity that the rule has, the title of the code, the clause, the name of the component, and
the reason, the reviewer and the expiry of the waiver).

#### Error Handling

`ValidateOptions` and `ApplyOptions` throw `SbomException` with SBM4009 (an invalid value, or a name that several
components share), SBM4006 (a duplicate) and SBM4005 (a component that is not found); the decoration reports the same
codes with its own locations. `Split`, `Expired`, `Stale` and `ToFinding` throw for no valid model. Reading is tolerant
(see *SbomModel Design*): a recorded waiver that is not valid, for example an unparsable `until`, is not a waiver, so an
edited SBOM cannot fail a check and the finding that the waiver would have excused stays visible. Null arguments of the
internal methods throw `ArgumentNullException`.

#### Dependencies

- **NtiaProfile**, **CisaProfile** and **BsiProfile** — their rule lists build the table of the waivable rules.
- **RuleEngine** — the profile names (`ntia-2021`, `cisa-2025`, `bsi-tr-03183-2`) and `ConformanceRule`. `RuleEngine`
  also calls `WaiverEngine`, so the two units depend on each other (see *Callers*).
- **DecorationEngine** — the constant `IdProperty`, the name of the property that carries the local id of a component
  that a decoration added, which option waivers may use. `DecorationEngine` also calls `WaiverEngine`, so this
  dependency is mutual too. Both cycles are inside the one assembly, use constants and static methods only, and are
  accepted (decision D82).
- **SbomModel** — `SbomModel`, `Component`, `WaiverProperties` and `WaiverRecord`; **PackageUrl** — `TryParse` and
  `SameIdentity`.
- **SbomDiagnostic** — `DiagnosticCatalog` for the codes, the severity and the title, and the exception.
- **Api types** — `SbomWaiver` (the option type) and `SbomWaivedFinding`.

#### Callers

- **RuleEngine** — `EvaluateDetailed` reads the waivers through `Split` for every component-level rule in both passes,
  creates the SBM7312, SBM7313 and waived findings, and uses `AsOf`, `RuleOf`, `Expired`, `Stale` and `ToFinding`.
- **DecorationEngine** — `Apply` calls `Conflicts` in its checks and `Attach` when it records the `waivers` of a
  decoration.
- **DecorationFileReader** — validates the `rule` of a waiver with `CheckRule`.
- **SbomGenerator** — calls `ValidateOptions` at the start of the run and `ApplyOptions` after the decorations.
