## Commands

### Verification Approach

The `Commands` subsystem is verified by integration tests defined in `CommandsSubsystemTests.cs`. Each test runs
`Program.Main` in the test process with the console output captured, so the arguments go through `Context.Create`
and `Program.Run` to `GenerateCommand` and `ReportCommand`, the real SbomMarkCore library and the file system; no
mocking is applied at any level. The tests build a small package fixture (a `.nupkg` with a nuspec and an assembly,
a `project.assets.json` with a direct and a transitive dependency, and the package folders of both) in a temporary
folder, so no input file needs to be maintained.

### Test Environment

N/A - standard test environment. The tests replace the console writers, so the class is in the `Sequential` test
collection.

### Acceptance Criteria

- All integration tests pass with zero failures.
- `generate` writes the CycloneDX and the SPDX SBOM of the fixture package, and each file loads as its format.
- `report` writes the dependency report and the notices, and `--depth` offsets every heading.
- Diagnostics are written with their severity and code, in the MSBuild canonical format when requested, and an
  error diagnostic gives exit code 1.
- An unknown command is an error with exit code 1.

### Test Scenarios

**CommandsSubsystem_Generate_Nupkg_WritesBothFormats**: `generate` is run with the fixture package, its assets file
and a fixed time stamp; the exit code is 0, nothing is written to standard error, no banner is printed, and the
output folder holds `Fixture.Lib.1.0.0.cdx.json` and `Fixture.Lib.1.0.0.spdx.json`, which load as CycloneDX and SPDX
documents whose subject is `Fixture.Lib`. This scenario is tested by
`CommandsSubsystem_Generate_Nupkg_WritesBothFormats`.

**CommandsSubsystem_Report_Depth_OffsetsHeadings**: `report` is run on the generated SBOM at depth 1 and at depth 3;
the first starts with a level-1 heading, the second with a level-3 heading, and every heading of the second is the
heading of the first two levels deeper. This scenario is tested by `CommandsSubsystem_Report_Depth_OffsetsHeadings`.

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
