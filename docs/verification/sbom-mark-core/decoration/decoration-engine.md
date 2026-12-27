### DecorationEngine

#### Verification Approach

`DecorationEngine` is verified with unit tests defined in `DecorationEngineTests.cs`. Each test builds a small generated
model with the corpus builders (a subject with two files and, where needed, NuGet packages and dependencies), reads
decoration text with the real `DecorationFileReader`, applies it with `DecorationEngine.Apply`, and checks the model:
components, relationships, licenses, provenance, completeness and the revision digest. The glob matcher is verified
with a theory. No mocking or test doubles are required.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A decorated component holds its values, is contained by the subject, contains the files that match its globs, and the
  files no longer hang under the subject; the model stays valid.
- A component without a purl is keyed `component:name@version`, and a local license text is stored.
- Overrides match by purl and by name glob with an exact version, set or clear the supplier, and set licenses
  (concluded with the provenance decoration) and completeness; a scope override reclassifies dependency edges.
- Relationships are added once, with their comment; a derived-from relationship is an edge without a scope.
- Applying a decoration twice gives the same revision digest as once, with no warnings the second time.
- An unmatched override gives SBM4007 and an unmatched glob SBM4008; collisions, unresolvable references and missing
  license texts give SBM4006, SBM4005 and SBM4009 and leave the model's digest unchanged.
- The glob matcher is case-sensitive and `*`, `?` and `**` follow the documented semantics.
- A component with `hashes.sha512-file` gets the SHA-256 and SHA-512 of the file, equal to an independent computation;
  a missing file or a folder is SBM4011 and the model's digest is unchanged.

#### Test Scenarios

**DecorationEngine_Apply_Component_AddedWithFilesAndCompleteness**: A component with every kind of value is added with
the glob `win-x64/*.exe`; the component holds the values, the subject contains it, it contains the binary, the binary is
no longer contained by the subject, the readme is, and the model validates. This scenario is tested by
`DecorationEngine_Apply_Component_AddedWithFilesAndCompleteness`.

**DecorationEngine_Apply_ComponentWithoutPurl_KeyAndLicenseText**: A component with a local license and its text is
added; its key is `component:A@1` and the extracted license holds the text. This scenario is tested by
`DecorationEngine_Apply_ComponentWithoutPurl_KeyAndLicenseText`.

**DecorationEngine_Apply_Overrides_SupplierLicenseCompleteness**: Three overrides, by name glob and version, by purl,
and by a version that does not exist, are applied; the matched components change and the last gives one SBM4007. This
scenario is tested by `DecorationEngine_Apply_Overrides_SupplierLicenseCompleteness`.

**DecorationEngine_Apply_ScopeOverride_ReclassifiesDependency**: An override promotes a build dependency to runtime and
another gives a package that nothing depends on a development edge from the subject. This scenario is tested by
`DecorationEngine_Apply_ScopeOverride_ReclassifiesDependency`.

**DecorationEngine_Apply_Relationships_ByIdAndPurl**: Relationships from the subject to a decoration component (twice)
and from the component to a package by purl give one edge each, with the comment and the default scope. This scenario
is tested by `DecorationEngine_Apply_Relationships_ByIdAndPurl`.

**DecorationEngine_Apply_DerivedFrom_EdgeWithCommentAndNoScope**: A decoration with two data components, a contains
relationship with a comment, and a derived-from relationship that is written twice (once with a comment) gives one
derived-from edge without a scope that kept the comment, the contains edge with its comment, and the data kinds. This
scenario is tested by `DecorationEngine_Apply_DerivedFrom_EdgeWithCommentAndNoScope` (decision D60).

**DecorationEngine_Apply_Twice_SameModel**: A decoration with every operation is applied once to one model and twice
to another; the revision digests are equal and the second application returns no warning. This scenario is tested by
`DecorationEngine_Apply_Twice_SameModel`.

**DecorationEngine_Apply_NoMatch_WarnsSbm4007AndSbm4008**: A glob in the wrong case, another glob that matches nothing
and an override for an absent package give SBM4007 (information) and SBM4008 (warning), and the message names the
pattern. This
scenario is tested by `DecorationEngine_Apply_NoMatch_WarnsSbm4007AndSbm4008`.

**DecorationEngine_Apply_Errors_LeaveModelUnchanged**: A collision (case variant of an existing NuGet purl), a purl
reference that matches nothing together with a valid component, an override license without text, and a subject
reference in a model without a subject are rejected with SBM4006, SBM4005, SBM4009 and SBM4005, and the digest of the
model is unchanged. This scenario is tested by `DecorationEngine_Apply_Errors_LeaveModelUnchanged`.

**DecorationEngine_Apply_SameIdentityTwice_Sbm4006**: Two components with one purl are rejected with SBM4006. This
scenario is tested by `DecorationEngine_Apply_SameIdentityTwice_Sbm4006`.

**DecorationGlob_IsMatch_Semantics**: Twelve patterns and texts check `**`, `*`, `?`, the folder boundary, the leading
`**/`, letter case and regular-expression characters. This scenario is tested by `DecorationGlob_IsMatch_Semantics`.

**DecorationMultiAndLinkage_SeveralDecorations_AppliedInOrder**: A decoration in `Decoration` and two in `Decorations`
are applied in that order; the second file adds a compiler whose version is a variable, the third overrides its supplier
and adds a flasher, and nothing reports an error. This scenario is tested by the test of the same name.

**DecorationMultiAndLinkage_DuplicateIdAcrossFiles_ThrowsSbm4006**: A component id that a shared file and a product file
both declare fails the generation with one SBM4006 that names both files. This scenario is tested by the test of the
same name.

**DecorationMultiAndLinkage_LinkageOverride_DeclaredReplacesAndNoneRemoves** and
**DecorationMultiAndLinkage_AddedComponentLinkage_RecordedAndValidated**: An override sets `dynamic` on a package that
was inferred static (the basis becomes `declared`, SPDX writes `DYNAMIC_LINK`), `none` removes the inferred linkage and
its basis, a component that the decoration adds can state its linkage, and a value that is not allowed is SBM4009. These
scenarios are tested by the tests of the same names.

**SpdxLinkType_LoadDecorateSave_DecorationLinkageWinsOverLoadedLinkType**: A loaded SPDX document is decorated and
written again; the linkage that the decoration leaves decides the link type of the edge, so `none` removes a loaded
`STATIC_LINK` and `static` replaces a loaded `DYNAMIC_LINK` (decision D46). This scenario is tested by the test of the
same name (in `SpdxLinkTypeTests`).

**DecorationEngine_Apply_OverrideFiles_MovesFilesToMatchedComponent** and
**DecorationEngine_Apply_OverrideFilesFromOtherComponent_FileHasOneContainer**: An override with `files` moves the
matching payload files from the subject, or from another component, to the component that it matches, so a file has one
container, and a glob that matches nothing is SBM4008. These scenarios are tested by the tests of the same names
(decision D48).

**DecorationEngine_Apply_AttributedPaths_OnlyFilesThatMoved**: The engine reports the paths of the files that a
component or an override moved, and none for an override that matches no component (SBM4007). This scenario is tested by
the test of the same name.

**DecorationEngine_Apply_ConcludedLicenseOverride_ReplacesReviewedConclusionAndRemovesReason**: A package with a
reviewed conclusion (`MIT`, the provenance review, a `sbommark:licenseReason` property and a
`sbommark:licenseReviewedDeclared` property) gets an override that states `concluded-license: Apache-2.0`; the concluded
license is `Apache-2.0` with the provenance of a decoration and the reason and reviewed declared properties are gone, so
that nothing explains a conclusion that was replaced. This scenario is tested by the test of the same name (decisions
D54 and D55).

**DecorationEngine_Apply_OtherOverride_KeepsReviewedConclusion**: The same package gets an override that states only
`dependencies-complete: true`; the reviewed conclusion, its provenance and its reason are unchanged. This scenario is
tested by the test of the same name (decision D54).

**DecorationEngine_Apply_OverrideSourceAndDescription_ReplaceDetectedValues**: Two packages have a detected source
repository and description. An override that states both for the first and only the `source` for the second replaces the
values of the first, replaces only the source of the second and keeps its description, gives no warning, and applying
the decoration a second time leaves both packages as they were. This scenario is tested by the test of the same name
(decision D65).

**DecorationGlob_IsMatch_ManyWildcardsLongPath_ReturnsWithoutTimeout**: The patterns `*a*a*a*a*a*a*a*a*a*a*a*a*a*a*b`
and `**a**a**a**a**a**a**a**a**a**a**b`, which a backtracking engine explores exponentially, are matched against a path
of 200 letters `a`; neither matches and neither times out. This scenario is tested by
`DecorationGlob_IsMatch_ManyWildcardsLongPath_ReturnsWithoutTimeout`.

**DecorationEngine_Apply_Sha512File_ComputesSha256AndSha512**: A 300,000-byte file outside the package is named by
`hashes.sha512-file` of one component (with a variable in the path), and a second component carries the SHA-256 and the
SHA-512 of the same bytes as literals. The first component has the SHA-256 and the SHA-512 that the .NET hash functions
give for the bytes, equal to the literal ones, and no SHA-1; the file stays, no file entry is added to the model, and
the model is valid. This scenario is tested by the test of the same name (decision D76).

**DecorationEngine_Apply_MissingFileOrFolder_Sbm4011_ModelUnchanged**: One decoration adds a valid component and two
components whose hash file does not exist and is a folder. The result is two SBM4011 errors that name the component id
and the path, the valid component is not added, and the revision digest of the model is unchanged. This scenario is
tested by the test of the same name (decision D76).
