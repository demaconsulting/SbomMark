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
- Overrides match by the full package URL of `match.purl` (one component) and by name glob with an exact version, set or
  clear the supplier, and set licenses (concluded with the provenance decoration) and completeness; a scope override
  reclassifies dependency edges.
- Relationships are added once, with their comment; a derived-from relationship is an edge without a scope.
- A `purl:` reference of a relationship end and the `match.purl` of an override name the component with exactly that
  full package URL, with its qualifiers and subpath, and never the first component of the same name and version; a
  reference without qualifiers and subpath names the one component with that identity; one that several components
  match is SBM4009 that names the candidates and leaves the model unchanged; one that no component has is SBM4005 (a
  relationship end) or SBM4007 (an override) (decision D83, issue 105). Two components that differ only in a qualifier
  do not collide, and the same full package URL under another key does.
- Applying a decoration twice gives the same revision digest as once, with no warnings the second time.
- An unmatched override gives SBM4007 and an unmatched glob SBM4008; collisions, unresolvable references and missing
  license texts give SBM4006, SBM4005 and SBM4009 and leave the model's digest unchanged.
- The glob matcher is case-sensitive and `*`, `?` and `**` follow the documented semantics.
- A component with `hashes.sha512-file` gets the SHA-256 and SHA-512 of the file, equal to an independent computation;
  a missing file or a folder is SBM4011 and the model's digest is unchanged.
- A component with a license text file or a copyright file gets the text of that file of the package or folder, read
  only when its SHA-256 is the recorded one: the license text of a `LicenseRef-` is stored under that identifier and
  the text of a listed identifier belongs to that component alone (its own entry and the property
  `sbommark:licenseText`, equal texts sharing the entry, and a replaced component releasing its old entry), the
  copyright is the line that the pattern or the line number selects or the whole file, RTF is stripped
  to text, a file that cannot be used or a decoration applied without a package is SBM4012, two texts for one
  `LicenseRef-` are SBM4006 while two texts for one listed identifier are not, and the model's digest is unchanged
  (decisions D77 and D84).
- The RTF converter keeps the text, skips the groups that hold none, and rejects nesting beyond 64 groups, unbalanced
  and truncated documents with a message and no exception, with output never longer than the input.
- A waiver is recorded on the subject, on a component that the decoration adds and on a component of the document by
  package URL, with the values on one line, and the applied waivers are collected for a generation; a package URL
  matches the whole URL, and one that several components match is SBM4009 with the candidates; a waiver whose package
  URL matches nothing is SBM4005 and leaves the model
  unchanged; a waiver that clashes with another for the same rule and component is SBM4006, and applying the same
  decoration again changes nothing (decision D82).

#### Test Scenarios

**DecorationEngine_Apply_Waivers_RecordedOnTheNamedComponents**: Waivers for the subject, for a component that the same
decoration adds and for a component of the document by package URL are recorded on those components, the reason and the
reviewer on one line. This scenario is tested by the test of the same name.

**DecorationEngine_Apply_WaiverOfUnknownPurl_Sbm4005AndNothingChanged**: A waiver whose package URL matches no component
is SBM4005 when the decoration is applied, and the model is unchanged, the components of the decoration not added
either. This scenario is tested by the test of the same name.

**DecorationEngine_Apply_WaiverPurlAmbiguousOrFull_RefusedOrExact**: A package URL that several components match is
SBM4009 with the candidates and the model is unchanged; a full URL with its qualifiers names the one component. This
scenario is tested by the test of the same name.

**DecorationEngine_Apply_WaiverTwice_Sbm4006UnlessTheSameDecorationAgain**: Two references that resolve to one component
and one rule are SBM4006, a different waiver of another decoration for the same rule and component clashes, and applying
the same decoration again changes nothing. This scenario is tested by the test of the same name.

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

**DecorationEngine_Apply_ComponentCollision_ByFullPackageUrl**: A component of a loaded document with another key and
the purl `pkg:generic/tool@3.0.0?os=mac` exists beside a decorated `?os=windows` component; a decoration that adds the
`?os=linux` and the unqualified tool is applied without a collision, and one that adds `?os=mac` is SBM4006. This
scenario is tested by `DecorationEngine_Apply_ComponentCollision_ByFullPackageUrl`.

**DecorationEngine_Apply_RelationshipQualifiedPurl_EdgeOnTheComponentWithThatFullPurl** (the reproduction of issue 105):
the tool and its windows and linux archives exist; a library that a second decoration attaches by the full purl of the
windows archive has one *contains* edge, from the windows archive, and none from the tool or the linux archive. This
scenario is tested by the test of the same name.

**DecorationEngine_Apply_RelationshipUnqualifiedPurl_ExactComponentWinsOverQualifiedSiblings**: The unqualified purl
names the unqualified tool although the archives share its identity, and the `?os=linux` reference names the linux
archive. This scenario is tested by the test of the same name.

**DecorationEngine_Apply_RelationshipAmbiguousPurl_Sbm4009WithCandidatesAndModelUnchanged**: With only the two archives,
the unqualified purl in the `from` end and in the `to` end is SBM4009 that lists both package URLs in ordinal order and
the remedy, and the digest of the model is unchanged. This scenario is tested by the test of the same name.

**DecorationEngine_Apply_RelationshipPurlWithoutMatch_Sbm4005ButUniqueIdentityStillResolves**: A NuGet component whose
purl has a `repository_url` is named by the unqualified purl, and a reference with another qualifier or a subpath that
no component has is SBM4005 although the identity is shared. This scenario is tested by the test of the same name.

**DecorationEngine_Apply_RelationshipSubpathPurl_EdgeOnTheComponentWithThatSubpath**: A release and two dependencies
that differ only in the subpath exist; a reference with the subpath of one attaches the edge to that dependency. This
scenario is tested by the test of the same name.

**DecorationEngine_Apply_OverrideMatchPurl_OnlyTheComponentWithThatFullPurl**: An override with the full purl of the
windows archive changes that archive only, not the linux archive or the unqualified tool. This scenario is tested by the
test of the same name.

**DecorationEngine_Apply_OverrideMatchPurlAmbiguous_Sbm4009WithCandidatesAndModelUnchanged**: An override with the
unqualified purl over the two archives is SBM4009 with the candidates, and the digest of the model is unchanged. This
scenario is tested by the test of the same name.

**DecorationEngine_Apply_OverrideMatchPurl_NoMatchIsSbm4007AndUniqueIdentityApplies**: An override with a qualifier that
no component has is the information SBM4007 and changes nothing; an override with the unqualified purl of the one feed
package whose purl has a `repository_url` applies to it. This scenario is tested by the test of the same name.

**DecorationEngine_FindConcluded_MatchPurl_FullPurlOrUnqualifiedIdentity**: The concluded license of an override with
`?os=linux` is not found for the windows candidate and is found for the linux one; an override with the unqualified
purl is found for a qualified candidate. This scenario is tested by the test of the same name.

**DecorationEngine_Names_QualifiedRelationshipReference_KeepsThePackageByIdentity**: A relationship end with a qualified
NuGet purl makes `Names` true for that package id and version and false for another. This scenario is tested by the test
of the same name.

**DecorationGeneration_Generate_QualifiedPurlRelationship_LibraryOnTheWindowsArchive**: Two decoration files through the
generator of a payload folder (the reproduction of issue 105 as reported): WinLib is contained by "Tool windows" in the
model, in CycloneDX (`sbommark:containedBy`) and in SPDX (`CONTAINS`), and not by "Tool" or "Tool linux". This scenario
is tested by the test of the same name.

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

**DecorationEngine_Apply_TextFiles_LicenseTextAndCopyrightFromThePackage**: A folder holds a Pandoc-shaped RTF license
and a copyright file with CRLF line ends, and the model lists both with their SHA-256. One component with a listed
license (GPL-2.0-or-later) takes the license text and the first line that matches `^Copyright`; one with a `LicenseRef-`
license takes the text of the same RTF file (with a leading `./` in the path) and line 4; a third takes the whole
copyright file. The copyrights are those lines, the text of the model for `LicenseRef-acme` is the stripped RTF text,
the component with the listed license has the same text as its own (its entry and property, nothing under the bare
identifier, and none for the other component), and applying the decoration again leaves the revision digest unchanged.
This scenario is tested by the test of the same name (decisions D77 and D84).

**DecorationEngine_Apply_UnusableTextFiles_Sbm4012_ModelUnchanged**: One decoration adds a valid component, a component
whose license text file is not a file of the model and one whose copyright file changed after the model recorded its
hash; the result is two SBM4012 errors that name the component, the key, the path and the reason, and the valid
component is not added; a second decoration whose copyright line is out of range and whose pattern matches nothing gives
two SBM4012 with those reasons. This scenario is tested by the test of the same name (decision D77).

**DecorationEngine_Apply_TextFilesWithoutPackage_Sbm4012**: A decoration applied without a package, as for a loaded
document, with one component that names a license text file, one that names a copyright file and one that names none, is
two SBM4012 errors that say that no package is available, and the model is unchanged. This scenario is tested by the
test of the same name (decision D77).

**DecorationEngine_ApplyAll_DifferentTextsForOneLicense_EachComponentOwnsItsText**: Components take different license
texts for one listed identifier (GPL-2.0-only), within one decoration and in a second decoration of one run, with a
component that names no file, and two components whose files hold the same text. Nothing is an error: each component
has its own text, the components with the same text share one entry, the component without a file has none, nothing is
stored under the bare identifier, and every component still declares the listed identifier. This scenario is tested by
the test of the same name (decision D84).

**DecorationEngine_ApplyAll_DifferentTextsForOneLicenseRef_Sbm4006**: Two components take different license texts for
one `LicenseRef-` license, within one decoration and in two decorations of one run: each is one SBM4006 that names the
license. Two files with the same text for it are accepted. This scenario is tested by the test of the same name
(decisions D77 and D84).

**DecorationEngine_Apply_ChangedLicenseTextFile_ReplacesTheEntryOfTheComponent**: A decoration whose component names
one license text file is applied, then the same decoration with another file. The component has the text of the second
file and the model holds only its entry. This scenario is tested by the test of the same name (decision D84).

**DecorationEngine_Apply_OverrideReplacingTheLicense_ReleasesTheStaleText**: Two components have the same text for
`MIT`. An override replaces the declared and concluded license of the first by Apache-2.0 and another override only sets
the supplier of the second. The first has no text and no `sbommark:licenseText` property, the second keeps its text, and
the shared entry stays for the second. This scenario is tested by the test of the same name (decision D84).

**PackageTextFiles_TryReadText_PlainTextFromPackageAndFolder_SameLfText**: A UTF-8 file with a byte order mark, CRLF
line ends, a non-ASCII character and blank lines at both ends is read from a package and from a folder; both give the
same LF text without the mark and without the surrounding blank lines. This scenario is tested by the test of the same
name.

**PackageTextFiles_TryReadText_RtfDetectedBySignatureNotName**: A `.txt` file that holds RTF is stripped, and a `.rtf`
file that holds plain text with `{\rtf` in the middle is read as plain text. This scenario is tested by the test of the
same name.

**PackageTextFiles_TryReadText_PathNotListedByTheDocument_Refused**: A path that the model does not list is refused
whatever the package holds: another file of the package, a `_manifest/` path, a path with a parent segment and a path in
another case. This scenario is tested by the test of the same name.

**PackageTextFiles_TryReadText_ListedButMissingOrOutsideTheFolder_Refused**: A file that the model lists but the package
or folder does not hold, and a listed path whose full path leaves the payload folder, are refused with the reason that
the file cannot be read, without an exception. This scenario is tested by the test of the same name.

**PackageTextFiles_TryReadText_ContentDiffersFromRecordedHash_Refused**: A file whose bytes differ from the SHA-256 that
the model recorded, and a model entry without a SHA-256, are refused. This scenario is tested by the test of the same
name.

**PackageTextFiles_TryReadText_TooLargeBinaryBrokenRtfOrEmpty_Refused**: A file of one byte more than 4 MiB, a file with
a NUL byte, an RTF with an unbalanced group, a file of white space only and an RTF that holds only a font table are each
refused with the reason (larger than 4 MiB, NUL, RTF that cannot be read, no text). This scenario is tested by the test
of the same name.

**PackageTextFiles_TryDecode_InvalidUtf8Byte_ReadAsReplacementCharacter**: A text file with a byte that is not UTF-8
(a Latin-1 copyright sign) decodes to the replacement character U+FFFD, with no exception and no refusal, as in every
other file read of SbomMark. This scenario is tested by the test of the same name.

**PackageTextFiles_Create_FolderPreferredThenPackageThenNone**: The source is made over the folder when there is one,
over the package otherwise, and there is none when the run has neither. This scenario is tested by the test of the same
name.

**PackageTextFiles_TrySelectCopyright_Pattern_FirstMatchingLineTrimmed**,
**PackageTextFiles_TrySelectCopyright_LineNumber_SelectedOrRefused**,
**PackageTextFiles_TrySelectCopyright_NoMatchWholeFileAndLengthLimit** and
**PackageTextFiles_TrySelectCopyright_HostilePattern_ReturnsQuickly**: The copyright is the first line that the pattern
matches (against the trimmed line, so an indented line matches `^Copyright`), the numbered line (a blank line, a line
past the end and line 0 are refused), or the whole text (a text longer than 16,384 characters is refused); a pattern
without a match is refused; and a nested quantifier against a line of 100,000 characters is answered at once, because
the engine is non-backtracking. These scenarios are tested by the four tests of the same names (decision D77).

**RtfText_TryConvert_PandocShapedDocument_KeepsTheTextAndDropsTheTables**: A synthetic document with the structure and
the control words of the Pandoc `COPYING.rtf` (font and color tables, paragraphs in groups, `\line`, a bold group,
`\u8217'` and `\u8211-`) becomes its text with LF line ends, without the tables and without the fallback characters.
This scenario is tested by the test of the same name (decision D77).

**RtfText_TryConvert_PlainTextAndEscapes_Converted**, **RtfText_TryConvert_HexEscapes_Windows1252**,
**RtfText_TryConvert_UnicodeEscapes_FallbackSkipped** and **RtfText_TryConvert_LoneSurrogate_Replaced**: The escaped
specials, the typographic words, the tab, non-breaking space and hyphen symbols, `\'hh` (including the range 0x80 to
0x9F and an invalid escape), `\uN` with the default, zero and two fallback characters (also scoped to a group, with a
`\'hh` fallback, with a negative number and with a surrogate pair), and a lone surrogate that becomes U+FFFD, give the
expected text. These scenarios are tested by the four tests of the same names (the Unicode one is a theory).

**RtfText_TryConvert_Destinations_Skipped**: A `\*` destination, the font, style and information groups, a header, a
picture whose four bytes of `\bin` data are braces and a field instruction are skipped with their nested groups, and the
field result stays. This scenario is tested by the test of the same name.

**RtfText_TryConvert_DeepNesting_BoundedWithoutRecursion** and
**RtfText_TryConvert_UnbalancedOrTruncated_RejectedWithMessage**: Nesting of 64 groups is read and 65 is rejected, a
document of a million opening braces and one of 5,000 `{\*\x` groups are rejected at once, and unbalanced, truncated
documents and a text without a group are rejected with a message and no exception (a theory). These scenarios are tested
by the two tests of the same names.

**RtfText_TryConvert_HostileControlWords_DoNotFail**, **RtfText_TryConvert_Output_NeverLongerThanInput**,
**RtfText_IsRtf_SignatureAfterWhiteSpaceOrBom_Accepted** and **RtfText_TryConvert_EmptyAndBlankLines_Normalized**:
Parameters beyond the range of an integer saturate, a `\bin` length beyond the input swallows the rest and leaves the
group open (rejected), raw bytes above 0x7F are Windows-1252 and control bytes are dropped; the text is not longer than
the input; the signature is recognized after white space or a byte order mark and is case-sensitive; and an RTF without
text converts to the empty text, which the caller refuses, with trailing blanks and surrounding blank lines removed.
These scenarios are tested by the four tests of the same names.
