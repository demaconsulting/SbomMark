### NtiaProfile

![Conformance Structure](ConformanceView.svg)

#### Purpose

`NtiaProfile` holds the rules of the NTIA 2021 minimum elements profile (`ntia-2021`), SBM7001 to SBM7008. Its single
responsibility is to define what "a component has a supplier" and the other seven elements mean over the neutral
model, so that the rule engine can evaluate them.

#### Data Model

`Rules` is the list of eight `ConformanceRule` objects, in code order. Each rule cites its clause as
`NTIA 2021, Data Fields: {element}`:

- SBM7001 supplier name: the component has no supplier, or the supplier has no name.
- SBM7002 component name: the name is empty.
- SBM7003 version: the version is empty.
- SBM7004 other unique identifiers: the component has neither a package URL nor a CPE.
- SBM7005 dependency relationship: a component other than the subject that no relationship (depends-on or contains)
  from another element includes.
- SBM7006 author of SBOM data: the document names no creating organization and no creating person.
- SBM7007 timestamp: the document has no timestamp.
- SBM7008 known unknowns: the component has no depends-on relationship and no contains relationship to a component, and
  its dependency completeness is unknown, that is, it states neither that it has no dependencies (complete) nor that
  its list is incomplete. A contains relationship counts because CycloneDX lists the contents of a component in
  `dependsOn`, where SPDX has `CONTAINS`, so both formats of one SBOM give the same finding (GitHub issue #97). A
  contains relationship to a file does not count.

The component rules (SBM7001 to SBM7005 and SBM7008) examine the components that ship only: the rule engine skips a
component outside the scope of delivery (the delivered roots reach it, but by no runtime or contains path, as a build
tool and what only that tool depends on) for every profile, unless the caller includes excluded components, so the
profile holds no exemption of its own (decision D54 replaced the rule-specific exemption of decision D48 in SBM7001 and
SBM7008).

The model holds an absent completeness statement and an `unknown` one as the same state, so SBM7008 flags both. Files
carry the version and supplier of their container and are not examined.

#### Key Methods

The unit has no methods: `Rules` is read by `RuleEngine`.

#### Error Handling

The rules do not throw for any valid model.

#### Dependencies

- **RuleEngine** — `ConformanceRule` and `RuleText`.
- **Model** — `SbomModel`, `Component`, `Relationship` and `Completeness`.

#### Callers

- **RuleEngine** — evaluates the rules for the profile `ntia-2021`.
