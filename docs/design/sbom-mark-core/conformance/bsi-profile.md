### BsiProfile

![Conformance Structure](ConformanceView.svg)

#### Purpose

`BsiProfile` holds the rules of the BSI TR-03183-2 v2.1.0 profile (`bsi-tr-03183-2`), SBM7201 to SBM7216, the de facto
baseline for the EU Cyber Resilience Act (decision D22). Its single responsibility is to define, for each requirement
of the guideline, where the CycloneDX writer puts the data and what a missing or misplaced value means, so that the
rule engine can flag missing information instead of the generator inventing it.

#### Data Model

`Rules` is the list of sixteen `ConformanceRule` objects, in code order, and `RulesFor` selects those that apply to a
model. Each rule cites its clause of the guideline as `BSI TR-03183-2 v2.1.0, {section} ({field})`:

| Code | Clause | The rule fails when |
| --- | --- | --- |
| SBM7201 | 5.2.1 | the first creating organization (`metadata.manufacturer`) has no email address and no URL |
| SBM7202 | 5.2.1 | the document has no timestamp |
| SBM7203 | 5.2.2 | a component's manufacturer (the component creator) has no email address and no URL |
| SBM7204 | 5.2.2 | a component has no name or no version |
| SBM7205 | 5.2.2 | a component has no file name (`bsi:component:filename`) |
| SBM7206 | 5.2.2 | a component's dependency completeness, or a container's content completeness, is unknown |
| SBM7207 | 5.2.2 | a component has no concluded (distribution) license expression |
| SBM7208 | 5.2.2 | a component has no SHA-512 of its deployable form (hashes or distribution reference) |
| SBM7209 | 5.2.2 | a component lacks the executable, archive or structured property |
| SBM7210 | 4 | the document is SPDX, or CycloneDX before 1.6 |
| SBM7211 | 3.1 | the source document carried vulnerability data (a MUST NOT) |
| SBM7212 | 5.2.4 | no source repository is recorded, while the home page is on a source hosting site |
| SBM7213 | 5.2.4 | a component has a SHA-512 but its distribution reference has no URL |
| SBM7214 | 5.2.4 | a component has no declared (original) license expression |
| SBM7215 | 5.2.4 | a component has no package URL and no CPE, and is no compiled project (generated model) |
| SBM7216 | 5.2.3 | a loaded CycloneDX document has no serial number (the SBOM URI) |

`RulesFor` returns only the format rule (SBM7210) for a model whose source is SPDX, because BSI requires SPDX 3.0.1 or
later and an SPDX 2.x document can never conform. For a CycloneDX source before 1.6 the format rule reports the
version and the other rules are evaluated as for 1.6, which is what the writer produces.

The clause numbers and the requirement levels are verified against BSI TR-03183-2 v2.1.0 (official PDF). Every
requirement in the clauses that the rules cite is a MUST (or, for 3.1, a MUST NOT), and the guideline has no SHOULD
among the data fields, so all rules have the same warning severity (see *Severities* in *Conformance Design*). The
writer places the fields as the mapping in the guideline does: the license of a component is `concluded` for the
distribution license and `declared` for the original license, the SHA-512 is in the `distribution` reference, the source
URI is a `source-distribution` reference (the writer also keeps the `vcs` reference), and the file name and the three
classification values are `bsi:component:*` properties.

The interpretations, flagged for the owner's review, are listed in *Conformance Design*: unknown completeness is flagged
(SBM7206); the "if it exists" fields (5.2.3 and 5.2.4) are taken as existing as described there (SBM7212 to SBM7216);
files are not examined; the subject of a generated document, and the subject of an SBOM that was read from the package
that embeds it, is exempt from SBM7208 and SBM7213 (decision D48: the package cannot hold its own hash, and `extract`
writes the sidecars that carry it); a first-party project that this build compiled is exempt from SBM7213 in a generated
model only (decisions D51 and D67), so `check` of a written SBOM counts a bundled project that carries the hash of its
assembly for SBM7213 (a loaded document is not trusted for a property); and logical components are not told apart.

The component rules (SBM7203 to SBM7209 and SBM7212 to SBM7215) examine the components in the scope of delivery (5.1 and
8.1.11 of the guideline): the rule engine skips a component that does not ship (CycloneDX `scope: excluded`, SPDX
`BUILD_TOOL_OF` and the development relationship types) unless the caller includes excluded components, because 5.2.2
reads "each component included in an SBOM" and a strict audit may want every listed component examined (decision D54).

SBM7205, SBM7208 and SBM7209 do not examine assembled content: a component with no file name, no hash and no contained
file of its own that a *contains* or *derived-from* edge reaches from a component that has a file, or from such content
(`RuleText.IsAssembledContent`, decisions D59 and D60). Clause 3.2.1 says that information that is not available
because of the way a component is assembled has to be omitted even if it is a required data field, naming the hash and
the file name; an embedded resource, and the data it was adapted from, have no file. The creator (SBM7203), the
completeness (SBM7206), the licenses (SBM7207 and SBM7214) and the identifiers (SBM7215) are available for such
content and stay. A component that states a file name or a hash in its decoration claims a file of its own and is
evaluated by every rule, which is the strict path.

SBM7211 sums the counts of the unmapped categories `vulnerabilities` and `vulnerability compositions` of the model: the
reader of a CycloneDX document counts the vulnerability entries and the compositions about vulnerabilities there.

#### Key Methods

**RulesFor**: Selects the rules for a model.

- *Parameters*: `SbomModel model`.
- *Returns*: `[SBM7210 rule]` for an SPDX source; otherwise all sixteen rules.
- *Preconditions*: None.
- *Postconditions*: None.

#### Error Handling

The rules do not throw for any valid model. An unparsable CycloneDX version is not reported.

#### Dependencies

- **RuleEngine** — `ConformanceRule` and `RuleText`.
- **Model** — `SbomModel`, `Component`, `ContentHashes`, `DistributionRef`, `BsiClass`, `FormatId` and `Completeness`.
- **Generation** — `GenerationProperties` (the provenance `built-from-source` of a compiled project, for SBM7215).
- **.NET BCL** — `Version` and `Uri`.

#### Callers

- **RuleEngine** — evaluates the rules for the profile `bsi-tr-03183-2`.
