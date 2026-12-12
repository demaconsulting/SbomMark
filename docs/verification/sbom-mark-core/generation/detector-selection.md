### DetectorSelection

#### Verification Approach

`DetectorSelection` is verified with unit tests in `Generation/DetectorSelectionTests.cs`, which call `Select` and
`IsValidName` directly with options that hold test plugins (`ScriptedDetector`, a plugin that the test scripts) and a
real `DiagnosticList`. The plugin adapter `PluginDetector`, `IDetector` and `DetectionState` need a whole generation, so
the Generation subsystem tests prove them through `SbomGenerator.Generate` (see *Generation Verification*). Nothing is
mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- With no names the standard detectors whose evidence exists (`project-assets`, `packages-config`, `nuspec`,
  `embedded-sbom`; see the unit tests for each combination) and every plugin are selected, the standard
  detectors first; `embedded-sbom` runs after the classification.
- A named detector that cannot apply (`nuspec` for a folder, `project-assets` for a folder without an assets file,
  `packages-config` without a file) is ignored with SBM3028.
- With names only the named detectors are selected, ignoring letter case, empty names and repeats.
- A name that no detector has gives SBM3024 and names the standard detectors.
- A plugin name that is empty, has a space or comma, starts with a punctuation mark, is the name of a standard detector
  or is used twice gives SBM3024 and the plugin is not selected.
- A plugin is called with the options and the identity of the package, its warnings are SBM3025, and its exception is
  SBM3026 (subsystem tests).

#### Test Scenarios

**DetectorSelection_Select_NoNames_StandardThenAllPlugins**: No names select `project-assets` and `embedded-sbom`, then
both plugins in order, with no diagnostic. This scenario is tested by
`DetectorSelection_Select_NoNames_StandardThenAllPlugins`.

**DetectorSelection_Select_NamedPlugin_RunsOnlyTheNamedDetectors**: The names `BETA` and a blank select only `beta`; the
restore graph is not selected. This scenario is tested by
`DetectorSelection_Select_NamedPlugin_RunsOnlyTheNamedDetectors`.

**DetectorSelection_Select_UnknownName_ReportsSbm3024**: An unknown name gives the error SBM3024 that names it and the
standard detector. This scenario is tested by `DetectorSelection_Select_UnknownName_ReportsSbm3024`.

**DetectorSelection_Select_BadPluginName_ReportsSbm3024** and
**DetectorSelection_Select_DuplicatePluginName_ReportsSbm3024**: Invalid names, the name of the standard detector in
another letter case and a duplicate name give SBM3024 and are not selected. These scenarios are tested by the two tests
of the same names.

**DetectorSelection_IsValidName_Names_FollowTheRule**: The name rule accepts letters, digits, `.`, `_` and `-` after a
letter or digit, and rejects empty, null, leading punctuation, spaces and commas. This scenario is tested by
`DetectorSelection_IsValidName_Names_FollowTheRule`.

**GenerationSubsystem_Plugin_AddsComponentsEdgesAndProvenance** and
**GenerationSubsystem_Detectors_UnknownFailingAndWarning_AreReported**: The adapter gives the plugin its context once, a
failing plugin is SBM3026 and a warning is SBM3025. These scenarios are tested by the two tests of the same names (see
*Generation Verification*).

**DetectorSelection_Select_EmbeddedSbomNamed_RunsAfterTheClassification**: The name `EMBEDDED-SBOM` selects only the
embedded SBOM detector, which is a detector that runs after the classification, with no diagnostic. This scenario is
tested by `DetectorSelection_Select_EmbeddedSbomNamed_RunsAfterTheClassification`.

**DetectorSelection_Select_PluginNameReadOnce_ValidatedNameIsKept**: A plugin whose `Name` is valid on the first read
and throws on every later read is selected under the validated name, which the detector keeps and returns again, with no
diagnostic. This scenario is tested by `DetectorSelection_Select_PluginNameReadOnce_ValidatedNameIsKept`.

**DetectorSelection_Select_NoAssetsFile_NuspecReplacesRestoreGraphWithInformation** and
**DetectorSelection_Select_NuspecNamed_RunsAlsoNextToAssetsFile**: Without an assets file the default set is the nuspec
detector and the embedded SBOM detector with the information SBM3034; named, the nuspec detector also runs next to an
assets file, and the restore graph named without one is selected (the engine fails it with SBM3001) with no information.
These scenarios are tested by the tests of the same names.

**DetectorSelection_Select_PackagesConfigNamed_RunsForPackageAndFolder**: With a named `packages.config` the default set
of a package is `packages-config`, `nuspec` and `embedded-sbom`, that of a folder is `packages-config` and
`embedded-sbom`, and a folder without a file selects nothing. This scenario is tested by the test of the same name.

**DetectorSelection_Select_NamedDetectorThatCannotApply_IgnoredWithSbm3028**: The nuspec detector and the restore graph
named for a folder without an assets file, and `packages-config` named without a file, are ignored with one SBM3028 and
are not selected; `project-assets` named for a package without an assets file stays selected. This scenario is tested by
the test of the same name.

**DetectorSelection_Select_FolderWithAssets_RunsRestoreGraph** and
**FolderAssets_Generate_NamedDetector_RunsWithAssetsAndWarnsWithout**: A folder with a named assets file selects
`project-assets` and `embedded-sbom` by default, the restore graph named for it runs, only `nuspec` is ignored, and a
generation without an assets file reports "no assets file was named". These scenarios are tested by the tests of the
same names.

**InputSbomDetector_Selection_RunsByDefaultAndWarnsWhenListedInconsistently**: With input SBOMs named, `input-sbom` runs
by default; a list of detectors that leaves it out warns SBM3028 that the SBOMs are not read and merges nothing, and a
list that names it without an SBOM warns SBM3028 that none was named. This scenario is tested by the test of the same
name.
