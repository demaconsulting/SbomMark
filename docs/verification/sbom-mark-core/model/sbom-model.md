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

#### Test Scenarios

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
