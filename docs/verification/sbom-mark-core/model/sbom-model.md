### SbomModel

#### Verification Approach

`SbomModel` is verified with unit tests defined in `SbomModelTests.cs`. Each test builds a small model in memory from
the real data types of the unit (`SbomModel`, `Component`, `FileEntry`, `Relationship`) and calls the member under
test directly. The license values are parsed with the real `LicenseValue` of the LicenseExpression unit, which uses
the embedded SPDX License List; no mocking or test doubles are required.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- `Subject` returns the component named by the first described key.
- `CountUnmapped` accumulates repeated counts per category and records no category for a count of zero.
- An `ExtensionBag` keeps its family and its members in ordinal order, and a clone is independent of the original.
- The text of a listed license belongs to the component that is given it: the entry is named by the identifier and the
  hash of the text, identical texts share it, another component with the identifier and a text of the old shape never
  read it, and a released entry goes when no component names it (decision D84).
- `Validate` returns no problem for a valid model with relationships of every kind and scope.
- `Validate` reports a *depends-on* relationship that touches a file, every unresolved relationship endpoint and
  described key, and a concluded license expression without a provenance.
- A waiver is recorded and read as component properties with one-line values, read tolerantly (an invalid waiver is
  not a waiver), and is part of the revision digest (decision D82).

#### Test Scenarios

**WaiverProperties_WriteRead_AllFields_RoundTripAndPropertyNames**,
**WaiverProperties_Write_OptionalFieldsOmittedAndReplaced**, **WaiverProperties_Read_SeveralRules_OrderedByRule**:
A waiver is written and read back with every field under the exact property names, a waiver without a reviewer and an
expiry writes one property, writing again replaces the optional properties, and several waivers are read in rule
order. These scenarios are tested by the tests of the same names (in `Model/WaiverPropertiesTests.cs`).

**WaiverProperties_OneLine_WhiteSpaceAndControlCharacters_BecomeOneSpace** and
**WaiverProperties_Read_MultiLineValues_OneLine**: Line breaks, control characters and runs of white space become one
space, a value of nothing else is empty, and reading puts the reason and the reviewer on one line. These scenarios are
tested by the tests of the same names.

**WaiverProperties_Read_InvalidWaiver_Ignored** and **WaiverProperties_TryParseDateAndIsRuleCode_StrictForms**: A
property set that is not a valid waiver (an unreadable date, a rule that is not a code, an empty reason, a reviewer or
an expiry alone) is not a waiver, and the date and the rule code are read strictly. These scenarios are tested by the
tests of the same names.

**WaiverRoundTrip_RevisionDigest_WaiverAdded_DigestChanges**: The revision digest changes when a waiver is added to a
loaded document. This scenario is tested by the test of the same name.

**SbomModel_Subject_FirstDescribedComponent_Returned**: A model holds the components `a` and `b` and describes `b`
first and `a` second; `Subject` returns the same instance as component `b`. This scenario is tested by
`SbomModel_Subject_FirstDescribedComponent_Returned`.

**SbomModel_CountUnmapped_RepeatedCategory_Accumulates**: `CountUnmapped` is called for `services` once with the
default count and once with 2, and for `annotations` with 0; `UnmappedCounts` holds the single entry `services` with
the count 3. This scenario is tested by `SbomModel_CountUnmapped_RepeatedCategory_Accumulates`.

**SbomModel_Relationship_DependsOnFile_Rejected**: A component has a runtime *depends-on* relationship to a file;
`Validate` returns a problem that contains `touches a file`. This scenario is tested by
`SbomModel_Relationship_DependsOnFile_Rejected`.

**SbomModel_Validate_DanglingReference_Reported**: A relationship targets the missing key `missing` and the described
key `gone` names no element; `Validate` returns exactly two problems. This scenario is tested by
`SbomModel_Validate_DanglingReference_Reported`.

**SbomModel_ConcludedLicense_WithoutProvenance_Rejected**: A component has the concluded license `MIT` and no
concluded provenance; `Validate` returns a problem that contains `without a provenance`. This scenario is tested by
`SbomModel_ConcludedLicense_WithoutProvenance_Rejected`.

**SbomModel_Validate_ValidModel_NoProblems**: A described component contains a file and has *depends-on*
relationships of the runtime, development and build scopes; `Validate` returns no problem. This scenario is tested by
`SbomModel_Validate_ValidModel_NoProblems`.

**SbomModel_ExtensionBag_Clone_IsIndependentDeepCopy**: A bag of the SPDX family with the members `b` and `a`
is cloned and the original member `a` is changed; the clone has the SPDX family, the members `a` and `b` in ordinal
order and the original value of `a`, and a new bag is empty. This scenario is tested by
`SbomModel_ExtensionBag_Clone_IsIndependentDeepCopy`.

**SbomModel_LicenseTextEntryId_NamedByIdentifierAndHash_ParsedBack**: The entry id of the text `abc` for
`GPL-2.0-or-later` is `LicenseRef-sbommark-text-GPL-2.0-or-later-ba7816bf8f01` (the first 12 digits of the SHA-256 of
the text), and the identifier is parsed back from it. The bare form of SbomMark 0.4.0, an id with a short or upper-case
hash or an empty identifier, and a foreign id are not such ids. This scenario is tested by
`SbomModel_LicenseTextEntryId_NamedByIdentifierAndHash_ParsedBack` (decision D84).

**SbomModel_SetLicenseText_TextBelongsToThatComponentOnly**: Two components are in a model and one gets a text for
`MIT`. It reads the text, the other component reads none, the first reads none for another identifier, its property is
the id of the only entry, and the other component has no property. This scenario is tested by
`SbomModel_SetLicenseText_TextBelongsToThatComponentOnly` (decision D84).

**SbomModel_SetLicenseText_SharedOrDifferentTexts_EntriesAndUnattributedOldShape**: Two components get the same text and
a third another, in a model that holds a text of the old shape under `MIT`. The first two have the same property and
the third another, the model holds the old entry and two new ones, each component reads its own text, and a component
without a property never reads the text of the old shape. This scenario is tested by
`SbomModel_SetLicenseText_SharedOrDifferentTexts_EntriesAndUnattributedOldShape` (decision D84).

**SbomModel_ReleaseLicenseText_RemovesOnlyTheEntryNoOneUses**: Two components share a text and a third has its own. The
first sharing component is removed and released: the shared entry stays; the second is removed and released: only the
entry of the third component is left. This scenario is tested by
`SbomModel_ReleaseLicenseText_RemovesOnlyTheEntryNoOneUses` (decision D84).

**SbomModel_LicenseTextEntryId_NotASingleListedIdentifier_Rejected**: An unknown identifier that fits the character
set, a `LicenseRef-`, an or-later form, an expression and an empty identifier each make `LicenseTextEntryId` and
`SetLicenseText` throw `ArgumentException`, and `SetLicenseText` stores no entry and no property. This scenario is
tested by `SbomModel_LicenseTextEntryId_NotASingleListedIdentifier_Rejected` (decision D84).

**SbomModel_SetLicenseText_IdentifierInOtherCase_StoredUnderTheCanonicalIdentifier**: A text set for `mit` is stored
under the entry of `MIT`, the identifier is parsed back from that entry, and the component reads the text. This scenario
is tested by `SbomModel_SetLicenseText_IdentifierInOtherCase_StoredUnderTheCanonicalIdentifier` (decision D84).

**SbomModel_GetLicenseText_EntryWithWrongDigest_NotTheTextOfTheComponent**: A component names an entry of the shape
whose 12 hex digits are not the hash of its text; it reads no text. This scenario is tested by
`SbomModel_GetLicenseText_EntryWithWrongDigest_NotTheTextOfTheComponent` (decision D84).

**SbomModel_GetLicenseText_LicenseNoLongerNamesTheIdentifier_NoText**: A component with a text for `MIT` whose declared
license is replaced by `Apache-2.0` reads no text and has no entry id, though the property remains; a concluded `MIT`
brings the text back and a compound expression ends it. This scenario is tested by
`SbomModel_GetLicenseText_LicenseNoLongerNamesTheIdentifier_NoText` (decision D84).

**SbomModel_DropStaleLicenseText_OnlyTheTextThatNoLongerApplies**: Two components share a text and one changes its
license; dropping the stale text removes its property only and keeps the shared entry, and when the last user changes
its license too the entry goes. This scenario is tested by
`SbomModel_DropStaleLicenseText_OnlyTheTextThatNoLongerApplies` (decision D84).
