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
