### WaiverEngine

![Conformance Structure](ConformanceView.svg)

#### Purpose

`WaiverEngine` decides which conformance waivers are valid and what they excuse (decision D82, GitHub issue #101). Its
single responsibility is the waiver logic over the model: which rules can be waived, how the waivers that a caller
states are validated and resolved to a component, how a waiver is recorded on a component, how the waivers that the
caller supplied are matched against the components that fail a rule, and which waivers a model records that nobody
applied. It holds no rule and produces no aggregate diagnostic of a rule; `RuleEngine` calls it while it evaluates, and
`DecorationEngine`, `SbomGenerator` and `SbomDocument` call it to record or resolve waivers.

A waiver has two separate lives. The waivers that the caller states (the decorations and options of `generate`, the
`--decoration` and `--waive` of `check`) are **applied**: they are validated, resolved to component keys
(`AppliedWaiver`) and evaluated, so they change findings. A waiver is also **recorded** on the component it excuses as
properties, so that the SBOM that generation writes carries it and a loaded SBOM shows what its producer stated.
Evaluation never reads a recorded waiver: it is the statement of whoever produced the SBOM, and a foreign SBOM must not
be able to excuse its own gaps. The recorded waivers are only listed (`Recorded`).

#### Data Model

**WaiverRecord** (internal record of the `SbomModel` unit, file `Model/WaiverProperties.cs`): `Rule` (the code,
`SBM` and four digits), `Reason` (one line, never empty), `ReviewedBy` (one line, or null) and `Until` (`DateOnly`, or
null). A component records a waiver as component properties, so no other state exists: `sbommark:waiver:<rule>` (the
reason), `sbommark:waiver:<rule>:reviewed-by` and `sbommark:waiver:<rule>:until` (`yyyy-MM-dd`); see *SbomModel
Design*.

**AppliedWaiver** (internal record): the `Key` of a component and the `WaiverRecord` that the caller supplied for it.
The evaluation takes a list of these and nothing else.

**WaiverMatch** (internal record): a `Component` and the `WaiverRecord` that the caller supplied for it.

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

**ValidateOptions**: Validates the waivers of `SbomGenerationOptions.Waivers` or `SbomCheckOptions.Waivers` before
anything is generated or checked.

- *Parameters*: `IReadOnlyList<SbomWaiver?> waivers`, `string owner` (the options type, for the locations).
- *Returns*: nothing; it throws when a problem exists.
- *Algorithm*: for each waiver, at the location `<owner>.Waivers[i]`: a null element, a missing rule, a
  rule that `CheckRule` rejects, a blank component, a reason that is empty after `WaiverProperties.OneLine`, a reviewer
  that is blank after the same normalization, and an `until` that is not a real date of the form `yyyy-MM-dd` are each
  SBM4009; a repeated rule and component (the component compared ignoring case) is SBM4006. Every problem is collected.
- *Postconditions*: One `SbomException` carries all the problems.

**ApplyOptions**: Resolves and records the validated option waivers of a generation.

- *Parameters*: `SbomModel model`, `IReadOnlyList<SbomWaiver> waivers`.
- *Returns*: the waivers as `AppliedWaiver`s, which `SbomGenerator` evaluates together with the waivers of the
  decorations.
- *Algorithm*: each component text is resolved by `ResolveOption` (below); the waiver becomes a `WaiverRecord` with the
  reason and reviewer on one line. A waiver whose rule and component were already planned in this call, or that differs
  from the waiver that the component already records for the rule (from a decoration), is
  SBM4006; recording the same waiver again is not an error, so that applying a decoration twice changes nothing. All
  waivers are resolved and planned before the first one is written.
- *Postconditions*: The model is unchanged when any waiver fails; otherwise the properties of every waiver are written.

**Supplied**: Resolves the waivers that a caller supplies to a check against a loaded model, without recording
anything.

- *Parameters*: `SbomModel model`, `IReadOnlyList<SbomWaiver> waivers` (which `ValidateOptions` accepted), and the
  validated decorations with their source names.
- *Returns*: the `AppliedWaiver`s, the waivers of the decorations first, in file order, then the options.
- *Algorithm*: of a decoration only `DecorationData.Waivers` is used. A decoration reference is resolved against the
  loaded model: `subject` (SBM4005 when the document has no subject); `purl:` by `FindByPurl`; a local id by the
  property `DecorationEngine.IdProperty` that generation recorded on the component that the decoration added (no
  component with that id is SBM4005, and the message names the property). An option waiver is resolved by
  `ResolveOption`. The same rule for the same component from a second source is accepted when the waiver is identical
  (a check is given the decorations and options of a generation, which may state one waiver in two places) and is
  SBM4006 otherwise, and when it comes from the same source.
- *Postconditions*: The model is not changed; every problem is collected into one `SbomException`.

**ResolveOption** (private): Resolves the component text of a waiver that the caller states, in this order: `subject`
(SBM4005 when the document has no subject); `purl:` and a package URL, by `FindByPurl` (a text that is not a package
URL is SBM4009, no match is SBM4005, an ambiguous reference SBM4009); the component that carries the decoration id
(`DecorationEngine.IdProperty`); the one component whose name equals the text, ignoring letter case, which is the
package id of a NuGet package. No match is SBM4005 and a name that several components share is SBM4009, which names the
candidates by package URL and `purl:` as the remedy. There is no wildcard, list or global form.

**FindByPurl**: Finds the element that a `purl:` reference names.

- *Parameters*: the elements with their keys and package URL texts, and the reference.
- *Returns*: the key of the element, or null with the package URLs of the candidates when the reference is ambiguous
  (empty when it matches nothing).
- *Algorithm*: the reference is parsed and normalized by `PackageUrl` (the type, the case rules of the type, the
  version, the qualifiers sorted by key, the subpath) and compared with the canonical key of each element as a whole,
  so two elements that differ only in a qualifier or the subpath are two elements. A full reference that matches exactly
  one element names it. A reference that states neither qualifiers nor a subpath may leave them out: it then names the
  element with that base identity (`PackageUrl.SameIdentity`) only when there is exactly one; several make it
  ambiguous, and it names none of them, because a waiver applied to the first match could excuse the wrong component. A
  reference that states a qualifier or a subpath is never matched by the base identity. `AmbiguousPurl` builds the
  SBM4009 text, which names the candidates and the way out: the full package URL, or the decoration id.

**Conflicts** and **Attach**: `Conflicts` is true when a component records a waiver of the same rule that differs from
the one to record, and `DecorationEngine` and `ApplyOptions` use it in their checks before they change the model;
`Attach` writes a `WaiverRecord` on the component of a key. A decoration resolves its references itself (the
relationship references and, for a waiver, `FindByPurl`, see *DecorationEngine Design*) and only calls these two
methods.

**Split**: Splits the failing components of a rule by the waivers that the caller supplied.

- *Parameters*: `ConformanceRule rule`, `IReadOnlyList<Component> failing`, `DateOnly? asOf`,
  `IReadOnlyList<AppliedWaiver> supplied`.
- *Returns*: a `WaiverSplit`.
- *Algorithm*: for each failing component the supplied waiver with the key of the component and the code of the rule
  is looked up; the waivers that the component records as properties are never read. A component without one stays
  `Active`. A waiver without `until` is valid. A waiver with `until` is valid when `asOf`
  is not null and `asOf <= until`, so the last day is included; it is expired otherwise, including when the SBOM has no
  timestamp (it cannot show that the waiver is current, so it fails safe). A valid waiver puts the component in
  `Waived`; an expired one puts it in `Active` and in `Expired`.

**Recorded**: Lists the waivers that the model records and that the caller did not supply.

- *Parameters*: `SbomModel model`, `IReadOnlyList<AppliedWaiver> supplied`.
- *Returns*: `SbomRecordedWaiver` objects (rule, component name, reason, reviewer, expiry as recorded), ordered by rule
  code and then by component name. A record for which a supplied waiver of the same rule and component exists is left
  out, because the supplied waiver is the one that applies. A generation supplies every waiver that it records, so its
  list is empty.
- *Postconditions*: Nothing is evaluated: a record is not stale, not expired and changes no finding.

**Expired**, **Stale** and **ToFinding**: build the SBM7313 warning for an expired waiver (it names the rule, the
component, the expiry and the date of the SBOM, or says that the SBOM has no timestamp), the SBM7312 warning for a
waiver that matches nothing (it names the rule, the component, the reviewer and the reason, and says that the component
is not evaluated because it does not ship, see SBM7307, when that is the case), and the `SbomWaivedFinding` of a waived
component (the code, the severity that the rule has, the title of the code, the clause, the name of the component, and
the reason, the reviewer and the expiry of the waiver).

#### Error Handling

`ValidateOptions`, `ApplyOptions` and `Supplied` throw `SbomException` with SBM4009 (an invalid value, or a name or a
package URL that several components match), SBM4006 (a duplicate) and SBM4005 (a component that is not found); the
decoration reports the same codes with its own locations. `Split`, `Expired`, `Stale` and `ToFinding` throw for no
valid model. Reading is tolerant (see *SbomModel Design*): a recorded waiver that is not valid, for example an
unparsable `until`, is not a waiver and is not listed, so an edited SBOM cannot fail a check. Null arguments of the
internal methods throw `ArgumentNullException`.

#### Dependencies

- **NtiaProfile**, **CisaProfile** and **BsiProfile** — their rule lists build the table of the waivable rules.
- **RuleEngine** — the profile names (`ntia-2021`, `cisa-2025`, `bsi-tr-03183-2`) and `ConformanceRule`. `RuleEngine`
  also calls `WaiverEngine`, so the two units depend on each other (see *Callers*).
- **DecorationEngine** — the constant `IdProperty`, the name of the property that carries the local id of a component
  that a decoration added, which option waivers and the decoration waivers of a check may use, and the type
  `DecorationData`. `DecorationEngine` also calls `WaiverEngine`, so this
  dependency is mutual too. Both cycles are inside the one assembly, use constants and static methods only, and are
  accepted (decision D82).
- **SbomModel** — `SbomModel`, `Component`, `WaiverProperties` and `WaiverRecord`; **PackageUrl** — `Parse`,
  `TryParse`, `Key` and `SameIdentity`.
- **SbomDiagnostic** — `DiagnosticCatalog` for the codes, the severity and the title, and the exception.
- **Api types** — `SbomWaiver` (the option type), `SbomWaivedFinding` and `SbomRecordedWaiver`.

#### Callers

- **RuleEngine** — `EvaluateDetailed` receives the applied waivers, passes them through `Split` for every
  component-level rule in both passes, creates the SBM7312, SBM7313 and waived findings for them, lists the records with
  `Recorded`, and uses `AsOf`, `RuleOf`, `Expired`, `Stale` and `ToFinding`.
- **DecorationEngine** — `Apply` calls `Conflicts` in its checks and `Attach` when it records the `waivers` of a
  decoration, and resolves a waiver reference with `FindByPurl` and `AmbiguousPurl`.
- **DecorationFileReader** — validates the `rule` of a waiver with `CheckRule`.
- **SbomGenerator** — calls `ValidateOptions` at the start of the run and `ApplyOptions` after the decorations, and
  evaluates the waivers of both.
- **SbomDocument** — `CheckDetailed` calls `ValidateOptions` and `Supplied` for the waivers of its options.
