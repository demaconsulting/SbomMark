### EmbeddedSbomMerger

#### Verification Approach

`EmbeddedSbomMerger` is verified with unit tests in `Generation/EmbeddedSbomMergerTests.cs`. Each test builds a real
`SbomModel` for the run (a subject and the dependency) and a real referenced `SbomModel` (a root and the components and
edges that the test needs, with document-scoped keys), calls `Merge`, and inspects the model, the edges that the
test's delegate collected and the `DiagnosticList`. Nothing is mocked. Each rule is proved alone, which the whole
generations of *EmbeddedSbomDetector Verification* cannot do for the combinations.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Rule a: the declared license is copied (a LicenseRef with its text), the concluded license is never copied and a
  created component has none; an existing concluded license is untouched.
- Rule b: components that only build or development edges reach are left out and counted, with everything that only they
  reach, while a component that a runtime edge also reaches stays; for the Microsoft kind a NuGet package that the root
  depends on and the nuspec does not declare is build-only, a package that is not a NuGet package and the package listed
  as itself are not, and the rule does not apply to SbomMark's kinds or without a nuspec.
- Rule c: the model wins on every field, gaps are filled, a different concrete value is SBM3027 and an entry of
  `sbommark:conflict`, an earlier SBOM wins against a later one, and the concluded license, the properties and the
  completeness statements of the model are kept.
- Components are unified by canonical package URL or by name and version, and no key of the source document is used.
- Completeness of a bundled project of the build (decision D67): decided by the same function as the statements of an
  embedded SBOM, with the files of the project in the list of its contents, with the evidence source recorded only for a
  statement that was applied.
- Every contributed component records the detector and the source, sorted and without duplicates; the source entry has
  the four fields (source, format token, path, stable identity), holds no time and escapes the separators (decision
  D63).
- Completeness (decision D63): a complete or incomplete statement of the SBOM about its root replaces an unknown of the
  model for the dependencies and the contents separately; a complete statement only when the merged graph adds no
  dependency (or contained component) that the SBOM does not list; an unknown statement carries nothing; a statement of
  the model, of either kind, is kept; nothing is carried when the root is not exactly the package or for an input SBOM.
- Supplier (decision D63): a supplier taken from the SBOM gets the source `EmbeddedSbom`, an inferred one of the SBOM
  stays inferred, an inferred supplier of the model is replaced by a stated one, and the supplier of the caller or of a
  decoration is kept.
- Delivery (decision D69): a component that only the SBOM lists is kept with `sbommark:delivery=upstream-asserted`,
  whatever its ecosystem, and counted; a component that the nuspec declares (in any letter case) or that the model
  already has carries no label; a package that the nuspec lists without a compile, runtime or native asset and a
  component with the scope `excluded` are left out as build-only, while the components that no edge reaches are counted
  apart; for a kind of SBOM other than the one of Microsoft.Sbom.Targets an undeclared package is kept; an input SBOM is
  not classified; the label is dropped from a component that another detector also produced.
- Supplier from the authors (decision D69): the authors of a component without a supplier give an inferred supplier
  (normalized like the authors of a nuspec, an email-only author ignored), a gap of the model is filled, no supplier is
  invented, a stated supplier is never replaced by authors and an inferred one gives way to a later stated one, and an
  input SBOM infers nothing.
- An SBOM that lists the subject gets no edge from or to it, and nothing that only the subject reaches is merged.
- Files are not merged, cycles end, self edges are not added, a nameless component is skipped with SBM3025, and the
  order of the SBOM does not change the result.

#### Test Scenarios

**EmbeddedSbomMerger_Merge_RuntimeComponent_AddedBeneathDependencyWithTheDataOfTheSbom**: A component that nothing else
describes gets the supplier (with the source that the SBOM states, here inferred), declared license, description, hash,
completeness claim and BSI class of the SBOM, the canonical key, and a runtime edge from the dependency. This scenario
is tested by the test of the same name.

**EmbeddedSbomMerger_Merge_ConcludedLicense_NeverCopied** and
**EmbeddedSbomMerger_Merge_LicenseRef_TextCopiedOrRefusedWhenDifferent**: Rule a. These scenarios are tested by the
tests of the same names.

**EmbeddedSbomMerger_Merge_PublishedSettings_RootConclusionCarried**: With the settings of a package that the same
release publishes, the dependency takes the concluded license (`MIT AND LicenseRef-Terms`) and the provenance of the
root of the SBOM, the text of the reference and the property `sbommark:concludedSource=embedded-sbom`, while a child of
the SBOM is never concluded; the standard settings copy nothing, a reference without a text carries nothing and reports
nothing, and a conclusion that the model already has is kept. This scenario is tested by the test of the same name
(decision D68, 0.1.6).

**ProjectLicense_SamePackageSibling_ListedInPublishedProjects_EmbeddedRootConclusionCarried** and
**ProjectLicense_SamePackageSibling_RootConclusionWithoutTextOrAlreadyConcluded_NotCarried**: A package restored from a
feed whose embedded SBOM concludes `MIT AND Apache-2.0` for its root carries it when the caller lists the package in
the published projects, never when it is not listed (decision D23), a decoration of the consumer replaces it and removes
the property, a reference without a text is not carried, and a conclusion copied from the declared license is kept.
These scenarios are tested by the tests of the same names.

**EmbeddedSbomMerger_Merge_BuildAndDevelopmentEdges_LeaveComponentsOutAndCountThem**,
**EmbeddedSbomMerger_Merge_MicrosoftKind_UndeclaredNuGetPackagesAreBuildOnly** and
**EmbeddedSbomMerger_Merge_MicrosoftKind_WithoutNuspec_KeepsEverythingRuntime**: Rule b for the marks of the formats and
for the document of Microsoft.Sbom.Targets. These scenarios are tested by the tests of the same names.

**EmbeddedSbomMerger_Merge_KnownComponent_KeepsDataFillsGapsAndRecordsConflicts** and
**EmbeddedSbomMerger_Merge_SecondSbom_DoesNotOverrideTheFirst**: Rule c, for the restore graph and for two SBOMs. These
scenarios are tested by the tests of the same names.

**EmbeddedSbomMerger_Merge_ExcludedScopeComponent_LeftOutAsBuildOnly**,
**EmbeddedSbomMerger_Merge_NuspecDependencyWithoutRuntimeAssets_LeftOutAsBuildOnly**,
**EmbeddedSbomMerger_Merge_NonMicrosoftKindUndeclaredPackage_KeptNotDropped** and
**EmbeddedSbomMerger_Merge_ComponentsNoEdgeReaches_CountedAsUnreachedNotBuildOnly**: Rule b of decision D69: a component
with a build scope is left out and counted as build-only; a nuspec dependency with no run-time asset (and what only it
reaches) is left out for a CycloneDX SBOM; an undeclared package of a kind other than Microsoft's is kept; entries that
no edge reaches are counted as unreached, not as build-only. These scenarios are tested by the tests of the same names.

**EmbeddedSbomMerger_Merge_ComponentOnlyTheSbomLists_KeptAndLabeledUpstreamAsserted**,
**EmbeddedSbomMerger_Merge_ComponentTheNuspecDeclares_KeptWithoutLabel**,
**EmbeddedSbomMerger_Merge_ComponentTheRestoreGraphKnows_KeptWithoutLabel**,
**EmbeddedSbomMerger_Merge_InputSbom_NoClassificationAndNoInference** and
**EmbeddedSbomMerger_ApplyCarried_LabeledComponentAlsoFromAnotherDetector_LabelDropped**: The delivery classification. A
NuGet package, an npm package and a component without a package URL that only the SBOM lists are kept with the label
and counted; a declared component, and one that the model knows (whose earlier label is removed when the nuspec declares
it), carries none; an input SBOM gets no label and no supplier; the final graph drops the label from a component that
another detector also produced. These scenarios are tested by the tests of the same names.

**EmbeddedSbomMerger_Merge_AuthorsWithoutSupplier_SupplierInferredAndTagged**,
**EmbeddedSbomMerger_Merge_CommaListOfAuthors_NormalizedLikeTheNuspec**,
**EmbeddedSbomMerger_Merge_NoAuthors_NoSupplierInvented**,
**EmbeddedSbomMerger_Merge_StatedSupplier_NotReplacedByAuthorsAndInferredOneReplacedByLaterStatedOne** and
**EmbeddedSbomMerger_Merge_ExistingComponentWithoutSupplier_GapFilledFromAuthors**: The supplier from the authors: one
author, two authors, a comma list with an empty name, an author that is only an email address, and the old author text;
no author gives no supplier; a stated supplier wins and an inferred one gives way to a later stated one; a component of
the model without a supplier gets one while a supplier of the model is kept. These scenarios are tested by the tests of
the same names.

**EmbeddedSbomMerger_Merge_DifferentSupplier_IsNoConflictAndGapIsFilled**: A supplier that differs from the one of the
model is neither reported nor recorded (decision D40), and a missing supplier is filled. This scenario is tested by the
test of the same name.

**EmbeddedSbomMerger_Merge_Identity_UnifiesByCanonicalPurlAndNameVersion** and
**EmbeddedSbomMerger_IdentityOf_Components_FollowTheRule**: Two spellings of a package URL, a component without a
package URL and an invalid one. These scenarios are tested by the tests of the same names.

**EmbeddedSbomMerger_Merge_Provenance_DetectorAndSourceOnEveryContributedComponent**: The dependency, a known component
and a new one record `embedded-sbom` (with `project-assets` where present) and the source entry with the format token,
the path and the identity of the document. This scenario is tested by the test of the same name.

**EmbeddedSbomMerger_SourceEntry_FieldsAreStableAndEscaped**: A file name with a space, a path with a space and a
semicolon and an identity with a percent sign give an entry of four fields on single spaces with the separators escaped,
and the entry is the same for a document with another creation time. This scenario is tested by the test of the same
name.

**EmbeddedSbomMerger_SourceEntry_Utf8PercentEncodingRoundTripsNonAsciiAndAstral**: A path with a no-break space, an em
space, a next-line control, a tab, a semicolon, a percent sign, an accented letter and an emoji (a surrogate pair) is
written with exactly `%XX` for each UTF-8 byte of the characters that need it (`%C2%A0`, `%E2%80%83`, `%C2%85`), the
accented letter and the emoji stay as they are, and `ParseSourceEntry` gives the four fields back; a `%` that starts no
valid escape stays. This scenario is tested by the test of the same name.

**EmbeddedSbomMerger_Merge_CompleteStatements_CarriedOntoTheDependency**: The SBOM states complete dependencies and
contents for its root; the model lists the same dependency and a file that the build attributed by its bytes; both
statements are carried once the carried statements are decided. This scenario is tested by the test of the same name.

**EmbeddedSbomMerger_Merge_IncompleteOrUnknownStatement_CarriesOnlyWhatIsStated**: An incomplete statement is carried
although the model lists a dependency that the SBOM does not, an unknown statement carries nothing. This scenario is
tested by the test of the same name, for both values.

**EmbeddedSbomMerger_Merge_StatementOfTheModel_Wins**: The model's complete stays against an incomplete statement, the
model's incomplete against a complete one. This scenario is tested by the test of the same name, for both pairs.

**EmbeddedSbomMerger_Merge_GraphAddsToTheList_StatementIsNotCarried**: A complete dependency list is not carried when
the model lists a dependency that the SBOM does not (the contents, which agree, are carried), and a complete contents
list is not carried when the dependency contains a component that the SBOM does not list. This scenario is tested by the
test of the same name.

**EmbeddedSbomMerger_ApplyCarried_GraphGrowsAfterTheMerge_CompleteStatementIsDropped**: The statements are recorded by
the merge and decided afterwards: a dependency or a contained component that is added to the dependency after the merge
(by a plugin, a later detector or a decoration) takes the complete statement back for that relation only, and nothing is
left recorded. This scenario is tested by the test of the same name.

**EmbeddedSbomMerger_ApplyCarried_StatementMadeAfterTheMerge_Wins**: A completeness that the model gets after the merge
(complete or incomplete, as a decoration states it) is kept against the recorded statement, and an incomplete statement
of the SBOM is applied to a graph that grew. This scenario is tested by the test of the same name, for both values.

**EmbeddedSbomMerger_ApplyCarried_BuiltStatement_CountsFilesOfTheContents** and
**EmbeddedSbomMerger_ApplyCarried_BuiltStatement_DecoratorWinsAndGraphGrowthDropsIt**: The statement of the build about
a bundled project is decided by the same function: a file that the final graph adds to the project drops the contents
claim (a statement of an embedded SBOM ignores files), a statement that is applied records
`sbommark:completenessSource=build`, nothing is recorded when nothing was applied, a statement of the model wins in
either direction, and a dependency that the graph gained drops the statement about the dependencies only. These
scenarios are tested by the tests of the same names (decision D67).

**EmbeddedSbomMerger_Merge_RootNotExactlyThePackageOrInputSbom_NothingIsCarried**: A root that does not name the
package exactly, and the settings of an input SBOM, carry no statement. This scenario is tested by the test of the same
name.

**EmbeddedSbomMerger_Merge_StatedSupplier_ReplacesInferredAndIsAttributedToTheSbom**: An inferred supplier of the model
is replaced by the supplier that the SBOM states, with the source `EmbeddedSbom`; the supplier of the caller and of a
decoration are kept; a supplier that the SBOM infers stays inferred and replaces nothing; a created component takes the
supplier with the new source; the difference is no SBM3027. This scenario is tested by the test of the same name.

**EmbeddedSbomMerger_Merge_ListingOfTheSubject_NoEdgesAndNothingBehindIt**,
**EmbeddedSbomMerger_Merge_FilesCyclesAndSelfEdges_Guarded**,
**EmbeddedSbomMerger_Merge_ContainsAndNamelessComponents_KeptAndSkipped** and
**EmbeddedSbomMerger_Merge_OrderOfTheSbom_DoesNotChangeTheResult**: The guards and the determinism. These scenarios are
tested by the tests of the same names.
