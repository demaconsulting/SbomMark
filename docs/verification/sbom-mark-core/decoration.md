## Decoration

### Verification Approach

The `Decoration` subsystem is verified by integration tests defined in `DecorationSubsystemTests.cs`. Each test
parses real decoration text with `SbomDecoration.Parse` and applies it with `SbomDocument.Apply` to a document built
from the corpus model builders of the core test project (a small package with a subject and two files), so the reader,
the engine and the Api, Model and Formats subsystems work together; the outputs are saved as CycloneDX and SPDX where
the format matters. No mocking is applied: the subsystem has no dependency outside the library except SharpYaml,
which is the real parser behind the YamlLoader unit. One test validates JSON decorations against the embedded JSON
Schema with NJsonSchema, and one test checks that only the YamlLoader unit references SharpYaml.

### Test Environment

The tests run in the standard test environment of the core test project, on `net10.0` and
`net11.0`. The `DecorationSubsystem_SharpYaml_ReferencedOnlyByYamlLoader` test reflects over the types of the compiled
library: the base types, interfaces, fields, signatures and the member tokens of the compiled code (IL) of every type
other than `YamlLoader` and its nested types are checked for SharpYaml types.

### Acceptance Criteria

- All integration tests pass with zero failures.
- Each operation (add a component, set or clear a supplier, override and conclude licenses, add a relationship) shows
  in the read-only view and in the saved documents, and a concluded license carries the provenance decoration in both
  formats.
- An unquoted version `1.10` stays `1.10`; a duplicate key is rejected with SBM4003 and its line.
- A decoration nested deeper than 64 levels is SBM4001 at the level that exceeds the limit, and an alias bomb gives one
  SBM4003 per anchor and alias without expanding any alias.
- A variable value that contains YAML syntax adds no structure; an undefined variable is SBM4004.
- Applying a decoration twice gives byte-identical CycloneDX and SPDX output to applying it once.
- A glob that matches no file gives SBM4008, and an override that matches nothing gives SBM4007.
- A build-only dependency promoted by an override changes from `excluded` to `required` in CycloneDX.
- A decoration that collides with an existing component is rejected with SBM4006 and the document is unchanged; so is a
  decoration with a `purl:` reference that several components match (SBM4009, naming the candidates), while the full
  package URL names one component (decision D83).
- The embedded JSON Schema accepts a valid decoration and rejects an unknown key, another schema version and a
  boolean written as text.
- Only the YamlLoader unit (with its nested types) references SharpYaml, and it does.
- A decoration in the generation options is applied with its warnings in the result, a colliding decoration fails the
  generation with SBM4006, and with build-only packages left out a purl override or a `purl:` relationship keeps the
  package it names (shipped after a `scope` override) while a name pattern without a scope keeps nothing.
- Embedded data that a decoration models (data components contained by the subject and derived from an upstream
  component, with relationship comments) generates and saves in both formats without a warning, and the BSI file rules
  do not name it (decisions D59 and D60).
- A supplier that a decoration sets (on an override or an added component) is tagged
  `sbommark:supplierSource=decoration` in both formats and is still decorated after the document loads back; a
  manufacturer-only override and a supplier that is not decorated get no such tag (decision D65).
- A component whose decoration declares `hashes.sha512-file` has, in a generated document and in both saved formats,
  the SHA-256 and SHA-512 that an independent computation of the file gives, with the path resolved against the
  decoration file; a missing file fails the generation with SBM4011 (decision D76).
- A component whose decoration names a license text file and a copyright file has, in a generated document, in both
  saved formats and in the notices, the text that was read from the file of the package (an RTF file stripped to text)
  and the line of the copyright file that the pattern selects; the same works for a payload folder; a file that the
  package does not hold fails the generation with SBM4012, and a document that has no package cannot use the keys
  (decision D77). A license text belongs to the component that names the file: only its license in CycloneDX, and only
  its package names the SPDX entry of the text, while the other components with the same identifier keep the identifier
  and the standard text (decision D84).
- A decoration with a waiver records it on the model and makes the generation apply it; a check of the written SBOM
  shows the record as not applied, and a check is given the decoration to apply its waivers; the embedded decoration
  schema accepts and rejects the same waivers as the reader (decision D82).

### Test Scenarios

**DecorationSubsystem_Apply_WaiverInTheDecoration_RecordedAndAppliedOnlyWhenGivenToCheck**: `SbomDocument.Apply` of a
parsed decoration with a waiver records it on the component; `SbomDocument.CheckDetailed` lists it as recorded and keeps
the finding, and lists the waived finding when it is given the decoration in `SbomCheckOptions.Decorations`. This
scenario is tested by the test of the same name.

**DecorationSubsystem_WaiverSchema_AgreesWithTheValidator**: The embedded JSON Schema and the decoration reader accept
and reject the same waiver documents. This scenario is tested by the test of the same name.

**DecorationSubsystem_AddComponent_ValuesAndCompleteness**: A component with a purl, supplier, manufacturer and
`dependencies-complete: true` is added; the view lists it with its supplier, and the model holds the completeness and
the manufacturer. This scenario is tested by `DecorationSubsystem_AddComponent_ValuesAndCompleteness`.

**DecorationSubsystem_Supplier_SetReplaceUnknown**: One override replaces a supplier and another declares it unknown;
the view shows the new supplier and no supplier. This scenario is tested by
`DecorationSubsystem_Supplier_SetReplaceUnknown`.

**DecorationSubsystem_Supplier_WithCommas_KeptAsGiven**: An override sets the supplier of a package whose inferred
supplier has commas to `Contoso,Inc.,Ltd`; the view shows exactly that text, because only the supplier that is
inferred from the nuspec authors is normalized (decision D66). This scenario is tested by
`DecorationSubsystem_Supplier_WithCommas_KeptAsGiven`.

**DecorationSubsystem_Licenses_ConcludedRecordsDecorationProvenance**: An override sets the declared and concluded
license; the model records the provenance decoration, the CycloneDX component carries `decoration`, and the SPDX
package names the decoration in its license comments. This scenario is tested by
`DecorationSubsystem_Licenses_ConcludedRecordsDecorationProvenance`.

**DecorationSubsystem_Relationship_AddedToView**: A *depends-on* relationship from the subject to a package by purl is
added, and the subject's dependencies list the package. This scenario is tested by
`DecorationSubsystem_Relationship_AddedToView`.

**DecorationSubsystem_VersionScalar110_StaysString**: A component with the unquoted version `1.10` keeps the version
`1.10`. This scenario is tested by `DecorationSubsystem_VersionScalar110_StaysString`.

**DecorationSubsystem_DuplicateKey_Rejected**: A file with the key `schema` twice is rejected with SBM4003 at line 2,
column 1. This scenario is tested by `DecorationSubsystem_DuplicateKey_Rejected`.

**DecorationSubsystem_EmbeddedJsonSchema_ValidatesDecorations**: The JSON view of the PandocTool-style decoration is
valid against the embedded schema and is read by the reader; copies with an unknown key, another schema version and a
boolean written as text are rejected by the schema. This scenario is tested by
`DecorationSubsystem_EmbeddedJsonSchema_ValidatesDecorations`.

**DecorationSubsystem_SharpYaml_ReferencedOnlyByYamlLoader**: The types of the compiled library are checked for
SharpYaml types in their base types, fields, signatures and compiled code; `YamlLoader` uses it and no other type does
(the decoration reader and the license policy read YAML only through the loader). This scenario is tested by
`DecorationSubsystem_SharpYaml_ReferencedOnlyByYamlLoader`.

**DecorationSubsystem_NestingBeyondLimit_RejectedSbm4001WithPosition**: A file whose `components` value is 64 nested
flow sequences (65 levels) is parsed through `SbomDecoration.Parse` and gives one SBM4001 at line 2, column 76, the
64th bracket. This scenario is tested by `DecorationSubsystem_NestingBeyondLimit_RejectedSbm4001WithPosition`.

**DecorationSubsystem_AliasBomb_RejectedSbm4003WithoutExpansion**: An alias bomb is parsed through
`SbomDecoration.Parse` and gives 61 SBM4003 findings with positions in the file, 54 of them for aliases; no alias is
expanded. This scenario is tested by `DecorationSubsystem_AliasBomb_RejectedSbm4003WithoutExpansion`.

**DecorationSubsystem_VariableWithYamlSyntax_NotInterpretedAsStructure**: A variable value that would add a component
and an anchor if it were YAML is used as a version; the component's version is the literal text and no extra component
exists. This scenario is tested by `DecorationSubsystem_VariableWithYamlSyntax_NotInterpretedAsStructure`.

**DecorationSubsystem_UndefinedVariable_Rejected**: A name that no variable defines is rejected with SBM4004. This
scenario is tested by `DecorationSubsystem_UndefinedVariable_Rejected`.

**DecorationSubsystem_ApplyTwice_SameAsOnce**: A decoration with a component, files, an override and a relationship
is applied once to one document and twice to another; the second application returns no warning, and both documents
save to identical bytes in both formats. This scenario is tested by `DecorationSubsystem_ApplyTwice_SameAsOnce`.

**DecorationSubsystem_FilePatternNoMatch_WarnsSbm4008**: A component whose `files` pattern matches no file gives one
SBM4008 warning. This scenario is tested by `DecorationSubsystem_FilePatternNoMatch_WarnsSbm4008`.

**DecorationSubsystem_OverrideNoMatch_WarnsSbm4007**: An override for a package that is not in the document gives one
SBM4007 warning. This scenario is tested by `DecorationSubsystem_OverrideNoMatch_WarnsSbm4007`.

**DecorationSubsystem_PromoteBuildOnlySourceGenerator_Shipped**: A package that is a build dependency has the
CycloneDX scope `excluded`; an override with `scope: runtime` promotes it, and the scope becomes `required`. This
scenario is tested by `DecorationSubsystem_PromoteBuildOnlySourceGenerator_Shipped`.

**DecorationSubsystem_CollidingDecoration_RejectedDocumentUnchanged**: A decoration with a valid extra component and
a component that collides with an existing package is rejected with SBM4006; the extra component was not added and the
saved SPDX bytes are unchanged. This scenario is tested by
`DecorationSubsystem_CollidingDecoration_RejectedDocumentUnchanged`.

**DecorationSubsystem_AmbiguousPurlReference_Sbm4009DocumentUnchanged**: Through the public API, a relationship end
`purl:pkg:generic/tool@3.0.0` over two archives that differ only in a qualifier is rejected with SBM4009 that lists both
package URLs, and the saved SPDX bytes are unchanged; the end with the full package URL of the linux archive applies,
and only that archive contains the library. This scenario is tested by
`DecorationSubsystem_AmbiguousPurlReference_Sbm4009DocumentUnchanged` (decision D83).

**DecorationGeneration_Generate_DecorationApplied_WarningsInResult**: A package from the tool-like fixture is generated
with a decoration that adds Pandoc with a GitHub purl and a concluded license, relates the subject to it, corrects the
supplier of Mono.Cecil, and has an override for an absent package; the document holds the component with the
provenance decoration, the relationship and the supplier, and the result carries one SBM4007 warning. This scenario is
tested by `DecorationGeneration_Generate_DecorationApplied_WarningsInResult`.

**DecorationGeneration_Generate_CollidingDecoration_ThrowsSbm4006**: A decoration component with the purl of a package
that the build lists fails the generation with one SBM4006. This scenario is tested by
`DecorationGeneration_Generate_CollidingDecoration_ThrowsSbm4006`.

**DecorationGeneration_Generate_EmbeddedDataDerivedFrom_BothFormatsWithoutWarnings**: A package from the tool-like
fixture is generated with the BSI profile and a decoration that adds embedded data (data kind, with a creator and
licenses), contained by the subject with a comment, derived from an upstream data component with a comment; both
formats are saved, and neither save returns anything at warning level or above, the CycloneDX save returns no 2xxx
diagnostic and the SPDX save returns only the information SBM2019. CycloneDX has the type `data`, SPDX has the purpose
`OTHER` and a `DESCENDANT_OF` relationship with its comment, no BSI finding names the embedded content, and the model
holds a derived-from relationship. This scenario is tested by
`DecorationGeneration_Generate_EmbeddedDataDerivedFrom_BothFormatsWithoutWarnings` (decisions D59 and D60).

**DecorationGeneration_BuildDependenciesOff_PurlOverridePromotesLeftOutPackage**: With build-only packages left out, an
override that names the analyzer by purl and sets `scope: runtime` keeps it, as a shipped package; the other build tool
stays out and is the only package named in SBM3013, and no SBM4007 is reported. This scenario is tested by
`DecorationGeneration_BuildDependenciesOff_PurlOverridePromotesLeftOutPackage`.

**DecorationGeneration_BuildDependenciesOff_RelationshipKeepsPackageNamePatternDoesNot**: With build-only packages left
out, a relationship to the source-link package by `purl:` keeps it, while a supplier override by the name pattern
`Sonar*` keeps nothing and gives SBM4007. This scenario is tested by
`DecorationGeneration_BuildDependenciesOff_RelationshipKeepsPackageNamePatternDoesNot`.

**DecorationSubsystem_Generate_SharedToolchainAndProductFiles_Combined**: A shared toolchain file (a compiler whose
version is a variable, with a declared static linkage) and a product file (the supplier of the compiler, no linkage for
it, a declared dynamic linkage for a package) are applied in one generation of a folder; the version comes from a
VersionMark capture that `SbomDecoration.LoadVariables` read. This scenario is tested by the test of the same name.

**DecorationSubsystem_OverrideSourceAndDescription_WrittenToCycloneDxAndSpdx**: A source-only package gets an override
with a supplier, a source address and a folded description. The CycloneDX component has the description and a `vcs`
and a `source-distribution` reference with the address; the SPDX package has the description and a comment that holds
`sbommark:sourceRepository=` and the address; both saved documents load back with the same source repository and
description. The supplier of the override is tagged `sbommark:supplierSource=decoration` (a CycloneDX property and a
line of the SPDX package comment) and is still decorated after both documents load back. This scenario is tested by the
test of the same name (decision D65).

**DecorationSubsystem_SupplierSource_AddedComponentAndManufacturerOnly_TaggedBySupplier**: A component that a
decoration adds with a supplier gets `sbommark:supplierSource=decoration`, a package that keeps its inferred supplier
keeps `inferred`, and a package whose override sets only the manufacturer gets no `sbommark:supplierSource` property.
This scenario is tested by the test of the same name (decision D65).

**DecorationSubsystem_HostileInput_ReportedWithTheirCodes**: A variable file whose member name escapes a surrogate
without its pair is loaded with `SbomDecoration.LoadVariables` and rejected with SBM4010; a decoration whose override
name pattern has a thousand wildcards is refused with SBM4009; and an override whose name pattern has fifteen wildcards
is applied to a package with a component of a 200-letter name and returns the information SBM4007 (the override matched
nothing) without timing out. This scenario is tested by `DecorationSubsystem_HostileInput_ReportedWithTheirCodes`.

**DecorationGeneration_Generate_HashFile_SameHashesAsIndependentComputationInBothFormats**: A decoration file in a
folder declares a Pandoc component with `sha512-file: ../downloads/pandoc-${pandoc-version}.zip`, and the archive is a
file outside that folder. The package generated with the loaded decoration has the SHA-256 and SHA-512 of the file in
the model and in both saved formats, whatever the current folder is; after the archive is deleted, generating again
throws one SBM4011 that names the file. This scenario is tested by the test of the same name (decision D76).

**DecorationGeneration_Generate_TextFiles_NoticesAndBothFormatsCarryTheTexts**: A package with a native binary, an RTF
license and a copyright file is generated with a decoration whose Pandoc component names the license text file, the
copyright file and a pattern. The model has the copyright line of the file and the stripped RTF text as the text of the
Pandoc component for `GPL-2.0-or-later`; CycloneDX has the text in `license.text` and the copyright, SPDX has the entry
named by the identifier and the hash of the text, the package comment line that names it, and the copyright text; both
are valid under the official schemas and the SPDX semantic rules, and the document joins the exported corpus of the
external validators; the notices have the text, the sentence of the file and the user of the license, and not the link;
and each format loads back with the text on the component (and nothing under the bare identifier) and saves it again.
This scenario is tested by the test of the same name (decisions D77 and D84).

**DecorationGeneration_Generate_LicenseTextOfOneComponent_BelongsToThatComponentOnly**: The reproduction of issue 104:
a payload folder with `alpha.dll`, `beta.dll`, `tool-win.exe`, `tool-linux` and `ALPHA-LICENSE.txt` (the MIT text with
the copyright line of Alice Example), two decoration files, and a subject `Repro` under MIT. Only Alpha names the text
file. Every MIT component (the subject, Alpha, Beta and a component of the second file) still declares `MIT`;
CycloneDX has `license.text` on Alpha only; SPDX has one entry named `LicenseRef-sbommark-text-MIT-` and 12 hex digits
with the text of Alice, and only the package of Alpha names it in its comment; the notices print the text of Alice once
with Alpha and the standard MIT text for the other components; and each saved format, loaded and saved in both formats,
keeps the text on Alpha only. This scenario is tested by the test of the same name (decision D84).

**DecorationGeneration_Generate_DifferentTextsOfOneLicense_EachComponentKeepsItsOwn**: Two MIT components each name the
license file of their author; the generation has no SBM4006. Each format has the own text of each component (two
SPDX entries, each named by its package), the notices print each text once with its component under the headings
`MIT (Alice Lib)` and `MIT (Bob Lib)`, and both formats loaded and saved in the other format keep both texts. This
scenario is tested by the test of the same name (decision D84).

**DecorationGeneration_Generate_IdenticalTextsOfOneLicense_ShareOneEntryAndOneNotice**: Two MIT components name files
with the same text: CycloneDX has the text on both and not on the subject, SPDX has one entry that both packages name,
and the notices print the text once with both components under the heading `MIT`. This scenario is tested by the test
of the same name (decision D84).

**DecorationGeneration_Generate_DifferentTextsOfOneLicenseRef_Sbm4006**: Two components name files with different texts
for one `LicenseRef-` license: one SBM4006 names the license. This scenario is tested by the test of the same name
(decision D84).

**DecorationGeneration_Generate_OverrideReplacesTheLicenseOfTheTextOwner_NoStaleTextInAnyOutput**: The reproduction of
issue 104 with one more decoration whose override replaces the declared and concluded license of Alpha, the component
with the text, by Apache-2.0. No CycloneDX license object has a `text`, the SPDX document has no extracted-licensing
entry and no `sbommark:licenseText` line, and the notices carry neither the text of Alice nor a grouped heading. This
scenario is tested by the test of the same name (decision D84).

**DecorationGeneration_Generate_TextFilesFromFolder_ReadOrSbm4012**: The payload of that package is written as a folder
and described as a folder SBOM: the texts are the same. A license file that the folder does not hold is one SBM4012 from
the generator that names the file. This scenario is tested by the test of the same name.

**DecorationGeneration_DocumentApply_TextFiles_Sbm4012WithoutAPackage**: The decoration with the text file keys is
applied to the generated document with `SbomDocument.Apply`: two SBM4012 errors, and the saved document is unchanged;
the same component without the keys applies without a warning. This scenario is tested by the test of the same name.
