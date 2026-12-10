### GenerateCommand

#### Verification Approach

`GenerateCommand` is verified with unit tests defined in `GenerateCommandTests.cs`. Each test creates a silent
`Context` that logs to a file, runs `GenerateCommand.Run` on it and reads the log, which holds everything the
context wrote, errors included. No mocking is applied: the tests use the real SbomMarkCore library on a small
package fixture that they write to a temporary folder.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- One file per requested format is written, named after the package, in an output folder that is created.
- The same inputs and time stamp give byte-identical files.
- A bad option value is an `ArgumentException` with a descriptive message.
- A diagnostic of the generator is reported with its severity and code, and an error leaves exit code 1 and no
  file.

#### Test Scenarios

**GenerateCommand_Run_FormatSpdx_WritesOnlySpdx**: `--format spdx` writes `Fixture.Lib.1.0.0.spdx.json` into a folder
that did not exist, no CycloneDX file, and a `Wrote` line for the file. This scenario is tested by
`GenerateCommand_Run_FormatSpdx_WritesOnlySpdx`.

**GenerateCommand_Run_FixedTimestamp_WritesIdenticalFiles**: the command runs twice with the same inputs and a fixed
time stamp; both formats are byte-identical. This scenario is tested by
`GenerateCommand_Run_FixedTimestamp_WritesIdenticalFiles`.

**GenerateCommand_Run_AssetsWithoutTfm_ReportsErrorAndWritesNothing**: an assets value without `tfm=` is passed on;
the log has `error SBM3002:`, the exit code is 1 and the output folder was not created. This scenario is tested by
`GenerateCommand_Run_AssetsWithoutTfm_ReportsErrorAndWritesNothing`.

**GenerateCommand_Run_MissingPackage_ReportsErrorAndExitsOne**: a package path that does not exist gives an error
diagnostic with an SBM code, exit code 1 and no output folder. This scenario is tested by
`GenerateCommand_Run_MissingPackage_ReportsErrorAndExitsOne`.

**GenerateCommand_Run_PackageWithoutLicense_ReportsWarningAndSucceeds**: a package without a declared license gives
`warning SBM3010:` in the log, exit code 0 and the written SBOM. This scenario is tested by
`GenerateCommand_Run_PackageWithoutLicense_ReportsWarningAndSucceeds`.

**GenerateCommand_Run_MissingNupkgOption_ThrowsArgumentException**: `generate` without `--nupkg` throws an
`ArgumentException` that says `generate requires --nupkg <file>`. This scenario is tested by
`GenerateCommand_Run_MissingNupkgOption_ThrowsArgumentException`.

**GenerateCommand_Run_InvalidOptionValue_ThrowsArgumentException**: an invalid `--format`, an invalid
`--build-dependencies`, an `--assets` part that is neither `tfm=` nor `rid=`, and an empty `--assets` path each
throw an `ArgumentException` that names the option. This scenario is tested by
`GenerateCommand_Run_InvalidOptionValue_ThrowsArgumentException`.
