### ModelOrdering

#### Verification Approach

`ModelOrdering` is verified with unit tests defined in `ModelOrderingTests.cs`. The tests build models with the
shared test corpus `CorpusModels` (the minimal and the full package models) and the real SbomModel and PackageUrl
units, change the order or the spelling of their content, call `Canonicalize` and inspect the result. No mocking or
test doubles are required.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Two models with the same content in different list orders get the same relationship and creator order, the first
  organization (the SBOM creator) stays first, and the relationships are in the order of `RelationshipComparer`,
  including relationships that differ only in their source type.
- NuGet components whose purls differ only in letter case are merged into the component with the ordinal-first key,
  and their references are redirected.
- Padded values are trimmed, blank values become null, and blank properties are removed.
- A second canonicalization changes nothing.

#### Test Scenarios

**ModelOrdering_Canonicalize_ShuffledInput_SameOrder**: Two full package models are built; the second has its
relationships reversed, the first gets the further organizations `Zulu Org` then `Another Org` and the second the same
two in the opposite order; after canonicalization both have the same relationships and the organization order
`DEMA Consulting` (the SBOM creator, kept first), `Another Org`, `Zulu Org`, and the relationships are sorted by
`RelationshipComparer`. This scenario is tested by `ModelOrdering_Canonicalize_ShuffledInput_SameOrder`.

**ModelOrdering_Canonicalize_SourceTypeOnlyDifference_SameOrder**: Two models hold the same two relationships, which
differ only in their source type, in opposite order; after canonicalization both have the same relationship order,
because `SourceType` is the last key of `RelationshipComparer`. This scenario is tested by
`ModelOrdering_Canonicalize_SourceTypeOnlyDifference_SameOrder`.

**ModelOrdering_Canonicalize_NuGetCaseVariants_Merged**: A model holds `YamlDotNet` and `yamldotnet` with the keys
`upper` and `lower`, each a dependency of the subject; after canonicalization only `lower` (the ordinal-first key)
remains, and exactly one relationship targets it. This scenario is tested by
`ModelOrdering_Canonicalize_NuGetCaseVariants_Merged`.

**ModelOrdering_Canonicalize_WhitespaceStrings_TrimmedToNull**: The subject has a padded description, a blank
copyright, a supplier with a padded name and a blank email, and a blank property; after canonicalization the
description and the supplier name are trimmed, the copyright and the email are null, and the properties are empty.
This scenario is tested by `ModelOrdering_Canonicalize_WhitespaceStrings_TrimmedToNull`.

**ModelOrdering_Canonicalize_TwiceInARow_Idempotent**: A canonical full package model is canonicalized again; the
relationships are unchanged. This scenario is tested by `ModelOrdering_Canonicalize_TwiceInARow_Idempotent`.
