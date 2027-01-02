## Model

### Verification Approach

The `Model` subsystem is verified by integration tests defined in `ModelSubsystemTests.cs`. Each test exercises the
units of the subsystem together through their internal interfaces: models are built with the shared test corpus
`CorpusModels` (the minimal and the full package models of the core test project), put in canonical form with
`ModelOrdering.Canonicalize`, checked with `SbomModel.Validate`, and identified with `SbomIdentity.ForGenerated`.
License values are parsed with `LicenseValue` against the embedded SPDX License List, and purls are canonicalized by
`PackageUrl`. No mocking is applied: the subsystem has no external dependencies beyond the .NET BCL, and one test
checks by reflection that it references no third-party library.

### Test Environment

The tests run in the standard test environment of the core test project. `ModelSubsystemTests` belongs to the xUnit
collection `Culture`, which is defined with parallelization disabled, because
`ModelSubsystem_Order_TurkishCulture_SameOutput` changes `CultureInfo.CurrentCulture` of the test thread for the
duration of the test and restores it afterwards; running the class outside parallel execution keeps the culture change
from affecting other tests.

### Acceptance Criteria

- All integration tests pass with zero failures.
- Dependencies of every scope and *contains* edges to components and files are held through canonicalization, and
  the canonical model is valid.
- The completeness states complete (including known-empty), incomplete and unknown are held distinctly.
- Every BSI TR-03183-2 attribute of the model is held through canonicalization.
- Canonicalization gives the same order and the same identity for shuffled input and under the Turkish culture.
- Invalid license expressions are rejected, and NOASSERTION and NONE are held distinctly.
- NuGet case variants collapse into one component, and `github` purls are lowercased.
- Removing a loaded element drops its extension bag, and the same-family writer restores only the bags of the elements
  that remain.
- The text of a listed license is held for the component that has it and for no other component with the same
  identifier, and the revision digest tells apart a document that gives the same text to another component (decision
  D84).
- The revision digest changes when an extension member changes, and does not change when only the identity changes.
- The types of the subsystem reference only the core library and the .NET framework, never a third-party library.
- The properties that record a conformance waiver are carried by the model like any other property (decision D82; the
  scenarios are those of *SbomModel Verification*).

### Test Scenarios

**ModelSubsystem_DependsOn_EachScope_HeldThroughCanonicalization**: The full package model is canonicalized and
validated; `Validate` reports no problem, the only described key is `pkg:nuget/demaconsulting.sample@1.2.3`,
*depends-on* relationships of the runtime, development and build scopes are present, and *contains* relationships
target both a component and a file. This scenario is tested by
`ModelSubsystem_DependsOn_EachScope_HeldThroughCanonicalization`.

**ModelSubsystem_LicenseText_SetForOneComponent_HeldThroughCanonicalizationAndDigest**: Two packages with the license
`MIT` are added to the full package model and one of them is given a text. After canonicalization that component reads
the text and the other reads none; a second, identical model has the same revision digest; a model that gives the same
text to the other component has another digest, and so has a model that holds the same text in the old shape under the
bare identifier. This scenario is tested by
`ModelSubsystem_LicenseText_SetForOneComponent_HeldThroughCanonicalizationAndDigest` (decision D84).

**ModelSubsystem_Completeness_KnownEmptyAndUnknown_HeldDistinctly**: The full package model is canonicalized;
`YamlDotNet` has a complete dependency set and no *depends-on* relationship (known-empty), `xunit.v3` has an unknown
dependency set, and `Bundled.Tool` has an incomplete dependency set and a complete content set. This scenario is tested
by `ModelSubsystem_Completeness_KnownEmptyAndUnknown_HeldDistinctly`.

**ModelSubsystem_BsiAttributes_AllSet_HeldThroughCanonicalization**: The full package model is canonicalized; the SBOM
creator keeps its URL and email, the subject keeps its manufacturer URL, file name, classification (not executable,
archive, structured), source repository and the first-party concluded license provenance, `YamlDotNet` keeps its
distribution URL and SHA-512 distribution hash, and every file has three hashes. This scenario is tested by
`ModelSubsystem_BsiAttributes_AllSet_HeldThroughCanonicalization`.

**ModelSubsystem_Order_ShuffledInput_SameOutput**: Two full package models are built; the second has its
relationships reversed and an extra tool inserted first, the first has the same tool appended; after canonicalization
both have the same relationships, the same tool order and the same generated identity. This scenario is tested by
`ModelSubsystem_Order_ShuffledInput_SameOutput`.

**ModelSubsystem_Order_TurkishCulture_SameOutput**: The full package model with two extra packages named with the
letters `I`, `İ`, `ı` and `i` is built and canonicalized once under the invariant culture and once under the `tr-TR`
culture; both have the same component keys, the same relationships and the same generated identity. This scenario is
tested by `ModelSubsystem_Order_TurkishCulture_SameOutput`.

**ModelSubsystem_License_InvalidExpression_Rejected**: `MIT AND Unknown-License-1.0` and `MIT AND (Apache-2.0` are
parsed as license values; both are rejected, and the unknown identifier gives an error message. This scenario is
tested by `ModelSubsystem_License_InvalidExpression_Rejected`.

**ModelSubsystem_License_NoAssertionAndNone_Distinct**: The minimal model gets a second package with the declared
license NONE and is canonicalized; the subject keeps NOASSERTION and the second package keeps NONE. This scenario is
tested by `ModelSubsystem_License_NoAssertionAndNone_Distinct`.

**ModelSubsystem_Canonicalize_NuGetIdCaseVariants_OneComponent**: The minimal model gets two components with the
foreign keys `ref-a` and `ref-b` and the purls of `Example.Json` and `example.json`; after canonicalization exactly one
`Example.Json` component remains. This scenario is tested by
`ModelSubsystem_Canonicalize_NuGetIdCaseVariants_OneComponent`.

**ModelSubsystem_Purl_GithubMixedCase_Lowercased**: A component with the purl `pkg:github/Example/Project@v2.0` is
canonicalized; its purl becomes `pkg:github/example/project@v2.0`. This scenario is tested by
`ModelSubsystem_Purl_GithubMixedCase_Lowercased`.

**ModelSubsystem_Types_AllSignatures_ReferenceNoThirdPartyTypes**: The types of the `DemaConsulting.SbomMark.Model`
namespace are inspected by reflection, collecting the assemblies of every field, property, method parameter and return
type and of their generic arguments; the namespace has types, no assembly name starts with `CycloneDX`, and every
assembly is the core library or a .NET framework assembly (`mscorlib`, `netstandard`, `System` or `System.*`). This
scenario is tested by `ModelSubsystem_Types_AllSignatures_ReferenceNoThirdPartyTypes`.

**ModelSubsystem_ExtensionBag_RemovedElement_BagDropped**: A CycloneDX document with two components that each carry a
pedigree is loaded and one component is removed; saved as CycloneDX, the output holds the pedigree of the remaining
component and not that of the removed one. This scenario is tested by
`ModelSubsystem_ExtensionBag_RemovedElement_BagDropped`.

**ModelSubsystem_RevisionDigest_ExtensionChange_DigestChanges**: The full package model is made a loaded model whose
component carries a bag; changing only the extension payload changes the revision digest, changing only the source
identity and format does not, and changing an interpreted field does. This scenario is tested by
`ModelSubsystem_RevisionDigest_ExtensionChange_DigestChanges`.

**ModelSubsystem_LicenseExpression_NestedBeyondLimit_Invalid**: `Apache-2.0` in 64 levels of parentheses parses as
`Apache-2.0`; one level more is an invalid expression whose message says that it is nested deeper than 64 levels. This
scenario is tested by `ModelSubsystem_LicenseExpression_NestedBeyondLimit_Invalid`.

**ModelSubsystem_LicenseExpression_ManyTerms_RenderedInOrder**: `MIT AND (...)` with 25,000 license references joined by
OR is parsed; its canonical text is its input, and its 25,000 references are listed in order, the last one last. This
scenario is tested by `ModelSubsystem_LicenseExpression_ManyTerms_RenderedInOrder`.
