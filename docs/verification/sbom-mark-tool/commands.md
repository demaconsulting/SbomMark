## Commands

### Verification Approach

The `Commands` subsystem is verified by integration tests defined in `CommandsSubsystemTests.cs`. Each test runs
`Program.Main` in the test process with the console output captured, so the arguments go through `Context.Create` and
`Program.Run` to `GenerateCommand`, `ReportCommand` and `CheckCommand`, the real SbomMarkCore library (the check command
runs on sample SBOM files that `CheckFixtures` writes) and the file system; no mocking is applied at any level. The
tests build a small package fixture (a `.nupkg` with a nuspec and an assembly, a `project.assets.json` with a direct and
a transitive dependency, and the package folders of both) in a temporary folder, so no input file needs to be
maintained.

### Test Environment

N/A - standard test environment. The tests replace the console writers, so the class is in the `Sequential` test
collection.

### Acceptance Criteria

- All integration tests pass with zero failures.
- `generate` writes the CycloneDX and the SPDX SBOM of the fixture package, and each file loads as its format.
- `generate --embed` embeds the SBOMs into the package, and a failing embedding is an error with its code and exit
  code 1.
- `report` writes the dependency report and the notices, and `--depth` offsets every heading.
- Diagnostics are written with their severity and code, in the MSBuild canonical format when requested, and an
  error diagnostic gives exit code 1.
- An unknown command is an error with exit code 1.
- `generate` takes `--framework` and `--runtime` as the separate form of the `tfm=` and `rid=` parts of `--assets`,
  writes the same SBOMs, and rejects both forms together and either option without `--assets` with an error.
- `generate` names the SBOM files with `--output-name` (literal text and the fields `{subject}`, `{version}`, `{rid}`
  and `{format}`), and rejects with an error, before anything is written, a name that is not one file name or that names
  one file for two formats.
- The Commands subsystem prints one conformance summary line for each profile and the findings only with `--verbose`,
  writes the JSON report of `--conformance-report`, and fails with SBM7311 only when `--conformance-fail-on` asks for
  it; a default run with findings exits with 0, and an error finding exits with 1 as before (decision D80).
- The Commands subsystem accepts `--waive`, records the waiver in both SBOMs, counts the waived finding apart in the
  summary, the verbose output and the report, and never counts it toward a gate; `check` applies only the waivers that
  it is given with `--waive` and `--decoration` and shows a recorded one as not applied (decision D82; the scenarios
  are those of *GenerateCommand Verification* and *CheckCommand Verification*).
- A detector selection that cannot apply to a folder is ignored with the warning SBM3028 and the SBOMs are written.

- The check command exits with 1 when a finding reaches the severity of `--fail-on`, and with 0 below it, with the same
  findings printed.
- The profiles and the license policy are evaluated in one run, and each finding is printed with its code.
- The check command prints the findings that only an upstream SBOM causes as SBM7308 warnings that do not fail it by
  default, as SBM7309 errors that fail it with `--upstream-conformance error`, and as one SBM7310 information with
  `ignore` (decision D69).
- An unknown command and an option of another command are errors with exit code 1.
- `validate` validates the generated SBOMs of both formats (exit code 0), reports a corrupted copy with SBM8001 (exit
  code 1) and refuses a call without a file and a missing file as usage errors (exit code 2), and only the usage errors
  of `validate` exit with 2 (decision D81).
- The documents that the core library saves validate against the embedded official schemas, and a tampered copy is
  reported with SBM8001; no type of the tool but the `SchemaValidator` unit references NJsonSchema or the libraries it
  brings (decision D81).
- `extract` writes the SPDX file under the namespace base of the embedded SPDX document, or under the base of
  `--namespace-base`, and an invalid base is SBM3011 with exit code 1.
- The report and notices files of generate, the payload and fallback evidence of an MSI, the report of an embedded SBOM,
  the report options and the match message of verify are reached through the tool.
- The `--waive` option of `generate` takes effect end to end: the waived finding is left out of the counts and of a
  `--conformance-fail-on warning` gate, is named in the summary, and the written SBOMs record the waiver, so that
  `check` shows it as not applied and gives the same result only when it is given the same waiver (decision D82).

### Test Scenarios

**CommandsSubsystem_Waivers_GenerateWaiveOption_GateIgnoresItAndCheckNeedsTheSameWaiver**: `generate` accepts a waiver
from `--waive`, a `--conformance-fail-on warning` gate ignores the waived finding, the summary names it, and `check`
of both written SBOMs lists the waiver as recorded and not applied and fails on the finding, while `check` with the
same `--waive` gives the same waived finding and no failure. This scenario is tested by the test of
the same name.

**CommandsSubsystem_Generate_Nupkg_WritesBothFormats**: `generate` is run with the fixture package, its assets file
and a fixed time stamp; the exit code is 0, nothing is written to standard error, no banner is printed, and the
output folder holds `Fixture.Lib.1.0.0.cdx.json` and `Fixture.Lib.1.0.0.spdx.json`, which load as CycloneDX and SPDX
documents whose subject is `Fixture.Lib`. This scenario is tested by
`CommandsSubsystem_Generate_Nupkg_WritesBothFormats`.

**CommandsSubsystem_Generate_Conformance_PrintsOneWarningPerRule**: `generate` is run on the fixture package with the
default profile and with `--conformance none`; the first prints `warning SBM72xx` lines with the BSI clause, one per
rule, and the second prints none. This scenario is tested by
`CommandsSubsystem_Generate_Conformance_PrintsOneWarningPerRule`.

**CommandsSubsystem_Generate_ConformanceIncludeExcluded_EvaluatesBuildOnlyPackage**: `generate` is run on the fixture
package whose restore graph also holds a build-only analyzer (`Fixture.Analyzer`), by default and with
`--conformance-include-excluded`. By default one `info SBM7307:` line names the analyzer and no `warning SBM72xx` line
does; with the flag there is no SBM7307 and a `warning SBM72xx` line names it; the written CycloneDX SBOM lists the
analyzer in both runs. This scenario is tested by the test of the same name.

**CommandsSubsystem_Check_UpstreamConformance_DefaultWarnPassesErrorFails**: `check` is run with the NTIA profile on a
document whose only gap is a component that an upstream SBOM alone describes: by default it prints `warning SBM7308:`
and exits with 0, with `--upstream-conformance error` it prints `error SBM7309:` and exits with 1, and with `ignore` it
prints `info SBM7310:` and exits with 0 (decision D69). This scenario is tested by the test of the same name.

**CommandsSubsystem_Generate_ConcludeLicense_AppliedAndInvalidRejected**: `generate` is run on the fixture package
without and with `--conclude-license` for `Fixture.Dep` (the version is the encoded range `[1.0.0, 2.0.0)` and the
declared license `MIT`, which the package declares); without it the output has a `warning SBM7207:` line that names the
dependency, with it there is none and the SPDX package has the concluded license, the reason in its license comments and
the line `sbommark:licenseReviewedDeclared=MIT` in its comment; a conclusion whose declared license is `Apache-2.0`
exits with 0 and prints `warning SBM3049:` with "declared license changed since review: was Apache-2.0, now MIT"; a
conclusion without a reason exits with 1, prints `error SBM3048:` and writes no folder. This scenario is tested by the
test of the same name (decisions D54 and D55).

**CommandsSubsystem_Generate_ExcludePackages_LeavesThemOutAndKeepsTheRest**: `generate` is run on the fixture package
with a build-only analyzer, without and with `--exclude-package` for the analyzer and for `Fixture.Dep`, which the
nuspec declares. Without the options there is no SBM3013; with them the output has an `info SBM3013:` line that names
the analyzer and a `warning SBM3052:` line that names `Fixture.Dep`, the exit code is 0, and both written formats lack
the analyzer and keep `Fixture.Dep`. This scenario is tested by the test of the same name (decision D75).
**CommandsSubsystem_Generate_ProjectLicense_AppliedToSiblingAndInvalidRejected**: `generate` is run on the fixture
package whose restore data lists the project `Fixture.Sibling`, without and with `--project-license` for it (an
expression `Apache-2.0`); without it the output has a `warning SBM3004:` line, with it there is none and the SPDX
package of the sibling declares `Apache-2.0` while `Fixture.Lib` keeps `MIT`; a value without a license or a license
file fails with an error that names the project license and writes no folder. This scenario is tested by the test of the
same name (decision D68). **CommandsSubsystem_Generate_ProjectLicenseDecoration_CarriesConclusionAndRejectsBrokenFile**:
`generate` is run on the same fixture with `--project-license` for `Fixture.Sibling` with the part `decoration=` of a
decoration that concludes `Apache-2.0 AND Zlib` for it: the SPDX package of the sibling declares `Apache-2.0`, concludes
`Apache-2.0 AND Zlib` and has the comment line `sbommark:concludedSource=sibling-decoration`, and without the part it is
the first-party `Apache-2.0`; a decoration file that does not exist fails with an error that names it and writes no
folder. This scenario is tested by the test of the same name (decision D68, 0.1.6).
**CommandsSubsystem_Generate_Embed_EmbedsSbomsAndReportsFailures**: `generate --embed` is run through `Program.Main` on
the fixture package, which then holds the SBOMs (the log says so); the same run on a copy that has a signature entry
exits with 1 and prints `SbomMark : error SBM5007:` in the MSBuild format. This scenario is tested by
`CommandsSubsystem_Generate_Embed_EmbedsSbomsAndReportsFailures`.

**CommandsSubsystem_Report_Depth_OffsetsHeadings**: `report` is run on the generated SBOM at depth 1 and at depth 3;
the first starts with a level-1 heading, the second with a level-3 heading, and every heading of the second is the
heading of the first two levels deeper. This scenario is tested by `CommandsSubsystem_Report_Depth_OffsetsHeadings`.

**CommandsSubsystem_GenerateAndCheck_DecoratedCompleteness_NtiaAgreesInBothFormats**: The SBOM of the decoration of
GitHub issue #97 (`Apache-2.0 WITH LLVM-exception`, `dependencies-complete` false, true or not set, without and with a
dependency of its own) is generated in both formats, and both written files are checked with `--profile ntia-2021`; the
SBM7008 lines are identical for the two files, name the component exactly when its completeness is unknown and it has
no dependency, and both checks have the same exit code. This scenario is tested by the test of the same name (a theory
over the six cases).

**CommandsSubsystem_Report_NoticesOption_WritesNotices**: `report --notices --output` and `report --output` are run on
the same SBOM; both files exist, they differ, and the notices name the dependency `Fixture.Dep`. This scenario is
tested by `CommandsSubsystem_Report_NoticesOption_WritesNotices`.

**CommandsSubsystem_Generate_MsbuildDiagnostics_PrintsCanonicalFormat**: `generate --msbuild-diagnostics` is run for a
package without a license, which gives the warning SBM3010, and for an assets value without `tfm=`, which gives
the error SBM3002; the warning is printed as `SbomMark : warning SBM3010: ...` and leaves exit code 0, and the
error as `SbomMark : error SBM3002: ...` on standard error with exit code 1. This scenario is tested by
`CommandsSubsystem_Generate_MsbuildDiagnostics_PrintsCanonicalFormat`.

**CommandsSubsystem_Generate_PlainDiagnostics_PrintsSeverityAndCode**: the same warning is printed without the
option as `warning SBM3010: ...`, without the origin. This scenario is tested by
`CommandsSubsystem_Generate_PlainDiagnostics_PrintsSeverityAndCode`.

**CommandsSubsystem_UnknownCommand_Provided_ReturnsError**: the word `deploy` is given as a command; standard
error has `Error: Unknown command 'deploy'` and the exit code is 1. This scenario is tested by
`CommandsSubsystem_UnknownCommand_Provided_ReturnsError`.

**CommandsSubsystem_Check_FailOnWarning_ExitsOne**: A deficient SBOM, whose findings are warnings, is checked with
`--fail-on warning` and with `--fail-on error`; the first exits with 1, the second with 0, and the printed findings are
the same. This scenario is tested by `CommandsSubsystem_Check_FailOnWarning_ExitsOne`.

**CommandsSubsystem_Check_ProfilesAndPolicy_ReportedTogether**: An SBOM with a GPL dependency is checked against the
NTIA profile and a policy that denies GPL-3.0-only; the output has the error SBM7301, no SBM72xx line, and the run exits
with 1. This scenario is tested by `CommandsSubsystem_Check_ProfilesAndPolicy_ReportedTogether`.

**CommandsSubsystem_UnknownCommandOrOption_ExitsOne**: The command `transmogrify` and `check` with the option `--nupkg`
each exit with 1 and report `Unknown command 'transmogrify'` and `Unsupported argument '--nupkg'`. This scenario is
tested by `CommandsSubsystem_UnknownCommandOrOption_ExitsOne`.

**CommandsSubsystem_Verify_ModifiedPayload_ReportsFinding**: Defined in `VerifyExtractSubsystemTests.cs`. `verify`
passes for the fixture package that embeds its SBOMs; after a file is replaced, it exits with 1 and standard error holds
`error SBM6002` and the file. This scenario is tested by `CommandsSubsystem_Verify_ModifiedPayload_ReportsFinding`.

**CommandsSubsystem_Extract_SignedPackage_WritesSidecars**: After a signature entry is added to the package, `extract
--output` exits with 0, prints `Wrote` for each file, and both files carry the SHA-512 of the signed package. This
scenario is tested by `CommandsSubsystem_Extract_SignedPackage_WritesSidecars`.

**CommandsSubsystem_Extract_EmbeddedNamespaceBase_KeptInSpdxSidecar**: Defined in `VerifyExtractSubsystemTests.cs`.
For a package whose SBOMs were embedded with `generate --namespace-base`, `extract --output` exits with 0 and an empty
standard error, and the namespace of the SPDX file starts with the base followed by `/` and differs from the embedded
namespace. This scenario is tested by `CommandsSubsystem_Extract_EmbeddedNamespaceBase_KeptInSpdxSidecar`.

**CommandsSubsystem_Extract_NamespaceBaseOption_SetsBaseOrFails**: Defined in `VerifyExtractSubsystemTests.cs`.
`extract --namespace-base https://example.com/subsystem` exits with 0 and an empty standard error, and the SPDX
namespace starts with that base followed by `/`; `--namespace-base https://example.com/a#b` exits with 1, standard error
holds `error SBM3011`, and no folder is written. This scenario is tested by
`CommandsSubsystem_Extract_NamespaceBaseOption_SetsBaseOrFails`.

**CommandsSubsystem_Generate_Folder_WritesBothFormats**: `generate --folder` is run on a small publish folder with its
subject name and version; the exit code is 0, standard error is empty, and the output folder holds
`MyApp.1.2.3.cdx.json` and `MyApp.1.2.3.spdx.json`, which load as their formats. This scenario is tested by
`CommandsSubsystem_Generate_Folder_WritesBothFormats`.

**CommandsSubsystem_Generate_FrameworkAndRuntime_SameSbomAsCombinedFormAndMixtureFails**: `generate` is run on the
fixture package with `--assets "<file>;tfm=net10.0"` and with `--assets <file> --framework net10.0`; both exit with 0
and write byte-identical files. With `--framework net10.0` beside `;tfm=net10.0` the tool exits with 1, prints a message
that says `use one form` and writes no folder, and `--runtime win-x64` without `--assets` exits with 1 with
`--runtime requires --assets <file>` and writes no folder. This scenario is tested by
`CommandsSubsystem_Generate_FrameworkAndRuntime_SameSbomAsCombinedFormAndMixtureFails`.

**CommandsSubsystem_Generate_OutputName_WritesNamedFilesAndRejectsBadNames**: `generate` is run on the fixture package
with `--output-name "{subject}_{version}.{format}"`, which writes `Fixture.Lib_1.0.0.cdx.json` and
`Fixture.Lib_1.0.0.spdx.json` and nothing else; with `--format spdx --output-name bom.spdx.json`, which writes only that
file; with `../{subject}.{format}`, which exits with 1 and prints `has a path separator`; and with `bom.json` and both
formats, which exits with 1 and prints `--output-name without {format} names one file`. The two rejected calls create no
output folder. This scenario is tested by `CommandsSubsystem_Generate_OutputName_WritesNamedFilesAndRejectsBadNames`
(decision D79).

**CommandsSubsystem_Generate_ConformanceSummaryReportAndGate_AreOptInAndExitCodeIsUnchanged**: `generate` is run through
`Program.Main` on the fixture package with `--conformance-report reports/conformance.json`, which exits with 0, prints
`Conformance bsi-tr-03183-2: ` and no `warning SBM72` line, writes nothing to standard error and creates the report and
its folder; with `--verbose`, which exits with 0 and prints `warning SBM72` lines; with `--conformance-fail-on warning`,
which exits with 1 and prints `error SBM7311: Conformance failed:` on standard error; and, for a package whose embedded
upstream SBOM lacks a supplier, with `--conformance ntia-2021 --upstream-conformance error`, which exits with 1 and
prints `error SBM7309:`. This scenario is tested by
`CommandsSubsystem_Generate_ConformanceSummaryReportAndGate_AreOptInAndExitCodeIsUnchanged` (decision D80).

**CommandsSubsystem_Generate_Detector_StandardWritesProvenanceUnknownFails**: `generate --detector project-assets`
writes SBOMs whose dependencies record `sbommark:detector`, and `--detector vendor-list` exits with 1, prints SBM3024
and creates no output folder. This scenario is tested by
`CommandsSubsystem_Generate_Detector_StandardWritesProvenanceUnknownFails`.

**CommandsSubsystem_Generate_NoAssetsFile_WritesSbomFromNuspec**: `generate` without `--assets` on the fixture package
exits with 0, prints no error, and both written SBOMs list the dependency that the nuspec declares. This scenario is
tested by `CommandsSubsystem_Generate_NoAssetsFile_WritesSbomFromNuspec`.

**CommandsSubsystem_Generate_FolderWithDetector_WritesBothSbomsAndWarnsSbm3028**: `generate --folder` with `--detector
embedded-sbom` exits with 0, prints SBM3028 and writes `MyApp.1.2.3.cdx.json` and `MyApp.1.2.3.spdx.json`. This scenario
is tested by `CommandsSubsystem_Generate_FolderWithDetector_WritesBothSbomsAndWarnsSbm3028`.

**CommandsSubsystem_Generate_ReportAndNoticesFiles_Written**: `generate` with `--report-file`, `--notices-file` and
`--notices-depth 2` exits with 0, prints nothing on standard error and writes a report that starts at level 1 and a
notices file that starts at level 2, both naming the dependency. This scenario is tested by
`CommandsSubsystem_Generate_ReportAndNoticesFiles_Written`.

**CommandsSubsystem_Generate_Msi_PayloadAndFallbackAreLabeled**: `generate --folder` with `--msi-payload` prints SBM3023
and writes the SBOMs named after the subject; `generate --msi` with a file that is not an installer and a fallback
folder prints SBM3022 and writes the SBOMs named after the installer. This scenario is tested by
`CommandsSubsystem_Generate_Msi_PayloadAndFallbackAreLabeled`.

**CommandsSubsystem_Report_NupkgInput_ReportsEmbeddedSbom**: `report` on a package that embeds its SBOMs prints the
report of the embedded SBOM. This scenario is tested by `CommandsSubsystem_Report_NupkgInput_ReportsEmbeddedSbom`.

**CommandsSubsystem_Report_Options_GroupAndDependenciesChangeReport**: `report` with
`--group license --dependencies all` lists the transitive dependency and the license headings that the plain report
lacks. This scenario is tested by `CommandsSubsystem_Report_Options_GroupAndDependenciesChangeReport`.

**CommandsSubsystem_Verify_UntouchedPackage_ReportsMatchAndExitsZero**: `verify` on an untouched package prints that it
matches and exits with 0. This scenario is tested by
`CommandsSubsystem_Verify_UntouchedPackage_ReportsMatchAndExitsZero`.

**CommandsSubsystem_Generate_Msi_AdministrativeImage_HashesInstalledBytes**: On Windows, `generate --msi` runs through
`Program.Main` on a small uncompressed installer that the test writes with the Windows Installer API; the exit code is
0, no fallback message is printed and the SPDX SBOM named after the installer carries the SHA-256 of the installed file
and no fallback label. On another operating system the test is skipped. This scenario is tested by
`CommandsSubsystem_Generate_Msi_AdministrativeImage_HashesInstalledBytes`.

**CommandsSubsystem_Generate_PackagesConfig_WritesSbomOfListedPackages**: `generate --nupkg` with `--packages-config`
runs through `Program.Main` on a firmware package and a `packages.config` with the packages beside it; the exit code is
0, no error is printed and both SBOMs list the package and its headers package. This scenario is tested by the test of
the same name.

**CommandsSubsystem_Generate_InputSbomAndSharedToolchain_WritesMergedSboms**: `generate --folder` with `--input-sbom`,
`--decoration` and `--variable-file` runs through `Program.Main`; the exit code is 0, no error is printed and the SPDX
SBOM lists the vendored component and the compiler at the version of the capture. This scenario is tested by the test of
the same name.

**CommandsSubsystem_Validate_GeneratedSbomsAndCorruptedCopy_ExitCodesZeroOneAndTwo**: `generate` writes both SBOMs of
the fixture package, and `validate` is run through `Program.Main` on them (exit code 0, `valid (CycloneDX 1.6)` and
`valid (SPDX 2.3)`, nothing on standard error), on a copy with a component of an unknown type (exit code 1,
`error SBM8001:`), without a file (exit code 2) and on a file that does not exist (exit code 2), and `check` without its
input (exit code 1). This scenario is tested by
`CommandsSubsystem_Validate_GeneratedSbomsAndCorruptedCopy_ExitCodesZeroOneAndTwo` (decision D81).

**CommandsSubsystem_UsageErrors_OnlyValidateExitsTwo**: Usage errors of `validate` (an unknown option, an option without
its value, an unknown profile, the command behind `--silent`, the command inside a response file) exit with 2, and the
usage errors of `check`, `verify`, `report`, `extract` and `generate`, an unknown option, a missing response file and a
results file without `--validate` exit with 1. This scenario is tested by
`CommandsSubsystem_UsageErrors_OnlyValidateExitsTwo`.

**CommandsSubsystem_SchemaValidation_SavedDocuments_ValidAndTamperedInvalid**: A foreign CycloneDX document is loaded
through the public API of the core library and saved in both formats; `SbomValidator` reports the CycloneDX 1.6 and the
SPDX 2.3 document as valid with that format and version, and a copy of each with a component of an unknown type or a
data license that is not a string as invalid with SBM8001 findings only. This scenario is tested by
`CommandsSubsystem_SchemaValidation_SavedDocuments_ValidAndTamperedInvalid` (decision D81).

**CommandsSubsystem_NJsonSchema_ReferencedOnlyBySchemaValidator**: Every type of the tool assembly is examined for a
reference to NJsonSchema, NJsonSchema.Annotations, Newtonsoft.Json or Namotion.Reflection in its base type, interfaces,
fields, properties, signatures and the member references of its compiled code; the `SchemaValidator` unit does, and no
other type does. This scenario is tested by the test of the same name (decision D81).
