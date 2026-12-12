### NtiaProfile

![Conformance Structure](ConformanceView.svg)

#### Purpose

`NtiaProfile` holds the rules of the NTIA 2021 minimum elements profile (`ntia-2021`), SBM7001 to SBM7008. Its single
responsibility is to define what "a component has a supplier" and the other seven elements mean over the neutral
model, so that the rule engine can evaluate them.

#### Data Model

`Rules` is the list of eight `ConformanceRule` objects, in code order. Each rule cites its clause as
`NTIA 2021, Data Fields: {element}`:

- SBM7001 supplier name: the component has no supplier, or the supplier has no name; a build-only component (every
  relationship that reaches it has the scope build or development, and nothing contains it) is exempt (decision D48).
- SBM7002 component name: the name is empty.
- SBM7003 version: the version is empty.
- SBM7004 other unique identifiers: the component has neither a package URL nor a CPE.
- SBM7005 dependency relationship: a component other than the subject that no relationship (depends-on or contains)
  from another element includes.
- SBM7006 author of SBOM data: the document names no creating organization and no creating person.
- SBM7007 timestamp: the document has no timestamp.
- SBM7008 known unknowns: the component has no depends-on relationship and its dependency completeness is unknown,
  that is, it states neither that it has no dependencies (complete) nor that its list is incomplete; a build-only
  component is exempt as for SBM7001.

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
