### CisaProfile

![Conformance Structure](ConformanceView.svg)

#### Purpose

`CisaProfile` holds the rules of the CISA 2025 draft profile (`cisa-2025`), SBM7101 to SBM7104: the four elements that
the draft "Minimum Elements for a Software Bill of Materials" adds to the NTIA 2021 minimum elements. Its single
responsibility is to define them over the neutral model. The profile name changes if the final version differs from the
draft.

#### Data Model

`Rules` is the list of four `ConformanceRule` objects, in code order. Each rule cites its clause as
`CISA 2025 draft, Minimum Elements: {element}`:

- SBM7101 component hash: the component has no hash and its distribution reference has none; the subject of a generated
  document or of an SBOM that a package embeds is exempt (decision D48).
- SBM7102 license: the component has neither a declared nor a concluded license expression (`NOASSERTION` and `NONE`
  are not a license).
- SBM7103 tool name: the creation information names no tool with a name.
- SBM7104 generation context: the creation information has neither a lifecycle phase nor a context text.

The profile holds only the four additions; a caller that wants the whole draft names `ntia-2021` as well. The component
rules (SBM7101 and SBM7102) examine the components that ship only: the rule engine skips a component that does not ship
unless the caller includes excluded components (decision D54).

#### Key Methods

The unit has no methods: `Rules` is read by `RuleEngine`.

#### Error Handling

The rules do not throw for any valid model.

#### Dependencies

- **RuleEngine** — `ConformanceRule` and `RuleText`.
- **Model** — `SbomModel`, `Component`, `ContentHashes` and `LicenseValue`.

#### Callers

- **RuleEngine** — evaluates the rules for the profile `cisa-2025`.
