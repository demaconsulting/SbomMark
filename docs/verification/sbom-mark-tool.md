# SbomMarkTool

## Verification Approach

System-level verification uses end-to-end integration tests that invoke the tool as a real
process via the `Runner.Run` helper in `IntegrationTests.cs`. Each test exercises the full
stack — argument parsing, dispatch, execution, and output — and validates both exit code and
combined console output. The tests treat the tool as a black box and assert only on observable
outputs; no internal implementation details are assumed.

`Runner.Run` merges stdout and stderr into a single combined output string. Per-stream assertions
(e.g., "standard error is empty") are not possible at this level; all assertions are made
against the combined output.

The help examples are verified with the example runner of HelpCards. It saves the source
examples of each help card to a fresh scratch folder and calls a delegate for each command
example; the delegate runs the built tool in that folder with `Runner.RunInDirectory`, and the
runner compares the exit code and the output with the `exit` and `expect` values of the example.

## Test Environment

Integration tests run on .NET 10.0 and .NET 11.0 across Windows, Linux, and macOS.
All scenarios are expected to produce identical results on all supported runtime and platform
combinations. Temporary files and directories are created and cleaned up within each test.

## Acceptance Criteria

- All integration tests pass with zero failures across all supported runtimes and platforms.
- Exit code 0 is returned for all valid invocations.
- Exit code non-zero is returned for all invalid argument combinations.
- Results files are created at the specified paths when `--results` is used with `--validate`.
- Missing folders of `--log` and `--results` files are created.
- Silent mode (`--silent`) produces empty combined output.
- The `help` command lists the topics with exit code 0, and exits with code 2 for an unknown
  topic.
- Every command example in the help cards gives the exit code and output that its card states.
- The `check` command exits with 1 on the findings of a deficient SBOM and with 0 on a conformant one.
- The `validate` command exits with 0 for the SBOMs that the tool generates, with 1 for a corrupted copy and for an SBOM
  of an unsupported version, and with 2 for a call without a file, a missing file and an unknown profile, while the
  self-test flag `--validate` still exits with 0 (decision D81).
- The `extract` command writes the SPDX file under the namespace base of the embedded SPDX document, or under the base
  of `--namespace-base`, and fails with SBM3011 and exit code 1 for an invalid base.
- The `generate` command exits with 0 with conformance findings and prints one summary line for each profile by default,
  writes a JSON report that matches the published schema, and exits with 1 and SBM7311 only when
  `--conformance-fail-on` asks for it (decision D80).
- The built tool honors a waiver of a decoration end to end: without the waiver the finding fails the
  `--conformance-fail-on` gate, with it the run passes the gate and names the waived finding, and the check of the
  written SBOMs shows the record and fails on the finding, unless it is given the same decoration, when it gives the
  same waived result with exit code 0 (decision D82).

## Test Scenarios

**SbomMarkTool_Generate_DecorationWaiver_GateIgnoresItAndCheckNeedsTheDecoration**: The built tool generates with a
decoration that has no waiver and the finding fails the gate; with the waiver the run passes the gate and the summary
names the waived finding; the check of both written SBOMs prints the recorded waiver as not applied, keeps the finding
and exits with 1, and the check with `--decoration` prints the waived line and no finding and exits with 0.
This scenario is tested by the test of the same name.

**SbomMarkTool_Package_Layout**: FileAssert opens the packed `DemaConsulting.SbomMark.Tool` package in the CI
build job and checks that it is a .NET tool package with the tool and the bundled core library for .NET 10 and
.NET 11, its readme, and an SPDX SBOM under `_manifest/`. It also checks that the third-party notices name CycloneDX
and the Apache License and that their code fences are well formed, so that no notice section is hidden inside a code
block. This scenario is tested by the FileAssert test
`SbomMarkTool_Package_Layout` in `.fileassert.yaml`.

**SbomMarkTool_VersionFlag_Provided_OutputsVersion**: The `--version` flag is passed as
the sole argument; the tool outputs the version string and exits with code 0. This scenario is
tested by `SbomMarkTool_VersionFlag_Provided_OutputsVersion`.

**SbomMarkTool_HelpFlag_Provided_OutputsUsageInformation**: The `--help` flag is passed
as the sole argument; the combined output contains "Usage" and "Options" and the tool exits
with code 0. This scenario is tested by
`SbomMarkTool_HelpFlag_Provided_OutputsUsageInformation`.

**SbomMarkTool_ValidateFlag_Provided_RunsValidation**: The `--validate` flag is passed as
the sole argument; the combined output contains "Total Tests:" and the tool exits with code 0,
confirming the self-validation suite runs and completes successfully. This scenario is tested by
`SbomMarkTool_ValidateFlag_Provided_RunsValidation`.

**SbomMarkTool_ValidateWithTrxResults_Requested_GeneratesTrxFile**: The `--validate` flag
is combined with `--results <path>.trx`; a TRX file containing a `<TestRun` XML element is
created at the specified path and the tool exits with code 0. This scenario is tested by
`SbomMarkTool_ValidateWithTrxResults_Requested_GeneratesTrxFile`.

**SbomMarkTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile**: The `--validate` flag
is combined with `--results <path>.xml`; a JUnit XML file containing a `<testsuites` XML element
is created at the specified path and the tool exits with code 0. This scenario is tested by
`SbomMarkTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile`.

**SbomMarkTool_SilentFlag_Provided_SuppressesOutput**: The `--version` and `--silent`
flags are passed together; the combined output is empty or whitespace-only while the tool exits
with code 0, confirming silent mode suppresses all console output. This scenario is tested by
`SbomMarkTool_SilentFlag_Provided_SuppressesOutput`.

**SbomMarkTool_LogFlag_Provided_WritesOutputToFile**: The `--log <path>` flag is passed
pointing to a temporary file; the tool exits with code 0 and the log file is created containing
output that also appears in the combined console output. This scenario is tested by
`SbomMarkTool_LogFlag_Provided_WritesOutputToFile`.

**SbomMarkTool_UnknownArgument_Provided_ReturnsError**: An unrecognized argument
(`--unknown`) is passed; the tool exits with a non-zero code and the combined output contains
an error message identifying the unknown argument. This scenario is tested by
`SbomMarkTool_UnknownArgument_Provided_ReturnsError`.

**SbomMarkTool_OutputFiles_MissingFolder_CreatesFolders**: The `--validate` flag is
combined with `--log` and `--results` paths below folders that do not exist; the tool exits
with code 0, and the log file and the TRX file are written into the newly created folders. This
scenario is tested by `SbomMarkTool_OutputFiles_MissingFolder_CreatesFolders`.

**SbomMarkTool_LogFlag_FolderCannotBeCreated_ReportsError**: The `--log` path names a
folder that is an existing file; the tool exits with code 1 and the combined output is a single
`Error: Failed to open log file ...` line with no `Unexpected error`. This scenario is tested by
`SbomMarkTool_LogFlag_FolderCannotBeCreated_ReportsError`.

**SbomMarkTool_ResultsFlag_FolderCannotBeCreated_ReportsError**: The `--validate` flag is
combined with a `--results` path whose folder is an existing file; the self-tests run, the
combined output contains `Error: Failed to write results file:` and no `Unexpected error`, and
the tool exits with code 1. This scenario is tested by
`SbomMarkTool_ResultsFlag_FolderCannotBeCreated_ReportsError`.

**SbomMarkTool_LogFlag_FollowedByOption_ReportsMissingValue**: The arguments
`--log --silent` are passed in an empty working folder; the tool exits with code 1, the
combined output is exactly `Error: --log requires a filename argument` (no parameter-name
suffix), and no file is created. This scenario is tested by
`SbomMarkTool_LogFlag_FollowedByOption_ReportsMissingValue`.

**SbomMarkTool_ValidateWithDepth_DepthThree_OutputsCorrectHeadingLevel**: The `--validate`
flag is combined with `--depth 3`; the combined output contains `###` (heading at depth 3) and
the tool exits with code 0. This scenario is tested by
`SbomMarkTool_ValidateWithDepth_DepthThree_OutputsCorrectHeadingLevel`.

**SbomMarkTool_NoArguments_Invoked_DisplaysBanner**: The tool is invoked with no
arguments; the combined output contains the tool name and copyright notice and the exit code is
0. This scenario is tested by `SbomMarkTool_NoArguments_Invoked_DisplaysBanner`.

**SbomMarkTool_ResultAlias_LegacyFlag_WritesResultsFile**: The `--validate` flag is
combined with `--result <path>.trx` (the legacy alias); a TRX file is created at the specified
path and the tool exits with code 0. This scenario is tested by
`SbomMarkTool_ResultAlias_LegacyFlag_WritesResultsFile`.

**SbomMarkTool_ValidateWithBadExtension_ExtensionInvalid_ReturnsNonZero**: The `--validate`
flag is combined with `--results <path>.bad` (unsupported extension); the tool exits with a
non-zero code and no file is created at the specified path. This scenario is tested by
`SbomMarkTool_ValidateWithBadExtension_ExtensionInvalid_ReturnsNonZero`.

**SbomMarkTool_HelpTopics_HelpVerb_ListsTopics**: The `help` command is passed as the
sole argument; the combined output has the `Help topics (sbommark help <topic>):` header and an
`id  description` row for every root topic, contains no banner, and
the tool exits with code 0. This scenario is tested by
`SbomMarkTool_HelpTopics_HelpVerb_ListsTopics`.

**SbomMarkTool_HelpTopics_UnknownTopic_ReturnsUsageError**: The arguments
`help no-such-topic` name a topic that does not exist; the tool exits with code 2 and the
combined output names the topic. This scenario is tested by
`SbomMarkTool_HelpTopics_UnknownTopic_ReturnsUsageError`.

**SbomMarkTool_HelpExamples_AllCommandExamples_GiveStatedResults**: The catalog that the
tool ships is built, and every command example of every card is run against the built tool in a
scratch folder; each run gives the exit code and output fragment that its card states, and at
least one command example exists. This scenario is tested by
`SbomMarkTool_HelpExamples_AllCommandExamples_GiveStatedResults`.

**SbomMarkTool_Generate_Nupkg_WritesBothFormats**: The `generate` command is run on a small package that the test
builds, with its assets file; the tool exits with code 0 and the output folder holds a CycloneDX and an SPDX file
that load as their formats. This scenario is tested by `SbomMarkTool_Generate_Nupkg_WritesBothFormats`.

**SbomMarkTool_Report_Depth2_WritesMarkdown**: The `report` command is run on the generated SBOM with `--depth 2`
and `--output`; the file starts with a level-2 heading and has no level-1 heading. This scenario is tested by
`SbomMarkTool_Report_Depth2_WritesMarkdown`.

**SbomMarkTool_Report_Default_DirectDependenciesOnly**: The default report names the direct dependency and not its
transitive dependency; with `--dependencies all` it names both. This scenario is tested by
`SbomMarkTool_Report_Default_DirectDependenciesOnly`.

**SbomMarkTool_Report_Notices_WritesNoticesWithoutVersions**: `report --notices` names the components and contains
neither of their versions. This scenario is tested by `SbomMarkTool_Report_Notices_WritesNoticesWithoutVersions`.

**SbomMarkTool_Generate_MsbuildDiagnostics_PrintsCanonicalFormat**: `generate --msbuild-diagnostics` with an assets
value without `tfm=` exits with code 1 and prints `SbomMark : error SBM3002: ...`. This scenario is tested by
`SbomMarkTool_Generate_MsbuildDiagnostics_PrintsCanonicalFormat`.

**SbomMarkTool_Generate_ResponseFile_ReadsArguments**: The tool is run with the single argument `@<file>`, where the
file holds the `generate` command line one argument per line with a comment, a blank line and an output folder name
with a blank; both SBOM files are written there. This scenario is tested by
`SbomMarkTool_Generate_ResponseFile_ReadsArguments`.

**SbomMarkTool_Validate_AllTestsPass**: `--validate` exits with code 0, reports `Failed: 0` and `Total Tests: 17`, and
shows all seventeen qualification tests as passed: version, help, generation, determinism, report, verification and
extraction, and the ten negative and edge tests (each format alone, a modified and a removed file, the extraction round
trip, a package without an SBOM, a failing and a passing check, bad input to the check, both formats, and usage errors).
This scenario is tested by `SbomMarkTool_Validate_AllTestsPass`.

**SbomMarkTool_ResultsWithoutValidate_Refused_ReturnsOneAndWritesNothing**: The built tool is run with
`--results <file>` and no `--validate`; the exit code is 1, the output says that the option can only be used with
`--validate`, and no file is written. This scenario is tested by
`SbomMarkTool_ResultsWithoutValidate_Refused_ReturnsOneAndWritesNothing`.

**SbomMarkTool_Check_BsiFailing_ExitsOne**: A deficient CycloneDX file and a conformant one are written to a scratch
folder and checked against the BSI profile with the built tool; the deficient one exits with 1 and prints SBM7201 with
the guideline clause, and the conformant one exits with 0 and prints `No findings.`. This scenario is tested by
`SbomMarkTool_Check_BsiFailing_ExitsOne`.

**SbomMarkTool_Check_IncludeExcluded_EvaluatesBuildOnlyComponents**: A CycloneDX document with a `scope: excluded`
analyzer and an SPDX document with a `BUILD_TOOL_OF` analyzer, both without a supplier, are checked against the NTIA
profile with the built tool: by default each exits with 0 and prints `info SBM7307:` and no SBM7001; with
`--include-excluded` each exits with 1 and prints `warning SBM7001:` naming the analyzer and no SBM7307. This scenario
is tested by `SbomMarkTool_Check_IncludeExcluded_EvaluatesBuildOnlyComponents`.

**SbomMarkTool_Check_UpstreamConformance_DefaultWarnPassesErrorFails**: A CycloneDX document whose only gap is a
component that an upstream SBOM alone describes is checked against the NTIA profile with the built tool: with
`--fail-on warning` it exits with 0 and prints `warning SBM7308:`; with `--upstream-conformance error` it exits with 1
and prints `error SBM7309:`; and a document that also has a component without a supplier that no upstream SBOM describes
exits with 1 and prints `warning SBM7001:` (decision D69). This scenario is tested by
`SbomMarkTool_Check_UpstreamConformance_DefaultWarnPassesErrorFails`.

**SbomMarkTool_Generate_ConcludeLicense_ThroughResponseFile_AppliedOrRejected**: The built tool is run with a response
file, as the MSBuild extension does, that holds `--conclude-license` with a percent-encoded reason (`;`, `&` and `=`), a
percent-encoded version range `[1.0.0, 2.0.0)` and the declared license `MIT`; the CycloneDX component has the reason
decoded, the property `sbommark:licenseReviewedDeclared` and the provenance review. A second response file whose
declared license is `Apache-2.0` (the package declares MIT) exits with 0 and prints `warning SBM3049:`. A third with a
license that is not an SPDX expression exits with 1, prints `error SBM3048:` and writes no folder. This scenario is
tested by the test of the same name (decisions D54 and D55).

**SbomMarkTool_Generate_ExcludePackages_ThroughResponseFile_LeavesBuildOnlyPackageOut**: The built tool is run with a
response file, as the MSBuild extension does, that holds `--exclude-package` for a build-only analyzer and for
`Fixture.Dep` (declared by the nuspec) and `--exclude-implicit-packages`. The run exits with 0, the CycloneDX document
lacks the analyzer and keeps `Fixture.Dep`, and the output has `SBM3013` and `warning SBM3052:`. This scenario is
tested by the test of the same name (decision D75).

**SbomMarkTool_Generate_ProjectLicense_ThroughResponseFile_AppliedToSibling**: The built tool is run with a response
file, as the MSBuild extension does, that holds `--project-license` for the project `Fixture.Sibling` with the
percent-encoded path of a license file in a folder whose name holds a semicolon. The SPDX document declares for the
sibling a `LicenseRef-sbommark-Fixture.Sibling-` with the text of the file, and `MIT` for the package. This scenario is
tested by the test of the same name (decision D68).
**SbomMarkTool_Generate_ProjectLicenseDecoration_ThroughResponseFile_ConcludedLicenseCarried**: The built tool is run
with a response file that holds `--project-license` for `Fixture.Sibling` with a license file, a decoration and a
variable file, all percent-encoded and in a folder whose name holds a semicolon. The SPDX document declares a
`LicenseRef-sbommark-Fixture.Sibling-` for the sibling, concludes `MIT AND CC-BY-4.0` (the variable of the variable
file) with the comment line `sbommark:concludedSource=sibling-decoration`, and keeps `MIT` for the package. This
scenario is tested by the test of the same name (decision D68, 0.1.6). **SbomMarkTool_Verify_Tampered_ExitsOne**: A
package that embeds its SBOMs (written with the built tool's own `generate --embed` code path) is verified with the
built tool, which exits with 0 and prints that the package matches; after an entry is added to the package, it exits
with 1 and prints SBM6003. This scenario is tested by `SbomMarkTool_Verify_Tampered_ExitsOne`.

**SbomMarkTool_Extract_WritesSidecarsWithArtifactHash**: `extract --output` is run with the built tool on a package that
embeds its SBOMs; both files exist and contain the SHA-512 of the package. This scenario is tested by
`SbomMarkTool_Extract_WritesSidecarsWithArtifactHash`.

**SbomMarkTool_Extract_EmbeddedNamespaceBase_KeptInSpdxSidecar**: A package whose SBOMs were embedded with
`generate --namespace-base https://github.com/demaconsulting/FileScope/sbom` is extracted with the built tool; the
namespaces of the embedded and the extracted SPDX document both start with that base followed by `/`, and they differ
(decision D72). This scenario is tested by `SbomMarkTool_Extract_EmbeddedNamespaceBase_KeptInSpdxSidecar`.

**SbomMarkTool_Extract_NamespaceBaseOption_SetsBaseOrFailsWithSbm3011**: The built tool runs `extract` with
`--namespace-base https://example.com/releases/v1`, exits with 0, and the SPDX namespace starts with that base followed
by `/`; with `--namespace-base example.com/sbom` it exits with 1, prints SBM3011 and writes no folder. This scenario is
tested by `SbomMarkTool_Extract_NamespaceBaseOption_SetsBaseOrFailsWithSbm3011`.

**SbomMarkTool_Generate_Folder_WritesBothFormats**: The `generate` command is run on a publish folder with a subject
name and version; both SBOM files named after the subject are written, load as their formats and describe the subject.
This scenario is tested by `SbomMarkTool_Generate_Folder_WritesBothFormats`.

**SbomMarkTool_Generate_FrameworkOption_SameSbomAsCombinedFormAndMixtureFails**: The tool process is run on the fixture
package with `--assets "<file>;tfm=net10.0"` and with `--assets <file> --framework net10.0`; both exit with 0 and write
byte-identical files, and the call that gives `--framework` beside `;tfm=` exits with 1 and prints `use one form`. This
scenario is tested by `SbomMarkTool_Generate_FrameworkOption_SameSbomAsCombinedFormAndMixtureFails`.

**SbomMarkTool_Generate_OutputName_WritesNamedFilesAndRejectsPath**: The tool process is run on the fixture package with
`--output-name "{subject}-{version}.{format}"`; it exits with 0 and writes `Fixture.Lib-1.0.0.cdx.json` and
`Fixture.Lib-1.0.0.spdx.json`, which load as their formats, and not the files with the default names. With a name that
has a path separator (`a\{subject}.{format}`) it exits with 1, prints `has a path separator` and creates no output
folder. This scenario is tested by `SbomMarkTool_Generate_OutputName_WritesNamedFilesAndRejectsPath`.

**SbomMarkTool_Generate_ConformanceReportAndGate_WritesValidReportAndFailsOnRequest**: The tool process is run on the
fixture package with `--conformance-report`; it exits with 0, prints a line that starts with
`Conformance bsi-tr-03183-2: ` and no `warning SBM72` line, and writes a report that the embedded JSON Schema accepts.
With `--conformance-fail-on warning` it exits with 1 and prints `error SBM7311: Conformance failed:`. This scenario is
tested by `SbomMarkTool_Generate_ConformanceReportAndGate_WritesValidReportAndFailsOnRequest` (decision D80).

**SbomMarkTool_Generate_Detector_StandardWorksUnknownFails**: The tool process is run with `--detector project-assets`,
which writes the SBOM with the detector provenance, and with `--detector vendor-list`, which exits with 1 and prints
SBM3024. This scenario is tested by `SbomMarkTool_Generate_Detector_StandardWorksUnknownFails`.

**SbomMarkTool_Generate_NoAssetsFile_DependenciesFromNuspec**: The tool process is run on the fixture package with its
package folder and without `--assets`; it exits with 0 and the CycloneDX file lists the dependency that the nuspec
declares. This scenario is tested by `SbomMarkTool_Generate_NoAssetsFile_DependenciesFromNuspec`.

**SbomMarkTool_Generate_ReportAndNoticesFiles_WritesDocuments**: The `generate` command is run with `--report-file` and
`--notices-file`; both files exist and name the dependency. This scenario is tested by
`SbomMarkTool_Generate_ReportAndNoticesFiles_WritesDocuments`.

**SbomMarkTool_Generate_Msi_FallbackFolderIsLabeled**: The `generate` command is run on a file that is not an installer
with a fallback folder; it exits with 0, prints SBM3022 and writes the SBOMs named after the installer. This scenario is
tested by `SbomMarkTool_Generate_Msi_FallbackFolderIsLabeled`.

**SbomMarkTool_Report_GroupThirdPartyAndBuildOptions_ChangeReport**: A hand-written SBOM with a first-party, two
third-party and a build-time component is reported with `--group license`, `--third-party-only` and
`--build-dependencies`; each option changes the report and none of them does without it, and the license groups have the
header Name, Version, Supplier (no License column) while the ungrouped report keeps all four columns. This scenario is
tested by `SbomMarkTool_Report_GroupThirdPartyAndBuildOptions_ChangeReport`.

**SbomMarkTool_Report_Purl_AddsPurlColumnOnlyWhenAsked**: The built tool reports a hand-written SBOM with and without
`--purl`; the Purl column and the purl of `Zed.Lib` appear only with the option. This scenario is tested by
`SbomMarkTool_Report_Purl_AddsPurlColumnOnlyWhenAsked`.

**SbomMarkTool_Check_DeniedLicensePolicy_ExitsOne**: An SBOM with a GPL-3.0-only dependency is checked with a policy
that denies it; the tool prints `error SBM7301:` and exits with 1. This scenario is tested by
`SbomMarkTool_Check_DeniedLicensePolicy_ExitsOne`.

**SbomMarkTool_Check_FailOn_ThresholdSetsExitCode**: A deficient SBOM whose findings are warnings is checked with
`--fail-on warning`, which exits with 1, and with `--fail-on error`, which exits with 0. This scenario is tested by
`SbomMarkTool_Check_FailOn_ThresholdSetsExitCode`.

**SbomMarkTool_Validate_GeneratedSbomsAndCorruptedCopies_ExitCodesZeroOneAndTwo**: The built tool generates the SBOMs of
the fixture package and the process is run for `validate` on both (exit code 0, `valid (CycloneDX 1.6)` and
`valid (SPDX 2.3)`), on a copy with a component of an unknown type (exit code 1, `error SBM8001:` and the location), on
a CycloneDX 1.3 file (exit code 1, `error SBM1004:`), without a file (exit code 2), on a file that does not exist (exit
code 2) and with an unknown profile (exit code 2), and `--validate` (the self-test flag) is run (exit code 0). This
scenario is tested by `SbomMarkTool_Validate_GeneratedSbomsAndCorruptedCopies_ExitCodesZeroOneAndTwo`.

**SbomMarkTool_Verify_Untouched_ExitsZero**: `verify` is run with the built tool on a package that embeds its SBOMs and
was not changed; the tool exits with 0 and prints that the package matches its embedded SBOM. This scenario is tested by
`SbomMarkTool_Verify_Untouched_ExitsZero`.

**SbomMarkTool_Generate_Msi_AdministrativeImage_HashesInstalledBytes**: On Windows, a small uncompressed installer that
the test writes with the Windows Installer API is given to the built tool with `generate --msi`; the tool exits with 0
without the fallback message, and the CycloneDX SBOM carries the SHA-256 of the installed file and no fallback label. On
another operating system the test is skipped. This scenario is tested by
`SbomMarkTool_Generate_Msi_AdministrativeImage_HashesInstalledBytes`.

**SbomMarkTool_Generate_PackagesConfig_ListedPackagesWithLinkage**: The built tool describes a firmware package with
`generate --nupkg ... --packages-config ...`: it exits with 0, the CycloneDX SBOM names the listed package and the SPDX
SBOM writes `STATIC_LINK`. This scenario is tested by the test of the same name.

**SbomMarkTool_Generate_InputSbomAndToolchain_WritesMergedSboms**: The built tool describes a folder with the SBOM of
vendored code, a shared toolchain decoration and a capture: it exits with 0 and the CycloneDX SBOM holds the vendored
component and the captured version. This scenario is tested by the test of the same name.
