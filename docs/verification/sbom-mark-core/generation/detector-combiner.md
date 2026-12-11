### DetectorCombiner

#### Verification Approach

`DetectorCombiner` is verified with unit tests in `Generation/DetectorCombinerTests.cs`. Each test builds a real
`SbomModel` with a subject and a component that stands for the restore graph (Apache-2.0, a supplier, no description),
calls `Combine` with detections that the test writes, and inspects the model, the edges that were added and the
`DiagnosticList`. Nothing is mocked. The Generation subsystem tests prove the combination in a whole generation.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A new component has the data of the detector, unknown completeness and its provenance.
- The same package in another letter case is one component; the kept data wins, a gap is filled, a differing value is
  the information SBM3027, and the provenance lists both detectors sorted.
- Of two plugins the earlier wins.
- The edges are the union, resolved after the components of every detector are in the model (an edge can name a
  component of a later detector); a direct component and a component that nothing reaches hang off the subject.
- A component without a valid package URL, a dependency that is no component and a listing of the subject are skipped
  (SBM3025 where data is lost); an invalid license or a license reference is ignored.

#### Test Scenarios

**DetectorCombiner_Combine_NewComponent_AddedWithDataAndProvenance**: A generic package gets its name and version from
the package URL, the license, supplier, description and home page of the data, unknown completeness and the detector
name, and the subject depends on it. This scenario is tested by
`DetectorCombiner_Combine_NewComponent_AddedWithDataAndProvenance`.

**DetectorCombiner_Combine_SamePackageOtherCase_OneComponentKeptDataWinsGapsFilled**: The same NuGet package with
another letter case and a four-part version is one component with the kept license and supplier, the filled description,
the provenance `another,project-assets`, and one SBM3027 that names the license and not the supplier (decision D40).
This scenario is tested by `DetectorCombiner_Combine_SamePackageOtherCase_OneComponentKeptDataWinsGapsFilled`.

**DetectorCombiner_Combine_TwoPlugins_EarlierWins**: Two plugins give one component two licenses; the first license is
kept, the provenance is `first,second` and SBM3027 is reported. This scenario is tested by
`DetectorCombiner_Combine_TwoPlugins_EarlierWins`.

**DetectorCombiner_Combine_Edges_UnionWithSubjectAttachment**: A root that depends on a leaf and on the restore-graph
component, the leaf (not direct) and a stray component (not direct) give exactly four edges, with the stray one attached
to the subject. This scenario is tested by `DetectorCombiner_Combine_Edges_UnionWithSubjectAttachment`.

**DetectorCombiner_Combine_EdgeToComponentOfLaterDetector_Kept**: A component of the first detector depends on a
component that only the second detector reports; the edge exists, the second component is not attached to the subject
and there is no SBM3025. This scenario is tested by `DetectorCombiner_Combine_EdgeToComponentOfLaterDetector_Kept`.

**DetectorCombiner_Combine_VersionSpellingDiffers_KeepsFirstAndReports**: The same NuGet package reported with the
version spelling `1.0.0.0` keeps the version `1.0.0` and gives one SBM3027 that names both. This scenario is tested by
`DetectorCombiner_Combine_VersionSpellingDiffers_KeepsFirstAndReports`.

**DetectorCombiner_Combine_InvalidData_SkippedWithWarning** and **DetectorCombiner_Combine_UnusableLicense_Ignored**: An
invalid package URL, a missing dependency and a listing of the subject are skipped (one new component, the subject
untouched, a warning); an invalid license and a `LicenseRef` license are ignored. These scenarios are tested by the two
tests of the same names.
